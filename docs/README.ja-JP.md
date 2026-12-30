[English](../README.md) · [简体中文](README.zh-CN.md) · [繁體中文](README.zh-TW.md) · **日本語** · [한국어](README.ko-KR.md) · [Deutsch](README.de-DE.md) · [Français](README.fr-FR.md) · [Español](README.es-ES.md)

# HIF Assist for Canon

キヤノンのカメラで撮影した **HDR PQ HEIF** 写真（`.HIF`）を、カメラの **HDR ビューアシスト** の色を基準に SDR に変換します。

> **個人の学習・研究向けのプロジェクトです。** v0.1.4 以降は [PolyForm Noncommercial License 1.0.0](../LICENSE) の条件に従い、非商用での利用・改変・再配布が可能です。商用利用には別途許可が必要です。

「アルゴリズム」の既定値は **「最適化」** です。キヤノンの色を保ちながら暗部の階調を滑らかにします。キヤノンの演算結果を再現するには **「正確」** を選びます。キヤノンのカーブを使うプレビュー、個別書き出し、一括書き出しに適用されます。

> 色を比べるときは、カメラの画面の明るさを**初期設定の中央**に合わせてください。

**[Windows x64 版をダウンロード · v0.1.4](https://github.com/JasonMa0012/HIF-Assist-for-Canon/releases/download/v0.1.4/HIF-Assist-for-Canon-v0.1.4-win-x64.zip)**

Windows 10 (2004+) / 11 · .NET Framework 4.8+

ZIP をすべて展開し、`HIF Assist for Canon.exe` を起動します。HIF の読み込みには [Microsoft HEVC ビデオ拡張機能](https://support.microsoft.com/ja-jp/windows/apps/photos/photos-app-video-editor-error-can-t-view-this-file-type) が必要です。有料の場合があります。

1. カメラの機種を選び、写真をドラッグします。
2. 「比較」で元の PQ と SDR のプレビューを確認します。
3. 書き出し形式は既定で 10 ビット HEIF です。8 ビット HEIF、JPG、PNG も選べます。複数の写真は「すべて書き出す」を押すと変換が始まります。

![PQ と SDR の比較](comparison-en.png)

写真は PC 内で処理され、GPS 情報が残る場合があります。HEIF の設定は機器とドライバーによって異なります。

ソースからビルドする場合は、最初に [`_Init.bat`](../_Init.bat) を実行します。以降は [`_Build_And_Run.bat`](../_Build_And_Run.bat) でビルドして起動できます。

独立開発のツールです。全機種の画面との一致は検証していません。 [色の検証](../tests/canon.md) · [ビルド](BUILD.md) · [開発者向け資料（中国語）](../MD/README.md)
