using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using YuzerAda.Core.Capture;
using YuzerAda.Core.Layout;

namespace YuzerAda.App.Capture;

/// <summary>Düzenleyicideki görüntü: işaretleri çizer, fareyle yeni işaret koyar, var olanı seçip taşır.</summary>
internal sealed class ShotCanvas : FrameworkElement
{
    private static readonly Brush Shade = ShadeBrush();

    private ShotDocument? _shot;
    private ShotRenderer? _renderer;
    private double _zoom = 1;
    private Dot? _from;
    private Dot _to;
    private List<Dot> _path = [];
    private ShotMark? _selected;

    public ShotTool Tool { get; set; } = ShotTool.Arrow;

    public string Color { get; set; } = "#E53935";

    public double LineWidth { get; set; } = 4;

    public ShotMark? Selected
    {
        get => _selected;
        set
        {
            _selected = value;
            InvalidateVisual();
        }
    }

    /// <summary>Yazı aracıyla bir yere tıklandı; yazıyı pencere sorar.</summary>
    public event Action<Dot>? TextRequested;

    public void Open(ShotDocument shot, ShotRenderer renderer)
    {
        (_shot, _renderer) = (shot, renderer);
        shot.Changed += () =>
        {
            if (_selected is not null && !shot.Marks.Any(m => ReferenceEquals(m, _selected))) _selected = null;
            InvalidateMeasure();
            InvalidateVisual();
        };
    }

    /// <summary>Görüntünün bir pikselinin ekranda kapladığı piksel.</summary>
    public double Zoom
    {
        get => _zoom;
        set
        {
            _zoom = value;
            InvalidateMeasure();
            InvalidateVisual();
        }
    }

    private double Unit => _zoom / VisualTreeHelper.GetDpi(this).DpiScaleX;

    public Point ToView(Dot p) => new((p.X - _shot!.Crop.X) * Unit, (p.Y - _shot.Crop.Y) * Unit);

    private Dot FromView(Point p) => new(p.X / Unit + _shot!.Crop.X, p.Y / Unit + _shot.Crop.Y);

    /// <summary>Sürmekte olan çizimi bırakır.</summary>
    public bool CancelDrawing()
    {
        if (_from is null) return false;
        _from = null;
        ReleaseMouseCapture();
        InvalidateVisual();
        return true;
    }

    protected override Size MeasureOverride(Size available) => _shot is null ? default : new Size(_shot.Crop.Width * Unit, _shot.Crop.Height * Unit);

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        if (_shot is null) return;
        var p = FromView(e.GetPosition(this));
        e.Handled = true;
        if (Tool == ShotTool.Text)
        {
            TextRequested?.Invoke(p);
            return;
        }
        if (Tool == ShotTool.Number)
        {
            _shot.Add(new ShotMark(ShotTool.Number, [p], Color, LineWidth, Number: _shot.NextNumber));
            return;
        }
        if (Tool == ShotTool.Select)
        {
            Selected = _shot.At(p, 5 / Unit);
            if (Selected is null) return;
        }
        (_from, _to, _path) = (p, p, [p]);
        CaptureMouse();
        InvalidateVisual();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (_from is not { } from) return;
        _to = FromView(e.GetPosition(this));
        if (Tool == ShotTool.Pen) _path.Add(_to);
        else if (Tool is not (ShotTool.Select or ShotTool.Crop) && Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)) _to = ShotMath.Constrain(Tool, from, _to);
        InvalidateVisual();
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        if (_from is null) return;
        OnMouseMove(e);
        var (draft, moved) = (Draft(), Moved());
        var area = ShotMath.Between(_from.Value, _to);
        _from = null;
        ReleaseMouseCapture();
        if (Tool == ShotTool.Crop) _shot!.SetCrop(area);
        else if (moved is { } next)
        {
            if (next.Points[0] != _selected!.Points[0])
            {
                var old = _selected;
                _selected = next;
                _shot!.Replace(old, next);
            }
        }
        // Yanlışlıkla tıklama görünmeyen bir işaret bırakmasın.
        else if (draft is not null && (Tool == ShotTool.Pen || area.Width * Unit > 3 || area.Height * Unit > 3)) _shot!.Add(draft);
        InvalidateVisual();
    }

    private ShotMark? Draft() => _from is not { } from || Tool is ShotTool.Select or ShotTool.Crop ? null
        : new ShotMark(Tool, Tool == ShotTool.Pen ? [.. _path] : [from, _to], Color, LineWidth);

    private ShotMark? Moved() => _from is { } from && Tool == ShotTool.Select && _selected is { } mark ? ShotMath.Move(mark, _to.X - from.X, _to.Y - from.Y) : null;

    protected override void OnRender(DrawingContext dc)
    {
        if (_shot is null || _renderer is null) return;
        var crop = _shot.Crop;
        dc.PushClip(new RectangleGeometry(new Rect(0, 0, crop.Width * Unit, crop.Height * Unit)));
        dc.PushTransform(new ScaleTransform(Unit, Unit));
        dc.PushTransform(new TranslateTransform(-crop.X, -crop.Y));
        var moved = Moved();
        _renderer.Draw(dc, moved is null ? _shot.Marks : _shot.Marks.Where(m => !ReferenceEquals(m, _selected)));
        if (moved is not null) _renderer.Draw(dc, moved, isDraft: true);
        if (Draft() is { } draft) _renderer.Draw(dc, draft, isDraft: true);

        var line = 1 / Unit;
        if ((moved ?? _selected) is { } selected)
        {
            var b = ShotMath.Bounds(selected);
            var frame = new Rect(b.X, b.Y, b.Width, b.Height);
            frame.Inflate(selected.Width / 2 + 4 * line, selected.Width / 2 + 4 * line);
            dc.DrawRectangle(null, new Pen(Brushes.White, 2 * line), frame);
            dc.DrawRectangle(null, new Pen(Brushes.Black, line) { DashStyle = DashStyles.Dash }, frame);
        }
        if (Tool == ShotTool.Crop && _from is { } from)
        {
            var (keep, whole) = (ShotMath.Between(from, _to), new Rect(crop.X, crop.Y, crop.Width, crop.Height));
            var kept = new Rect(keep.X, keep.Y, keep.Width, keep.Height);
            dc.DrawGeometry(Shade, null, new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(whole), new RectangleGeometry(kept)));
            dc.DrawRectangle(null, new Pen(Brushes.White, line), kept);
        }
        dc.Pop();
        dc.Pop();
        dc.Pop();
    }

    private static SolidColorBrush ShadeBrush()
    {
        var brush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(0x90, 0, 0, 0));
        brush.Freeze();
        return brush;
    }
}
