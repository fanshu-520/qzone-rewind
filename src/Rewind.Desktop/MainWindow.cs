using System.IO;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using Microsoft.Win32;
using Rewind.Core;

namespace Rewind.Desktop;

internal sealed class MainWindow : Window
{
    private const string Origin = "https://reader.rewind.invalid/";
    private readonly WebView2 _view = new();
    private readonly string _home;
    private readonly SessionWindow _login;
    private readonly byte[] _shell;
    private Vault? _vault;
    private Book? _book;
    private string[] _accounts = [];
    private CancellationTokenSource? _job;
    private bool _closing;
    private string? _pendingLogin;
    private string LastUsed => Disk.Resolve(_home, "last.txt");

    private readonly bool _silent;

    public MainWindow(string home, bool silent = false)
    {
        _silent = silent;
        _home = home;
        _login = new SessionWindow(home);
        _shell = Encoding.UTF8.GetBytes(Reader.Html(null));
        _login.LoggedIn += AccountVerified;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Title = "空间拾光  ·  Qzone Rewind";
        Background = new SolidColorBrush(Color.FromRgb(248, 248, 243));
        Width = Math.Min(1340, SystemParameters.WorkArea.Width * .93);
        Height = Math.Min(900, SystemParameters.WorkArea.Height * .9);
        MinWidth = 760;
        MinHeight = 520;
        Content = _view;
        Loaded += Initialize;
        Closing += (_, e) =>
        {
            if (_job != null)
            {
                e.Cancel = true;
                _closing = true;
                _job.Cancel();
                return;
            }
            _closing = true;
            _login.Shutdown();
            _view.Dispose();
        };
    }

    private async void Initialize(object sender, RoutedEventArgs e)
    {
        try
        {
            _login.Owner = this;
            var web = await Browser.CreateAsync(_view, Path.Combine(_home, "Reader"), true);
            web.NavigationStarting += (_, a) => a.Cancel = a.Uri != Origin;
            web.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All);
            web.WebResourceRequested += LocalResource;
            web.WebMessageReceived += Command;
            web.Navigate(Origin);
        }
        catch (Exception)
        {
            if (!_silent) MessageBox.Show("无法打开本机阅读器。请确认已安装 Microsoft Edge WebView2 运行时。", "空间拾光");
            Close();
        }
    }

    private void LocalResource(object? sender, CoreWebView2WebResourceRequestedEventArgs e)
    {
        var env = _view.CoreWebView2.Environment;
        const string headers = "\r\nCache-Control: no-store\r\nX-Content-Type-Options: nosniff";
        string url = e.Request.Uri;
        if (e.Request.Method == "GET" && url == Origin)
        {
            e.Response = env.CreateWebResourceResponse(new MemoryStream(_shell, false), 200, "OK",
                "Content-Type: text/html; charset=utf-8" + headers);
            return;
        }
        if (_vault != null && e.Request.Method == "GET" && url.StartsWith(Origin, StringComparison.Ordinal))
        {
            string key = url[Origin.Length..];
            try
            {
                if ((Photo.SafeName(key) || Photo.SafeName(key, true)) && Disk.FileAt(_vault.Root, key))
                {
                    var file = Disk.Resolve(_vault.Root, key);
                    var mime = Path.GetExtension(file) switch
                    {
                        ".png" => "image/png",
                        ".gif" => "image/gif",
                        ".webp" => "image/webp",
                        _ => "image/jpeg"
                    };
                    var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
                    e.Response = env.CreateWebResourceResponse(stream, 200, "OK", "Content-Type: " + mime + headers);
                    return;
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArchiveException) { }
        }
        e.Response = env.CreateWebResourceResponse(null, 404, "Not Found", "Cache-Control: no-store");
    }

    private void Send(object value)
    {
        if (!_closing) _view.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(value, Wire.Json));
    }

    private void Progress(string title, string detail = "", bool pausable = false) =>
        Send(new { type = "progress", title, detail, pausable });

    private void SelectAccount(string account)
    {
        _vault = new Vault(_home, account);
        _book = null;
        Disk.Save(LastUsed, Encoding.ASCII.GetBytes(account));
    }

    private async Task ReloadAsync()
    {
        var current = _vault;
        var data = await Task.Run(() => current?.Read());
        _book = data == null ? null : await Task.Run(() => Reconstruction.Build(data));
        _accounts = Vault.Accounts(_home);
        var status = new
        {
            type = "state",
            book = _book,
            online = _login.Account != null,
            match = _login.Account != null && _login.Account == current?.Account,
            account = Wire.Mask(_login.Account ?? ""),
            sessions = _accounts.Select(Wire.Mask).ToArray(),
            active = Array.IndexOf(_accounts, current?.Account ?? ""),
            progress = current?.State().Channels
        };
        string json = await Task.Run(() => JsonSerializer.Serialize(status, Wire.Json));
        if (!_closing) _view.CoreWebView2.PostWebMessageAsJson(json);
    }

    private void AccountVerified(string account)
    {
        if (_closing) return;
        if (_job != null) { _pendingLogin = account; return; }
        _ = RunAsync(async _ =>
        {
            SelectAccount(account);
            await ReloadAsync();
            Send(new { type = "signed" });
            return "已登录 " + Wire.Mask(account);
        });
    }

    private async Task RunAsync(Func<CancellationToken, Task<string>> run)
    {
        if (_job != null || _closing) return;
        using var cancel = new CancellationTokenSource();
        _job = cancel;
        string message = "";
        bool error = false;
        try { message = await run(cancel.Token); }
        catch (Exception ex)
        {
            error = ex is not OperationCanceledException;
            message = ex switch
            {
                OperationCanceledException => "已暂停，完整页面和已缓存的图片均已保留。",
                ArchiveException a => a.Message,
                JsonException or FormatException => "资料格式无法识别。请使用完整导出文件。",
                IOException or UnauthorizedAccessException => "文件读写失败。请检查目录、占用情况和磁盘空间。",
                _ => "这一步未能完成。已保存的内容仍在本机。"
            };
            try { if (!_closing) await ReloadAsync(); }
            catch (Exception)
            {
                // Never leave the old account's content on screen after a failed switch.
                _vault = null;
                _book = null;
                Send(new { type = "state", book = (Book?)null, sessions = _accounts.Select(Wire.Mask).ToArray(), active = -1 });
            }
        }
        finally
        {
            _job = null;
            if (_closing) Close();
            else
            {
                Send(new { type = "done", message, error });
                if (_pendingLogin is { } login) { _pendingLogin = null; AccountVerified(login); }
            }
        }
    }

    private sealed record Instruction(string Type, int Index = -1, string? Aliases = null,
        string? Key = null, string? Mark = null, string? Note = null, string[]? Channels = null,
        bool Restart = false, bool Photos = false, bool Retry = false, string? Before = null);

    private void Command(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        if (e.Source != Origin || e.WebMessageAsJson.Length > 65536) return;
        try
        {
            var request = JsonSerializer.Deserialize<Instruction>(e.WebMessageAsJson, Wire.Json);
            if (request == null) return;
            if (request.Type == "pause") { _job?.Cancel(); return; }
            _ = RunAsync(token => ExecuteAsync(request, token));
        }
        catch (JsonException) { }
    }

    private async Task<string> ExecuteAsync(Instruction request, CancellationToken token)
    {
        switch (request.Type)
        {
            case "ready":
                string? last = File.Exists(LastUsed) ? Encoding.ASCII.GetString(Disk.Read(LastUsed, 40)) : null;
                string[] existing = Vault.Accounts(_home);
                if (existing.Length > 0) SelectAccount(existing.Contains(last) ? last! : existing[0]);
                await ReloadAsync();
                return "";
            case "login":
                await _login.OpenAsync();
                return "";
            case "logout":
                Progress("正在清除本机登录状态");
                await _login.ClearAsync();
                await ReloadAsync();
                return "登录状态已清除。本机档案仍保留。";
            case "switch" when request.Index >= 0 && request.Index < _accounts.Length:
                SelectAccount(_accounts[request.Index]);
                await ReloadAsync();
                return "";
            case "import":
                var file = new OpenFileDialog
                {
                    Title = "选择原始导出 JSON 或旧版 HTML",
                    Filter = "空间档案|*.json;*.html",
                    Multiselect = false,
                    CheckFileExists = true
                };
                if (file.ShowDialog(this) != true) return "";
                Progress("正在读取旧档案", "清洗记录并核对所属账号");
                var batch = await Task.Run(() => LegacyReader.Load(file.FileName), token);
                var destination = new Vault(_home, batch.Account);
                await Task.Run(() => destination.Store(batch), token);
                SelectAccount(batch.Account);
                await ReloadAsync();
                Send(new { type = "imported" });
                return $"已读取 {batch.Items.Count:N0} 条来源记录。";
        }
        var vault = _vault ?? throw new ArchiveException("请先登录或导入旧档案。");
        string answer;
        switch (request.Type)
        {
            case "aliases":
                vault.Save(vault.Profile() with { Aliases = Profile.ParseAliases(request.Aliases ?? "") });
                answer = "已按曾用昵称重新整理。";
                break;
            case "review" when Wire.IsHash(request.Key) && request.Mark is "mine" or "other" or "unsure" or "reset":
                if (_book?.Cards.Any(c => c.Key == request.Key && c.Type is "clue" or "fragment") != true)
                    throw new ArchiveException("这条线索已更新，请重新选择。");
                var settings = vault.Profile();
                if (request.Mark == "reset") settings.Reviews.Remove(request.Key!);
                else
                {
                    string note = (request.Note ?? "").Trim();
                    settings.Reviews[request.Key!] = new Review(request.Mark, note[..Math.Min(500, note.Length)]);
                }
                vault.Save(settings);
                answer = "已保存在本机。";
                break;
            case "detach" when Wire.IsHash(request.Key):
                if (_book?.Rows.Any(r => r.Key == request.Key && r.Kind is "点赞" or "评论" or "转发") != true)
                    throw new ArchiveException("这条记录无法单独拆分。");
                var profile = vault.Profile();
                if (!profile.Detached.Add(request.Key!)) profile.Detached.Remove(request.Key!);
                vault.Save(profile);
                answer = "已重新整理。全部来源仍可查阅。";
                break;
            case "attach":
                var source = Folder("选择含有图片清单的本地照片目录");
                if (source == null) return "";
                Progress("正在核对照片", "根据账号、原地址和文件摘要匹配本机图片");
                var n = await Task.Run(() => PhotoArchive.Import(vault, source), token);
                answer = $"已接入 {n:N0} 份本地图片。";
                break;
            case "capture":
                if (vault.Account != _login.Account) throw new ArchiveException("请先登录当前档案所属的账号。");
                if (request.Aliases != null) vault.Save(vault.Profile() with { Aliases = Profile.ParseAliases(request.Aliases) });
                long before = string.IsNullOrWhiteSpace(request.Before) ? 0 :
                    (Calendar.Exact(request.Before + " 23:59:59") ?? throw new ArchiveException("请选择有效的历史日期。")).ToUnixTimeSeconds();
                await Capture.RunAsync(vault, _login.Source, request.Channels ?? [], request.Restart, before, step =>
                {
                    var p = step.Position;
                    var count = p.Total >= 0 ? $"{p.Offset:N0} / {p.Total:N0}" : $"{p.Offset:N0}";
                    var oldest = p.Oldest == null ? "" : "  ·  最早 " + new When(p.Oldest).Display[..10];
                    Progress("读取" + Capture.Label(step.Channel), $"已保存 {p.Pages} 页  ·  {count} 条" + oldest, true);
                }, token);
                if (request.Photos) await CacheAsync(vault, false, token);
                Progress("正在清洗与重建", "保留原始线索，核对时间、作者和图片");
                answer = "本轮抓取完成。未能确认作者的条目已标为存疑。";
                break;
            case "cache":
                int saved = await CacheAsync(vault, request.Retry, token);
                answer = $"本次保存 {saved} 个图片地址的内容。";
                break;
            case "export":
                var parent = Folder("选择离线档案的保存位置");
                if (parent == null || _book == null) return "";
                Progress("正在生成离线档案", "复制缓存图片、核对记录与可搜索网页");
                string path = await Task.Run(() => Reader.Export(vault, parent, _book), token);
                Send(new { type = "exported", path });
                return "离线档案已保存。";
            default: throw new ArchiveException("无法识别此操作。");
        }
        await ReloadAsync();
        return answer;
    }

    private async Task<int> CacheAsync(Vault vault, bool retry, CancellationToken token)
    {
        var input = await Task.Run(vault.Read, token);
        return await new PhotoCache(vault).RunAsync(input, retry, (num, total, saved) =>
            Progress("正在缓存图片", $"已检查 {num:N0} / {total:N0} 个地址  ·  保存 {saved:N0} 个", true), token);
    }

    private string? Folder(string title)
    {
        var dialog = new OpenFolderDialog { Title = title };
        return dialog.ShowDialog(this) == true ? dialog.FolderName : null;
    }
}
