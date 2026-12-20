using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Rewind.Core;

public static class Reader
{
    public static string Version => typeof(Reader).Assembly.GetName().Version!.ToString(3);

    public static string Resource(string name)
    {
        using var stream = typeof(Reader).Assembly.GetManifestResourceStream("Rewind.Web." + name)
            ?? throw new InvalidOperationException("缺少内置界面。");
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd().Replace("\r\n", "\n");
    }

    private static string Hash(string text) =>
        "'sha256-" + Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(text))) + "'";

    public static string Html(Book? book)
    {
        bool desktop = book is null;
        string js = Resource("reader.js") + (desktop ? "\n" + Resource("studio.js").Replace("__APP_VERSION__", Version) : "");
        string css = Resource("style.css");
        string images = desktop ? "'self'" : "'self' file:";
        string policy = $"default-src 'none'; base-uri 'none'; form-action 'none'; object-src 'none'; " +
            $"connect-src 'none'; img-src {images}; style-src {Hash(css)}; script-src {Hash(js)};";
        return Resource("index.html").Replace("{{POLICY}}", policy)
            .Replace("{{LICENSE}}", Resource("LICENSE"))
            .Replace("{{STYLE}}", css).Replace("{{SCRIPT}}", js)
            .Replace("{{BOOK}}", JsonSerializer.Serialize(book, Wire.Json));
    }

    public static string Export(Vault vault, string parent, Book book)
    {
        var target = Path.Combine(parent, "空间拾光-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") +
            "-" + Guid.NewGuid().ToString("N")[..6]);
        Disk.Folder(target);
        foreach (var photo in book.Photos.Where(p => p.Ready).DistinctBy(p => p.File))
        {
            foreach (string name in new[] { photo.File, photo.Thumb })
            {
                string to = Disk.Resolve(target, name);
                Disk.Folder(Path.GetDirectoryName(to)!);
                File.Copy(Disk.Resolve(vault.Root, name), to);
            }
        }
        Disk.Write(Disk.Resolve(target, "整理结果.json"), book);
        Disk.Save(Disk.Resolve(target, "打开档案.html"), Encoding.UTF8.GetBytes(Html(book)));
        return target;
    }
}
