using System.IO;
using Rewind.Core;

internal static class Fixture
{
    public const string Account = "12345";
    public static readonly string Url = "https://a1.qpic.cn/psc?/DEMO.ALBUM.123456789/PICTURE.KEY.123456!/m&sample=one";
    public static readonly When Moment = Calendar.Read("2015-05-16 09:30:00", "", null);

    public static Evidence Like(string key, string body = "小岛 ：带上相机去散步", int days = 0) =>
        new()
        {
            Id = key,
            Origin = "activities",
            ActorId = "54321",
            Actor = "纸飞机",
            Content = body,
            Kind = Kind.Like,
            Time = Moment with { Epoch = Moment.Epoch + days * 86400 }
        };

    public static Library Data(params Evidence[] rows) =>
        new(Account, rows.ToList(), new Profile { Aliases = ["小岛"] }, new PhotoIndex());

    public static void Render(string target)
    {
        Disk.Folder(target);
        var book = Reconstruction.Build(Data(
            Like("A"), Like("B") with { Kind = Kind.Comment },
            Like("C", "新朋友 ：明天见", 4),
            Like("D", "纸飞机 ：另一个夏天", -400) with { Kind = Kind.Forward },
            Like("E", "记得写信", -2) with { Kind = Kind.Post, PostId = "p", ActorId = Account },
            Like("F", "", -1) with { Kind = Kind.Comment, Images = [Url] },
            Like("G", "很高兴认识你", -100) with { Kind = Kind.Board },
            Like("H", "小岛 ：</script><img src=x onerror=alert(1)>", -400)));
        File.WriteAllText(Path.Combine(target, "studio.html"), Reader.Html(null));
        File.WriteAllText(Path.Combine(target, "archive.html"), Reader.Html(book));
    }
}
