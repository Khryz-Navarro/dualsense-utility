using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;

namespace DualSenseUtility.Tests;

[TestClass, DoNotParallelize]
public class FeelPanelTests
{
    static readonly TriggerSetting Click = new() { Mode = TriggerMode.Click };
    static readonly TriggerSetting Shake = new() { Mode = TriggerMode.Vibration };

    readonly string _folder = Path.Combine(Path.GetTempPath(), "DualSenseUtility-" + Path.GetRandomFileName());
    string FilePath => Path.Combine(_folder, "profiles.json");

    [TestInitialize] public void MakeFolder() => Directory.CreateDirectory(_folder);
    [TestCleanup] public void RemoveFolder() => Directory.Delete(_folder, recursive: true);

    (ProfileStore Store, FeelPanel Panel) Open(Profile? profile = null, string? path = null)
    {
        var store = new ProfileStore(path ?? FilePath);
        if (profile != null) store.Edit(profile);
        return (store, new FeelPanel { Store = store });
    }

    static string NameOf(UIElement element) => UIElementAutomationPeer.CreatePeerForElement(element).GetName();

    /// <summary>Finds a control the way a screen reader does: by its accessible name.</summary>
    static T Get<T>(FeelPanel panel, string name) where T : UIElement => Snapshot.Inside(panel).OfType<T>().Single(element => NameOf(element) == name);

    static bool IsShown(FrameworkElement control) => ((FrameworkElement)control.Parent).Visibility == Visibility.Visible;
    static void Press(ButtonBase button) => button.RaiseEvent(new(ButtonBase.ClickEvent));
    static void Leave(TextBox box) => box.RaiseEvent(new(UIElement.LostFocusEvent));
    static void PressEnter(TextBox box)
    {
        using var source = new HwndSource(new HwndSourceParameters("hidden") { WindowStyle = 0 });
        box.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, Key.Enter) { RoutedEvent = UIElement.KeyDownEvent });
    }

    static string Color(ProfileStore store) => $"#{store.Active.R:X2}{store.Active.G:X2}{store.Active.B:X2}";

    [STATestMethod]
    public void Showing_a_profile_does_not_edit_it()
    {
        var (store, panel) = Open();
        Get<RadioButton>(panel, "R2").IsChecked = true;
        Assert.IsTrue(store.Untouched);

        Profile[] profiles =
        [
            new() { R = 13, G = 13, B = 13, PlayerLights = 31, VibrationStrength = 1, L2 = Click with { Start = 7, End = 8, Strength = 1 }, R2 = Click with { Start = 2, End = 3 } },
            new() { R = 0, G = 0, B = 0, L2 = Shake with { Start = 9, Frequency = 5 }, R2 = Shake with { Start = 0, Strength = 8, Frequency = 60 } },
            new() { R = 1, G = 2, B = 3, L2 = new() { Mode = TriggerMode.Resistance, Start = 9 }, R2 = new() { End = 1000 } },
        ];
        foreach (var profile in profiles)
        {
            store.Edit(profile);
            var changes = 0;
            store.Changed += () => changes++;
            panel = new FeelPanel { Store = store };
            Get<RadioButton>(panel, "R2").IsChecked = true;
            Get<RadioButton>(panel, "L2").IsChecked = true;
            Leave(Get<TextBox>(panel, "Color code, such as #0048FF"));
            Leave(Get<TextBox>(panel, "Name of this profile"));
            Assert.AreEqual(0, changes);
            Assert.AreEqual(profile, store.Active);
        }
    }

    [STATestMethod]
    public void Every_control_edits_the_profile()
    {
        var (store, panel) = Open();

        Press(Get<Button>(panel, "Orange"));
        Get<ToggleButton>(panel, "Player light 1").IsChecked = true;
        Get<ToggleButton>(panel, "Player light 5").IsChecked = true;
        Get<ToggleButton>(panel, "Player light 3").IsChecked = true;
        Get<ToggleButton>(panel, "Player light 3").IsChecked = false;
        Get<Slider>(panel, "Vibration strength").Value = 1;
        Get<RadioButton>(panel, "Vibration").IsChecked = true;
        Get<Slider>(panel, "Starts at").Value = 0;
        Get<Slider>(panel, "Strength").Value = 8;
        Get<Slider>(panel, "Speed").Value = 55;
        Get<RadioButton>(panel, "R2").IsChecked = true;
        Get<RadioButton>(panel, "Resistance").IsChecked = true;
        Get<Slider>(panel, "Starts at").Value = 9;

        Assert.AreEqual(new Profile
        {
            R = 255, G = 96, B = 0, PlayerLights = 0b10001, VibrationStrength = 1,
            L2 = new() { Mode = TriggerMode.Vibration, Start = 0, Strength = 8, Frequency = 55 },
            R2 = new() { Mode = TriggerMode.Resistance, Start = 9 },
        }, store.Active);
        CollectionAssert.IsSubsetOf(new[] { "12%", "90%", "75%" }, Snapshot.Inside(panel).OfType<TextBlock>().Select(t => t.Text).ToArray());
    }

    [STATestMethod]
    [DataRow("#FF8000", "#FF8000")]
    [DataRow("ff8000", "#FF8000")]
    [DataRow("  #00fF01 ", "#00FF01")]
    [DataRow("", "#0048FF")]
    [DataRow("#FFF", "#0048FF")]
    [DataRow("#FF80001", "#0048FF")]
    [DataRow("orange", "#0048FF")]
    [DataRow("+12345", "#0048FF")]
    [DataRow("12 456", "#0048FF")]
    public void Hex_box_takes_a_color_or_goes_back(string typed, string expected)
    {
        foreach (var confirm in new Action<TextBox>[] { PressEnter, Leave })
        {
            var (store, panel) = Open();
            var box = Get<TextBox>(panel, "Color code, such as #0048FF");
            box.Text = typed;
            confirm(box);
            Assert.AreEqual(expected, box.Text);
            Assert.AreEqual(expected, Color(store));
        }
    }

    [STATestMethod]
    public void White_gray_and_off_stay_usable_with_the_sliders()
    {
        var (store, panel) = Open();
        var (hue, brightness) = (Get<Slider>(panel, "Color"), Get<Slider>(panel, "Brightness"));

        Press(Get<Button>(panel, "White"));
        brightness.Value = 50;
        Assert.AreEqual("#808080", Color(store));
        hue.Value = 120;
        Assert.AreEqual("#008000", Color(store), "a full color, as bright as before");

        brightness.Value = 0;
        Assert.AreEqual("#000000", Color(store));
        brightness.Value = 100;
        Assert.AreEqual("#00FF00", Color(store), "the color is remembered while the light is off");

        Press(Get<Button>(panel, "Off"));
        Assert.AreEqual(0, brightness.Value);
        hue.Value = 60;
        Assert.AreEqual("#FFFF00", Color(store), "a light that is off comes on");

        foreach (var (degrees, expected) in new[] { (0, "#FF0000"), (30, "#FF8000"), (180, "#00FFFF"), (240, "#0000FF"), (300, "#FF00FF"), (360, "#FF0000") })
        {
            hue.Value = degrees;
            Assert.AreEqual(expected, Color(store));
        }
    }

    [STATestMethod]
    public void Each_trigger_shows_its_own_values()
    {
        var (store, panel) = Open(new() { L2 = Shake with { Start = 1, Strength = 2, Frequency = 7 }, R2 = Click with { Start = 4, End = 5, Strength = 3 } });
        var graph = Snapshot.Inside(panel).OfType<ForceGraph>().Single();

        void Check(string trigger, string effect, int start, int strength, byte finger, string inWords)
        {
            Get<RadioButton>(panel, trigger).IsChecked = true;
            panel.Update(Samples.Busy);
            Assert.IsTrue(Get<RadioButton>(panel, effect).IsChecked);
            Assert.AreEqual(start, Get<Slider>(panel, "Starts at").Value);
            Assert.AreEqual(strength, Get<Slider>(panel, "Strength").Value);
            Assert.AreEqual(finger, graph.Finger);
            Assert.AreEqual(inWords, NameOf(graph));
        }
        Check("R2", "Click", 4, 3, Samples.Busy.R2, "Click: pushes back from 40% of the way down, at 37% strength, then gives way at 60%");
        Check("L2", "Vibration", 1, 2, Samples.Busy.L2, "Vibration: shakes from 10% of the way down, at 25% strength, 7 times a second");

        panel.Update(null);
        Assert.IsNull(graph.Finger);

        store.Edit(store.Active with { L2 = new() { Mode = TriggerMode.Resistance, Start = 0 } });
        Assert.IsTrue(Get<RadioButton>(panel, "Resistance").IsChecked, "follows changes from elsewhere");
        Assert.AreEqual("Resistance: pushes back from 0% of the way down, at 75% strength", NameOf(graph));
    }

    [STATestMethod]
    public void Click_keeps_its_end_above_its_start()
    {
        var (store, panel) = Open(new() { L2 = new() { Mode = TriggerMode.Resistance, Start = 9 } });
        Get<RadioButton>(panel, "Click").IsChecked = true;
        Assert.AreEqual((7, 8), (store.Active.L2.Start, store.Active.L2.End), "the start of a resistance can be too late for a click");

        var (start, end) = (Get<Slider>(panel, "Starts at"), Get<Slider>(panel, "Gives way at"));
        start.Value = 2;
        end.Value = 4;
        start.Value = 6;
        Assert.AreEqual((6, 7), (store.Active.L2.Start, store.Active.L2.End));
        Assert.AreEqual(7, end.Value);

        end.Value = 3;
        Assert.AreEqual((6, 7), (store.Active.L2.Start, store.Active.L2.End));
        Assert.AreEqual(7, end.Value, "the slider goes back too");
    }

    [STATestMethod]
    [DataRow("Off", "")]
    [DataRow("Resistance", "Starts at, Strength")]
    [DataRow("Click", "Starts at, Gives way at, Strength")]
    [DataRow("Vibration", "Starts at, Strength, Speed")]
    public void Only_the_sliders_that_matter_are_shown(string effect, string expected)
    {
        var (_, panel) = Open(new() { L2 = effect == "Off" ? Click : new() });
        Get<RadioButton>(panel, effect).IsChecked = true;

        var sliders = new[] { "Starts at", "Gives way at", "Strength", "Speed" }.Where(name => IsShown(Get<Slider>(panel, name)));
        Assert.AreEqual(expected, string.Join(", ", sliders));
    }

    [STATestMethod]
    public void Profiles_can_be_added_renamed_and_picked()
    {
        var (store, panel) = Open(new() { R = 7 });
        var (picker, name, delete) = (Get<ComboBox>(panel, "Profile"), Get<TextBox>(panel, "Name of this profile"), Get<Button>(panel, "Delete"));
        Assert.IsFalse(delete.IsEnabled);

        Press(Get<Button>(panel, "New"));
        Assert.AreEqual(new Profile { Name = "New profile", R = 7 }, store.Active);
        Assert.IsTrue(delete.IsEnabled);

        name.Text = " Default ";
        PressEnter(name);
        Assert.AreEqual("Default 2", name.Text);
        name.Text = "";
        Leave(name);
        Assert.AreEqual("Default 2", name.Text);
        CollectionAssert.AreEqual(new[] { "Default", "Default 2" }, picker.Items);

        picker.SelectedIndex = 0;
        Assert.AreEqual("Default", store.Active.Name);
        Assert.AreEqual("Default", name.Text);
        store.Remove();
        Assert.AreEqual("Default 2", picker.SelectedItem);
        Assert.IsFalse(delete.IsEnabled);
    }

    [STATestMethod]
    public void Test_and_apply_again_only_raise_their_events()
    {
        var (store, panel) = Open();
        var heard = "";
        panel.Buzz += () => heard += "buzz ";
        panel.ApplyAgain += () => heard += "again ";

        Press(Get<Button>(panel, "Test the vibration"));
        Press(Get<Button>(panel, "Apply again"));
        Assert.AreEqual("buzz again ", heard);
        Assert.IsTrue(store.Untouched);
    }

    [STATestMethod]
    public void What_is_being_typed_survives_a_change_somewhere_else()
    {
        // A slider changes before the box loses the focus, and only then does the box hand over its text.
        var (store, panel) = Open();
        FocusManager.SetIsFocusScope(panel, true);
        void Type(string name, string text)
        {
            FocusManager.SetFocusedElement(panel, Get<TextBox>(panel, name));
            Get<TextBox>(panel, name).Text = text;
        }

        Type("Name of this profile", "Racing");
        Get<Slider>(panel, "Vibration strength").Value = 7;
        Type("Color code, such as #0048FF", "#FF0000");
        Get<Slider>(panel, "Vibration strength").Value = 6;
        FocusManager.SetFocusedElement(panel, null);
        Assert.AreEqual(("Racing", "#FF0000", 6), (store.Active.Name, Color(store), store.Active.VibrationStrength));

        // A color slider is about the same thing, so the newer of the two wins.
        Type("Color code, such as #0048FF", "#00FF00");
        Get<Slider>(panel, "Brightness").Value = 40;
        FocusManager.SetFocusedElement(panel, null);
        Assert.AreEqual("#660000", Color(store));
    }

    [STATestMethod]
    public void A_preset_is_applied_even_if_the_profile_already_has_its_color()
    {
        var (store, panel) = Open();
        var applied = 0;
        panel.ApplyAgain += () => applied++;
        Press(Get<Button>(panel, "Blue"));
        Assert.AreEqual(1, applied);
        Press(Get<Button>(panel, "Red"));
        Assert.AreEqual((1, "#FF0000"), (applied, Color(store)));
    }

    [STATestMethod]
    public void The_wheel_scrolls_instead_of_switching_profiles()
    {
        var (store, panel) = Open();
        var scrolled = 0;
        panel.AddHandler(UIElement.MouseWheelEvent, new MouseWheelEventHandler((_, _) => scrolled++), handledEventsToo: true);
        var wheel = new MouseWheelEventArgs(Mouse.PrimaryDevice, 0, -120) { RoutedEvent = UIElement.PreviewMouseWheelEvent };
        Get<ComboBox>(panel, "Profile").RaiseEvent(wheel);
        Assert.AreEqual((true, 1), (wheel.Handled, scrolled));
    }

    [STATestMethod]
    public void Screen_readers_get_the_percentage_next_to_a_slider()
    {
        var (_, panel) = Open(new() { L2 = Click with { End = 6 } });
        Assert.AreEqual("70%", AutomationProperties.GetHelpText(Get<Slider>(panel, "Gives way at")));
    }

    [STATestMethod]
    public void Changes_are_saved_after_a_moment_without_disturbing_typing()
    {
        var (_, panel) = Open();
        Get<Slider>(panel, "Vibration strength").Value = 2;
        Assert.IsFalse(File.Exists(FilePath));

        var name = Get<TextBox>(panel, "Name of this profile");
        name.Text = "Half a na";
        var frame = new DispatcherFrame();
        var giveUp = DateTime.Now.AddSeconds(10);
        var poll = new DispatcherTimer(TimeSpan.FromMilliseconds(50), DispatcherPriority.Background,
            (_, _) => frame.Continue = !File.Exists(FilePath) && DateTime.Now < giveUp, Dispatcher.CurrentDispatcher);
        Dispatcher.PushFrame(frame);
        poll.Stop();

        Assert.AreEqual(2, new ProfileStore(FilePath).Active.VibrationStrength);
        Assert.AreEqual("Half a na", name.Text);
    }

    [STATestMethod, DataRow(false), DataRow(true)]
    public void A_problem_with_the_file_is_shown(bool dark)
    {
        File.WriteAllText(FilePath, "not a profile");
        var (store, panel) = Open();
        Snapshot.Save(panel, $"feel-problem-{(dark ? "dark" : "light")}", 380, 300, dark);

        var message = Snapshot.Inside(panel).OfType<TextBlock>().Single(text => text.Text == store.Problem);
        Assert.AreEqual(Visibility.Visible, message.Visibility);
    }

    [STATestMethod]
    public void Everything_you_can_use_has_an_accessible_name()
    {
        var (_, panel) = Open(new() { L2 = Click });
        var controls = Snapshot.Inside(panel).OfType<Control>().Where(control => control is ButtonBase or Selector or TextBox or Slider or ForceGraph).ToArray();
        Assert.IsNotEmpty(controls);
        foreach (var control in controls) Assert.AreNotEqual("", NameOf(control), control.ToString());
    }

    [STATestMethod, DataRow(false), DataRow(true)]
    public void Snapshots(bool dark)
    {
        void Save(string name, Profile? profile, string trigger = "L2", double width = 380, double height = 1020)
        {
            var (store, panel) = Open(profile, Path.Combine(_folder, name + ".json"));
            Get<RadioButton>(panel, trigger).IsChecked = true;
            Snapshot.Save(panel, $"feel-{name}-{(dark ? "dark" : "light")}", width, height, dark, () => panel.Update(Samples.Busy with { L2 = 200 }));
            Assert.AreEqual(profile == null, store.Untouched, "drawing it changes nothing");
            Assert.AreEqual(store.Active.Name, Get<TextBox>(panel, "Name of this profile").Text);
        }

        Save("default", null);
        Save("click-r2", new() { R = 255, G = 96, B = 0, PlayerLights = 0b00100, VibrationStrength = 4, R2 = Click }, "R2");
        Save("vibration-l2", new() { R = 128, G = 128, B = 128, PlayerLights = 0b01010, L2 = Shake });
        Save("long-name", new() { Name = "The one for racing in the rain, at night", L2 = new() { Mode = TriggerMode.Resistance, Strength = 3 } });
        Save("narrow", new() { L2 = Click }, width: 340);
        Save("short", new() { L2 = Click }, height: 500);
    }
}
