# HIF Assist for Canon 隐私政策

发布者为 {{PUBLISHER}}，生效日期为 {{EFFECTIVE_DATE}}。

HIF Assist for Canon 在你的 Windows 设备上处理照片。应用本身不发起网络请求，不上传照片、文件路径或使用记录，也不发送遥测数据。发布者不会通过应用收到、出售或向第三方提供你的照片和个人信息。

## 应用会读取哪些信息？

- 当你添加照片、查看预览或导出时，应用根据操作读取所选文件的路径、图像及内嵌元数据，用于显示照片、识别机型、设置转换曲线、生成文件名和保留拍摄信息。照片中可能包含人物、拍摄时间、GPS 坐标、作者、相机或镜头序列号和缩略图。定位信息来自照片，应用不请求设备的实时位置。
- 为判断本机能否转换，应用向 Windows 查询当前用户的 HEVC 扩展状态以及可用的编解码器。选择跟随系统时，应用读取 Windows 的语言和主题设置。
- 点击「编码器安装指南」会在默认浏览器中打开微软支持网站。链接使用所选语言，不携带照片、文件路径或设备标识。

## 哪些内容会保留？

- 添加多张照片只会排队。点击「导出」后，应用将照片写入源文件夹或你指定的文件夹。**导出的照片会保留原片中的拍摄信息，可能包括精确位置、设备序列号和内嵌缩略图。** 分享前请检查文件名和元数据，必要时使用其他工具移除敏感内容。
- 应用将语言和主题选择保存在 `%LOCALAPPDATA%\HIF Assist for Canon\native-preferences.txt`。Microsoft Store 版本的实际文件位置可能由 Windows 重定向到当前用户的应用专用目录。
- 如果你主动通过命令行运行自检，应用会在本机写入测试报告，并在报告旁的独立目录保存测试照片副本和导出结果。报告可能包含本地路径或错误信息，分享前请先检查。

## 如何查看、保护和删除这些信息？

你可以在文件资源管理器中查看、移动或删除导出文件和测试报告。它们会保留至你或其他有权限的程序将其删除。卸载应用后，普通照片文件夹中的导出文件仍会保留。你可以在应用内修改语言和主题，或在关闭应用后删除偏好设置文件。

文件访问受 Windows 帐户和文件夹权限控制。应用不会为导出文件另设密码或加密。请使用只有获授权人员可访问的文件夹。若你选择网络共享或云同步文件夹，其他人或服务可能根据该文件夹的设置访问或同步照片。Windows、Microsoft Store、编解码器及同步服务按各自设置和隐私政策运行。

政策如有更新，我们会在本页公布并修改生效日期。有关隐私问题，请联系 {{CONTACT_EMAIL}}。

---

# HIF Assist for Canon Privacy Policy

Published by {{PUBLISHER}}. Effective {{EFFECTIVE_DATE}}.

HIF Assist for Canon processes photos on your Windows device. The app makes no network requests, uploads no photos, paths or usage records, and sends no telemetry. The publisher does not receive, sell or share your photos or personal information through the app.

## What does the app access?

- When you add, preview or export photos, the app reads the selected file paths, images and embedded metadata as needed to display photos, identify camera models, apply tone curves, generate filenames and preserve capture details. Photos may include people, capture times, GPS coordinates, author names, camera or lens serial numbers and thumbnails. Location information comes from your photos. The app does not request your device's current location.
- To determine whether conversion is available, the app asks Windows about the current user's HEVC extension status and available codecs. When you choose to follow system settings, the app reads your Windows language and theme.
- Selecting **Codec setup** opens Microsoft Support in your default browser. The link uses the selected language and includes no photos, file paths or device identifiers.

## What stays on your device?

- Adding multiple photos queues them. When you select **Export**, the app writes copies to the source folder or your chosen folder. **Exports retain capture information and may include precise locations, device serial numbers and embedded thumbnails.** Check filenames and metadata before sharing. Use another tool to remove sensitive details if needed.
- The app stores your language and theme choices in `%LOCALAPPDATA%\HIF Assist for Canon\native-preferences.txt`. Windows may redirect this file to a private folder for your user account in the Microsoft Store version.
- If you run the optional command-line self-test, the app saves a local report along with private test copies of supplied photos and exported images in a separate folder beside the report. Check the report for file paths and error details before sharing it.

## How can you access, protect or delete this information?

Use File Explorer to view, move or delete exports and test reports. They remain until you or another authorized program deletes them. Uninstalling the app leaves exports in ordinary photo folders in place. Change your language and theme within the app or close it and delete the preferences file.

Windows account and folder permissions control file access. The app does not add passwords or encryption to exports. Use folders with access limited to authorized people. If you choose a shared or cloud-synced folder, other people or services may access or sync your photos according to that folder's settings. Windows, Microsoft Store, codecs and sync services operate under their own settings and privacy policies.

We will post any changes on this page and revise the effective date. For privacy questions, contact {{CONTACT_EMAIL}}.
