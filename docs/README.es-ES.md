[English](../README.md) · [简体中文](README.zh-CN.md) · [繁體中文](README.zh-TW.md) · [日本語](README.ja-JP.md) · [한국어](README.ko-KR.md) · [Deutsch](README.de-DE.md) · [Français](README.fr-FR.md) · **Español**

# HIF Assist for Canon

Convierte a SDR las fotos **HEIF HDR PQ** (`.HIF`) capturadas con una cámara Canon tomando como referencia los colores de la **ayuda de visualización HDR** de la cámara.

> **Para el estudio y la investigación a título personal.** A partir de la versión v0.1.4, la [PolyForm Noncommercial License 1.0.0](../LICENSE) permite el uso, la modificación y la distribución sin fines comerciales según sus condiciones. El uso comercial requiere autorización adicional.

**Algoritmo** usa el modo **Optimizado** de forma predeterminada para mejorar la gradación de las sombras. Elige **Exacto** para reproducir los cálculos de Canon. El ajuste se aplica a las curvas Canon en la vista previa y en las exportaciones individuales y por lotes.

> Para comparar colores, ajusta el brillo de la pantalla de la cámara al **nivel medio predeterminado**.

**[Descargar para Windows x64 · v0.1.4](https://github.com/JasonMa0012/HIF-Assist-for-Canon/releases/download/v0.1.4/HIF-Assist-for-Canon-v0.1.4-win-x64.zip)**

Windows 10 (2004+) / 11 · .NET Framework 4.8+

Extrae todo el ZIP y abre `HIF Assist for Canon.exe`. La lectura de archivos HIF requiere la [extensión HEVC de Microsoft](https://support.microsoft.com/es-es/windows/apps/photos/photos-app-video-editor-error-can-t-view-this-file-type), que puede ser de pago.

1. Selecciona el modelo de cámara y arrastra las fotos a la ventana.
2. Usa **Comparar** para ver el original PQ junto a la vista previa SDR.
3. El formato predeterminado es HEIF de 10 bits. También puedes elegir HEIF de 8 bits, JPG o PNG. Para lotes, pulsa **Exportar todo**.

![Comparación de PQ y SDR](comparison-en.png)

Las fotos se procesan en tu PC. Las exportaciones pueden conservar datos GPS. Las opciones HEIF dependen del equipo y de los controladores.

Para compilar desde el código fuente, ejecuta [`_Init.bat`](../_Init.bat) una vez. Después, usa [`_Build_And_Run.bat`](../_Build_And_Run.bat) para volver a compilar y abrir la aplicación.

Herramienta independiente. Aún no se ha verificado el color en las pantallas de todos los modelos. [Pruebas de color](../tests/canon.md) · [Compilación](BUILD.md) · [Documentación de desarrollo en chino](../MD/README.md)
