using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Threading;

namespace DualSenseUtility.Tests;

[TestClass, DoNotParallelize]
public class MainWindowTests
{
    // The room inside the window's frame, at the default and at the smallest size.
    static readonly Size Normal = new(1064, 621), Smallest = new(884, 541);

    [STATestMethod, DataRow(false), DataRow(true)]
    public void Nothing_connected(bool dark)
    {
        var window = Draw("nothing", Normal, dark, LinkStatus.Searching, false, null);
        Assert.AreEqual("No controller connected", Text(window, "MessageTitle"));
        Assert.IsFalse(Shows(window, "Battery"));
    }

    [STATestMethod, DataRow(false), DataRow(true)]
    public void Locked_by_another_program(bool dark)
    {
        var window = Draw("locked", Normal, dark, LinkStatus.Locked, false, null);
        Assert.AreEqual("Another program is holding the controller", Text(window, "MessageTitle"));
        Assert.IsFalse(Shows(window, "Battery"));
    }

    [STATestMethod, DataRow(false), DataRow(true)]
    public void Connected_by_Bluetooth(bool dark)
    {
        var window = Draw("bluetooth", Normal, dark, LinkStatus.Connected, true, Samples.Resting);
        Assert.AreEqual("Connected by Bluetooth", Text(window, "Connection"));
        Assert.AreEqual("Battery 65%", AutomationProperties.GetName((TextBlock)window.FindName("Battery")));
        Assert.IsFalse(Shows(window, "Message"));
    }

    [STATestMethod, DataRow(false), DataRow(true)]
    public void Charging_by_USB(bool dark)
    {
        var window = Draw("charging", Normal, dark, LinkStatus.Connected, false, Samples.Busy with { Battery = 45 });
        Assert.AreEqual("Connected by USB", Text(window, "Connection"));
        Assert.AreEqual("Battery 45%, charging", AutomationProperties.GetName((TextBlock)window.FindName("Battery")));
    }

    [STATestMethod, DataRow(false), DataRow(true)]
    public void Smallest_size(bool dark)
    {
        var window = Draw("smallest", Smallest, dark, LinkStatus.Searching, false, null);
        Assert.IsTrue(Shows(window, "Message"));
    }

    [STATestMethod, DataRow(false), DataRow(true)]
    public void The_info_button_tells_who_made_this(bool dark)
    {
        var window = Draw("about", Normal, dark, LinkStatus.Connected, false, Samples.Busy, window => ((Button)window.FindName("AboutButton")).RaiseEvent(new(ButtonBase.ClickEvent)));
        Assert.IsTrue(Shows(window, "About"));
        static string Words(IEnumerable<Inline> parts) => string.Concat(parts.Select(part => part is Span link ? Words(link.Inlines) : ((Run)part).Text));
        var lines = ((StackPanel)((Border)window.FindName("About")).Child).Children.Cast<TextBlock>().Select(line => Words(line.Inlines).Trim());
        var version = typeof(MainWindow).Assembly.GetName().Version!.ToString(3);
        Assert.AreEqual($"DualSense Utility {version} | Developed by Khryz Navarro | "
            + "3D model: Playstation 5 Dualsense by AHarmlessPotato, CC BY 4.0. The app moves and colors its parts.", string.Join(" | ", lines));
    }

    [STATestMethod]
    public void A_battery_error_shows_no_number()
    {
        var window = Draw("unknown", Normal, false, LinkStatus.Connected, false, Samples.Resting with { Battery = 0, Power = PowerState.Error });
        Assert.AreEqual("Battery unknown", AutomationProperties.GetName((TextBlock)window.FindName("Battery")));
    }

    [STATestMethod]
    public void Only_works_at_full_speed_while_it_can_be_seen()
    {
        using var link = new ControllerLink();
        var window = Create(link);
        Assert.IsTrue(link.Background);

        window.Show();
        window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
        Assert.IsFalse(link.Background);
        Assert.AreEqual("Not connected", Text(window, "Connection"));

        window.Hide();
        Assert.IsTrue(link.Background);
        window.Close();
    }

    [STATestMethod]
    public void Hiding_takes_the_focus_out_of_a_text_box()
    {
        // Or a profile's name that is still being typed would be lost: the box only takes it over when it loses the focus.
        using var link = new ControllerLink();
        var window = Create(link);
        var box = new TextBox();
        window.Content = box;
        window.Show();
        FocusManager.SetFocusedElement(window, box);
        Assert.IsTrue(box.IsFocused);

        window.Hide();
        Assert.IsFalse(box.IsFocused);
        window.Close();
    }

    static MainWindow Create(ControllerLink link) =>
        new(link, new ProfileStore(Path.GetRandomFileName())) { Left = -20000, ShowActivated = false, ShowInTaskbar = false };

    static MainWindow Draw(string name, Size size, bool dark, LinkStatus status, bool bluetooth, InputState? state, Action<MainWindow>? then = null)
    {
        using var link = new ControllerLink();
        var window = Create(link);
        var content = (FrameworkElement)window.Content;
        window.Content = null;
        Snapshot.Save(content, $"window-{name}-{(dark ? "dark" : "light")}", size.Width, size.Height, dark,
            () => { window.Update(status, bluetooth, state, state is null ? Buttons.None : Samples.SomeSeen); then?.Invoke(window); });
        window.Close();
        return window;
    }

    static string Text(MainWindow window, string name) => ((TextBlock)window.FindName(name)).Text;

    static bool Shows(MainWindow window, string name) => ((UIElement)window.FindName(name)).Visibility == Visibility.Visible;
}
