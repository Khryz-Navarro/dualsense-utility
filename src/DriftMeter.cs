namespace DualSenseUtility;

public enum DriftVerdict { NoData, Good, SomeDrift, StrongDrift }

/// <summary>Collects where one stick comes to rest. All distances are fractions of the full travel, 0 to 1.</summary>
public sealed class DriftMeter
{
    public void Add(Stick stick, TimeSpan now) { }
    public void Reset() { }

    /// <summary>Each resting spot, -1 to 1 on both axes, Y growing downwards.</summary>
    public IReadOnlyList<(double X, double Y)> Rests { get; } = [];
    public double WorstOffset { get; }
    /// <summary>In percent, or 0 without data.</summary>
    public int SuggestedDeadzone { get; }
    public DriftVerdict Verdict { get; }
}
