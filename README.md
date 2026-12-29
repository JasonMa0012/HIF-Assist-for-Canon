**English** · [简体中文](docs/README.zh-CN.md) · [繁體中文](docs/README.zh-TW.md) · [日本語](docs/README.ja-JP.md) · [한국어](docs/README.ko-KR.md) · [Deutsch](docs/README.de-DE.md) · [Français](docs/README.fr-FR.md) · [Español](docs/README.es-ES.md)

# HIF Assist for Canon

Convert straight-out-of-camera Canon **HDR PQ HEIF** photos (`.HIF`) to SDR. The goal is to reproduce the colors you see with **HDR View Assist** on your camera.

**[Download for Windows x64 · v0.1.1](https://github.com/JasonMa0012/HIF-Assist-for-Canon/releases/download/v0.1.1/HIF-Assist-for-Canon-v0.1.1-win-x64.zip)**

Windows 10 (2004+) / 11 · .NET Framework 4.8+

Unzip the package and open `HIF Assist for Canon.exe`. Reading HIF requires the [Microsoft HEVC extension](https://support.microsoft.com/en-us/windows/apps/photos/photos-app-video-editor-error-can-t-view-this-file-type), which may cost extra.

1. Choose your camera model and drop in your photos.
2. Use **Compare** to check the original PQ image against the SDR preview.
3. Click **Export** to save 10-bit HEIF by default, or choose 8-bit HEIF, JPG or PNG. A batch waits until you click **Export all**.

![PQ and SDR comparison](docs/comparison-en.png)

Photos stay on your PC. Exported files can include GPS data. HEIF encoding options depend on your hardware and drivers.

Independent software. The color model has not been verified against every camera display. [Color tests](tests/canon.md) · [Build](docs/BUILD.md) · [MIT](LICENSE)
