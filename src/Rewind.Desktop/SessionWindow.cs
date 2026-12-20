using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using Rewind.Core;

namespace Rewind.Desktop;

internal sealed class SessionWindow : Window
{
    private readonly WebView2 _web = new();
    private readonly TextBlock _label = new() { Margin = new Thickness(16), FontSize = 14 };
    private readonly string _root;
    private bool _closed;
    private CancellationTokenSource? _watch;
    private QzoneSource? _source;
    public string? Account { get; private set; }
    public event Action<string>? LoggedIn;
    public QzoneSource Source => _source ?? throw new ArchiveException("请先扫码登录。");

    public SessionWindow(string home)
    {
        _root = Path.Combine(home, "Session");
        Title = "空间拾光  ·  QQ 空间登录";
        Width = 1070;
        Height = 730;
        MinWidth = 760;
        MinHeight = 530;
        Background = Brushes.White;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        var dock = new DockPanel();
        var top = new DockPanel { Background = new SolidColorBrush(Color.FromRgb(236, 245, 240)) };
        var refresh = new Button { Content = "刷新登录页", Margin = new Thickness(12), Padding = new Thickness(12, 4, 12, 4) };
        refresh.Click += (_, _) => Begin();
        DockPanel.SetDock(refresh, Dock.Right);
        top.Children.Add(refresh);
        top.Children.Add(_label);
        DockPanel.SetDock(top, Dock.Top);
        dock.Children.Add(top);
        dock.Children.Add(_web);
        Content = dock;
        Closing += (_, e) =>
        {
            if (_closed) return;
            e.Cancel = true;
            _watch?.Cancel();
            Hide();
        };
    }

    private async Task EnsureAsync()
    {
        if (_source != null) return;
        var core = await Browser.CreateAsync(_web, _root, false);
        core.NavigationStarting += (_, e) =>
        {
            if (e.Uri != "about:blank" && !Browser.Tencent(e.Uri)) e.Cancel = true;
        };
        _source = new QzoneSource(core);
    }

    public async Task OpenAsync()
    {
        Show();
        Activate();
        _label.Text = "正在打开腾讯登录页…";
        await EnsureAsync();
        Begin();
    }

    private void Begin()
    {
        if (_source == null) return;
        Account = null;
        _watch?.Cancel();
        _watch = new CancellationTokenSource();
        _label.Text = "请用手机 QQ 扫码。登录成功后会自动回到档案，登录状态由本机浏览器保管。";
        _web.CoreWebView2.Navigate("https://qzone.qq.com/");
        _ = CheckAsync(_watch.Token);
    }

    private async Task CheckAsync(CancellationToken token)
    {
        try
        {
            for (int i = 0; i < 300; i++)
            {
                await Task.Delay(1100, token);
                if (!Browser.OwnPage(_web.CoreWebView2.Source)) continue;
                string? current = await Source.VerifyAsync(token);
                token.ThrowIfCancellationRequested();
                if (current == null) continue;
                Account = current;
                Hide();
                LoggedIn?.Invoke(current);
                return;
            }
            _label.Text = "还未检测到有效登录。请刷新登录页后重试。";
        }
        catch (OperationCanceledException) { }
        catch (Exception) { if (!token.IsCancellationRequested) _label.Text = "未能确认登录状态。请刷新登录页。"; }
    }

    public async Task ClearAsync()
    {
        _watch?.Cancel();
        Account = null;
        if (_source == null && !Directory.Exists(_root)) return;
        if (_source == null)
        {
            _label.Text = "正在清除登录状态…";
            Show();
        }
        await EnsureAsync();
        var core = _web.CoreWebView2;
        core.Stop();
        core.Navigate("about:blank");
        await core.Profile.ClearBrowsingDataAsync();
        Hide();
    }

    public void Shutdown()
    {
        _closed = true;
        _watch?.Cancel();
        _web.Dispose();
        Close();
    }
}
