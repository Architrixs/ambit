using Ambit.Avalonia.Rendering;
using FluentAssertions;
using SkiaSharp;

namespace Ambit.Avalonia.Tests;

public sealed class TextRenderingTests
{
    [Fact]
    public void SkiaTextMeasurer_LongerTextIsWider_AndWrapNarrowsIt()
    {
        using var measurer = new SkiaTextMeasurer();
        var shortText = measurer.Measure("Hi", double.PositiveInfinity);
        var longText = measurer.Measure("Hi there, this is a longer sentence", double.PositiveInfinity);
        longText.Width.Should().BeGreaterThan(shortText.Width);

        var wrapped = measurer.Measure("Hi there, this is a longer sentence", 4d);
        wrapped.Width.Should().BeLessThanOrEqualTo(4d + 1e-6);
        wrapped.Width.Should().BeLessThan(longText.Width);
        wrapped.Lines.Count.Should().BeGreaterThan(1);
        wrapped.Height.Should().BeGreaterThan(longText.Height);
        measurer.Measure("Hi", double.PositiveInfinity).Should().BeSameAs(shortText);
    }

    [Fact]
    public void TextRegionRenderer_DrawsPixels()
    {
        using var renderer = new RegionOverlayRenderer();
        using var surface = SKSurface.Create(new SKImageInfo(400, 300));
        surface.Canvas.Clear(SKColors.Transparent);
        var note = new TextRegion(new NormalizedPoint(0.1, 0.1), "Hello", new RegionStyle { StrokeColorHex = "#FF0000" }, 0.2);

        renderer.Render(surface.Canvas, [note], new RegionRenderState(), new Scale(400, 300));

        using var bitmap = new SKBitmap(400, 300);
        surface.ReadPixels(bitmap.Info, bitmap.GetPixels(), bitmap.RowBytes, 0, 0);
        bitmap.Pixels.Any(p => p.Alpha > 0).Should().BeTrue();

        var b = note.Bounds;
        b.Width.Should().BeGreaterThan(0);
        // Everything drawn stays within the region's reported bounds (plus a little antialiasing slack).
        var maxX = (int)Math.Ceiling(b.Right * 400) + 3;
        var maxY = (int)Math.Ceiling(b.Bottom * 300) + 3;
        for (var y = 0; y < 300; y++)
            for (var x = 0; x < 400; x++)
                if (bitmap.GetPixel(x, y).Alpha > 0) (x <= maxX && y <= maxY).Should().BeTrue();
    }

    private sealed class Scale(double w, double h) : ICoordinateTransform
    {
        public ControlPoint ToControlSpace(NormalizedPoint p) => new(p.X * w, p.Y * h);
        public NormalizedPoint ToNormalizedSpace(ControlPoint p) => new(p.X / w, p.Y / h);
    }
}
