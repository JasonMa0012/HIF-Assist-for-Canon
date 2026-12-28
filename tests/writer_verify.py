"""Compare the browser HEIC writer with raw Annex B samples or existing SDR HEICs.

python -B tests/writer_verify.py --kvz tmp/web-build
python -B tests/writer_verify.py existing-tiled-sdr.heic
"""
import argparse
import hashlib
import io
import struct
import subprocess
import sys
from pathlib import Path

import av
import numpy as np
import pillow_heif

ROOT = Path(__file__).resolve().parents[1]


def signals(source, size, chroma):
    im = pillow_heif.open_heif(source, convert_hdr_to_8bit=False, hdr_to_16bit=False)
    assert im.size == size and im.mode == "RGB;10"
    assert im.info["chroma"] == chroma
    tags = im.info["nclx_profile"]
    fields = ("color_primaries", "transfer_characteristics", "matrix_coefficients", "full_range_flag")
    assert tuple(tags[key] for key in fields) == (1, 13, 1, 1)
    assert not any(im.info.get(k) for k in ("exif", "xmp", "icc_profile", "clli", "mdcv"))
    return im


def planes(source, chroma):
    # Ignore container color declarations for this check. Verify the underlying SPS.
    with av.open(source) as container:
        for packet in container.demux():
            if not packet.size:
                continue
            dec = av.CodecContext.create("hevc", "r")
            dec.extradata = packet.stream.codec_context.extradata
            dec.thread_count = 1
            frame, = dec.decode(packet) + dec.decode(None)
            assert frame.format.name == f"yuv{chroma}p10le"
            assert (frame.color_primaries, frame.color_trc, frame.colorspace, frame.color_range) == (1, 13, 1, 2)
            yield packet.stream.id, frame


def encode(width, height, tw, th, chroma, tiles):
    node = """
        const assert = require("node:assert/strict");
        const fs = require("node:fs"), vm = require("node:vm");
        const scope = {Uint8Array, Blob};
        vm.runInNewContext(fs.readFileSync("web/writer.js", "utf8"), scope);
        const api = vm.runInNewContext("(" + scope.initWriter.toString() + ")()", {Uint8Array, Blob});
        const [width,height,tileWidth,tileHeight,chroma] = process.argv.slice(1).map(Number);
        const config = {width,height,tileWidth,tileHeight,chroma};
        const input = fs.readFileSync(0);
        const writer = api.create(config);
        assert.throws(() => writer.finish());
        assert.throws(() => writer.add(Uint8Array.of(1,2,3)));
        for (let pos = 0; pos < input.length; ) {
            const len = input.readUInt32BE(pos);
            const nal = input.subarray(pos + 4, pos + 4 + len);
            assert.throws(() => api.create({...config, chroma: chroma === 422 ? 444 : 422}).add(nal));
            writer.add(nal);
            nal.fill(0);  // Simulate reuse of encoder-owned storage before finish().
            pos += 4 + len;
        }
        assert.throws(() => writer.add(input));
        const blob = writer.finish();
        assert.equal(blob.type, "image/heic");
        blob.arrayBuffer().then(buf => process.stdout.write(Buffer.from(buf)));
    """
    payload = b"".join(struct.pack(">I", len(data)) + data for data in tiles)
    return subprocess.check_output(["node", "-e", node, *map(str, (width, height, tw, th, chroma))],
                                   input=payload, cwd=ROOT)


def check_wic(encoded, w, h):
    if sys.platform != "win32":
        return
    command = """
        $ErrorActionPreference = 'Stop'
        Add-Type -AssemblyName PresentationCore
        $stream = [IO.MemoryStream]::new()
        [Console]::OpenStandardInput().CopyTo($stream)
        $stream.Position = 0
        $decoder = [Windows.Media.Imaging.BitmapDecoder]::Create($stream,
            [Windows.Media.Imaging.BitmapCreateOptions]::PreservePixelFormat,
            [Windows.Media.Imaging.BitmapCacheOption]::OnLoad)
        $bitmap = [Windows.Media.Imaging.FormatConvertedBitmap]::new(
            $decoder.Frames[0], [Windows.Media.PixelFormats]::Rgb24, $null, 0)
        $bytes = [byte[]]::new(3 * $bitmap.PixelWidth * $bitmap.PixelHeight)
        $bitmap.CopyPixels($bytes, 3 * $bitmap.PixelWidth, 0)
        Write-Output "$($bitmap.PixelWidth)x$($bitmap.PixelHeight)"
    """
    size = subprocess.check_output(["powershell.exe", "-NoProfile", "-NonInteractive", "-Command", command],
                                   input=encoded)
    assert size.strip() == f"{w}x{h}".encode()


def check(encoded, w, h, chroma, count):
    im = signals(io.BytesIO(encoded), (w, h), chroma=chroma)
    assert im.info["tiling"]["num_columns"] * im.info["tiling"]["num_rows"] == count
    check_wic(encoded, w, h)
    return hashlib.sha256(im.data).digest()


def roundtrip(path):
    """Use libheif's output as a source of distinct row-major IDRs and an RGB reference."""
    src = pillow_heif.open_heif(path, convert_hdr_to_8bit=False, hdr_to_16bit=False)
    tiling, chroma = src.info["tiling"], src.info["chroma"]
    ref = hashlib.sha256(src.data).digest()
    size = src.size
    del src
    tiles = {}
    with av.open(str(path)) as video:
        for packet in video.demux():
            if packet.size:
                converter = av.bitstream.BitStreamFilterContext("hevc_mp4toannexb", packet.stream)
                tiles[packet.stream.id] = b"".join(bytes(p) for p in converter.filter(packet))
    output = encode(*size, tiling["tile_width"], tiling["tile_height"], chroma,
                    [tiles[k] for k in sorted(tiles)])
    assert check(output, *size, chroma, len(tiles)) == ref
    assert sum(1 for _ in planes(io.BytesIO(output), chroma=chroma)) == len(tiles)
    print(path.name, size, chroma, len(tiles), "tiles, identical 10-bit RGB after remux")


def kvz(directory, number, chroma):
    source = directory / f"kvz-{number}"
    yuv = np.fromfile(source.with_suffix(".yuv"), dtype="<u2")
    nal = source.with_suffix(".hevc").read_bytes()
    # Force clipping by the grid on both axes.
    output = encode(2046, 1722, 1024, 1024, chroma, [nal] * 4)
    check(output, 2046, 1722, chroma, 4)
    errors = []
    for _, f in planes(io.BytesIO(output), chroma=chroma):
        raw = np.concatenate([np.frombuffer(p, dtype="<u2").reshape(p.height, -1)[:, :p.width].ravel()
                              for p in f.planes])
        errors.append(int(np.max(abs(raw.astype(np.int32) - yuv))))
    assert len(errors) == 4 and (chroma != 444 or max(errors) == 0)
    print(chroma, "Kvazaar, 4 tiles, maximum 10-bit YUV error", max(errors))


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("files", nargs="*", type=Path)
    parser.add_argument("--kvz", type=Path)
    args = parser.parse_args()
    if not args.files and not args.kvz:
        parser.error("provide SDR HEICs or --kvz directory")
    if args.kvz:
        kvz(args.kvz, 2, 422)
        kvz(args.kvz, 3, 444)
    for file in args.files:
        roundtrip(file)
