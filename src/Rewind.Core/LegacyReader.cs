using System.Text;
using System.Text.Json;

namespace Rewind.Core;

internal static class Fields
{
    public static string Value(this JsonElement el, string key) =>
        el.ValueKind == JsonValueKind.Object && el.TryGetProperty(key, out var prop) &&
        prop.ValueKind is JsonValueKind.String or JsonValueKind.Number ? prop.ToString() : "";

    public static bool Flag(this JsonElement el, string key) => el.TryGetProperty(key, out var prop)
        && prop.ValueKind == JsonValueKind.True;

    public static IEnumerable<JsonElement> Rows(this JsonElement el, string key)
    {
        if (el.ValueKind != JsonValueKind.Object || !el.TryGetProperty(key, out var rows)
            || rows.ValueKind == JsonValueKind.Null) return [];
        if (rows.ValueKind != JsonValueKind.Array) throw new ArchiveException("列表格式不符合预期。");
        return rows.EnumerateArray();
    }
}

public static class LegacyReader
{
    // The old HTML format contains a base64 JSON object. Never navigate to or run imported HTML.
    public static JsonDocument ReadHtml(string input)
    {
        var text = Encoding.UTF8.GetString(Disk.Read(input));
        const string start = "decodePayload(\"";
        int i = text.IndexOf(start, StringComparison.Ordinal);
        if (i < 0) throw new ArchiveException("没有找到可读取的旧版网页数据。");
        i += start.Length;
        int end = text.IndexOf('"', i);
        if (end < 0) throw new ArchiveException("网页内的数据不完整。");
        var payload = JsonSerializer.Deserialize<string>(text[(i - 1)..(end + 1)]) ?? "";
        return JsonDocument.Parse(Convert.FromBase64String(payload));
    }

    private static JsonDocument Document(string file)
    {
        byte[] bytes = Disk.Read(file);
        var content = bytes.AsMemory(bytes.AsSpan().StartsWith(Encoding.UTF8.GetPreamble()) ? 3 : 0);
        return JsonDocument.Parse(content);
    }

    public static Batch Load(string path, DateTimeOffset? capture = null)
    {
        path = Path.GetFullPath(path);
        string directory = Path.GetDirectoryName(path)!;
        bool web = path.EndsWith(".html", StringComparison.OrdinalIgnoreCase);
        using var selected = web ? ReadHtml(path) : Document(path);
        var root = selected.RootElement;
        var array = root.ValueKind == JsonValueKind.Array;
        string owner = array && root.GetArrayLength() > 0 ? root[0].Value("receiverQQ") : root.Value("userQQ");
        if (!Wire.IsAccount(owner)) throw new ArchiveException("找不到存档所属的 QQ 号。请选原始导出 JSON 或旧版网页。");

        string Side(string suffix) => Disk.Resolve(directory, owner + suffix);
        var viewer = Side("_view.html");
        var export = Side("_export.json");
        var events = Side("_activities.json");
        using var companion = array && File.Exists(export) ? Document(export) : null;
        using var extra = !array && File.Exists(events) ? Document(events) : null;
        if (companion != null && companion.RootElement.Value("userQQ") != owner)
            throw new ArchiveException("同目录的两份存档属于不同账号。");
        var main = companion?.RootElement ?? root;
        capture ??= Calendar.Exact(main.Value("generatedAt"));
        JsonDocument? metadata = null;
        if (!web && File.Exists(viewer))
        {
            try
            {
                metadata = ReadHtml(viewer);
                if (metadata.RootElement.Value("userQQ") == owner)
                    capture ??= Calendar.Exact(metadata.RootElement.Value("generatedAt"));
                else { metadata.Dispose(); metadata = null; }
            }
            catch (Exception ex) when (ex is JsonException or FormatException or ArchiveException)
            {
                // An optional, damaged viewer must not prevent import of intact JSON.
            }
        }

        using (metadata)
        {
            var items = new List<Evidence>();
            void Add(JsonElement row, string origin, Kind kind, string accountField)
            {
                string belongs = row.Value(accountField);
                if (belongs.Length > 0 && belongs != owner)
                    throw new ArchiveException("记录含有不同的空间账号，已停止导入，原档案没有改动。");
                var id = row.Value("id");
                var urls = row.Rows("imageURLs").Where(e => e.ValueKind == JsonValueKind.String)
                    .Select(e => e.GetString());
                items.Add(new Evidence
                {
                    Origin = origin,
                    Kind = kind,
                    Id = id,
                    PostId = kind == Kind.Post ? id : "",
                    ActorId = row.Value("senderQQ"),
                    Actor = row.Value("senderName"),
                    Content = row.Value("content"),
                    Images = PhotoLink.Accept(urls),
                    Time = Calendar.Read(row.Value("timestamp"), row.Value("timeText"), capture),
                    Missing = row.Flag("isDeleted")
                });
            }

            if (main.ValueKind == JsonValueKind.Object)
            {
                foreach (var m in main.Rows("moments"))
                    Add(m, "archive", m.Flag("isReconstructed") ? Kind.Legacy : Kind.Post, "userQQ");
                foreach (var b in main.Rows("boardMessages")) Add(b, "messages", Kind.Board, "userQQ");
            }

            void Activities(IEnumerable<JsonElement> rows)
            {
                foreach (var a in rows)
                {
                    var kind = a.Value("type") switch
                    {
                        "1" => Kind.Forward,
                        "2" => Kind.Like,
                        "3" => Kind.Comment,
                        "4" => Kind.Board,
                        "7" => Kind.Visit,
                        _ => Kind.Other
                    };
                    Add(a, "activities", kind, "receiverQQ");
                }
            }

            if (array) Activities(root.EnumerateArray());
            else if (extra != null)
            {
                if (extra.RootElement.ValueKind != JsonValueKind.Array)
                    throw new ArchiveException("配套的互动文件格式不正确。");
                Activities(extra.RootElement.EnumerateArray());
            }
            else
            {
                Activities(main.Rows("activities"));
                if (metadata != null && !main.TryGetProperty("activities", out _))
                    Activities(metadata.RootElement.Rows("activities"));
            }
            if (items.Count == 0) throw new ArchiveException("没有找到说说、互动或留言。");
            return new Batch(owner, items);
        }
    }
}
