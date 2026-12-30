[English](../README.md) · [简体中文](README.zh-CN.md) · [繁體中文](README.zh-TW.md) · [日本語](README.ja-JP.md) · [한국어](README.ko-KR.md) · [Deutsch](README.de-DE.md) · **Français** · [Español](README.es-ES.md)

# HIF Assist for Canon

Convertissez en SDR les photos **HEIF HDR PQ** (`.HIF`) issues de votre appareil Canon en prenant pour référence les couleurs de l’**aide à l’affichage HDR** du boîtier.

> **Toute utilisation commerciale est interdite.** Ce projet est destiné à l’étude et à la recherche à titre personnel. La [PolyForm Noncommercial License 1.0.0](../LICENSE) autorise l’utilisation, la modification et la redistribution à des fins non commerciales selon ses conditions.

**[Télécharger le ZIP pour Windows x64 sur la page de la dernière version](https://github.com/JasonMa0012/HIF-Assist-for-Canon/releases/latest)**

Windows 10 (2004+) / 11 · .NET Framework 4.8+

Décompressez toute l’archive et lancez `HIF Assist for Canon.exe`. La lecture des fichiers HIF nécessite [l’extension HEVC de Microsoft](https://support.microsoft.com/fr-fr/windows/apps/photos/photos-app-video-editor-error-can-t-view-this-file-type), parfois payante.

1. Choisissez le modèle de votre appareil et déposez vos photos dans la fenêtre.
2. Cliquez sur **Comparer** pour voir l’original PQ et l’aperçu SDR.
3. Le format par défaut est HEIF 10 bits. Vous pouvez aussi choisir HEIF 8 bits, JPG ou PNG. Pour un lot, la conversion démarre avec **Tout exporter**.

> Pour comparer les couleurs, réglez la luminosité de l’écran du boîtier sur le **niveau médian par défaut**.

Les photos sont traitées sur votre PC. Les fichiers exportés conservent les métadonnées EXIF et XMP de la photo d’origine, qui peuvent inclure des coordonnées GPS. Les options HEIF dépendent du matériel et des pilotes.

![Comparaison PQ et SDR](comparison-en.png)

Pour compiler à partir des sources, exécutez [`_Init.bat`](../_Init.bat) une fois, puis [`_Build_And_Run.bat`](../_Build_And_Run.bat) pour recompiler et lancer l’application.

Outil indépendant. Le rendu n’a pas été vérifié sur tous les écrans des appareils Canon. [Tests de couleur](../tests/canon.md) · [Compilation](BUILD.md) · [Documentation de développement en chinois](../MD/README.md)
