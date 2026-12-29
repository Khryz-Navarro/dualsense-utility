namespace DualSenseUtility.Fake;

/// <summary>ControllerLink against a fake controller. HardwareTests do the same with a real one.</summary>
[TestClass, DoNotParallelize]
public class LinkTests
{
    static readonly Profile Stiff = new() { VibrationStrength = 3, L2 = new() { Mode = TriggerMode.Resistance }, R2 = new() { Mode = TriggerMode.Click } };

    readonly FakeController controller = new();

    static void Until(Func<bool> condition, string what) => Assert.IsTrue(SpinWait.SpinUntil(condition, 5000), $"Not within 5 seconds: {what}");

    static ControllerLink Start(Profile? profile)
    {
        var link = new ControllerLink { Profile = profile };
        link.Start();
        Until(() => link.Status == LinkStatus.Connected, "connected");
        return link;
    }

    [TestMethod, DataRow(false), DataRow(true)]
    public void Exit_takes_back_what_the_profile_changed(bool bluetooth)
    {
        using var connection = new Connection(controller, bluetooth);
        var link = Start(Stiff);
        Assert.AreEqual(bluetooth, link.Bluetooth);
        Until(() => !controller.IsNormal, "profile sent");
        link.Dispose();
        Until(() => controller.IsNormal, $"back to normal, but it is {controller}");
    }

    [TestMethod]
    public void Nothing_is_sent_without_a_profile()
    {
        using var connection = new Connection(controller, false);
        var link = Start(null);
        Thread.Sleep(600);
        link.Dispose();
        Thread.Sleep(50);
        Assert.AreEqual(0, controller.Outputs);
    }

    [TestMethod]
    public void Exit_right_after_the_cable_was_pulled_takes_everything_back()
    {
        // The controller keeps the profile that came through the cable, although the new connection has not sent one yet.
        using var bluetooth = new Connection(controller, true);
        var cable = new Connection(controller, false);
        var link = Start(Stiff);
        Until(() => !controller.IsNormal, "profile sent");
        cable.Dispose();
        Until(() => link is { Bluetooth: true, Status: LinkStatus.Connected }, "Bluetooth takes over");
        link.Dispose();
        Until(() => controller.IsNormal, $"back to normal, but it is {controller}");
    }

    [TestMethod]
    public void A_buzz_ends_even_if_the_cable_is_pulled()
    {
        using var bluetooth = new Connection(controller, true);
        var cable = new Connection(controller, false);
        using var link = Start(null);
        link.Buzz();
        Until(() => controller.Shaking, "shaking");
        cable.Dispose();
        Until(() => !controller.Shaking, "still again");
    }

    [TestMethod]
    public void A_stuck_button_does_not_count_as_working()
    {
        controller.Buttons = Buttons.Cross;
        using var connection = new Connection(controller, false);
        using var link = Start(null);
        controller.Buttons |= Buttons.Circle;
        Until(() => link.State!.Buttons.HasFlag(Buttons.Circle), "Circle pressed");
        Assert.AreEqual(Buttons.None, link.Seen);
        controller.Buttons &= ~Buttons.Circle;
        Until(() => link.Seen != Buttons.None, "Circle let go");
        Assert.AreEqual(Buttons.Circle, link.Seen);
    }
}
