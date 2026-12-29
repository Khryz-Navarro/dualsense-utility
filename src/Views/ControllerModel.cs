using System.IO;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;

namespace DualSenseUtility;

/// <summary>
/// The model in model/playstation-5-dualsense.glb, cut into loose pieces such as one button or one stick. It is 2 wide, and
/// X points to the right, Y up and Z towards the viewer. Everything is frozen, so that every view can share it.
/// </summary>
static class ControllerModel
{
    public sealed record Piece(MeshGeometry3D Mesh, Point3D Center, ImageBrush Surface);

    /// <summary>From back to front, or the clear caps would hide the symbols under them.</summary>
    public static IReadOnlyList<Piece> Pieces { get; }

    /// <summary>White where the light bar shines.</summary>
    public static ImageBrush LightBar { get; }

    static ControllerModel()
    {
        using var stream = typeof(ControllerModel).Assembly.GetManifestResourceStream("controller.glb")!;
        var file = new byte[stream.Length];
        stream.ReadExactly(file);

        // After the file's header comes a description in JSON, and after that the numbers and pictures it points to.
        int length = BitConverter.ToInt32(file, 12), data = 20 + length + 8;
        using var json = JsonDocument.Parse(file.AsMemory(20, length));
        JsonElement Item(string list, int index) => json.RootElement.GetProperty(list)[index];
        static int Offset(JsonElement item) => item.TryGetProperty("byteOffset", out var offset) ? offset.GetInt32() : 0;

        ReadOnlySpan<byte> Bytes(JsonElement item)
        {
            var view = Item("bufferViews", item.GetProperty("bufferView").GetInt32());
            return file.AsSpan(data + Offset(view), view.GetProperty("byteLength").GetInt32())[Offset(item)..];
        }
        ReadOnlySpan<T> Numbers<T>(JsonElement index) where T : struct
        {
            var list = Item("accessors", index.GetInt32());
            return MemoryMarshal.Cast<byte, T>(Bytes(list))[..list.GetProperty("count").GetInt32()];
        }
        BitmapSource Picture(int index) =>
            BitmapFrame.Create(new MemoryStream(Bytes(Item("images", index)).ToArray()), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);

        // The other pictures are for kinds of light that WPF does not have.
        ImageBrush[] surfaces = [Brush(Picture(0)), Brush(Picture(4)), Brush(Picture(7))];
        LightBar = Brush(OnlyBlue(Picture(2)));

        var pieces = new List<Piece>();
        for (int i = 0; i < surfaces.Length; i++)
        {
            var mesh = Item("meshes", i).GetProperty("primitives")[0];
            var vertices = mesh.GetProperty("attributes");
            var places = Numbers<Vector3>(vertices.GetProperty("POSITION"));
            var normals = Numbers<Vector3>(vertices.GetProperty("NORMAL"));
            var spots = Numbers<Vector2>(vertices.GetProperty("TEXCOORD_0"));
            var corners = Numbers<int>(mesh.GetProperty("indices"));

            // Vertices are in one piece when a triangle joins them, or when they share a place, as they do along every seam.
            var next = new int[places.Length];
            var first = new Dictionary<Vector3, int>();
            for (int v = 0; v < next.Length; v++) next[v] = first.TryAdd(places[v], v) ? v : first[places[v]];
            int Last(int v)
            {
                while (next[v] != v) v = next[v] = next[next[v]];
                return v;
            }
            for (int c = 0; c < corners.Length; c++) next[Last(corners[c])] = Last(corners[c - c % 3]);

            // Plain lists, because adding to WPF's own collections one by one takes several times as long.
            var parts = new Dictionary<int, (List<Point3D> Places, List<Vector3D> Normals, List<Point> Spots, List<int> Corners)>();
            var numbers = new int[places.Length]; // each vertex's number in its own piece, counted from 1
            foreach (int v in corners)
            {
                if (!parts.TryGetValue(Last(v), out var part)) parts[Last(v)] = part = ([], [], [], []);
                if (numbers[v] == 0)
                {
                    part.Places.Add(new(places[v].X, places[v].Y, places[v].Z));
                    part.Normals.Add(new(normals[v].X, normals[v].Y, normals[v].Z));
                    part.Spots.Add(new(spots[v].X, spots[v].Y));
                    numbers[v] = part.Places.Count;
                }
                part.Corners.Add(numbers[v] - 1);
            }
            foreach (var part in parts.Values)
            {
                var piece = new MeshGeometry3D
                {
                    Positions = new(part.Places), Normals = new(part.Normals), TextureCoordinates = new(part.Spots), TriangleIndices = new(part.Corners),
                };
                piece.Freeze();
                var box = piece.Bounds;
                pieces.Add(new(piece, box.Location + new Vector3D(box.SizeX, box.SizeY, box.SizeZ) / 2, surfaces[i]));
            }
        }
        Pieces = [.. pieces.OrderBy(piece => piece.Center.Z)];
    }

    static ImageBrush Brush(BitmapSource picture)
    {
        var brush = new ImageBrush(picture) { ViewportUnits = BrushMappingMode.Absolute, TileMode = TileMode.Tile };
        brush.Freeze();
        return brush;
    }

    /// <summary>The model's light bar is painted blue. Its blue alone, as gray, can take on any color.</summary>
    static BitmapSource OnlyBlue(BitmapSource picture)
    {
        var pixels = new byte[picture.PixelWidth * picture.PixelHeight * 4];
        new FormatConvertedBitmap(picture, PixelFormats.Bgr32, null, 0).CopyPixels(pixels, picture.PixelWidth * 4, 0);
        var blue = new byte[pixels.Length / 4];
        for (int i = 0; i < blue.Length; i++) blue[i] = pixels[i * 4];
        return BitmapSource.Create(picture.PixelWidth, picture.PixelHeight, 96, 96, PixelFormats.Gray8, null, blue, picture.PixelWidth);
    }
}
