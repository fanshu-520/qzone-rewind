# 空间拾光 · Qzone Rewind

[![License: MIT](https://img.shields.io/badge/license-MIT-176454.svg)](LICENSE)
[![Windows](https://github.com/fanshu-520/qzone-rewind/actions/workflows/windows.yml/badge.svg)](https://github.com/fanshu-520/qzone-rewind/actions/workflows/windows.yml)
[![下载](https://img.shields.io/github/v/release/fanshu-520/qzone-rewind?label=Windows%20x64&color=176454)](https://github.com/fanshu-520/qzone-rewind/releases/latest)

曾经删掉的说说，有时还能从别人当年的点赞、评论和转发里读到一小段。空间拾光把这些摘录与照片放回时间线上，保留每一条来源，让你自己确认哪些是你写的。

项目需求由 [@fanshu-520](https://github.com/fanshu-520) 提出，代码由 OpenAI Codex 编写。AI 开发署名为 **OpenAI Codex Astra6.3**。

**[下载 Windows 便携版](https://github.com/fanshu-520/qzone-rewind/releases/latest)** · [使用指南](docs/使用指南.md) · [重建规则](docs/重建规则.md) · [隐私与安全](SECURITY.md)

> **免责声明**
>
> 本项目仅供研究与学习交流。请遵守法律法规，仅处理本人或已获明确授权的资料。严禁将本工具用于任何非法用途。使用本工具产生的一切后果，包括因非法使用产生的全部法律责任，均由使用者自行承担。

![空间拾光首页](docs/images/home.png)

## 先试试

1. 在 Releases 下载 `QzoneRewind-版本号-win-x64.zip`，解压后双击 `QzoneRewind.exe`。支持 Windows 10 / 11 x64，自带 .NET。缺少浏览器运行时，可安装微软的 [WebView2 Evergreen](https://developer.microsoft.com/microsoft-edge/webview2/)。
2. 点“体验示例”可直接浏览虚构档案。已有存档就选“导入旧档案”，不用登录。
3. 在线读取时，点“扫码登录 QQ”，在腾讯官方登录页完成验证。填入曾用昵称，选择要找的资料，点“开始抓取与重建”。
4. 在“说说线索”里先看“昵称吻合”，点开依据核对作者。有些照片只留下过一条不完整的互动，可以到“零散线索”里找。
5. 点“导出档案”。保留整个文件夹，以后双击 `打开档案.html` 就能离线阅读。

![说说线索与照片，截图使用虚构的示例档案](docs/images/timeline.png)

## 能找回什么

| 看到的内容 | 判断依据 |
| --- | --- |
| 存档原帖 | 曾经读到过这条原帖。作者账号与档案账号一致才自动标本人 |
| 说说线索 | 从互动和旧存档中整理出的摘录。找不到匹配的原帖，可能与删除、可见范围或未抓完有关 |
| 存疑 · 昵称吻合 | 摘录中的署名与输入的曾用昵称一致，仍需人工确认 |
| 零散线索 | 原文残缺、只有图或只剩系统提示的互动 |
| 留言板、全部来源 | 独立保留留言与每份来源记录，方便核对 |

**重建存在明确的边界。** 应用只能读取登录账号有权限访问的内容和你提供的本地档案。没有任何可读痕迹的说说无法恢复。互动日期不等于发帖日期，图片也可能只剩缩略版本。应用不会把内容重新发回空间。

## 照片和进度

- 按页落盘。抓到一半可以暂停，重新登录后继续。选择“从头检查”可以更新旧链接，先前保存的证据仍在。
- 图片按内容摘要存一份，保留同一张图片与多个摘录的关联。点击照片可查看本地大图，左右方向键切换。
- 可导入 `*_export.json`、`*_activities.json` 和带内嵌数据的 `*_view.html`。按账号命名的配套文件放在同一目录里。
- 原始资料默认存放在 `%LOCALAPPDATA%\QzoneRewind`。备份时关闭应用，复制 `vaults` 即可。请勿上传 `Session` 或个人导出文件。
- 登录状态由独立的 WebView2 配置保管。应用没有自己的中转服务器。读取和图片缓存依赖腾讯现有网页，接口变化、权限或限流都可能使在线部分暂停。

## 本地开发

需要 Windows x64、[.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)、PowerShell 7 及 WebView2。核心库和离线命令行工具可以独立构建。浏览器测试另需 Node.js 22 或 24 和 Chrome。

```powershell
dotnet restore Rewind.sln --locked-mode
dotnet build Rewind.sln --no-restore
dotnet run --project src/Rewind.Desktop --no-build
```

[开发、测试与打包](CONTRIBUTING.md) · [AI 维护规则](AGENTS.md) · [版本记录](CHANGELOG.md) · [第三方组件](THIRD_PARTY.md)

## 开源协议

空间拾光采用 [MIT License](LICENSE)。分发本项目或其实质部分时，请保留版权声明和许可文本。

Copyright © 2026 fanshu-520。第三方组件遵循各自的许可。开源许可适用于项目本身，用户的私人档案与照片不随项目发布。

本项目与腾讯无隶属关系。QQ、QQ 空间等名称归相应权利方所有。
