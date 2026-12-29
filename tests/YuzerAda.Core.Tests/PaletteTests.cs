using System.Diagnostics;
using System.Globalization;
using YuzerAda.Core.Commands;
using YuzerAda.Core.Settings;

namespace YuzerAda.Core.Tests;

public class BuiltInCommandTests
{
    [Fact]
    public void All_IsTheAdministratorSet_InOrder()
    {
        string[] expected =
        [
            "Uzak Masaüstü|mstsc.exe||False",
            "Hizmetler|services.msc||False",
            "Olay Görüntüleyicisi|eventvwr.msc||False",
            "Aygıt Yöneticisi|devmgmt.msc||False",
            "Görev Yöneticisi|taskmgr.exe||False",
            "Bilgisayar Yönetimi|compmgmt.msc||False",
            "Disk Yönetimi|diskmgmt.msc||False",
            "Ağ Bağlantıları|ncpa.cpl||False",
            "Güvenlik Duvarı|wf.msc||False",
            "Görev Zamanlayıcı|taskschd.msc||False",
            "Kaynak İzleyicisi|resmon.exe||False",
            "Sistem Bilgisi|msinfo32.exe||False",
            "Programlar ve Özellikler|appwiz.cpl||False",
            "Yerel Kullanıcılar ve Gruplar|lusrmgr.msc||False",
            "Grup İlkesi Düzenleyicisi|gpedit.msc||False",
            "Kayıt Defteri Düzenleyicisi|regedit.exe||False",
            "Ortam Değişkenleri|rundll32.exe|sysdm.cpl,EditEnvironmentVariables|False",
            "Denetim Masası|control.exe||False",
            "PowerShell (yönetici)|powershell.exe||True",
            "Komut İstemi (yönetici)|cmd.exe||True",
            @"hosts dosyası (yönetici)|notepad.exe|%SystemRoot%\System32\drivers\etc\hosts|True",
            "DNS önbelleğini temizle|ipconfig.exe|/flushdns|False",
        ];
        Assert.Equal(expected, BuiltInCommands.All.Select(c => $"{c.Name}|{c.Target}|{c.Arguments}|{c.Admin}"));
    }

    [Fact]
    public void Names_AreUnique_AndTargetsFilled()
    {
        Assert.Equal(22, BuiltInCommands.All.Select(c => c.Name).Distinct().Count());
        Assert.All(BuiltInCommands.All, c => Assert.False(string.IsNullOrWhiteSpace(c.Target)));
    }

    [Fact]
    public void OnlyTheThreeElevatedOnes_AreAdmin() =>
        Assert.Equal(["powershell.exe", "cmd.exe", "notepad.exe"], BuiltInCommands.All.Where(c => c.Admin).Select(c => c.Target));
}

public class AppActionTests
{
    [Fact]
    public void All_HasTheSpecifiedIdsAndTitles_InOrder()
    {
        string[] expected =
        [
            "island|Adayı aç / kapat",
            "palette|Komut paleti",
            "pomodoro|Pomodoro'yu başlat / durdur",
            "timer:1|Geri sayım: 1 dk",
            "timer:3|Geri sayım: 3 dk",
            "timer:5|Geri sayım: 5 dk",
            "timer:15|Geri sayım: 15 dk",
            "timer:25|Geri sayım: 25 dk",
            "timer:stop|Geri sayımı iptal et",
            "note|Not ekle…",
            "todo|Yapılacak ekle…",
            "tab:home|Ana sekme",
            "tab:notifications|Bildirimler",
            "tab:shelf|Raf",
            "tab:clipboard|Pano geçmişi",
            "tab:apps|Uygulamalar",
            "tab:widgets|Widget'lar",
            "tab:tools|Araçlar",
            "tab:control|Denetim merkezi",
            "mic|Mikrofonu kapat / aç",
            "tools:servers|Sunucu izleme",
            "tools:expiry|SSL ve alan adı süreleri",
            "tools:windows|Windows hizmetleri ve olaylar",
            "tools:processes|Süreçler: işlemci ve bellek",
            "tools:network|Ağ araçları",
            "tools:commands|Hızlı komutlar",
            "tools:snippets|Hazır metinler",
            "tools:password|Parola üret",
            "tools:subnet|Alt ağ hesapla",
            "tools:wake|Bilgisayar uyandır (Wake-on-LAN)",
            "watch:check|Sunucuları şimdi denetle",
            "tools:remote|Uzak bağlantılar (RDP, SSH)",
            "tools:health|Sunucu sağlığı: disk, bellek, hizmet",
            "tools:directory|Active Directory: kullanıcı, kilit, parola",
            "shot:text|Ekrandan metin kopyala",
            "shot:region|Ekran görüntüsü: bölge seç",
            "shot:window|Ekran görüntüsü: etkin pencere",
            "shot:screen|Ekran görüntüsü: tam ekran",
            "shot:last|Ekran görüntüsü: son bölge",
            "shot:all|Ekran görüntüsü: bütün ekranlar",
            "tools:shots|Ekran görüntüsü ayarları",
            "agenda|Takvim: randevular",
            "world|Dünya saatleri",
            "rates|Döviz ve altın",
            "ip:copy|IP adresimi kopyala",
            "settings:export|Ayarları yedekle…",
            "settings:import|Ayarları yedekten geri yükle…",
            "update|Güncellemeyi denetle",
            "look|Görünümü düzenle…",
            "hotkeys|Kısayol tuşlarını düzenle…",
        ];
        Assert.Equal(expected, AppActions.All.Select(a => $"{a.Id}|{a.Title}"));
    }

    [Fact]
    public void Ids_AreUnique() => Assert.Equal(50, AppActions.All.Select(a => a.Id).Distinct().Count());

    [Fact]
    public void Find_ReturnsTheAction_OrNull()
    {
        Assert.Equal("Komut paleti", AppActions.Find("palette")?.Title);
        Assert.Same(AppActions.All[3], AppActions.Find("timer:1"));
        Assert.Null(AppActions.Find("yok"));
        Assert.Null(AppActions.Find(""));
    }

    [Fact]
    public void OnlyThePaletteMicrophoneAndScreenshots_HaveDefaultHotkeys() =>
        Assert.Equal(
            ["palette=Ctrl+Alt+Space", "mic=Ctrl+Alt+F9", "shot:region=PrintScreen", "shot:window=Alt+PrintScreen", "shot:screen=Ctrl+PrintScreen", "shot:last=Shift+PrintScreen"],   // ada kısayolu isteğe bağlıdır; başka programların tuşunu almasın
            AppActions.All.Where(a => a.DefaultHotkey != "").Select(a => $"{a.Id}={a.DefaultHotkey}"));

    [Fact]
    public void HotkeyEditorBackupAndUpdate_AreNotBindable() =>
        Assert.Equal(["settings:export", "settings:import", "update", "hotkeys"], AppActions.All.Where(a => !a.Bindable).Select(a => a.Id));

    [Fact]
    public void EveryAction_HasTwoToFiveKeywords() =>
        Assert.All(AppActions.All, a => Assert.InRange(a.Keywords.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length, 2, 5));
}

public class PaletteCatalogTests
{
    private static IReadOnlyList<PaletteItem> Of(PaletteKind kind, AppSettings settings) =>
        PaletteCatalog.Build(settings).Where(i => i.Kind == kind).ToList();

    [Fact]
    public void Build_StartsWithActions_ThenBuiltInCommands()
    {
        var items = PaletteCatalog.Build(new AppSettings());

        Assert.Equal(AppActions.All.Count + BuiltInCommands.All.Count, items.Count);
        Assert.Equal(
            new PaletteItem("island", "Adayı aç / kapat", "Eylem", PaletteKind.Action, AppActions.All[0].Keywords), items[0]);
        Assert.Equal(AppActions.All.Select(a => a.Id), items.Take(AppActions.All.Count).Select(i => i.Id));
        Assert.Equal(BuiltInCommands.All.Select(c => c.Name), items.Skip(AppActions.All.Count).Select(i => i.Title));
        Assert.All(items.Skip(AppActions.All.Count), i => Assert.Equal(PaletteKind.Command, i.Kind));
    }

    [Fact]
    public void Commands_ShowWhetherTheyElevate_AndAreSearchableByFileName()
    {
        var commands = Of(PaletteKind.Command, new AppSettings());

        Assert.Equal(new PaletteItem("cmd:mstsc.exe|", "Uzak Masaüstü", "Komut", PaletteKind.Command, "mstsc.exe"), commands[0]);
        Assert.Equal(
            new PaletteItem("cmd:ipconfig.exe|/flushdns", "DNS önbelleğini temizle", "Komut", PaletteKind.Command, "ipconfig.exe /flushdns"),
            commands[^1]);
        Assert.Equal("Komut · yönetici", commands.Single(c => c.Title == "Komut İstemi (yönetici)").Subtitle);
    }

    [Fact]
    public void CommandId_IsTargetAndArguments_NotTheName()
    {
        var command = new QuickCommand { Name = "Günlükler", Target = "eventvwr.msc", Arguments = "/c:System" };
        Assert.Equal("cmd:eventvwr.msc|/c:System", PaletteCatalog.CommandId(command));
        command.Name = "Olaylar";
        Assert.Equal("cmd:eventvwr.msc|/c:System", PaletteCatalog.CommandId(command));
    }

    /// <summary>Yoksa kullanıcının yönetici olmayan PowerShell'i, hazır gelen yöneticili olanın arkasında kaybolurdu.</summary>
    [Fact]
    public void CommandId_TellsElevatedAndPlainApart()
    {
        Assert.Equal("cmd:admin:powershell.exe|", PaletteCatalog.CommandId(BuiltInCommands.All.Single(c => c.Target == "powershell.exe")));
        Assert.Equal("cmd:powershell.exe|", PaletteCatalog.CommandId(new QuickCommand { Name = "PowerShell", Target = "powershell.exe" }));
    }

    [Fact]
    public void UserCommands_FollowBuiltIns_AndDuplicatesAreSkipped()
    {
        var settings = new AppSettings();
        settings.Tools.Commands.AddRange(
        [
            new QuickCommand { Name = "RDP", Target = "MSTSC.EXE" },                               // hazır olanla aynı
            new QuickCommand { Name = "PowerShell", Target = "powershell.exe" },                   // yöneticisiz: ayrı komut
            new QuickCommand { Name = "Yönetici PS", Target = "powershell.exe", Admin = true },    // hazır olanla aynı
            new QuickCommand { Name = "Sunucu RDP", Target = "mstsc.exe", Arguments = "/v:dc01" },
            new QuickCommand { Name = "DC01", Target = "mstsc.exe", Arguments = "/v:dc01" },       // öncekiyle aynı
        ]);

        var commands = Of(PaletteKind.Command, settings);

        Assert.Equal(["PowerShell", "Sunucu RDP"], commands.Skip(BuiltInCommands.All.Count).Select(c => c.Title));
        Assert.Equal("Uzak Masaüstü", commands[0].Title);
        Assert.Equal(("cmd:powershell.exe|", "Komut"), (commands[^2].Id, commands[^2].Subtitle));
        Assert.Equal(("cmd:mstsc.exe|/v:dc01", "mstsc.exe /v:dc01"), (commands[^1].Id, commands[^1].Keywords));
    }

    [Fact]
    public void UserCommands_WithDifferentlyCasedArguments_AreDifferentCommands()
    {
        var settings = new AppSettings();
        settings.Tools.Commands.AddRange(
        [
            new QuickCommand { Name = "küçük", Target = "ssh.exe", Arguments = "-p 22 a" },
            new QuickCommand { Name = "büyük", Target = "SSH.exe", Arguments = "-P 22 a" },
        ]);

        Assert.Equal(["küçük", "büyük"], Of(PaletteKind.Command, settings).Skip(BuiltInCommands.All.Count).Select(c => c.Title));
        Assert.False(PaletteCatalog.IsSame(settings.Tools.Commands[0], settings.Tools.Commands[1]));
        Assert.True(PaletteCatalog.IsSame(new QuickCommand { Target = "A.exe" }, new QuickCommand { Target = "a.exe" }));
        Assert.False(PaletteCatalog.IsSame(new QuickCommand { Target = "a.exe" }, new QuickCommand { Target = "a.exe", Admin = true }));
    }

    [Theory]
    [InlineData("dns önb", true)]
    [InlineData("DNS  onbellegini temizle", true)]
    [InlineData("dns sunucu", false)]
    [InlineData("önbelleğini", false)]
    [InlineData("  ", false)]
    public void StartsTitle_TellsATypedNameFromATypedCommand(string typed, bool expected) =>
        Assert.Equal(expected, PaletteSearch.StartsTitle(new PaletteItem("x", "DNS önbelleğini temizle", "", PaletteKind.Command), typed));

    [Theory]
    [InlineData("cmd.exe", @"C:\Windows\System32\cmd.exe")]
    [InlineData("CMD.EXE", @"C:\Windows\System32\CMD.EXE")]
    [InlineData("regedit.exe", @"C:\Windows\regedit.exe")]
    [InlineData("cmd", @"C:\Windows\System32\cmd.exe")]         // uzantısız yazılan
    [InlineData("chrome.exe", null)]                               // kabuk kendi kayıtlarından bulur
    [InlineData(@"D:\araclar\cmd.exe", null)]
    [InlineData(@"..\cmd.exe", null)]
    [InlineData("ms-settings:network", null)]
    [InlineData("https://site.com", null)]
    [InlineData("", null)]
    public void CommandPath_FindsBareNamesInTrustedFolders(string target, string? expected)
    {
        HashSet<string> files = new([@"C:\Windows\System32\cmd.exe", @"C:\Windows\regedit.exe", @"C:\Windows\cmd.exe"], StringComparer.OrdinalIgnoreCase);
        Assert.Equal(expected, CommandPath.Find(target, [@"C:\Windows\System32", @"C:\Windows\"], files.Contains));
    }

    [Fact]
    public void Apps_AreSearchableByFileName()
    {
        var settings = new AppSettings
        {
            Apps =
            [
                new AppShortcut { Name = "Word", Target = @"C:\Program Files\Microsoft Office\root\Office16\WINWORD.EXE" },
                new AppShortcut { Name = "", Target = "Microsoft.WindowsCalculator_8wekyb3d8bbwe!App" },
                new AppShortcut { Name = "Kelime", Target = @"c:\program files\microsoft office\root\office16\winword.exe" },
            ],
        };

        Assert.Equal(
            [
                new PaletteItem(@"app:C:\Program Files\Microsoft Office\root\Office16\WINWORD.EXE", "Word", "Uygulama", PaletteKind.App, "WINWORD.EXE"),
                new PaletteItem(
                    "app:Microsoft.WindowsCalculator_8wekyb3d8bbwe!App", "Microsoft.WindowsCalculator_8wekyb3d8bbwe!App", "Uygulama",
                    PaletteKind.App, "Microsoft.WindowsCalculator_8wekyb3d8bbwe!App"),
            ],
            Of(PaletteKind.App, settings));
    }

    [Fact]
    public void Monitors_ShowTheAddress_AndFallBackToItWhenUnnamed()
    {
        var settings = new AppSettings();
        settings.Tools.Monitors.AddRange(
        [
            new MonitorTarget { Name = "Etki alanı", Address = "dc01:389" },
            new MonitorTarget { Name = " ", Address = "https://portal.example.com" },
            new MonitorTarget { Name = "Yedek DC", Address = "DC01:389" },
            new MonitorTarget { Name = "Denetim", Address = "check" },   // eylem kimlikleriyle çakışmaz
        ]);

        Assert.Equal(
            [
                new PaletteItem("monitor:dc01:389", "Etki alanı", "dc01:389", PaletteKind.Monitor, "dc01:389"),
                new PaletteItem(
                    "monitor:https://portal.example.com", "https://portal.example.com", "https://portal.example.com",
                    PaletteKind.Monitor, "https://portal.example.com"),
                new PaletteItem("monitor:check", "Denetim", "check", PaletteKind.Monitor, "check"),
            ],
            Of(PaletteKind.Monitor, settings));
    }

    [Fact]
    public void Notes_UseFirstLineAsTitle_AndKeepTheirPageNumber()
    {
        var settings = new AppSettings
        {
            Notes = "\r\n   \n  Yedekleme planı  \r\nPazartesi tam, diğer günler artımlı",
            MoreNotes = ["", " \n\t", "VLAN listesi"],
        };

        Assert.Equal(
            [
                new PaletteItem("note:0", "Yedekleme planı", "Not", PaletteKind.Note, settings.Notes),
                new PaletteItem("note:3", "VLAN listesi", "Not", PaletteKind.Note, "VLAN listesi"),
            ],
            Of(PaletteKind.Note, settings));
    }

    [Fact]
    public void Notes_CutLongTitlesAndKeywords()
    {
        var sixty = new string('a', 60);
        var settings = new AppSettings
        {
            Notes = sixty,
            MoreNotes = [sixty + "b", new string('a', 55) + "      " + new string('c', 300), new string('a', 59) + "😀 son"],
        };

        var notes = Of(PaletteKind.Note, settings);

        Assert.Equal(sixty, notes[0].Title);
        Assert.Equal(sixty + "…", notes[1].Title);
        Assert.Equal(new string('a', 55) + "…", notes[2].Title);    // kesilen yerdeki boşluk atılır
        Assert.Equal(200, notes[2].Keywords.Length);
        Assert.Equal(new string('a', 59) + "…", notes[3].Title);    // emoji ortasından bölünmez
    }

    [Fact]
    public void Ids_AreUnique()
    {
        var settings = new AppSettings { Notes = "a", MoreNotes = ["a", "a"] };
        settings.Tools.Commands.AddRange(BuiltInCommands.All);
        settings.Apps.AddRange([new AppShortcut { Name = "A", Target = "a.exe" }, new AppShortcut { Name = "B", Target = "a.exe" }]);

        var ids = PaletteCatalog.Build(settings).Select(i => i.Id).ToList();

        Assert.Equal(AppActions.All.Count + BuiltInCommands.All.Count + 1 + 3, ids.Count);
        Assert.Equal(ids.Count, ids.Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    [Fact]
    public void Build_ListsKindsInOrder_AndNumbersNotePagesFromZero()
    {
        var settings = new AppSettings
        {
            Notes = "ilk",
            MoreNotes = ["ikinci", "üçüncü"],
            Apps = [new AppShortcut { Name = "Not Defteri", Target = "notepad.exe" }],
        };
        settings.Tools.Monitors.Add(new MonitorTarget { Name = "DC", Address = "dc01" });
        settings.Tools.Commands.Add(new QuickCommand { Name = "Sunucu RDP", Target = "mstsc.exe", Arguments = "/v:dc01" });

        var items = PaletteCatalog.Build(settings);

        Assert.Equal(items.Select(i => i.Kind).Order(), items.Select(i => i.Kind));
        Assert.Equal(
            ["cmd:mstsc.exe|/v:dc01", "app:notepad.exe", "monitor:dc01", "note:0", "note:1", "note:2"],
            items.Skip(AppActions.All.Count + BuiltInCommands.All.Count).Select(i => i.Id));
    }

    /// <summary>Klasör kısayolunun hedefi "\" ile biter (AppShortcut.Add da böyle ele alır).</summary>
    [Theory]
    [InlineData(@"D:\Araçlar\Betikler\", "Betikler")]
    [InlineData(@"\\sunucu\paylasim\Kurulum\\", "Kurulum")]
    [InlineData("C:/Tools/", "Tools")]
    [InlineData(@"C:\", "C:")]
    public void Apps_FolderTarget_IsSearchableByFolderName(string target, string keywords)
    {
        var settings = new AppSettings { Apps = [new AppShortcut { Name = "Kısayol", Target = target }] };

        Assert.Equal(new PaletteItem("app:" + target, "Kısayol", "Uygulama", PaletteKind.App, keywords), Of(PaletteKind.App, settings).Single());
    }

    [Fact]
    public void Notes_HugeNote_StaysSmallInTheCatalog()
    {
        var note = Of(PaletteKind.Note, new AppSettings { Notes = new string('ş', 1_000_000) }).Single();

        Assert.Equal(new string('ş', 60) + "…", note.Title);
        Assert.Equal(200, note.Keywords.Length);
    }
}

public class PaletteSearchTests
{
    private static readonly IReadOnlyList<PaletteItem> Catalog = PaletteCatalog.Build(new AppSettings());

    private static PaletteItem Item(string title, PaletteKind kind = PaletteKind.Command, string keywords = "", string? id = null) =>
        new(id ?? title, title, "", kind, keywords);

    private static string[] Titles(IReadOnlyList<PaletteItem> items, string? query, string[]? recent = null, int limit = 8) =>
        PaletteSearch.Find(items, query, recent ?? [], limit).Select(i => i.Title).ToArray();

    private static void UnderCulture(string name, Action test)
    {
        var before = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(name);
        try { test(); }
        finally { CultureInfo.CurrentCulture = before; }
    }

    [Theory]
    [InlineData("tr-TR")]
    [InlineData("en-US")]
    public void Fold_GivesTheSameResult_UnderAnyCulture(string culture) => UnderCulture(culture, () =>
    {
        // Kültür gerçekten değişti mi: Türkçede "I" küçülünce "ı" olur.
        Assert.Equal(culture == "tr-TR" ? "ı" : "i", "I".ToLower());

        Assert.All((string[])["ISI", "ısı", "İsi", "isi", "İSİ", "Isı"], text => Assert.Equal("isi", PaletteSearch.Fold(text)));
        Assert.Equal("cgosu cgosu", PaletteSearch.Fold("ÇĞÖŞÜ çğöşü"));
        Assert.Equal("kayit defteri duzenleyicisi", PaletteSearch.Fold("Kayıt Defteri Düzenleyicisi"));
        Assert.Equal("wf.msc /v:dc01 äß", PaletteSearch.Fold("WF.MSC /V:DC01 Äß"));
    });

    [Fact]
    public void Fold_TreatsCircumflexedTurkishVowels_AsPlain() => Assert.Equal("kagit hala resmi sukut", PaletteSearch.Fold("Kâğıt HÂLÂ resmî sükût"));

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    public void Find_NonPositiveLimit_ReturnsNothing(int limit)
    {
        Assert.Empty(PaletteSearch.Find(Catalog, "a", [], limit));
        Assert.Empty(PaletteSearch.Find(Catalog, null, [], limit));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  \t")]
    public void Find_EmptyQuery_ListsRecentFirst_ThenCatalogOrder(string? query)
    {
        PaletteItem[] items = [Item("Bir"), Item("İki"), Item("Üç"), Item("Dört"), Item("Beş")];

        Assert.Equal(["Bir", "İki", "Üç", "Dört", "Beş"], Titles(items, query));
        Assert.Equal(["Dört", "İki", "Bir", "Üç", "Beş"], Titles(items, query, ["Dört", "silinmiş", "İki", "Dört"]));
        Assert.Equal(["Dört", "İki", "Bir"], Titles(items, query, ["Dört", "İki"], limit: 3));
    }

    [Fact]
    public void Find_DefaultLimit_IsEight()
    {
        Assert.Equal(8, PaletteSearch.Find(Catalog, null, []).Count);
        Assert.Equal(8, PaletteSearch.Find(Catalog, "a", []).Count);
    }

    [Fact]
    public void Find_RequiresEveryWord_InTitleOrKeywords()
    {
        PaletteItem[] items =
        [
            Item("Sunucu izleme", keywords: "monitor server"),
            Item("Sunucuları şimdi denetle", keywords: "yokla check"),
            Item("Ağ araçları", keywords: "ping dns"),
        ];

        Assert.Equal(["Sunucu izleme", "Sunucuları şimdi denetle"], Titles(items, "sunucu"));
        Assert.Equal(["Sunucu izleme"], Titles(items, "  SUNUCU   Server "));
        Assert.Equal(["Sunucuları şimdi denetle"], Titles(items, "yokla sunucu"));
        Assert.Empty(Titles(items, "sunucu ping"));
    }

    [Fact]
    public void Find_RanksExact_ThenStart_ThenWordStarts_ThenAnywhere_ThenKeywords()
    {
        PaletteItem[] items =
        [
            Item("Defter", keywords: "not karalama"),
            Item("Anotasyon"),
            Item("Sunucu notları"),
            Item("Not ekle…"),
            Item("Not"),
        ];

        Assert.Equal(["Not", "Not ekle…", "Sunucu notları", "Anotasyon", "Defter"], Titles(items, "not"));
    }

    [Fact]
    public void Find_MultipleWords_RankTheSameWay()
    {
        PaletteItem[] items =
        [
            Item("Rapor", keywords: "disk yönetimi"),
            Item("Harddisk yönetimi"),
            Item("Yönetimi kolay disk"),
            Item("Disk yönetimi ve bölümler"),
            Item("Disk Yönetimi"),
        ];

        Assert.Equal(
            ["Disk Yönetimi", "Disk yönetimi ve bölümler", "Yönetimi kolay disk", "Harddisk yönetimi", "Rapor"],
            Titles(items, "disk yönetimi"));
        Assert.Equal(
            ["Yönetimi kolay disk", "Disk yönetimi ve bölümler", "Disk Yönetimi", "Harddisk yönetimi", "Rapor"],
            Titles(items, "dis yon"));
        // Sözcük başına denk gelmeyen parça yalnızca "herhangi bir yerinde" sayılır.
        Assert.Equal(
            ["Harddisk yönetimi", "Yönetimi kolay disk", "Disk yönetimi ve bölümler", "Disk Yönetimi", "Rapor"],
            Titles(items, "isk yon"));
    }

    [Fact]
    public void Find_MatchesWordStarts_IgnoringTurkishLetters()
    {
        Assert.Equal(["Ağ araçları", "Ağ Bağlantıları"], Titles(Catalog, "ag")[..2]);
        Assert.Equal(["Görev Yöneticisi"], Titles(Catalog, "gor yon"));
        Assert.Equal(["Görev Yöneticisi"], Titles(Catalog, "GÖR YÖN"));
        Assert.Equal("Pomodoro'yu başlat / durdur", Titles(Catalog, "pomodoro baslat")[0]);
        // Başlık sözcükleri noktalama işaretlerinden de bölünür: "(yönetici)", "Pomodoro'yu".
        Assert.Equal(
            ["Aygıt Yöneticisi", "Görev Yöneticisi", "PowerShell (yönetici)", "Komut İstemi (yönetici)", "hosts dosyası (yönetici)"],
            Titles(Catalog, "yonetici"));
        Assert.Equal(["Pomodoro'yu başlat / durdur"], Titles(Catalog, "yu dur"));
    }

    [Fact]
    public void Find_ReachesCommandsByFileName()
    {
        Assert.Equal(["Uzak Masaüstü"], Titles(Catalog, "mstsc"));
        Assert.Equal(["Grup İlkesi Düzenleyicisi"], Titles(Catalog, "GPEDIT.MSC"));
        Assert.Equal(["DNS önbelleğini temizle", "Ağ araçları"], Titles(Catalog, "dns"));
    }

    [Theory]
    [InlineData("tr-TR")]
    [InlineData("en-US")]
    public void Find_IsCultureIndependent(string culture) => UnderCulture(culture, () =>
    {
        PaletteItem[] items = [Item("Isı haritası"), Item("IIS Yönetimi"), Item("İş listesi")];

        Assert.Equal(["Isı haritası"], Titles(items, "ISI"));
        Assert.Equal(["Isı haritası"], Titles(items, "isi"));
        Assert.Equal(["IIS Yönetimi"], Titles(items, "iis"));
        Assert.Equal(["İş listesi"], Titles(items, "IS LISTESI"));
    });

    [Fact]
    public void Find_SingleWordWithNoMatch_FallsBackToLettersInOrder()
    {
        Assert.Equal("Görev Yöneticisi", Titles(Catalog, "gryn")[0]);

        PaletteItem[] items = [Item("Disk Yönetimi"), Item("Disk"), Item("Dosya"), Item("Diskler")];
        // Kısa başlık önce gelir; son kullanılmış olmak bunu değiştirmez.
        Assert.Equal(["Disk", "Diskler", "Disk Yönetimi"], Titles(items, "dsk", recent: ["Disk Yönetimi"]));
    }

    [Fact]
    public void Find_Fallback_IsOnlyForSingleWordsOfThreeLetters_WhenNothingElseMatches()
    {
        PaletteItem[] items = [Item("Disk Yönetimi"), Item("Hızlı dsk aracı")];

        Assert.Equal(["Hızlı dsk aracı"], Titles(items, "dsk"));
        Assert.Empty(Titles(items, "dy"));
        Assert.Empty(Titles(items, "dsk ynt"));
        Assert.Empty(Titles([Item("Rapor", keywords: "disk")], "dsk"));
    }

    [Fact]
    public void Find_Ties_GoToRecent_ThenKind_ThenCatalogOrder()
    {
        PaletteItem[] items =
        [
            Item("Yedek", PaletteKind.Note, id: "n"),
            Item("Yedek", PaletteKind.App, id: "a1"),
            Item("Yedek", PaletteKind.App, id: "a2"),
            Item("Yedek", PaletteKind.Action, id: "e"),
            Item("Yedekleme", PaletteKind.Action, id: "uzun"),
        ];
        string[] Ids(params string[] recent) => PaletteSearch.Find(items, "yedek", recent).Select(i => i.Id).ToArray();

        Assert.Equal(["e", "a1", "a2", "n", "uzun"], Ids());
        Assert.Equal(["a2", "n", "e", "a1", "uzun"], Ids("a2", "yok", "n"));
        // Son kullanılmış olmak daha iyi eşleşmenin önüne geçirmez.
        Assert.Equal(["e", "a1", "a2", "n", "uzun"], Ids("uzun"));
    }

    [Fact]
    public void Remember_MovesToFront_AndKeepsTwenty()
    {
        List<string> recent = ["a", "b", "c"];

        PaletteSearch.Remember(recent, "d");
        Assert.Equal(["d", "a", "b", "c"], recent);
        PaletteSearch.Remember(recent, "b");
        Assert.Equal(["b", "d", "a", "c"], recent);

        for (var i = 0; i < 30; i++) PaletteSearch.Remember(recent, $"id{i}");
        Assert.Equal(20, recent.Count);
        Assert.Equal(("id29", "id10"), (recent[0], recent[^1]));
    }

    [Fact]
    public void Fold_KeepsLength_AndIsStable_ForEveryChar()
    {
        for (var c = char.MinValue; c < char.MaxValue; c++)
        {
            var folded = PaletteSearch.Fold(c.ToString());
            Assert.Equal(1, folded.Length);
            Assert.Equal(folded, PaletteSearch.Fold(folded));
        }
        Assert.Equal("", PaletteSearch.Fold(""));
        Assert.Equal("😀 i", PaletteSearch.Fold("😀 I"));
    }

    [Theory]
    [InlineData("tr-TR")]
    [InlineData("en-US")]
    public void Find_EveryCatalogItem_ComesFirstForItsOwnTitle_InAnyCasing(string culture)
    {
        var casing = CultureInfo.GetCultureInfo(culture);

        Assert.All(Catalog, item =>
        {
            foreach (var typed in (string[])[item.Title, item.Title.ToUpper(casing), item.Title.ToLower(casing)])
                Assert.Same(item, PaletteSearch.Find(Catalog, typed, [], 1).Single());
        });
    }

    [Fact]
    public void Find_SurvivesHostileQueries()
    {
        string[] queries =
        [
            new string('a', 10_000),
            string.Join(' ', Enumerable.Repeat("ag", 5_000)),
            "ğry" + new string(' ', 10_000) + "x",
            @"(.*+?[\",
            "\0",
            "\ud83d",
            "…",
            "|",
        ];
        PaletteItem[] items = [.. Catalog, Item(""), Item(new string('ı', 10_000), keywords: new string('İ', 10_000))];

        var watch = Stopwatch.StartNew();
        Assert.All(queries, q => Assert.InRange(PaletteSearch.Find(items, q, ["yok", ""], 3).Count, 0, 3));
        Assert.InRange(watch.Elapsed, TimeSpan.Zero, TimeSpan.FromSeconds(2));

        Assert.Single(PaletteSearch.Find(items, new string('I', 10_000), []));
        Assert.Empty(PaletteSearch.Find([], "ag", []));
        Assert.Empty(PaletteSearch.Find([], "gryn", []));
        Assert.Empty(PaletteSearch.Find([], null, ["x"]));
        Assert.Equal(items.Length, PaletteSearch.Find(items, null, [], int.MaxValue).Count);
    }

    [Fact]
    public void Find_BetterMatch_BeatsKindAndRecency_AndSurvivesTheCut()
    {
        PaletteItem[] items =
        [
            Item("Rapor", PaletteKind.Action, keywords: "yedek", id: "anahtar"),
            Item("Yedekleme planı", PaletteKind.Action, id: "eylem"),
            Item("Yedek", PaletteKind.Note, id: "not"),
        ];

        Assert.Equal(["Yedek", "Yedekleme planı", "Rapor"], Titles(items, "yedek", recent: ["anahtar", "eylem"]));
        Assert.Equal(["Yedek"], Titles(items, "yedek", recent: ["anahtar", "eylem"], limit: 1));
    }

    [Fact]
    public void Find_Fallback_SameLengthTies_GoToRecent_ThenKind_ThenCatalogOrder()
    {
        PaletteItem[] items =
        [
            Item("Disk1", PaletteKind.Note, id: "n"),
            Item("Disk2", PaletteKind.App, id: "a"),
            Item("Disk3", PaletteKind.Action, id: "e1"),
            Item("Disk4", PaletteKind.Action, id: "e2"),
            Item("Dısk", PaletteKind.Note, id: "kısa"),
        ];
        string[] Ids(params string[] recent) => PaletteSearch.Find(items, "DSK", recent).Select(i => i.Id).ToArray();

        Assert.Equal(["kısa", "e1", "e2", "a", "n"], Ids());
        Assert.Equal(["kısa", "n", "a", "e1", "e2"], Ids("n", "a"));
        Assert.Equal(["kısa", "e1"], PaletteSearch.Find(items, "dsk", [], 2).Select(i => i.Id));
    }

    [Fact]
    public void Remember_CollapsesRepeats_AndTrimsAnOverlongList()
    {
        List<string> recent = ["a", "b", "a", "c", "a"];
        PaletteSearch.Remember(recent, "a");
        Assert.Equal(["a", "b", "c"], recent);
        PaletteSearch.Remember(recent, "a");
        Assert.Equal(["a", "b", "c"], recent);

        var many = Enumerable.Range(0, 50).Select(i => $"id{i}").ToList();
        PaletteSearch.Remember(many, "id49");
        Assert.Equal(20, many.Count);
        Assert.Equal(["id49", "id0", "id1"], many.Take(3));
    }

    [Fact]
    public void Remember_ThenFind_PutsTheItemFirst_UntilItLeavesTheCatalog()
    {
        List<string> recent = [];
        PaletteSearch.Remember(recent, "cmd:taskschd.msc|");
        PaletteSearch.Remember(recent, "tab:tools");

        Assert.Equal(["Araçlar", "Görev Zamanlayıcı", "Adayı aç / kapat"], Titles(Catalog, null, [.. recent], limit: 3));
        Assert.Equal(["Görev Zamanlayıcı", "Görev Yöneticisi", "Yapılacak ekle…"], Titles(Catalog, "görev", [.. recent]));

        var without = Catalog.Where(i => i.Id != "cmd:taskschd.msc|").ToList();
        Assert.Equal(["Araçlar", "Adayı aç / kapat"], Titles(without, "", [.. recent], limit: 2));
        Assert.Equal(["Görev Yöneticisi", "Yapılacak ekle…"], Titles(without, "görev", [.. recent]));
    }
}

public class PaletteParserTests
{
    private static PaletteInput Search(string query) => new PaletteInput.Search(query);

    [Theory]
    [InlineData("10 dk", 600)]
    [InlineData("10dk", 600)]
    [InlineData("10 dakika", 600)]
    [InlineData("90 sn", 90)]
    [InlineData("90 saniye", 90)]
    [InlineData("2 sa", 7200)]
    [InlineData("2 saat", 7200)]
    [InlineData("1 sa 30 dk", 5400)]
    [InlineData("1 saat 30 dakika", 5400)]
    [InlineData("  25 DK ", 1500)]
    [InlineData("10 DAKİKA", 600)]
    [InlineData("10 DAKIKA", 600)]
    [InlineData("1 Saat 15 Dakika", 4500)]
    [InlineData("1 sn", 1)]
    [InlineData("24 sa", 86400)]
    [InlineData("1440 dk", 86400)]
    [InlineData("1 dk 30 sn", 90)]          // Describe'ın yazdığı biçim de okunur
    [InlineData("1 sa 5 dk 10 sn", 3910)]
    [InlineData("1sa30dk", 5400)]
    public void Parse_Duration_IsTimer(string text, int seconds) =>
        Assert.Equal(new PaletteInput.Timer(TimeSpan.FromSeconds(seconds)), PaletteParser.Parse(text));

    [Theory]
    [InlineData("10")]              // birimsiz sayı
    [InlineData("0 dk")]
    [InlineData("0 sa 0 dk")]
    [InlineData("25 sa")]           // 24 saatten uzun
    [InlineData("1441 dk")]
    [InlineData("24 sa 1 sn")]
    [InlineData("99999999999999999999 dk")]
    [InlineData("10 dkk")]
    [InlineData("dk")]
    [InlineData("10 dk sonra")]
    [InlineData("30 dk 1 sa")]      // önce saat, sonra dakika
    [InlineData("1 sa 30")]
    [InlineData("-5 dk")]
    [InlineData("1,5 sa")]
    [InlineData("١٠ dk")]           // ASCII olmayan rakam
    public void Parse_NotADuration_IsSearch(string text) => Assert.Equal(Search(text), PaletteParser.Parse(text));

    [Theory]
    [InlineData("tr-TR")]
    [InlineData("en-US")]
    public void Parse_IsCultureIndependent(string culture)
    {
        var before = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
        try
        {
            Assert.Equal(new PaletteInput.Timer(TimeSpan.FromMinutes(10)), PaletteParser.Parse("10 DAKIKA"));
            Assert.Equal(new PaletteInput.Net(NetTool.Ping, "DC01"), PaletteParser.Parse("PING DC01"));
            Assert.Equal(new PaletteInput.Net(NetTool.Ping, "DC01"), PaletteParser.Parse("PİNG DC01"));
            Assert.Equal(new PaletteInput.Todo("IIS yeniden başlat"), PaletteParser.Parse("GÖREV: IIS yeniden başlat"));
        }
        finally { CultureInfo.CurrentCulture = before; }
    }

    [Theory]
    [InlineData("not: süt al", "süt al")]
    [InlineData("NOT: Süt AL", "Süt AL")]
    [InlineData("Not:süt al", "süt al")]
    [InlineData("n: süt al", "süt al")]
    [InlineData("N:süt al", "süt al")]
    [InlineData("  not:   süt al  ", "süt al")]
    [InlineData("not: saat: 14.00", "saat: 14.00")]
    [InlineData(@"not: C:\Temp temizlenecek", @"C:\Temp temizlenecek")]
    [InlineData("not: ping dc01", "ping dc01")]
    [InlineData("not: 10 dk", "10 dk")]
    public void Parse_NotePrefix_IsNote(string text, string note) => Assert.Equal(new PaletteInput.Note(note), PaletteParser.Parse(text));

    [Theory]
    [InlineData("yap: yedekleri denetle", "yedekleri denetle")]
    [InlineData("Yap:yedekleri denetle", "yedekleri denetle")]
    [InlineData("görev: yarın 14:30 toplantı", "yarın 14:30 toplantı")]
    [InlineData("gorev: yedek", "yedek")]
    [InlineData("GÖREV: Yedek", "Yedek")]
    public void Parse_TodoPrefix_IsTodo(string text, string todo) => Assert.Equal(new PaletteInput.Todo(todo), PaletteParser.Parse(text));

    [Theory]
    [InlineData("not defteri")]             // iki nokta yoksa Not Defteri aranır
    [InlineData("not")]
    [InlineData("not:")]
    [InlineData("n:")]
    [InlineData("yap:")]
    [InlineData("görev:")]
    [InlineData("görev yöneticisi")]
    [InlineData("yapı: çatı")]
    [InlineData("not : süt")]
    [InlineData(@"N:\Paylasim\Kurulum")]    // sürücü yolu not değildir
    [InlineData("n:/paylasim")]
    [InlineData("ping")]
    [InlineData("port")]
    [InlineData("portal")]
    [InlineData("pingpong masa")]
    [InlineData("dns: example.com")]
    [InlineData("Olay Görüntüleyicisi")]
    public void Parse_EverythingElse_IsSearch(string text) => Assert.Equal(Search(text), PaletteParser.Parse(text));

    [Theory]
    [InlineData(null, "")]
    [InlineData("", "")]
    [InlineData("  \t ", "")]
    [InlineData("  Görev Yöneticisi ", "Görev Yöneticisi")]
    [InlineData("not:   ", "not:")]
    [InlineData("ping   ", "ping")]
    public void Parse_Search_IsTrimmed(string? text, string query) => Assert.Equal(Search(query), PaletteParser.Parse(text));

    [Theory]
    [InlineData("ping dc01", NetTool.Ping, "dc01")]
    [InlineData("Ping   10.0.0.1  ", NetTool.Ping, "10.0.0.1")]
    [InlineData("dns example.com", NetTool.Dns, "example.com")]
    [InlineData("nslookup example.com", NetTool.Dns, "example.com")]
    [InlineData("port sunucu:80,443", NetTool.Port, "sunucu:80,443")]
    [InlineData("port sunucu 80, 443", NetTool.Port, "sunucu 80, 443")]
    [InlineData("tracert 8.8.8.8", NetTool.Trace, "8.8.8.8")]
    [InlineData("TRACE Sunucu01", NetTool.Trace, "Sunucu01")]
    [InlineData("ping\tdc01", NetTool.Ping, "dc01")]
    public void Parse_NetworkWord_IsNet(string text, NetTool tool, string target) =>
        Assert.Equal(new PaletteInput.Net(tool, target), PaletteParser.Parse(text));

    [Theory]
    [InlineData(600, "10 dk")]
    [InlineData(7200, "2 sa")]
    [InlineData(5400, "1 sa 30 dk")]
    [InlineData(90, "1 dk 30 sn")]
    [InlineData(45, "45 sn")]
    [InlineData(60, "1 dk")]
    [InlineData(3601, "1 sa 1 sn")]
    [InlineData(3661, "1 sa 1 dk 1 sn")]
    [InlineData(86400, "24 sa")]
    public void Describe_Timer(int seconds, string expected) =>
        Assert.Equal("Geri sayım başlat: " + expected, PaletteParser.Describe(new PaletteInput.Timer(TimeSpan.FromSeconds(seconds))));

    [Fact]
    public void Describe_NamesTheSpecialRow()
    {
        Assert.Equal("Not ekle: süt al", PaletteParser.Describe(new PaletteInput.Note("süt al")));
        Assert.Equal("Yapılacak ekle: yedekleri denetle", PaletteParser.Describe(new PaletteInput.Todo("yedekleri denetle")));
        Assert.Equal("Ping: dc01", PaletteParser.Describe(new PaletteInput.Net(NetTool.Ping, "dc01")));
        Assert.Equal("DNS sorgusu: example.com", PaletteParser.Describe(new PaletteInput.Net(NetTool.Dns, "example.com")));
        Assert.Equal("Port denetimi: sunucu:80,443", PaletteParser.Describe(new PaletteInput.Net(NetTool.Port, "sunucu:80,443")));
        Assert.Equal("Yol izleme: 8.8.8.8", PaletteParser.Describe(new PaletteInput.Net(NetTool.Trace, "8.8.8.8")));
        Assert.Equal("", PaletteParser.Describe(new PaletteInput.Search("görev")));
        Assert.Equal("Geri sayım başlat: 1 dk 30 sn", PaletteParser.Describe(PaletteParser.Parse("90 sn")));
    }

    [Theory]
    [InlineData("86400 sn", 86400)]
    [InlineData("65535 sn", 65535)]
    [InlineData("65536 sn", 65536)]
    [InlineData("00010 dk", 600)]
    [InlineData("0 sa 10 dk", 600)]
    [InlineData("1 sa 90 dk", 9000)]
    [InlineData("23 sa 59 dk 60 sn", 86400)]
    [InlineData("10\u00A0dk", 600)]                     // bölünemez boşluk
    [InlineData("1 SAAT 30 DAKİKA 15 SANİYE", 5415)]
    [InlineData("15 SANIYE", 15)]
    public void Parse_DurationAtTheEdges_IsTimer(string text, int seconds) =>
        Assert.Equal(new PaletteInput.Timer(TimeSpan.FromSeconds(seconds)), PaletteParser.Parse(text));

    [Theory]
    [InlineData("86401 sn")]
    [InlineData("23 sa 59 dk 61 sn")]
    [InlineData("99999 sa")]
    [InlineData("99999 sa 99999 dk 99999 sn")]
    [InlineData("100000 sn")]
    [InlineData("99999999999 dk")]      // int'e sığmaz
    [InlineData("1 sa 1 sa")]
    [InlineData("1 dk 1 dk")]
    [InlineData("1 sn 1 dk")]
    [InlineData("10 dk.")]
    [InlineData("+10 dk")]
    [InlineData("10.0 dk")]
    [InlineData("1e3 sn")]
    [InlineData("0x10 dk")]
    [InlineData("１０ dk")]              // tam genişlikli rakam
    [InlineData("10 d k")]
    [InlineData("sa dk sn")]
    public void Parse_DurationOutOfRangeOrMalformed_IsSearch(string text) => Assert.Equal(Search(text), PaletteParser.Parse(text));

    [Fact]
    public void Parse_ReadsBackEveryDurationDescribeWrites()
    {
        const string prefix = "Geri sayım başlat: ";
        for (var seconds = 1; seconds <= 86_400; seconds++)
        {
            var timer = new PaletteInput.Timer(TimeSpan.FromSeconds(seconds));
            Assert.Equal(timer, PaletteParser.Parse(PaletteParser.Describe(timer)[prefix.Length..]));
        }
    }

    [Theory]
    [InlineData(0, "0 sn")]
    [InlineData(90_000, "25 sa")]
    [InlineData(131_415, "36 sa 30 dk 15 sn")]
    public void Describe_TimerOutsideTheTypedRange_StillReads(int seconds, string expected) =>
        Assert.Equal("Geri sayım başlat: " + expected, PaletteParser.Describe(new PaletteInput.Timer(TimeSpan.FromSeconds(seconds))));

    [Theory]
    [InlineData("ping ::1", NetTool.Ping, "::1")]
    [InlineData("ping fe80::1%12", NetTool.Ping, "fe80::1%12")]
    [InlineData("port [2001:db8::1]:443", NetTool.Port, "[2001:db8::1]:443")]
    [InlineData("dns 2001:db8::1", NetTool.Dns, "2001:db8::1")]
    [InlineData("port sunucu:65536", NetTool.Port, "sunucu:65536")]     // sayıyı ağ aracı denetler
    [InlineData("port sunucu:99999999999", NetTool.Port, "sunucu:99999999999")]
    [InlineData("ping not: x", NetTool.Ping, "not: x")]
    [InlineData("ping -t dc01", NetTool.Ping, "-t dc01")]
    [InlineData("NSLOOKUP İstanbul.example", NetTool.Dns, "İstanbul.example")]
    [InlineData("ping\u00A0dc01", NetTool.Ping, "dc01")]
    [InlineData("trace 10 dk", NetTool.Trace, "10 dk")]
    public void Parse_NetworkTarget_IsPassedOnUntouched(string text, NetTool tool, string target) =>
        Assert.Equal(new PaletteInput.Net(tool, target), PaletteParser.Parse(text));

    [Theory]
    [InlineData("not: ::1 geri döngü", "::1 geri döngü")]
    [InlineData("n: [::1]:80", "[::1]:80")]
    [InlineData(@"n: \\sunucu\paylasim", @"\\sunucu\paylasim")]
    [InlineData("not:\tsekmeli", "sekmeli")]
    [InlineData("not: iki\nsatır", "iki\nsatır")]
    [InlineData("N: IŞIK ılık", "IŞIK ılık")]
    public void Parse_NoteText_IsKeptAsTyped(string text, string note) => Assert.Equal(new PaletteInput.Note(note), PaletteParser.Parse(text));

    [Theory]
    [InlineData(@"n:\")]
    [InlineData("n:/")]
    [InlineData(": süt")]
    [InlineData("::1")]
    [InlineData("notlar: süt")]
    [InlineData("yapılacak: süt")]
    [InlineData("ping:dc01")]
    [InlineData("pingdc01 x")]
    [InlineData("traceroute")]
    public void Parse_NearMisses_AreSearches(string text) => Assert.Equal(Search(text), PaletteParser.Parse(text));

    [Theory]
    [InlineData("tr-TR")]
    [InlineData("en-US")]
    public void Parse_UpperCasePrefixes_WorkUnderAnyCulture(string culture)
    {
        var before = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
        try
        {
            Assert.Equal(new PaletteInput.Note("IIS"), PaletteParser.Parse("N: IIS"));
            Assert.Equal(new PaletteInput.Note("IIS"), PaletteParser.Parse("NOT: IIS"));
            Assert.Equal(new PaletteInput.Todo("IIS"), PaletteParser.Parse("YAP: IIS"));
            Assert.Equal(new PaletteInput.Timer(TimeSpan.FromSeconds(15)), PaletteParser.Parse("15 SANIYE"));
            Assert.Equal(new PaletteInput.Timer(TimeSpan.FromSeconds(15)), PaletteParser.Parse("15 SANİYE"));
            Assert.Equal(new PaletteInput.Net(NetTool.Trace, "IIS01"), PaletteParser.Parse("TRACERT IIS01"));
            Assert.Equal("Geri sayım başlat: 1 sa 1 dk 1 sn", PaletteParser.Describe(PaletteParser.Parse("3661 SN")));
        }
        finally { CultureInfo.CurrentCulture = before; }
    }

    /// <summary>Boşluk yığını regex'i geri izlemeye boğmamalı: süre karesel değil doğrusal artar.</summary>
    [Fact]
    public void Parse_LongText_NeitherHangsNorThrows()
    {
        var blanks = new string(' ', 20_000);
        string[] texts =
        [
            "1 sa" + blanks + "x",
            "1 sa" + blanks + "1 dk" + blanks + "x",
            "1" + blanks + "x",
            "1 sa 1" + blanks + "dkx",
            new string('9', 10_000) + " dk",
            new string('a', 10_000),
            string.Join(' ', Enumerable.Repeat("1 sa", 5_000)),
            new string(':', 10_000),
        ];

        var watch = Stopwatch.StartNew();
        Assert.All(texts, text => Assert.Equal(Search(text), PaletteParser.Parse(text)));
        Assert.Equal(new PaletteInput.Timer(TimeSpan.FromMinutes(90)), PaletteParser.Parse("1 sa" + blanks + "30 dk"));
        Assert.Equal(new PaletteInput.Note(new string('ş', 10_000)), PaletteParser.Parse("not:" + blanks + new string('ş', 10_000)));
        Assert.Equal(new PaletteInput.Net(NetTool.Ping, new string('a', 10_000)), PaletteParser.Parse("ping" + blanks + new string('a', 10_000)));
        Assert.InRange(watch.Elapsed, TimeSpan.Zero, TimeSpan.FromSeconds(1));
    }

    [Fact]
    public void Parse_And_Describe_NeverThrow_OnArbitraryText()
    {
        string[] pieces =
        [
            " ", "\t", "\n", "\u00A0", ":", "::", "0", "1", "99999", "999999", "sa", "saat", "dk", "dakika", "sn", "saniye", "SANİYE",
            "not", "n", "N", "yap", "görev", "GÖREV", "ping", "PİNG", "dns", "nslookup", "port", "trace", "tracert", @"\", "/",
            "I", "ı", "İ", "ğ", "…", "😀", "\ud83d", "\0", "(", "'", "|", "[::1]", "-", ",",
        ];
        var random = new Random(20261228);
        var catalog = PaletteCatalog.Build(new AppSettings());

        for (var n = 0; n < 5_000; n++)
        {
            var text = string.Concat(Enumerable.Range(0, random.Next(8)).Select(_ => pieces[random.Next(pieces.Length)]));

            var input = PaletteParser.Parse(text);

            Assert.Equal(input is PaletteInput.Search, PaletteParser.Describe(input) == "");
            switch (input)
            {
                case PaletteInput.Search s: Assert.Equal(text.Trim(), s.Query); break;
                case PaletteInput.Timer t: Assert.InRange(t.Duration, TimeSpan.FromSeconds(1), TimeSpan.FromHours(24)); break;
                case PaletteInput.Note { Text: var note }: Assert.True(note.Length > 0 && note == note.Trim()); break;
                case PaletteInput.Todo { Text: var todo }: Assert.True(todo.Length > 0 && todo == todo.Trim()); break;
                case PaletteInput.Net { Target: var target }: Assert.True(target.Length > 0 && target == target.Trim()); break;
            }
            Assert.InRange(PaletteSearch.Find(catalog, text, [], 5).Count, 0, 5);
        }
    }

    /// <summary>
    /// Hazır başlıklar yazılınca özel satıra dönüşmez; tek istisna "dns" ile başlayan komuttur.
    /// Palet özel satırın altında ham yazının arama sonuçlarını da gösterirse o da bulunur.
    /// </summary>
    [Fact]
    public void Parse_CatalogTitles_AreSearches_ExceptTheDnsCommand()
    {
        var catalog = PaletteCatalog.Build(new AppSettings());

        Assert.Equal(["DNS önbelleğini temizle"], catalog.Where(i => PaletteParser.Parse(i.Title) is not PaletteInput.Search).Select(i => i.Title));
        Assert.Equal(new PaletteInput.Net(NetTool.Dns, "önbelleğini"), PaletteParser.Parse("dns önbelleğini"));
        Assert.Equal("DNS önbelleğini temizle", PaletteSearch.Find(catalog, "dns önbelleğini", [])[0].Title);
    }
}

public class PaletteHintTests
{
    [Theory]
    [InlineData("not:", "Notu yaz, Enter ile ekle")]
    [InlineData("NOT: ", "Notu yaz, Enter ile ekle")]
    [InlineData("n:", "Notu yaz, Enter ile ekle")]
    [InlineData("yap:", "Yapılacağı yaz: “yarın 14:30 toplantı”")]
    [InlineData("Görev: ", "Yapılacağı yaz: “yarın 14:30 toplantı”")]
    [InlineData("ping", "Adresi yaz: ping sunucu")]
    [InlineData("tracert ", "Adresi yaz: tracert sunucu")]
    [InlineData("port", "Adresi yaz: port sunucu:80,443")]
    [InlineData("dns", "Adresi yaz: dns sunucu")]
    public void Hint_TellsWhatToTypeAfterAPrefix(string text, string hint) => Assert.Equal(hint, PaletteParser.Hint(text));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not")]            // "Not Defteri" araması olabilir
    [InlineData("not: süt al")]    // artık yazılmış; özel satır görünür
    [InlineData("ping sunucu")]
    [InlineData("hizmetler")]
    public void Hint_IsEmptyOtherwise(string? text) => Assert.Equal("", PaletteParser.Hint(text));
}
