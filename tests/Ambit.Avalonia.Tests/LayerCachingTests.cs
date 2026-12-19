using Ambit.Avalonia.Rendering;
using FluentAssertions;
using SkiaSharp;

namespace Ambit.Avalonia.Tests;

public sealed class LayerCachingTests
{
    private const int Width = 400;
    private const int Height = 300;

    private static readonly RegionStyle Filled = new()
    {
        StrokeColorHex = "#2563EB",
        FillColorHex = "#F97316",
        FillOpacity = 0.45,
        StrokeThickness = 2,
    };

    private static readonly RegionStyle FilledAlt = new()
    {
        StrokeColorHex = "#16A34A",
        FillColorHex = "#A855F7",
        FillOpacity = 0.6,
        StrokeThickness = 3,
    };

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 4)]
    public void CachedRendering_MatchesUncachedRendering_ThroughEditingSequence(bool rasterize, int tolerance)
    {
        using var cached = new RegionOverlayRenderer { EnableLayerCaching = true, RasterizeStableLayers = rasterize };
        using var direct = new RegionOverlayRenderer { EnableLayerCaching = false };
        var transform = new ViewportTransform(Width, Height);
        var regions = CreateScene(60);
        var state = new RegionRenderState();
        var step = "";

        void Check()
        {
            using var a = RenderToSurface(cached, regions, state, transform);
            using var b = RenderToSurface(direct, regions, state, transform);
            AssertSame(a, b, tolerance, step);
        }

        step = "idle"; Check(); Check(); Check();
        cached.CachedLayerCount.Should().BeGreaterThan(0, "an idle scene should be cached");
        if (rasterize) cached.RasterLayerCount.Should().BeGreaterThan(0);

        step = "hover"; state = new RegionRenderState { HoveredRegionId = regions[10].Id }; Check(); Check();
        step = "hover change"; state = new RegionRenderState { HoveredRegionId = regions[40].Id }; Check(); Check();
        step = "selection"; state = new RegionRenderState { SelectedRegionId = regions[20].Id, SelectedRegionIds = [regions[5].Id, regions[20].Id] }; Check(); Check();

        step = "drag";
        for (var frame = 0; frame < 6; frame++)
        {
            ((IEditableRegion)regions[20]).Translate(new NormalizedVector(0.01, 0.005));
            Check();
        }

        step = "non-selected region mutates";
        ((IEditableRegion)regions[33]).Translate(new NormalizedVector(-0.02, 0.01)); Check(); Check();

        step = "zoom"; transform.Zoom = 2.0; transform.PanX = -150; transform.PanY = -80; Check(); Check();
        step = "pan"; transform.PanX = -260; Check(); Check();

        step = "style formatter";
        Func<IRegion, double, RegionStyle?> formatter = (region, zoom) => zoom > 1.5 && region.Id.GetHashCode() % 3 == 0 ? FilledAlt : null;
        cached.StyleFormatter = formatter; direct.StyleFormatter = formatter; Check(); Check();
        step = "zoom with zoom-dependent formatter"; transform.Zoom = 1.0; transform.PanX = 0; transform.PanY = 0; Check(); Check();

        step = "visibility";
        var hidden = new HashSet<Guid>();
        Func<IRegion, bool> filter = region => !hidden.Contains(region.Id);
        cached.IsVisible = filter; direct.IsVisible = filter; Check();
        step = "visibility answers change"; hidden.Add(regions[3].Id); hidden.Add(regions[50].Id); Check(); Check();

        step = "region added";
        regions = [.. regions, new RectangleRegion(new NormalizedPoint(0.4, 0.4), new NormalizedPoint(0.7, 0.8), FilledAlt, label: "new")];
        Check(); Check();
        step = "region removed"; regions = [.. regions.Where((_, index) => index != 12)]; Check(); Check();

        step = "text edit";
        var text = regions.OfType<TextRegion>().First();
        text.Text = "edited note with more words";
        Check(); Check();

        step = "idle again"; state = new RegionRenderState(); Check(); Check(); Check();
    }

    [Fact]
    public void InvalidateLayerCache_PicksUpImpureStyleFormatter()
    {
        using var cached = new RegionOverlayRenderer { EnableLayerCaching = true, RasterizeStableLayers = false };
        using var direct = new RegionOverlayRenderer { EnableLayerCaching = false };
        var transform = new ViewportTransform(Width, Height);
        var regions = CreateScene(30);
        var state = new RegionRenderState();
        var alt = false;
        cached.StyleFormatter = direct.StyleFormatter = (_, _) => alt ? FilledAlt : null;

        using (RenderToSurface(cached, regions, state, transform)) { }
        using (RenderToSurface(cached, regions, state, transform)) { }
        alt = true;
        cached.InvalidateLayerCache();

        using var a = RenderToSurface(cached, regions, state, transform);
        using var b = RenderToSurface(direct, regions, state, transform);
        AssertSame(a, b, 0, "after InvalidateLayerCache");
    }

    [Fact]
    public void Culling_DoesNotChangeOutput()
    {
        using var culled = new RegionOverlayRenderer { EnableLayerCaching = false, EnableViewportCulling = true };
        using var full = new RegionOverlayRenderer { EnableLayerCaching = false, EnableViewportCulling = false };
        var transform = new ViewportTransform(Width, Height) { Zoom = 3.0, PanX = -500, PanY = -300 };
        var regions = CreateScene(120);
        var state = new RegionRenderState();

        using var a = RenderToSurface(culled, regions, state, transform);
        using var b = RenderToSurface(full, regions, state, transform);
        AssertSame(a, b, 0, "culled vs unculled");
    }

    [Fact]
    public void Culling_SkipsOffscreenRegionButKeepsOneWhoseLabelIsOnscreen()
    {
        var counter = new CountingRectangleRenderer();
        var registry = new RegionRenderRegistry().RegisterBuiltInRenderers();
        registry.RegisterOrReplace(counter);
        using var renderer = new RegionOverlayRenderer(registry) { EnableLayerCaching = false };
        // Zoomed in 4x on the top-left corner: x and y above 0.25 are off-screen.
        var transform = new ViewportTransform(Width, Height) { Zoom = 4.0, PanX = 3 * Width / 2.0, PanY = 3 * Height / 2.0 };

        var offscreen = new RectangleRegion(new NormalizedPoint(0.8, 0.8), new NormalizedPoint(0.9, 0.9), Filled);
        var labelOnscreen = new RectangleRegion(
            new NormalizedPoint(0.7, 0.1), new NormalizedPoint(0.8, 0.15),
            new RegionStyle
            {
                StrokeColorHex = "#2563EB",
                LabelStyle = new LabelStyle { TextColorHex = "#FFFFFF", BackgroundColorHex = "#000000", AnchorOverride = new NormalizedPoint(0.1, 0.1) },
            },
            label: "pinned");
        var onscreen = new RectangleRegion(new NormalizedPoint(0.05, 0.05), new NormalizedPoint(0.1, 0.1), Filled);

        using var surface = SKSurface.Create(new SKImageInfo(Width, Height));
        renderer.Render(surface.Canvas, [offscreen], new RegionRenderState(), transform);
        counter.Rendered.Should().BeEmpty();

        renderer.Render(surface.Canvas, [offscreen, labelOnscreen, onscreen], new RegionRenderState(), transform);
        counter.Rendered.Should().Equal(labelOnscreen.Id, onscreen.Id);

        counter.Rendered.Clear();
        renderer.Render(surface.Canvas, [offscreen], new RegionRenderState { SelectedRegionId = offscreen.Id }, transform);
        counter.Rendered.Should().Equal([offscreen.Id], "selected regions are never culled");
    }

    [Theory]
    [InlineData(true)]
    public void RenderingLabelledRegionsAgain_AllocatesAlmostNothing(bool caching)
    {
        using var renderer = new RegionOverlayRenderer { EnableLayerCaching = caching };
        var transform = new ViewportTransform(Width, Height);
        var rnd = new Random(7);
        var regions = new List<IRegion>();
        for (var index = 0; index < 200; index++)
        {
            var x = rnd.NextDouble() * 0.8;
            var y = rnd.NextDouble() * 0.8;
            regions.Add(new RectangleRegion(new NormalizedPoint(x, y), new NormalizedPoint(x + 0.1, y + 0.1), Filled, label: "Zone " + (index % 25)));
        }

        regions.Add(new TextRegion(new NormalizedPoint(0.3, 0.3), "a text note", Filled));
        regions.Add(new PointRegion(new NormalizedPoint(0.5, 0.5), Filled));
        var state = new RegionRenderState();
        using var surface = SKSurface.Create(new SKImageInfo(Width, Height));

        for (var warm = 0; warm < 4; warm++) renderer.Render(surface.Canvas, regions, state, transform);

        var before = GC.GetAllocatedBytesForCurrentThread();
        renderer.Render(surface.Canvas, regions, state, transform);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        allocated.Should().BeLessThan(512, "a repeated frame should not allocate per label");
    }

    [Fact]
    public void CachedLayers_AreReleasedWhenCachingIsTurnedOffAndOnDispose()
    {
        var renderer = new RegionOverlayRenderer { EnableLayerCaching = true };
        var transform = new ViewportTransform(Width, Height);
        var regions = CreateScene(40);
        using var surface = SKSurface.Create(new SKImageInfo(Width, Height));

        renderer.Render(surface.Canvas, regions, new RegionRenderState(), transform);
        renderer.Render(surface.Canvas, regions, new RegionRenderState(), transform);
        renderer.CachedLayerCount.Should().BeGreaterThan(0);
        renderer.RasterLayerCount.Should().BeGreaterThan(0);

        renderer.EnableLayerCaching = false;
        renderer.Render(surface.Canvas, regions, new RegionRenderState(), transform);
        renderer.CachedLayerCount.Should().Be(0);

        renderer.EnableLayerCaching = true;
        renderer.Render(surface.Canvas, regions, new RegionRenderState(), transform);
        renderer.CachedLayerCount.Should().BeGreaterThan(0);

        renderer.Dispose();
        renderer.CachedLayerCount.Should().Be(0);
        var afterDispose = () => renderer.Render(surface.Canvas, regions, new RegionRenderState(), transform);
        afterDispose.Should().NotThrow();
    }

    [Fact]
    public void HeatmapOnlyCallsWithNoRegions_DoNotEvictTheRegionCache()
    {
        using var renderer = new RegionOverlayRenderer { EnableLayerCaching = true };
        var transform = new ViewportTransform(Width, Height);
        var regions = CreateScene(40);
        using var surface = SKSurface.Create(new SKImageInfo(Width, Height));

        renderer.Render(surface.Canvas, regions, new RegionRenderState(), transform);
        var layers = renderer.CachedLayerCount;
        renderer.Render(surface.Canvas, Array.Empty<IRegion>(), new RegionRenderState(), transform);
        renderer.CachedLayerCount.Should().Be(layers).And.BeGreaterThan(0);
    }

    private static IReadOnlyList<IRegion> CreateScene(int count)
    {
        var rnd = new Random(1234);
        var list = new List<IRegion>(count);
        for (var index = 0; index < count; index++)
        {
            var x = rnd.NextDouble() * 0.8;
            var y = rnd.NextDouble() * 0.8;
            var a = new NormalizedPoint(x, y);
            var b = new NormalizedPoint(x + 0.08 + rnd.NextDouble() * 0.15, y + 0.08 + rnd.NextDouble() * 0.15);
            var style = index % 2 == 0 ? Filled : FilledAlt;
            IRegion region = (index % 7) switch
            {
                0 => new RectangleRegion(a, b, style, label: "Zone " + index),
                1 => new EllipseRegion(a, b, style),
                2 => new PolygonRegion([a, new NormalizedPoint(b.X, a.Y), b], style, label: "Tri"),
                3 => new PointRegion(a, style),
                4 => new TextRegion(a, "note " + index, style),
                5 => new ArrowRegion(a, new NormalizedPoint(b.X, a.Y), b, style),
                _ => new RectangleRegion(a, b, style),
            };
            list.Add(region);
        }

        return list;
    }

    private static SKBitmap RenderToSurface(RegionOverlayRenderer renderer, IReadOnlyList<IRegion> regions, RegionRenderState state, ICoordinateTransform transform)
    {
        using var surface = SKSurface.Create(new SKImageInfo(Width, Height));
        surface.Canvas.Clear(new SKColor(0xF1, 0xF5, 0xF9));
        renderer.Render(surface.Canvas, regions, state, transform, new SKRect(0, 0, Width, Height));
        var bitmap = new SKBitmap(Width, Height);
        surface.ReadPixels(bitmap.Info, bitmap.GetPixels(), bitmap.RowBytes, 0, 0);
        return bitmap;
    }

    private static void AssertSame(SKBitmap a, SKBitmap b, int tolerance, string step)
    {
        var pa = a.GetPixelSpan();
        var pb = b.GetPixelSpan();
        var worst = 0;
        var differing = 0;
        for (var index = 0; index < pa.Length; index++)
        {
            var diff = Math.Abs(pa[index] - pb[index]);
            if (diff > 0) differing++;
            worst = Math.Max(worst, diff);
        }

        worst.Should().BeLessThanOrEqualTo(tolerance, $"step '{step}' ({differing} channel values differ)");
    }

    private sealed class CountingRectangleRenderer : IRegionRenderer
    {
        private readonly RectangleRegionRenderer _inner = new();

        public List<Guid> Rendered { get; } = [];

        public string TypeId => RectangleRegion.RectangleTypeId;

        public void Render(IRegion region, in RegionRenderContext context)
        {
            Rendered.Add(region.Id);
            _inner.Render(region, in context);
        }
    }

    /// <summary>A pan/zoom transform shaped like the viewer's: content fills the control at zoom 1, zoom is about the centre.</summary>
    private sealed class ViewportTransform(double width, double height) : ICoordinateTransform, RenderingUtilities.IViewportTransform
    {
        public double Zoom { get; set; } = 1.0;

        public double PanX { get; set; }

        public double PanY { get; set; }

        public double ZoomFactor => Zoom;

        public global::Avalonia.Rect GetVisibleImageRect()
        {
            var tl = ToControlSpace(new NormalizedPoint(0, 0));
            var br = ToControlSpace(new NormalizedPoint(1, 1));
            return new global::Avalonia.Rect(tl.X, tl.Y, br.X - tl.X, br.Y - tl.Y);
        }

        public ControlPoint ToControlSpace(NormalizedPoint p) =>
            new(((p.X * width) - (width / 2)) * Zoom + (width / 2) + PanX, ((p.Y * height) - (height / 2)) * Zoom + (height / 2) + PanY);

        public NormalizedPoint ToNormalizedSpace(ControlPoint p) =>
            new((((p.X - PanX - (width / 2)) / Zoom) + (width / 2)) / width, (((p.Y - PanY - (height / 2)) / Zoom) + (height / 2)) / height);
    }
}
