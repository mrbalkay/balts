namespace YuzerAda.Core.Motion;

/// <summary>Sürüklemenin son anları; bırakma hızı buradan bulunur. Zamanlar milisaniyedir ve olayın olduğu andır, işlendiği an değil.</summary>
public sealed class PointerTrail
{
    /// <summary>Fare bu kadar durduysa bırakılınca savrulmaz.</summary>
    public const double RestMs = 60;
    private const double WindowMs = 50; // Uzun ortalama, son andaki yön değişimini gizler.

    private const double GapMs = 120; // Meşgul bilgisayarda hareketler tek olayda birleşir; araları bu kadar açılabilir.

    private readonly List<(double X, double Y, double At)> _points = [];

    public void Clear() => _points.Clear();

    public void Add(double x, double y, double at)
    {
        if (_points.Count > 0 && _points[^1].X == x && _points[^1].Y == y) return; // Fare yerinde; durduğu an değişmesin.
        // Pencerenin hemen dışındaki son nokta kalır; yoksa seyrek gelen olaylarda hız hiç bulunamaz.
        while (_points.Count > 1 && at - _points[1].At > WindowMs) _points.RemoveAt(0);
        if (_points.Count > 0 && at - _points[^1].At > GapMs) _points.Clear();
        _points.Add((x, y, at));
    }

    /// <summary>Saniyedeki hız.</summary>
    public (double X, double Y) Velocity(double now)
    {
        if (_points.Count < 2 || now - _points[^1].At > RestMs) return (0, 0);
        var (first, last) = (_points[0], _points[^1]);
        var seconds = Math.Max(last.At - first.At, 8) / 1000;
        return ((last.X - first.X) / seconds, (last.Y - first.Y) / seconds);
    }
}

public static class Momentum
{
    private const double ThrowSpeed = 500;
    private const double Rate = 0.99; // Kaydırmanınkinden (0,998) çabuk durur; ada elden uzağa kaçmasın.

    /// <summary>Bırakılan şeyin, kaydırma gibi yavaşlayarak alacağı yol.</summary>
    public static double Travel(double velocity) => velocity / 1000 * Rate / (1 - Rate);

    /// <summary>Yavaş bırakılan, bırakıldığı yerde kalır.</summary>
    public static bool IsThrow(double x, double y) => Math.Sqrt(x * x + y * y) >= ThrowSpeed;
}
