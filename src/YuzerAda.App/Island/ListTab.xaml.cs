using System.Windows;
using System.Windows.Controls;

namespace YuzerAda.App.Island;

/// <summary>Başlık, düğmeler ve tıklanabilir satırlardan oluşan sekmelerin ortak görünümü.</summary>
public partial class ListTab : UserControl, IIslandTab
{
    private bool _dirty = true;

    protected ListTab()
    {
        InitializeComponent();
        // Satıra basıp kaydırmak satırın işidir (raftan dosya çıkarmak gibi); adayı taşımasın.
        Rows.MouseLeftButtonDown += (_, e) => e.Handled = true;
    }

    /// <summary>İçerik yalnızca değişince ve sekme görünürken yeniden kurulur.</summary>
    public void Invalidate() => _dirty = true;

    /// <summary>Sekme her açıldığında çalışır.</summary>
    public virtual void OnShown() { }

    public virtual void Refresh()
    {
        if (!_dirty) return;
        _dirty = false;
        Rows.Items.Clear();
        Actions.Children.Clear();
        Build();
        Info.Visibility = Info.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    protected virtual void Build() { }

    protected void AddAction(string text, Action action)
    {
        var button = new Button { Style = (Style)FindResource("PillButton"), Content = text, Padding = new Thickness(10, 0, 10, 0) };
        button.Click += (_, _) => action();
        Actions.Children.Add(button);
    }

    protected Border AddRow(UIElement content, Action click, Action remove)
    {
        var close = new Button { Style = (Style)FindResource("GhostButton"), Content = "\uE711", FontSize = 10, ToolTip = "Kaldır" };
        close.Click += (_, _) => remove();
        DockPanel.SetDock(close, Dock.Right);
        var row = new Border { Style = (Style)FindResource("Row"), Child = new DockPanel { Children = { close, content } } };
        row.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            click();
        };
        Rows.Items.Add(row);
        return row;
    }

    protected static TextBlock Text(string text, double size, double opacity, bool bold = false) => new()
    {
        Text = text,
        FontSize = size,
        Opacity = opacity,
        FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
        TextTrimming = TextTrimming.CharacterEllipsis,
        VerticalAlignment = VerticalAlignment.Center,
    };
}
