using System.Collections.Specialized;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using YuzerAda.App.Services;
using YuzerAda.Core.Collections;

namespace YuzerAda.App.Island;

/// <summary>Adaya bırakılan dosyaların geçici listesi; dosyalar yerinde kalır.</summary>
public sealed class ShelfTab(IslandContext ctx) : ListTab
{
    private readonly Dictionary<string, (bool Exists, ImageSource? Icon)> _files = [];
    private (string? Path, Point At) _pressed;

    public override void OnShown() => _ = ScanAsync();

    /// <summary>Erişilemeyen ağ yolu saniyelerce bekletebilir; bu yüzden arka planda bakılır.</summary>
    private async Task ScanAsync()
    {
        foreach (var path in ctx.Settings.Shelf.ToList())
        {
            _files[path] = await Task.Run(() => File.Exists(path) || Directory.Exists(path) ? (true, LoadIcon(path)) : (false, null));
            Invalidate();
        }
    }

    public void Add(IEnumerable<string> paths)
    {
        if (Shelf.Add(ctx.Settings.Shelf, paths)) ctx.Save();
        Invalidate();
        _ = ScanAsync();
    }

    protected override void Build()
    {
        var shelf = ctx.Settings.Shelf;
        Heading.Text = shelf.Count == 0 ? "Raf" : $"Raf ({shelf.Count})";
        Info.Text = shelf.Count == 0 ? "Dosyaları adanın üzerine sürükleyip bırak; buradan istediğin yere geri sürükle. Dosyalar taşınmaz." : "";
        if (shelf.Count == 0) return;

        AddAction("Tümünü kopyala", () => CopyFiles([.. shelf.Where(Exists)]));
        AddAction("Temizle", () =>
        {
            shelf.Clear();
            ctx.Save();
            Invalidate();
        });

        foreach (var path in shelf)
        {
            var known = _files.TryGetValue(path, out var file);
            var exists = !known || file.Exists;
            var content = new DockPanel();
            if (file.Icon is { } icon)
                content.Children.Add(new Image { Source = icon, Width = 18, Height = 18, Margin = new Thickness(0, 0, 8, 0) });
            content.Children.Add(Text(Path.GetFileName(path.TrimEnd('\\')) + (exists ? "" : "  (bulunamadı)"), 12, exists ? 0.95 : 0.5));
            var row = AddRow(content, () => { if (Exists(path)) AppLauncher.Open(path); }, () =>
            {
                shelf.Remove(path);
                ctx.Save();
                Invalidate();
            });
            row.ToolTip = path;
            row.PreviewMouseLeftButtonDown += (_, e) => _pressed = (path, e.GetPosition(this));
            row.MouseMove += (_, e) =>
            {
                var moved = e.GetPosition(this) - _pressed.At;
                if (e.LeftButton != MouseButtonState.Pressed || _pressed.Path != path || !Exists(path) ||
                    (Math.Abs(moved.X) < SystemParameters.MinimumHorizontalDragDistance &&
                     Math.Abs(moved.Y) < SystemParameters.MinimumVerticalDragDistance)) return;
                // Yalnızca kopyalama: raf, dosyanın aslını yerinden oynatmaz.
                DragDrop.DoDragDrop(row, new DataObject(DataFormats.FileDrop, new[] { path }), DragDropEffects.Copy);
            };
        }
    }

    private bool Exists(string path) => _files.TryGetValue(path, out var file) && file.Exists;

    private static void CopyFiles(string[] paths)
    {
        if (paths.Length == 0) return;
        var list = new StringCollection();
        list.AddRange(paths);
        try { Clipboard.SetFileDropList(list); }
        catch (System.Runtime.InteropServices.ExternalException e) { Log.Error("Dosyalar kopyalanamadı", e); }
    }

    private static ImageSource? LoadIcon(string path)
    {
        try
        {
            if (!File.Exists(path)) return null;
            using var icon = System.Drawing.Icon.ExtractAssociatedIcon(path);
            if (icon is null) return null;
            var image = Imaging.CreateBitmapSourceFromHIcon(icon.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            image.Freeze();
            return image;
        }
        catch (Exception)
        {
            return null; // Ağ yollarında ve erişilemeyen dosyalarda simge okunamaz.
        }
    }
}
