using System.Globalization;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace DualSenseUtility.Tests;

[TestClass, DoNotParallelize]
public class DriftPanelTests
{
    // Where the sticks come to rest after each flick: the left one is fine, the right one is worn.
    static readonly (double X, double Y)[] Fine = [(128, 127), (129.4, 128.2), (126.2, 126.8), (128.6, 125), (127, 129)];
    static readonly (double X, double Y)[] Worn = [(136, 131), (141.5, 134), (133, 126.5), (143.2, 137), (139, 128)];

    TimeSpan now;

    [TestInitialize]
    public void UseDecimalPoints() => CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

    /// <summary>Moves both sticks at 60 readings a second.</summary>
    void Play(DriftPanel panel, IEnumerable<Stick> left, IEnumerable<Stick> right)
    {
        foreach (var (l, r) in left.Zip(right))
            panel.Update(Samples.Resting with { Left = l, Right = r }, now += TimeSpan.FromSeconds(1 / 60.0));
    }

    void Flick(DriftPanel panel, int from, int to)
    {
        for (var i = from; i < to; i++) Play(panel, Movements.Flick(Fine[i].X, Fine[i].Y), Movements.Flick(Worn[i].X, Worn[i].Y));
    }

    static string Text(DriftPanel panel, string name) => ((TextBlock)panel.FindName(name)).Text;

    static string Spoken(DriftPanel panel, string name) => UIElementAutomationPeer.CreatePeerForElement((UIElement)panel.FindName(name)).GetName();

    [STATestMethod, DataRow(false), DataRow(true)]
    public void Snapshots(bool dark)
    {
        DriftPanel Save(string name, Action<DriftPanel> play, double width = 380, double height = 560)
        {
            var panel = new DriftPanel();
            Snapshot.Save(panel, $"drift-{name}-{(dark ? "dark" : "light")}", width, height, dark, () => play(panel));
            return panel;
        }

        var panel = Save("empty", panel => panel.Update(Samples.Resting, now));
        Assert.AreEqual("5 more flicks", Text(panel, "LeftVerdict"));

        panel = Save("half", panel =>
        {
            Flick(panel, 0, 3);
            Play(panel, [new(180, 60)], [new(150, 150)]);
        });
        Assert.AreEqual("2 more flicks", Text(panel, "LeftVerdict"));

        panel = Save("disconnected", panel =>
        {
            Flick(panel, 0, 3);
            panel.Update(null, now);
        });
        Assert.StartsWith("Connect your controller", Text(panel, "Instruction"));
        Assert.AreEqual("2 more flicks", Text(panel, "LeftVerdict"));

        panel = Save("finished", panel => Flick(panel, 0, 5));
        Assert.AreEqual("Good", Text(panel, "LeftVerdict"));
        Assert.AreEqual("Strong drift", Text(panel, "RightVerdict"));
        var height = ((TextBlock)panel.FindName("RightDetails")).ActualHeight;

        panel = Save("narrow", panel => Flick(panel, 0, 5), 340, 400);
        Assert.AreEqual(height, ((TextBlock)panel.FindName("RightDetails")).ActualHeight, "The result must not wrap.");
    }

    [STATestMethod]
    public void Says_what_is_missing_and_then_the_result()
    {
        var panel = new DriftPanel();
        Assert.AreEqual("Left stick: 5 more flicks", Spoken(panel, "LeftTarget"));

        Flick(panel, 0, 4);
        Assert.AreEqual("1 more flick", Text(panel, "LeftVerdict"));
        Assert.AreEqual(Visibility.Hidden, ((TextBlock)panel.FindName("LeftDetails")).Visibility);

        Flick(panel, 4, 5);
        Assert.AreEqual("Good", Text(panel, "LeftVerdict"));
        Assert.AreEqual("Rests up to 2.1% off center\nSuggested deadzone: 4%", Text(panel, "LeftDetails"));
        Assert.AreEqual(Visibility.Visible, ((TextBlock)panel.FindName("LeftDetails")).Visibility);
        Assert.AreEqual("Left stick: Good. Rests up to 2.1% off center. Suggested deadzone: 4%", Spoken(panel, "LeftTarget"));
        Assert.AreEqual("Right stick: Strong drift. Rests up to 14.4% off center. Suggested deadzone: 16%", Spoken(panel, "RightTarget"));
    }

    [STATestMethod]
    public void Goes_on_after_a_reconnect()
    {
        var panel = new DriftPanel();
        var marker = ((Panel)panel.FindName("LeftTarget")).Children[0];
        Flick(panel, 0, 3);
        Assert.AreEqual(Visibility.Visible, marker.Visibility);

        panel.Update(null, now += TimeSpan.FromSeconds(5));
        Assert.AreEqual(Visibility.Hidden, marker.Visibility);
        Assert.AreEqual("2 more flicks", Text(panel, "LeftVerdict"));

        Flick(panel, 3, 5);
        Assert.AreEqual(Visibility.Visible, marker.Visibility);
        Assert.AreEqual("Good", Text(panel, "LeftVerdict"));
    }

    [STATestMethod]
    public void Start_over_clears_both_sticks()
    {
        var panel = new DriftPanel();
        Flick(panel, 0, 5);
        ((StackPanel)((ScrollViewer)panel.Content).Content).Children.OfType<Button>().Single().RaiseEvent(new(ButtonBase.ClickEvent));
        Assert.AreEqual("5 more flicks", Text(panel, "LeftVerdict"));
        Assert.AreEqual("5 more flicks", Text(panel, "RightVerdict"));
    }

    [STATestMethod]
    public void A_stalled_connection_is_not_a_stick_at_rest()
    {
        var panel = new DriftPanel();
        for (var i = 0; i < 60; i++) panel.Update(Samples.Resting, now += TimeSpan.FromSeconds(1 / 60.0));
        Assert.AreEqual("5 more flicks", Text(panel, "LeftVerdict"));
    }

    [STATestMethod]
    public void Only_a_new_spot_draws_the_target_again()
    {
        var panel = new DriftPanel();
        var target = (UIElement)panel.FindName("LeftTarget");
        Flick(panel, 0, 1);
        panel.Measure(new(380, 560));
        panel.Arrange(new(0, 0, 380, 560));

        Play(panel, Movements.Flick(Fine[1].X, Fine[1].Y, 10), Movements.Hold(128, 128));
        Assert.IsTrue(target.IsArrangeValid, "Moving the stick only moves the marker.");

        Flick(panel, 1, 2);
        Assert.IsFalse(target.IsArrangeValid);
    }
}
