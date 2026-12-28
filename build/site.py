"""Package the offline static site. Include only public files, never a working directory."""
from pathlib import Path
from zipfile import ZipFile, ZipInfo, ZIP_DEFLATED

root = Path(__file__).resolve().parents[1]
public = ["index.html", "web/mark.svg", "web/style.css"]
public += [f"web/{name}.js" for name in
           "reader writer decode encode canon windows engine files display app".split()]
public += [f"web/licenses/{name}" for name in
           "index.html codec-sources.tar.gz kvazaar.txt libde265.txt runtime.txt".split()]

if __name__ == "__main__":
    out = root/"dist"/"PQ-Studio.zip"
    out.parent.mkdir(exist_ok=True)
    with ZipFile(out.with_suffix(".part"), "w") as archive:
        for name in public:
            item = ZipInfo(name)
            item.external_attr = 0o100644 << 16
            archive.writestr(item, (root/name).read_bytes(), ZIP_DEFLATED, 9)
    with ZipFile(out.with_suffix(".part")) as archive:
        assert archive.testzip() is None and archive.namelist() == public
    out.with_suffix(".part").replace(out)
    print(out, len(public), "files,", out.stat().st_size, "bytes")
