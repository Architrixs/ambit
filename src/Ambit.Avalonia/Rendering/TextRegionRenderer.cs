using SkiaSharp;

namespace Ambit.Avalonia.Rendering;

/// <summary>
/// Renders <see cref="TextRegion"/> notes. The font size is a fraction of the content's pixel height, so the text
/// scales with zoom like any other shape, and lines come from the region's own layout so wrapping matches its bounds.
/// </summary>
public sealed class TextRegionRenderer : IRegionRenderer
{
    /// <inheritdoc />
    public string TypeId => TextRegion.TextTypeId;

    /// <inheritdoc />
    public void Render(IRegion region, in RegionRenderContext context)
    {
        var (canvas, style, state, transform, resources) = context;
        if (region is not TextRegion note) return;

        var origin = transform.ToControlSpace(new NormalizedPoint(0d, 0d));
        var unit = transform.ToControlSpace(new NormalizedPoint(1d, 1d));
        var contentHeight = Math.Abs(unit.Y - origin.Y);
        var fontPixels = (float)(note.FontSize * contentHeight);
        if (fontPixels < 0.5f) return;

        var layout = note.GetLayout();
        var bounds = note.Bounds;
        var topLeft = RenderingUtilities.ToSkPoint(transform, new NormalizedPoint(bounds.Left, bounds.Top));
        var bottomRight = RenderingUtilities.ToSkPoint(transform, new NormalizedPoint(bounds.Right, bounds.Bottom));
        var rect = new SKRect(topLeft.X, topLeft.Y, bottomRight.X, bottomRight.Y);

        if (resources.ConfigureLabelBackgroundPaint(style.LabelStyle?.BackgroundColorHex) is { } background)
        {
            canvas.DrawRect(rect, background);
        }

        var paint = resources.ConfigureTextPaint(style.LabelStyle?.TextColorHex ?? style.StrokeColorHex, fontPixels);
        var metrics = resources.GetFontMetrics(fontPixels);
        var lineHeight = (float)(EstimatingTextMeasurer.LineHeightEm * fontPixels);
        var firstBaseline = rect.Top + (lineHeight - (metrics.Descent - metrics.Ascent)) / 2f - metrics.Ascent;
        for (var i = 0; i < layout.Lines.Count; i++)
        {
            var line = layout.Lines[i];
            if (line.Length == 0) continue;
            if (resources.GetTextBlob(resources.GetText(line, fontPixels), line, fontPixels) is { } blob)
            {
                canvas.DrawText(blob, rect.Left, firstBaseline + i * lineHeight, paint);
            }
        }

        var overlayColor = RenderingUtilities.GetOverlayColor(region, state);
        if (overlayColor != SKColors.Transparent)
        {
            var box = SKRect.Inflate(rect, 3f, 3f);
            canvas.DrawRect(box, resources.ConfigureOverlayPaint(overlayColor, 1.5f));
        }
    }
}
