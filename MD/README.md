# HIF Assist for Canon 中文开发文档

本工具在 Windows 上将佳能相机拍摄的 HDR PQ HEIF 转为 SDR。输入通常为 `.HIF`，默认导出 10 位 HEIF，也可导出 8 位 HEIF、JPEG 或 PNG。颜色参考来自佳能 DPP 组件的数值分析，机内「HDR 查看助手」是对照目标。已验证的范围见[复验记录](../tests/canon.md)。

## 从任务找入口

| 要做的事 | 先读 | 实现入口 |
| --- | --- | --- |
| 接手项目、排查预览和导出不一致 | [整体架构](整体架构.md) | [Studio.cs](../native/Studio.cs)、[Model.cs](../native/Model.cs)、[Engine.cs](../native/Engine.cs) |
| 调整佳能机型、峰值、色域或取整 | [佳能共用计算](曲线/佳能共用计算.md) | [canon.js](../web/canon.js)、[pixels.cpp](../native/pixels.cpp) |
| 修改 HEIF、方向或元数据 | [整体架构](整体架构.md) | [Heif.cs](../native/Heif.cs)、[Raster.cs](../native/Raster.cs) |
| 配置环境、修复回归、发布 | [开发与验证](开发与验证.md) | [构建脚本](../build/windows.ps1)、[测试入口](../build/test.ps1) |
| 核实授权范围和可分发材料 | [许可与来源](许可与来源.md) | [许可原文](../LICENSE) |

## 每条曲线的独立说明

下表的编号是桌面端 `Curve.type`。每个佳能类型包含多个峰值档，逐档数字在相应页面中按参考实现生成。

| 编号 | 路径 | 峰值的作用 | 输出特点 |
| --- | --- | --- | --- |
| 1 | [佳能 Type 1](曲线/Type1.md) | 选择七条独立输出表之一 | 固定输入系数，暗部可插值 |
| 2 | [佳能 Type 2](曲线/Type2.md) | 缩放输入，七档共用一条输出表 | 手动选用，暗部可插值 |
| 3 | [佳能 Type 3](曲线/Type3.md) | 缩放输入并选择六种指数之一 | 幂函数、颜色增强与极暗部增益 |
| 9 | [原始 PQ](曲线/原始PQ.md) | 无 | 预览和对比基准，不能作为 SDR 导出 |
| 0 | [Windows Direct2D](曲线/Direct2D.md) | 由系统效果处理 | 浮点 HDR 映射到 SDR |
| −1 | [Windows 资源管理器](曲线/资源管理器.md) | 由系统提供程序处理 | 从整张文件取得 8 位颜色，无可查询的曲线 |

启动和重置默认「已优化」。只有佳能三类曲线响应「准确 / 已优化」。对比左右侧可以独立选择显示内容，导出始终使用转换设置指定的当前输出。

[开发约定](../AGENTS.md) · [简体中文用户说明](../docs/README.zh-CN.md) · [颜色复验与机型依据](../tests/canon.md)
