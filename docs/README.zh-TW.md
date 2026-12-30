[English](../README.md) · [简体中文](README.zh-CN.md) · **繁體中文** · [日本語](README.ja-JP.md) · [한국어](README.ko-KR.md) · [Deutsch](README.de-DE.md) · [Français](README.fr-FR.md) · [Español](README.es-ES.md)

# HIF Assist for Canon

將 Canon 相機直出的 **HDR PQ HEIF** 相片（`.HIF`）轉成 SDR，色彩以 Canon 相機的 **「HDR 檢視輔助」** 為參考。

> **本專案供個人學習與研究。** 自 v0.1.4 起採用 [PolyForm Noncommercial License 1.0.0](../LICENSE)，允許依授權條款進行非商業使用、修改與散布。商業使用須另行取得授權。

「轉換設定 → 演算法」中預設選用 **「已最佳化」**，保留 Canon 色彩並提升暗部精度。選擇 **「準確」** 可精確重現 Canon 原廠計算結果。設定適用於 Canon 曲線的預覽、單張及批次匯出。

> 比對色彩時，請將相機螢幕亮度設為**預設的中間值**。

**[下載 Windows x64 可攜版 · v0.1.4](https://github.com/JasonMa0012/HIF-Assist-for-Canon/releases/download/v0.1.4/HIF-Assist-for-Canon-v0.1.4-win-x64.zip)**

Windows 10 (2004+) / 11 · .NET Framework 4.8+

完整解壓縮後執行 `HIF Assist for Canon.exe`。讀取 HIF 需要 [Microsoft HEVC 視訊擴充功能](https://support.microsoft.com/zh-tw/windows/apps/photos/photos-app-video-editor-error-can-t-view-this-file-type)，可能需另購。

1. 選擇相機型號，拖入相片。
2. 按「比較」，拖動分隔線檢視原始 PQ 與 SDR 效果。
3. 按「匯出」。預設輸出 10 位元 HEIF，也可選 8 位元 HEIF、JPG 或 PNG。多張相片會在按「全部匯出」後才開始轉換。

![PQ 與 SDR 比較](comparison-en.png)

相片只在本機處理。匯出檔案可能保留 GPS 資訊。HEIF 編碼選項取決於硬體與驅動程式。

從原始碼執行時，先執行 [`_Init.bat`](../_Init.bat) 安裝缺少的工具並完成首次建置。之後執行 [`_Build_And_Run.bat`](../_Build_And_Run.bat) 即可重新建置並啟動程式。

本工具為獨立開發，尚未逐一核對各機型的顯示效果。 [色彩驗證](../tests/canon.md) · [建置](BUILD.md) · [開發文件（簡體中文）](../MD/README.md)
