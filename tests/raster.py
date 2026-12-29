"""Check native JPEG/PNG exports with independent decoders and ExifTool.

python -B tests/raster.py source.HIF result.png 16 [--exiftool PATH] [--no-wic]
"""
import argparse
from pathlib import Path
import shutil
import sys

import av
import numpy as np
from PIL import Image
import pillow_heif

from metadata import exif_fields, verify_wic


def verify(source, output, bits, tool, wic):
    before = pillow_heif.open_heif(source, convert_hdr_to_8bit=False, hdr_to_16bit=False)
    fmt = {".jpg": "JPEG", ".png": "PNG"}[output.suffix.lower()]
    # getexif() may decode PNG pixels to locate an optional trailing eXIf.
    # Pillow requires verify() before any such reads.
    with Image.open(output) as image:
        image.verify()
    with Image.open(output) as image:
        assert image.format == fmt and image.size == before.size
        assert image.getexif().get(274, 1) == 1, "Export must already be upright"
        for key in ("exif", "xmp"):
            if before.info.get(key):
                assert image.info.get(key), "Missing " + key
    with av.open(str(output)) as stream:
        frame = next(stream.decode(video=0))
        assert (frame.width, frame.height) == before.size
        if fmt == "JPEG":
            assert bits == 8 and frame.format.name in ("yuvj420p", "yuv420p")
        else:
            assert frame.format.name == {8: "rgb24", 16: "rgb48be"}[bits]
            if bits == 16:
                # A 16-bit container filled by expanding an 8-bit bitmap would fail.
                valid = np.zeros(65536, dtype=bool)
                valid[(np.arange(1024, dtype=np.uint32) * 65535 + 511) // 1023] = True
                plane = frame.planes[0]
                codes = np.ndarray((frame.height, 3 * frame.width), dtype=">u2", buffer=plane,
                                   strides=(plane.line_size, 2))
                for start in range(0, frame.height, 64):
                    assert valid[codes[start:start + 64]].all(), "Unexpected RGB10 rounding"
    old, new = exif_fields(tool, source), exif_fields(tool, output)
    # The original HEIF box version isn't an image tag. Raster output stores
    # the actual displayed orientation and dimensions in both EXIF and XMP.
    old.pop("Meta:MetaVersion", None)
    changed = []
    for key, value in old.items():
        if key.startswith("ExifTool:"):
            continue
        if key in ("IFD0:Orientation", "XMP-tiff:Orientation"):
            value = 1
        if key in ("IFD0:ImageWidth", "ExifIFD:ExifImageWidth", "XMP-exif:ExifImageWidth", "XMP-tiff:ImageWidth"):
            value = before.size[0]
        if key in ("IFD0:ImageHeight", "ExifIFD:ExifImageHeight", "XMP-exif:ExifImageHeight", "XMP-tiff:ImageHeight"):
            value = before.size[1]
        if new.get(key) != value:
            changed.append(key)
    assert not changed, "Missing or changed tags: " + ", ".join(changed)
    if wic:
        verify_wic(output, before.size)
    print(f"{fmt} {bits} bit {before.size}, orientation and metadata passed" + (", WIC passed" if wic else ""))


if __name__ == "__main__":
    local = Path(__file__).resolve().parents[1] / ".tools/node_modules/exiftool-vendored.exe/bin/exiftool.exe"
    parser = argparse.ArgumentParser()
    parser.add_argument("source", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("bits", type=int, choices=(8, 16))
    parser.add_argument("--exiftool", default=shutil.which("exiftool") or (str(local) if local.is_file() else None))
    parser.add_argument("--no-wic", action="store_true")
    args = parser.parse_args()
    if not args.exiftool:
        parser.error("Specify --exiftool PATH.")
    verify(args.source, args.output, args.bits, args.exiftool, sys.platform == "win32" and not args.no_wic)
