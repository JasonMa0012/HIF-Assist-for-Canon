# 面向 Microsoft Store 发布

推荐以 **MSIX 桌面应用** 提交。Microsoft Store 托管安装包并在认证通过后重新签名，这条渠道无需自购受信任的代码签名证书。直接提交 EXE/MSI 需要另行签名、托管和维护安装器。详见[微软的签名与分发说明](https://learn.microsoft.com/en-us/windows/apps/publish/get-started)和[商店政策 10.2.9](https://learn.microsoft.com/en-us/windows/apps/publish/store-policies)。

## 账户、名称和身份

1. 从 [Store 开发者入口](https://storedeveloper.microsoft.com/) 开始。微软的[新开户流程](https://learn.microsoft.com/en-us/windows/apps/publish/partner-center/partner-center-developer-account)对个人和公司均免注册费，旧入口可能进入旧流程。按实际发行主体选择并完成身份验证。个人账户不能直接转为公司账户。
2. 在 [Partner Center](https://partner.microsoft.com/dashboard) 的「应用和游戏」创建 MSIX 产品，[检查并保留应用名](https://learn.microsoft.com/en-us/windows/apps/publish/publish-your-app/reserve-your-apps-name?pivots=store-installer-msix)。未使用的名称三个月后会失去保留。先检查商标与近似名称，避免让人误解为相机厂商或微软官方产品。当前工作名为 HIF Assist for Canon，尚未保留。
3. 从产品的「产品管理 → 产品标识」复制包名、发布者和发布者显示名。应用显示名称使用实际保留名，大小写、空格与标点逐字匹配。[包标识和版本规则](https://learn.microsoft.com/en-us/windows/apps/publish/publish-your-app/msix/app-package-requirements)要求 Windows 10/11 包版本的第四段留给商店，构建时填 0。每次更新提高前三段组成的版本号。

## 打包

环境需要 Windows x64、主项目的编译工具和 Windows 10/11 SDK 的 MakeAppx。以下命令在仓库根目录执行。

```powershell
.\build\windows.ps1
.\build\store.ps1
```

默认输出 `dist\HIF-Assist-for-Canon-1.0.0.0-x64-preview.msix`。这是带本地占位标识的未签名结构验证包，不能用于商店提交，也不作为双击安装包分发。要制作提交包，在实际保留名称并拿到标识后运行以下命令。

```powershell
$identity = @{
    IdentityName         = Read-Host 'Package/Identity/Name'
    Publisher            = Read-Host 'Package/Identity/Publisher'
    PublisherDisplayName = Read-Host 'Package/Properties/PublisherDisplayName'
    DisplayName          = Read-Host 'Reserved app name'
    Version              = '1.0.0.0'
}
.\build\store.ps1 @identity
```

脚本从 [AppxManifest.xml](../store/AppxManifest.xml) 生成独立清单，打入主程序、`PQ.Native.dll`、`LICENSE`、清单和三个图标。MSIX 单独维护四段包版本，GitHub 便携版使用应用自身的版本号。脚本调用 MakeAppx 打包和解包，核对每个文件的 SHA-256 及文件清单。不会登录、安装、信任证书或上传。通过检查表示结构有效，仍需实际安装和商店认证。生成的 `dist\HIF-Assist-for-Canon-1.0.0.0-x64.msix` 可作为单个 x64 包在 [Packages 页上传](https://learn.microsoft.com/en-us/windows/apps/publish/publish-your-app/msix/upload-app-packages)。

## 上架前验收

- 清单面向 Windows 桌面 x64，最低 Windows 10 2004，使用系统 .NET Framework 4.8 或兼容版本。按[干净环境验收指南](https://learn.microsoft.com/en-us/windows/apps/develop/test-before-you-ship)在没有开发工具的 Windows 中安装、首次启动、升级及卸载正式配置的应用。侧载测试使用单独的[开发签名](https://learn.microsoft.com/en-us/windows/msix/package/sign-app-package-using-signtool)，证书主题要匹配清单 Publisher。客机只需信任测试公钥证书，私钥留在构建端。不要将开发证书交给普通用户。
- 安装后从开始菜单启动，确认包身份下能通过 [FindPackagesForUser](https://learn.microsoft.com/en-us/uwp/api/windows.management.deployment.packagemanager.findpackagesforuser) 读取当前用户的 HEVC 扩展，能调用 Media Foundation 和 Shell。[VerifyIsOK](https://learn.microsoft.com/uwp/api/windows.applicationmodel.packagestatus.verifyisok) 和 `LicenseIssue` 反映 Windows 报告的包与许可状态，不能用于证明专利授权范围。核对缺少 HEVC、无可用 10 位编码器、支持 GPU 4:2:0、支持 4:2:2 各种情况。虚拟显卡缺少编码能力时应验证提示，另在支持硬件编码的真机或直通环境验证导出。
- 使用匿名、有权分发的 HDR PQ HIF 测试横竖图、单张双曲线对比、批量导出、重名保护和元数据保留。确保未点击导出前，批量队列不转换、不写照片。检查导出文件的 HDR/SDR 标记、方向和原片元数据。标准用户权限下测试键盘操作、屏幕阅读器和高 DPI。
- 对已安装包运行 [Windows App Certification Kit](https://learn.microsoft.com/en-us/windows/uwp/debug-test-perf/windows-app-certification-kit)，保留报告并处理异常。Kit 的本地检查与商店最终审核是独立环节。

## 商品页和审核说明

- 上传真实的 Windows 应用截图。至少一张桌面 PNG，最低 1366 × 768，建议分别展示预览、左右曲线、批量列表和导出设置。可上传现成的 [300 × 300 商店图标](../store/HIFAssistForCanon.png)。多语言商品页需分别提供图文，参考[商店图片规范](https://learn.microsoft.com/en-us/windows/apps/publish/publish-your-app/msix/screenshots-and-images)。截图中不要包含私人照片、路径、序列号或定位。
- 按[商店就绪清单](https://learn.microsoft.com/en-us/windows/apps/publish/store-readiness-checklist)，WinForms 桌面应用即使离线，也需提供公开访问的隐私政策网址。可从[中英双语草稿](PRIVACY.md)开始，核实最终应用名称、文件处理和保存行为，替换 `{{PUBLISHER}}`、`{{CONTACT_EMAIL}}`、`{{EFFECTIVE_DATE}}`，由发布者审核后托管到无需登录即可访问的 HTTPS 页面。明确提示导出件可保留定位、序列号等敏感信息。参阅[政策 10.5 和 10.7](https://learn.microsoft.com/en-us/windows/apps/publish/store-policies)。清单已声明简中、繁中、英、日、韩、德、法、西八种语言，各语言均需本地化商品描述。
- 在系统要求和认证说明中写明需要可正常激活的微软 HEVC 视频扩展和可处理 10 位 HEVC 的编码器。Windows 系统预览还需要可用的 HEIF 图像扩展。按[微软 HEIF 说明](https://learn.microsoft.com/en-us/windows/win32/wic/heif-codec)和[政策 10.3、10.4](https://learn.microsoft.com/en-us/windows/apps/publish/store-policies)，附上无隐私的样片获取方式及实际操作步骤，注明缺少组件时的提示。分发前按实际地区和用途核对 HEVC 相关许可。
- 在 Submission options 解释唯一声明的受限能力 [runFullTrust](https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/app-capability-declarations)。以下英文可在核对当前实现后提交。

> This desktop photo converter uses Windows Forms and a native library at the current user's integrity level. It uses Media Foundation to decode and encode HEVC, Direct2D and the Windows thumbnail provider for system previews, and standard file dialogs for local files. It checks the current user's Microsoft HEVC extension status. Exports are written only after the user chooses Export. The app does not request administrator privileges or upload photos.

- 完成市场、定价、分级、支持联系方式和发布计划。按[提交步骤](https://learn.microsoft.com/en-us/windows/apps/publish/publish-your-app/create-app-submission?pivots=store-installer-msix)审阅并提交认证。建议首发采用手动发布，在通过审核后再确认上线。
