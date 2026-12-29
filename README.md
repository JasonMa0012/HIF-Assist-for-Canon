# HIF Assist for Canon

将佳能相机拍摄的 HDR PQ 照片（`.HIF`）转换为适合普通屏幕的 SDR 照片。默认输出 **10 位 HEIF**，也能批量导出 JPG 和 PNG。支持 18 款机型预设、20 组查看帮助曲线、Windows 系统渲染、左右对比和全图 RGB 直方图。照片只在本机处理。

**[下载 0.1.0 · Windows x64 便携版](https://github.com/JasonMa0012/HIF-Assist-for-Canon/releases/download/v0.1.0/HIF-Assist-for-Canon-v0.1.0-win-x64.zip)** · [版本说明](https://github.com/JasonMa0012/HIF-Assist-for-Canon/releases/tag/v0.1.0) · [MIT 许可](LICENSE)

![HIF Assist for Canon 深色界面](docs/interface.png)

## 快速开始

1. 使用 Windows 10 2004 或更高版本、Windows 11 x64 和 .NET Framework 4.8 或更高版本。解压便携包，保留同目录下的 `PQ.Native.dll` 和 `LICENSE`，双击 **HIF Assist for Canon.exe**。
2. 如提示 HEVC 缺失，请点击「输出设置」旁的「编码器安装指南」，或查看[微软官方教程的选项 1](https://support.microsoft.com/zh-cn/windows/apps/photos/photos-app-video-editor-error-can-t-view-this-file-type)，从 Microsoft Store 安装 HEIF 图像扩展和 HEVC 视频扩展。HEVC 扩展可能需要购买。重新启动本工具以检测组件。
3. 选择机型，拖入一张 HIF 预览，或拖入多张照片排队。选好文件格式、位深和目标文件夹后点击「导出」。

读取 HIF 需要可用的微软 HEVC 解码组件。HEIF 导出还需要本机编码器支持所选位深和采样。即使已经安装扩展，显卡和驱动仍可能限制输出格式。若能解码但缺少合适的 HEVC 编码器，可改用 JPG 或 PNG。Windows 系统预览还需要 HEIF 图像扩展和相应系统接口。

| 输出格式 | 位深 | 质量和压缩 | 适合用途 |
|---|---|---|---|
| HEIF（默认） | **10 位**，可选 8 位 | 紧凑、标准、高质量，另可选择色度采样 | 保留原片位深和 HEIF 附加数据 |
| JPG | **8 位** | 质量 10%–100% 分档，默认 92% | 分享和兼容旧设备 |
| PNG | **16 位**，可选 8 位 | 无损压缩 0、1、6、9 档，默认 6 | 保留色调映射后的像素以便继续编辑 |

输入照片均为 10 位。PNG 使用 16 位通道保存 10 位结果，避免先降为 8 位，实际色彩精度仍取决于源图和渲染方式。压缩档控制滤波和 DEFLATE 压缩强度，像素保持一致。JPG、HEIF 采用有损压缩，文件大小随内容和编码器变化。

[商店上架及 MSIX 打包](docs/STORE.md) · [隐私政策草稿](docs/PRIVACY.md) · [虚拟机复验](docs/VM.md)

## 转换与导出

1. 选择相机，默认 EOS R5 Mark II。自动模式按机型选类型，按照片 MakerNote 的峰值码值选曲线。手动模式支持指定类型、峰值或 Windows 系统渲染。
2. 拖入照片或文件夹，也可以点「选择照片」「选择文件夹」。支持 HIF、HEIF、HEIC 中的 10 位 BT.2020 PQ 静态主图或网格，要求 nclx 9/16/9。读取全范围及视频范围 4:2:0、4:2:2 和 4:4:4，实际支持取决于解码器。
3. 「对比」默认左侧原始 PQ、右侧当前输出。拖动分隔手柄或选中画布后使用左右方向键。左右菜单可独立选择 Type 1、2、3 或系统渲染。佳能曲线共用右侧设置的峰值，自动模式取当前照片的值。峰值为 769 时 Type 3 不可用。对比只影响预览和直方图，导出始终使用右侧设置。曲线图横轴为 PQ 输入、纵轴为 SDR 输出，均为 0–1023 的内部码值。
4. **多张只加入队列，点击「导出全部」后才读取和转换。** 每张完成后立即在目标目录写入独立临时文件，写完再改名，接着释放图像处理缓冲并读取下一张。暂停在当前照片结束后生效。取消保留已完成的文件。单张出错时其余照片继续处理。再次导出会从头处理队列。
5. 「源文件夹」分别保存到每张照片旁边。「指定文件夹」默认使用本批第一张照片的目录，点击路径可另选目录。手动选定的路径在本次会话中保留。重名时追加 `_2`、`_3` 等，保留原文件。

![手动模式下对比 Type 1 和 Type 2，两侧使用同一峰值的合成 HDR PQ 色卡](docs/comparison.png)

默认命名模板是 `{name}_SDR`，扩展名随格式切换为 `.heif`、`.jpg` 或 `.png`。点击加号插入参数，例如 `{name}_{camera}_{curve}_{peak}_{n}`。

| 参数 | 含义 |
|---|---|
| `{name}` | 去掉扩展名的原文件名 |
| `{camera}` | 自动模式选定的机型，手动模式优先使用原片机型 |
| `{curve}` | Type1、Type2、Type3、Direct2D 或 Explorer |
| `{peak}` | 实际使用的峰值码值，Windows 模式为 NA |
| `{n}` | 从 001 开始的序号 |

支持简体中文、繁体中文、英语、日语、韩语、德语、法语、西班牙语。语言和明暗主题默认跟随系统，也可在右上角手动设置。

## 编码与并行

启动时检查当前用户的微软 HEVC 扩展、[PackageStatus](https://learn.microsoft.com/uwp/api/windows.applicationmodel.packagestatus) 的 LicenseIssue 与 VerifyIsOK，以及对应的 Media Foundation 解码器能否激活。校验失败就停用转换。编码端逐项试编码，核对实际码流的位深和色度采样。应用不附带 HEVC 编解码器、相机固件、佳能组件或厂商 LUT。系统状态检查不能替代对产品分发或专利许可的评估。

不可用的位深、采样格式、编码器和 Windows 渲染选项会置灰并说明原因。切换位深时按相应位深的实测结果更新。若当前 CPU、GPU 或指定设备不支持所需格式，可先将编码器切回「自动」，再选择本机支持的色度采样。

- **色度采样**优先 10 位 4:2:2。若本机没有通过测试的 4:2:2 编码器且 GPU 支持 10 位 4:2:0，自动选 GPU 4:2:0 并提示。还可选 4:4:4。手动指定 CPU 或具体设备时尊重选择。没有符合要求的编码器会禁用导出。
- **编码器**可选自动、CPU、GPU 或检测到的具体编码器。自动时在同一采样、质量下用合成图块预热并测试可用提供程序，按每块耗时选择最快的实测组合。只在当前进程内缓存结果。驱动、负载和照片内容会影响实际性能。
- **编码质量**分紧凑、标准和高质量，默认标准。向系统编码器请求的 QP 分别为 18、12、6，并提供质量提示。部分驱动会自行决定如何应用请求。三档均为有损编码，采样与压缩质量分别设置。
- **并行度**自动时，前一个数字是解码、颜色计算、直方图的线程上限，HEIF 的后一个数字是试编码选出的图块并行度。手动可选 1 至本机逻辑处理器数，上限 16。GPU 编码复用同一个硬件会话，颜色打包可并行。驱动内部线程由驱动管理。JPG 由 Windows GDI+ 编码，PNG 使用 .NET DeflateStream。

## 色彩和限制

- 构建时由 [JS 参考模型](web/canon.js) 生成数值表并压缩嵌入 EXE，原生实现按相同顺序做单精度运算。20 组曲线各 262144 个合成像素、两张 4476 万像素 R5 Mark II 原片的编码前 RGB10 与参考值逐项一致。机型默认值参考佳能短片组件的选择规则，尚未逐台对照静态照片回放。详见[机型依据和精度验证](tests/canon.md)。
- **Windows Direct2D** 用 WIC 读取 HDR 图像，直接调用系统 [HDR Tone Map](https://learn.microsoft.com/en-us/windows/win32/direct2d/hdr-tone-map-effect)、白电平调整和 sRGB 色彩管理。优先硬件，必要时使用系统 WARP。灰阶曲线也由系统效果生成。此路径不保证复现微软「照片」应用的所有显示处理或特定显示器的观感。
- **Windows 资源管理器** 使用当前注册的 HIF [IThumbnailProvider](https://learn.microsoft.com/en-us/windows/win32/api/thumbcache/nf-thumbcache-ithumbnailprovider-getthumbnail) 请求原始尺寸图像。仅接受正确尺寸，返回 8 位颜色后扩展至 10 位，不增加精度。该接口不返回曲线，面板不绘制推测曲线。文件管理器的缩放和缓存可能造成差异。两种系统模式都不使用实测拟合曲线。
- 预览画布为 8 位。原始 PQ 展示码值，不能代表 HDR 屏幕亮度。RGB 直方图统计整幅编码前的 10 位像素，每通道 256 桶。HEIF 导出保留原片像素方向和显示尺寸，主图使用 BT.709 原色和矩阵、sRGB 传递函数、全范围 nclx 1/13/1。
- **照片可能包含 GPS 和序列号，分享前请检查。** 三种格式均保留文件创建和修改时间。HEIF 复制 Exif、MakerNote、XMP、IPTC、缩略图、辅助项目等的原始载荷及关联，替换主图的网格、编码参数与 HDR 色彩信号。原始缩略图可能仍显示 HDR 色彩。
- JPG 和 PNG 保存转正后的像素，携带主图 Exif（含 MakerNote）和 XMP，校正方向和尺寸。HEIF 专属辅助项目和关联无法跨格式照搬。JPG 单个 APP1 元数据块超过约 64 KiB 时会提示改用 PNG 或 HEIF。文件系统权限、备用数据流、外部伴随文件及数字签名有效性不在复制范围内。
- 单张上限 512 MiB、1 亿像素、单边 32768、4096 个图块。大图和大批次需要充足内存。部分系统无法打开 10 位 4:2:2 或 4:4:4 HEIF。

## 构建与复验

在 Windows x64 安装 Visual Studio C++ 桌面工具、Windows SDK、.NET SDK 和 Node.js。应用使用 Windows Forms 和 x64 C++ DLL。构建不依赖 WebView2、浏览器或单独下载的编解码器。仓库中的网页文件保留用于旧版对照，当前程序入口是 [native/Studio.cs](native/Studio.cs)。第一条命令生成 `dist/HIF-Assist-for-Canon.zip`，第二条可选，用于验证商店打包。

```powershell
.\build\windows.ps1
.\build\store.ps1
```

完整本机测试还需 Python 3.10+、NumPy、PyAV、Pillow、pillow-heif、可用的 ExifTool 和本机 HEVC 转换能力。脚本优先使用项目的 `.venv` 及 `.tools\node_modules\exiftool-vendored.exe`，也可通过 `-Python` 和 `-ExifTool` 指定。只在测试目录内生成附加 GPS、XMP 的合成样本和原片副本。

```powershell
.\build\test.ps1
# 可选，增加真实机身样片
.\build\test.ps1 -Photos 'D:\samples\landscape.HIF','D:\samples\portrait.HIF'
```

- 构建发布版和独立测试版，检查数值模型、原生文件解析、拖放和延迟导出、重名保护、错误恢复、对比、直方图、编码设置、主题与多语言。在 `tmp\tests\` 的独立子目录保存原生测试 JSON、截图、源片副本和输出，这些文件可能包含隐私。
- 用 ExifTool 比对拍摄信息，独立核对非主图项目哈希和引用，以 WIC、pillow-heif、PyAV 检查方向、颜色和真实位深。另覆盖 8 种方向和 3 种采样组合的像素排列。实际可用编码格式由机器决定。
- 运行缺少 HEVC 的模拟及真实能力测试，用 MakeAppx 打包并解包比对，生成 `dist\HIF-Assist-for-Canon-guest.zip`。本机执行只标记为 Local，干净虚拟机必须另行执行 [Guest 测试](docs/VM.md)。

## 许可

本项目采用 [MIT 许可](LICENSE)。HIF Assist for Canon 是独立开发的工具，与佳能没有隶属关系。Windows 系统组件、编解码器和第三方商标由各自的权利人提供。
