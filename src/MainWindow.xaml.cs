using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Navigation;

namespace DualSenseUtility;

public partial class MainWindow : Window
{
    // Battery pictures in Windows' symbol font, from empty to full.
    const string Levels = "\uE850\uE851\uE852\uE853\uE854\uE855\uE856\uE857\uE858\uE859\uE83F";
    const string ChargingLevels = "\uE85A\uE85B\uE85C\uE85D\uE85E\uE85F\uE860\uE861\uE862\uE83E\uEA93";

    readonly ControllerLink link;
    readonly ProfileStore store;
    InputState? shown;
    bool stale = true;

    public MainWindow(ControllerLink link, ProfileStore store)
    {
        (this.link, this.store) = (link, store);
        InitializeComponent();
        // A small screen with large scaling has less room than the default size.
        (Width, Height) = (Math.Min(Width, SystemParameters.WorkArea.Width), Math.Min(Height, SystemParameters.WorkArea.Height));

        Feel.Store = store;
        Feel.Buzz += link.Buzz;
        Feel.ApplyAgain += () => { store.Confirm(); link.Resend(); };
        Test.StartOver += () => { link.ResetSeen(); stale = true; };

        // Everything on screen that can change while the reading stays the same.
        link.Changed += () => stale = true;
        store.Changed += () => stale = true;
        Tabs.SelectionChanged += (_, _) => stale = true;

        AboutTitle.Text = $"DualSense Utility {typeof(MainWindow).Assembly.GetName().Version!.ToString(3)}";
        PreviewMouseDown += (_, _) => { if (!About.IsMouseOver && !AboutButton.IsMouseOver) About.Visibility = Visibility.Collapsed; };
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) About.Visibility = Visibility.Collapsed; };

        IsVisibleChanged += (_, _) => FollowVisibility();
        StateChanged += (_, _) => FollowVisibility();
        FollowVisibility();

        // The handle is made now, even if the window stays hidden: only real windows hear about new devices.
        HwndSource.FromHwnd(new WindowInteropHelper(this).EnsureHandle()).AddHook(OnMessage);
    }

    /// <summary>Shows one reading. Public so that the tests can draw the window without a controller.</summary>
    public void Update(LinkStatus status, bool bluetooth, InputState? state, Buttons seen)
    {
        var connected = status == LinkStatus.Connected;
        Connection.Text = !connected ? "Not connected" : bluetooth ? "Connected by Bluetooth" : "Connected by USB";

        Battery.Visibility = state is null ? Visibility.Collapsed : Visibility.Visible;
        if (state is not null)
        {
            var level = state.Power == PowerState.Error ? 0 : (state.Battery + 5) / 10;
            BatteryShape.Text = (state.Power == PowerState.Charging ? ChargingLevels : Levels).Substring(level, 1);
            BatteryText.Text = TrayIcon.Describe("Battery", state);
            AutomationProperties.SetName(Battery, BatteryText.Text); // Screen readers cannot say the picture.
        }

        Message.Visibility = connected ? Visibility.Collapsed : Visibility.Visible;
        (MessageTitle.Text, MessageText.Text) = status == LinkStatus.Locked
            ? ("Another program is holding the controller", "Close programs such as DS4Windows and it connects by itself.")
            : ("No controller connected", "Plug in the USB cable, or press the PS button if it is already paired with this PC.");

        Controller.Update(state, store.Active);
        if (TestTab.IsSelected) Test.Update(state, seen);
        else if (DriftTab.IsSelected) Drift.Update(state, Stopwatch.GetElapsedTime(0));
        else Feel.Update(state);
    }

    void About_Clicked(object sender, RoutedEventArgs e) => About.Visibility = About.IsVisible ? Visibility.Collapsed : Visibility.Visible;

    void Link_Clicked(object sender, RequestNavigateEventArgs e) => Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true });

    // WPF draws nonstop as long as anyone listens to Rendering, so this only listens while there is something to see.
    void FollowVisibility()
    {
        link.Background = !IsVisible || WindowState == WindowState.Minimized;
        CompositionTarget.Rendering -= OnFrame;
        if (!link.Background) CompositionTarget.Rendering += OnFrame;

        // A text box only takes over what was typed when it loses the focus, and hiding the window alone does not do that.
        if (!IsVisible) FocusManager.SetFocusedElement(this, null);
    }

    void OnFrame(object? sender, EventArgs e)
    {
        var state = link.State;
        if (!stale && ReferenceEquals(state, shown)) return;
        (stale, shown) = (false, state);
        Update(link.Status, link.Bluetooth, state, link.Seen);
    }

    nint OnMessage(nint window, int message, nint wParam, nint lParam, ref bool handled)
    {
        const int WM_DEVICECHANGE = 0x0219, DBT_DEVNODES_CHANGED = 0x0007;
        if (message == WM_DEVICECHANGE && wParam == DBT_DEVNODES_CHANGED) link.Wake();
        return 0;
    }
}
