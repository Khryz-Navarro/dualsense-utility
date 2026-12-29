using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Threading;

namespace DualSenseUtility;

public partial class App : Application
{
    Mutex? onlyCopy; // A field, because the garbage collector would let go of a local one.

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var inTray = e.Args.Contains("--tray");

        // The event is made before the mutex, so that a second copy never signals into the void.
        var showRequest = new EventWaitHandle(false, EventResetMode.AutoReset, "DualSenseUtility.Show");
        onlyCopy = new Mutex(false, "DualSenseUtility", out var first);
        if (!first)
        {
            if (!inTray)
            {
                AllowSetForegroundWindow(-1); // Only the program the user just started may bring a window to the front, so pass that on.
                showRequest.Set();
            }
            Shutdown();
            return;
        }

        // The 3D model takes a third of a second to load. This way it is ready together with the window.
        if (!inTray) Task.Run(() => ControllerModel.Pieces.Count);

        var store = new ProfileStore(ProfileStore.DefaultPath);
        var link = new ControllerLink { Profile = store.Untouched ? null : store.Active };
        var window = new MainWindow(link, store);
        var tray = new TrayIcon();
        var alert = new BatteryAlert();
        bool quitting = false, toldAboutTray = false;

        store.Changed += () => link.Profile = store.Active;
        link.Changed += () => tray.Update(link.State);
        window.Closing += (_, closing) =>
        {
            if (quitting) return;
            closing.Cancel = true;
            window.Hide();
            if (!toldAboutTray) tray.Notify("DualSense Utility is still running", "It watches the battery from its icon next to the clock. To exit, right-click that icon.");
            toldAboutTray = true;
        };
        tray.OpenClicked += Open;
        tray.ExitClicked += Quit;
        SessionEnding += (_, _) => Quit(); // Windows can end the program right after this event, so OnExit would be too late.
        ThreadPool.RegisterWaitForSingleObject(showRequest, (_, _) => Dispatcher.InvokeAsync(Open), null, Timeout.Infinite, executeOnlyOnce: false);
        _ = new DispatcherTimer(TimeSpan.FromSeconds(10), DispatcherPriority.Background, (_, _) => CheckBattery(), Dispatcher);

        link.Start();
        if (!inTray) Open();

        void Open()
        {
            window.Show();
            if (window.WindowState == WindowState.Minimized) SystemCommands.RestoreWindow(window);
            window.Activate();
        }

        void CheckBattery()
        {
            if (link.State is { } state && alert.Update(state.Battery, state.Power))
                tray.Notify("Controller battery is low", $"About {state.Battery}% left. Plug it in soon.");
        }

        void Quit()
        {
            if (quitting) return;
            quitting = true;
            window.Hide(); // Before saving, because this also takes over what is still being typed.
            store.Save();
            tray.Dispose();
            link.Dispose();
            Shutdown();
        }
    }

    [DllImport("user32.dll")]
    static extern bool AllowSetForegroundWindow(int processId);
}
