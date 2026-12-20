# 空间拾光维护约定

这份说明适用于整个仓库。进入子目录前，先读从根目录到目标目录沿途的 `AGENTS.md`。更具体的说明只细化对应目录的工作。优先遵循当前维护任务的明确要求。

## 先理解要找回的东西

空间拾光希望帮人从仍可读取的点赞、评论、转发和照片里，找回当年删掉的说说线索。每条推断都应能回到证据。产品不能承诺恢复全部内容，也不能把未匹配的摘录直接标成“已删除”。

日常使用路径是扫码登录或离线导入、选择来源、抓取与清洗、核对说说、查看照片、导出。保持中文界面，允许用户不登录就看示例、查阅本机资料和离线导出。

## 项目地图

| 改动范围 | 从这里开始 | 就近维护规则 |
| --- | --- | --- |
| 数据、时间、去重、归属、续抓 | `src/Rewind.Core` | [核心](src/Rewind.Core/AGENTS.md) |
| 阅读器、照片、搜索、离线网页 | `src/Rewind.Core/Web` | [界面](src/Rewind.Core/Web/AGENTS.md) |
| 扫码、网络、WebView2、缓存 | `src/Rewind.Desktop` | [桌面端](src/Rewind.Desktop/AGENTS.md) |
| 本地批处理 | `src/Rewind.Cli/Program.cs` | 保持完全离线，仅输出统计和受控错误 |
| 测试、发布 | `tests`、`tools/Pack.ps1`、`.github/workflows/windows.yml` | [开发指南](CONTRIBUTING.md) |

## 每次修改

1. 在项目根目录查看 `git status --short --branch`，先区分现有未提交工作。只改任务涉及的代码，保持改动可独立检查。
2. 先查实际实现和相关测试。修复缺陷时优先补最小复现样例，再验证修复。改重建规则时同时覆盖应当合并和绝不能合并的场景。
3. 测试默认用虚构账号与内容。真实数据只在用户明确授权的本机范围内处理，放在仓库外，验证结果以汇总数字呈现。
4. 运行与改动对应的检查。说明通过了什么、没测什么和理由。区分本地模拟、真实登录页探测和已登录账号上的实际抓取。
5. 提交前看 `git diff --check`、`git diff --cached --stat` 和 `git diff --cached`。逐项选择提交内容，检查新增二进制文件的来源。提交和发布按维护者授权的范围进行。

## 隐私边界

- 公开仓库不收录真实 QQ 号、曾用昵称、空间正文、照片、签名图片链接、网页登录状态、原始导出、数据库或抓包。测试、文档、日志、截图、Issue、PR 和发布包适用同一原则。
- 不把真实信息写进“阻止泄漏”的测试或黑名单。用虚构值验证规则，真实数据比对在仓库外完成。
- 不读取个人浏览器或其他工具的凭据，不要求用户粘贴 Cookie、验证码或 Token。保持只读，不代用户发表、删除或修改空间内容。
- 不上传用户材料到外部识别、分析或存储服务。离线操作不能偷偷请求旧图片地址。
- 若发现泄漏，停止受影响的发布，描述文件类型和影响范围，不复述秘密。按 [安全说明](SECURITY.md) 处理。

## 最小验收

在 Windows x64、PowerShell 7 和 .NET 10 环境下，从仓库根目录执行。仅文档变动核对内容、链接和实际命令即可。

```powershell
dotnet restore Rewind.sln --locked-mode
dotnet build Rewind.sln -c Release --no-restore -warnaserror
dotnet run --project tests/Rewind.Tests -c Release --no-build
```

- 改登录、抓取、缓存或消息桥，再运行 `dotnet run --project tests/Rewind.WindowsTests -c Release --no-build`。
- 改界面或导出，再运行[阅读器测试](src/Rewind.Core/Web/AGENTS.md)。不要用个人网页做公开截图。
- 改依赖时核对来源和许可，更新相应锁文件。版本变更可用 `dotnet restore Rewind.sln --force-evaluate` 刷新项目引用，再做锁定还原。
- 数据格式变更需说明旧数据如何读取、失败后如何恢复。保留原批次和手动核对结果，避免让用户重新抓取。

## 发布

- 版本以 `Directory.Build.props` 为准。更新 `CHANGELOG.md` 和用户指南，保持 README 中的 AI 开发署名、MIT 协议及研究学习用途免责声明一致。第三方组件保留各自许可。
- 用 `pwsh -File tools/Pack.ps1 -TestLaunch` 生成 Windows x64 便携包。复查包内只有应用、指南、许可文件。不能把整个工作目录压缩上传。
- 已获发布授权时，为通过检查的提交创建新的 `v主.次.修订` 标签。保留已发布标签和历史产物。检查 Windows 工作流、公开下载链接和 SHA-256 校验值。
- 发布说明必须讲清可恢复范围和已知限制。不得把测试结果、时间范围或个人恢复数量编造为普遍保证。
