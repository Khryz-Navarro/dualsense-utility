using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Media3D;

namespace DualSenseUtility.Tests;

[TestClass, DoNotParallelize]
public class ControllerViewTests
{
    static ControllerView Draw(string name, bool dark, InputState? state, Buttons seen = Buttons.None, Profile? profile = null, double width = 800, double height = 640)
    {
        var view = new ControllerView();
        Snapshot.Save(view, $"controller-{name}-{(dark ? "dark" : "light")}", width, height, dark, () => view.Update(state, seen, profile ?? new()));
        return view;
    }

    static T Find<T>(ControllerView view, string name) => (T)view.FindName(name);
    static Color LightBar(ControllerView view) => ((SolidColorBrush)view.Resources["LightBar"]).Color;
    static double[] PlayerLights(ControllerView view) => [.. Find<Canvas>(view, "PlayerLights").Children.Cast<UIElement>().Select(light => light.Opacity)];

    [STATestMethod, DataRow(false), DataRow(true)]
    public void Shows_a_resting_controller(bool dark)
    {
        var view = Draw("resting", dark, Samples.Resting);
        Assert.AreEqual(1, Find<UIElement>(view, "Picture").Opacity);
        Assert.AreEqual(Visibility.Hidden, Find<UIElement>(view, "Finger1").Visibility);
    }

    [STATestMethod, DataRow(false), DataRow(true)]
    public void Shows_fingers_and_player_lights(bool dark)
    {
        var view = Draw("busy", dark, Samples.Busy, Samples.SomeSeen, new() { PlayerLights = 0b00011 });
        Assert.AreEqual(Visibility.Visible, Find<UIElement>(view, "Finger1").Visibility);
        Assert.AreEqual(Visibility.Visible, Find<UIElement>(view, "Finger2").Visibility);
        CollectionAssert.AreEqual(new[] { 1, 1, 0.2, 0.2, 0.2 }, PlayerLights(view));

        Draw("busy-small", dark, Samples.Busy, Samples.SomeSeen, width: 560, height: 440);
    }

    [STATestMethod, DataRow(false), DataRow(true)]
    public void Fades_without_a_controller(bool dark)
    {
        var view = Draw("disconnected", dark, null, Samples.SomeSeen, new() { PlayerLights = 0b11111 });
        Assert.AreEqual(0.4, Find<UIElement>(view, "Picture").Opacity);
        Assert.AreEqual(0, LightBar(view).A);
        Assert.IsTrue(PlayerLights(view).All(light => light < 0.5));
    }

    [STATestMethod]
    public void Light_bar_shows_the_color_and_looks_unlit_when_it_is_black()
    {
        Assert.AreEqual(Colors.White, LightBar(Draw("white-light-bar", false, Samples.Resting, profile: new() { R = 255, G = 255, B = 255 })));
        Assert.AreEqual(0, LightBar(Draw("black-light-bar", true, Samples.Resting, profile: new() { R = 0, G = 0, B = 0 })).A);

        var view = new ControllerView();
        view.Update(Samples.Resting, Buttons.None, new() { R = 64, G = 32, B = 0 });
        var dim = LightBar(view);
        Assert.AreEqual((255, 127, 0), (dim.R, dim.G, dim.B));
        Assert.IsTrue(dim.A is > 0 and < 255);
    }

    // Where each button is in the picture, as seen by eye.
    static readonly Dictionary<Buttons, Point> Spots = new()
    {
        [Buttons.L2] = new(135, 72), [Buttons.R2] = new(665, 72), [Buttons.L1] = new(110, 130), [Buttons.R1] = new(690, 130),
        [Buttons.Create] = new(205, 183), [Buttons.Options] = new(595, 183), [Buttons.Touchpad] = new(400, 200),
        [Buttons.DpadUp] = new(143, 215), [Buttons.DpadLeft] = new(98, 260), [Buttons.DpadRight] = new(190, 258), [Buttons.DpadDown] = new(147, 298),
        [Buttons.Triangle] = new(658, 208), [Buttons.Square] = new(594, 262), [Buttons.Circle] = new(713, 256), [Buttons.Cross] = new(650, 304),
        [Buttons.L3] = new(273, 370), [Buttons.R3] = new(527, 370), [Buttons.PS] = new(398, 337), [Buttons.Mute] = new(400, 366),
    };

    /// <summary>The part of the model that is seen at a spot in the picture.</summary>
    static GeometryModel3D PartAt(ControllerView view, Point spot)
    {
        view.Measure(new(800, 480));
        view.Arrange(new(0, 0, 800, 480));
        view.UpdateLayout();
        return (GeometryModel3D)((RayMeshGeometry3DHitTestResult)VisualTreeHelper.HitTest(Find<Canvas>(view, "Picture").Children[0], spot)).ModelHit;
    }

    static bool HasColor(GeometryModel3D part) =>
        ((MaterialGroup)part.Material).Children.OfType<DiffuseMaterial>().Any(material => material.Brush is SolidColorBrush { Opacity: > 0 });

    [STATestMethod]
    public void Every_button_lights_up_itself_and_gets_its_own_mark()
    {
        var view = new ControllerView();
        view.Update(Samples.Resting, Buttons.None, new());
        var marks = Find<Canvas>(view, "Marks").Children.Cast<UIElement>().ToList();
        Assert.HasCount(Spots.Count, marks);
        foreach (var (button, spot) in Spots)
        {
            // Triggers show how far they are pulled.
            view.Update(Samples.Resting with { Buttons = button, L2 = (byte)(button == Buttons.L2 ? 255 : 0), R2 = (byte)(button == Buttons.R2 ? 255 : 0) }, button, new());
            Assert.IsTrue(HasColor(PartAt(view, spot)), $"{button} pressed");
            Assert.IsFalse(Spots.Any(other => other.Key != button && HasColor(PartAt(view, other.Value))), $"{button} pressed, and another one shows it too");

            var mark = marks.Single(mark => mark.Visibility == Visibility.Visible);
            var nearest = Spots.MinBy(other => (other.Value - new Point(Canvas.GetLeft(mark), Canvas.GetTop(mark))).Length).Key;
            Assert.IsTrue(nearest == button || button == Buttons.Touchpad, $"the mark of {button} is at {nearest}");
        }
    }

    [STATestMethod]
    public void Sticks_and_triggers_follow()
    {
        var view = new ControllerView();
        view.Update(Samples.Resting, Buttons.None, new());
        GeometryModel3D left = PartAt(view, Spots[Buttons.L3]), right = PartAt(view, Spots[Buttons.R3]), trigger = PartAt(view, Spots[Buttons.L2]);
        // Where a point of a part goes. In the model, X points to the right and Y up; a stick reports 0 for the left and for up.
        Vector3D Move(GeometryModel3D part, Point3D point, InputState state)
        {
            view.Update(state, Buttons.None, new());
            return part.Transform.Transform(point) - point;
        }
        foreach (var (stick, x) in new[] { (left, -0.32), (right, 0.32) })
        {
            var top = new Point3D(x, 0, 0.41);
            InputState Push(byte x, byte y) => stick == left ? Samples.Resting with { Left = new(x, y) } : Samples.Resting with { Right = new(x, y) };
            Assert.IsLessThan(-0.05, Move(stick, top, Push(0, 128)).X);
            Assert.IsGreaterThan(0.05, Move(stick, top, Push(255, 128)).X);
            Assert.IsGreaterThan(0.05, Move(stick, top, Push(128, 0)).Y);
            Assert.IsLessThan(-0.05, Move(stick, top, Push(128, 255)).Y);
            Assert.IsLessThan(0.01, Move(stick, top, Samples.Resting).Length);
        }

        var end = new Point3D(-0.61, 0.5, -0.24);
        double half = Move(trigger, end, Samples.Resting with { L2 = 128 }).Y, full = Move(trigger, end, Samples.Resting with { L2 = 255 }).Y;
        Assert.IsTrue(full < half && half < 0, "the far end of the trigger goes down");
    }

    [STATestMethod]
    public void A_finger_in_a_corner_is_drawn_on_the_touchpad()
    {
        var view = new ControllerView();
        foreach (var (x, y) in new[] { (0, 0), (1919, 0), (0, 1079), (1919, 1079) })
        {
            view.Update(Samples.Resting with { Touch1 = new(true, x, y) }, Buttons.None, new());
            var finger = Find<UIElement>(view, "Finger1");
            Assert.AreSame(PartAt(view, Spots[Buttons.Touchpad]), PartAt(view, new(Canvas.GetLeft(finger), Canvas.GetTop(finger))), $"{x}, {y}");
        }
    }

    [STATestMethod]
    public void Is_one_named_picture_for_screen_readers()
    {
        var peer = UIElementAutomationPeer.CreatePeerForElement(new ControllerView());
        Assert.AreEqual("3D model of the controller", peer.GetName());
        Assert.IsNull(peer.GetChildren());
    }
}
