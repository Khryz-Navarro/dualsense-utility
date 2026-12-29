using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace DualSenseUtility.Tests;

[TestClass, DoNotParallelize]
public class TestPanelTests
{
    static TestPanel Draw(string name, bool dark, InputState? state, Buttons seen = Buttons.None, double width = 380)
    {
        var panel = new TestPanel();
        Snapshot.Save(panel, $"test-{name}-{(dark ? "dark" : "light")}", width, 580, dark, () => panel.Update(state, seen));
        return panel;
    }

    static string Text(TestPanel panel, string name) => ((TextBlock)panel.FindName(name)).Text.Replace('\u2011', '-');

    static string Values(TestPanel panel) => string.Join("|", new[]
    {
        "LeftX", "LeftY", "RightX", "RightY", "L2Percent", "R2Percent", "Touch1X", "Touch1Y", "Touch2X", "Touch2Y",
        "GyroX", "GyroY", "GyroZ", "AccelX", "AccelY", "AccelZ",
    }.Select(name => Text(panel, name)));

    [STATestMethod, DataRow(false), DataRow(true)]
    public void Starts_with_every_button_missing(bool dark)
    {
        var panel = Draw("resting", dark, Samples.Resting);
        Assert.AreEqual("0 of 19 checked", Text(panel, "Count"));
        Assert.AreEqual("Still to press: D-pad up, D-pad right, D-pad down, D-pad left, Square, Cross, Circle, Triangle, L1, R1, L2, R2, "
            + "Create, Options, L3 (left stick click), R3 (right stick click), PS, Touchpad, Mute", Text(panel, "Missing"));
        Assert.AreEqual("0.00|0.00|0.01|0.00|0%|0%||Not touched||Not touched|0|0|0|0.02|0.98|0.19", Values(panel));

        Draw("narrow", dark, Samples.Resting, width: 340);
    }

    [STATestMethod, DataRow(false), DataRow(true)]
    public void Shows_live_values_and_what_is_left(bool dark)
    {
        var panel = Draw("busy", dark, Samples.Busy, Samples.SomeSeen);
        Assert.AreEqual("5 of 19 checked", Text(panel, "Count"));
        Assert.AreEqual("Still to press: D-pad right, D-pad down, D-pad left, Square, Triangle, R1, R2, "
            + "Create, Options, L3 (left stick click), R3 (right stick click), PS, Touchpad, Mute", Text(panel, "Missing"));
        Assert.AreEqual("-0.69|0.57|0.84|0.00|100%|50%|480|300|1500|800|120|-45|8|0.40|0.70|-0.60", Values(panel));
        Assert.AreEqual(128, ((ProgressBar)panel.FindName("R2Bar")).Value);
    }

    [STATestMethod, DataRow(false), DataRow(true)]
    public void Asks_for_the_controller_when_there_is_none(bool dark)
    {
        var panel = Draw("disconnected", dark, null);
        Assert.AreEqual("Connect the controller to test it.", Text(panel, "Missing"));
        Assert.IsTrue(Values(panel).Split('|').All(value => value == "–"), Values(panel));
    }

    [STATestMethod]
    public void The_last_names_come_with_an_explanation()
    {
        var panel = Draw("broken", true, Samples.Resting, Buttons.All & ~(Buttons.Cross | Buttons.L3 | Buttons.R3 | Buttons.Touchpad));
        Assert.AreEqual("Still to press: Cross, L3 (left stick click), R3 (right stick click), Touchpad."
            + "\nA button that stays here after you pressed it is not working.", Text(panel, "Missing"));
    }

    [STATestMethod]
    public void Says_when_every_button_works()
    {
        var panel = Draw("done", false, Samples.Resting, Buttons.All);
        Assert.AreEqual("19 of 19 checked", Text(panel, "Count"));
        Assert.AreEqual("All 19 buttons work.", Text(panel, "Missing"));
    }

    [STATestMethod]
    public void Never_shows_minus_zero()
    {
        var panel = new TestPanel();
        panel.Update(Samples.Resting with { Left = new(127, 128), Right = new(128, 127), Gyro = new(-0.4f, 0.4f, 0), Accel = new(-0.004f, 0.004f, 0) }, Buttons.None);
        Assert.AreEqual("0.00|0.00|0.00|0.00|0%|0%||Not touched||Not touched|0|0|0|0.00|0.00|0.00", Values(panel));
        panel.Update(Samples.Resting with { Left = new(0, 255) }, Buttons.None);
        Assert.AreEqual("-1.00|1.00", $"{Text(panel, "LeftX")}|{Text(panel, "LeftY")}");
    }

    [STATestMethod]
    public void Start_over_tells_the_window()
    {
        var panel = new TestPanel();
        int raised = 0;
        panel.StartOver += () => raised++;
        Snapshot.Inside(panel).OfType<Button>().Single().RaiseEvent(new(ButtonBase.ClickEvent));
        Assert.AreEqual(1, raised);
    }
}
