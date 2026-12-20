using System.Text;
using System.Text.Json;
using Rewind.Core;
using static Fixture;

if (args is ["--render", var path])
{
    Render(path);
    return 0;
}

int passed = 0, failed = 0;
void Test(string name, Action check)
{
    try { check(); passed++; Console.WriteLine("PASS " + name); }
    catch (Exception e) { failed++; Console.Error.WriteLine($"FAIL {name}\n{e}"); }
}

void Equal<T>(T expected, T result)
{
    if (!EqualityComparer<T>.Default.Equals(expected, result))
        throw new InvalidOperationException($"Expected {expected}, got {result}");
}

void Reject(Action attempt)
{
    try { attempt(); }
    catch (ArchiveException) { return; }
    throw new InvalidOperationException("Expected a controlled stop");
}

void Temp(Action<string> run)
{
    var dir = Directory.CreateTempSubdirectory("rewind-unit-");
    try { run(dir.FullName); }
    finally { dir.Delete(true); }
}

Book Build(params Evidence[] items) => Reconstruction.Build(Data(items));

var now = new DateTimeOffset(2018, 1, 2, 10, 0, 0, TimeSpan.FromHours(8));

Test("Discard zero timestamp and parse padded dates", () =>
{
    var result = Calendar.Read("0001-01-01T00:00:00Z", @"\t\t\t2014年9月2日 16:05\t\t", now);
    Equal("2014-09-02 16:05", result.Display);
    Equal("minute", result.Accuracy);
});
Test("Discard invalid calendar dates", () =>
{
    Equal(null, Calendar.Read("", "2015年2月30日 19:20", now).Epoch);
    Equal(null, Calendar.Read("", "2015年2月2日 25:20", now).Epoch);
});
Test("Explicit absolute time beats an imprecise label", () =>
    Equal("2016-01-02 02:00", Calendar.Read("2016-01-01T18:00:00Z", "昨天 15:30", now).Display));
Test("Relative date crosses New Year", () =>
{
    var date = Calendar.Read("", "前天 19:03", now);
    Equal("2017-12-31 19:03", date.Display);
    Equal("estimated", date.Accuracy);
    Equal("2017-12-17 12:44", Calendar.Read("", "12月17日 12:44", now).Display);
});
Test("Relative dates are unknown without a capture time", () =>
{
    Equal(null, Calendar.Read("", "昨天 23:59", null).Epoch);
    Equal(null, Calendar.Read("", "时间不详", now).Epoch);
    Equal("2018-01-02 09:58", Calendar.Read("", "2分钟前", now).Display);
});
Test("A literal Windows path is not formatting", () =>
{
    Equal(@"C:\temp\trip", TextRules.Clean(@"C:\temp\trip"));
    Equal("山野 ：远足", TextRules.Clean(@"\t\t山野 \t\t：\t\t远足\t\t"));
});
Test("Aliases preserve internal spaces and remove duplicate entries", () =>
    Equal("小 岛|纸飞机", string.Join('|', Profile.ParseAliases(" 小 岛，纸飞机\n小 岛"))));
Test("A friend reacting to a quote is not the author", () =>
{
    var b = Build(Like("A") with { ActorId = Account, Actor = "小岛", Content = "新朋友 ：下午见" });
    Equal("other", b.Cards.Single().Attribution);
    Equal(0, b.Stats.Originals);
});
Test("An exact old nickname remains uncertain", () =>
{
    var c = Build(Like("A")).Cards.Single();
    Equal("alias", c.Attribution);
    Equal(null, c.Review);
});
Test("Quoted forwards stay separate", () =>
{
    var b = Build(Like("1"), Like("2") with { Kind = Kind.Forward }, Like("3", "小岛 转了一条消息 来自纸飞机 ：明天见"));
    Equal(2, b.Cards.Count(c => c.Attribution == "forward"));
    Equal(3, b.Stats.Clues);
});
Test("Find repeated excerpts behind different whitespace", () =>
{
    var b = Build(Like("1"), Like("2", @"\t\t小岛 ：带上相机去散步\t\t") with { Kind = Kind.Comment });
    Equal(1, b.Stats.Clues);
    Equal(2, b.Cards.Single().Evidence.Length);
});
Test("Keep same-body text from different people separate", () =>
    Equal(2, Build(Like("1"), Like("2", "另一人 ：带上相机去散步")).Stats.Clues));
Test("Keep repeated short captions years apart separate", () =>
    Equal(2, Build(Like("1", "小岛 ：好呀"), Like("2", "小岛 ：好呀", 730)).Stats.Clues));
Test("Do not merge unknown timestamps by text", () =>
    Equal(2, Build(Like("1"), Like("2") with { Time = new When() }).Stats.Clues));
Test("Never collapse different visible posts with the same words", () =>
{
    var first = Like("1", "带上相机去散步") with { Kind = Kind.Post, ActorId = Account, PostId = "p1" };
    var b = Build(first, first with { Id = "2", PostId = "p2" }, Like("3"));
    Equal(2, b.Stats.Originals);
    Equal(1, b.Stats.Clues);
});
Test("Same native post across two sources and two reactions yields one card", () =>
{
    var first = Like("real", "带上相机去散步") with { Kind = Kind.Post, ActorId = Account, PostId = "p" };
    var b = Build(first, first with { Origin = "posts" }, Like("1"), Like("2") with { Kind = Kind.Comment });
    Equal("mine", b.Cards.Single().Attribution);
    Equal(4, b.Cards.Single().Evidence.Length);
});
Test("A reliable target ID can link even a blank reaction", () =>
{
    var post = Like("one") with { Kind = Kind.Post, PostId = "post", ActorId = Account };
    Equal(1, Build(post, Like("two", "") with { PostId = "post" }).Cards.Count);
});
Test("Blank visits, old synthetic objects and photo fragments never become posts", () =>
{
    var empty = Like("1", "");
    var b = Build(empty with { Kind = Kind.Visit }, empty with { Kind = Kind.Legacy },
        empty with { Kind = Kind.Comment, Images = [Url] }, empty with { Kind = Kind.Forward });
    Equal(0, b.Stats.Clues);
    Equal(2, b.Stats.Fragments);
    Equal(4, b.Rows.Count);
});
Test("Generic system captions do not connect unrelated pictures", () =>
{
    var first = Like("1", "小岛 发表说说") with { Images = [Url] };
    var b = Build(first, first with { Id = "2", Images = [Url.Replace("KEY", "ZED")] }, Like("3", "小岛 ："));
    Equal(0, b.Stats.Clues);
    Equal(3, b.Stats.Fragments);
});
Test("Pair duplicate messages one to one", () =>
{
    var first = Like("1", "好久不见") with { Kind = Kind.Board };
    var b = Build(first, first with { Id = "2" }, first with { Id = "3", Origin = "messages" });
    Equal(2, b.Stats.Messages);
    Equal(3, b.Cards.Sum(c => c.Evidence.Length));
});
Test("Manual splits and reviews survive reconstruction", () =>
{
    var lib = Data(Like("1"), Like("2"));
    var original = Reconstruction.Build(lib).Cards.Single();
    lib.Profile.Reviews[original.Key] = new Review("mine", "记起来了");
    Equal("mine", Reconstruction.Build(lib).Cards.Single().Review?.Mark);
    lib.Profile.Detached.Add(lib.Items[1].Key());
    Equal(2, Reconstruction.Build(lib).Stats.Clues);
    lib.Profile.Detached.Clear();
    Equal("记起来了", Reconstruction.Build(lib).Cards.Single().Review?.Note);
});
Test("Untrusted media inputs never reach the downloader", () =>
{
    foreach (var value in new[] { "file:///secret", "https://localhost/psc?/x", "https://user@a1.qpic.cn/psc?/a",
        "https://a1.qpic.cn:777/psc?/a", "https://a1.qpic.cn.attacker.invalid/psc?/a",
        "https://a1.qpic.cn/redirect?/a", "https://127.0.0.1/psc?/a", "javascript:alert(1)", "/ac/b.gif" })
        Equal(null, PhotoLink.Parse(value));
    Equal(Url, PhotoLink.Parse(Url.Replace("https:", "http:") + "#size")?.AbsoluteUri);
    Equal(false, Photo.SafeName("photos/../../../sensitive.jpg"));
});
Test("Deduplicate resources without losing the signed URL", () =>
{
    var second = Url.Replace("a1.", "a4.").Replace("/m&sample=one", "/b&sample=two");
    Equal(PhotoLink.Fingerprint(Url), PhotoLink.Fingerprint(second));
    Equal(false, PhotoLink.Fingerprint(Url) == PhotoLink.Fingerprint(Url.Replace("KEY", "ZED")));
    Equal(second, PhotoLink.Parse(second)?.AbsoluteUri);
});
Test("Do not infer from conflicting cached images", () =>
{
    string second = Url + "x", last = Url + "y";
    Photo FileFor(string value) => new("ok", $"photos/{Wire.Hash(value)}.jpg", $"thumbs/{Wire.Hash(value)}.jpg");
    var map = new PhotoIndex();
    map.Set(Url, FileFor("1"));
    map.Reconnect([Url, second, last]);
    Equal("linked", map.Get(last).State);
    map.Set(second, FileFor("2"));
    map.Reconnect([Url, second, last]);
    Equal(false, map.Get(last).Ready);
});
Test("HTML data import is inert and recovers the original capture date", () => Temp(dir =>
{
    var payload = new
    {
        userQQ = Account,
        generatedAt = "2018-01-02 10:00:00",
        activities = new[] { new { id = "a", type = 2, content = "小岛 ：明天见", timeText = "昨天 11:10", receiverQQ = Account } }
    };
    var html = Path.Combine(dir, "old.html");
    string encoded = Convert.ToBase64String(JsonSerializer.SerializeToUtf8Bytes(payload));
    File.WriteAllText(html, "<script>throw new Error();decodePayload(\"" + encoded + "\")</script>");
    var batch = LegacyReader.Load(html);
    Equal("2018-01-01 11:10", batch.Items.Single().Time.Display);
}));
Test("JSON with companion activity file and UTF-8 BOM", () => Temp(dir =>
{
    var p = Path.Combine(dir, Account + "_export.json");
    File.WriteAllText(p, """{"userQQ":"12345","moments":[{"id":"p","isReconstructed":false,"userQQ":"12345","senderQQ":"12345","content":"周末好"}]}""", new UTF8Encoding(true));
    File.WriteAllText(Path.Combine(dir, Account + "_activities.json"), """[{"id":"id1","senderQQ":"54321","receiverQQ":"12345","type":2,"imageURLs":null,"content":"周末好"}]""");
    Equal(2, LegacyReader.Load(p).Items.Count);
}));
Test("Mixed account imports are rejected", () => Temp(dir =>
{
    var p = Path.Combine(dir, "input.json");
    File.WriteAllText(p, """{"userQQ":"12345","moments":[{"userQQ":"98765"}]}""");
    Reject(() => LegacyReader.Load(p));
    Reject(() => new Vault(dir, "../private"));
    Reject(() => Disk.Resolve(dir, "../sibling"));
}));
Test("Batch replay and signed URL refresh retain one record with both variants", () => Temp(dir =>
{
    var v = new Vault(dir, Account);
    var first = Like("a") with { Images = [Url] };
    v.Store(new Batch(Account, [first]));
    v.Store(new Batch(Account, [first]));
    v.Store(new Batch(Account, [first with { Images = [Url + "fresh"] }]));
    Equal(2, v.Read().Items.Single().Images.Length);
    Reject(() => v.Store(new Batch("98765", [first])));
}));
Test("Feed IDs reused across actors preserve each event", () => Temp(dir =>
{
    var vault = new Vault(dir, Account);
    var row = Like("same") with { Origin = "feed" };
    vault.Store(new Batch(Account, [row, row with { ActorId = "65432" }]));
    Equal(2, vault.Read().Items.Count);
}));
Test("Damaged batches fail integrity verification", () => Temp(dir =>
{
    var v = new Vault(dir, Account);
    v.Store(new Batch(Account, [Like("a")]));
    File.AppendAllText(Directory.GetFiles(Path.Combine(v.Root, "inputs")).Single(), " ");
    Reject(() => v.Read());
}));
Test("Embedded reader includes the project license and responsible use notice", () =>
{
    var html = Reader.Html(Build(Like("demo")));
    Equal(true, html.Contains("MIT License"));
    Equal(true, html.Contains("Personal archive content and photos are excluded."));
    Equal(true, html.Contains("Copyright (c) 2026 fanshu-520"));
    Equal(true, html.Contains("Permission is hereby granted"));
    Equal(true, html.Contains("严禁将本工具用于任何非法用途"));
    Equal(true, Reader.Html(null).Contains("Qzone Rewind · " + Reader.Version + " · MIT License"));
});
Test("Export escapes active markup and removes download URLs", () => Temp(dir =>
{
    var v = new Vault(dir, Account);
    var book = Build(Like("1", "</script><script>alert(1)</script>") with { Images = [Url] });
    var result = Reader.Export(v, dir, book);
    var html = File.ReadAllText(Path.Combine(result, "打开档案.html"));
    Equal(false, html.Contains("</script><script>alert(1)</script>"));
    Equal(false, html.Contains("sample=one"));
    Equal(false, html.Contains("chrome.webview"));
    Equal(true, html.Contains("connect-src 'none'"));
    Equal(false, File.ReadAllText(Path.Combine(result, "整理结果.json")).Contains("qpic.cn"));
}));

void Run(Vault vault, Func<PageQuery, PageResult> page, bool restart = false, long before = 0,
    CancellationToken token = default, Action<ProgressInfo>? progress = null)
{
    Capture.RunAsync(vault, new Fake(page), ["feed"], restart, before, progress ?? (_ => { }), token, TimeSpan.Zero)
        .GetAwaiter().GetResult();
}

PageResult Reply(int offset, int count, int total) => new(Account,
    Enumerable.Range(offset, count).Select(n => Like("entry-" + n) with { Origin = "feed" }).ToList(), total);

Test("Paginate by returned rows instead of requested length", () => Temp(dir =>
{
    var v = new Vault(dir, Account);
    var seen = new List<int>();
    Run(v, q =>
    {
        seen.Add(q.Offset);
        return Reply(q.Offset, Math.Min(6, 13 - q.Offset), 13);
    });
    Equal("0,6,12", string.Join(',', seen));
    Equal(13, v.Read().Items.Count);
    Equal(true, v.State().Channels["feed"].Complete);
}));
Test("Refusal saves the last complete page, resume skips it", () => Temp(dir =>
{
    var v = new Vault(dir, Account);
    Reject(() => Run(v, q => q.Offset == 0 ? Reply(0, 2, 3) : throw new ArchiveException("stop")));
    Equal(2, v.State().Channels["feed"].Offset);
    Equal(2, v.Read().Items.Count);
    Run(v, q => { Equal(2, q.Offset); return Reply(2, 1, 3); });
    Equal(3, v.Read().Items.Count);
}));
Test("Stop on duplicate pages without advancing", () => Temp(dir =>
{
    var v = new Vault(dir, Account);
    Reject(() => Run(v, _ => Reply(0, 2, 5)));
    Equal(2, v.State().Channels["feed"].Offset);
    Equal(2, v.Read().Items.Count);
}));
Test("Reject contradictory blank pages", () => Temp(dir =>
{
    var v = new Vault(dir, Account);
    Reject(() => Run(v, _ => Reply(0, 0, 20)));
    Equal(false, v.State().Channels.ContainsKey("feed"));
}));
Test("Wrong account cannot contaminate the current vault", () => Temp(dir =>
{
    var v = new Vault(dir, Account);
    Reject(() => Run(v, _ => Reply(0, 2, 2) with { Account = "98765" }));
    Equal(0, v.Read().Items.Count);
}));
Test("Cancellation occurs on a durable page boundary", () => Temp(dir =>
{
    var v = new Vault(dir, Account);
    using var cts = new CancellationTokenSource();
    try
    {
        Run(v, q => Reply(q.Offset, 2, 20), token: cts.Token,
            progress: info => { if (info.Position.Pages == 1) cts.Cancel(); });
        throw new InvalidOperationException("Not cancelled");
    }
    catch (OperationCanceledException) { }
    Equal(2, v.Read().Items.Count);
    Equal(2, v.State().Channels["feed"].Offset);
}));
Test("Changing date ranges requires a fresh cursor, preserving old evidence", () => Temp(dir =>
{
    var v = new Vault(dir, Account);
    Run(v, _ => Reply(0, 2, 2));
    Reject(() => Run(v, _ => Reply(0, 1, 1), before: 1));
    Run(v, _ => Reply(0, 1, 1), true, 1);
    Equal(2, v.Read().Items.Count);
    Equal(1L, v.State().Channels["feed"].Before);
}));

Console.WriteLine($"{passed} passed, {failed} failed");
return failed == 0 ? 0 : 1;

internal sealed class Fake(Func<PageQuery, PageResult> fetch) : IPageSource
{
    public Task<PageResult> FetchAsync(PageQuery query, CancellationToken cancellation) =>
        Task.FromResult(fetch(query));
}
