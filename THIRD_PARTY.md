# 第三方组件

| 组件 | 用途 | 分发方式 |
| --- | --- | --- |
| [Microsoft.Web.WebView2](https://www.nuget.org/packages/Microsoft.Web.WebView2/1.0.3537.50) | 独立登录窗口和本机阅读器 | SDK 程序集和加载器随应用打包，安装包内附许可与声明 |
| [.NET](https://github.com/dotnet/runtime) 和 [Windows Desktop](https://github.com/dotnet/wpf) | Windows 桌面运行库及图像解码 | 便携包自包含，许可和第三方声明随包提供 |
| [WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/) | 浏览器引擎 | 由本机提供，未捆绑浏览器运行时 |
| [Playwright](https://playwright.dev/) 和 [Prettier](https://prettier.io/) | 测试与排版 | 仅开发时使用，安装版本由 npm 锁文件记录 |

程序图标、首页风景和示例插画由项目内的矢量图形构成。示例文字均为虚构。Windows 安装包内的 `licenses` 目录由打包脚本从实际构建依赖中提取。
