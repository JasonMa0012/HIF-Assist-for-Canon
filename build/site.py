"""Archive the legacy WebView2 host separately. Build the native app with windows.ps1."""
from pathlib import Path
from zipfile import ZipFile, ZipInfo, ZIP_DEFLATED

root = Path(__file__).resolve().parents[1]
site = ["index.html", "web/mark.svg", "web/style.css"]
site += [f"web/{name}.js" for name in "i18n reader writer canon engine files display app".split()]
runtime = ["HIF Assist for Canon.exe", "PQ.Native.dll", "WebView2Loader.dll",
           "Microsoft.Web.WebView2.Core.dll", "Microsoft.Web.WebView2.WinForms.dll",
           "WebView2-LICENSE.txt", "WebView2-NOTICE.txt"]

if __name__ == "__main__":
    dist = root/"dist"/"legacy-web"
    host = dist/"HIF Assist for Canon"
    if not all((host/name).is_file() for name in runtime):
        raise SystemExit("Legacy WebView2 host unavailable. Use build/windows.ps1 for the native application.")
    for name in site:
        file = host/"site"/name
        file.parent.mkdir(parents=True, exist_ok=True)
        file.write_bytes((root/name).read_bytes())
    files = runtime + ["site/"+n for n in site]
    out = dist/"HIF-Assist-for-Canon.zip"
    part = out.with_suffix(".part")
    with ZipFile(part, "w") as archive:
        for name in files:
            item = ZipInfo(name)
            item.external_attr = 0o100644 << 16
            archive.writestr(item, (host/name).read_bytes(), ZIP_DEFLATED, 9)
    with ZipFile(part) as archive:
        assert archive.testzip() is None and archive.namelist() == files
    part.replace(out)
    print(out, len(files), "files,", out.stat().st_size, "bytes")
