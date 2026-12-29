using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using YuzerAda.App.Capture;
using YuzerAda.App.Services;
using YuzerAda.Core.Capture;

namespace YuzerAda.App.Island;

/// <summary>Ekran görüntüsü düğmeleri, kısayolları ve çekimden sonra ne olacağı.</summary>
public partial class ShotsView : UserControl
{
    private static readonly (string Id, string Name)[] Kinds =
        [("shot:region", "Bölge ya da pencere seç"), ("shot:window", "Etkin pencere"), ("shot:screen", "Tam ekran"), ("shot:last", "Son bölge"), ("shot:all", "Bütün ekranlar"), ("shot:text", "Metin kopyala")];

    private static readonly (ShotTarget Target, string Name)[] TargetNames =
        [(ShotTarget.Editor, "Düzenleyici"), (ShotTarget.Clipboard, "Kopyala"), (ShotTarget.File, "Kaydet"), (ShotTarget.ClipboardAndFile, "Kopyala + kaydet")];

    private readonly IslandContext _ctx;

    public ShotsView(IslandContext ctx)
    {
        _ctx = ctx;
        InitializeComponent();
        Rows.MouseLeftButtonDown += (_, e) => e.Handled = true; // Satıra basıp kaydırmak adayı taşımasın.
        Loaded += (_, _) => Render();
    }

    /// <summary>Klasör penceresi açılıyor; fare adanın dışına çıkınca ada kapanmasın.</summary>
    public event Action? DialogOpened;

    private ShotSettings Shots => _ctx.Settings.Shots;

    private void Render()
    {
        Rows.Children.Clear();
        foreach (var (id, name) in Kinds)
        {
            var hotkey = _ctx.Links.HotkeyText(id);
            var row = new ToolRow(this, name, "", hotkey.Length > 0 ? hotkey : "tuş yok", ToolRow.Idle, false, 200);
            row.View.ToolTip = "Tıkla: şimdi çek";
            row.View.MouseLeftButtonUp += (_, e) =>
            {
                e.Handled = true;
                _ctx.Links.Run(id);
            };
            Rows.Children.Add(row.View);
        }
        Targets.Children.Clear();
        foreach (var (target, name) in TargetNames)
        {
            var chip = new Button { Style = (Style)FindResource("Chip"), Content = name };
            if (Shots.Target == target) chip.SetResourceReference(BackgroundProperty, "IslandSelected");
            chip.Click += (_, _) => Change(() => Shots.Target = target);
            Targets.Children.Add(chip);
        }
        IslandChip.Content = Shots.ShowIsland ? "Ada görüntüde: evet" : "Ada görüntüde: hayır";
        FolderText.ToolTip = FolderText.Text = "Klasör: " + ScreenshotService.Folder(Shots);
        SnippingNote.Visibility = SnippingOwnsPrintScreen() ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>Windows 11'de seçenek hiç değiştirilmediyse açıktır.</summary>
    private static bool SnippingOwnsPrintScreen()
    {
        using var key = Registry.CurrentUser.OpenSubKey(@"Control Panel\Keyboard");
        return key?.GetValue("PrintScreenKeyForSnippingEnabled") is int value ? value != 0 : Environment.OSVersion.Version.Build >= 22621;
    }

    private void Change(Action change)
    {
        change();
        _ctx.Save();
        Render();
    }

    private void OnHotkeys(object sender, RoutedEventArgs e) => _ctx.Links.Run("hotkeys");

    private void OnOpenFolder(object sender, RoutedEventArgs e) => AppLauncher.Open(ScreenshotService.ReadyFolder(Shots));

    private void OnPickFolder(object sender, RoutedEventArgs e)
    {
        DialogOpened?.Invoke();
        var dialog = new OpenFolderDialog { Title = "Ekran görüntüleri nereye kaydedilsin?", InitialDirectory = ScreenshotService.ReadyFolder(Shots) };
        if (dialog.ShowDialog() == true) Change(() => Shots.Folder = dialog.FolderName);
    }

    private void OnIsland(object sender, RoutedEventArgs e) => Change(() => Shots.ShowIsland = !Shots.ShowIsland);

    private void OnWindowsSettings(object sender, RoutedEventArgs e) => AppLauncher.Open("ms-settings:easeofaccess-keyboard");
}
