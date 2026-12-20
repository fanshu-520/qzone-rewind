using System.IO;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using Rewind.Core;

namespace Rewind.Desktop;

internal static class Browser
{
    public static async Task<CoreWebView2> CreateAsync(WebView2 view, string root, bool local)
    {
        var env = await CoreWebView2Environment.CreateAsync(null, Disk.Folder(root));
        await view.EnsureCoreWebView2Async(env);
        var browser = view.CoreWebView2;
        var settings = browser.Settings;
        settings.AreHostObjectsAllowed = false;
        settings.IsWebMessageEnabled = local;
        settings.AreDevToolsEnabled = false;
        settings.IsStatusBarEnabled = false;
        settings.AreDefaultContextMenusEnabled = false;
        settings.IsGeneralAutofillEnabled = false;
        settings.IsPasswordAutosaveEnabled = false;
        settings.AreBrowserAcceleratorKeysEnabled = false;
        settings.IsBuiltInErrorPageEnabled = false;
        browser.NewWindowRequested += (_, e) => e.Handled = true;
        browser.PermissionRequested += (_, e) => e.State = CoreWebView2PermissionState.Deny;
        browser.DownloadStarting += (_, e) => e.Cancel = true;
        return browser;
    }

    public static bool Tencent(string value)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || uri.Scheme != "https" ||
            !uri.IsDefaultPort || uri.UserInfo.Length > 0) return false;
        return uri.Host is "qzone.qq.com" or "user.qzone.qq.com" or "xui.ptlogin2.qq.com"
            or "ssl.ptlogin2.qq.com" or "ptlogin2.qq.com" or "ui.ptlogin2.qq.com"
            or "graph.qq.com" or "aq.qq.com";
    }

    public static bool OwnPage(string? value) => value is not null && Tencent(value) &&
        new Uri(value).Host == "user.qzone.qq.com";
}
