using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using YuzerAda.App.Interop;
using YuzerAda.App.Widgets;
using YuzerAda.Core.Settings;

namespace YuzerAda.App.Island;

/// <summary>Masaüstünde olmayan widget'lar burada açılır; dışarı sürüklenince masaüstüne çıkar.</summary>
public partial class WidgetsTab : UserControl, IIslandTab, ITypingTab, ISizedTab
{
    private const double MinHeightNeeded = 372;
    private const double HeaderHeight = 72;

    private readonly WidgetManager _widgets;
    private readonly Func<bool> _isPointerOverIsland;
    private WidgetKind? _selected;
    private UserControl? _content;
    private Border? _card;
    private (WidgetKind Kind, Point At)? _pressed;
    private bool _dragging;
    private HashSet<WidgetKind>? _inside;

    public WidgetsTab(WidgetManager widgets, Func<bool> isPointerOverIsland)
    {
        (_widgets, _isPointerOverIsland) = (widgets, isPointerOverIsland);
        InitializeComponent();
        widgets.Changed += Rebuild;
        Card.PreviewMouseLeftButtonDown += (_, _) =>
        {
            if (_selected is WidgetKind.Notes or WidgetKind.Todo or WidgetKind.Weather or WidgetKind.World) TypingRequested?.Invoke();
        };
        // Yazı kutusu ve düğmeler olayı kendileri işler; buraya yalnızca boş yere basış gelir.
        Card.MouseLeftButtonDown += (_, e) => { if (_selected is { } kind) Press(kind, e); };
        Rebuild();
    }

    /// <summary>Yazı yazılabilen bir widget'a tıklandı; ada klavyeyi almalı.</summary>
    public event Action? TypingRequested;

    public event Action? TypingEnded { add { } remove { } }

    // Widget değişince ada zaten yenilenir; ayrıca haber vermeye gerek yoktur.
    public event Action? IslandHeightChanged { add { } remove { } }

    public double IslandHeight => Math.Max(MinHeightNeeded, (_content?.Height ?? 0) + HeaderHeight);

    public void Refresh() { }

    /// <summary>Widget'ı burada açar; masaüstündeyse bir şey yapmaz.</summary>
    public void Show(WidgetKind kind)
    {
        if (_widgets.IsOnDesktop(kind) || _selected == kind) return;
        _content = null;
        _selected = kind;
        Rebuild();
    }

    private void Rebuild()
    {
        var kinds = WidgetManager.Names;
        // Adaya yeni bırakılan widget, öncekinin yerine açılır.
        var inside = kinds.Select(k => k.Kind).Where(k => !_widgets.IsOnDesktop(k)).ToHashSet();
        if (_inside is not null && inside.Except(_inside).ToList() is [var came] && came != _selected) (_selected, _content) = (came, null);
        _inside = inside;
        if (_selected is { } s && _widgets.IsOnDesktop(s)) _selected = null;
        if (_selected is null)
        {
            _content = null;
            foreach (var (kind, _) in kinds)
            {
                if (_widgets.IsOnDesktop(kind)) continue;
                _selected = kind;
                break;
            }
        }
        if (_content is null) _card = null;
        if (_selected is { } selected && _content is null)
        {
            _content = _widgets.CreateContent(selected);
            _card = WidgetCard.Wrap(_content, 1);
        }
        Card.Child = _card;
        Card.Visibility = _content is null ? Visibility.Collapsed : Visibility.Visible;

        Chips.Children.Clear();
        foreach (var (kind, name) in kinds) Chips.Children.Add(Chip(kind, name));
        Hint.Text = _selected is null ? "Hepsi masaüstünde. Birine tıkla, adaya gelsin." : "Masaüstüne koymak için adanın dışına sürükle.";
    }

    private Border Chip(WidgetKind kind, string name)
    {
        var outside = _widgets.IsOnDesktop(kind);
        var chip = new Border
        {
            Height = 30, CornerRadius = new CornerRadius(10), Padding = new Thickness(10, 0, 6, 0), Margin = new Thickness(0, 0, 0, 3),
            Cursor = Cursors.Hand,
            ToolTip = outside ? "Masaüstünde. Tıkla, adaya gelsin." : "Tıkla: burada aç. Dışarı sürükle: masaüstüne koy.",
            Child = new TextBlock
            {
                Text = outside ? name + " ↗" : name, FontSize = 12, Opacity = outside ? 0.55 : 1,
                VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis,
            },
        };
        chip.SetResourceReference(Border.BackgroundProperty, kind == _selected ? "IslandSelected" : "IslandFill");
        chip.MouseLeftButtonDown += (_, e) => Press(kind, e);
        return chip;
    }

    private void Press(WidgetKind kind, MouseButtonEventArgs e)
    {
        e.Handled = true;
        _pressed = (kind, e.GetPosition(this));
        _dragging = false;
        CaptureMouse();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (_pressed is not { } p || !IsMouseCaptured || _widgets.IsOnDesktop(p.Kind)) return;
        var moved = e.GetPosition(this) - p.At;
        if (!_dragging && Math.Abs(moved.X) < SystemParameters.MinimumHorizontalDragDistance &&
            Math.Abs(moved.Y) < SystemParameters.MinimumVerticalDragDistance) return;
        _dragging = true;
        Cursor = Cursors.SizeAll;
        if (_isPointerOverIsland() || !NativeMethods.GetCursorPos(out var at)) return;
        Finish();
        // Fare hâlâ basılı: pencere açılıp sürüklemeyi devralır.
        Dispatcher.BeginInvoke(() => _widgets.MoveToDesktop(p.Kind, at.X, at.Y));
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        if (_pressed is not { } p) return;
        var clicked = !_dragging;
        Finish();
        if (!clicked) return;
        if (_selected != p.Kind) _content = null;
        _selected = p.Kind;
        if (_widgets.IsOnDesktop(p.Kind)) _widgets.SetVisible(p.Kind, false);
        else Rebuild();
    }

    protected override void OnLostMouseCapture(MouseEventArgs e) => Finish();

    private void Finish()
    {
        _pressed = null;
        _dragging = false;
        Cursor = null;
        if (IsMouseCaptured) ReleaseMouseCapture();
    }
}
