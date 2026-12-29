using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace DualSenseUtility.Tests;

/// <summary>Draws a view with the app's theme and saves it as tests/snapshots/{name}.png, to be looked at.</summary>
static class Snapshot
{
    static readonly string Folder = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../snapshots"));

    /// <summary>Everything in a view, at any depth.</summary>
    public static IEnumerable<DependencyObject> Inside(DependencyObject root) =>
        LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>().SelectMany(child => Inside(child).Prepend(child));

    /// <summary>Call from an [STATestMethod]. afterLoad runs once the view is on screen, for example to call Update.</summary>
    public static void Save(FrameworkElement view, string name, double width, double height, bool dark, Action? afterLoad = null)
    {
        var page = new Border { Background = new SolidColorBrush(dark ? Color.FromRgb(32, 32, 32) : Color.FromRgb(243, 243, 243)), Child = view };
        var window = new Window
        {
            Content = page, Width = width, Height = height, Left = -20000, Top = 0,
            WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, ShowActivated = false,
            ThemeMode = dark ? ThemeMode.Dark : ThemeMode.Light,
        };
        window.Show();
        try
        {
            afterLoad?.Invoke();
            window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
            var image = new RenderTargetBitmap((int)page.ActualWidth, (int)page.ActualHeight, 96, 96, PixelFormats.Pbgra32);
            image.Render(page);
            var png = new PngBitmapEncoder { Frames = { BitmapFrame.Create(image) } };
            Directory.CreateDirectory(Folder);
            using var file = File.Create(Path.Combine(Folder, name + ".png"));
            png.Save(file);
        }
        finally { window.Close(); }
    }
}
