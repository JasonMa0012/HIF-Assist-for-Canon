[English](../README.md) · [简体中文](README.zh-CN.md) · [繁體中文](README.zh-TW.md) · [日本語](README.ja-JP.md) · [한국어](README.ko-KR.md) · **Deutsch** · [Français](README.fr-FR.md) · [Español](README.es-ES.md)

# HIF Assist for Canon

Konvertiert **HDR-PQ-HEIF**-Fotos (`.HIF`) direkt aus Canon-Kameras in SDR. Die Farben orientieren sich an der kamerainternen **HDR-Anzeigehilfe** von Canon.

> **Die kommerzielle Nutzung ist untersagt.** Dieses Projekt dient dem persönlichen Lernen und Forschen. Die [PolyForm Noncommercial License 1.0.0](../LICENSE) erlaubt die Nutzung, Änderung und Weitergabe zu nichtkommerziellen Zwecken unter ihren Bedingungen.

**[ZIP für Windows x64 von der neuesten Release-Seite herunterladen](https://github.com/JasonMa0012/HIF-Assist-for-Canon/releases/latest)**

Windows 10 (2004+) / 11 · .NET Framework 4.8+

ZIP vollständig entpacken und `HIF Assist for Canon.exe` öffnen. Zum Lesen von HIF ist die ggf. kostenpflichtige [HEVC-Erweiterung von Microsoft](https://support.microsoft.com/de-de/windows/apps/photos/photos-app-video-editor-error-can-t-view-this-file-type) erforderlich.

1. Kameramodell auswählen und Fotos ins Fenster ziehen.
2. Unter **Vergleich** das PQ-Original mit der SDR-Vorschau vergleichen.
3. Standard ist HEIF mit 10 Bit. Alternativ stehen HEIF mit 8 Bit, JPG und PNG zur Wahl. Die Stapelverarbeitung startet mit **Alle exportieren**.

> Zum Farbvergleich die Displayhelligkeit der Kamera auf die **mittlere Stufe (Standardeinstellung)** stellen.

Fotos werden lokal auf Ihrem PC verarbeitet. Beim Export bleiben die EXIF- und XMP-Metadaten des Originals erhalten. Sie können GPS-Koordinaten enthalten. Die HEIF-Optionen hängen von Hardware und Treibern ab.

![Vergleich von PQ und SDR](comparison-en.png)

Zum Erstellen aus dem Quellcode einmal [`_Init.bat`](../_Init.bat) ausführen. Danach erstellt und startet [`_Build_And_Run.bat`](../_Build_And_Run.bat) die App.

Unabhängig entwickelt. Die Farbwiedergabe wurde noch nicht auf allen Kameradisplays geprüft. [Farbtests](../tests/canon.md) · [Build](BUILD.md) · [Entwicklerdokumentation auf Chinesisch](../MD/README.md)
