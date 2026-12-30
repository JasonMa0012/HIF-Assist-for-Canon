[English](../README.md) · **简体中文** · [繁體中文](README.zh-TW.md) · [日本語](README.ja-JP.md) · [한국어](README.ko-KR.md) · [Deutsch](README.de-DE.md) · [Français](README.fr-FR.md) · [Español](README.es-ES.md)

# HIF Assist for Canon

将佳能相机直出的 **HDR PQ HEIF** 照片（`.HIF`）转换为 SDR，色彩以佳能机内的 **「HDR 查看助手」** 为参考。

> **本项目面向个人学习与研究。** 自 v0.1.4 起采用 [PolyForm Noncommercial License 1.0.0](../LICENSE)，允许按许可条款非商业使用、修改和分发。商业使用须另行取得授权。

「转换设置 → 算法」中默认选择 **「已优化」**，保留佳能色彩并提升暗部精度。选择 **「准确」** 可严格复现佳能原厂计算结果。设置适用于佳能曲线的预览、单张和批量导出。

> 对比颜色时，请将相机屏幕亮度设为**默认的中间值**。

**[下载 Windows x64 便携版 · v0.1.4](https://github.com/JasonMa0012/HIF-Assist-for-Canon/releases/download/v0.1.4/HIF-Assist-for-Canon-v0.1.4-win-x64.zip)**

Windows 10 (2004+) / 11 · .NET Framework 4.8+

完整解压后运行 `HIF Assist for Canon.exe`。读取 HIF 需要[微软 HEVC 视频扩展](https://support.microsoft.com/zh-cn/windows/apps/photos/photos-app-video-editor-error-can-t-view-this-file-type)，可能需另购。

1. 选择相机型号，拖入照片。
2. 点击「对比」，拖动分隔线查看原始 PQ 和 SDR 效果。
3. 点击「导出」。默认输出 10 位 HEIF，也可选 8 位 HEIF、JPG 或 PNG。多张照片在点击「导出全部」后才开始转换。

![「按机型」模式下的原始 PQ 与默认 SDR 转换效果对比](comparison.png)

照片只在本机处理。导出文件可能保留 GPS 信息。HEIF 编码选项取决于硬件和驱动。

从源码运行时，先双击根目录的 [`_Init.bat`](../_Init.bat) 补齐编译工具并完成首次构建。之后双击 [`_Build_And_Run.bat`](../_Build_And_Run.bat) 即可编译并启动软件。

本工具由独立开发者制作，尚未逐款机型核对机身显示效果。 [色彩验证](../tests/canon.md) · [构建](BUILD.md) · [开发文档](../MD/README.md)
