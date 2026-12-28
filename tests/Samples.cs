using System.Numerics;

namespace DualSenseUtility.Tests;

/// <summary>Made-up readings for drawing the views without a controller.</summary>
static class Samples
{
    public static readonly InputState Resting = new(
        new(128, 127), new(129, 128), 0, 0, Buttons.None,
        default, default, new(0.1f, -0.2f, 0), new(0.02f, 0.98f, 0.19f),
        65, PowerState.Discharging, 50_000_000);

    public static readonly InputState Busy = Resting with
    {
        Left = new(40, 200), Right = new(235, 128), L2 = 255, R2 = 128,
        Buttons = Buttons.Cross | Buttons.DpadUp | Buttons.L1 | Buttons.L2 | Buttons.R2 | Buttons.R3 | Buttons.Options,
        Touch1 = new(true, 480, 300), Touch2 = new(true, 1500, 800),
        Gyro = new(120, -45, 8), Accel = new(0.4f, 0.7f, -0.6f), Battery = 100, Power = PowerState.Charging,
    };

    public const Buttons SomeSeen = Buttons.Cross | Buttons.Circle | Buttons.DpadUp | Buttons.L1 | Buttons.L2;
}
