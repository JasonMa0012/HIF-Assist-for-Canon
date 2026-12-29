# Build and test on Windows

The desktop app uses Windows Forms and a native x64 DLL. Install Visual Studio C++ desktop tools, a Windows SDK, a .NET SDK and Node.js. The Windows build generates the color tables from [the numeric model](../web/canon.js). It does not ship a browser, camera firmware or a HEVC codec.

```powershell
.\build\windows.ps1
```

Unpack `dist/HIF-Assist-for-Canon.zip` or run `dist/HIF Assist for Canon/HIF Assist for Canon.exe`. Keep `PQ.Native.dll` and `LICENSE` beside the executable.

## Verification

Install Python 3.10+, NumPy, PyAV, Pillow, pillow-heif and ExifTool. The full suite needs a licensed Windows HEVC decoder and a working 10-bit encoder. Supply `-Python` and `-ExifTool` if these tools are outside the project environment or PATH.

```powershell
.\build\test.ps1
# Optional personal test inputs
.\build\test.ps1 -Photos 'D:\samples\landscape.HIF','D:\samples\portrait.HIF'
```

Tests cover the color model, preview continuity, per-side histogram overlays, fast setting changes, source replacement, partial installations, batch controls, file naming and exports. WIC, PyAV, Pillow and ExifTool independently verify the outputs. Test artifacts under `tmp/` can include copies of personal photos and location metadata. Do not publish them.

[Color model validation](../tests/canon.md) · [VM tests](VM.md) · [Microsoft Store](STORE.md) · [Privacy policy draft](PRIVACY.md)
