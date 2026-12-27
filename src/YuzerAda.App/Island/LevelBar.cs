using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace YuzerAda.App.Island;

/// <summary>Tıklanıp sürüklenebilen ince çubuk; ses ve şarkı konumu için. Değer 0..1 arasıdır.</summary>
public sealed class LevelBar : FrameworkElement
{
    private const double Thickness = 5;
    private static readonly Brush Track = new SolidColorBrush(Color.FromArgb(0x40, 255, 255, 255));

    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(nameof(Value), typeof(double),
        typeof(LevelBar), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    static LevelBar() => Track.Freeze();

    public LevelBar()
    {
        Height = 18;
        Cursor = Cursors.Hand;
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
        dc.DrawRoundedRectangle(Track, null, new Rect(0, y, ActualWidth, Thickness), Thickness / 2, Thickness / 2);
        if (Value > 0)
            dc.DrawRoundedRectangle(Brushes.White, null, new Rect(0, y, ActualWidth * Value, Thickness), Thickness / 2, Thickness / 2);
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
