# 开发与验收

`src/Rewind.Core` 是档案模型、清洗、重建和离线阅读器。`src/Rewind.Desktop` 管理 WebView2、抓取与图片解码。`src/Rewind.Cli` 只处理本地资料。

## 离线工具

用数据目录存放档案，路径必须与仓库分开。可选参数 `--aliases` 指向每行一个昵称的 UTF-8 文本，`--cache` 指向兼容的照片缓存目录。命令输出以汇总数字为主。

```powershell
dotnet run --project src/Rewind.Cli -- import <旧存档路径> <数据目录>
dotnet run --project src/Rewind.Cli -- inspect <数据目录>/vaults/<账号>
dotnet run --project src/Rewind.Cli -- export <数据目录>/vaults/<账号> <导出目录>
```

## 测试

在 Windows x64 上从仓库根目录运行。默认不会连接个人 QQ 空间。

```powershell
dotnet restore Rewind.sln --locked-mode
dotnet build Rewind.sln -c Release --no-restore -warnaserror
dotnet run --project tests/Rewind.Tests -c Release --no-build
dotnet run --project tests/Rewind.WindowsTests -c Release --no-build
dotnet run --project tests/Rewind.Tests -c Release --no-build -- --render artifacts/ui
npm ci --ignore-scripts
$env:CHROME_PATH = Join-Path $env:ProgramFiles 'Google/Chrome/Application/chrome.exe'
npm test
```

- 核心测试覆盖时间、分组、归属、配图、导入、导出、账号隔离和分页恢复。可在有 .NET 10 的其他平台独立运行核心测试项目。
- Windows 测试使用临时 WebView2 和本地模拟响应。浏览器测试断网运行，只用合成数据。`artifacts/ui` 下会生成用于检查的预览。
- 手动传入 `--check-login-page` 才会用新建的临时配置访问腾讯登录页，核对是否加载登录框。此选项不扫码，也不读个人资料。
- 客户端上述测试无法保证腾讯在线接口在任意账号、时间和地区都可用。

## 打包

```powershell
pwsh -File tools/Pack.ps1 -TestLaunch
```

脚本生成 Windows x64 自包含 ZIP 及 SHA-256 校验文件，在临时配置中验证成品能否启动。输出位于 `artifacts`。默认使用官方 NuGet 源。仅当已有完整可信的本地镜像时才考虑 `-LocalSource` 离线选项，离线打包不会再查询在线漏洞清单。

请让代码、截图和测试记录全部使用虚构数据。提交前检查所有文件和提交历史。修改清洗逻辑时，请用最小样例描述哪些记录应合并、哪些应保留，并为两种情况分别添加测试。
