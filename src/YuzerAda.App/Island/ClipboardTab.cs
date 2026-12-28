using YuzerAda.App.Services;

namespace YuzerAda.App.Island;

public sealed class ClipboardTab : ListTab
{
    private readonly IslandContext _ctx;
    private string? _copied;

    public ClipboardTab(IslandContext ctx)
    {
        _ctx = ctx;
        ctx.Clipboard.Changed += Invalidate;
    }

    protected override void Build()
    {
        Heading.Text = "Pano";
        var settings = _ctx.Settings.Island;
        if (!settings.ClipboardHistory)
        {
            Info.Text = "Pano geçmişi kapalı.";
            AddAction("Aç", () =>
            {
                settings.ClipboardHistory = true;
                _ctx.Save();
                Invalidate();
            });
            return;
        }

        var items = _ctx.Clipboard.History.Items;
        if (items.Count > 0) AddAction("Temizle", _ctx.Clipboard.Clear);
        Info.Text = items.Count == 0 ? "Kopyaladığın metinler burada durur; tıklayınca yeniden kopyalanır. Diske yazılmaz." : "";
        foreach (var item in items)
        {
            var line = string.Join(' ', item[..Math.Min(item.Length, 300)].Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
            var row = AddRow(Text(item == _copied ? "✓ " + line : line, 12, 0.95), () =>
            {
                _copied = item;
                ClipboardService.TryCopy(item);
                Invalidate();
            }, () => _ctx.Clipboard.Remove(item));
            row.ToolTip = item.Length > 500 ? item[..500] + "…" : item;
        }
    }
}
