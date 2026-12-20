namespace Rewind.Core;

// One account per directory. Inputs are immutable and content-addressed.
// A cursor is advanced only after its page is durable. Replaying a page is safe.
public sealed class Vault
{
    public string Root { get; }
    public string Account { get; }
    private string Batches { get; }

    public Vault(string home, string account)
    {
        if (!Wire.IsAccount(account)) throw new ArchiveException("无效的空间账号。");
        Account = account;
        var vaults = Disk.Folder(Path.Combine(home, "vaults"));
        Root = Disk.Folder(Disk.Resolve(vaults, account));
        Batches = Disk.Folder(Disk.Resolve(Root, "inputs"));
    }

    public static string[] Accounts(string home)
    {
        var vaults = Path.Combine(home, "vaults");
        if (!Directory.Exists(vaults)) return [];
        return new DirectoryInfo(vaults).GetDirectories()
            .Where(x => Wire.IsAccount(x.Name) && !x.Attributes.HasFlag(FileAttributes.ReparsePoint))
            .OrderByDescending(x => x.LastWriteTimeUtc).Select(x => x.Name).ToArray();
    }

    private T Get<T>(string file, T fallback)
    {
        var path = Disk.Resolve(Root, file);
        return File.Exists(path) ? Disk.Load<T>(path) : fallback;
    }

    public Profile Profile() => Get("profile.json", new Profile());
    public void Save(Profile value) => Disk.Write(Disk.Resolve(Root, "profile.json"), value);
    public void Save(PhotoIndex value) => Disk.Write(Disk.Resolve(Root, "media.json"), value);
    public CaptureState State() => Get("capture.json", new CaptureState());
    public void Save(CaptureState state) => Disk.Write(Disk.Resolve(Root, "capture.json"), state);

    public void Store(Batch batch)
    {
        if (batch.Account != Account) throw new ArchiveException("空间账号和档案不一致。");
        if (batch.Items.Count == 0) return;
        var bytes = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(batch, Wire.Json);
        if (bytes.Length > 256 * 1024 * 1024) throw new ArchiveException("单批数据超过大小限制。");
        string file = Disk.Resolve(Batches, Wire.Digest(bytes) + ".json");
        if (!File.Exists(file)) Disk.Save(file, bytes);
    }

    public Library Read()
    {
        var merged = new Dictionary<string, Evidence>();
        foreach (var file in new DirectoryInfo(Batches).EnumerateFiles("*.json")
            .OrderBy(x => x.LastWriteTimeUtc).ThenBy(x => x.Name, StringComparer.Ordinal))
        {
            var bytes = Disk.Read(file.FullName);
            if (Wire.Digest(bytes) + ".json" != file.Name)
                throw new ArchiveException("一份本地记录未通过完整性校验。请从备份恢复。");
            var batch = System.Text.Json.JsonSerializer.Deserialize<Batch>(bytes, Wire.Json);
            if (batch == null || batch.Account != Account)
                throw new ArchiveException("检测到其他账号的记录，已停止读取。");
            foreach (var row in batch.Items)
            {
                var id = row.Key();
                if (merged.TryGetValue(id, out var previous))
                {
                    var better = previous.Time.Epoch.HasValue && row.Time.Epoch == null ? previous : row;
                    merged[id] = better with
                    {
                        Images = PhotoLink.Accept(row.Images.Concat(previous.Images)),
                        Content = better.Content.Length == 0 ? previous.Content : better.Content
                    };
                }
                else merged.Add(id, row);
            }
        }
        var photos = Get("media.json", new PhotoIndex());
        photos.CheckFiles(Root);
        photos.Reconnect(merged.Values.SelectMany(x => x.Images));
        return new Library(Account, merged.Values.ToList(), Profile(), photos);
    }
}

public static class PhotoArchive
{
    // Optional local companion, explicitly selected by the owner.
    // Entries have to match BOTH the current account and an existing image URL.
    public static int Import(Vault vault, string source)
    {
        var book = vault.Read();
        var links = book.Items.SelectMany(x => x.Images).ToHashSet(StringComparer.Ordinal);
        using var list = System.Text.Json.JsonDocument.Parse(Disk.Read(Disk.Resolve(source, "程序数据/media.json")));
        using var map = System.Text.Json.JsonDocument.Parse(Disk.Read(Disk.Resolve(source, "图片清单.json")));
        if (list.RootElement.Value("account") != vault.Account) throw new ArchiveException("照片清单属于其他账号。");
        var files = new HashSet<string>();
        var photos = book.Photos;
        foreach (var entry in list.RootElement.Rows("media"))
        {
            var url = PhotoLink.Parse(entry.Value("url"))?.AbsoluteUri;
            if (url == null || !links.Contains(url) ||
                !map.RootElement.TryGetProperty(entry.Value("n"), out var image)) continue;
            string state = image.Value("state");
            if (state != "ok")
            {
                if (state is "denied" or "placeholder" && !photos.Get(url).Ready)
                    photos.Set(url, new Photo(state));
                continue;
            }
            var photo = new Photo(image.Value("source") == "same-resource" ? "linked" : "ok",
                image.Value("file"), image.Value("thumb"),
                int.TryParse(image.Value("w"), out var w) ? w : 0,
                int.TryParse(image.Value("h"), out var h) ? h : 0);
            if (!photo.Ready || !Disk.FileAt(source, photo.File) || !Disk.FileAt(source, photo.Thumb)) continue;
            if (!files.Contains(photo.File))
            {
                byte[] original = Disk.Read(Disk.Resolve(source, photo.File), 33554432);
                var hash = Wire.Digest(original);
                if (hash != Path.GetFileNameWithoutExtension(photo.File) ||
                    hash != Path.GetFileNameWithoutExtension(photo.Thumb)) continue;
                var thumb = Disk.Read(Disk.Resolve(source, photo.Thumb), 8388608);
                if (thumb.Length < 4 || thumb[0] != 255 || thumb[1] != 216) continue;
                Disk.Save(Disk.Resolve(vault.Root, photo.File), original);
                Disk.Save(Disk.Resolve(vault.Root, photo.Thumb), thumb);
                files.Add(photo.File);
            }
            photos.Set(url, photo);
        }
        vault.Save(photos);
        string supplement = Disk.Resolve(source, "早期留言补录.json");
        if (File.Exists(supplement))
        {
            using var notes = System.Text.Json.JsonDocument.Parse(Disk.Read(supplement));
            var old = notes.RootElement.Rows("rows").Where(r => r.Value("kind") == "board")
                .Select(r => new Evidence
                {
                    Kind = Kind.Board,
                    Origin = "supplement",
                    Id = r.Value("ref"),
                    Time = Calendar.Read(r.Value("time"), "", null),
                    Actor = r.Value("author"),
                    Content = r.Value("content"),
                    Action = "补录 · 待核对"
                }).ToList();
            vault.Store(new Batch(vault.Account, old));
        }
        return files.Count;
    }
}
