# 佳能颜色模型复验

[共用计算与数据来源](../MD/曲线/佳能共用计算.md) · [Type 1](../MD/曲线/Type1.md) · [Type 2](../MD/曲线/Type2.md) · [Type 3](../MD/曲线/Type3.md) · [开发与验证](../MD/开发与验证.md)

## 算法选择

「转换设置 → 算法」对 Type 1、2、3 的预览、对比、直方图和导出生效。启动及重置时默认选择「已优化」。原始 PQ 和 Windows 系统转换不走这两种算法。

- **准确**保留佳能 CES 的查表顺序和中间取整，供逐值比对使用。
- **已优化**保留峰值、解码曲线及颜色矩阵，在色域转换后逐通道处理暗部。线性值在 0 到 256 之间时，Type 3 用浮点值计算原幂函数，Type 1 和 2 在相邻原厂表项间线性插值，再取整为 12 位。非正值仍映射到黑。线性值达到 256 后沿用原查表逻辑，此处起 20 组曲线的相邻表项差均不超过 4 个 12 位码值。256 指内部线性索引，与照片的 10 位 PQ 码值不同。

Type 3 的「已优化」还会在第一个线性区间平滑恢复黑位。将色域转换后的负分量截为 0，计算线性亮度 `Y = 0.2126 R + 0.7152 G + 0.0722 B`，令 `t = min(1, max(Y, max(R,G,B)/2))`。在颜色增强矩阵后、12 位取整前，三通道同乘 `t²(3−2t)`。共用增益可减少暗部色偏。亮度达到索引 1 或任一分量达到索引 2 后，增益为 1，保留原有浮点曲线。没有加入随机噪声。

以 Type 3、峰值 721、全范围中性灰（Cb = Cr = 512）为例，输入 52、53 在「准确」下分别输出 0、84，在「已优化」下分别输出 33、35。输入 0–128 的 129 个灰阶在两种算法下分别产生 5 和 93 个不同的 10 位灰阶，平均码值分别为 60.48 和 60.12。仅使用浮点幂函数时平均码值为 75.88。测试同时检查暗部的平均码值、最大相邻跳变和非中性色样本。

## 复验方法

在项目根目录运行 `node tests/canon_test.cjs`。只需 Node.js，测试会核对 20 种组合的暗部灰阶、单调性和中高亮中性灰一致性。「准确」还会检查 4:2:2 与展开的 4:4:4 输入、12 位转 10 位取整，以及两种测试色阶拼接后的 SHA-256。参考摘要来自本机 Canon CESLUTUtil 2.3.0.2 的 RGB12 输出，经 `round(code * 1023 / 4095)` 量化。

Windows 版沿用相同曲线数据。构建后运行 `python tests/engine_verify.py`，可分别核对两种算法的原生计算与 JS 参考在 20 组曲线、每组 262144 个 10 位输入像素上的一致性。运行 `build/test.ps1` 还会检查界面切换、预览缓存、单张和批量导出。逐值一致性针对编码前的颜色计算，当前 HEIF 编码器的三个质量档均允许有损压缩。

## 准确模式的校准依据

构建时使用独立的数值模型。输入曲线用 24 段多项式拟合，Type 1 和 Type 2 的输出曲线也用分段多项式。拟合时将每个观测值对应的量化区间作为约束。Type 3 在 6 个峰值下均可用 `round(4095 * min(1, (x / 1638.3) ** exponent))` 生成输出曲线。构建时计算曲线并嵌入原生程序，运行时不需要佳能程序或外置查找表。

开发机上另做了两组离线对照。4096 个输入值和每种组合的 16384 个输出值与 DPP 4.22.10.0 视频渲染组件逐项一致。每种组合 262144 个合成像素，另加一张 8192 × 5464 的 EOS R5 Mark II 照片（Type 3，721），共 50003968 个像素，在量化前与 CES 的 12 位 RGB 比较，最大通道差为 0。该结论限于测试输入及相应库版本，不涵盖 HEVC 编码损失、WARP 着色器或相机屏幕。

## 机型选择依据

下表链接是佳能对各机型的静态 HEIF 或 HDR PQ 拍摄说明。默认类型依据 DPP 4.22.10.0 的视频机型规则推断，尚未通过各机型照片回放验证。机型 ID 对照可查 [Canon CR3 机型资料](https://github.com/lclevy/canon_cr3)。DPP 先归并机型，随后索引 105 起强制 Type 3，更早的型号默认 Type 1。

| 默认 | 机型及转换后的 DPP 索引 |
|---|---|
| Type 1 | [EOS-1D X Mark III](https://cam.start.canon/en/C001/manual/html/UG-03_Shooting-1_0260.html) 100、[R6](https://cam.start.canon/en/C004/manual/html/UG-03_Shooting-1_0030.html) 102、[R5](https://cam.start.canon/en/C003/manual/html/UG-03_Shooting-1_0280.html) 和 [R5 C](https://www.usa.canon.com/support/p/eos-r5-c) 103 |
| Type 3 | [R3](https://personal.canon.jp/product/camera/eos/r3/spec) 105、[R7](https://personal.canon.jp/product/camera/eos/r7/spec) 107、[R10](https://personal.canon.jp/product/camera/eos/r10/spec) 108、[R6 Mark II](https://personal.canon.jp/product/camera/eos/r6mk2/spec) 109、[R8](https://personal.canon.jp/product/camera/eos/r8/spec) 110、[R50](https://personal.canon.jp/product/camera/eos/r50/spec) 111 |
| Type 3 | [R5 Mark II](https://cam.start.canon/zh/C017/manual/html/UG-03_Shooting-1_0390.html) 113、[R1](https://personal.canon.jp/product/camera/eos/r1/feature/drawing) 114、[PowerShot V1](https://cam.start.canon/en/C016/manual/html/UG-04_Shooting_0270.html) 115、[R50 V](https://personal.canon.jp/product/camera/eos/r50v/spec) 116 |
| Type 3 | [C50](https://canon.jp/biz/product/camera/pro-imaging/cinema-eos/lineup/ces-camera/c50/spec/photo)、[R6 Mark III](https://personal.canon.jp/product/camera/eos/r6mk3/spec) 和 [R6 V](https://cam.start.canon/en/C023/manual/html/UG-04_Shooting_0260.html) 117、[R8 Mark II](https://cam.start.canon/en/C026/manual/html/UG-04_Shooting_0280.html) 120 |

桌面「按机型」模式使用用户选定的机型，默认 R5 Mark II。峰值逐张读取佳能 MakerNote `0x404B` 的两个 SHORT，第二个为 0 时取第一个，缺失或不支持时回退到 721。JS 参考函数 `Canon.select` 遇到未知机型名时采用 R5 Mark II 默认值。Type 3 缺少 769 档，遇到 769 优先保留峰值，自动改用 Type 1。手动模式只接受有效组合。

除 R5 Mark II 外，另用 [libheif 问题 #219 中的 EOS-1D X Mark III 样片](https://github.com/strukturag/libheif/issues/219)验证了早期机型的文件兼容性。该图为 5472 × 3648、2 × 2 图块、10 位 4:2:2。选择相应机型后，因未读到有效峰值，采用 Type 1 和 721。高保真输出独立解码后，Y′CbCr 与编码输入逐值一致，RGB 最大差 1 个 10 位码值。这项测试未比较该机的回放画面。
