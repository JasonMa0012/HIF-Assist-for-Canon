"""Compare a native export to its source without printing private metadata.

python -B tests/metadata.py input.HIF output.heif [--bits 8|10] [--exiftool PATH] [--no-wic] [--native PQ.Native.dll]
Requires pillow-heif, PyAV and ExifTool. WIC is checked on Windows by default.
--native also checks all orientation and sampling combinations using NumPy.
"""
import argparse
from pathlib import Path
import hashlib
import io
import json
import os
import shutil
import subprocess
import sys

import av
import pillow_heif


def num(stream, n):
    assert 0 <= n <= 8
    data = stream.read(n)
    assert len(data) == n
    return int.from_bytes(data, "big")


def boxes(data):
    stream = io.BytesIO(data)
    while stream.tell() < len(data):
        n = num(stream, 4)
        tag = stream.read(4)
        if n == 1:
            size = num(stream, 8) - 16
        elif n:
            size = n - 8
        else:
            size = len(data) - stream.tell()
        assert 0 <= size <= len(data) - stream.tell()
        yield tag, stream.read(size)


def inspect(path, bits=None):
    """Independently resolve local iloc extents. Hash every non-primary item."""
    file = path.read_bytes()
    top = list(boxes(file))
    meta = list(boxes(dict(top)[b"meta"][4:]))
    parts = dict(meta)
    main = int.from_bytes(parts[b"pitm"][4:], "big")
    tiles, refs = [], []
    for tag, payload in meta:
        if tag != b"iref":
            continue
        size = 4 if payload[0] else 2
        for kind, body in boxes(payload[4:]):
            stream = io.BytesIO(body)
            key = num(stream, size)
            targets = tuple(num(stream, size) for _ in range(num(stream, 2)))
            if key == main and kind == b"dimg":
                tiles.extend(targets)
            else:
                refs.append((kind, key, targets))
    ignored = set(tiles)
    for _, origin, targets in refs:
        ignored.difference_update((origin, *targets))
    ignored.add(main)
    properties = {}
    primary = {key: {} for key in (main, *tiles)}
    raw = list(boxes(parts[b"iprp"]))
    table = list(boxes(dict(raw)[b"ipco"]))
    for kind, body in raw:
        if kind != b"ipma":
            continue
        assoc = io.BytesIO(body)
        key_size = 4 if num(assoc, 1) else 2
        size = 2 if num(assoc, 3) & 1 else 1
        flag = 1 << (8 * size - 1)
        for _ in range(num(assoc, 4)):
            key = num(assoc, key_size)
            for _ in range(num(assoc, 1)):
                value = num(assoc, size)
                idx = value & (flag - 1)
                if idx and key in primary:
                    tag, body = table[idx - 1]
                    primary[key][tag] = body
                if idx and key not in ignored:
                    properties.setdefault(key, []).append((bool(value & flag), table[idx - 1]))
    if bits is not None:
        # A preserved HDR thumbnail may still be Main 10. Only inspect
        # properties associated with the exported grid and its own tiles.
        for key, props in primary.items():
            assert props[b"pixi"][4:] == bytes((3, bits, bits, bits)), f"Wrong pixi depth for item {key}"
            if key != main:
                depths = tuple(8 + (v & 7) for v in props[b"hvcC"][17:19])
                assert depths == (bits, bits), f"Wrong hvcC depth for tile {key}"
    entries = parts[b"iinf"]
    descriptors = {}
    for kind, body in boxes(entries[8 if entries[0] else 6:]):
        if kind != b"infe":
            continue
        key = int.from_bytes(body[4:(6 if body[0] == 2 else 8)], "big")
        if key not in ignored:
            descriptors[key] = body
    loc = io.BytesIO(parts[b"iloc"])
    version = num(loc, 1)
    num(loc, 3)
    offset, length = divmod(num(loc, 1), 16)
    base_size, idx = divmod(num(loc, 1), 16)
    key_size = 4 if version == 2 else 2
    digests = {}
    for _ in range(num(loc, key_size)):
        key = num(loc, key_size)
        method = num(loc, 2) if version else 0
        assert method in (0, 1) and num(loc, 2) == 0
        source = file if method == 0 else parts[b"idat"]
        base = num(loc, base_size)
        sha = hashlib.sha256()
        for _ in range(num(loc, 2)):
            if version:
                num(loc, idx)
            start = base + num(loc, offset)
            n = num(loc, length)
            stop = start + n if n else len(source)
            assert 0 <= start < stop <= len(source)
            if key not in ignored:
                sha.update(source[start:stop])
        if key not in ignored:
            digests[key] = sha.digest()
    assert digests.keys() == descriptors.keys()
    opaque = [(tag, body) for tag, body in top + meta
              if tag in {b"uuid", b"XMP_", b"Exif", b"udta", b"xml ", b"hdlr", b"dinf"}]
    return tiles, (descriptors, digests, refs, opaque, properties)


def exif_fields(executable, path):
    args = [executable, "-j", "-a", "-n", "-u", "-G1:4", "-s",
            "-EXIF:all", "-MakerNotes:all", "-GPS:all", "-XMP:all",
            "-IPTC:all", "-MetaVersion", "-validate", "-warning", "-error", str(path)]
    fields = json.loads(subprocess.check_output(args, env={**os.environ, "LC_ALL": "C"}))[0]
    fields.pop("SourceFile", None)
    return fields


def verify_wic(path, size):
    command = """
        $ErrorActionPreference = 'Stop'
        Add-Type -AssemblyName PresentationCore
        $decoder = [Windows.Media.Imaging.BitmapDecoder]::Create(
            [Uri]::new($env:HIF_ASSIST_INPUT), [Windows.Media.Imaging.BitmapCreateOptions]::PreservePixelFormat,
            [Windows.Media.Imaging.BitmapCacheOption]::OnLoad)
        $bitmap = [Windows.Media.Imaging.FormatConvertedBitmap]::new(
            $decoder.Frames[0], [Windows.Media.PixelFormats]::Rgb24, $null, 0)
        $w=$bitmap.PixelWidth
        $h=$bitmap.PixelHeight
        $bitmap.CopyPixels([byte[]]::new($w*$h*3), 3*$w, 0)
        Write-Output "$w,$h"
    """
    raw = subprocess.check_output(["powershell.exe", "-NoProfile", "-NonInteractive", "-Command", command],
                                  env={**os.environ, "HIF_ASSIST_INPUT": str(path.resolve())})
    assert tuple(map(int, raw.strip().split(b","))) == size, "Unexpected WIC orientation"


def verify_packing(path):
    """Does exporting each upright frame recreate the same raw grid and padded edges?"""
    import ctypes as ct
    import numpy as np

    lib = ct.CDLL(str(path.resolve()))
    lib.PQPack.argtypes = [ct.c_void_p] + [ct.c_int] * 7 + [ct.c_void_p]
    lib.PQPackOriented.argtypes = lib.PQPack.argtypes + [ct.c_int]
    lib.PQPack.restype = lib.PQPackOriented.restype = None
    image = np.random.default_rng(52).integers(0, 1024, (34, 56, 3), dtype=np.uint16)
    transpose = image.transpose(1, 0, 2)
    views = (image, np.fliplr(image), np.rot90(image, 2), np.flipud(image),
             transpose, np.rot90(image, 3), np.flip(transpose, axis=(0, 1)), np.rot90(image))
    for chroma in (420, 422, 444):
        expected = np.zeros(64 * 64 * 3, dtype=np.uint16)
        lib.PQPack(image.ctypes.data, 56, 34, 2, 1, 64, 64, chroma, expected.ctypes.data)
        for orientation, view in enumerate(views, 1):
            upright = np.ascontiguousarray(view)
            actual = np.zeros_like(expected)
            h, w, _ = upright.shape
            lib.PQPackOriented(upright.ctypes.data, w, h, 2, 1, 64, 64, chroma,
                               actual.ctypes.data, orientation)
            np.testing.assert_array_equal(expected, actual)
    print("8 EXIF orientations x 3 chroma formats including padded edges passed")


def verify(source, output, tool, wic, bits=10):
    _, original = inspect(source)
    ids, exported = inspect(output, bits)
    assert ids and original == exported, "Ancillary item descriptors, bytes, references, boxes or properties changed"
    a, b = exif_fields(tool, source), exif_fields(tool, output)
    bad = sorted(k for k in a.keys() | b.keys() if a.get(k) != b.get(k))
    assert not bad, "Changed metadata keys: " + ", ".join(bad)

    before = pillow_heif.open_heif(source, convert_hdr_to_8bit=False, hdr_to_16bit=False)
    after = pillow_heif.open_heif(output, convert_hdr_to_8bit=False, hdr_to_16bit=False)
    assert before.size == after.size and after.mode == ("RGB;10" if bits == 10 else "RGB")
    for key in ("exif", "xmp", "metadata", "thumbnails"):
        assert before.info.get(key) == after.info.get(key), "Changed " + key
    profile = after.info["nclx_profile"]
    keys = ("color_primaries", "transfer_characteristics", "matrix_coefficients", "full_range_flag")
    assert tuple(profile[key] for key in keys) == (1, 13, 1, 1)
    assert len(after.data) >= after.size[0] * after.size[1] * (6 if bits == 10 else 3)
    # The inherited Canon thumbnail bitstreams retain their original PQ color
    # signaling. Check only the actual SDR grid against the new HEVC SPS.
    remaining = set(ids)
    with av.open(str(output)) as video:
        for packet in video.demux():
            if not packet.size or packet.stream.id not in remaining:
                continue
            decoder = av.CodecContext.create("hevc", "r")
            decoder.extradata = packet.stream.codec_context.extradata
            decoder.thread_count = 1
            frame, = decoder.decode(packet) + decoder.decode(None)
            # FFmpeg may designate full-range 8-bit YUV as yuvj420p.
            expected = f"yuv{after.info['chroma']}p" + ("10le" if bits == 10 else "")
            assert frame.format.name.replace("yuvj", "yuv") == expected
            assert (frame.color_primaries, frame.color_trc, frame.colorspace, frame.color_range) == (1, 13, 1, 2)
            remaining.remove(packet.stream.id)
    assert not remaining, "Missing SDR tiles"
    if wic:
        verify_wic(output, after.size)
    print(f"{after.size}, {bits}-bit {after.info['chroma']}, {len(ids)} SDR tiles, "
          f"{len(a)} ExifTool entries unchanged, {len(exported[1])} byte-identical non-primary items"
          + (", WIC passed" if wic else ""))


if __name__ == "__main__":
    local = Path(__file__).resolve().parents[1] / ".tools/node_modules/exiftool-vendored.exe/bin/exiftool.exe"
    parser = argparse.ArgumentParser()
    parser.add_argument("source", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--bits", type=int, choices=(8, 10), default=10)
    parser.add_argument("--exiftool", default=shutil.which("exiftool") or (str(local) if local.is_file() else None))
    parser.add_argument("--native", type=Path)
    parser.add_argument("--no-wic", action="store_true")
    args = parser.parse_args()
    if not args.exiftool:
        parser.error("ExifTool is required for these independent checks. Specify --exiftool PATH.")
    if args.native:
        verify_packing(args.native)
    verify(args.source, args.output, args.exiftool, sys.platform == "win32" and not args.no_wic, args.bits)
