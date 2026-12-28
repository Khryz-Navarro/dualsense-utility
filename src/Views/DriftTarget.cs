using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace DualSenseUtility;

/// <summary>The middle of one stick's travel, magnified: a dot for each resting spot and a circle around where the stick is now.</summary>
public sealed class DriftTarget : Canvas
{
    // The distance from the center that the outer edge stands for.
    const double Reach = 0.20;

    // Properties, so that a switch between light and dark draws the target again.
    static readonly DependencyProperty Fill = ThemeBrush("ControlFillColorDefaultBrush");
    static readonly DependencyProperty Ring = ThemeBrush("ControlStrongStrokeColorDisabledBrush");
    static readonly DependencyProperty Cross = ThemeBrush("ControlStrongStrokeColorDefaultBrush");
    static readonly DependencyProperty Dot = ThemeBrush("TextFillColorPrimaryBrush");

    static DependencyProperty ThemeBrush(string key) => DependencyProperty.Register(key, typeof(Brush), typeof(DriftTarget),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    // A shape of its own: it moves with every frame, while the rest is only drawn again for a new spot.
    readonly Ellipse marker = new() { Width = 20, Height = 20, StrokeThickness = 2, Visibility = Visibility.Hidden };
    readonly TranslateTransform move = new();
    IReadOnlyList<(double X, double Y)> rests = [];
    int drawn;

    public DriftTarget()
    {
        MaxWidth = 165;
        foreach (var brush in new[] { Fill, Ring, Cross, Dot }) SetResourceReference(brush, brush.Name);
        marker.SetResourceReference(Shape.StrokeProperty, "AccentFillColorDefaultBrush");
        marker.RenderTransform = move;
        Children.Add(marker);
    }

    /// <summary>A null live position means nothing is connected.</summary>
    public void Update(IReadOnlyList<(double X, double Y)> rests, Stick? live)
    {
        marker.Visibility = live is null ? Visibility.Hidden : Visibility.Visible;
        if (live is { } stick)
        {
            var at = Place(DriftMeter.Position(stick));
            (move.X, move.Y) = (at.X - 10, at.Y - 10);
        }
        if (rests.Count == drawn) return;
        (this.rests, drawn) = (rests, rests.Count);
        InvalidateVisual();
    }

    // Anything further out than the edge goes on the edge.
    Point Place((double X, double Y) spot)
    {
        var radius = ActualWidth / 2;
        return new Point(radius, radius) + new Vector(spot.X, spot.Y) * radius / Math.Max(Reach, double.Hypot(spot.X, spot.Y));
    }

    protected override Size MeasureOverride(Size available)
    {
        base.MeasureOverride(available);
        return new(available.Width, available.Width);
    }

    protected override void OnRender(DrawingContext drawing)
    {
        var radius = ActualWidth / 2;
        var center = Place((0, 0));
        var ring = new Pen((Brush)GetValue(Ring), 1);
        var cross = new Pen((Brush)GetValue(Cross), 1);

        Circle((Brush)GetValue(Fill), ring, center, radius);
        Circle(null, ring, center, radius * DriftMeter.StrongAbove / Reach);
        Circle(null, ring, center, radius * DriftMeter.GoodBelow / Reach);
        // Snaps the thin lines to whole pixels, or they blur.
        drawing.PushGuidelineSet(new([center.X - 0.5, center.X + 0.5], [center.Y - 0.5, center.Y + 0.5]));
        drawing.DrawLine(cross, center - new Vector(6, 0), center + new Vector(6, 0));
        drawing.DrawLine(cross, center - new Vector(0, 6), center + new Vector(0, 6));
        drawing.Pop();
        foreach (var spot in rests) Circle((Brush)GetValue(Dot), null, Place(spot), 2.5);

        void Circle(Brush? fill, Pen? pen, Point at, double size) => drawing.DrawEllipse(fill, pen, at, size, size);
    }

    // Without this, screen readers skip the drawing and its name.
    protected override AutomationPeer OnCreateAutomationPeer() => new ImagePeer(this);

    sealed class ImagePeer(DriftTarget target) : FrameworkElementAutomationPeer(target)
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Image;
    }
}
