using System.Text;
using System.Text.Json;
using Rewind.Core;

Console.OutputEncoding = Encoding.UTF8;
const string help = """
    Qzone Rewind · 离线工具
    import <原始 JSON 或 HTML> <数据目录> [--aliases <昵称文本文件>] [--cache <旧照片目录>]
    inspect <账号档案目录>
    export <账号档案目录> <输出父目录>
    账号档案位于 数据目录/vaults/QQ号。命令行版本全程离线。
    """;
if (args.Length == 0 || args[0] is "--help" or "-h")
{
    Console.WriteLine(help);
    return 0;
}

try
{
    Vault vault;
    switch (args[0])
    {
        case "import" when args.Length >= 3 && args.Length % 2 == 1:
            var input = LegacyReader.Load(args[1]);
            vault = new Vault(args[2], input.Account);
            vault.Store(input);
            for (var i = 3; i < args.Length; i += 2)
            {
                switch (args[i])
                {
                    case "--aliases":
                        string aliases = File.ReadAllText(args[i + 1]);
                        vault.Save(vault.Profile() with { Aliases = Profile.ParseAliases(aliases) });
                        break;
                    case "--cache":
                        PhotoArchive.Import(vault, args[i + 1]);
                        break;
                    default: throw new ArchiveException(help);
                }
            }
            break;
        case "inspect" when args.Length == 2:
        case "export" when args.Length == 3:
            var folder = new DirectoryInfo(args[1]);
            if (!folder.Exists || folder.Parent?.Name != "vaults" || folder.Parent.Parent == null)
                throw new ArchiveException("请选择已有账号档案目录。");
            vault = new Vault(folder.Parent.Parent.FullName, folder.Name);
            break;
        default: throw new ArchiveException(help);
    }

    var data = vault.Read();
    var book = Reconstruction.Build(data);
    if (args[0] == "export") Reader.Export(vault, args[2], book);
    var spread = book.Cards.Where(c => c.Type == "clue")
        .GroupBy(c => c.Attribution).ToDictionary(g => g.Key, g => g.Count());
    var dates = book.Cards.Where(c => c.Type == "clue" && c.Date != "").Select(c => c.Date[..10]);
    var missing = book.Rows.Where(r => r.Date == "").GroupBy(r => r.Source).ToDictionary(g => g.Key, g => g.Count());
    Console.WriteLine(JsonSerializer.Serialize(new
    {
        input = data.Items.Count,
        book.Stats,
        clues = spread,
        earliestClue = dates.Min(),
        undated = missing,
        unlinked = book.Rows.Count - book.Cards.SelectMany(c => c.Evidence).Distinct().Count()
    }, Wire.Json));
    return 0;
}
catch (ArchiveException ex) { Console.Error.WriteLine(ex.Message); }
catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or FormatException or JsonException)
{
    Console.Error.WriteLine("文件无法读写或格式错误。请检查路径、存档格式和磁盘空间。");
}
return 1;
