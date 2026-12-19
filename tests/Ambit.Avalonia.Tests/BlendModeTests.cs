using Ambit.Avalonia.Rendering;
using FluentAssertions;
using SkiaSharp;

namespace Ambit.Avalonia.Tests;

public sealed class BlendModeTests
{
    private const int Width = 200;
    private const int Height = 100;

    // Yellow at 35%, the sample's highlighter.
    private static RegionStyle Highlight(RegionBlendMode mode) => new()
    {
        StrokeColorHex = "#00FFD93D",
        StrokeThickness = 1,
        FillColorHex = "#FFD93D",
        FillOpacity = 0.35,
        BlendMode = mode,
        LabelStyle = new LabelStyle { TextColorHex = "#FFFFFF", BackgroundColorHex = "#2563EB" },
    };

    [Fact]
    public void Multiply_KeepsDarkPixelsDark_WhereNormalLightensThem()
    {
        // Left half black "text", right half white "paper", one highlight across both.
        using var normal = Render(RegionBlendMode.Normal, enableCache: false);
        using var multiply = Render(RegionBlendMode.Multiply, enableCache: false);

        var normalInk = normal.GetPixel(50, 60);
        var multiplyInk = multiply.GetPixel(50, 60);
        normalInk.Red.Should().BeGreaterThan(60, "a normal yellow fill lightens black");
        multiplyInk.Red.Should().BeLessThan(5, "multiply leaves black black");
        multiplyInk.Green.Should().BeLessThan(5);

        // On white both tint the paper yellow: blue drops, red stays high.
        var paper = multiply.GetPixel(150, 60);
        paper.Red.Should().BeGreaterThan(240);
        paper.Blue.Should().BeLessThan(220);
    }

    [Fact]
    public void Multiply_DrawsTheLabelNormally()
    {
        // The label sits at the region's top-left over black; multiplied, its blue box would vanish into the black.
        using var multiply = Render(RegionBlendMode.Multiply, enableCache: false, label: "note");
        var labelArea = Enumerable.Range(10, 40).SelectMany(x => Enumerable.Range(20, 20).Select(y => multiply.GetPixel(x, y)));
        labelArea.Should().Contain(p => p.Blue > 200 && p.Red < 80, "the label's blue box is drawn on top, not multiplied");
    }

    [Fact]
    public void CachedAndRasterizedLayers_KeepTheBlend()
    {
        using var direct = Render(RegionBlendMode.Multiply, enableCache: false);
        using var cached = Render(RegionBlendMode.Multiply, enableCache: true);
        var a = direct.GetPixelSpan();
        var b = cached.GetPixelSpan();
        var worst = 0;
        for (var index = 0; index < a.Length; index++) worst = Math.Max(worst, Math.Abs(a[index] - b[index]));
        worst.Should().BeLessThanOrEqualTo(4);
    }

    [Fact]
    public void BlendMode_SurvivesJsonAndWith()
    {
        var style = RegionStyle.Default.With(blendMode: RegionBlendMode.Multiply);
        style.With(strokeThickness: 3).BlendMode.Should().Be(RegionBlendMode.Multiply);

        var registry = new RegionTypeRegistry().RegisterBuiltInTypes();
        var dto = registry.ToDto(new RectangleRegion(new NormalizedPoint(0.1, 0.1), new NormalizedPoint(0.5, 0.5), style));
        var json = System.Text.Json.JsonSerializer.Serialize(dto, AmbitJsonContext.Default.RegionDto);
        var back = registry.CreateRegion(System.Text.Json.JsonSerializer.Deserialize(json, AmbitJsonContext.Default.RegionDto)!);
        back.Style.BlendMode.Should().Be(RegionBlendMode.Multiply);

        // Saves from before 2.0 have no blend mode and load as normal.
        var old = json.Replace("\"BlendMode\":1", "").Replace(",,", ",").Replace(",}", "}");
        old.Should().NotContain("BlendMode");
        registry.CreateRegion(System.Text.Json.JsonSerializer.Deserialize(old, AmbitJsonContext.Default.RegionDto)!)
            .Style.BlendMode.Should().Be(RegionBlendMode.Normal);
    }

    private static SKBitmap Render(RegionBlendMode mode, bool enableCache, string? label = null)
    {
        using var renderer = new RegionOverlayRenderer { EnableLayerCaching = enableCache, RasterizeStableLayers = enableCache };
        // Enough regions in one run for the cache to record and rasterize it.
        var regions = new List<IRegion>();
        for (var index = 0; index < RegionLayerCache.MinSegmentLength + 2; index++)
        {
            regions.Add(new RectangleRegion(new NormalizedPoint(0.05, 0.4), new NormalizedPoint(0.95, 0.8), Highlight(mode), label: index == 0 ? label : null));
        }

        var transform = new Transform(Width, Height);
        var bitmap = new SKBitmap(Width, Height);
        using var surface = SKSurface.Create(new SKImageInfo(Width, Height));
        // Render several frames so the cache reuses, and then rasterizes, the run.
        for (var frame = 0; frame < (enableCache ? 4 : 1); frame++)
        {
            surface.Canvas.Clear(SKColors.White);
            using (var black = new SKPaint { Color = SKColors.Black }) surface.Canvas.DrawRect(0, 0, Width / 2f, Height, black);
            renderer.Render(surface.Canvas, regions, new RegionRenderState(), transform, new SKRect(0, 0, Width, Height));
        }

        if (enableCache) renderer.RasterLayerCount.Should().Be(0, "a blended run must stay a picture");
        surface.ReadPixels(bitmap.Info, bitmap.GetPixels(), bitmap.RowBytes, 0, 0);
        return bitmap;
    }

    private sealed class Transform(double w, double h) : ICoordinateTransform
    {
        public ControlPoint ToControlSpace(NormalizedPoint p) => new(p.X * w, p.Y * h);
        public NormalizedPoint ToNormalizedSpace(ControlPoint p) => new(p.X / w, p.Y / h);
    }
}
