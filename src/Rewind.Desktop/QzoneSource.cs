using System.IO;
using System.Text.Json;
using Microsoft.Web.WebView2.Core;
using Rewind.Core;

namespace Rewind.Desktop;

internal sealed class QzoneSource(CoreWebView2 browser) : IPageSource
{
    private static readonly string Request = Resource("request.js");
    private static readonly string Extract = Resource("extract.js");

    private static string Resource(string file)
    {
        using var stream = typeof(QzoneSource).Assembly.GetManifestResourceStream("Rewind.Transport." + file)
            ?? throw new InvalidOperationException();
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd().Trim().TrimEnd(';');
    }

    private sealed record Output(string Status, string? Account, List<Item>? Items, int Total = -1, bool? More = null);
    private sealed record Item(string Kind, string? Id, string? PostId, string? Actor, string? ActorId,
        string? Content, string? Stamp, string? Time, string? Action, string[]? Images);

    public async Task<string?> VerifyAsync(CancellationToken token)
    {
        try
        {
            var result = await ExecuteAsync(new PageQuery("", "verify", 0, 0, 0), token);
            return result.Status == "ok" && Wire.IsAccount(result.Account) ? result.Account : null;
        }
        catch (ArchiveException) { return null; }
    }

    private async Task<Output> ExecuteAsync(PageQuery query, CancellationToken cancellation)
    {
        var page = browser.Source;
        if (!Browser.OwnPage(page)) throw new ArchiveException("请重新登录 QQ 空间。");
        var key = "__rewind" + Guid.NewGuid().ToString("N");
        var arg = JsonSerializer.Serialize(query, Wire.Json);
        string script = "(()=>{if(location.origin!=='https://user.qzone.qq.com')return false;" +
            "window." + key + "=null;" + Request + "(" + arg + "," + Extract + ")" +
            ".then(x=>{if(Object.hasOwn(window,'" + key + "'))window." + key + "=x})" +
            ".catch(()=>{if(Object.hasOwn(window,'" + key + "'))window." + key + "={status:'network'}});return true})()";
        try
        {
            cancellation.ThrowIfCancellationRequested();
            if (await browser.ExecuteScriptAsync(script) != "true") throw new ArchiveException("登录页面暂不可用。");
            for (int i = 0; i < 95; i++)
            {
                await Task.Delay(i == 0 ? 55 : 230, cancellation);
                if (browser.Source != page) throw new ArchiveException("登录页面已改变，请重新确认登录。");
                var json = await browser.ExecuteScriptAsync("window." + key);
                if (json is "null" or "undefined" or "") continue;
                if (json.Length > 16_000_000) throw new ArchiveException("本页数据过大，已安全暂停。");
                return JsonSerializer.Deserialize<Output>(json, Wire.Json)
                    ?? throw new ArchiveException("未能识别服务响应，已暂停。");
            }
            throw new ArchiveException("读取超时。已保留完整页面，稍后可继续。");
        }
        finally
        {
            try { if (browser.Source == page) await browser.ExecuteScriptAsync("delete window." + key); }
            catch (Exception) { /* The login window may already have been closed. */ }
        }
    }

    public async Task<PageResult> FetchAsync(PageQuery query, CancellationToken cancellation)
    {
        var response = await ExecuteAsync(query, cancellation);
        if (response.Status != "ok" || response.Items == null || response.Account != query.Account)
            throw new ArchiveException(response.Status switch
            {
                "login" or "account" => "登录已失效或账号改变。请重新登录后继续。",
                "refused" => "腾讯暂未允许读取。已停止请求，请稍后检查空间登录和访问权限。",
                "network" => "连接中断。上次完整读取的页面已经保存。",
                "large" => "本页数据过大，已暂停。",
                _ => "当前返回格式无法识别。请保留进度，更新应用后再试。"
            });
        var rows = new List<Evidence>();
        var now = DateTimeOffset.UtcNow;
        foreach (var item in response.Items)
        {
            var kind = item.Kind switch
            {
                "post" => Kind.Post,
                "board" => Kind.Board,
                "like" => Kind.Like,
                "comment" => Kind.Comment,
                "forward" => Kind.Forward,
                "visit" => Kind.Visit,
                "other" => Kind.Other,
                _ => throw new ArchiveException("发现无法识别的记录。")
            };
            if (query.Channel == "posts" && (kind != Kind.Post || string.IsNullOrWhiteSpace(item.PostId))
                || query.Channel == "board" && kind != Kind.Board
                || query.Channel == "feed" && kind == Kind.Post)
                throw new ArchiveException("资料类型和请求不一致。");
            rows.Add(new Evidence
            {
                Origin = query.Channel,
                Kind = kind,
                Id = item.Id ?? "",
                PostId = item.PostId ?? "",
                ActorId = Wire.IsAccount(item.ActorId) ? item.ActorId! : "",
                Actor = item.Actor ?? "",
                Content = item.Content ?? "",
                Action = item.Action ?? "",
                Time = Calendar.Read(item.Stamp ?? "", item.Time ?? "", now),
                Images = PhotoLink.Accept(item.Images ?? [])
            });
        }
        return new PageResult(query.Account, rows, response.Total, response.More);
    }
}
