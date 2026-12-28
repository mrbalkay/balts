using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace YuzerAda.App.Widgets;

/// <summary>Yuvarlak uçlu oran çubuğu. Değer değişince kısa bir geçişle yeni yerine kayar.</summary>
public sealed class Meter : FrameworkElement
{
    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
        nameof(Value), typeof(double), typeof(Meter), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty FillProperty = DependencyProperty.Register(
        nameof(Fill), typeof(Brush), typeof(Meter), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty TrackProperty = DependencyProperty.Register(
        nameof(Track), typeof(Brush), typeof(Meter), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    // Dolan ucu biraz parlatır; çubuk düz bir şerit gibi durmaz.
    private static readonly Brush Shine = Frozen(new LinearGradientBrush(Color.FromArgb(0, 255, 255, 255), Color.FromArgb(0x66, 255, 255, 255), 0));
    private static readonly Duration Glide = TimeSpan.FromMilliseconds(350);

    public double Value { get => (double)GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    public Brush? Fill { get => (Brush?)GetValue(FillProperty); set => SetValue(FillProperty, value); }
    public Brush? Track { get => (Brush?)GetValue(TrackProperty); set => SetValue(TrackProperty, value); }

    public void GlideTo(double value)
    {
        value = Math.Clamp(value, 0, 1);
        if (!IsVisible)
        {
            BeginAnimation(ValueProperty, null);
            Value = value;
            return;
        }
        BeginAnimation(ValueProperty, new DoubleAnimation(value, Glide) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
    }

    protected override void OnRender(DrawingContext dc)
    {
        var (w, h) = (ActualWidth, ActualHeight);
        if (w <= 0 || h <= 0) return;
        var r = h / 2;
        dc.DrawRoundedRectangle(Track, null, new Rect(0, 0, w, h), r, r);
        if (Value <= 0 || Fill is null) return;
        var filled = new Rect(0, 0, Math.Max(h, w * Math.Min(Value, 1)), h);
        dc.DrawRoundedRectangle(Fill, null, filled, r, r);
        dc.DrawRoundedRectangle(Shine, null, filled, r, r);
    }

    internal static T Frozen<T>(T freezable) where T : Freezable
    {
        freezable.Freeze();
        return freezable;
    }
}

/// <summary>
/// Küçük çizgi grafik. Alan kipinde (işlemci geçmişi) soldan sağa akar ve altı hafifçe dolar;
/// nokta kipinde (saatlik sıcaklık) her değer kendi sütununun ortasına nokta olarak konur.
/// </summary>
public sealed class Sparkline : FrameworkElement
{
    public static readonly DependencyProperty StrokeProperty = DependencyProperty.Register(
        nameof(Stroke), typeof(Brush), typeof(Sparkline), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    private const int Capacity = 40;
    private readonly List<double> _values = [];

    public Brush? Stroke { get => (Brush?)GetValue(StrokeProperty); set => SetValue(StrokeProperty, value); }

    /// <summary>Nokta kipi: değerler en küçük ile en büyük arasına yayılır.</summary>
    public bool Points { get; set; }

    public void Push(double value)
    {
        if (_values.Count == Capacity) _values.RemoveAt(0);
        _values.Add(Math.Clamp(value, 0, 1));
        InvalidateVisual();
    }

    public void Set(IEnumerable<double> values)
    {
        _values.Clear();
        _values.AddRange(values);
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        var (w, h) = (ActualWidth, ActualHeight);
        if (Stroke is null || w <= 0 || h <= 0 || _values.Count < 2) return;
        var pen = Meter.Frozen(new Pen(Stroke, 1.5) { LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round });

        Point[] points;
        if (Points)
        {
            var (min, max) = (_values.Min(), _values.Max());
            var span = Math.Max(max - min, 1e-6);
            points = [.. _values.Select((v, i) => new Point((i + 0.5) * w / _values.Count, 3 + (h - 6) * (1 - (v - min) / span)))];
        }
        else
        {
            // Son değer hep sağ kenardadır; geçmiş doldukça grafik sola doğru uzar.
            var step = w / (Capacity - 1);
            var first = w - step * (_values.Count - 1);
            points = [.. _values.Select((v, i) => new Point(first + i * step, 1 + (h - 2) * (1 - v)))];
        }

        var line = new StreamGeometry();
        using (var g = line.Open())
        {
            g.BeginFigure(points[0], false, false);
            g.PolyLineTo(points[1..], true, true);
        }
        line.Freeze();

        if (Points)
        {
            dc.DrawGeometry(null, pen, line);
            foreach (var p in points) dc.DrawEllipse(Stroke, null, p, 2.5, 2.5);
            return;
        }

        var area = new StreamGeometry();
        using (var g = area.Open())
        {
            g.BeginFigure(new Point(points[0].X, h), true, true);
            g.PolyLineTo(points, false, false);
            g.LineTo(new Point(points[^1].X, h), false, false);
        }
        area.Freeze();
        dc.PushOpacity(0.2);
        dc.DrawGeometry(Stroke, null, area);
        dc.Pop();
        dc.DrawGeometry(null, pen, line);
        dc.DrawEllipse(Stroke, null, points[^1], 2.5, 2.5);
    }
}

/// <summary>Günlük en düşük–en yüksek sıcaklığı, haftanın aralığı içindeki yeriyle gösterir.</summary>
public sealed class RangeBar : FrameworkElement
{
    private static readonly Brush ColdToWarm = Meter.Frozen(new LinearGradientBrush(Color.FromRgb(0x5B, 0xB0, 0xFF), Color.FromRgb(0xFF, 0xB8, 0x4D), 0));

    public static readonly DependencyProperty TrackProperty = DependencyProperty.Register(
        nameof(Track), typeof(Brush), typeof(RangeBar), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public Brush? Track { get => (Brush?)GetValue(TrackProperty); set => SetValue(TrackProperty, value); }

    /// <summary>0..1 arası; haftanın en soğuğu 0, en sıcağı 1.</summary>
    public double From { get; init; }
    public double To { get; init; }

    protected override void OnRender(DrawingContext dc)
    {
        var (w, h) = (ActualWidth, ActualHeight);
        if (w <= 0 || h <= 0) return;
        var r = h / 2;
        var whole = new Rect(0, 0, w, h);
        dc.DrawRoundedRectangle(Track, null, whole, r, r);
        var left = w * Math.Clamp(From, 0, 1);
        var right = Math.Max(left + h, w * Math.Clamp(To, 0, 1));
        // Renk bütün şeride göre belirlenir: soğuk gün mavi, sıcak gün turuncu kalır.
        dc.PushClip(Meter.Frozen(new RectangleGeometry(new Rect(left, 0, Math.Min(right, w) - left, h), r, r)));
        dc.DrawRectangle(ColdToWarm, null, whole);
        dc.Pop();
    }
}
