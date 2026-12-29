# 在干净的 Windows 环境中复验

使用尚未安装开发工具、WebView2 SDK、外部编解码器等依赖的 Windows x64 虚拟机。记录系统镜像来源、版本和初始快照。单次报告可以确认进程运行环境及应用行为，但不能单独证明镜像此前从未安装过软件。

## 宿主机检查

运行 `.\build\check-vm.ps1`，查看固件虚拟化、可用系统功能和 [Windows Hypervisor Platform 的实际运行状态](https://learn.microsoft.com/en-us/virtualization/api/hypervisor-platform/funcs/whvgetcapability)。启用系统组件后先重启，确认 WHPRunning 为 True。已加载虚拟机监控程序时，CPU 的虚拟化标志可能被屏蔽。

Windows 家庭版可启用[虚拟机平台](https://support.microsoft.com/zh-cn/windows/experience/enable-virtualization-on-windows)以及系统提供的 Windows 虚拟机监控程序平台，仍然缺少[完整的 Hyper-V 角色](https://learn.microsoft.com/zh-cn/virtualization/hyper-v-on-windows/quick-start)和 Windows 沙盒。需要兼容的虚拟机软件和有使用权的 Windows 来宾镜像，或使用另一台已有测试环境的电脑。

华硕 AMD 笔记本可按[官方的进入固件说明](https://www.asus.com/support/faq/1008829/)进入 UEFI，找到 [SVM Mode](https://www.asus.com/support/faq/1043992/)，选择 Enabled 并保存退出。不同 BIOS 版本可能使用不同菜单或不显示此项。

## 准备独立测试包

在项目根目录运行以下命令。完整的本机测试 `build\test.ps1` 也会生成同样的包，并复制到 `dist\HIF-Assist-for-Canon-guest.zip`。

```powershell
.\build\windows.ps1 -Test
.\build\guest.ps1 -Mode Prepare -FullSuite
```

每次运行在 `tmp\vm\<唯一编号>\` 生成一个独立目录。可携带到其他虚拟机的文件为 `HIF-Assist-for-Canon-guest.zip`。同目录下的 `HIF-Assist-for-Canon.wsb` 含本机绝对路径，仅应在生成它的电脑上运行。

基础包包含 `HIF Assist for Canon.exe`、`PQ.Native.dll`、`LICENSE`、`guest.ps1` 以及两张 2048 × 1280 合成 HDR PQ 色卡。默认从 `tests\charts` 读取 `01_PQ.HIF` 和 `03_verify.HIF`，也可通过 `-FixtureDirectory` 指向相同的合成样片。脚本按固定 SHA-256 核验样片，不会打包用户照片。加 `-FullSuite` 还会打包同时编译的测试版 `Integration.exe` 和 27 个合成容器样例。客户机上无需开发工具。

## 两种虚拟机运行方式

### 已有 Windows 虚拟机

从干净快照启动有图形桌面的 Windows x64 客户机，将 ZIP 解压至虚拟机内的本地目录。在该目录打开 Windows PowerShell 5.1 或 PowerShell 7。

```powershell
.\guest.ps1 -Mode Guest
```

结果路径会打印到控制台。输入文件先复制到虚拟机的独立临时目录。可指定 `-ReportDirectory` 指向新建的空报告目录。已有 `summary.json` 时不会覆盖。

如要验证实际导出，可使用另一份已有正常授权的微软 HEVC 扩展、HEIF 扩展与 10 位编码支持的虚拟机快照。

```powershell
.\guest.ps1 -Mode Guest -RequireConversion -FullSuite
```

在还原快照前保留报告。GPU 加速取决于虚拟机实际暴露的设备和驱动。即使宿主机支持 10 位 HEVC，客户机也可能只提供基础显示适配器。

### 已启用 Windows 沙盒的测试机

[微软系统要求](https://learn.microsoft.com/en-us/windows/security/application-security/application-isolation/windows-sandbox/)中列出的受支持版本包括专业版、企业版和教育版。家庭版不支持 Windows 沙盒。还需启用[硬件虚拟化和沙盒功能](https://learn.microsoft.com/en-us/windows/security/application-security/application-isolation/windows-sandbox/windows-sandbox-install/)。脚本不修改主机系统功能或固件设置。

```powershell
.\build\guest.ps1 -Mode Sandbox -FullSuite
```

该命令准备独立测试目录并启动沙盒，等待客户机写出报告。按[沙盒配置文档](https://learn.microsoft.com/en-us/windows/security/application-security/application-isolation/windows-sandbox/windows-sandbox-configure-using-wsb-file)关闭网络和剪贴板重定向，只读映射测试输入，仅将本次新建的报告目录映射为可写。运行完毕后关闭沙盒。可用 `-TimeoutSeconds` 调整单次应用测试的默认 240 秒超时。

## 如何判读

| 文件 | 检查内容 |
|---|---|
| `missing.json` | `--test-no-codec` 模拟无组件。要求应用阻止转换，解码和编码能力均为 0。 |
| `system.json` | `--self-test` 探测真实环境。存在兼容解码器、编码器和样片时必须完成转换。 |
| `integration.json` | 完整测试包在真实转换可用时额外运行。覆盖文件解析、选择曲线、对比、主题、语言、并行参数、导出、重名、暂停、取消和失败恢复。根据本机可用接口决定是否测试两种 Windows 渲染。 |
| `summary.json` | 记录系统、虚拟硬件特征、.NET Framework 版本、输入文件摘要、应用检查项及总体结论。 |

只有 `passed=true` 且 `virtualGuest=true` 才能算虚拟机检查通过。验证实际转换还要求 `converted=true`，运行了完整集成测试还应有 `fullSuite=true`。仅通过缺少组件时的提示和禁用测试，不能证明完整转换链路在虚拟机中可用。对于没有可识别虚拟硬件特征的机器，脚本会拒绝将运行结果记为虚拟机通过。ExifTool、PyAV 和参考模型的独立核对在开发机上执行。

开发机可运行 `.\build\guest.ps1 -Mode Local -RequireConversion -FullSuite` 来执行同一组应用检查。该模式始终记录 `virtualGuest=false`，不替代独立客户机测试。
