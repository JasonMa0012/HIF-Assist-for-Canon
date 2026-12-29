"""Cross-check native RGB10 against the calibrated JS model. Inspect exports independently."""
from pathlib import Path
import argparse
import ctypes as C
import subprocess
import numpy as np
from writer_verify import check_wic, signals, planes
import pillow_heif

ROOT = Path(__file__).resolve().parents[1]
NATIVE = ROOT / "dist" / "HIF Assist for Canon" / "PQ.Native.dll"


def transforms():
    # Same tables and row math as the web reference. Use several gamut boundaries
    # and random chroma, and compare every output code for every display curve.
    code = """
    const fs = require('node:fs');
    require('./web/canon.js');
    const input = fs.readFileSync(0);
    const w = 2048, h = 128, n = w*h;
    const at = (offset,k)=>new Uint16Array(input.buffer,input.byteOffset+offset*2,k);
    const y=at(0,n), u=at(n,n/2), v=at(n+n/2,n/2);
    for(const type of [1,2,3]) for(const peak of Canon.peaks(type)) {
      const header=Buffer.alloc(9);
      header[0]=type;
      header.writeDoubleLE(Canon.shadowPower(type,peak),1);
      process.stdout.write(header);
      for(const table of Canon.parameters(type,peak)) process.stdout.write(Buffer.from(table.buffer));
      for(const optimized of [false,true]) {
        const rgb=new Uint16Array(n*3);
        Canon.create(type,peak,10,optimized)(y,u,v,rgb);
        process.stdout.write(Buffer.from(rgb.buffer));
      }
    }
    """
    w, h = 2048, 128
    src = np.random.default_rng(52).integers(0, 1024, w*h*2, dtype=np.uint16)
    src[:w] = np.arange(w) % 1024
    src[w*h:w*h+w//2] = 512
    src[w*h*3//2:w*h*3//2+w//2] = 512
    # Include subtle chroma variations on near-black ramps, rarely sampled
    # by uniform random YCbCr. Each chroma value spans two pixels.
    src[w:3*w] = np.arange(2*w) % 128
    src[w*h+w//2:w*h+3*w//2] = 510 + np.arange(w) % 5
    src[w*h*3//2+w//2:w*h*3//2+3*w//2] = 510 + np.arange(w)//5 % 5
    reference = subprocess.check_output(["node", "-e", code], input=src.tobytes(), cwd=ROOT)
    lib = C.CDLL(str(NATIVE))
    transform = lib.PQTransformEx
    transform.argtypes = [C.c_void_p] + [C.c_int]*10 + [C.c_char_p,C.c_void_p,C.c_double]
    transform.restype = None
    rgb = np.empty(w*h*3, dtype=np.uint16)
    table_end = 9 + 49244
    stride = table_end + 2*rgb.nbytes
    assert len(reference) == 20*stride
    for offset in range(0,len(reference),stride):
        power = np.frombuffer(reference,"<f8",1,offset+1)[0]
        lut = reference[offset+9:offset+table_end]
        for i, p in enumerate((0, power)):
            transform(src.ctypes.data,w,h,422,1,w,h,1,0,0,reference[offset],lut,rgb.ctypes.data,p)
            target = np.frombuffer(reference,"<u2",rgb.size,offset+table_end+i*rgb.nbytes)
            np.testing.assert_array_equal(rgb,target,err_msg=f"curve {offset//stride}, power {p}")
    print("2 algorithms x 20 Canon curves x 262144 pixels, RGB10 identical")


def verify(path):
    im = pillow_heif.open_heif(path, convert_hdr_to_8bit=False, hdr_to_16bit=False)
    size, chroma = im.size, im.info["chroma"]
    assert chroma in (420,422,444)
    im = signals(path,size,chroma)
    grid = im.info["tiling"]
    assert np.asarray(im).max() <= 1023
    n = sum(1 for _ in planes(str(path),chroma))
    assert n == grid["num_columns"] * grid["num_rows"]
    check_wic(path.read_bytes(),*size)
    print(path.name,size,chroma,n,"tiles, HEVC and HEIF 10-bit full range SDR 1/13/1")


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("files",type=Path,nargs="*")
    args = parser.parse_args()
    transforms()
    for file in args.files:
        verify(file)
