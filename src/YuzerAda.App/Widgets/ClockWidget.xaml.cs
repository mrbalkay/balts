using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using YuzerAda.Core.Display;

namespace YuzerAda.App.Widgets;

public partial class ClockWidget : UserControl
{
    private DateOnly _shown;

    public ClockWidget()
    {
        InitializeComponent();
        foreach (var name in (string[])["Pt", "Sa", "Ça", "Pe", "Cu", "Ct", "Pz"])
            Header.Children.Add(Cell(name, "MutedBrush", 11));

        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        timer.Tick += (_, _) => Refresh();
        Loaded += (_, _) => timer.Start();
        Unloaded += (_, _) => timer.Stop();
        Refresh();
    }

    private void Refresh()
    {
        var now = DateTime.Now;
        Time.Text = now.ToString("HH:mm", Format.Turkish);
        var today = DateOnly.FromDateTime(now);
        if (today == _shown) return;
        _shown = today;
        Date.Text = now.ToString("d MMMM yyyy dddd", Format.Turkish);

        Days.Children.Clear();
        foreach (var day in MonthGrid.For(today))
        {
            var isToday = day == today.Day;
            var cell = new Border { Width = 24, Height = 24, CornerRadius = new CornerRadius(12) };
            if (isToday) cell.SetResourceReference(Border.BackgroundProperty, "AccentBrush");
            cell.Child = Cell(day?.ToString() ?? "", isToday ? "OnAccentBrush" : "TextBrush", 12);
            Days.Children.Add(cell);
        }
    }

    private static TextBlock Cell(string text, string brush, double size)
    {
        var block = new TextBlock
        {
            Text = text,
            FontSize = size,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        block.SetResourceReference(TextBlock.ForegroundProperty, brush);
        return block;
    }
}
