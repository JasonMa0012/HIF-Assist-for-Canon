**English** · [简体中文](docs/README.zh-CN.md) · [繁體中文](docs/README.zh-TW.md) · [日本語](docs/README.ja-JP.md) · [한국어](docs/README.ko-KR.md) · [Deutsch](docs/README.de-DE.md) · [Français](docs/README.fr-FR.md) · [Español](docs/README.es-ES.md)

# HIF Assist for Canon

Convert straight-out-of-camera Canon **HDR PQ HEIF** photos (`.HIF`) to SDR using Canon’s **HDR View Assist** as the color reference.

> **Commercial use is prohibited.** This project is intended for personal study and research. Noncommercial use, modification and redistribution are permitted under the [PolyForm Noncommercial License 1.0.0](LICENSE).

**[Download the Windows x64 ZIP from the latest release](https://github.com/JasonMa0012/HIF-Assist-for-Canon/releases/latest)**

Windows 10 (2004+) / 11 · .NET Framework 4.8+

Unzip the package and open `HIF Assist for Canon.exe`. Reading HIF requires the [Microsoft HEVC extension](https://support.microsoft.com/en-us/windows/apps/photos/photos-app-video-editor-error-can-t-view-this-file-type), which may cost extra.

1. Choose your camera model and drop in your photos.
2. Use **Compare** to check the original PQ image against the SDR preview.
3. Click **Export** to save 10-bit HEIF by default, or choose 8-bit HEIF, JPG or PNG. A batch waits until you click **Export all**.

> To compare colors, set the camera’s screen brightness to the **default midpoint**.

Photos are processed on your PC. Exported files retain the original photo’s EXIF and XMP metadata, which may include GPS coordinates. HEIF encoding options depend on your hardware and drivers.

![PQ and SDR comparison](docs/comparison-en.png)

To build from source, run [`_Init.bat`](_Init.bat) once, then use [`_Build_And_Run.bat`](_Build_And_Run.bat) to rebuild and launch the app.

Independent software. The color model has not been verified against every camera display. [Color tests](tests/canon.md) · [Build](docs/BUILD.md) · [Developer guide in Chinese](MD/README.md)
