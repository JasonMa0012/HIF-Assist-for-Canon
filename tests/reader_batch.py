"""Compare all R52 reader tiles with FFmpeg. Run with the directory of original .HIF files."""
import hashlib
import json
from pathlib import Path
import struct
import subprocess
import sys
from collections import Counter

import av
import pillow_heif
from PIL import Image

ROOT = Path(__file__).resolve().parents[1]


def reference(path):
    digests = {}
    with av.open(str(path)) as container:
        for packet in container.demux():
            if not packet.size or packet.stream.id in (0x200, 0x201):
                continue
            index = packet.stream.id - 0x100
            assert 0 <= index < 24 and index not in digests
            converter = av.bitstream.BitStreamFilterContext("hevc_mp4toannexb", packet.stream)
            data = b"".join(bytes(nalu) for nalu in converter.filter(packet))
            digests[index] = hashlib.sha256(data).hexdigest()
    return [digests[i] for i in range(24)]


def verify(album):
    node = """
        const fs = require("node:fs"), crypto = require("node:crypto");
        require("./web/reader.js");
        for (const path of process.argv.slice(1)) {
          const image = HeifReader.read(fs.readFileSync(path));
          const hashes = Array.from({length: image.columns * image.rows}, (_, i) =>
            crypto.createHash("sha256").update(image.tile(i)).digest("hex"));
          console.log(JSON.stringify({...image, hashes}));
        }
    """
    photos = sorted(album.resolve().glob("*.HIF"))
    assert photos, "No .HIF originals found"
    result = subprocess.check_output(["node", "-e", node, *photos], cwd=ROOT)
    counts = Counter()
    for path, line in zip(photos, result.splitlines(), strict=True):
        info = json.loads(line)
        original = pillow_heif.open_heif(path, convert_hdr_to_8bit=False, hdr_to_16bit=False)
        exif = Image.Exif()
        exif.load(original.info["exif"])
        note = exif.get_ifd(0x8769)[0x927c]
        end = 2 + 12 * struct.unpack_from("<H", note)[0]
        maker = {tag: (kind, count, value)
                 for tag, kind, count, value in struct.iter_unpack("<HHII", note[2:end])}
        assert maker[0x10] == (4, 1, 0x80000496)
        assert maker[0x404b][:2] == (3, 2)
        orientation = original.info.get("original_orientation") or exif[0x112]
        assert original.size == ((5464, 8192) if orientation >= 5 else (8192, 5464))
        expected = dict(peak=maker[0x404b][2], orientation=orientation, model=exif[0x110],
                        modelId=0x80000496, width=8192, height=5464, columns=4, rows=6,
                        tileWidth=2048, tileHeight=960, chroma=422, bitDepth=10,
                        pixi=[10, 10, 10], fullRange=True)
        for key, value in expected.items():
            assert info[key] == value, (path.name, key, info[key], value)
        for index, digest in enumerate(reference(path)):
            assert info["hashes"][index] == digest, (path.name, index)
        counts[info["peak"], orientation] += 1
    print(f"{len(photos)} originals, {len(photos) * 24} byte-identical FFmpeg tiles", counts)


if __name__ == "__main__":
    verify(Path(sys.argv[1]))
