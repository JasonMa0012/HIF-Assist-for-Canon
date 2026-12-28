# PQ Studio

在浏览器中把佳能 HDR PQ 照片转换成 **10 位 SDR HEIF**，保留 HDR 查看帮助的色彩观感。支持单张预览与整批处理。解码、颜色变换、编码和 ZIP 打包都在本机完成，不需要账户、上传服务、佳能软件或浏览器插件。

## 使用

打开 [index.html](index.html)。如果拿到的是网站压缩包，先完整解压，保留 `web/` 目录。建议使用新版桌面 Edge 或 Chrome。

1. 在「按机型」里选择相机。默认 EOS R5 Mark II。也可以切到「手动」，从佳能的 20 组类型及峰值组合、Windows 照片或资源管理器缩略图映射中选择。
2. 选择画质。需要直接写盘时，先点「选择输出文件夹」。不支持此功能的浏览器仍可下载文件。
3. 拖入照片或文件夹，也可以点「选择照片」「选择文件夹」。仅导入扩展名为 HIF、HEIF、HEIC 的文件。
4. 单张显示大图、原始 PQ 和转换后 RGB 直方图、中性灰阶曲线。切换「对比」可拖动分隔线。点「导出 HEIF」保存。多张自动进入队列逐张转换，隐藏预览和图表。可暂停、继续、单独下载或保存 ZIP。

暂停会中止正在转换的那张，继续时从该张重新开始。批次暂停或结束后，修改设置并确认重新转换才会替换现有结果。下载前不要关闭或刷新页面。输出采用 `原文件名_SDR10.heic`，批内重名或目标目录已存在同名文件时追加编号。不同子目录中的照片合并到一个输出目录。

## 颜色与格式

| 项目 | 行为 |
|---|---|
| 输入 | HEVC 静态主图或网格，BT.2020 PQ、nclx 9/16/9、10 位，支持 4:2:0、4:2:2、4:4:4。视频范围先展开到全范围 |
| 佳能模式 | 通过测量独立重建颜色计算。先生成 12 位 RGB，再量化至 10 位。自动模式按选定机型决定类型，按每张原片的 MakerNote 决定峰值 |
| Windows 模式 | 模拟 Windows 照片的 SDR 显示或资源管理器缩略图的平均颜色。两者在暗部编码上有差别 |
| 高保真，默认 | 4:4:4，HEVC 无损编码 Y′CbCr。RGB 与 Y′CbCr 互转仍有舍入 |
| 标准 | 4:2:2，HEVC 有损压缩，体积较小。细小彩色边缘可能出现差异 |
| 输出 | 全尺寸 10 位 HEIC，sRGB 传递函数、BT.709 原色和矩阵，nclx 1/13/1 全范围。按方向转正，不复制 EXIF、位置、旧缩略图及 HDR 标签 |

预览使用 8 位显示画布，直方图按整幅 10 位 RGB 归入每通道 256 个区间。输入图显示原始 PQ 码值，不能代表 HDR 显示器的实际亮度。输出预览、直方图都取自编码前。曲线描述中性灰阶，彩色像素还会经过色域和色度变换。页面不对显示器做光学校准。

### 精度与适用范围

- R5 Mark II 的 Type 3 候选观感已由机主对照机身和参考级显示器确认。网页以佳能 Cinema EOS 组件的 CPU 结果作为数值基准。机内静态照片回放代码的实现细节仍未确认。DPP 普通 SDR 导出没有用作校准目标。
- 支持 18 个机型选项。机型默认值参考佳能桌面软件的短片处理规则，较早的机型选 Type 1，较新的选 Type 3。其他机型的静态回放观感尚未逐一实测。优先使用 MakerNote `0x404B` 的有效峰值码值，缺失或不支持时回退到 721。峰值 769 没有 Type 3 组合，自动模式保留峰值并改用 Type 1。详见[机型依据和复验方法](tests/canon.md)。
- 20 组佳能参数各 262,144 个合成像素与原厂 CPU 组件比较，量化前的 12 位 RGB 最大通道差为 0。两张 4476 万像素横竖原片，网页编码前的 10 位 RGB 均逐值一致。高保真成片经独立解码后，Y′CbCr 逐值一致，RGB 最大差 1 个 10 位码值。
- Windows 模式以系统 Direct2D HDR 色调映射和本机实测为依据。两种模式在随机色块上与系统软件渲染参考的最大差为 1 个 10 位码值。实拍样片相对 2048 像素 Shell 缩略图平均差约 0.50/255，相对照片窗口截图约 1.88/255。缩放、缓存、系统版本与显示配置会影响结果，未单独测量资源管理器预览窗格。
- 只处理普通未受保护的静态图像。每张最多 512 MiB、1 亿像素、单边 32768 像素、4096 个图块。高像素照片需要充足内存。批量下载会让浏览器暂存成片，约 1.5 GB 自动分成多个独立 ZIP。大批量建议预先选择输出文件夹，处理一张写入一张。部分设备的看图软件不支持 10 位 4:4:4 或 4:2:2 HEIC。

## 静态发布

直接部署 `index.html` 和完整的 `web/`，或者使用以下命令生成可发布的 `dist/PQ-Studio.zip`。请只部署压缩包里的内容。使用 HTTPS 可启用部分浏览器的目录写入功能。页面无 CDN 请求，使用 Blob Worker 和内嵌 WebAssembly，站点策略需允许这两项。

```sh
python build/site.py
```

颜色代码不包含佳能或微软的可执行文件、固件、原厂查找表及示例照片。HEVC 使用两个独立的 WebAssembly 模块，分别由 [libde265](https://github.com/strukturag/libde265) 和 [Kvazaar](https://github.com/ultravideo/kvazaar) 构建。发布时保留[第三方许可与对应源码包](web/licenses/index.html)。项目与相关厂商无隶属关系。请在公开分发前另行评估所在地区和具体使用方式涉及的 HEVC 专利许可。

## 开发与复验

运行网页无需构建。重建编解码器可按许可页说明使用随附源码包，或准备 Git、Python 3.10+ 与 Emscripten 4.0.23 后运行 `python build/codecs.py`。依赖版本固定在脚本中。使用项目内的 `tmp/web-build/emsdk` 工具链时，可运行 `python build/notices.py` 更新源码包与声明。

```sh
node tests/canon_test.cjs
node tests/windows_test.cjs
node tests/reader_test.cjs
```

完整验收需自备 HDR PQ 原片。引擎测试会在新目录保留未压缩的 10 位像素，供独立检查。Python 检查需要 NumPy、PyAV、Pillow 和 pillow-heif。浏览器测试需要 playwright-core 和 Edge，可用环境变量 `PLAYWRIGHT_PATH` 指定模块，`BROWSER_CHANNEL` 切换到 Chrome。

```sh
python tests/reader_batch.py samples/R5-Mark-II
node tests/engine_render.cjs samples/landscape.HIF tmp/render --422
python tests/engine_verify.py tmp/render
node tests/browser.cjs samples/landscape.HIF samples/portrait.HIF tmp/browser
```

浏览器测试会在临时浏览器环境中检查离线本地文件和仅监听回环地址的 HTTP 静态站点。目录写入测试使用浏览器私有文件系统，不操作个人下载目录。
