using System.Diagnostics;
using System.Numerics;

namespace DualSenseUtility.Tests;

/// <summary>
/// These shake the real controller and change its lights, so they only run when DUALSENSE_TEST is 1.
/// Turn the controller on and lay it on a table first.
/// </summary>
[TestClass, TestCategory("Hardware"), DoNotParallelize]
public class HardwareTests
{
    [TestInitialize]
    public void Only_on_request()
    {
        if (Environment.GetEnvironmentVariable("DUALSENSE_TEST") != "1") Assert.Inconclusive("Set DUALSENSE_TEST=1 to use the real controller.");
    }

    [TestMethod]
    public void Readings_make_sense_and_keep_coming()
    {
        using var link = Connect();
        var readings = Collect(link, 1000);
        Assert.AreEqual(LinkStatus.Connected, link.Status);
        Assert.IsGreaterThanOrEqualTo(100, readings.Count);
        Assert.IsInRange(5, 100, readings[^1].Battery);
        Assert.IsInRange(0.7f, 1.3f, readings[^1].Accel.Length());
    }

    [TestMethod]
    public void A_buzz_shakes_the_controller_and_stops_again()
    {
        using var link = Connect();
        double before = Shaking(link);
        link.Buzz(); // lasts 600 ms
        Thread.Sleep(100);
        double during = Shaking(link);
        Thread.Sleep(500);
        double after = Shaking(link);
        Assert.IsTrue(during > 3 * before && during > 3 * after, $"Before {before:F4} g, during {during:F4} g, after {after:F4} g.");
    }

    [TestMethod]
    public void A_profile_keeps_the_connection_and_closing_is_quick()
    {
        using var link = Connect();
        link.Profile = new()
        {
            PlayerLights = 0b00100, VibrationStrength = 4,
            L2 = new() { Mode = TriggerMode.Resistance }, R2 = new() { Mode = TriggerMode.Vibration },
        };
        // The link sends it 4 seconds after connecting.
        for (var clock = Stopwatch.StartNew(); clock.ElapsedMilliseconds < 6000; Thread.Sleep(10))
            Assert.AreEqual(LinkStatus.Connected, link.Status);

        var closing = Stopwatch.StartNew();
        link.Dispose();
        Assert.IsLessThan(1000, closing.ElapsedMilliseconds);
        Assert.IsNull(link.State);
    }

    static ControllerLink Connect()
    {
        var link = new ControllerLink();
        link.Start();
        if (!SpinWait.SpinUntil(() => link.State is not null, 6000))
        {
            link.Dispose();
            Assert.Inconclusive("No controller connected within 6 seconds.");
        }
        return link;
    }

    /// <summary>Every reading that arrives in this time. It does not sleep, because that could take longer than the next reading.</summary>
    static List<InputState> Collect(ControllerLink link, int milliseconds)
    {
        var readings = new List<InputState>();
        for (var clock = Stopwatch.StartNew(); clock.ElapsedMilliseconds < milliseconds; Thread.Yield())
            if (link.State is InputState state && !ReferenceEquals(state, readings.LastOrDefault())) readings.Add(state);
        return readings;
    }

    /// <summary>How far the acceleration strays from its average, in g.</summary>
    static double Shaking(ControllerLink link)
    {
        var accel = Collect(link, 400).ConvertAll(reading => reading.Accel);
        var average = accel.Aggregate(Vector3.Zero, Vector3.Add) / accel.Count;
        return Math.Sqrt(accel.Average(a => (a - average).LengthSquared()));
    }
}

/// <summary>Needs no controller. One that happens to be connected is only read: these never set a profile or buzz.</summary>
[TestClass]
public class ControllerLinkTests
{
    [TestMethod]
    public void Searching_and_closing_work_without_a_controller()
    {
        using var link = new ControllerLink();
        link.Start();
        Thread.Sleep(1000);

        var closing = Stopwatch.StartNew();
        link.Dispose();
        Assert.IsLessThan(1500, closing.ElapsedMilliseconds);
        Assert.IsNull(link.State);
        Assert.AreNotEqual(LinkStatus.Connected, link.Status);
    }

    [TestMethod]
    public void Closing_works_before_the_search_has_started() => new ControllerLink().Dispose();
}
