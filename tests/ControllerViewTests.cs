using System.Numerics;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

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
    public void Rests_in_the_middle(bool dark)
    {
        var view = Draw("resting", dark, Samples.Resting);
        Assert.AreEqual(0, Find<TranslateTransform>(view, "LeftCap").X, 0.2);
        Assert.AreEqual(0, Find<TranslateTransform>(view, "LeftCap").Y, 0.2);
        Assert.AreEqual(0, Find<TranslateTransform>(view, "L2Pull").Y);
        Assert.AreEqual(Visibility.Hidden, Find<UIElement>(view, "Finger1").Visibility);
        Assert.AreEqual(1, Find<UIElement>(view, "Drawing").Opacity);
    }

    [STATestMethod, DataRow(false), DataRow(true)]
    public void Follows_sticks_triggers_fingers_and_player_lights(bool dark)
    {
        var view = Draw("busy", dark, Samples.Busy, Samples.SomeSeen, new() { PlayerLights = 0b00011 });
        var (left, right) = (Find<TranslateTransform>(view, "LeftCap"), Find<TranslateTransform>(view, "RightCap"));
        Assert.IsTrue(left.X < -5 && left.Y > 5, "left stick is down and to the left");
        Assert.IsTrue(right.X > 5 && right.Y == 0, "right stick is to the right");
        Assert.AreEqual(0.5, Find<TranslateTransform>(view, "R2Pull").Y / Find<TranslateTransform>(view, "L2Pull").Y, 0.01);
        Assert.AreEqual(Visibility.Visible, Find<UIElement>(view, "Finger2").Visibility);
        CollectionAssert.AreEqual(new[] { 1, 1, 0.2, 0.2, 0.2 }, PlayerLights(view));

        Draw("busy-small", dark, Samples.Busy, Samples.SomeSeen, width: 560, height: 440);
    }

    [STATestMethod, DataRow(false), DataRow(true)]
    public void Fades_without_a_controller(bool dark)
    {
        var view = Draw("disconnected", dark, null, Samples.SomeSeen, new() { PlayerLights = 0b11111 });
        Assert.AreEqual(0.4, Find<UIElement>(view, "Drawing").Opacity);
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

    [STATestMethod]
    public void Every_press_and_every_seen_mark_is_visible()
    {
        var view = new ControllerView();
        var resting = Pixels(view, Samples.Resting, Buttons.None);
        foreach (var button in Enum.GetValues<Buttons>().Where(b => BitOperations.IsPow2((int)b)))
        {
            // Triggers show how far they are pulled.
            var pressed = Samples.Resting with { Buttons = button, L2 = (byte)(button == Buttons.L2 ? 255 : 0), R2 = (byte)(button == Buttons.R2 ? 255 : 0) };
            Assert.IsFalse(resting.SequenceEqual(Pixels(view, pressed, Buttons.None)), $"{button} pressed");
            Assert.IsFalse(resting.SequenceEqual(Pixels(view, Samples.Resting, button)), $"{button} seen");
        }
        Assert.IsTrue(resting.SequenceEqual(Pixels(view, Samples.Resting, Buttons.None)), "released again");
    }

    static byte[] Pixels(ControllerView view, InputState state, Buttons seen)
    {
        view.Update(state, seen, new());
        view.Measure(new(400, 314));
        view.Arrange(new(0, 0, 400, 314));
        view.UpdateLayout();
        var image = new RenderTargetBitmap(400, 314, 96, 96, PixelFormats.Pbgra32);
        image.Render(view);
        var pixels = new byte[400 * 314 * 4];
        image.CopyPixels(pixels, 400 * 4, 0);
        return pixels;
    }

    [STATestMethod, DataRow(0, 0), DataRow(1919, 0), DataRow(0, 1079), DataRow(1919, 1079)]
    public void A_finger_in_a_corner_is_drawn_on_the_touchpad(int x, int y)
    {
        var view = new ControllerView();
        view.Update(Samples.Resting with { Touch1 = new(true, x, y) }, Buttons.None, new());
        var touchpad = (Path)Find<Canvas>(view, "Touchpad").Children[0];
        Assert.IsTrue(touchpad.Data.FillContains(Find<UIElement>(view, "Finger1").RenderTransform.Transform(new())));
    }

    [STATestMethod]
    public void Is_one_named_picture_for_screen_readers()
    {
        var peer = UIElementAutomationPeer.CreatePeerForElement(new ControllerView());
        Assert.AreEqual("Drawing of the controller", peer.GetName());
        Assert.IsNull(peer.GetChildren());
    }
}
