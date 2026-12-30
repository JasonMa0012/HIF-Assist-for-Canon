[English](../README.md) · [简体中文](README.zh-CN.md) · [繁體中文](README.zh-TW.md) · [日本語](README.ja-JP.md) · **한국어** · [Deutsch](README.de-DE.md) · [Français](README.fr-FR.md) · [Español](README.es-ES.md)

# HIF Assist for Canon

캐논 카메라의 **HDR 보기 지원** 색상을 기준으로 **HDR PQ HEIF** 사진(`.HIF`)을 SDR로 변환합니다.

> **상업적 이용을 금지합니다.** 개인 학습과 연구를 위한 프로젝트입니다. [PolyForm Noncommercial License 1.0.0](../LICENSE) 조건에 따라 비상업적 이용, 수정 및 재배포가 가능합니다.

**[최신 릴리스 페이지에서 Windows x64용 ZIP 다운로드](https://github.com/JasonMa0012/HIF-Assist-for-Canon/releases/latest)**

Windows 10 (2004+) / 11 · .NET Framework 4.8+

ZIP 파일을 모두 풀고 `HIF Assist for Canon.exe`를 실행하세요. HIF 파일을 읽으려면 [Microsoft HEVC 비디오 확장](https://support.microsoft.com/ko-kr/windows/apps/photos/photos-app-video-editor-error-can-t-view-this-file-type)이 필요하며 별도 비용이 들 수 있습니다.

1. 카메라 기종을 선택하고 사진을 끌어다 놓으세요.
2. **비교**에서 원본 PQ와 SDR 미리 보기를 확인하세요.
3. 기본 출력은 10비트 HEIF이며 8비트 HEIF, JPG, PNG도 선택할 수 있습니다. 여러 장은 **모두 내보내기**를 누르면 변환됩니다.

> 색상을 비교할 때는 카메라 화면 밝기를 **기본값인 중간 단계**로 설정하세요.

사진은 PC에서만 처리됩니다. 내보낸 파일에는 원본 사진의 EXIF, XMP 등 메타데이터가 유지되며 GPS 위치 정보가 포함될 수 있습니다. HEIF 인코딩 옵션은 하드웨어와 드라이버에 따라 달라집니다.

![PQ 및 SDR 비교](comparison-en.png)

소스에서 빌드하려면 처음에 [`_Init.bat`](../_Init.bat)를 한 번 실행하세요. 이후에는 [`_Build_And_Run.bat`](../_Build_And_Run.bat)로 빌드하고 앱을 실행할 수 있습니다.

독립 개발 도구이며 모든 기종의 화면과 일치하는지 확인하지는 않았습니다. [색상 검증](../tests/canon.md) · [빌드](BUILD.md) · [개발 문서(중국어)](../MD/README.md)
