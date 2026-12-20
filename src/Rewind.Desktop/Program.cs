using System.IO;
using System.Windows;
using Rewind.Core;

namespace Rewind.Desktop;

public static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
        if (args is ["--self-check"]) return Check(app);
        try
        {
            var home = args is ["--home", var path] ? Path.GetFullPath(path) :
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "QzoneRewind");
            Disk.Folder(home);
            using var guard = new FileStream(Disk.Resolve(home, ".lock"), FileMode.OpenOrCreate,
                FileAccess.ReadWrite, FileShare.None);
            return app.Run(new MainWindow(home));
        }
        catch (IOException)
        {
            MessageBox.Show("无法独占本机数据目录。请确认应用没有重复启动，且目录可写。", "空间拾光");
        }
        catch (Exception)
        {
            MessageBox.Show("启动失败。请检查本机数据目录和 WebView2 运行时。", "空间拾光");
        }
        return 1;
    }

    private static int Check(Application app)
    {
        var root = Directory.CreateTempSubdirectory("Rewind-Pack-");
        int result = 1;
        try
        {
            var shell = new MainWindow(root.FullName, silent: true) { Opacity = 0, ShowInTaskbar = false };
            shell.Loaded += async (_, _) =>
            {
                try
                {
                    var view = (Microsoft.Web.WebView2.Wpf.WebView2)shell.Content;
                    for (int i = 0; i < 200; i++)
                    {
                        await Task.Delay(150);
                        if (view.CoreWebView2 != null &&
                            await view.CoreWebView2.ExecuteScriptAsync("!!document.querySelector('.welcome .hero')") == "true")
                        {
                            result = 0;
                            break;
                        }
                    }
                }
                catch (Exception) { result = 2; }
                finally { shell.Close(); }
            };
            app.Run(shell);
        }
        catch (Exception) { result = 3; }
        finally
        {
            try { root.Delete(true); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
        return result;
    }
}
