namespace DualSenseUtility;

public enum DriftVerdict { NoData, Good, SomeDrift, StrongDrift }

/// <summary>Collects where one stick comes to rest. All distances are fractions of the full travel, 0 to 1.</summary>
public sealed class DriftMeter
{
    internal const int SpotsNeeded = 5;

    // Sony publishes no limit for drift; these are the bands a public controller tester uses.
    internal const double GoodBelow = 0.05, StrongAbove = 0.12;

    const double Center = 127.5;

    readonly List<(double X, double Y)> rests = [];

    // True from the start: a controller lying untouched gives its first spot without a flick.
    bool flicked = true;

    // The samples since the stick last moved.
    TimeSpan since, last;
    int count;
    double sumX, sumY;
    Stick low, high;

    public void Add(Stick stick, TimeSpan now)
    {
        var (x, y) = Position(stick);
        if (double.Hypot(x, y) >= 0.50) flicked = true;

        low = new(Math.Min(low.X, stick.X), Math.Min(low.Y, stick.Y));
        high = new(Math.Max(high.X, stick.X), Math.Max(high.Y, stick.Y));
        // It moved, or there were no readings for a while: the wait starts again.
        if (count == 0 || (now - last).TotalMilliseconds > 100 || high.X - low.X > 3 || high.Y - low.Y > 3)
            (since, count, sumX, sumY, low, high) = (now, 0, 0, 0, stick, stick);
        last = now;
        count++;
        sumX += stick.X - Center;
        sumY += stick.Y - Center;

        if (!flicked || (now - since).TotalMilliseconds < 300) return;
        var spot = (X: sumX / (count * Center), Y: sumY / (count * Center));
        var distance = double.Hypot(spot.X, spot.Y);
        if (distance >= 0.30) return; // That far out, a finger is holding it.
        rests.Add(spot);
        WorstOffset = Math.Max(WorstOffset, distance);
        flicked = false;
    }

    public void Reset()
    {
        rests.Clear();
        WorstOffset = 0;
        flicked = true;
        count = 0;
    }

    /// <summary>Each resting spot, -1 to 1 on both axes, Y growing downwards.</summary>
    public IReadOnlyList<(double X, double Y)> Rests => rests;
    public double WorstOffset { get; private set; }
    /// <summary>In percent, or 0 without data.</summary>
    public int SuggestedDeadzone => rests.Count == 0 ? 0 : (int)Math.Ceiling(WorstOffset * 100 + 1);
    public DriftVerdict Verdict =>
        rests.Count < SpotsNeeded ? DriftVerdict.NoData
        : WorstOffset < GoodBelow ? DriftVerdict.Good
        : WorstOffset <= StrongAbove ? DriftVerdict.SomeDrift
        : DriftVerdict.StrongDrift;

    /// <summary>-1 to 1 on both axes, Y growing downwards.</summary>
    internal static (double X, double Y) Position(Stick stick) => ((stick.X - Center) / Center, (stick.Y - Center) / Center);
}
