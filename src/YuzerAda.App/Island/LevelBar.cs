using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace YuzerAda.App.Island;

/// <summary>Tıklanıp sürüklenebilen ince çubuk; ses ve şarkı konumu için. Değer 0..1 arasıdır.</summary>
public sealed class LevelBar : FrameworkElement
{
    private const double Thickness = 5;

    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(nameof(Value), typeof(double),
        typeof(LevelBar), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    private static readonly DependencyProperty TrackProperty = Brush("Track");
    private static readonly DependencyProperty FillProperty = Brush("Fill");

    private static DependencyProperty Brush(string name) => DependencyProperty.Register(name, typeof(Brush), typeof(LevelBar),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public LevelBar()
    {
        Height = 18;
        Cursor = Cursors.Hand;
        SetResourceReference(TrackProperty, "IslandTrack");
        SetResourceReference(FillProperty, "IslandText");
    }

    public double Value
    {
        get => (double)GetValue(ValueProperty);
        set => SetValue(ValueProperty, Math.Clamp(value, 0, 1));
    }

    /// <summary>Fare bırakılınca çalışır.</summary>
    public event Action<double>? Chosen;

    public bool IsDragging => IsMouseCaptured;

    protected override void OnRender(DrawingContext dc)
    {
        // Saydam zemin, ince çubuğun çevresini de tıklanabilir yapar.
        dc.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize));
        var y = (ActualHeight - Thickness) / 2;
        dc.DrawRoundedRectangle((Brush)GetValue(TrackProperty), null, new Rect(0, y, ActualWidth, Thickness), Thickness / 2, Thickness / 2);
        if (Value > 0)
            dc.DrawRoundedRectangle((Brush)GetValue(FillProperty), null, new Rect(0, y, ActualWidth * Value, Thickness), Thickness / 2, Thickness / 2);
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        CaptureMouse();
        Follow(e);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (IsMouseCaptured) Follow(e);
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        if (!IsMouseCaptured) return;
        ReleaseMouseCapture();
        Chosen?.Invoke(Value);
    }

    private void Follow(MouseEventArgs e)
    {
        if (ActualWidth > 0) Value = e.GetPosition(this).X / ActualWidth;
        e.Handled = true;
    }
}
