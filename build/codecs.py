"""Rebuild only the two replaceable HEVC WebAssembly modules with Emscripten 4.0.23."""
from pathlib import Path
import argparse
import subprocess
import sys

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT/"web"
DEPS = {
    "libde265": ("strukturag", "4fb298ec1af0686211dc2def73f4f41c2ce19ce5"),
    "kvazaar": ("ultravideo", "e5f407fb94639e54ad9be62013d692dd0445fbbf"),
}


def fetch(base, name):
    owner, rev = DEPS[name]
    dest = base/name
    if not dest.exists():
        subprocess.run(["git", "init", str(dest)], check=True)
        subprocess.run(["git", "fetch", "--depth=1", f"https://github.com/{owner}/{name}.git", rev],
                       cwd=dest, check=True)
        subprocess.run(["git", "checkout", "--detach", rev], cwd=dest, check=True)
    if subprocess.check_output(["git","rev-parse","HEAD"],cwd=dest,text=True).strip() != rev:
        raise RuntimeError("Dependency commit does not match")
    return dest


def compile_module(base, name):
    encoder = name == "encode"
    if encoder:
        src = fetch(base, "kvazaar")/"src"
        exclude = {"cli.c", "encmain.c", "yuv_io.c"}
        files = [f for f in src.glob("*.c") if f.name not in exclude]
        files += list((src/"strategies").rglob("*.c")) + list((src/"strategies").rglob("*.cpp"))
        files += [src/"extras/libmd5.c"]
        flags = ["-I"+str(src), "-DKVZ_BIT_DEPTH=10", "-DKVZ_STATIC_LIB", "-DKVZ_VERSION_MAJOR=2",
                 "-DKVZ_VERSION_MINOR=3", "-DKVZ_VERSION_REVISION=2", '-DKVZ_COMPILER_STRING="wasm"',
                 '-DKVZ_COMPILE_DATE=""', "-ffp-contract=off"]
    else:
        src = fetch(base, "libde265")/"libde265"
        files = [f for f in src.glob("*.cc") if f.name != "en265.cc"]
        header = (src/"de265-version.h.in").read_text().replace("@NUMERIC_VERSION@","0x01010300")
        dest = base/"include/libde265"
        dest.mkdir(exist_ok=True, parents=True)
        (dest/"de265-version.h").write_text(header.replace("@PACKAGE_VERSION@", "1.1.3"))
        flags = ["-I"+str(src.parent), "-I"+str(base/"include"), "-I"+str(dest),
                 "-DLIBDE265_EXPORTS", "-std=c++17", "-fwasm-exceptions"]
    compiler = "emcc" if encoder else "em++"
    cmd = [compiler]
    if (base/"emsdk/upstream/emscripten").exists():
        cmd = [sys.executable, str(base/f"emsdk/upstream/emscripten/{compiler}.py")]
    target = base/(name+".js")
    opts = ["-O3", "-DNDEBUG", "-sMODULARIZE", "-sSINGLE_FILE", "-sALLOW_MEMORY_GROWTH",
            "-sSTACK_SIZE=8388608", "-sMAXIMUM_MEMORY=1073741824", "-sENVIRONMENT=worker,node",
            "-sFILESYSTEM=0", "-sEXPORT_NAME=loadCodec", "-sEXPORTED_RUNTIME_METHODS=HEAPU8,HEAPU16",
            "-sEXPORTED_FUNCTIONS=_malloc,_free,_" + name, "--no-entry", "-o", str(target)]
    files.append(ROOT/"build"/(name+(".c" if encoder else ".cpp")))
    # Response file avoids the command-line length limit on Windows.
    rsp = base/(name+".rsp")
    rsp.write_text("\n".join('"'+p.as_posix()+'"' for p in sorted(files)))
    subprocess.run(cmd+flags+["@" + str(rsp)]+opts, cwd=base, check=True)
    out = OUT/(name+".js")
    mod = "Kvazaar (BSD-3-Clause)" if encoder else "libde265 (LGPL-3.0-or-later)"
    out.write_text(f"// {mod} | See licenses/ and build/codecs.py\nfunction init{name.title()}() {{\n"
                   + target.read_text(encoding="utf8") + "\nreturn loadCodec();\n}\n", encoding="utf8")
    print(out, out.stat().st_size)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--work", type=Path, default=ROOT/"tmp/web-build")
    parser.add_argument("--only", choices=["encode","decode"])
    args = parser.parse_args()
    args.work.mkdir(parents=True, exist_ok=True)
    OUT.mkdir(exist_ok=True)
    for module in [args.only] if args.only else ["decode","encode"]:
        compile_module(args.work.resolve(), module)
