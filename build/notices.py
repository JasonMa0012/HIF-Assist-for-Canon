"""Refresh browser codec notices and the rebuild kit from the pinned, clean worktrees.

From the project root, after running build/codecs.py with Emscripten 4.0.23:
  python -B build/notices.py
"""
import gzip
import hashlib
import io
import os
from pathlib import Path
import runpy
import subprocess
import tarfile

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT/'web/licenses'
WORK = ROOT/'tmp/web-build'
SDK = WORK/'emsdk/upstream/emscripten'
DEPS = runpy.run_path(str(ROOT/'build/codecs.py'))['DEPS']
ARCHIVE = 'codec-sources.tar.gz'


def git(name, *args):
    return subprocess.check_output(['git', '--no-optional-locks', '-C', str(WORK/name), *args])


def source(name, *paths):
    rev = DEPS[name][1]
    if git(name, 'rev-parse', 'HEAD').decode().strip() != rev or git(name, 'status', '--porcelain'):
        raise RuntimeError(f'Expected the clean pinned revision of {name}')
    data = git(name, '-c', 'core.autocrlf=false', 'archive', '--format=tar', rev, '--', *paths)
    result = {}
    with tarfile.open(fileobj=io.BytesIO(data), mode='r:') as bundle:
        for entry in bundle:
            if entry.isdir():
                continue
            if not entry.isfile():
                raise ValueError(entry.name)
            result['src/'+name+'/'+entry.name] = bundle.extractfile(entry).read()
    return result


def notices(files):
    kv = 'src/kvazaar/'
    headings = ['Kvazaar', files[kv+'LICENSE'].decode()]
    for fn in ('src/sei.h', 'src/reconstruct.c', 'src/extras/libmd5.h', 'src/extras/libmd5.c'):
        text = files[kv+fn].decode()
        headings.extend([fn, text[text.index('/*'):text.index('*/')+2]])
    headings.extend(['src/threadwrapper', files[kv+'src/threadwrapper/LICENSE'].decode()])
    runtime = ['Emscripten 4.0.23', (SDK/'LICENSE').read_text('utf8')]
    libs = SDK/'system/lib'
    runtime.extend(['musl libc', (libs/'libc/musl/COPYRIGHT').read_text('utf8')])
    llvm = {n: (libs/n/'LICENSE.TXT').read_text('utf8')
            for n in ('compiler-rt', 'libcxx', 'libcxxabi', 'libunwind', 'llvm-libc')}
    shared = os.path.commonprefix(list(llvm.values()))
    runtime.extend(['LLVM runtime notices for ' + ', '.join(llvm), shared])
    for name, license_text in llvm.items():
        runtime.extend([name, license_text[len(shared):]])
        credits = libs/name/'CREDITS.TXT'
        if credits.exists():
            files['notices/'+name+'-credits.txt'] = credits.read_bytes()
    files['notices/emscripten-authors.txt'] = (SDK/'AUTHORS').read_bytes()
    return {
        'libde265.txt': files['src/libde265/COPYING'],
        'kvazaar.txt': '\n\n'.join(headings).encode(),
        'runtime.txt': '\n\n'.join(runtime).encode(),
    }


def write_archive(files):
    with io.BytesIO() as buffer:
        with tarfile.open(fileobj=buffer, mode='w:', format=tarfile.PAX_FORMAT) as bundle:
            for path, data in sorted(files.items()):
                info = tarfile.TarInfo('codec-rebuild/'+path)
                info.size = len(data)
                bundle.addfile(info, io.BytesIO(data))
        raw = gzip.compress(buffer.getvalue(), compresslevel=9, mtime=0)
    (OUT/ARCHIVE).write_bytes(raw)
    print(f'{ARCHIVE}  {len(raw)} bytes  {hashlib.sha256(raw).hexdigest()}')


def main():
    if (SDK/'emscripten-version.txt').read_text().strip(' \r\n"') != '4.0.23':
        raise RuntimeError('Expected Emscripten 4.0.23')
    files = source('libde265', 'libde265', 'COPYING', 'AUTHORS', 'README.md', 'ChangeLog',
                   'CMakeLists.txt', 'cmake', 'libde265.pc.in')
    files.update(source('kvazaar', 'src', 'LICENSE', 'README.md'))
    for name in ['decode.cpp', 'encode.c', 'codecs.py']:
        files['build/'+name] = (ROOT/'build'/name).read_bytes()
    # Confirm that the archive contains every translation unit actually compiled.
    for module in ['decode', 'encode']:
        for line in (WORK/(module+'.rsp')).read_text('utf8').splitlines():
            src = Path(line.strip('"')).resolve()
            key = ('src/'+src.relative_to(WORK).as_posix()
                   if src.is_relative_to(WORK) else src.relative_to(ROOT).as_posix())
            if key not in files or files[key].replace(b'\r\n', b'\n') != src.read_bytes().replace(b'\r\n', b'\n'):
                raise RuntimeError(f'Source file mismatch for {key}')
    files['rebuild.py'] = REBUILD.encode()
    versions = ''.join(f'{n}  https://github.com/{o}/{n}/tree/{v}\n' for n,(o,v) in DEPS.items())
    files['README.txt'] = (README + versions).encode()
    for name, content in notices(files).items():
        (OUT/name).write_bytes(content)
        files['notices/'+name] = content
    write_archive(files)


REBUILD = '''"""Rebuild using the supplied source trees instead of a Git checkout."""
import argparse
from pathlib import Path
import runpy
import shutil
import subprocess
import sys
from types import SimpleNamespace


def compile_command(cmd, **kwargs):
    # On Windows the SDK exposes batch launchers, not native emcc executables.
    if sys.platform == "win32" and cmd[0] in ("emcc", "em++"):
        launcher = shutil.which(cmd[0])
        if launcher is None:
            raise RuntimeError("Activate Emscripten before rebuilding.")
        script = Path(launcher).with_suffix(".py")
        cmd = [sys.executable, str(script), *cmd[1:]]
    return subprocess.run(cmd, **kwargs)


root = Path(__file__).resolve().parent
parser = argparse.ArgumentParser()
parser.add_argument('--only', choices=('encode','decode'))
args = parser.parse_args()
work = root/'work'
work.mkdir(exist_ok=True)
(root/'web').mkdir(exist_ok=True)
build = runpy.run_path(str(root/'build/codecs.py'))['compile_module']
build.__globals__['fetch'] = lambda base, name: root/'src'/name
build.__globals__['subprocess'] = SimpleNamespace(run=compile_command)
for module in [args.only] if args.only else ['decode', 'encode']:
    build(work, module)
'''

README = '''HEVC WebAssembly rebuild kit

Use Python 3.10+ with Emscripten 4.0.23 activated (emcc and em++ on PATH).
The toolchain is separate. The two codec source trees and adapters are included.

  python rebuild.py --only decode
  python rebuild.py --only encode

Omit --only to build both. Edit src/libde265 or src/kvazaar as needed.
The helper uses the build flags and input selection in build/codecs.py.
The local source directories replace its Git fetch step.
Replace the corresponding web/decode.js or web/encode.js on the static site
with the resulting file under web/ and reload the page.

The source selections include the library trees from git archive, with upstream
export-ignore rules applied. Test media, examples and the compiler are omitted.
The version header for libde265 is generated by build/codecs.py.
Upstream authors and license terms are included under src/ and notices/.

'''


if __name__ == '__main__':
    main()
