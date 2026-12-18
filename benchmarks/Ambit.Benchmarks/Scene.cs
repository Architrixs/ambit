namespace Ambit.Benchmarks;

/// <summary>
/// Builds the shared benchmark scene: the eight built-in shape types in turn, where every eighth shape is an arrow
/// attached to the text note just before it. Seeded, so every run and every benchmark sees the same layout.
/// </summary>
public static class Scene
{
    public const int Width = 1920;
    public const int Height = 1080;

    public static ICoordinateTransform Transform { get; } = new ScaleTransform(Width, Height);

    public static List<IEditableRegion> Build(int count, int seed = 42)
    {
        var rnd = new Random(seed);
        NormalizedPoint Point() => new(rnd.NextDouble() * 0.9 + 0.05, rnd.NextDouble() * 0.9 + 0.05);

        var style = RegionStyle.Default;
        var list = new List<IEditableRegion>(count);
        TextRegion? lastText = null;
        for (var i = 0; i < count; i++)
        {
            var a = Point();
            var b = new NormalizedPoint(Math.Min(1, a.X + 0.03), Math.Min(1, a.Y + 0.03));
            IEditableRegion region = (i % 8) switch
            {
                0 => new RectangleRegion(a, b, style, label: "Zone " + i),
                1 => new EllipseRegion(a, b, style),
                2 => new PolygonRegion(Enumerable.Range(0, 8).Select(k => new NormalizedPoint(a.X + 0.02 * Math.Cos(k * 0.785), a.Y + 0.02 * Math.Sin(k * 0.785))), style),
                3 => new PolylineRegion([a, b, new NormalizedPoint(b.X, a.Y)], style),
                4 => new LineRegion(a, b, style),
                5 => new PointRegion(a, style),
                6 => lastText = new TextRegion(a, "note " + i, style),
                _ => new ArrowRegion(a, new NormalizedPoint((a.X + b.X) / 2, a.Y), b, style, tailAttachedRegionId: lastText?.Id),
            };
            list.Add(region);
        }

        return list;
    }

    public static RegionEditController Controller(IEnumerable<IEditableRegion> regions)
    {
        var controller = new RegionEditController { CoordinateTransform = Transform, ContentAspectRatio = (double)Width / Height };
        controller.SetRegions(regions);
        return controller;
    }

    public static ControlPoint CenterOf(IEditableRegion region)
    {
        var b = region.Bounds;
        return Transform.ToControlSpace(new NormalizedPoint((b.Left + b.Right) / 2, (b.Top + b.Bottom) / 2));
    }

    private sealed class ScaleTransform(double width, double height) : ICoordinateTransform
    {
        public ControlPoint ToControlSpace(NormalizedPoint point) => new(point.X * width, point.Y * height);

        public NormalizedPoint ToNormalizedSpace(ControlPoint point) => new(point.X / width, point.Y / height);
    }
}
