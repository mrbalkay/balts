namespace YuzerAda.Core.Island;

public enum PomodoroPhase { Off, Work, Break }

/// <summary>
/// Çalışma ve molayı, durdurulana kadar art arda başlatır. Süreyi geri sayım tutar;
/// burası yalnızca hangi evrede olunduğunu ve sıradakinin ne olduğunu bilir.
/// </summary>
public sealed class Pomodoro(CountdownTimer timer)
{
    private TimeSpan _work;
    private TimeSpan _rest;

    public PomodoroPhase Phase { get; private set; }

    /// <summary>Kaçıncı çalışma turu; mola, bittiği turun numarasını taşır.</summary>
    public int Round { get; private set; }

    public void Start(TimeSpan work, TimeSpan rest)
    {
        (_work, _rest) = (work, rest);
        (Phase, Round) = (PomodoroPhase.Work, 1);
        timer.Start(work);
    }

    /// <summary>Bir çalışma turu sonuna kadar sürdü; atlanan ve durdurulan turlar sayılmaz.</summary>
    public event Action<TimeSpan>? WorkFinished;

    /// <summary>Geri sayım dolunca çağrılır. Döngü açıksa sıradaki evreyi başlatır ve true döner.</summary>
    public bool Advance()
    {
        if (Phase == PomodoroPhase.Work) WorkFinished?.Invoke(_work);
        return Next();
    }

    private bool Next()
    {
        if (Phase == PomodoroPhase.Off) return false;
        if (Phase == PomodoroPhase.Work)
        {
            Phase = PomodoroPhase.Break;
            timer.Start(_rest);
        }
        else
        {
            (Phase, Round) = (PomodoroPhase.Work, Round + 1);
            timer.Start(_work);
        }
        return true;
    }

    /// <summary>Kalan süreyi beklemeden sıradaki evreye geçer.</summary>
    public void Skip() => Next();

    public void Stop()
    {
        Phase = PomodoroPhase.Off;
        timer.Cancel();
    }

    /// <summary>Evre değişince adada görünen kısa yazı.</summary>
    public static string Announce(PomodoroPhase phase, int round, TimeSpan duration)
    {
        var minutes = Math.Round(duration.TotalMinutes);
        return phase == PomodoroPhase.Break ? $"Mola · {minutes:0} dk" : $"{round}. tur · {minutes:0} dk çalışma";
    }
}
