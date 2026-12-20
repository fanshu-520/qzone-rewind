using System.Text.RegularExpressions;

namespace Rewind.Core;

public sealed record Trace(string Key, string Kind, string Source, string Date, string Accuracy,
    string RawDate, string Actor, string Body, string Action, int[] Pictures, bool Detached);

public sealed record Card(
    string Key, string Type, string Date, string Accuracy, string Last, string Title, string Body,
    string Attribution, string Reason, string Join, int[] Evidence, int[] Pictures, Review? Review);

public sealed record Metrics(int Originals, int Clues, int Fragments, int Messages, int Interactions,
    int Links, int Available, int Files, int Dated, int Estimated, int Grouped);

public sealed record Book(string Account, string[] Aliases, List<Card> Cards, List<Trace> Rows,
    List<Photo> Photos, Metrics Stats);

internal sealed record Quote(string Prefix, string Text, string Tag);

internal sealed record Row(int Index, Evidence Item, string Key, string Clean, Quote Quote,
    HashSet<string> Resources, bool Detached)
{
    internal long? Epoch => Item.Time.Epoch;
}

public static partial class TextRules
{
    [GeneratedRegex(@"(?:\\t){2,}|(?:\\[rn]){2,}|\u200B")]
    private static partial Regex Padding();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    [GeneratedRegex(@"(?:^|\s)转(?:发|自|播|了.{0,3}条.{0,2}息)|(?:\|\||//)[^：\n]{0,45}：|转发说说|转发了")]
    private static partial Regex Repost();

    [GeneratedRegex(@"^(?:.{1,40}\s+)?发表了?说说$|^.{1,40}\s+：$")]
    private static partial Regex SystemCaption();

    internal static bool CaptionOnly(string clean) => clean == "" || SystemCaption().IsMatch(clean);

    public static string Clean(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "";
        string text = Padding().Replace(value, "").Replace("\r\n", "\n").Replace('\r', '\n');
        return string.Join('\n', text.Trim().Split('\n')
            .Select(l => Spaces().Replace(l, " ").Trim())).Trim();
    }

    internal static Quote Parse(Evidence item, string clean, HashSet<string> aliases)
    {
        if (item.Kind is Kind.Post or Kind.Board) return new Quote("", clean, "unknown");
        var cut = clean.IndexOf('：');
        var head = cut is > 0 and <= 40 ? clean[..cut].Trim() : "";
        if (head.Contains('\n') || head.Length == 0 || clean[(cut + 1)..].Trim().Length == 0)
            head = "";
        string text = head.Length == 0 ? clean : clean[(cut + 1)..].Trim();
        string tag = item.Kind == Kind.Forward || Repost().IsMatch(clean) || head.Contains("||")
            ? "forward" : head.Length == 0 ? "unknown" : aliases.Contains(head) ? "alias" : "other";
        return new Quote(head, text, tag);
    }

    internal static string KindName(Kind kind) => kind switch
    {
        Kind.Like => "点赞",
        Kind.Comment => "评论",
        Kind.Forward => "转发",
        Kind.Visit => "访问",
        Kind.Legacy => "旧版重建",
        Kind.Board => "留言",
        Kind.Post => "原帖",
        _ => "其他"
    };

    internal static string Source(string name) => name switch
    {
        "archive" => "旧存档",
        "activities" => "互动导出",
        "messages" => "留言导出",
        "supplement" => "补录",
        "posts" => "说说列表",
        "feed" => "历史互动",
        "board" => "留言板",
        _ => "本机"
    };
}
