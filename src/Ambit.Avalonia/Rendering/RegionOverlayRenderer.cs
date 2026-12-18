using Ambit.Avalonia.Heatmaps;
using SkiaSharp;

namespace Ambit.Avalonia.Rendering;

/// <summary>
/// Renders a region collection, decorations, overlays, and optional heatmap in one Skia pass.
/// </summary>
public sealed class RegionOverlayRenderer : IDisposable
{
    private static readonly LabelStyle DefaultLabelStyle = new()
    {
        TextColorHex = "#FFFFFF",
        BackgroundColorHex = "#1E293B",
        FontSize = 11.0,
        Placement = LabelPlacement.TopLeft
    };

    private static readonly SKColor MarqueeStrokeColor = new(0x3B, 0x82, 0xF6);
    private static readonly SKColor MarqueeFillColor = new(0x3B, 0x82, 0xF6, 0x28);
    private static readonly SKPathEffect MarqueeDash = SKPathEffect.CreateDash([4f, 3f], 0f);

    private readonly RegionRenderRegistry _registry;
    private readonly SkiaRenderResources _resources;
    private readonly HeatmapRenderer _heatmapRenderer;

    /// <summary>
    /// Initializes a new instance of the <see cref="RegionOverlayRenderer"/> class.
    /// </summary>
    /// <param name="registry">The renderer registry to use.</param>
    public RegionOverlayRenderer(RegionRenderRegistry? registry = null)
    {
        _registry = registry ?? new RegionRenderRegistry().RegisterBuiltInRenderers();
        _resources = new SkiaRenderResources();
        _heatmapRenderer = new HeatmapRenderer();
    }

    /// <summary>
    /// Gets or sets an optional formatter that can override the style used to render a region.
    /// Return <c>null</c> to use the region's own <see cref="IRegion.Style"/>. The second argument is the current zoom factor.
    /// </summary>
    public Func<IRegion, double, RegionStyle?>? StyleFormatter { get; set; }

    /// <summary>
    /// Gets or sets an optional filter deciding which regions are drawn, labels, decorations and handles included.
    /// <see langword="null"/> draws everything. The region list itself is never changed.
    /// </summary>
    public Func<IRegion, bool>? IsVisible { get; set; }

    /// <summary>
    /// Gets or sets the measurer handed to text regions before they are drawn. Defaults to a <see cref="SkiaTextMeasurer"/>.
    /// </summary>
    public ITextMeasurer TextMeasurer { get; set; } = new SkiaTextMeasurer();

    /// <summary>
    /// Gets the duration of the last render pass in milliseconds.
    /// </summary>
    public double LastRenderTimeMs { get; private set; }

    /// <summary>
    /// Renders a full overlay pass.
    /// </summary>
    /// <param name="canvas">The destination canvas.</param>
    /// <param name="regions">The regions to render.</param>
    /// <param name="state">The transient render state.</param>
    /// <param name="transform">The coordinate transform.</param>
    /// <param name="heatmap">The optional heatmap layer.</param>
    public void Render(SKCanvas canvas, IReadOnlyList<IRegion> regions, RegionRenderState state, ICoordinateTransform transform, HeatmapLayer? heatmap = null, ICellGrid? cellGrid = null, SKBitmap? backgroundImage = null)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();

        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(regions);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(transform);

        var imageRect = RenderingUtilities.GetControlRect(transform);
        canvas.Save();
        canvas.ClipRect(imageRect);

        if (backgroundImage is not null)
        {
            var tl = transform.ToControlSpace(new NormalizedPoint(0, 0));
            var br = transform.ToControlSpace(new NormalizedPoint(1, 1));
            var destRect = new SKRect((float)tl.X, (float)tl.Y, (float)br.X, (float)br.Y);
            canvas.DrawBitmap(backgroundImage, destRect);
        }

        if (heatmap is not null)
        {
            _heatmapRenderer.Render(canvas, heatmap, transform, _resources);
        }

        if (cellGrid is not null)
        {
            RenderCellGrid(canvas, cellGrid, state, transform);
        }

        var zoom = RenderingUtilities.GetZoomFactor(transform);
        var contentAspect = RenderingUtilities.GetContentAspectRatio(transform);
        for (var index = 0; index < regions.Count; index++)
        {
            var region = regions[index];
            if (IsVisible is { } isVisible && !isVisible(region)) continue;
            var effectiveRegion = region;
            if (region is ITextLayoutAware textAware) textAware.SetLayoutContext(TextMeasurer, contentAspect);
            // Text notes read their own text and layout, so they skip the style-override wrapper.
            if (region is not TextRegion && StyleFormatter?.Invoke(region, zoom) is { } overrideStyle)
            {
                effectiveRegion = new StyledRegionWrapper(region, overrideStyle);
            }
            _registry.GetRegionRenderer(effectiveRegion.TypeId).Render(canvas, effectiveRegion, state, transform, _resources);

            for (var decorationIndex = 0; decorationIndex < effectiveRegion.Decorations.Count; decorationIndex++)
            {
                var decoration = effectiveRegion.Decorations[decorationIndex];
                _registry.GetDecorationRenderer(decoration.TypeId).Render(canvas, decoration, effectiveRegion, state, transform, _resources);
            }

            if (!string.IsNullOrWhiteSpace(effectiveRegion.Label))
            {
                var labelStyle = effectiveRegion.Style.LabelStyle ?? DefaultLabelStyle;
                var labelAnchor = labelStyle.AnchorOverride ?? RenderingUtilities.GetLabelAnchor(effectiveRegion, labelStyle.Placement);
                LabelDecorationRenderer.DrawLabel(canvas, labelAnchor, effectiveRegion.Label, labelStyle, transform, _resources);
            }

            if (effectiveRegion is IHandleProvider handleProvider && (state.ShowsSelectionHandles(effectiveRegion.Id) || effectiveRegion.Id == state.HoveredRegionId))
            {
                RenderHandles(canvas, handleProvider.GetHandles(), effectiveRegion.Style.DefaultHandleStyle, state, transform);
            }
        }

        if (state.MarqueeBounds is { } marquee)
        {
            RenderMarquee(canvas, marquee, transform);
        }

        canvas.Restore();
        LastRenderTimeMs = sw.Elapsed.TotalMilliseconds;
    }

    private sealed class StyledRegionWrapper : IRegion
    {
        private readonly IRegion _inner;
        public StyledRegionWrapper(IRegion inner, RegionStyle style) { _inner = inner; Style = style; }
        public Guid Id => _inner.Id;
        public string TypeId => _inner.TypeId;
        public IReadOnlyList<NormalizedPoint> Vertices => _inner.Vertices;
        public IReadOnlyList<IDecoration> Decorations => _inner.Decorations;
        public RegionStyle Style { get; }
        public string? Label => _inner.Label;
        public int Revision => _inner.Revision;
        public Guid? GroupId => _inner.GroupId;
        public bool IsOpenPath => _inner.IsOpenPath;
        public double Area => _inner.Area;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        (TextMeasurer as IDisposable)?.Dispose();
        _heatmapRenderer.Dispose();
        _resources.Dispose();
    }

    private void RenderCellGrid(SKCanvas canvas, ICellGrid grid, RegionRenderState state, ICoordinateTransform transform)
    {
        var linePaint = _resources.StrokePaint;
        linePaint.Color = new SKColor(128, 128, 128, 80); // Semi-transparent gray
        linePaint.StrokeWidth = 1.0f;
        linePaint.PathEffect = null;

        var fillPaint = _resources.FillPaint;
        fillPaint.Color = new SKColor(244, 63, 94, 100); // Semi-transparent rose (#F43F5E with opacity)

        var rows = grid.Rows;
        var cols = grid.Columns;

        // Draw grid lines
        for (var r = 0; r <= rows; r++)
        {
            var p1 = RenderingUtilities.ToSkPoint(transform, new NormalizedPoint(0, (double)r / rows));
            var p2 = RenderingUtilities.ToSkPoint(transform, new NormalizedPoint(1, (double)r / rows));
            canvas.DrawLine(p1, p2, linePaint);
        }

        for (var c = 0; c <= cols; c++)
        {
            var p1 = RenderingUtilities.ToSkPoint(transform, new NormalizedPoint((double)c / cols, 0));
            var p2 = RenderingUtilities.ToSkPoint(transform, new NormalizedPoint((double)c / cols, 1));
            canvas.DrawLine(p1, p2, linePaint);
        }

        // Fill selected cells
        if (state.SelectedCells is not null)
        {
            foreach (var cell in state.SelectedCells)
            {
                var r = cell.Row;
                var c = cell.Col;
                if (r >= 0 && r < rows && c >= 0 && c < cols)
                {
                    var topLeft = RenderingUtilities.ToSkPoint(transform, new NormalizedPoint((double)c / cols, (double)r / rows));
                    var bottomRight = RenderingUtilities.ToSkPoint(transform, new NormalizedPoint((double)(c + 1) / cols, (double)(r + 1) / rows));
                    canvas.DrawRect(new SKRect(topLeft.X, topLeft.Y, bottomRight.X, bottomRight.Y), fillPaint);
                }
            }
        }

        // Fill hovered cell preview
        if (state.HoveredCell is { } hovered && hovered.Row >= 0 && hovered.Row < rows && hovered.Col >= 0 && hovered.Col < cols)
        {
            var topLeft = RenderingUtilities.ToSkPoint(transform, new NormalizedPoint((double)hovered.Col / cols, (double)hovered.Row / rows));
            var bottomRight = RenderingUtilities.ToSkPoint(transform, new NormalizedPoint((double)(hovered.Col + 1) / cols, (double)(hovered.Row + 1) / rows));
            fillPaint.Color = new SKColor(255, 255, 255, 60); // Subtle light highlight overlay for hovered cell
            canvas.DrawRect(new SKRect(topLeft.X, topLeft.Y, bottomRight.X, bottomRight.Y), fillPaint);
        }
    }

    private void RenderMarquee(SKCanvas canvas, NormalizedBounds bounds, ICoordinateTransform transform)
    {
        var topLeft = RenderingUtilities.ToSkPoint(transform, new NormalizedPoint(bounds.Left, bounds.Top));
        var bottomRight = RenderingUtilities.ToSkPoint(transform, new NormalizedPoint(bounds.Right, bounds.Bottom));
        var rect = new SKRect(topLeft.X, topLeft.Y, bottomRight.X, bottomRight.Y);

        var fill = _resources.FillPaint;
        fill.Color = MarqueeFillColor;
        canvas.DrawRect(rect, fill);

        var stroke = _resources.ConfigureOverlayPaint(MarqueeStrokeColor, 1f);
        stroke.PathEffect = MarqueeDash;
        canvas.DrawRect(rect, stroke);
        stroke.PathEffect = null;
    }

    private void RenderHandles(
        SKCanvas canvas,
        IReadOnlyList<RegionHandle> handles,
        HandleStyle style,
        RegionRenderState state,
        ICoordinateTransform transform)
    {
        _resources.ConfigureHandlePaints(style);
        var radius = (float)(style.RadiusPixels * Math.Max(1.0, state.HandleScale));

        for (var index = 0; index < handles.Count; index++)
        {
            var handle = handles[index];
            var point = RenderingUtilities.ToSkPoint(transform, handle.Position);
            canvas.DrawCircle(point, radius, _resources.HandleFillPaint);
            canvas.DrawCircle(point, radius, _resources.HandleStrokePaint);

            if (state.HoveredHandleIndex == handle.Index)
            {
                canvas.DrawCircle(point, radius + 2f, _resources.ConfigureOverlayPaint(new SKColor(0xFF, 0xC8, 0x3D), 1.5f));
            }
        }
    }
}
