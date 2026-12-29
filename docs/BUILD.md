# Build and test on Windows

On Windows x64, double-click the batch files in the repository root.

1. Run [`_Init.bat`](../_Init.bat) once to check the build tools and compile the app. It reuses installed tools and only calls WinGet for missing dependencies.
2. Run [`_Build_And_Run.bat`](../_Build_And_Run.bat) to rebuild and start the app. Close the previous instance before rebuilding. A failed build stops before launch.

The build needs Node.js, a .NET SDK, Visual Studio C++ x64 tools and a Windows SDK. If any are missing, initialization needs internet access and Microsoft App Installer (WinGet). It accepts the WinGet source and package agreements for those installs. Windows may ask for administrator approval or a restart. After a restart, rerun `_Init.bat`.

The desktop app uses Windows Forms and a native x64 DLL. The build generates the color tables from [the numeric model](../web/canon.js). It does not ship a browser, camera firmware or a HEVC codec.

To build without installing tools or launching the app, run the PowerShell script directly.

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
