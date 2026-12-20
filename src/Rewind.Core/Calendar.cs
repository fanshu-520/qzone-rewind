using System.Globalization;
using System.Text.RegularExpressions;

namespace Rewind.Core;

public static partial class Calendar
{
    private static readonly TimeSpan Offset = TimeSpan.FromHours(8);
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;
    private static readonly DateTimeOffset First = new(2005, 1, 1, 0, 0, 0, Offset);

    public static DateTimeOffset China(DateTimeOffset input) => input.ToOffset(Offset);

    [GeneratedRegex(@"(?<!\d)(?:(?<y>20\d{2})[年/.-])?(?<m>\d{1,2})[月/.-](?<d>\d{1,2})日?\s+(?<h>\d{1,2})[:：](?<i>\d{2})(?:[:：](?<s>\d{2}))?(?!\d)")]
    private static partial Regex DatePattern();

    [GeneratedRegex(@"(?<day>今天|昨天|前天)?\s*(?<h>\d{1,2})[:：](?<i>\d{2})(?:[:：](?<s>\d{2}))?(?!\d)")]
    private static partial Regex ClockPattern();

    [GeneratedRegex(@"^(?<n>\d{1,3})\s*(?<unit>秒|分钟|小时)前$")]
    private static partial Regex AgoPattern();

    public static DateTimeOffset? Exact(string value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > 100) return null;
        if (value.Length is 10 or 13 && long.TryParse(value, NumberStyles.None, Invariant, out var seconds))
        {
            var d = value.Length == 10 ? DateTimeOffset.FromUnixTimeSeconds(seconds)
                : DateTimeOffset.FromUnixTimeMilliseconds(seconds);
            return d >= First && d <= DateTimeOffset.UtcNow.AddDays(1) ? China(d) : null;
        }
        if (DateTime.TryParseExact(value, ["yyyy-MM-dd HH:mm:ss", "yyyy-MM-dd HH:mm", "yyyy-MM-dd'T'HH:mm:ss"],
            Invariant, DateTimeStyles.None, out var local))
        {
            if (local.Year < First.Year) return null;
            var parsed = new DateTimeOffset(local, Offset);
            return parsed <= DateTimeOffset.UtcNow.AddDays(1) ? parsed : null;
        }
        if (Regex.IsMatch(value, @"^\d{4}-\d{2}-\d{2}[T ]\d{2}:\d{2}:\d{2}(?:\.\d+)?(?:Z|[+-]\d\d:\d\d)$")
            && DateTimeOffset.TryParse(value, Invariant, DateTimeStyles.None, out var iso)
            && iso >= First && iso <= DateTimeOffset.UtcNow.AddDays(1))
            return China(iso);
        return null;
    }

    public static When Read(string stamp, string text, DateTimeOffset? captured)
    {
        var raw = text.Length > 0 ? text : stamp;
        if (Exact(stamp) is { } trusted) return new(trusted.ToUnixTimeSeconds(), "exact", raw);
        var unknown = new When(Raw: raw);
        if (text.Length > 512) return unknown;
        var value = Regex.Replace(text, @"\\[tnr]|t{3,}", " ").Trim();
        var anchor = captured is { } instant ? China(instant) : (DateTimeOffset?)null;
        var m = DatePattern().Match(value);
        if (m.Success)
        {
            bool inferred = !m.Groups["y"].Success;
            if (inferred && !anchor.HasValue) return unknown;
            var year = inferred ? anchor!.Value.Year : Num(m, "y");
            var at = Build(year, Num(m, "m"), Num(m, "d"), m);
            if (inferred && at > anchor!.Value.AddMinutes(5))
                at = Build(year - 1, Num(m, "m"), Num(m, "d"), m);
            return Result(at, inferred ? "estimated" : "minute", raw);
        }

        if (anchor is not { } now) return unknown;
        if (value == "刚刚") return Result(now, "estimated", raw);
        m = AgoPattern().Match(value);
        if (m.Success)
        {
            int factor = m.Groups["unit"].Value switch { "小时" => 3600, "分钟" => 60, _ => 1 };
            return Result(now.AddSeconds(-Num(m, "n") * factor), "estimated", raw);
        }

        m = ClockPattern().Match(value);
        if (!m.Success || !m.Groups["day"].Success && m.Value.Trim() != value.Trim()) return unknown;
        int days = m.Groups["day"].Value switch { "昨天" => 1, "前天" => 2, _ => 0 };
        var day = now.AddDays(-days);
        var clock = Build(day.Year, day.Month, day.Day, m);
        if (days == 0 && clock > now.AddMinutes(5)) return unknown;
        return Result(clock, "estimated", raw);
    }

    private static int Num(Match match, string group) =>
        int.TryParse(match.Groups[group].Value, NumberStyles.None, Invariant, out var value) ? value : 0;

    private static DateTimeOffset? Build(int year, int month, int day, Match match)
    {
        try { return new DateTimeOffset(year, month, day, Num(match, "h"), Num(match, "i"), Num(match, "s"), Offset); }
        catch (ArgumentOutOfRangeException) { return null; }
    }

    private static When Result(DateTimeOffset? value, string precision, string raw) =>
        value >= First && value <= DateTimeOffset.UtcNow.AddDays(1)
            ? new(value.Value.ToUnixTimeSeconds(), precision, raw) : new(Raw: raw);
}
