namespace YuzerAda.Core.Motion;

/// <summary>
/// iOS'taki gibi iki değerle anlatılan yay: sönüm (1: hiç aşmaz, altı: biraz aşıp döner) ve tepki süresi (saniye).
/// Hedef yolda değişince bulunduğu yerden, kendi hızıyla sürer; sıçrama ve ani duruş olmaz.
/// </summary>
/// <param name="value">Başlangıç değeri.</param>
/// <param name="precision">Hedefe bu kadar yaklaşıp yavaşlayınca durur.</param>
public sealed class Spring(double value, double precision)
{
    private double _damping = 1;
    private double _omega = 2 * Math.PI / 0.3;

    public double Value { get; private set; } = value;
    public double Velocity { get; private set; }
    public double Target { get; private set; } = value;

    public bool IsSettled => Value == Target && Velocity == 0;

    public void To(double target, double damping, double response)
    {
        Target = target;
        _damping = Math.Clamp(damping, 0.1, 1);
        _omega = 2 * Math.PI / Math.Max(response, 0.05);
    }

    /// <summary>Beklemeden yerine koyar.</summary>
    public void Snap(double value) => (Value, Target, Velocity) = (value, value, 0);

    /// <summary>Hedefi değiştirmeden iter: şişip yerine döner.</summary>
    public void Kick(double velocity, double damping, double response)
    {
        To(Target, damping, response);
        Velocity += velocity;
    }

    /// <summary>Denklemin kesin çözümüdür; kare atlansa da sonuç değişmez.</summary>
    /// <returns>Hareket sürüyorsa true.</returns>
    public bool Step(double seconds)
    {
        if (IsSettled) return false;
        var away = Value - Target;
        var fade = Math.Exp(-_damping * _omega * seconds);
        if (_damping < 1)
        {
            var swing = _omega * Math.Sqrt(1 - _damping * _damping);
            var b = (Velocity + _damping * _omega * away) / swing;
            var (sin, cos) = Math.SinCos(swing * seconds);
            Value = Target + fade * (away * cos + b * sin);
            Velocity = fade * ((b * swing - _damping * _omega * away) * cos - (away * swing + _damping * _omega * b) * sin);
        }
        else
        {
            var b = Velocity + _omega * away;
            Value = Target + fade * (away + b * seconds);
            Velocity = fade * (Velocity - _omega * b * seconds);
        }
        if (Math.Abs(Value - Target) < precision && Math.Abs(Velocity) < precision * 20) Snap(Target);
        return !IsSettled;
    }
}
