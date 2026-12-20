using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using Rewind.Core;
using Rewind.Desktop;

internal static class NativeTests
{
    private const string Login = "https://user.qzone.qq.com/";
    private static readonly string Home = Path.Combine(Path.GetTempPath(), "RewindTests-" + Guid.NewGuid().ToString("N"));

    [STAThread]
    private static int Main(string[] args)
    {
        int result = 1;
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.Startup += async (_, _) =>
        {
            try
            {
                if (args is ["--check-login-page"])
                    await LoginPage();
                else
                {
                    await Shell();
                    await Connector();
                    Console.WriteLine("OK native: WIC, local WebView2, review persistence, account identity, three mock endpoints");
                }
                result = 0;
            }
            catch (Exception ex) { Console.Error.WriteLine(ex); }
            finally { app.Shutdown(); }
        };
        app.Run();
        try { Directory.Delete(Home, recursive: true); } catch (IOException) { }
        return result;
    }

    // Opt-in public landing-page probe. It runs with a brand new profile, never
    // displays a QR code in the logs, and does not attempt to sign anyone in.
    private static async Task LoginPage()
    {
        var session = new SessionWindow(Home) { Opacity = 0, ShowInTaskbar = false };
        try
        {
            await session.OpenAsync();
            var dock = (System.Windows.Controls.DockPanel)session.Content;
            var view = dock.Children.OfType<WebView2>().Single();
            await Wait(view, """
                document.readyState !== "loading" &&
                [...document.querySelectorAll("iframe")].some(f=>{
                  try {
                    const src=new URL(f.src);
                    return src.protocol==="https:" && src.hostname.endsWith(".ptlogin2.qq.com")
                      && f.getBoundingClientRect().width>100;
                  } catch { return false; }
                })
                """);
            if (!Browser.Tencent(view.CoreWebView2.Source) || session.Account != null)
                throw new Exception("Unexpected signed in state");
            Console.WriteLine("OK public page: official Tencent login iframe loaded in isolated WebView2");
            await session.ClearAsync();
        }
        finally { session.Shutdown(); }
    }

    private static async Task Shell()
    {
        var vault = new Vault(Home, Fixture.Account);
        var library = Fixture.Data(Fixture.Like("one") with { Images = [Fixture.Url] });
        vault.Store(new Batch(library.Account, library.Items));
        vault.Save(library.Profile);
        var frames = new PngBitmapEncoder();
        frames.Frames.Add(BitmapFrame.Create(BitmapSource.Create(120, 80, 96, 96, PixelFormats.Bgr32, null,
            new byte[120 * 80 * 4], 120 * 4)));
        using var output = new MemoryStream();
        frames.Save(output);
        var cached = new PhotoCache(vault).Store(output.ToArray(), "a1.qpic.cn");
        if (!cached.Ready) throw new Exception("Image storage unavailable");
        library.Photos.Set(Fixture.Url, cached);
        vault.Save(library.Photos);

        var main = new MainWindow(Home) { Opacity = 0, ShowInTaskbar = false };
        main.Show();
        var view = (WebView2)main.Content;
        try
        {
            await Wait(view, "document.querySelectorAll('.card').length === 1");
            await Wait(view, "document.querySelector('.card img')?.naturalWidth===120");
            await view.CoreWebView2.ExecuteScriptAsync("document.querySelector('[data-card]').click();");
            await Wait(view, "document.querySelector('#panel')?.open===true");
            await view.CoreWebView2.ExecuteScriptAsync("document.querySelector('[data-mark=mine]').click()");
            await Wait(view, "document.querySelector('.card .badge')?.textContent==='已认领'");
            if (vault.Profile().Reviews.Single().Value.Mark != "mine") throw new Exception("Review persistence");
            await view.CoreWebView2.ExecuteScriptAsync("document.querySelector('[data-do=photo]').click()");
            await Wait(view, "document.querySelector('.tile img')?.naturalWidth===120");
        }
        finally { main.Close(); }
    }

    private static async Task Wait(WebView2 browser, string expr)
    {
        for (int i = 0; i < 180; i++)
        {
            await Task.Delay(100);
            if (browser.CoreWebView2 != null && await browser.CoreWebView2.ExecuteScriptAsync(expr) == "true") return;
        }
        throw new Exception("Timeout waiting for " + expr);
    }

    private static async Task Connector()
    {
        using var view = new WebView2();
        var host = new Window { Content = view, Opacity = 0, ShowInTaskbar = false };
        host.Show();
        try
        {
            var web = await Browser.CreateAsync(view, Path.Combine(Home, "fixture-browser"), false);
            if (web.Settings.IsWebMessageEnabled || web.Settings.AreHostObjectsAllowed)
                throw new Exception("Remote page has local privileges");
            web.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All);
            web.WebResourceRequested += (_, e) =>
            {
                // All responses, including the main document, come from this test.
                var (text, mime) = e.Request.Uri == Login ? ("<!doctype html><body></body>", "text/html")
                    : ("", "text/plain");
                e.Response = web.Environment.CreateWebResourceResponse(new MemoryStream(Encoding.UTF8.GetBytes(text)),
                    200, "OK", "Content-Type: " + mime + "; charset=utf-8");
            };
            web.Navigate(Login);
            await Wait(view, "location.href==='https://user.qzone.qq.com/' && document.readyState==='complete'");
            var source = new QzoneSource(web);
            if (await source.VerifyAsync(default) != null) throw new Exception("Accepted unsigned session");
            await web.ExecuteScriptAsync("""
                window.g_iLoginUin="12345";
                window.QZONE={FP:{getACSRFToken(){return 1}}};
                window.fetch=async (url,options)=>{
                  const u=new URL(url);
                  if(u.origin!==location.origin || options.credentials!=="same-origin" ||
                      options.redirect!=="error" || u.searchParams.get("uin")!=="12345") throw new Error();
                  const body=u.pathname.endsWith("msglist_v6")?
                    '_call({"code":0,"total":1,"msglist":[{"tid":"demo","content":"湖边","uin":"12345","created_time":1457000000}]})':
                    u.pathname.endsWith("get_msgb")?
                    '_call({"code":0,"data":{"total":7,"commentList":[{"id":"m1","pubtime":1457000000,"nickname":"山野","htmlContent":"<p>你好</p>"}]}})':
                    JSON.stringify({code:0,total_number:1,hasMoreFeeds:false,
                      html:'<li class="x f-single" abstime="1457000000"><a class="f-name q_namecard" link="nameCard_54321">山野</a><span class="state">赞了你的说说</span><div class="info-detail">2016年3月3日 10:00</div><p class="txt-box-title">小岛 ：散步</p><img data-src="https://a1.qpic.cn/psc?/x/y!/m"></li>'});
                  return new Response(body);
                };
                """);
            if (await source.VerifyAsync(default) != Fixture.Account) throw new Exception("Account mismatch");
            foreach (var (channel, kind) in new[] { ("posts", Kind.Post), ("feed", Kind.Like), ("board", Kind.Board) })
            {
                var page = await source.FetchAsync(new PageQuery(Fixture.Account, channel, 0, 30, 0), default);
                var row = page.Items.Single();
                if (row.Kind != kind || row.Time.Epoch == null || row.Content.Length == 0) throw new Exception(channel);
                if (channel == "feed" && (row.ActorId != "54321" || row.Images.Length != 1 || row.PostId != ""))
                    throw new Exception("Feed extraction");
                if (channel == "board" && page.More != true) throw new Exception("Short page handling");
            }
            await web.ExecuteScriptAsync("window.g_iLoginUin='54321'");
            try
            {
                await source.FetchAsync(new PageQuery(Fixture.Account, "posts", 0, 10, 0), default);
                throw new Exception("Wrong account not rejected");
            }
            catch (ArchiveException) { }
        }
        finally { host.Close(); }
    }
}
