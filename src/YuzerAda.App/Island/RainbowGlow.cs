using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;

namespace YuzerAda.App.Island;

/// <summary>
/// Haber gelince adanın çevresinde parlayıp sönen gökkuşağı: ince renkli çizgi ve arkasında yumuşak ışık.
/// Yalnızca parlarken çizilir; söndüğünde görsel ağaçta yer tutmaz.
/// </summary>
public sealed class RainbowGlow : Grid
{
    private const double RingWidth = 2;
    private const double HaloReach = 5;
    private const double Slope = 0.35;
    private static readonly string[] Colors = ["#FF5F6D", "#FF9F43", "#FFE066", "#4CD98B", "#3EC6FF", "#6C7BFF", "#C86BFF", "#FF5FA2", "#FF5F6D"];

    private readonly Border _ring = new() { Margin = new Thickness(-RingWidth), BorderThickness = new Thickness(RingWidth) };
    private readonly Border _halo = new() { Margin = new Thickness(-HaloReach), BorderThickness = new Thickness(HaloReach * 2) };
    private readonly TranslateTransform _flow = new();
    private int _turn;

    public RainbowGlow()
    {
        IsHitTestVisible = false;
        Opacity = 0;
        Visibility = Visibility.Collapsed;
        var brush = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, Slope), SpreadMethod = GradientSpreadMethod.Repeat, RelativeTransform = _flow };
        for (var i = 0; i < Colors.Length; i++)
            brush.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString(Colors[i]), i / (Colors.Length - 1.0)));
        _ring.BorderBrush = _halo.BorderBrush = brush;
        Children.Add(_halo);
        Children.Add(_ring);
    }

    public void SetCorners(double radius)
    {
        _ring.CornerRadius = new CornerRadius(radius + RingWidth);
        _halo.CornerRadius = new CornerRadius(radius + HaloReach);
    }

    /// <summary>Parlarken yeni haber gelirse sıçramadan yeniden parlar.</summary>
    public void Play()
    {
        var turn = ++_turn;
        Visibility = Visibility.Visible;
        _halo.Effect ??= new BlurEffect { Radius = 20, RenderingBias = RenderingBias.Performance };

        var light = new DoubleAnimationUsingKeyFrames();
        foreach (var (at, value) in new[] { (0.35, 1.0), (1.1, 0.45), (1.75, 1.0), (3.2, 0.0) })
            light.KeyFrames.Add(new EasingDoubleKeyFrame(value, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(at)), new SineEase { EasingMode = EasingMode.EaseInOut }));
        light.Completed += (_, _) =>
        {
            if (turn != _turn) return;
            Visibility = Visibility.Collapsed;
            _halo.Effect = null;
            _flow.BeginAnimation(TranslateTransform.XProperty, null);
        };
        BeginAnimation(OpacityProperty, light);

        if (!SystemParameters.ClientAreaAnimation) return; // Windows'ta hareket kapalıysa renkler akmaz, yalnızca parlayıp söner.
        // Bu kadar kayınca renkler başa döner; akış dikişsiz sürer.
        const double Period = 1 + Slope * Slope;
        _flow.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(0, Period, TimeSpan.FromSeconds(2)) { RepeatBehavior = RepeatBehavior.Forever });
    }
}
