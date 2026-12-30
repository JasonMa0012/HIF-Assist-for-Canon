# 原始 PQ · 编码值对照

[文档索引](../README.md) · [整体架构](../整体架构.md)

## 来源与用途

这条路径用于查看源图编码值和对比左右两侧。输入标记为 BT.2020 原色、PQ 传递函数、BT.2020 非恒定亮度矩阵。信号定义可查 [ITU-R BT.2020](https://www.itu.int/rec/R-REC-BT.2020-2-201510-I/en) 和 [BT.2100](https://www.itu.int/rec/R-REC-BT.2100)。项目直接在 PQ 编码域把 Y′CbCr 转成 RGB，不执行面向显示器的 HDR 亮度映射。普通 SDR 预览里对比度或颜色看起来异常不能单独证明解码出错。

## 路径和公式

[Model.PQ](../../native/Model.cs) 的托管编号是 9。[Engine.Render](../../native/Engine.cs) 在进入 [PQTransformEx](../../native/pixels.cpp) 前把 9 映射为原生编号 0，表指针为空。注意托管编号 0 另指 [Direct2D](Direct2D.md)，它根本不会进入这个原生分支。

和[佳能路径](佳能共用计算.md)相同，先根据色度采样取 Cb、Cr，减去 512，有限范围则先扩展得到 y、u、v。下面的 q10 将结果就近取整并夹到 0–1023。

```text
R′ = q10(y + 1.4746v)
G′ = q10(y − 0.164553u − 0.571353v)
B′ = q10(y + 1.8814u)
```

没有 PQ 逆变换、佳能线性表、颜色增强或极暗部增益。方向和裁边仍由原生分块循环处理。[Studio.CurveLine](../../native/Studio.cs) 返回从 0 到 1023 的恒等线，直方图来自实际像素。预览位图还会缩小并转换为 8 位，不能当作原始 10 位数据取样。

## 核查

全范围中性灰 Cb = Cr = 512 时，任意 y 的 RGB10 三通道都等于 y。对比模式左侧默认使用原始 PQ。切换算法只应影响使用佳能曲线的一侧。原始 PQ 没有作为输出的菜单项，`Engine.Render` 拒绝 `output = true` 且 `type = 9` 的请求。结合 [NativeTests.cs](../../tests/NativeTests.cs) 检查换图、直方图和原图缓存。
