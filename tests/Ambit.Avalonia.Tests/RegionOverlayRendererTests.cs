using Ambit.Avalonia.Heatmaps;
using Ambit.Avalonia.Rendering;
using FluentAssertions;
using SkiaSharp;

namespace Ambit.Avalonia.Tests;

public sealed class RegionOverlayRendererTests
{
    [Fact]
    public void Render_DoesNotThrowForBuiltInRegionsDecorationsAndHeatmap()
    {
        var renderRegistry = new RegionRenderRegistry().RegisterBuiltInRenderers();
        renderRegistry.Register(new TestDecorationRenderer());
        using var renderer = new RegionOverlayRenderer(renderRegistry);
        using var surface = SKSurface.Create(new SKImageInfo(800, 600));

        var regions = CreateAllocationRegions();
        var state = new RegionRenderState
        {
            HoveredRegionId = regions[0].Id,
            SelectedRegionId = regions[1].Id,
            HoveredHandleIndex = 1,
        };
        var heatmap = new HeatmapLayer
        {
            Rows = 4,
            Columns = 4,
            Intensities =
            [
                (byte)0, 32, 64, 96,
                16, 48, 80, 112,
                24, 56, 88, 160,
                40, 72, 128, 255,
            ],
            Opacity = 0.5f,
        };

        var action = () => renderer.Render(surface.Canvas, regions, state, new TestCoordinateTransform(800, 600), heatmap);

        action.Should().NotThrow();
    }

    [Fact]
    public void Render_DrawsMarqueeRectangle()
    {
        using var renderer = new RegionOverlayRenderer();
        using var surface = SKSurface.Create(new SKImageInfo(800, 600));
        surface.Canvas.Clear(SKColors.Transparent);
        var state = new RegionRenderState { MarqueeBounds = new NormalizedBounds(0.25, 0.25, 0.75, 0.75) };

        renderer.Render(surface.Canvas, [], state, new TestCoordinateTransform(800, 600));

        using var bitmap = new SKBitmap(800, 600);
        surface.ReadPixels(bitmap.Info, bitmap.GetPixels(), bitmap.RowBytes, 0, 0);
        bitmap.GetPixel(400, 300).Alpha.Should().BeGreaterThan(0);
        bitmap.GetPixel(50, 50).Alpha.Should().Be(0);
    }

    [Fact]
    public void Render_WarmedUpLoopStaysWithinSmallManagedAllocationBudget()
    {
        var renderRegistry = new RegionRenderRegistry().RegisterBuiltInRenderers();
        renderRegistry.Register(new TestDecorationRenderer());
        using var renderer = new RegionOverlayRenderer(renderRegistry);
        using var surface = SKSurface.Create(new SKImageInfo(640, 480));

        var regions = CreateRegions();
        var state = new RegionRenderState
        {
            SelectedRegionId = regions[0].Id,
        };
        var transform = new TestCoordinateTransform(640, 480);

        for (var index = 0; index < 5; index++)
        {
            renderer.Render(surface.Canvas, regions, state, transform);
        }

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var index = 0; index < 200; index++)
        {
            renderer.Render(surface.Canvas, regions, state, transform);
        }

        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        var averagePerRender = allocated / 200d;
        averagePerRender.Should().BeLessThan(3_000d);
    }

    private static int CountInked(SKSurface surface)
    {
        using var bmp = SKBitmap.FromImage(surface.Snapshot());
        var n = 0;
        for (var y = 0; y < bmp.Height; y++)
            for (var x = 0; x < bmp.Width; x++)
                if (bmp.GetPixel(x, y).Alpha != 0) n++;
        return n;
    }

    [Fact]
    public void Render_SkipsRegionsRejectedByIsVisible()
    {
        using var renderer = new RegionOverlayRenderer();
        var transform = new TestCoordinateTransform(200, 200);
        var rect = new RectangleRegion(new NormalizedPoint(0.2, 0.2), new NormalizedPoint(0.8, 0.8), RegionStyle.Default, label: "hidden");
        IReadOnlyList<IRegion> regions = [rect];
        var state = new RegionRenderState { SelectedRegionId = rect.Id };

        using var shown = SKSurface.Create(new SKImageInfo(200, 200));
        renderer.Render(shown.Canvas, regions, state, transform);
        CountInked(shown).Should().BeGreaterThan(0);

        renderer.IsVisible = r => r.Id != rect.Id;
        using var hidden = SKSurface.Create(new SKImageInfo(200, 200));
        renderer.Render(hidden.Canvas, regions, state, transform);
        CountInked(hidden).Should().Be(0);

        renderer.IsVisible = null;
        using var back = SKSurface.Create(new SKImageInfo(200, 200));
        renderer.Render(back.Canvas, regions, state, transform);
        CountInked(back).Should().Be(CountInked(shown));
    }

    [Fact]
    public void Render_DrawsLargerHandlesWhenHandleScaleGrows()
    {
        using var renderer = new RegionOverlayRenderer();
        var transform = new TestCoordinateTransform(200, 200);
        var rect = new RectangleRegion(new NormalizedPoint(0.2, 0.2), new NormalizedPoint(0.8, 0.8), RegionStyle.Default);
        IReadOnlyList<IRegion> regions = [rect];

        using var small = SKSurface.Create(new SKImageInfo(200, 200));
        renderer.Render(small.Canvas, regions, new RegionRenderState { SelectedRegionId = rect.Id }, transform);
        using var big = SKSurface.Create(new SKImageInfo(200, 200));
        renderer.Render(big.Canvas, regions, new RegionRenderState { SelectedRegionId = rect.Id, HandleScale = 2.0 }, transform);

        CountInked(big).Should().BeGreaterThan(CountInked(small));
    }

    private static IReadOnlyList<IRegion> CreateRegions()
    {
        var sharedStyle = new RegionStyle
        {
            StrokeColorHex = "#33A1FD",
            StrokeThickness = 2.5,
            FillColorHex = "#44AAFF",
            FillOpacity = 0.25,
            StrokeDashPattern = [6, 3],
            LabelStyle = new LabelStyle
            {
                TextColorHex = "#FFFFFF",
                BackgroundColorHex = "#111111",
                FontSize = 12,
            },
        };

        return
        [
            new RectangleRegion(
                new NormalizedPoint(0.1, 0.1),
                new NormalizedPoint(0.3, 0.35),
                sharedStyle,
                decorations:
                [
                    new TestDecoration(new NormalizedPoint(0.12, 0.08)),
                ],
                label: "Rectangle",
                lockAspectRatio: true),
            new PolygonRegion(
                [
                    new NormalizedPoint(0.45, 0.1),
                    new NormalizedPoint(0.75, 0.14),
                    new NormalizedPoint(0.7, 0.35),
                    new NormalizedPoint(0.5, 0.32),
                ],
                sharedStyle,
                label: "Polygon"),
            new PolylineRegion(
                [
                    new NormalizedPoint(0.1, 0.55),
                    new NormalizedPoint(0.25, 0.7),
                    new NormalizedPoint(0.4, 0.62),
                ],
                sharedStyle,
                label: "Polyline"),
            new LineRegion(
                new NormalizedPoint(0.5, 0.55),
                new NormalizedPoint(0.9, 0.75),
                sharedStyle,
                decorations:
                [
                    new TestDecoration(new NormalizedPoint(0.58, 0.59)),
                    new TestDecoration(new NormalizedPoint(0.82, 0.71)),
                ],
                label: "Line"),
            new EllipseRegion(
                new NormalizedPoint(0.55, 0.15),
                new NormalizedPoint(0.9, 0.42),
                sharedStyle,
                decorations:
                [
                    new TestDecoration(new NormalizedPoint(0.62, 0.1)),
                ],
                label: "Ellipse"),
        ];
    }

    private sealed class TestDecoration(NormalizedPoint anchor) : IDecoration
    {
        public string TypeId => "test-decoration";
        public NormalizedPoint Anchor { get; } = anchor;
        public bool IsInteractive => false;
    }

    private sealed class TestDecorationRenderer : IDecorationRenderer
    {
        public string TypeId => "test-decoration";
        public void Render(SKCanvas canvas, IDecoration decoration, IRegion owner, RegionRenderState state, ICoordinateTransform transform, SkiaRenderResources resources)
        {
        }
    }

    private static IReadOnlyList<IRegion> CreateAllocationRegions()
    {
        var style = new RegionStyle
        {
            StrokeColorHex = "#33A1FD",
            StrokeThickness = 2.5,
            FillColorHex = "#44AAFF",
            FillOpacity = 0.25,
        };

        return
        [
            new RectangleRegion(
                new NormalizedPoint(0.1, 0.1),
                new NormalizedPoint(0.3, 0.35),
                style),
            new PolygonRegion(
                [
                    new NormalizedPoint(0.45, 0.1),
                    new NormalizedPoint(0.75, 0.14),
                    new NormalizedPoint(0.7, 0.35),
                    new NormalizedPoint(0.5, 0.32),
                ],
                style),
            new PolylineRegion(
                [
                    new NormalizedPoint(0.1, 0.55),
                    new NormalizedPoint(0.25, 0.7),
                    new NormalizedPoint(0.4, 0.62),
                ],
                style),
            new LineRegion(
                new NormalizedPoint(0.5, 0.55),
                new NormalizedPoint(0.9, 0.75),
                style),
            new EllipseRegion(
                new NormalizedPoint(0.55, 0.15),
                new NormalizedPoint(0.9, 0.42),
                style),
        ];
    }

    private sealed class TestCoordinateTransform(double width, double height) : ICoordinateTransform
    {
        public ControlPoint ToControlSpace(NormalizedPoint p)
        {
            return new ControlPoint(p.X * width, p.Y * height);
        }

        public NormalizedPoint ToNormalizedSpace(ControlPoint controlPoint)
        {
            return new NormalizedPoint(controlPoint.X / width, controlPoint.Y / height);
        }
    }
}

public sealed class PointRegionRendererTests
{
    [Theory]
    [InlineData(PointMarkerShape.Dot)]
    [InlineData(PointMarkerShape.Ring)]
    [InlineData(PointMarkerShape.Cross)]
    [InlineData(PointMarkerShape.Pin)]
    public void Render_DrawsEveryMarkerShapeWithRingAndSelection(PointMarkerShape shape)
    {
        var registry = new RegionRenderRegistry().RegisterBuiltInRenderers();
        using var renderer = new RegionOverlayRenderer(registry);
        using var surface = SKSurface.Create(new SKImageInfo(100, 100));
        var style = new RegionStyle
        {
            StrokeColorHex = "#000000",
            PointMarkerShape = shape,
            PointRadiusPixels = 6,
            PointRingColorHex = "#FFA500",
        };
        var point = new PointRegion(new NormalizedPoint(0.5, 0.5), style, label: "P");
        var state = new RegionRenderState { SelectedRegionId = point.Id };

        var act = () => renderer.Render(surface.Canvas, [point], state, new Transform(100, 100), null);

        act.Should().NotThrow();
        surface.Snapshot().Should().NotBeNull();
    }

    private sealed class Transform(double w, double h) : ICoordinateTransform
    {
        public ControlPoint ToControlSpace(NormalizedPoint p) => new(p.X * w, p.Y * h);
        public NormalizedPoint ToNormalizedSpace(ControlPoint p) => new(p.X / w, p.Y / h);
    }
}

public sealed class ArrowRegionRendererTests
{
    private sealed class Transform(double w, double h) : ICoordinateTransform
    {
        public ControlPoint ToControlSpace(NormalizedPoint p) => new(p.X * w, p.Y * h);
        public NormalizedPoint ToNormalizedSpace(ControlPoint p) => new(p.X / w, p.Y / h);
    }

    private static SKBitmap Draw(ArrowHeadStyle head, bool selected = false)
    {
        var registry = new RegionRenderRegistry().RegisterBuiltInRenderers();
        using var renderer = new RegionOverlayRenderer(registry);
        using var surface = SKSurface.Create(new SKImageInfo(200, 200));
        surface.Canvas.Clear(SKColors.Transparent);
        var style = new RegionStyle { StrokeColorHex = "#000000", StrokeThickness = 3, ArrowHeadStyle = head, ArrowHeadSizePixels = 24 };
        var arrow = new ArrowRegion(new NormalizedPoint(0.1, 0.5), new NormalizedPoint(0.4, 0.5), new NormalizedPoint(0.9, 0.5), style);
        var state = new RegionRenderState { SelectedRegionId = selected ? arrow.Id : null };

        renderer.Render(surface.Canvas, [arrow], state, new Transform(200, 200), null);

        var bitmap = new SKBitmap(200, 200);
        surface.ReadPixels(bitmap.Info, bitmap.GetPixels(), bitmap.RowBytes, 0, 0);
        return bitmap;
    }

    // Pixels one head-wing off the shaft axis, just behind the tip at x = 180.
    private static byte WingAlpha(SKBitmap b) => b.GetPixel(170, 94).Alpha;

    [Fact]
    public void Render_DrawsTheShaftForEveryHeadStyle()
    {
        foreach (var head in Enum.GetValues<ArrowHeadStyle>())
        {
            using var bitmap = Draw(head);
            bitmap.GetPixel(100, 100).Alpha.Should().BeGreaterThan(0, head.ToString());
            bitmap.GetPixel(100, 20).Alpha.Should().Be(0, head.ToString());
        }
    }

    [Fact]
    public void Render_HeadStylesDifferAtTheTip()
    {
        using var none = Draw(ArrowHeadStyle.None);
        using var open = Draw(ArrowHeadStyle.Open);
        using var filled = Draw(ArrowHeadStyle.Filled);

        // A wing stroke runs up and back from the tip; only open and filled heads put ink there.
        WingAlpha(none).Should().Be(0);
        CountInk(open).Should().BeGreaterThan(CountInk(none));
        CountInk(filled).Should().BeGreaterThan(CountInk(open));
    }

    [Fact]
    public void Render_SelectionAddsOverlay()
    {
        using var plain = Draw(ArrowHeadStyle.Open);
        using var selected = Draw(ArrowHeadStyle.Open, selected: true);

        CountInk(selected).Should().BeGreaterThan(CountInk(plain));
    }

    private static int CountInk(SKBitmap b)
    {
        var n = 0;
        for (var y = 0; y < b.Height; y++)
            for (var x = 0; x < b.Width; x++)
                if (b.GetPixel(x, y).Alpha > 0) n++;
        return n;
    }
}
