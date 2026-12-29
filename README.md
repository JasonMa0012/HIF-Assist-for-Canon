# HIF Assist for Canon

HIF Assist for Canon 是一款独立开发的 Windows 工具，可将佳能相机拍摄的 HDR PQ 照片批量转成 10 位 SDR HEIF。支持 18 款机型预设、20 组查看帮助曲线、Windows 系统渲染、左右对比及全图 RGB 直方图。

![HIF Assist for Canon 深色界面](docs/interface.png)

## 启动

从源码运行时先按下文[构建](#构建与复验)，再打开 `dist/HIF Assist for Canon/HIF Assist for Canon.exe`。如已取得便携包，完整解压 `HIF-Assist-for-Canon.zip`，双击 **HIF Assist for Canon.exe**。请保留同目录下的 `PQ.Native.dll`。

应用使用 **Windows Forms 和 Windows 原生控件**，图像引擎为 x64 C++ DLL。发布版只需这两个文件，照片在本机处理。使用 Windows 10 2004 或更高版本、Windows 11 x64、.NET Framework 4.8 或更高版本、可用的微软 HEVC 视频扩展和支持相应 10 位格式的本机编码器。Windows 系统预览还需要 HEIF 图像扩展和相应系统接口。

[商店上架及 MSIX 打包](docs/STORE.md) · [隐私政策草稿](docs/PRIVACY.md) · [虚拟机复验](docs/VM.md)

## 转换与导出

1. 选择相机，默认 EOS R5 Mark II。自动模式按机型选类型，按照片 MakerNote 的峰值码值选曲线。手动模式支持指定类型、峰值或 Windows 系统渲染。
2. 拖入照片或文件夹，也可以点「选择照片」「选择文件夹」。支持 HIF、HEIF、HEIC 中的 10 位 BT.2020 PQ 静态主图或网格，要求 nclx 9/16/9。读取全范围及视频范围 4:2:0、4:2:2 和 4:4:4，实际支持取决于解码器。
3. 单张可看大图、直方图和中性灰阶曲线。「对比」默认左侧原始 PQ、右侧当前输出，可分别替换为任意可用曲线。对比仅改变预览和对应直方图，导出始终使用右侧设置面板的曲线。
4. **多张只加入队列，点击「导出全部」后才读取和转换。** 每张完成后立即在目标目录写入独立临时文件，写完再改名，接着释放图像处理缓冲并读取下一张。暂停在当前照片结束后生效。取消保留已完成的文件。单张出错时其余照片继续处理。再次导出会从头处理队列。
5. 「源文件夹」分别保存到每张照片旁边。「指定文件夹」默认使用本批第一张照片的目录，点击路径可另选目录。手动选定的路径在本次会话中保留。点击「导出 HEIF」或「导出全部」写盘。重名时追加 `_2`、`_3` 等，保留原文件。

默认命名模板是 `{name}_SDR`，固定扩展名为 `.heif`。点击加号插入参数，例如 `{name}_{camera}_{curve}_{peak}_{n}`。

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

不可用的采样格式、编码器和 Windows 渲染选项会置灰并说明原因。若当前 CPU、GPU 或指定设备不支持所需的格式，可先将编码器切回「自动」，再选择本机支持的色度采样。

- **色度采样**优先 10 位 4:2:2。若本机没有通过测试的 4:2:2 编码器且 GPU 支持 10 位 4:2:0，自动选 GPU 4:2:0 并提示。还可选 4:4:4。手动指定 CPU 或具体设备时尊重选择。没有符合要求的编码器会禁用导出。
- **编码器**可选自动、CPU、GPU 或检测到的具体编码器。自动时在同一采样、质量下用合成图块预热并测试可用提供程序，按每块耗时选择最快的实测组合。只在当前进程内缓存结果。驱动、负载和照片内容会影响实际性能。
- **编码质量**分紧凑、标准和高质量，默认标准。向系统编码器请求的 QP 分别为 18、12、6，并提供质量提示。部分驱动会自行决定如何应用请求。三档均为有损编码，采样与压缩质量分别设置。
- **并行度**自动时，前一个数字是解码、颜色计算、直方图的线程上限，后一个是试编码选出的图块并行度。手动可选 1 至本机逻辑处理器数，上限 16，分别限制这几个阶段。GPU 编码复用同一个硬件会话，颜色打包可并行。驱动内部线程由驱动管理。

## 色彩和限制

- 构建时由 [JS 参考模型](web/canon.js) 生成数值表并压缩嵌入 EXE，原生实现按相同顺序做单精度运算。20 组曲线各 262144 个合成像素、两张 4476 万像素 R5 Mark II 原片的编码前 RGB10 与参考值逐项一致。机型默认值参考佳能短片组件的选择规则，尚未逐台对照静态照片回放。详见[机型依据和精度验证](tests/canon.md)。
- **Windows Direct2D** 用 WIC 读取 HDR 图像，直接调用系统 [HDR Tone Map](https://learn.microsoft.com/en-us/windows/win32/direct2d/hdr-tone-map-effect)、白电平调整和 sRGB 色彩管理。优先硬件，必要时使用系统 WARP。灰阶曲线也由系统效果生成。此路径不保证复现微软「照片」应用的所有显示处理或特定显示器的观感。
- **Windows 资源管理器** 使用当前注册的 HIF [IThumbnailProvider](https://learn.microsoft.com/en-us/windows/win32/api/thumbcache/nf-thumbcache-ithumbnailprovider-getthumbnail) 请求原始尺寸图像。仅接受正确尺寸，返回 8 位颜色后扩展至 10 位，不增加精度。该接口不返回曲线，面板不绘制推测曲线。文件管理器的缩放和缓存可能造成差异。两种系统模式都不使用实测拟合曲线。
- 预览画布为 8 位。原始 PQ 展示码值，不能代表 HDR 屏幕亮度。RGB 直方图统计整幅编码前的 10 位像素，每通道 256 桶。预览按方向转正，导出保留原片像素方向和显示尺寸，主图为 10 位 HEIF，BT.709 原色和矩阵、sRGB 传递函数、全范围 nclx 1/13/1。
- **导出保留原片内嵌元数据，包括 GPS 和序列号。** 直接复制 Exif、MakerNote、XMP、IPTC、缩略图、辅助项目等的原始载荷及关联，保留文件创建和修改时间。主图的网格、编码参数与 HDR 色彩信号会替换为相符的 SDR 描述。保留的原始缩略图可能仍显示 HDR 色彩，分享前请检查隐私。文件系统权限、备用数据流、外部伴随文件及数字签名有效性不在复制范围内。
- 单张上限 512 MiB、1 亿像素、单边 32768、4096 个图块。大图和大批次需要充足内存。部分系统无法打开 10 位 4:2:2 或 4:4:4 HEIF。

## 构建与复验

在 Windows x64 安装 Visual Studio C++ 桌面工具、Windows SDK、.NET SDK 和 Node.js。构建不依赖 WebView2、浏览器或单独下载的编解码器。仓库中的网页文件保留用于旧版对照，当前程序入口是 [native/Studio.cs](native/Studio.cs)。只分发打包后的内容。

```powershell
.\build\windows.ps1
.\build\store.ps1
```

完整本机测试还需 Python 3.10+、NumPy、PyAV、pillow-heif、可用的 ExifTool 和本机 HEVC 转换能力。脚本优先使用项目的 `.venv` 及 `.tools\node_modules\exiftool-vendored.exe`，也可通过 `-Python` 和 `-ExifTool` 指定。只在测试目录内生成附加 GPS、XMP 的合成样本和原片副本。

```powershell
.\build\test.ps1
# 可选，增加真实机身样片
.\build\test.ps1 -Photos 'D:\samples\landscape.HIF','D:\samples\portrait.HIF'
```

- 构建发布版和独立测试版，检查数值模型、原生文件解析、拖放和延迟导出、重名保护、错误恢复、对比、直方图、编码设置、主题与多语言。在 `tmp\tests\` 的独立子目录保存原生测试 JSON、截图、源片副本和输出，这些文件可能包含隐私。
- 用 ExifTool 比对拍摄信息，独立核对非主图项目哈希和引用，以 WIC、pillow-heif、PyAV 检查方向、颜色和真实位深。另覆盖 8 种方向和 3 种采样组合的像素排列。实际可用编码格式由机器决定。
- 运行缺少 HEVC 的模拟及真实能力测试，用 MakeAppx 打包并解包比对，生成 `dist\HIF-Assist-for-Canon-guest.zip`。本机执行只标记为 Local，干净虚拟机必须另行执行 [Guest 测试](docs/VM.md)。
