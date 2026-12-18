using SkiaSharp;

namespace Ambit.Avalonia.Rendering;

/// <summary>
/// Registers the built-in region and decoration renderers.
/// </summary>
public static class BuiltInRenderers
{
    /// <summary>
    /// Registers all built-in region and decoration renderers.
    /// </summary>
    /// <param name="registry">The registry to populate.</param>
    /// <returns>The same registry instance.</returns>
    public static RegionRenderRegistry RegisterBuiltInRenderers(this RegionRenderRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(registry);

        registry.TryRegister(new RectangleRegionRenderer());
        registry.TryRegister(new PolygonRegionRenderer());
        registry.TryRegister(new PolylineRegionRenderer());
        registry.TryRegister(new LineRegionRenderer());
        registry.TryRegister(new EllipseRegionRenderer());
        registry.TryRegister(new PointRegionRenderer());
        registry.TryRegister(new ArrowRegionRenderer());
        registry.TryRegister(new TextRegionRenderer());
        registry.TryRegister(new LabelDecorationRenderer());
        return registry;
    }
}

/// <summary>Renders <see cref="RectangleRegion"/>.</summary>
public sealed class RectangleRegionRenderer : IRegionRenderer
{
    /// <inheritdoc />
    public string TypeId => RectangleRegion.RectangleTypeId;

    /// <inheritdoc />
    public void Render(IRegion region, in RegionRenderContext context)
    {
        var (canvas, style, state, transform, resources) = context;
        var rectangle = (RectangleRegion)region;
        var bounds = rectangle.Bounds;
        var topLeft = RenderingUtilities.ToSkPoint(transform, new NormalizedPoint(bounds.Left, bounds.Top));
        var bottomRight = RenderingUtilities.ToSkPoint(transform, new NormalizedPoint(bounds.Right, bounds.Bottom));
        var rect = new SKRect(topLeft.X, topLeft.Y, bottomRight.X, bottomRight.Y);

        var fillPaint = resources.ConfigureFillPaint(style);
        if (fillPaint is not null)
        {
            canvas.DrawRect(rect, fillPaint);
        }

        canvas.DrawRect(rect, resources.ConfigureStrokePaint(style));

        var overlayColor = RenderingUtilities.GetOverlayColor(region, state);
        if (overlayColor != SKColors.Transparent)
        {
            canvas.DrawRect(rect, resources.ConfigureOverlayPaint(overlayColor, (float)style.StrokeThickness + 1.5f));
        }
    }
}

/// <summary>Renders <see cref="PolygonRegion"/>.</summary>
public sealed class PolygonRegionRenderer : IRegionRenderer
{
    /// <inheritdoc />
    public string TypeId => PolygonRegion.PolygonTypeId;

    /// <inheritdoc />
    public void Render(IRegion region, in RegionRenderContext context)
    {
        var (canvas, style, state, transform, resources) = context;
        var path = resources.SharedPath;
        RenderingUtilities.BuildPath(path, region.Vertices, transform, closed: true);

        var fillPaint = resources.ConfigureFillPaint(style);
        if (fillPaint is not null)
        {
            canvas.DrawPath(path, fillPaint);
        }

        canvas.DrawPath(path, resources.ConfigureStrokePaint(style));
        var overlayColor = RenderingUtilities.GetOverlayColor(region, state);
        if (overlayColor != SKColors.Transparent)
        {
            canvas.DrawPath(path, resources.ConfigureOverlayPaint(overlayColor, (float)style.StrokeThickness + 1.5f));
        }
    }
}

/// <summary>Renders <see cref="PolylineRegion"/>.</summary>
public sealed class PolylineRegionRenderer : IRegionRenderer
{
    /// <inheritdoc />
    public string TypeId => PolylineRegion.PolylineTypeId;

    /// <inheritdoc />
    public void Render(IRegion region, in RegionRenderContext context)
    {
        var (canvas, style, state, transform, resources) = context;
        var path = resources.SharedPath;
        RenderingUtilities.BuildPath(path, region.Vertices, transform, closed: false);
        canvas.DrawPath(path, resources.ConfigureStrokePaint(style));

        var overlayColor = RenderingUtilities.GetOverlayColor(region, state);
        if (overlayColor != SKColors.Transparent)
        {
            canvas.DrawPath(path, resources.ConfigureOverlayPaint(overlayColor, (float)style.StrokeThickness + 1.5f));
        }
    }
}

/// <summary>Renders <see cref="LineRegion"/>.</summary>
public sealed class LineRegionRenderer : IRegionRenderer
{
    /// <inheritdoc />
    public string TypeId => LineRegion.LineTypeId;

    /// <inheritdoc />
    public void Render(IRegion region, in RegionRenderContext context)
    {
        var (canvas, style, state, transform, resources) = context;
        var start = RenderingUtilities.ToSkPoint(transform, region.Vertices[0]);
        var end = RenderingUtilities.ToSkPoint(transform, region.Vertices[1]);

        canvas.DrawLine(start, end, resources.ConfigureStrokePaint(style));

        var overlayColor = RenderingUtilities.GetOverlayColor(region, state);
        if (overlayColor != SKColors.Transparent)
        {
            canvas.DrawLine(start, end, resources.ConfigureOverlayPaint(overlayColor, (float)style.StrokeThickness + 1.5f));
        }
    }
}

/// <summary>Renders <see cref="EllipseRegion"/>.</summary>
public sealed class EllipseRegionRenderer : IRegionRenderer
{
    /// <inheritdoc />
    public string TypeId => EllipseRegion.EllipseTypeId;

    /// <inheritdoc />
    public void Render(IRegion region, in RegionRenderContext context)
    {
        var (canvas, style, state, transform, resources) = context;
        var ellipse = (EllipseRegion)region;
        var bounds = ellipse.Bounds;
        var topLeft = RenderingUtilities.ToSkPoint(transform, new NormalizedPoint(bounds.Left, bounds.Top));
        var bottomRight = RenderingUtilities.ToSkPoint(transform, new NormalizedPoint(bounds.Right, bounds.Bottom));
        var rect = new SKRect(topLeft.X, topLeft.Y, bottomRight.X, bottomRight.Y);

        var fillPaint = resources.ConfigureFillPaint(style);
        if (fillPaint is not null)
        {
            canvas.DrawOval(rect, fillPaint);
        }

        canvas.DrawOval(rect, resources.ConfigureStrokePaint(style));
        var overlayColor = RenderingUtilities.GetOverlayColor(region, state);
        if (overlayColor != SKColors.Transparent)
        {
            canvas.DrawOval(rect, resources.ConfigureOverlayPaint(overlayColor, (float)style.StrokeThickness + 1.5f));
        }
    }
}

/// <summary>Renders <see cref="LabelDecoration"/> text chips.</summary>
public sealed class LabelDecorationRenderer : IDecorationRenderer
{
    /// <inheritdoc />
    public string TypeId => LabelDecoration.LabelDecorationTypeId;

    /// <inheritdoc />
    public void Render(IDecoration decoration, IRegion owner, in RegionRenderContext context)
    {
        var labelDecoration = (LabelDecoration)decoration;
        DrawLabel(context.Canvas, labelDecoration.Anchor, labelDecoration.Text, context.Style.LabelStyle, context.Transform, context.Resources);
    }

    /// <summary>The style used when a label has none of its own.</summary>
    internal static readonly LabelStyle FallbackLabelStyle = new()
    {
        TextColorHex = "#FFFFFF",
        BackgroundColorHex = "#1E293B",
        FontSize = 11d,
        Placement = LabelPlacement.TopLeft
    };

    private static readonly SKColor BorderColor = new(0x47, 0x55, 0x69); // Sleek slate border (#475569)

    internal static void DrawLabel(
        SKCanvas canvas,
        NormalizedPoint anchor,
        string text,
        LabelStyle? style,
        ICoordinateTransform transform,
        SkiaRenderResources resources)
    {
        var resolvedStyle = style ?? FallbackLabelStyle;
        var layout = LayoutLabel(anchor, text, resolvedStyle, transform, resources);

        var backgroundPaint = resources.ConfigureLabelBackgroundPaint(resolvedStyle.BackgroundColorHex);
        if (backgroundPaint is not null)
        {
            canvas.DrawRoundRect(layout.Rect, layout.CornerRadius, layout.CornerRadius, backgroundPaint);
            canvas.DrawRoundRect(layout.Rect, layout.CornerRadius, layout.CornerRadius, resources.ConfigureOverlayPaint(BorderColor, 1.0f));
        }

        if (resources.GetTextBlob(layout.Text, text, layout.FontSize) is { } blob)
        {
            var textPaint = resources.ConfigureTextPaint(resolvedStyle.TextColorHex, layout.FontSize);
            canvas.DrawText(blob, layout.Rect.Left + layout.PaddingX, layout.Rect.Top + layout.PaddingY + layout.FontSize - 1f, textPaint);
        }
    }

    /// <summary>
    /// Computes where a label chip goes, in control pixels, without drawing it. Used for drawing and for culling, so
    /// both agree on the label's extent, including the clamp that keeps it inside the content.
    /// </summary>
    internal static LabelLayout LayoutLabel(
        NormalizedPoint anchor,
        string text,
        LabelStyle style,
        ICoordinateTransform transform,
        SkiaRenderResources resources)
    {
        var zoomFactor = (float)RenderingUtilities.GetZoomFactor(transform);
        var fontSize = (float)Math.Clamp(style.FontSize * zoomFactor, 9d, 28d);
        var measured = resources.GetText(text, fontSize);

        var anchorPoint = RenderingUtilities.ToSkPoint(transform, anchor);
        var imageRect = RenderingUtilities.GetControlRect(transform);
        var paddingX = Math.Clamp(8f * zoomFactor, 5f, 16f);
        var paddingY = Math.Clamp(4f * zoomFactor, 3f, 10f);
        var gap = Math.Clamp(6f * zoomFactor, 4f, 12f);
        var width = measured.Width + (paddingX * 2f);
        var height = fontSize + (paddingY * 2f);

        float left, top;
        switch (style.Placement)
        {
            case LabelPlacement.TopRight:
                left = anchorPoint.X - width;
                top = anchorPoint.Y - height - gap;
                break;
            case LabelPlacement.BottomLeft:
                left = anchorPoint.X;
                top = anchorPoint.Y + gap;
                break;
            case LabelPlacement.BottomRight:
                left = anchorPoint.X - width;
                top = anchorPoint.Y + gap;
                break;
            case LabelPlacement.CenterInside:
                left = anchorPoint.X - width / 2f;
                top = anchorPoint.Y - height / 2f;
                break;
            case LabelPlacement.TopLeft:
            default:
                left = anchorPoint.X;
                top = anchorPoint.Y - height - gap;
                break;
        }

        var rect = new SKRect(left, top, left + width, top + height);
        if (rect.Left < imageRect.Left)
        {
            rect.Offset(imageRect.Left - rect.Left, 0f);
        }
        if (rect.Right > imageRect.Right)
        {
            rect.Offset(imageRect.Right - rect.Right, 0f);
        }
        if (rect.Top < imageRect.Top)
        {
            rect.Offset(0f, imageRect.Top - rect.Top);
        }
        if (rect.Bottom > imageRect.Bottom)
        {
            rect.Offset(0f, imageRect.Bottom - rect.Bottom);
        }

        return new LabelLayout(rect, fontSize, paddingX, paddingY, Math.Clamp(4f * zoomFactor, 3f, 8f), measured);
    }

    /// <summary>The computed placement of a label chip.</summary>
    internal readonly record struct LabelLayout(SKRect Rect, float FontSize, float PaddingX, float PaddingY, float CornerRadius, TextCacheEntry Text);
}
