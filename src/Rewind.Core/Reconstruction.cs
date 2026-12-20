namespace Rewind.Core;

public sealed class Reconstruction
{
    private const long Day = 86400;
    private readonly Library _library;
    private readonly List<Row> _rows = [];
    private readonly List<Trace> _traces = [];
    private readonly List<Photo> _photos = [];
    private readonly List<Card> _cards = [];
    private readonly Dictionary<string, int> _slots = new();
    private int _folded;

    public static Book Build(Library library)
    {
        var pass = new Reconstruction(library);
        pass.BuildCards();
        return pass.Finish();
    }

    private Reconstruction(Library library)
    {
        _library = library;
        var aliases = library.Profile.Aliases.ToHashSet(StringComparer.Ordinal);
        foreach (var item in library.Items)
        {
            string key = item.Key();
            var clean = TextRules.Clean(item.Content);
            var row = new Row(_rows.Count, item, key, clean, TextRules.Parse(item, clean, aliases),
                item.Images.Select(PhotoLink.Fingerprint).Where(x => x != "").ToHashSet(),
                library.Profile.Detached.Contains(key));
            _rows.Add(row);
            _traces.Add(new Trace(key, TextRules.KindName(item.Kind), TextRules.Source(item.Origin),
                item.Time.Display, item.Time.Accuracy, TextRules.Clean(item.Time.Raw),
                TextRules.Clean(item.Actor) is { Length: > 0 } name ? name : Wire.Mask(item.ActorId),
                clean, TextRules.Clean(item.Action), item.Images.Select(PhotoSlot).Distinct().ToArray(), row.Detached));
        }
    }

    private int PhotoSlot(string url)
    {
        var file = _library.Photos.Get(url);
        string key = file.Ready ? file.File : Wire.Hash(url);
        if (_slots.TryGetValue(key, out int slot)) return slot;
        slot = _photos.Count;
        _photos.Add(file);
        _slots[key] = slot;
        return slot;
    }

    private void BuildCards()
    {
        var posts = _rows.Where(r => r.Item.Kind == Kind.Post)
            .GroupBy(r => r.Item.PostId.Length > 0 ? "id/" + r.Item.PostId + "/" + r.Item.ActorId : r.Key)
            .Select(g => g.OrderByDescending(r => r.Item.Origin == "posts").ToList()).ToList();

        var targets = posts.Where(p => p[0].Item.ActorId == _library.Account && p[0].Item.PostId.Length > 0)
            .ToDictionary(p => p[0].Item.PostId);
        var byText = posts.Where(p => p[0].Item.ActorId == _library.Account && p[0].Clean != "")
            .ToLookup(p => p[0].Clean);

        var hints = _rows.Where(x => x.Item.Kind is Kind.Like or Kind.Comment or Kind.Forward).ToList();
        var legacy = _rows.Where(x => x.Item.Kind == Kind.Legacy && x.Clean != "").ToList();
        var copies = legacy.ToLookup(x => x.Item.Content);
        var claimed = new HashSet<int>();
        var orphaned = new List<Row>();

        // A historic export may already have one synthetic entry per raw string.
        // Use it as supporting evidence once. Never turn a blank aggregate into a post.
        var bundles = new List<List<Row>>();
        foreach (var point in hints.Where(x => x.Detached))
            bundles.Add([point]);
        foreach (var point in hints.Where(x => !x.Detached && x.Item.PostId.Length > 0)
                     .GroupBy(x => x.Item.PostId))
        {
            if (targets.TryGetValue(point.Key, out var post)) post.AddRange(point);
            else bundles.Add(point.ToList());
        }

        foreach (var item in hints.Where(x => !x.Detached && x.Item.PostId.Length == 0))
        {
            if (item.Clean == "") orphaned.Add(item);
        }

        // Different prefixes, forwarded quotes and native IDs must never be collapsed by body alone.
        var unlabeled = hints.Where(x => !x.Detached && x.Item.PostId.Length == 0 && x.Clean != "");
        foreach (var group in unlabeled.GroupBy(r => (r.Quote.Prefix, r.Quote.Text, r.Quote.Tag)))
        {
            List<Row>? cluster = null;
            foreach (var r in group.OrderBy(x => x.Epoch).ThenBy(x => x.Key, StringComparer.Ordinal))
            {
                if (cluster == null || !Compatible(cluster, r))
                {
                    cluster = [];
                    bundles.Add(cluster);
                }
                cluster.Add(r);
            }
        }

        foreach (var combined in bundles.OrderByDescending(g => g.Count))
        {
            foreach (var raw in combined.Select(r => r.Item.Content).Where(t => t.Length > 0).Distinct().ToList())
            {
                foreach (var copy in copies[raw].Where(x => !x.Detached && claimed.Add(x.Index)))
                    combined.Add(copy);
            }
        }
        foreach (var copy in legacy.Where(x => !claimed.Contains(x.Index))) bundles.Add([copy]);

        foreach (var combined in bundles)
        {
            var lead = combined.FirstOrDefault(x => x.Clean != "") ?? combined[0];
            if (TextRules.CaptionOnly(lead.Clean) && lead.Item.PostId.Length == 0)
            {
                Emit("fragment", lead, combined);
                continue;
            }
            if (!lead.Detached && lead.Quote.Tag == "alias" && lead.Item.PostId.Length == 0)
            {
                var candidates = byText[lead.Quote.Text].Where(post => Plausible(post[0], combined)).ToList();
                if (candidates.Count == 1)
                {
                    candidates[0].AddRange(combined);
                    continue;
                }
            }
            Emit("clue", lead, combined);
        }
        foreach (var group in posts) Emit("post", group[0], group);
        foreach (var single in orphaned.Concat(_rows.Where(r => r.Item.Kind == Kind.Other && r.Item.Images.Length > 0)))
            Emit("fragment", single, [single]);

        BuildMessages();
    }

    private static bool Compatible(List<Row> cluster, Row next)
    {
        var head = cluster[0];
        var prev = cluster[^1];
        if (head.Epoch is null || next.Epoch is null) return false;
        long span = next.Epoch.Value - head.Epoch.Value;
        long gap = next.Epoch.Value - prev.Epoch!.Value;
        bool shared = next.Resources.Overlaps(head.Resources) || next.Resources.Overlaps(prev.Resources);
        if (TextRules.CaptionOnly(head.Clean))
            return shared && span <= 45 * Day && next.Resources.SetEquals(head.Resources);
        if (span > 365 * Day || gap > 180 * Day) return false;
        if (shared) return true;
        if (head.Resources.Count > 0 && next.Resources.Count > 0 && !shared &&
            head.Item.Kind == next.Item.Kind) return false;
        if (head.Quote.Text.Length <= 4 && gap > 7 * Day) return false;
        return gap <= 45 * Day;
    }

    private static bool Plausible(Row post, List<Row> clues)
    {
        if (post.Epoch is null || clues.All(c => c.Epoch is null)) return false;
        var first = clues.Min(x => x.Epoch)!.Value;
        long delta = first - post.Epoch.Value;
        if (delta < -120) return false;
        if (clues.Any(x => x.Resources.Overlaps(post.Resources))) return delta < 366 * Day;
        return delta <= (post.Clean.Length <= 4 ? 2 : 14) * Day;
    }

    private void BuildMessages()
    {
        var list = _rows.Where(r => r.Item.Kind == Kind.Board);
        foreach (var group in list.GroupBy(r => r.Detached || r.Epoch == null || r.Item.ActorId == ""
                     ? r.Key : Wire.Hash($"{r.Item.ActorId}|{r.Epoch / 60}|{r.Clean}")))
        {
            // Pair off copies from different sources one-to-one. Two identical messages
            // from the same minute in a single source remain two distinct messages.
            var slots = new List<List<Row>>();
            foreach (var source in group.GroupBy(r => r.Item.Origin))
            {
                int i = 0;
                foreach (var row in source)
                {
                    if (i == slots.Count) slots.Add([]);
                    slots[i++].Add(row);
                }
            }
            foreach (var pair in slots) Emit("board", pair[0], pair);
        }
    }

    private void Emit(string type, Row lead, List<Row> group)
    {
        var original = type == "post";
        var board = type == "board";
        bool own = original && lead.Item.ActorId == _library.Account;
        string attribution = board ? "message" : own ? "mine" : original && lead.Item.ActorId.Length > 0
            ? "other" : lead.Quote.Tag;
        var time = original || board ? lead : group.Where(x => x.Epoch.HasValue).MinBy(x => x.Epoch) ?? lead;
        string latest = group.Where(x => x.Epoch.HasValue).MaxBy(x => x.Epoch)?.Item.Time.Display ?? "";
        var proof = group.OrderBy(x => x.Epoch ?? long.MaxValue).ThenBy(x => x.Key, StringComparer.Ordinal)
            .Select(x => x.Index).ToArray();
        var visible = group.Where(r => r.Item.Kind != Kind.Legacy).ToList();
        var anchor = original || board ? lead : group.FirstOrDefault(r => r.Item.Kind == Kind.Legacy)
            ?? group.MinBy(r => r.Key, StringComparer.Ordinal)!;
        var id = Wire.Hash(type + "/" + (original && lead.Item.PostId.Length > 0
            ? lead.Item.PostId + "/" + lead.Item.ActorId : anchor.Key));
        var photoIds = group.SelectMany(r => _traces[r.Index].Pictures).Distinct()
            .OrderByDescending(i => _photos[i].Ready).ToArray();
        string reason = attribution switch
        {
            "mine" => "原帖记录中的作者账号与本档案一致。",
            "alias" => "摘录开头与曾用昵称一致。昵称可重名，无法单独确认作者。",
            "other" when original => "原帖作者账号与本档案不同。",
            "other" => "摘录开头可能是其他人的昵称，也可能只是正文。",
            "forward" => "含转发标记，引用的文字可能属于其他人。",
            "message" => "留言单独收录，未作为说说重建。",
            _ when type == "fragment" => "这条互动没有可靠的原文或原帖编号，单独保存线索。",
            _ => "缺少能确认作者的账号。互动发起人可能只是点赞或评论的人。"
        };
        if (lead.Item.Missing) reason += " 原存档带有删除标记，未在线核实。";
        string join = visible.Count <= 1 ? "" : board ? "同一发送者、同分钟、同文的跨来源副本"
            : type == "fragment" ? "同一图片资源的相近互动，不能据此确定原帖数量"
            : visible.All(r => r.Item.PostId.Length > 0) ? "原帖编号一致"
            : original ? "曾用昵称、文字和发帖附近的互动吻合，关联可能有误"
            : "相同摘录，时间接近或有共同照片，可能来自同一条说说";
        string title = original ? (own ? "我的原帖" : "存档原帖") : board ? _traces[lead.Index].Actor
            : lead.Quote.Prefix;
        string body = original || board || lead.Quote.Tag is "unknown" or "forward" or "other"
            ? lead.Clean : lead.Quote.Text;
        _cards.Add(new Card(id, type, time.Item.Time.Display, time.Item.Time.Accuracy, latest,
            title, body, attribution, reason, join, proof, photoIds, _library.Profile.Reviews.GetValueOrDefault(id)));
        if (type is "clue" or "post" or "fragment" && group.Count > 1) _folded += group.Count - 1;
    }

    private Book Finish()
    {
        var links = _library.Items.SelectMany(x => x.Images).Distinct().ToList();
        var stats = new Metrics(_cards.Count(c => c.Type == "post"), _cards.Count(c => c.Type == "clue"),
            _cards.Count(c => c.Type == "fragment"), _cards.Count(c => c.Type == "board"),
            _rows.Count(x => x.Item.Kind is not (Kind.Post or Kind.Legacy or Kind.Board)) + _cards.Count(c => c.Type == "board"),
            links.Count, links.Count(u => _library.Photos.Get(u).Ready), _photos.Count(p => p.Ready),
            _rows.Count(r => r.Epoch.HasValue), _rows.Count(r => r.Item.Time.Accuracy == "estimated"), _folded);
        return new Book(Wire.Mask(_library.Account), _library.Profile.Aliases,
            _cards.OrderByDescending(c => c.Date, StringComparer.Ordinal).ThenBy(c => c.Key, StringComparer.Ordinal).ToList(),
            _traces, _photos, stats);
    }
}
