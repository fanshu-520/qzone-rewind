using System.Text.RegularExpressions;

namespace Rewind.Core;

public static partial class PhotoLink
{
    [GeneratedRegex(@"\A(?:a[1-4]\.qpic\.cn|(?:photogzmaz|photogz|photonjmaz|b[0-9]{3}|r)\.photo\.store\.qq\.com)\z")]
    private static partial Regex StoreDomain();

    [GeneratedRegex(@"\A\?/([A-Za-z0-9*._-]+)/([A-Za-z0-9*._-]+)!/")]
    private static partial Regex Resource();

    // Imported strings are untrusted input. This is also the allowlist for the downloader.
    public static Uri? Parse(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > 4096 ||
            value.Any(x => x == '\\' || char.IsWhiteSpace(x) || char.IsControl(x))) return null;
        if (value.StartsWith("//", StringComparison.Ordinal)) value = "https:" + value;
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) ||
            uri.Scheme is not ("http" or "https") || !uri.IsDefaultPort ||
            uri.UserInfo.Length != 0 || uri.Host != uri.IdnHost) return null;
        if (StoreDomain().IsMatch(uri.Host))
        {
            if (uri.AbsolutePath is not ("/psc" or "/psb") ||
                !uri.Query.StartsWith("?/", StringComparison.Ordinal)) return null;
        }
        else if (uri.Host == "group.store.qq.com")
        {
            if (!uri.AbsolutePath.StartsWith("/qun/", StringComparison.Ordinal)) return null;
        }
        else if (uri.Host == "qzonestyle.gtimg.cn")
        {
            if (!Placeholder(uri) &&
                !uri.AbsolutePath.StartsWith("/qzone/em/horoscope/", StringComparison.Ordinal) &&
                !uri.AbsolutePath.StartsWith("/aoi/sola/", StringComparison.Ordinal)) return null;
        }
        else return null;
        return new Uri("https://" + uri.Host + uri.PathAndQuery);
    }

    public static bool Placeholder(Uri uri) => uri.Host == "qzonestyle.gtimg.cn" &&
        uri.AbsolutePath.EndsWith("/404_16x9.png", StringComparison.OrdinalIgnoreCase);

    public static string[] Accept(IEnumerable<string?> urls) => urls.Select(Parse)
        .OfType<Uri>().Select(u => u.AbsoluteUri).Distinct(StringComparer.Ordinal).ToArray();

    // Preserve the whole resource path before "!/". Never use the bare /psc endpoint as an ID.
    public static string Fingerprint(string url)
    {
        var uri = Parse(url);
        if (uri is null) return "";
        var match = Resource().Match(uri.Query);
        if (match.Success && match.Length > 32 && uri.AbsolutePath is "/psc" or "/psb")
            return Wire.Hash(uri.AbsolutePath + match.Value);
        if (uri.Host == "group.store.qq.com") return Wire.Hash(uri.Host + uri.AbsolutePath);
        return Wire.Hash(uri.AbsoluteUri);
    }
}

public sealed record Photo(string State, string File = "", string Thumb = "", int Width = 0, int Height = 0)
{
    public static readonly Photo Pending = new("pending");
    [System.Text.Json.Serialization.JsonIgnore]
    public bool Ready => State is "ok" or "linked" && SafeName(File) && SafeName(Thumb, true);

    public static bool SafeName(string? path, bool small = false) => path is not null && Regex.IsMatch(path,
        small ? @"\Athumbs/[a-f0-9]{64}\.jpg\z" : @"\Aphotos/[a-f0-9]{64}\.(jpg|png|gif|webp)\z");
}

public sealed class PhotoIndex
{
    public Dictionary<string, Photo> Entries { get; init; } = [];
    public Photo Get(string url) => Entries.GetValueOrDefault(Wire.Hash(url)) ??
        (PhotoLink.Parse(url) is { } uri && PhotoLink.Placeholder(uri) ? new("placeholder") : Photo.Pending);

    public void Set(string url, Photo photo) => Entries[Wire.Hash(url)] = photo;

    public void Reconnect(IEnumerable<string> links)
    {
        foreach (var group in links.Distinct().GroupBy(PhotoLink.Fingerprint))
        {
            if (group.Key.Length == 0) continue;
            var candidates = group.Select(Get).Where(p => p.Ready && p.State == "ok")
                .DistinctBy(p => p.File).Take(2).ToArray();
            // Multiple encodings can represent the same object, but a collision is ambiguous.
            // Do not borrow a file unless there is exactly one unambiguous local copy.
            foreach (var url in group)
            {
                var old = Get(url);
                if (old.State == "placeholder" || old.Ready && old.State == "ok") continue;
                if (candidates.Length == 1) Set(url, candidates[0] with { State = "linked" });
                else if (old.State == "linked") Entries.Remove(Wire.Hash(url));
            }
        }
    }

    public void CheckFiles(string root)
    {
        foreach (var (id, photo) in Entries.ToArray())
        {
            if (!Wire.IsHash(id) || photo.State is "ok" or "linked" &&
                (!photo.Ready || !Disk.FileAt(root, photo.File) || !Disk.FileAt(root, photo.Thumb)))
                Entries.Remove(id);
        }
    }
}
