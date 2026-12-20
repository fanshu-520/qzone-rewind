using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Rewind.Core;

public static class Wire
{
    // Keep the default encoder. Exported data can be embedded in HTML.
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        MaxDepth = 48,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public static string Hash(string value) => Digest(Encoding.UTF8.GetBytes(value));
    public static string Digest(ReadOnlySpan<byte> bytes) =>
        Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

    public static bool IsAccount(string? value) => value is not null &&
        Regex.IsMatch(value, @"\A[1-9][0-9]{4,11}\z");

    public static bool IsHash(string? value) => value is not null &&
        Regex.IsMatch(value, @"\A[a-f0-9]{64}\z");

    public static string Mask(string account) => IsAccount(account)
        ? account[..2] + "•••" + account[^2..] : "";
}

public sealed class ArchiveException(string message) : Exception(message);

public enum Kind
{
    Post, Like, Comment, Forward, Board, Visit, Other, Legacy
}

public sealed record When(long? Epoch = null, string Accuracy = "unknown", string Raw = "")
{
    [JsonIgnore]
    public string Display => Epoch is long epoch
        ? Calendar.China(DateTimeOffset.FromUnixTimeSeconds(epoch)).ToString("yyyy-MM-dd HH:mm")
        : "";
}

// Actor identifies the person who performed an action. It cannot establish
// authorship of a quoted post. Only an explicit target ID may link to a post.
public sealed record Evidence
{
    public required string Origin { get; init; }
    public required Kind Kind { get; init; }
    public string Id { get; init; } = "";
    public string PostId { get; init; } = "";
    public string ActorId { get; init; } = "";
    public string Actor { get; init; } = "";
    public string Content { get; init; } = "";
    public string Action { get; init; } = "";
    public string[] Images { get; init; } = [];
    public When Time { get; init; } = new();
    public bool Missing { get; init; }

    public string Key()
    {
        if (Id.Length > 0 && Origin != "feed") return Wire.Hash($"{Origin}|{Kind}|{Id}");
        // A notification ID may be re-used for several people interacting with one item.
        if (Id.Length > 0 && ActorId.Length > 0 && Time.Epoch.HasValue)
            return Wire.Hash($"{Origin}|{Kind}|{Id}|{ActorId}|{Time.Epoch}|{PostId}");
        return Wire.Hash(JsonSerializer.Serialize(new
        {
            Origin,
            Id,
            Kind,
            PostId,
            ActorId,
            Actor,
            Content,
            Action,
            Time.Epoch,
            raw = Time.Epoch is null ? Time.Raw : null,
            photos = Images.Select(PhotoLink.Fingerprint).Order().ToArray()
        }, Wire.Json));
    }
}

public sealed record Batch(string Account, List<Evidence> Items);
public sealed record Review(string Mark, string Note = "");

public sealed record Profile
{
    public string[] Aliases { get; init; } = [];
    public Dictionary<string, Review> Reviews { get; init; } = [];
    public HashSet<string> Detached { get; init; } = [];

    public static string[] ParseAliases(string input) =>
        Regex.Split(input, @"[\r\n,，;；]+")
            .Select(x => x.Trim()).Where(x => x.Length is > 0 and <= 80)
            .Distinct(StringComparer.Ordinal).Take(50).ToArray();
}

public sealed record Library(string Account, List<Evidence> Items, Profile Profile, PhotoIndex Photos);
