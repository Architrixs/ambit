using SkiaSharp;

namespace Ambit.Avalonia.Rendering;

/// <summary>
/// Renders <see cref="ArrowRegion"/> as a quadratic curve with an optional head on the end, oriented along the
/// curve's tangent there. The head keeps a fixed pixel size regardless of zoom.
/// </summary>
public sealed class ArrowRegionRenderer : IRegionRenderer
{
    /// <inheritdoc />
    public string TypeId => ArrowRegion.ArrowTypeId;

    /// <inheritdoc />
    public void Render(SKCanvas canvas, IRegion region, RegionRenderState state, ICoordinateTransform transform, SkiaRenderResources resources)
    {
        var style = region.Style;
        var start = RenderingUtilities.ToSkPoint(transform, region.Vertices[0]);
        var control = RenderingUtilities.ToSkPoint(transform, region.Vertices[1]);
        var end = RenderingUtilities.ToSkPoint(transform, region.Vertices[2]);

        var path = resources.SharedPath;
        path.Reset();
        path.MoveTo(start);
        path.QuadTo(control, end);

        var shaft = resources.ConfigureStrokePaint(style);
        canvas.DrawPath(path, shaft);

        var overlayColor = RenderingUtilities.GetOverlayColor(region, state);
        var thickness = (float)style.StrokeThickness;
        if (overlayColor != SKColors.Transparent)
        {
            canvas.DrawPath(path, resources.ConfigureOverlayPaint(overlayColor, thickness + 1.5f));
        }

        if (style.ArrowHeadStyle == ArrowHeadStyle.None) return;

        // Tangent at t = 1 points from the control point to the end; fall back to the chord if they coincide.
        var back = control - end;
        if (back.Length < 0.001f) back = start - end;
        var length = back.Length;
        if (length < 0.001f) return;
        var ux = back.X / length;
        var uy = back.Y / length;

        var size = (float)Math.Max(1d, style.ArrowHeadSizePixels);
        var angle = style.ArrowHeadAngleDegrees * Math.PI / 180d;
        var wingA = Rotate(end, ux, uy, size, angle);
        var wingB = Rotate(end, ux, uy, size, -angle);

        path.Reset();
        if (style.ArrowHeadStyle == ArrowHeadStyle.Filled)
        {
            path.MoveTo(end);
            path.LineTo(wingA);
            path.LineTo(wingB);
            path.Close();
            var fill = resources.FillPaint;
            fill.Color = resources.GetColor(style.StrokeColorHex);
            canvas.DrawPath(path, fill);
        }
        else
        {
            path.MoveTo(wingA);
            path.LineTo(end);
            path.LineTo(wingB);
        }

        // The head is never dashed, even when the shaft is.
        var headPaint = resources.StrokePaint;
        headPaint.Color = resources.GetColor(style.StrokeColorHex);
        headPaint.StrokeWidth = thickness;
        headPaint.PathEffect = null;
        headPaint.StrokeCap = SKStrokeCap.Round;
        headPaint.StrokeJoin = SKStrokeJoin.Round;
        canvas.DrawPath(path, headPaint);
        headPaint.StrokeCap = SKStrokeCap.Butt;
        headPaint.StrokeJoin = SKStrokeJoin.Miter;

        if (overlayColor != SKColors.Transparent)
        {
            canvas.DrawPath(path, resources.ConfigureOverlayPaint(overlayColor, thickness + 1.5f));
        }
    }

    private static SKPoint Rotate(SKPoint origin, float ux, float uy, float size, double angle)
    {
        var cos = (float)Math.Cos(angle);
        var sin = (float)Math.Sin(angle);
        return new SKPoint(
            origin.X + size * (ux * cos - uy * sin),
            origin.Y + size * (ux * sin + uy * cos));
    }
}
