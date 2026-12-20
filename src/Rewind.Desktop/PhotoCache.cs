using System.IO;
using System.Net;
using System.Net.Http;
using System.Windows.Media.Imaging;
using Rewind.Core;

namespace Rewind.Desktop;

internal sealed class PhotoCache(Vault vault)
{
    private const int MaxBytes = 32 * 1024 * 1024;
    private static readonly HttpClient Http = new(new HttpClientHandler
    {
        AllowAutoRedirect = false,
        UseCookies = false,
        UseDefaultCredentials = false,
        AutomaticDecompression = DecompressionMethods.None
    })
    { Timeout = Timeout.InfiniteTimeSpan };

    public async Task<int> RunAsync(Library library, bool retry, Action<int, int, int> progress,
        CancellationToken cancellation)
    {
        var all = library.Items.OrderByDescending(r => r.Origin is "posts" or "feed")
            .SelectMany(x => x.Images).Distinct().ToArray();
        var index = library.Photos;
        var todo = all.Where(u => index.Get(u) is { Ready: false, State: not "placeholder" } p &&
            (retry || p.State == "pending")).ToArray();
        int done = 0, blocked = 0, saved = 0;
        var refreshed = new Dictionary<string, Photo>();
        try
        {
            progress(done, todo.Length, saved);
            foreach (var link in todo)
            {
                cancellation.ThrowIfCancellationRequested();
                string resource = PhotoLink.Fingerprint(link);
                if (refreshed.TryGetValue(resource, out var file))
                {
                    index.Set(link, file with { State = "linked" });
                    done++;
                    continue;
                }
                var result = await DownloadAsync(link, cancellation);
                index.Set(link, result);
                if (result.Ready)
                {
                    refreshed[resource] = result;
                    saved++;
                }
                done++;
                if (done % 5 == 0) vault.Save(index);
                progress(done, todo.Length, saved);
                blocked = result.State == "denied" ? blocked + 1 : 0;
                if (blocked >= 3) throw new ArchiveException("多个图片地址连续失效。已暂停，请先登录并更新原帖或历史互动。");
                if (done < todo.Length) await Task.Delay(400, cancellation);
            }
            return saved;
        }
        finally
        {
            index.Reconnect(all);
            vault.Save(index);
        }
    }

    private async Task<Photo> DownloadAsync(string value, CancellationToken cancellation)
    {
        var uri = PhotoLink.Parse(value);
        if (uri == null || PhotoLink.Placeholder(uri)) return new Photo("placeholder");
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        timeout.CancelAfter(TimeSpan.FromSeconds(20));
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, uri);
            req.Headers.Referrer = new Uri("https://user.qzone.qq.com/");
            req.Headers.Accept.ParseAdd("image/jpeg,image/png,image/gif,image/webp");
            req.Headers.UserAgent.ParseAdd("QzoneRewind/" + Reader.Version);
            using var response = await Http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            if (response.StatusCode is HttpStatusCode.TooManyRequests or HttpStatusCode.Unauthorized)
                throw new ArchiveException("图片服务限制了本次请求，已暂停并保存进度。");
            if (response.StatusCode == HttpStatusCode.Forbidden) return new Photo("denied");
            if (response.StatusCode != HttpStatusCode.OK || response.Content.Headers.ContentLength > MaxBytes ||
                response.Content.Headers.ContentType?.MediaType?.StartsWith("image/", StringComparison.OrdinalIgnoreCase) != true)
                return new Photo("unavailable");

            await using var input = await response.Content.ReadAsStreamAsync(timeout.Token);
            using var bytes = new MemoryStream();
            var chunk = new byte[65536];
            int read;
            while ((read = await input.ReadAsync(chunk, timeout.Token)) > 0)
            {
                if (bytes.Length + read > MaxBytes) return new Photo("unavailable");
                bytes.Write(chunk, 0, read);
            }
            return await Task.Run(() => Store(bytes.ToArray(), uri.Host), cancellation);
        }
        catch (OperationCanceledException) when (!cancellation.IsCancellationRequested) { return new Photo("failed"); }
        catch (HttpRequestException) { return new Photo("failed"); }
        catch (Exception ex) when (ex is NotSupportedException or FileFormatException or ArgumentException
            or System.Runtime.InteropServices.COMException)
        { return new Photo("unavailable"); }
    }

    internal Photo Store(byte[] bytes, string host)
    {
        string extension = Format(bytes);
        if (extension.Length == 0) return new Photo("unavailable");
        using var stream = new MemoryStream(bytes, writable: false);
        var decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.OnDemand);
        int width = decoder.Frames[0].PixelWidth, height = decoder.Frames[0].PixelHeight;
        if (width < 12 || height < 12 || (long)width * height > 64000000 ||
            host == "group.store.qq.com" && extension == "gif" && width == 340 && height == 320)
            return new Photo("placeholder");
        var hash = Wire.Digest(bytes);
        string full = $"photos/{hash}.{extension}", thumb = $"thumbs/{hash}.jpg";
        var small = new BitmapImage();
        using var second = new MemoryStream(bytes, writable: false);
        small.BeginInit();
        small.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
        small.CacheOption = BitmapCacheOption.OnLoad;
        small.StreamSource = second;
        if (width >= height) small.DecodePixelWidth = Math.Min(width, 600);
        else small.DecodePixelHeight = Math.Min(height, 600);
        small.EndInit();
        small.Freeze();
        var encoder = new JpegBitmapEncoder { QualityLevel = 86 };
        encoder.Frames.Add(BitmapFrame.Create(small));
        using var output = new MemoryStream();
        encoder.Save(output);
        Disk.Save(Disk.Resolve(vault.Root, full), bytes);
        Disk.Save(Disk.Resolve(vault.Root, thumb), output.ToArray());
        return new Photo("ok", full, thumb, width, height);
    }

    private static string Format(ReadOnlySpan<byte> data)
    {
        if (data.Length < 24 || data.Length > MaxBytes) return "";
        if (data[0] == 0xff && data[1] == 0xd8 && data[2] == 0xff) return "jpg";
        if (data[0] == 137 && data[1..].StartsWith("PNG\r\n\u001a\n"u8)) return "png";
        if (data.StartsWith("GIF89a"u8) || data.StartsWith("GIF87a"u8)) return "gif";
        return data.StartsWith("RIFF"u8) && data[8..].StartsWith("WEBP"u8) ? "webp" : "";
    }
}
