using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using YuzerAda.Core.Display;

namespace YuzerAda.App.Widgets;

public partial class ClockWidget : UserControl
{
    private DateOnly _shown;
    private int _monthOffset;

    public ClockWidget()
    {
        InitializeComponent();
        foreach (var name in (string[])["Pt", "Sa", "Ça", "Pe", "Cu", "Ct", "Pz"])
            Header.Children.Add(Cell(name, "MutedBrush", 11));

        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        timer.Tick += (_, _) => Refresh();
        Loaded += (_, _) => timer.Start();
        Unloaded += (_, _) => timer.Stop();
        MouseWheel += (_, e) => ShowMonth(_monthOffset - Math.Sign(e.Delta));
        Refresh();
    }

    private void Refresh()
    {
        var now = DateTime.Now;
        Time.Text = now.ToString("HH:mm", Format.Turkish);
        Seconds.Text = now.ToString("ss");
        var today = DateOnly.FromDateTime(now);
        if (today == _shown) return;
        _shown = today;
        Date.Text = now.ToString("d MMMM yyyy dddd", Format.Turkish);
        ShowMonth(0);
    }

    private void ShowMonth(int offset)
    {
        _monthOffset = Math.Clamp(offset, -1200, 1200);
        var month = _shown.AddMonths(_monthOffset);
        // Ay değişince takvim kısa bir geçişle belirir.
        if (IsLoaded) Days.BeginAnimation(OpacityProperty, new DoubleAnimation(0.25, 1, TimeSpan.FromMilliseconds(180)));
        MonthTitle.Content = month.ToString("MMMM yyyy", Format.Turkish);

        Days.Children.Clear();
        var index = 0;
        foreach (var day in MonthGrid.For(month))
        {
            var isWeekend = index++ % 7 >= 5;
            var isToday = _monthOffset == 0 && day == _shown.Day;
            var cell = new Border { Width = 24, Height = 24, CornerRadius = new CornerRadius(12) };
            if (isToday) cell.SetResourceReference(Border.BackgroundProperty, "ClockBrush");
            cell.Child = Cell(day?.ToString() ?? "", isToday ? "OnAccentBrush" : isWeekend ? "MutedBrush" : "TextBrush", 12);
            if (isToday) ((TextBlock)cell.Child).FontWeight = FontWeights.SemiBold;
            Days.Children.Add(cell);
        }
    }

    private void OnPrevious(object sender, RoutedEventArgs e) => ShowMonth(_monthOffset - 1);
    private void OnNext(object sender, RoutedEventArgs e) => ShowMonth(_monthOffset + 1);
    private void OnToday(object sender, RoutedEventArgs e) => ShowMonth(0);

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
