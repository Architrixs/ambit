using SkiaSharp;

namespace Ambit.Avalonia.Rendering;

/// <summary>
/// Renders <see cref="PointRegion"/> markers at a fixed pixel size, independent of zoom.
/// </summary>
public sealed class PointRegionRenderer : IRegionRenderer
{
    /// <inheritdoc />
    public string TypeId => PointRegion.PointTypeId;

    /// <inheritdoc />
    public void Render(IRegion region, in RegionRenderContext context)
    {
        var (canvas, style, state, transform, resources) = context;
        // PointRegion.Vertices builds a one-element array per call; read the position directly instead.
        var center = RenderingUtilities.ToSkPoint(transform, region is PointRegion point ? point.Position : region.Vertices[0]);
        var radius = (float)Math.Max(1d, style.PointRadiusPixels);
        var thickness = (float)Math.Max(1d, style.StrokeThickness);
        var color = resources.GetColor(style.StrokeColorHex);

        // Outer highlight ring sits just outside the marker.
        if (!string.IsNullOrWhiteSpace(style.PointRingColorHex))
        {
            var ringThickness = (float)Math.Max(0.5d, style.PointRingThickness);
            var ring = resources.ConfigureOverlayPaint(resources.GetColor(style.PointRingColorHex), ringThickness);
            var ringCenter = style.PointMarkerShape == PointMarkerShape.Pin
                ? new SKPoint(center.X, center.Y - radius * 1.6f)
                : center;
            canvas.DrawCircle(ringCenter, radius + 2f + ringThickness / 2f, ring);
        }

        var fill = resources.FillPaint;
        var stroke = resources.StrokePaint;
        fill.Color = color;
        stroke.Color = color;
        stroke.StrokeWidth = thickness;
        stroke.PathEffect = null;

        switch (style.PointMarkerShape)
        {
            case PointMarkerShape.Ring:
                canvas.DrawCircle(center, radius, stroke);
                break;
            case PointMarkerShape.Cross:
                canvas.DrawLine(center.X - radius, center.Y, center.X + radius, center.Y, stroke);
                canvas.DrawLine(center.X, center.Y - radius, center.X, center.Y + radius, stroke);
                break;
            case PointMarkerShape.Pin:
                DrawPin(canvas, center, radius, fill, resources);
                break;
            default:
                canvas.DrawCircle(center, radius, fill);
                break;
        }

        var overlayColor = RenderingUtilities.GetOverlayColor(region, state);
        if (overlayColor != SKColors.Transparent)
        {
            var overlay = resources.ConfigureOverlayPaint(overlayColor, thickness + 1.5f);
            var overlayCenter = style.PointMarkerShape == PointMarkerShape.Pin
                ? new SKPoint(center.X, center.Y - radius * 1.6f)
                : center;
            canvas.DrawCircle(overlayCenter, radius + 3f + (string.IsNullOrWhiteSpace(style.PointRingColorHex) ? 0f : (float)style.PointRingThickness + 2f), overlay);
        }
    }

    private static void DrawPin(SKCanvas canvas, SKPoint tip, float radius, SKPaint fill, SkiaRenderResources resources)
    {
        var headCenter = new SKPoint(tip.X, tip.Y - radius * 1.6f);
        var path = resources.SharedPath;
        path.Reset();
        path.AddCircle(headCenter.X, headCenter.Y, radius);
        path.MoveTo(tip.X - radius * 0.8f, headCenter.Y + radius * 0.6f);
        path.LineTo(tip.X, tip.Y);
        path.LineTo(tip.X + radius * 0.8f, headCenter.Y + radius * 0.6f);
        path.Close();
        canvas.DrawPath(path, fill);

        // Punch a light centre so the pin reads as a pin rather than a blob.
        var oldColor = fill.Color;
        fill.Color = SKColors.White.WithAlpha(220);
        canvas.DrawCircle(headCenter, radius * 0.35f, fill);
        fill.Color = oldColor;
    }
}
