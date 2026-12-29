# Microsoft Store 上架 · Windows x64

1. 在[开发者入口](https://storedeveloper.microsoft.com/)注册并验证身份。进入 [Partner Center](https://partner.microsoft.com/dashboard)，新建 MSIX 应用并[保留名称](https://learn.microsoft.com/en-us/windows/apps/publish/publish-your-app/msix/reserve-your-apps-name)。确认名称与图标不会让人误认为佳能官方出品。
2. 在「产品管理 → 产品标识」复制实际信息。在项目根目录运行下方命令，依次粘贴包名、发布者、发布者显示名和保留的应用名。
3. [完善隐私政策](PRIVACY.md)中的发布者、日期及联系方式，提供无需登录就能打开的正式网址。准备支持渠道、[八种语言的商品描述](STORE-LISTINGS.md)、[300 × 300 图标](../store/HIFAssistForCanon.png)及[真实界面截图](https://learn.microsoft.com/en-us/windows/apps/publish/publish-your-app/msix/screenshots-and-images)。桌面截图至少 1366 × 768。应用需要 HEVC 扩展，应在描述开头说明。
4. 用开发证书给测试副本[签名](https://learn.microsoft.com/en-us/windows/msix/package/sign-app-package-using-signtool)，在干净的 Windows 上实测安装、启动、更新和卸载。验证 HEVC 探测、缺失提示、Windows 两种系统曲线、导出和元数据。运行 [Windows App Certification Kit](https://learn.microsoft.com/en-us/windows/uwp/debug-test-perf/windows-app-certification-kit)。[便携版虚拟机测试](VM.md)无法覆盖 MSIX 包身份。
5. 选择 [Start submission](https://learn.microsoft.com/en-us/windows/apps/publish/publish-your-app/msix/create-app-submission)，填写市场、价格、类别、隐私网址、年龄分级和商品资料。上传正式标识的 MSIX，解释 `runFullTrust` 并提供测试说明。建议首发选择手动发布，通过认证后再上线。

## 构建商店包

```powershell
.\build\windows.ps1
$identity = @{
    IdentityName         = Read-Host 'Package/Identity/Name'
    Publisher            = Read-Host 'Package/Identity/Publisher'
    PublisherDisplayName = Read-Host 'Package/Properties/PublisherDisplayName'
    DisplayName          = Read-Host 'Reserved app name'
    Version              = '1.0.0.0'
}
.\build\store.ps1 @identity
```

正式包输出到 `dist/HIF-Assist-for-Canon-1.0.0.0-x64.msix`。直接运行 `store.ps1` 生成的 `*-preview.msix` 带有本地占位标识，不能提交。MSIX 包版本和 GitHub 版本分开管理。更新时递增前三段，最后一段保持 0。商店通过认证后会[重新签名 MSIX](https://learn.microsoft.com/en-us/windows/apps/publish/publish-your-app/msix/app-package-requirements)，无需为商店分发购买商业签名证书。

## 审核说明参考

> This Windows Forms desktop app uses runFullTrust to run the x64 Win32 photo converter at the user's normal integrity level. Its native library calls Windows Media Foundation, Direct2D and the local thumbnail provider. It checks the Microsoft HEVC extension for the current user, reads user-selected photos and writes files to the selected destination. It does not request administrator privileges or upload photos.
>
> Install Microsoft HEVC Video Extensions and HEIF Image Extensions. Save the [synthetic HDR PQ chart](https://github.com/JasonMa0012/HIF-Assist-for-Canon/raw/v0.1.2/tests/charts/01_PQ.HIF) locally. Select the file, click Compare, move the divider, choose PNG and click Export. Check for 01_PQ_SDR.png alongside the original. HEIF output requires a compatible encoder. No sign-in to the app is needed.

[微软就绪清单](https://learn.microsoft.com/en-us/windows/apps/publish/store-readiness-checklist) · [商店政策](https://learn.microsoft.com/en-us/windows/apps/publish/store-policies)
