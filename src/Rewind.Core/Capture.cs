namespace Rewind.Core;

public sealed record Position(int Offset = 0, int Total = -1, int Pages = 0, bool Complete = false,
    string[]? Recent = null, long? Oldest = null, long Before = 0);
public sealed record CaptureState
{
    public Dictionary<string, Position> Channels { get; init; } = [];
}

public sealed record PageQuery(string Account, string Channel, int Offset, int Count, long Before);
public sealed record PageResult(string Account, List<Evidence> Items, int Total = -1, bool? More = null);
public sealed record ProgressInfo(string Channel, Position Position);

public interface IPageSource
{
    Task<PageResult> FetchAsync(PageQuery query, CancellationToken cancellation);
}

public static class Capture
{
    public static readonly string[] Channels = ["posts", "feed", "board"];
    public static string Label(string channel) => channel switch
    {
        "posts" => "原帖",
        "feed" => "历史互动",
        "board" => "留言板",
        _ => "未知"
    };

    public static async Task RunAsync(Vault vault, IPageSource source, string[] selected,
        bool restart, long before, Action<ProgressInfo> progress, CancellationToken cancellation,
        TimeSpan? interval = null)
    {
        if (selected.Length == 0 || selected.Except(Channels).Any())
            throw new ArchiveException("请至少选择一种资料。");
        var state = vault.State();
        if (restart)
        {
            foreach (var key in selected) state.Channels.Remove(key);
            vault.Save(state);
        }
        bool first = true;
        foreach (string name in selected.Distinct())
        {
            long limit = name == "feed" ? before : 0;
            var pos = state.Channels.GetValueOrDefault(name) ?? new Position(Before: limit);
            if (pos.Before != limit) throw new ArchiveException("时间范围已变，请选“从头检查”开始新的抓取。");
            if (pos.Complete) continue;
            int count = name == "feed" ? 100 : 30;
            while (true)
            {
                cancellation.ThrowIfCancellationRequested();
                progress(new ProgressInfo(name, pos));
                if (!first) await Task.Delay(interval ?? TimeSpan.FromMilliseconds(1800), cancellation);
                first = false;
                var query = new PageQuery(vault.Account, name, pos.Offset, count, limit);
                var page = await source.FetchAsync(query, cancellation);
                if (page.Account != vault.Account) throw new ArchiveException("登录账号已改变。本页未保存。");
                if (page.Items.Count > 1000 || page.Items.Any(e => e.Origin != name))
                    throw new ArchiveException("本页数据异常。已保留先前的记录。");
                int rows = page.Items.Count;
                int total = page.Total >= 0 ? page.Total : pos.Total;
                if (rows == 0 && (page.More == true || pos.Offset < total))
                    throw new ArchiveException("服务返回空页，但仍提示有更多记录。已暂停，可稍后继续。");
                if (rows == 0 && total < 0 && page.More is null)
                    throw new ArchiveException("无法确认是否已经到底，保留当前进度。");

                string fingerprint = Wire.Hash(string.Join("|", page.Items.Select(i => i.Key()).Order()));
                if (rows > 0 && (pos.Recent ?? []).Contains(fingerprint))
                    throw new ArchiveException("服务连续返回了看过的页面。已暂停，保留原来的进度。");
                int next = checked(pos.Offset + rows);
                bool complete = rows == 0 || page.More == false || page.More is null && total >= 0 && next >= total;
                var oldest = page.Items.Select(i => i.Time.Epoch).Append(pos.Oldest).Min();
                vault.Store(new Batch(vault.Account, page.Items));
                pos = new Position(next, total, pos.Pages + 1, complete,
                    (pos.Recent ?? []).Append(fingerprint).TakeLast(8).ToArray(), oldest, limit);
                state.Channels[name] = pos;
                vault.Save(state);
                progress(new ProgressInfo(name, pos));
                if (complete) break;
            }
        }
    }
}
