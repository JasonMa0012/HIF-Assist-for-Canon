# Windows Direct2D · 系统 HDR 到 SDR

[文档索引](../README.md) · [整体架构](../整体架构.md)

## 来源与适用范围

本路径调用 Windows 安装的 [HDR 色调映射效果](https://learn.microsoft.com/en-us/windows/win32/direct2d/hdr-tone-map-effect)和[白电平调整效果](https://learn.microsoft.com/en-us/windows/win32/direct2d/white-level-adjustment-effect)。工作方式由系统效果和本机解码器决定，没有可移植的佳能峰值或指数表。用户可以手动选它作为当前输出，也可以在对比侧观察。桌面本身开启 HDR 时仍指定 SDR 目标。

## 实际图像的处理

1. [Model.Windows](../../native/Model.cs) 的托管编号是 0。[Engine.Render](../../native/Engine.cs) 检查 `dec & 2`，通过 `PQDecode(mode = 1)` 传入完整源文件字节和正向尺寸。[decode.cpp](../../native/decode.cpp) 的 `windows` 先尝试硬件 D3D11，失败后尝试 WARP。这里的设备选择与 HEVC 导出编码器的 CPU/GPU 选择相互独立。
2. `render` 使用 WIC HEIF 解码器读取第 0 帧。宽高必须与正向尺寸一致，像素格式必须为 64 位 RGBAHalf 或 PRGBAHalf。逐条带复制，每条带最多约 2,097,152 像素，限制 GPU 中间位图占用。
3. `WindowsRenderer.create` 建立 Direct2D 效果链。先执行 SDR 模式的 HdrToneMap，保留系统默认亮度参数，读取它的输出参考白。WhiteLevelAdjustment 从系统场景参考白调整到该值。最后 ColorManagement 以最高质量将 scRGB 转为 sRGB。
4. `process` 读回浮点结果，每通道用 `clamp(value × 1023 + 0.5, 0, 1023)` 截断为整数，写入正向 RGB10。后面使用通用预览与导出流程。佳能算法开关不参与。

## 曲线图的依据

`PQCurve(1)` 使用合成中性灰刺激绘图。对每个 PQ 码 i 从 0 到 1023，按 [BT.2100](https://www.itu.int/rec/R-REC-BT.2100) 的 PQ 关系得到线性亮度。

```text
p = (i / 1023)^(32 / 2523)
q = max(0, p − 3424 / 4096) / (2413 / 128 − (2392 / 128) × p)
亮度 = 10000 × q^(16384 / 2610)
```

各通道取亮度除以 `D2D1_SCENE_REFERRED_SDR_WHITE_LEVEL`，组成一行浮点 scRGB，经过同一效果链，再取三个 RGB10 值的舍入均值。这条线只展示中性输入响应，实际文件走 WIC 解码，不能用这条线代替彩色转换。

## 核查

先查 `Engine.Probe`、`PQDecCaps` 和 `engine.line`。支持效果创建不保证任意文件都能解码。若 `PQCurve` 失败会缺少叠加线。使用同一张合成图核对方向、直方图及导出，记录系统与驱动版本。[集成测试](../../tests/NativeTests.cs)按能力检查系统曲线，跳过时不能断言该路径通过。
