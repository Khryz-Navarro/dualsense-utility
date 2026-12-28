using Microsoft.Win32;

namespace DualSenseUtility;

/// <summary>"Start with Windows", through the current user's Run key.</summary>
public static class Autostart
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run", Name = "DualSenseUtility";

    static string Command => $"\"{Environment.ProcessPath}\" --tray";

    /// <summary>False as well when the entry starts a copy of this program in another place.</summary>
    public static bool Enabled
    {
        get
        {
            using var run = Registry.CurrentUser.OpenSubKey(RunKey);
            return Command.Equals(run?.GetValue(Name) as string, StringComparison.OrdinalIgnoreCase);
        }
        set
        {
            using var run = Registry.CurrentUser.CreateSubKey(RunKey);
            if (value) run.SetValue(Name, Command);
            else run.DeleteValue(Name, throwOnMissingValue: false);
        }
    }
}
