using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using YuzerAda.App.Services;
using YuzerAda.Core.Settings;

namespace YuzerAda.App.Island;

/// <summary>Kullanıcının eklediği uygulama, dosya ve klasör kısayolları.</summary>
public sealed class AppsTab : ListTab
{
    private readonly IslandContext _ctx;
    private readonly Dictionary<string, ImageSource?> _icons = [];
    private AppPickerWindow? _picker;
    private bool _editing;

    public AppsTab(IslandContext ctx)
    {
        _ctx = ctx;
        Rows.ItemsPanel = new ItemsPanelTemplate(new FrameworkElementFactory(typeof(WrapPanel)));
    }

    public override void OnShown()
    {
        _editing = false;
        Invalidate();
        _ = LoadIconsAsync();
    }

    public void Add(IEnumerable<string> paths)
    {
        foreach (var path in paths) Add("", path);
    }

    private void Add(string name, string target)
    {
        if (!AppShortcut.Add(_ctx.Settings.Apps, name, target)) return;
        _ctx.Save();
        Invalidate();
        _ = LoadIconsAsync();
    }

    protected override void Build()
    {
        var apps = _ctx.Settings.Apps;
        Heading.Text = "Uygulamalar";
        AddAction("+ Ekle", Pick);
        if (apps.Count > 0)
        {
            AddAction(_editing ? "Bitti" : "Düzenle", () =>
            {
                _editing = !_editing;
                Invalidate();
            });
        }
        Info.Text = apps.Count == 0 ? "“+ Ekle” ile uygulama seç veya masaüstündeki bir kısayolu buraya sürükle."
            : _editing ? "Kaldırmak istediğin kısayola tıkla." : "";
        foreach (var app in apps) Rows.Items.Add(Tile(app));
    }

    private Border Tile(AppShortcut app)
    {
        var icon = _icons.GetValueOrDefault(app.Target);
        UIElement picture = icon is null
            ? new TextBlock { Text = "\uE737", Style = (Style)FindResource("Icon"), FontSize = 26, HorizontalAlignment = HorizontalAlignment.Center }
            : new Image { Source = icon };
        var top = new Grid { Width = 32, Height = 32, Children = { picture } };
        if (_editing)
        {
            top.Children.Add(new Border
            {
                Width = 16, Height = 16, CornerRadius = new CornerRadius(8), Background = Brushes.Firebrick,
                HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, -5, -7, 0),
                Child = new TextBlock { Text = "×", FontSize = 12, Foreground = Brushes.White, Margin = new Thickness(0, -2, 0, 0), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
            });
        }
        var name = Text(app.Name, 10.5, 0.9);
        (name.HorizontalAlignment, name.Margin) = (HorizontalAlignment.Center, new Thickness(0, 4, 0, 0));
        var tile = new Border
        {
            Style = (Style)FindResource("Row"), Width = 59, Padding = new Thickness(3, 7, 3, 5), ToolTip = app.Name,
            Child = new StackPanel { Children = { top, name } },
        };
        tile.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            if (_editing) Remove(app);
            else Launch(app);
        };
        return tile;
    }

    private void Launch(AppShortcut app)
    {
        if (ShellApps.IsFile(app.Target)) AppLauncher.Open(app.Target);
        else AppLauncher.OpenApp(app.Target);
    }

    private void Remove(AppShortcut app)
    {
        _ctx.Settings.Apps.Remove(app);
        if (_ctx.Settings.Apps.Count == 0) _editing = false;
        _ctx.Save();
        Invalidate();
    }

    private void Pick()
    {
        if (_picker is not null)
        {
            _picker.Activate();
            return;
        }
        _picker = new AppPickerWindow(app => Add(app.Name, app.Target), path => Add("", path));
        _picker.Closed += (_, _) => _picker = null;
        _picker.Show();
        _picker.Activate();
    }

    private async Task LoadIconsAsync()
    {
        foreach (var target in _ctx.Settings.Apps.Select(a => a.Target).ToList())
        {
            if (_icons.GetValueOrDefault(target) is not null) continue;
            _icons[target] = await ShellApps.LoadIconAsync(target);
            Invalidate();
        }
    }
}
