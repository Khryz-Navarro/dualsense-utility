using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

namespace DualSenseUtility;

/// <summary>The battery icon next to the clock, its menu and the low battery warning.</summary>
public sealed class TrayIcon : IDisposable
{
    readonly Forms.NotifyIcon icon = new();
    InputState? state;
    (int? Level, bool Charging, bool LightTaskbar)? shown;
    nint handle;

    public event Action? OpenClicked;
    public event Action? ExitClicked;

    public TrayIcon()
    {
        var autostart = new Forms.ToolStripMenuItem("Start with Windows") { CheckOnClick = true };
        autostart.Click += (_, _) => Autostart.Enabled = autostart.Checked;

        var menu = icon.ContextMenuStrip = new Forms.ContextMenuStrip();
        menu.Items.Add("Open", null, (_, _) => OpenClicked?.Invoke());
        menu.Items.Add(autostart);
        menu.Items.Add("Exit", null, (_, _) => ExitClicked?.Invoke());
        menu.Opening += (_, _) =>
        {
            autostart.Checked = Autostart.Enabled;
            Forms.Application.SetColorMode(Forms.SystemColorMode.System); // Light or dark may have changed since the last time.
        };

        icon.MouseClick += (_, e) => { if (e.Button == Forms.MouseButtons.Left) OpenClicked?.Invoke(); };
        SystemEvents.UserPreferenceChanged += OnPreferenceChanged;
        Update(null);
        icon.Visible = true;
    }

    /// <summary>For example "Battery 65%, charging".</summary>
    public static string Describe(string name, InputState state) => state.Power switch
    {
        PowerState.Error => "Battery unknown",
        PowerState.Charging => $"{name} {state.Battery}%, charging",
        PowerState.Full => $"{name} {state.Battery}%, full",
        _ => $"{name} {state.Battery}%",
    };

    public void Update(InputState? state)
    {
        this.state = state;
        icon.Text = state is null ? "No controller connected" : Describe("Controller battery", state);

        // The taskbar has its own light or dark setting, apart from the one for apps.
        var lightTaskbar = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "SystemUsesLightTheme", 0) is 1;
        int? level = state is null or { Power: PowerState.Error } ? null : state.Battery;
        var charging = state?.Power == PowerState.Charging;
        if (shown == (level, charging, lightTaskbar)) return;
        shown = (level, charging, lightTaskbar);

        using var picture = Draw(Forms.SystemInformation.SmallIconSize.Width, level, charging, lightTaskbar);
        var old = handle;
        handle = picture.GetHicon();
        icon.Icon = Icon.FromHandle(handle);
        DestroyIcon(old);
    }

    public void Notify(string title, string text) => icon.ShowBalloonTip(0, title, text, Forms.ToolTipIcon.None);

    /// <summary>A battery that stands upright, so that nobody takes it for the laptop's own. Without a level it is an empty outline.</summary>
    public static Bitmap Draw(int size, int? level, bool charging, bool lightTaskbar)
    {
        int Px(int sixteenths) => (int)Math.Round(sixteenths * size / 16.0);

        var low = level <= BatteryAlert.Low && !charging;
        var picture = new Bitmap(size, size);
        using var g = Graphics.FromImage(picture);
        using var ink = new SolidBrush(low ? Color.FromArgb(232, 54, 43) : lightTaskbar ? Color.Black : Color.White);

        // While charging, the battery moves to the left to make room for the bolt.
        int line = Px(1), top = Px(2), left = charging ? 0 : Px(3), width = charging ? Px(8) : size - 2 * left;
        var body = new Rectangle(left, top, width, size - top);
        var inside = Rectangle.Inflate(body, -line, -line);
        var shoulder = (width - Px(4)) / 2;

        if (!low) g.ExcludeClip(inside);
        g.FillRectangle(ink, left + shoulder, 0, width - 2 * shoulder, top);
        g.FillRectangle(ink, body with { X = inside.X, Width = inside.Width });
        g.FillRectangle(ink, body with { Y = inside.Y, Height = inside.Height });
        g.ResetClip();

        if (low)
        {
            // An exclamation mark, because color alone is not enough.
            g.FillRectangle(Brushes.White, Px(7), Px(4), size - 2 * Px(7), Px(6));
            g.FillRectangle(Brushes.White, Px(7), Px(12), size - 2 * Px(7), Px(2));
        }
        else if (level is { } percent)
        {
            inside.Inflate(-line, -line);
            var filled = Math.Max(line, inside.Height * percent / 100);
            g.FillRectangle(ink, inside with { Y = inside.Bottom - filled, Height = filled });
        }

        if (charging)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.ScaleTransform(size / 16f, size / 16f);
            g.FillPolygon(ink, [new Point(12, 2), new(9, 10), new(12, 10), new(11, 16), new(16, 8), new(13, 8), new(15, 2)]);
        }
        return picture;
    }

    // This comes for every kind of setting; Update only redraws when the taskbar's theme was one of them.
    void OnPreferenceChanged(object sender, UserPreferenceChangedEventArgs e) => Update(state);

    public void Dispose()
    {
        SystemEvents.UserPreferenceChanged -= OnPreferenceChanged;
        icon.Dispose();
        DestroyIcon(handle);
    }

    [DllImport("user32.dll")]
    static extern bool DestroyIcon(nint icon);
}
