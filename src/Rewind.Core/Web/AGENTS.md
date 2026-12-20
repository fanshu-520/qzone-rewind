# 阅读器与离线界面

同时遵循[根目录规则](../../../AGENTS.md)和[重建规则](../AGENTS.md)。

- `reader.js` 与 `style.css` 同时服务桌面应用和离线档案。`studio.js` 仅在桌面端加载。离线档案不应要求宿主消息桥。
- 昵称、时间、备注、正文和图片元数据全部视为不可信输入。输出到标记前用 `escapeText` 或文本节点。图片仅引用经过检查的本机文件。不要为修复显示问题而放宽 CSP。
- 不引入远程脚本、字体、统计、广告或图片回源。保留内嵌阅读器的 MIT 许可与私人内容排除说明。
- 优先让用户看懂“谁发的、时间从哪来、证据是什么”。照片必须能放大、切换和回查来源，缺失图片不应使整张卡片消失。
- 保持示例为虚构内容。免责声明应在使用说明和抓取前可见。

## 验收

先完成根目录 Release 构建。以下命令假定本机已安装 Chrome。

```powershell
dotnet run --project tests/Rewind.Tests -c Release --no-build -- --render artifacts/ui
npm ci --ignore-scripts
$env:CHROME_PATH = Join-Path $env:ProgramFiles 'Google/Chrome/Application/chrome.exe'
npm test
```

检查 `artifacts/ui` 下的大窗口、窄窗口和手机预览。复核搜索、筛选、证据详情、图片键盘操作和离线模式。样式或示例明显变化时，更新 README 合成截图。
