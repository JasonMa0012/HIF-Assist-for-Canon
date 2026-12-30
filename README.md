**English** · [简体中文](docs/README.zh-CN.md) · [繁體中文](docs/README.zh-TW.md) · [日本語](docs/README.ja-JP.md) · [한국어](docs/README.ko-KR.md) · [Deutsch](docs/README.de-DE.md) · [Français](docs/README.fr-FR.md) · [Español](docs/README.es-ES.md)

# HIF Assist for Canon

Convert straight-out-of-camera Canon **HDR PQ HEIF** photos (`.HIF`) to SDR using Canon’s **HDR View Assist** as the color reference.

> **For personal study and research.** Starting with v0.1.4, the [PolyForm Noncommercial License 1.0.0](LICENSE) permits noncommercial use, modification and sharing under its terms. Commercial use requires separate permission.

**Algorithm** defaults to **Optimized** for smoother shadow gradation. Choose **Accurate** to reproduce Canon’s calculations. The setting applies to Canon previews and exports, including batches.

> To compare colors, set the camera’s screen brightness to the **default midpoint**.

**[Download for Windows x64 · v0.1.4](https://github.com/JasonMa0012/HIF-Assist-for-Canon/releases/download/v0.1.4/HIF-Assist-for-Canon-v0.1.4-win-x64.zip)**

Windows 10 (2004+) / 11 · .NET Framework 4.8+

Unzip the package and open `HIF Assist for Canon.exe`. Reading HIF requires the [Microsoft HEVC extension](https://support.microsoft.com/en-us/windows/apps/photos/photos-app-video-editor-error-can-t-view-this-file-type), which may cost extra.

1. Choose your camera model and drop in your photos.
2. Use **Compare** to check the original PQ image against the SDR preview.
3. Click **Export** to save 10-bit HEIF by default, or choose 8-bit HEIF, JPG or PNG. A batch waits until you click **Export all**.

![PQ and SDR comparison](docs/comparison-en.png)

Photos stay on your PC. Exported files can include GPS data. HEIF encoding options depend on your hardware and drivers.

To build from source, run [`_Init.bat`](_Init.bat) once, then use [`_Build_And_Run.bat`](_Build_And_Run.bat) to rebuild and launch the app.

Independent software. The color model has not been verified against every camera display. [Color tests](tests/canon.md) · [Build](docs/BUILD.md) · [Developer guide in Chinese](MD/README.md)
