using System.Text.Json;

namespace Rewind.Core;

public static class Disk
{
    public static string Folder(string path)
    {
        var result = Directory.CreateDirectory(path);
        if (result.Attributes.HasFlag(FileAttributes.ReparsePoint))
            throw new ArchiveException("请选择本地实际目录，不能使用目录链接。");
        return result.FullName;
    }

    public static string Resolve(string directory, string relative)
    {
        var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory));
        var path = Path.GetFullPath(Path.Combine(root, relative));
        if (Path.IsPathRooted(relative) || !path.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            throw new ArchiveException("无效的本地文件路径。");
        for (var parent = new FileInfo(path).Directory; parent != null; parent = parent.Parent)
        {
            if (parent.Exists && parent.Attributes.HasFlag(FileAttributes.ReparsePoint))
                throw new ArchiveException("请将资料复制到实际文件夹，不能通过链接读取。");
            if (parent.FullName == root) break;
        }
        if (File.Exists(path) && File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))
            throw new ArchiveException("不支持文件链接。");
        return path;
    }

    public static bool FileAt(string root, string path)
    {
        var file = new FileInfo(Resolve(root, path));
        return file.Exists && file.Length is > 0 and <= 33554432;
    }

    public static byte[] Read(string path, long maxBytes = 256L * 1024 * 1024)
    {
        var file = new FileInfo(path);
        if (!file.Exists || file.Length > maxBytes || file.Attributes.HasFlag(FileAttributes.ReparsePoint))
            throw new ArchiveException("文件缺失、过大或为链接，请检查原始存档。");
        return File.ReadAllBytes(file.FullName);
    }

    public static T Load<T>(string path) => JsonSerializer.Deserialize<T>(Read(path), Wire.Json)
        ?? throw new ArchiveException("存档内容为空。");

    public static void Write<T>(string path, T value) =>
        Save(path, JsonSerializer.SerializeToUtf8Bytes(value, Wire.Json));

    public static void Save(string path, ReadOnlySpan<byte> bytes)
    {
        Folder(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var tmp = path + "." + Guid.NewGuid().ToString("N") + ".part";
        try
        {
            using (var file = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                file.Write(bytes);
                file.Flush(true);
            }
            File.Move(tmp, path, true);
        }
        finally { if (File.Exists(tmp)) File.Delete(tmp); }
    }
}
