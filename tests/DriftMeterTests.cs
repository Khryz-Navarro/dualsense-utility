namespace DualSenseUtility.Tests;

/// <summary>Made-up stick movements, one item per sample. Positions are raw, so 127.5 is the exact center.</summary>
static class Movements
{
    /// <summary>Stays at x, y with one step of noise: it switches between the two nearest steps, and the average is x, y.</summary>
    public static IEnumerable<Stick> Hold(double x, double y, int samples = 30) =>
        Enumerable.Range(0, samples).Select(i => new Stick(Step(x, i), Step(y, i)));

    /// <summary>To the edge, back to x, y, and hold.</summary>
    public static IEnumerable<Stick> Flick(double x, double y, int samples = 30) =>
        [new(180, 100), new(250, 60), new(255, 50), new(190, 90), .. Hold(x, y, samples)];

    static byte Step(double value, int i) => (byte)(Math.Floor(value * (i + 1)) - Math.Floor(value * i));
}

[TestClass]
public class DriftMeterTests
{
    const double Center = 127.5;

    readonly DriftMeter meter = new();
    TimeSpan now;

    void Play(IEnumerable<Stick> samples, double milliseconds = 1000 / 60.0)
    {
        foreach (var stick in samples) meter.Add(stick, now += TimeSpan.FromMilliseconds(milliseconds));
    }

    [TestMethod]
    public void A_perfect_stick_is_good_after_five_spots()
    {
        for (var i = 0; i < 4; i++) Play(Movements.Flick(Center, Center));
        Assert.HasCount(4, meter.Rests);
        Assert.AreEqual(DriftVerdict.NoData, meter.Verdict);

        Play(Movements.Flick(Center, Center));
        Assert.AreEqual(DriftVerdict.Good, meter.Verdict);
        Assert.AreEqual(0, meter.WorstOffset, 0.001);
    }

    // 20 ms apart, 16 samples fill the 300 ms, and 16 ms apart, 20 do: enough to average exactly 0.05 and 0.12.
    [TestMethod]
    [DataRow(130, 20, DriftVerdict.Good, 3)]
    [DataRow(133.8125, 20, DriftVerdict.Good, 6)]
    [DataRow(133.875, 20, DriftVerdict.SomeDrift, 6)]
    [DataRow(138, 16, DriftVerdict.SomeDrift, 10)]
    [DataRow(142.8, 16, DriftVerdict.SomeDrift, 13)]
    [DataRow(142.85, 16, DriftVerdict.StrongDrift, 14)]
    [DataRow(160, 16, DriftVerdict.StrongDrift, 27)]
    public void The_worst_spot_decides(double x, int milliseconds, DriftVerdict verdict, int deadzone)
    {
        Play(Movements.Flick(x, Center), milliseconds);
        for (var i = 0; i < 4; i++) Play(Movements.Flick(Center, Center), milliseconds);

        Assert.AreEqual(verdict, meter.Verdict);
        Assert.AreEqual(deadzone, meter.SuggestedDeadzone);
        Assert.AreEqual((x - Center) / Center, meter.WorstOffset, 1e-12);
    }

    [TestMethod]
    public void Both_axes_count()
    {
        Play(Movements.Hold(130.5, 123.5), 20);

        Assert.AreEqual((3 / Center, -4 / Center), meter.Rests.Single());
        Assert.AreEqual(5 / Center, meter.WorstOffset, 1e-12);
    }

    [TestMethod]
    [DataRow(3, 1)]
    [DataRow(4, 0)]
    public void Three_steps_of_wobble_are_still_rest(int steps, int spots)
    {
        Play(Enumerable.Range(0, 60).Select(i => new Stick(127, (byte)(126 + i % 2 * steps))));
        Assert.HasCount(spots, meter.Rests);
    }

    [TestMethod]
    [DataRow(0.29, 1)]
    [DataRow(0.31, 0)]
    [DataRow(0.4, 0)]
    public void Held_far_out_is_not_rest(double distance, int spots)
    {
        Play(Movements.Hold(Center + Center * distance, Center, 600));
        Assert.HasCount(spots, meter.Rests);
    }

    [TestMethod]
    public void A_stick_held_after_a_flick_counts_once_it_is_let_go()
    {
        Play(Movements.Flick(Center + Center * 0.4, Center, 600));
        Assert.IsEmpty(meter.Rests);

        Play(Movements.Hold(Center, Center));
        Assert.HasCount(1, meter.Rests);
    }

    [TestMethod]
    public void A_slow_push_is_not_rest()
    {
        Play(Enumerable.Range(0, 240).Select(i => new Stick((byte)(128 + i * 127 / 239), 127)));
        Assert.IsEmpty(meter.Rests);
    }

    [TestMethod]
    public void The_first_spot_needs_no_flick()
    {
        Play(Movements.Hold(Center, Center, 18));
        Assert.IsEmpty(meter.Rests, "Less than 300 ms.");

        Play(Movements.Hold(Center, Center, 2));
        Assert.HasCount(1, meter.Rests);
    }

    [TestMethod]
    [DataRow(0.45, 1)]
    [DataRow(0.55, 2)]
    public void Each_flick_gives_one_spot(double distance, int spots)
    {
        Play(Movements.Hold(Center, Center, 600));
        Assert.HasCount(1, meter.Rests, "Ten seconds of rest are one spot.");

        Play(Movements.Hold(Center + Center * distance, Center, 5));
        Play(Movements.Hold(Center, Center, 600));
        Assert.HasCount(spots, meter.Rests);
    }

    [TestMethod]
    [DataRow(80, 1)]
    [DataRow(120, 0)]
    public void A_long_gap_starts_the_wait_again(int milliseconds, int spots)
    {
        Play(Movements.Hold(Center, Center, 15));
        now += TimeSpan.FromMilliseconds(milliseconds - 1000 / 60.0);
        Play(Movements.Hold(Center, Center, 15));
        Assert.HasCount(spots, meter.Rests);

        Play(Movements.Hold(Center, Center, 5));
        Assert.HasCount(1, meter.Rests);
    }

    [TestMethod]
    public void Reset_forgets_everything()
    {
        for (var i = 0; i < 5; i++) Play(Movements.Flick(160, Center));
        meter.Reset();
        Assert.IsEmpty(meter.Rests);
        Assert.AreEqual(0, meter.WorstOffset);
        Assert.AreEqual(0, meter.SuggestedDeadzone);
        Assert.AreEqual(DriftVerdict.NoData, meter.Verdict);

        Play(Movements.Hold(Center, Center));
        Assert.HasCount(1, meter.Rests, "The controller can lie untouched again.");
    }
}
