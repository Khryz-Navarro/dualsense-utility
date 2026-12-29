using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using System.Windows.Shapes;

namespace DualSenseUtility;

/// <summary>The live 3D model of the controller. All places are in the model's own numbers, see ControllerModel.</summary>
public partial class ControllerView : UserControl
{
    // Where each button is in the model, and which way from there its check mark goes.
    static readonly (Buttons Button, Point3D Place, Vector Mark)[] Places =
    [
        (Buttons.DpadUp, new(-0.62, 0.38, 0.28), new(0, 0.12)),
        (Buttons.DpadRight, new(-0.52, 0.27, 0.28), new(0.12, 0)),
        (Buttons.DpadDown, new(-0.63, 0.18, 0.28), new(0, -0.12)),
        (Buttons.DpadLeft, new(-0.72, 0.28, 0.28), new(-0.12, 0)),
        (Buttons.Triangle, new(0.62, 0.42, 0.30), new(0, 0.10)),
        (Buttons.Circle, new(0.77, 0.28, 0.29), new(0, -0.10)),
        (Buttons.Cross, new(0.62, 0.13, 0.29), new(0, -0.10)),
        (Buttons.Square, new(0.48, 0.28, 0.31), new(0, -0.10)),
        (Buttons.L1, new(-0.62, 0.58, 0.12), new(-0.20, 0)),
        (Buttons.R1, new(0.62, 0.58, 0.12), new(0.20, 0)),
        (Buttons.L2, new(-0.61, 0.53, -0.12), new(-0.19, 0.06)),
        (Buttons.R2, new(0.61, 0.53, -0.12), new(0.19, 0.06)),
        (Buttons.Create, new(-0.47, 0.49, 0.29), new(-0.07, 0)),
        (Buttons.Options, new(0.47, 0.49, 0.29), new(0.07, 0)),
        (Buttons.L3, new(-0.32, 0, 0.36), new(0, -0.20)),
        (Buttons.R3, new(0.32, 0, 0.36), new(0, -0.20)),
        (Buttons.PS, new(0, 0.01, 0.25), new(0.11, 0)),
        (Buttons.Touchpad, new(0, 0.42, 0.25), new(0.33, 0.14)),
        (Buttons.Mute, new(0, -0.10, 0.22), new(0.09, 0)),
    ];

    static readonly InputState Idle = new(
        new(128, 128), new(128, 128), 0, 0, Buttons.None, default, default, default, default, 0, PowerState.Discharging, 0);

    /// <summary>Built by the first Update, so that an app that stays in the tray never loads the model.</summary>
    List<Part>? _parts;

    readonly EmissiveMaterial _light = new();

    public ControllerView() => InitializeComponent();

    /// <summary>Called for every frame. A null state means nothing is connected; seen marks the buttons that already worked.</summary>
    public void Update(InputState? state, Buttons seen, Profile profile)
    {
        _parts ??= Build();
        Picture.Opacity = state is null ? 0.4 : 1;

        _light.Color = state is null ? Colors.Black : Color.FromRgb(profile.R, profile.G, profile.B);
        // The glow around it fades with the brightness.
        byte light = state is null ? (byte)0 : Math.Max(profile.R, Math.Max(profile.G, profile.B));
        byte Full(byte channel) => (byte)(light == 0 ? 0 : channel * 255 / light);
        ((SolidColorBrush)Resources["LightBar"]).Color = Color.FromArgb(light, Full(profile.R), Full(profile.G), Full(profile.B));
        for (int i = 0; i < PlayerLights.Children.Count; i++)
            PlayerLights.Children[i].Opacity = state is not null && (profile.PlayerLights >> i & 1) == 1 ? 1 : 0.2;

        state ??= Idle;
        foreach (var part in _parts)
        {
            part.Press(part.Button switch
            {
                Buttons.L2 => state.L2 / 255.0,
                Buttons.R2 => state.R2 / 255.0,
                _ => state.Buttons.HasFlag(part.Button) ? 1 : 0,
            });
            if (part.Button == Buttons.L3) part.Tilt(state.Left);
            if (part.Button == Buttons.R3) part.Tilt(state.Right);
            part.Mark.Visibility = seen.HasFlag(part.Button) ? Visibility.Visible : Visibility.Hidden;
        }
        Show(Finger1, state.Touch1);
        Show(Finger2, state.Touch2);
    }

    List<Part> Build()
    {
        var parts = Places.Select(place => new Part(place.Button, place.Place, new Path { Style = (Style)Resources["Mark"] })).ToList();
        for (int i = 0; i < parts.Count; i++)
        {
            Marks.Children.Add(parts[i].Mark);
            PutAt(parts[i].Mark, Places[i].Place + new Vector3D(Places[i].Mark.X, Places[i].Mark.Y, 0.03));
        }
        var lightBar = ControllerModel.Pieces.MinBy(piece => (piece.Center - new Point3D(0, 0.40, 0.24)).Length);
        foreach (var piece in ControllerModel.Pieces)
        {
            var material = new MaterialGroup { Children = { new DiffuseMaterial(piece.Surface), new SpecularMaterial(new SolidColorBrush(Color.FromRgb(38, 38, 40)), 18) } };
            var model = new GeometryModel3D(piece.Mesh, material);
            var nearest = parts.MinBy(part => (part.Place - piece.Center).Length)!;
            if (piece == lightBar)
            {
                _light.Brush = ControllerModel.LightBar;
                material.Children.Add(_light);
            }
            else if ((nearest.Place - piece.Center).Length < 0.045) nearest.Add(model);
            Scene.Children.Add(model);
        }
        // The model is hollow. Around a tilted stick, the camera sees a black disc instead of the inside.
        foreach (double x in new[] { -0.32, 0.32 })
        {
            var middle = new Point3D(x, 0, 0.32) + Eye.LookDirection * 0.12;
            var rim = Enumerable.Range(0, 16).Select(i => i * Math.PI / 8).Select(a => middle + new Vector3D(0.125 * Math.Cos(a), 0, 0) + Up * 0.105 * Math.Sin(a));
            var disc = new MeshGeometry3D { Positions = new(rim), TriangleIndices = new(Enumerable.Range(1, 14).SelectMany(i => new[] { 0, i, i + 1 })) };
            Scene.Children.Add(new GeometryModel3D(disc, new DiffuseMaterial(Brushes.Black)));
        }
        for (int i = 0; i < PlayerLights.Children.Count; i++) PutAt(PlayerLights.Children[i], new((i - 2) * 0.055, 0.195, 0.31));
        foreach (var point in new Point3D[] { new(0.34, 0.24, 0.31), new(0.36, 0.32, 0.31), new(0.38, 0.41, 0.30), new(0.40, 0.49, 0.29), new(0.41, 0.55, 0.27) })
        {
            RightStrip.Points.Add(OnScreen(point));
            LeftStrip.Points.Add(OnScreen(new(-point.X, point.Y, point.Z)));
        }
        return parts;
    }

    /// <summary>The camera's own up. It is level, so its right is the model's.</summary>
    Vector3D Up => Vector3D.CrossProduct(new(1, 0, 0), Eye.LookDirection);

    /// <summary>Where the camera sees a place in the model.</summary>
    Point OnScreen(Point3D place)
    {
        var from = place - Eye.Position;
        double scale = Picture.Width / 2 / Math.Tan(Eye.FieldOfView * Math.PI / 360) / Vector3D.DotProduct(from, Eye.LookDirection);
        return new(Picture.Width / 2 + scale * from.X, Picture.Height / 2 - scale * Vector3D.DotProduct(from, Up));
    }

    void PutAt(UIElement item, Point3D place)
    {
        var point = OnScreen(place);
        Canvas.SetLeft(item, point.X);
        Canvas.SetTop(item, point.Y);
    }

    void Show(UIElement finger, Touch touch)
    {
        finger.Visibility = touch.Active ? Visibility.Visible : Visibility.Hidden;
        // The touchpad is flat at the bottom and bends back at the top.
        double y = 0.61 - touch.Y * 0.37 / 1079;
        PutAt(finger, new((touch.X / 1919.0 - 0.5) * 0.58, y, 0.312 - 1.3 * Math.Pow(Math.Max(0, y - 0.41), 2)));
    }

    /// <summary>One button, trigger or stick of the model.</summary>
    sealed class Part(Buttons button, Point3D place, Path mark)
    {
        readonly SolidColorBrush _coat = new() { Opacity = 0 };
        readonly AxisAngleRotation3D _turn = new(new(1, 0, 0), 0);
        readonly TranslateTransform3D _push = new();
        double _pressed;
        Stick _tilt = new(128, 128);

        public Buttons Button => button;
        public Point3D Place => place;
        public Path Mark => mark;

        public void Add(GeometryModel3D piece)
        {
            ((MaterialGroup)piece.Material).Children.Add(new DiffuseMaterial(_coat));
            // A trigger turns around its front edge and a stick around a point inside the controller.
            var hinge = button is Buttons.L2 or Buttons.R2 ? new Point3D(0, 0.62, 0) : new(place.X, place.Y, 0.2);
            piece.Transform = new Transform3DGroup { Children = { new RotateTransform3D(_turn, hinge), _push } };
        }

        /// <summary>From 0, released, to 1, all the way down. The part moves and gets a coat of Windows' accent color.</summary>
        public void Press(double amount)
        {
            if (amount == _pressed) return;
            _pressed = amount;
            if (button is Buttons.L2 or Buttons.R2) _turn.Angle = -14 * amount;
            else if (button is Buttons.L1 or Buttons.R1) _push.OffsetY = -0.02 * amount;
            else _push.OffsetZ = -0.01 * amount;
            _coat.Color = SystemColors.AccentColor;
            _coat.Opacity = 0.8 * amount;
        }

        public void Tilt(Stick stick)
        {
            // A resting stick flickers by one step. That is too little to see, but would draw the whole model again each time.
            if (Math.Abs(stick.X - _tilt.X) <= 1 && Math.Abs(stick.Y - _tilt.Y) <= 1) return;
            _tilt = stick;
            var (x, y) = ((stick.X - 127.5) / 127.5, (stick.Y - 127.5) / 127.5);
            _turn.Axis = new(y, x, 0.001); // never without a direction
            _turn.Angle = 20 * Math.Min(1, double.Hypot(x, y));
        }
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new ImagePeer(this);

    /// <summary>Screen readers get one named picture; the Test panel says the rest in text.</summary>
    sealed class ImagePeer(ControllerView view) : UserControlAutomationPeer(view)
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Image;
        protected override List<AutomationPeer>? GetChildrenCore() => null;
    }
}
