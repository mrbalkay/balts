namespace YuzerAda.Core.Layout;

public readonly record struct Box(double X, double Y, double Width, double Height)
{
    public double Right => X + Width;
    public double Bottom => Y + Height;
    public double CenterX => X + Width / 2;
    public double CenterY => Y + Height / 2;

    /// <summary>Kenar kenara değmek örtüşme sayılmaz.</summary>
    public bool Overlaps(Box other) => X < other.Right && other.X < Right && Y < other.Bottom && other.Y < Bottom;
}

/// <summary>Birimden bağımsızdır; uygulama fiziksel piksel kullanır.</summary>
public static class WidgetLayout
{
    public static Box Snap(Box widget, IReadOnlyList<Box> workAreas, IReadOnlyList<Box> others,
        double threshold = 12, double gap = 12)
    {
        List<double> xs = [], ys = [];
        foreach (var a in workAreas)
        {
            xs.AddRange([a.X + gap, a.Right - gap - widget.Width]);
            ys.AddRange([a.Y + gap, a.Bottom - gap - widget.Height]);
        }
        foreach (var o in others)
        {
            xs.AddRange([o.X, o.Right - widget.Width, o.Right + gap, o.X - gap - widget.Width]);
            ys.AddRange([o.Y, o.Bottom - widget.Height, o.Bottom + gap, o.Y - gap - widget.Height]);
        }
        return widget with { X = Nearest(widget.X, xs, threshold), Y = Nearest(widget.Y, ys, threshold) };
    }

    /// <summary>Widget'ı en çok örtüştüğü, örtüşme yoksa en yakın çalışma alanının içine taşır.</summary>
    public static Box EnsureVisible(Box widget, IReadOnlyList<Box> workAreas)
    {
        if (workAreas.Count == 0) return widget;
        var area = workAreas
            .OrderByDescending(a => Overlap(widget, a))
            .ThenBy(a => Distance(widget, a))
            .First();
        return widget with
        {
            X = Math.Max(area.X, Math.Min(widget.X, area.Right - widget.Width)),
            Y = Math.Max(area.Y, Math.Min(widget.Y, area.Bottom - widget.Height)),
        };
    }

    /// <summary>Sağ üstten aşağı, sonra sola doğru ilk boş yer; yer yoksa sağ üst köşe.</summary>
    public static Box DefaultSlot(Box widget, Box area, IReadOnlyList<Box> others, double gap = 12)
    {
        var first = widget with { X = area.Right - gap - widget.Width, Y = area.Y + gap };
        for (var x = first.X; x >= area.X + gap; x -= widget.Width + gap)
        {
            var slot = widget with { X = x, Y = first.Y };
            while (slot.Bottom + gap <= area.Bottom)
            {
                var blockers = others.Where(o => Overlap(slot, o) > 0).ToList();
                if (blockers.Count == 0) return slot;
                slot = slot with { Y = blockers.Max(o => o.Bottom) + gap };
            }
        }
        return first;
    }

    private static double Nearest(double value, List<double> candidates, double threshold)
    {
        var best = value;
        var bestDistance = threshold;
        foreach (var c in candidates)
        {
            var d = Math.Abs(c - value);
            if (d > bestDistance) continue;
            best = c;
            bestDistance = d;
        }
        return best;
    }

    private static double Overlap(Box a, Box b) =>
        Math.Max(0, Math.Min(a.Right, b.Right) - Math.Max(a.X, b.X)) *
        Math.Max(0, Math.Min(a.Bottom, b.Bottom) - Math.Max(a.Y, b.Y));

    private static double Distance(Box widget, Box area)
    {
        var dx = widget.CenterX - Math.Clamp(widget.CenterX, area.X, area.Right);
        var dy = widget.CenterY - Math.Clamp(widget.CenterY, area.Y, area.Bottom);
        return dx * dx + dy * dy;
    }
}
