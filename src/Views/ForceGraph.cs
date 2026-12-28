using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Media;

namespace DualSenseUtility;

/// <summary>
/// How strongly a trigger pushes back along its travel, from released (left) to fully pressed (right).
/// Background paints the ten zones, Foreground the force and BorderBrush the marker at the finger.
/// </summary>
public sealed class ForceGraph : Control
{
    const int Zones = 10;

    public ForceGraph()
    {
        Focusable = false;
        AutomationProperties.SetName(this, InWords(Setting));
    }

    public TriggerSetting Setting
    {
        get;
        set
        {
            if (value == field) return;
            field = value;
            AutomationProperties.SetName(this, InWords(value));
            InvalidateVisual();
        }
    } = new();

    /// <summary>The trigger's position, 0 to 255, or null when nothing is connected.</summary>
    public byte? Finger
    {
        get;
        set
        {
            if (value == field) return;
            field = value;
            InvalidateVisual();
        }
    }

    static string InWords(TriggerSetting trigger)
    {
        var from = $"from {trigger.Start * 10}% of the way down";
        var strength = $"at {trigger.Strength * 100 / 8}% strength";
        return trigger.Mode switch
        {
            TriggerMode.Resistance => $"Resistance: pushes back {from}, {strength}",
            TriggerMode.Click => $"Click: pushes back {from}, {strength}, then gives way at {(trigger.End + 1) * 10}%",
            TriggerMode.Vibration => $"Vibration: shakes {from}, {strength}, {trigger.Frequency} times a second",
            _ => "Off: the trigger moves freely",
        };
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new FrameworkElementAutomationPeer(this);

    protected override void OnRender(DrawingContext drawing)
    {
        double width = ActualWidth, height = ActualHeight, zone = width / Zones;

        var zones = new GeometryGroup();
        for (var i = 0; i < Zones; i++)
            zones.Children.Add(new RectangleGeometry(new(new Point(Math.Round(i * zone) + 1, 0), new Point(Math.Round((i + 1) * zone) - 1, height)), 2, 2));

        Geometry visible = zones;
        var finger = 1 + (width - 2) * (Finger ?? 0) / 255;
        if (Finger != null)
        {
            // A gap on both sides keeps the marker readable on every color.
            visible = new CombinedGeometry(GeometryCombineMode.Exclude, zones, new RectangleGeometry(new(finger - 3, 0, 6, height)));
            drawing.DrawRectangle(BorderBrush, null, new(finger - 1, 0, 2, height));
        }
        drawing.PushClip(visible);
        drawing.DrawRectangle(Background, null, new(0, 0, width, height));
        drawing.DrawGeometry(Foreground, null, Force(zone, height));
        drawing.Pop();
    }

    Geometry Force(double zone, double height)
    {
        var start = Setting.Start * zone;
        var top = height - height * Setting.Strength / 8;
        var shape = new StreamGeometry();
        using var pen = shape.Open();
        pen.BeginFigure(new(start, height), isFilled: true, isClosed: true);
        switch (Setting.Mode)
        {
            case TriggerMode.Resistance:
                pen.LineTo(new(start, top), false, false);
                pen.LineTo(new(Zones * zone, top), false, false);
                pen.LineTo(new(Zones * zone, height), false, false);
                break;
            case TriggerMode.Click:
                var end = (Setting.End + 1) * zone;
                pen.BezierTo(new(start + (end - start) * 0.3, height - (height - top) * 0.6), new(start + (end - start) * 0.6, top), new(end, top), false, false);
                pen.LineTo(new(end, height), false, false);
                break;
            case TriggerMode.Vibration:
                var tooth = zone / (1 + Setting.Frequency / 15.0);
                for (var x = start; x < Zones * zone; x += tooth)
                {
                    pen.LineTo(new(x, top + (height - top) * 0.3), false, false);
                    pen.LineTo(new(x + tooth / 2, top), false, false);
                }
                pen.LineTo(new(Zones * zone, height), false, false);
                break;
        }
        return shape;
    }
}
