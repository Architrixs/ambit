using Ambit.Avalonia.Heatmaps;
using SkiaSharp;

namespace Ambit.Avalonia.Rendering;

/// <summary>
/// Renders a region collection, decorations, overlays, and optional heatmap in one Skia pass.
/// </summary>
/// <remarks>
/// <para>
/// <b>Layer caching.</b> With <see cref="EnableLayerCaching"/> on (off by default) the renderer keeps recorded drawings
/// of the regions that are not changing and replays them, so a frame only re-draws the <i>live</i> regions: the
/// hovered one, the selected ones, and any whose <see cref="IRegion.Revision"/> changed in the last few frames
/// (a shape being dragged or drawn, an arrow following it). Stacking order is kept exactly: the list is split into
/// runs of non-live regions separated by live ones, each run is cached on its own, and the live regions are drawn
/// between the runs at their own positions, so hovering or selecting a shape never lifts it above its neighbours.
/// Runs that are reused are also kept as device-pixel bitmaps (see <see cref="RasterizeStableLayers"/>), which makes
/// replaying them cost one blit.
/// </para>
/// <para>
/// A cached run is reused only while its regions are the same instances, in the same order, at the same
/// <see cref="IRegion.Revision"/>, with the same <see cref="IsVisible"/> answers (asked again every frame), and while
/// the transform, zoom, content rectangle, viewport, <see cref="StyleFormatter"/>, <see cref="IsVisible"/>,
/// <see cref="TextMeasurer"/> and the renderer registry are unchanged. Anything else a drawing depends on must
/// either bump the region's revision or be followed by <see cref="InvalidateLayerCache"/>: for example a
/// <see cref="StyleFormatter"/> whose answers depend on outside state, or a custom renderer that reads such state.
/// Renderers of regions that are neither hovered nor selected are recorded with the frame's
/// <see cref="RegionRenderState"/>, so they should not depend on its other members.
/// </para>
/// <para>
/// <b>Viewport culling.</b> With <see cref="EnableViewportCulling"/> on, regions whose bounds (widened by
/// stroke, marker and <see cref="CullingSlackPixels"/>) and labels all fall outside the visible area are skipped.
/// Hovered, selected and recently changed regions are never culled. Regions with decorations other than labels are
/// never culled, as their extent is unknown.
/// </para>
/// <para>
/// <b>Threading.</b> Rendering and <see cref="Dispose"/> take a lock, so a renderer can be drawn on Avalonia's render
/// thread and disposed from the UI thread. One renderer caches one region list; sharing it between controls showing
/// different lists is correct but defeats the cache.
/// </para>
/// </remarks>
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

    /// <summary>How many frames a region stays live after its revision last changed.</summary>
    private const byte StickyFrames = 4;

    private readonly RegionRenderRegistry _registry;
    private readonly SkiaRenderResources _resources;
    private SKTypeface? _typeface;
    private bool _drewBlendedRegion;
    private readonly HeatmapRenderer _heatmapRenderer;
    private readonly RegionLayerCache _layerCache = new();
    private readonly object _gate = new();
    private readonly List<(int Start, int Count, RegionLayerEntry? Entry)> _segments = [];
    private bool _disposed;
    private int _cacheEpoch;

    // Per-frame scratch, reused across frames so the steady state allocates nothing.
    private IRegion[] _refs = [];
    private int[] _revisions = [];
    private bool[] _visible = [];
    private bool[] _live = [];
    private byte[] _sticky = [];
    private IRegion[] _previousRefs = [];
    private int[] _previousRevisions = [];
    private int _previousCount = -1;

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
    /// Renderers receive the result as <see cref="RegionRenderContext.Style"/>; the region itself is passed untouched.
    /// With layer caching on, call <see cref="InvalidateLayerCache"/> when the formatter's answers change for reasons
    /// other than the region or the zoom; assigning a new formatter needs no call.
    /// </summary>
    public Func<IRegion, double, RegionStyle?>? StyleFormatter { get; set; }

    /// <summary>
    /// Gets or sets an optional filter deciding which regions are drawn, labels, decorations and handles included.
    /// <see langword="null"/> draws everything. The region list itself is never changed. The filter is asked again for
    /// every region on every frame, so cached layers follow its answers without any extra call.
    /// </summary>
    public Func<IRegion, bool>? IsVisible { get; set; }

    /// <summary>
    /// Gets or sets the measurer handed to text regions before they are drawn. Defaults to a <see cref="SkiaTextMeasurer"/>.
    /// </summary>
    public ITextMeasurer TextMeasurer { get; set; } = new SkiaTextMeasurer();

    /// <summary>
    /// Gets or sets the typeface for labels and text notes, or <see langword="null"/> (the default) for Skia's default
    /// font. Set it when the platform has no usable system fonts, like the browser, or to match your app's font:
    /// <c>SKTypeface.FromStream(AssetLoader.Open(fontUri))</c>. It also applies to <see cref="TextMeasurer"/> when that
    /// is a <see cref="SkiaTextMeasurer"/>. Set it before the renderer is handed to a control so notes are measured with
    /// it from the start. The caller keeps ownership of the typeface.
    /// </summary>
    public SKTypeface? Typeface
    {
        get => _typeface;
        set
        {
            if (ReferenceEquals(_typeface, value)) return;
            _typeface = value;
            _resources.SetTypeface(value);
            if (TextMeasurer is SkiaTextMeasurer measurer) measurer.Typeface = value;
            InvalidateLayerCache();
        }
    }

    /// <summary>
    /// Gets or sets a value indicating whether regions that are not changing are kept as recorded layers and replayed
    /// instead of re-drawn (see the remarks on <see cref="RegionOverlayRenderer"/>). Defaults to <see langword="false"/>:
    /// on a GPU-backed Avalonia canvas, replaying the cached layers measured slower than drawing the shapes directly,
    /// so only turn it on for large, mostly static scenes after measuring.
    /// Turning it off frees the cached layers on the next render.
    /// </summary>
    public bool EnableLayerCaching { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether cached layers that are reused are also kept as bitmaps in device pixels,
    /// so replaying them is a single blit. Costs up to two bitmaps the size of the visible area (about 8 MB each at
    /// 1920 by 1080). Only used when the canvas transform is a plain scale and offset. Turn it off when rendering to a
    /// vector target such as a PDF or picture, where layers should stay vector. Defaults to <see langword="true"/>.
    /// </summary>
    public bool RasterizeStableLayers { get; set; } = true;

    /// <summary>
    /// Gets or sets a value indicating whether regions entirely outside the visible area are skipped.
    /// Defaults to <see langword="true"/>.
    /// </summary>
    public bool EnableViewportCulling { get; set; } = true;

    /// <summary>
    /// Gets or sets the extra margin, in control pixels, added around a region's bounds before it is culled. Raise it
    /// for custom renderers that draw further outside their region's bounds. Defaults to 24.
    /// </summary>
    public float CullingSlackPixels { get; set; } = 24f;

    /// <summary>
    /// Gets the duration of the last render pass in milliseconds.
    /// </summary>
    public double LastRenderTimeMs { get; private set; }

    /// <summary>Gets the number of cached layers; for tests.</summary>
    internal int CachedLayerCount
    {
        get
        {
            lock (_gate) return _layerCache.EntryCount;
        }
    }

    /// <summary>Gets the number of cached layers that hold a bitmap copy; for tests.</summary>
    internal int RasterLayerCount
    {
        get
        {
            lock (_gate) return _layerCache.RasterCount;
        }
    }

    /// <summary>
    /// Drops every cached layer, so the next frame draws everything afresh. Call it when something a drawing depends on
    /// changed without changing a region's <see cref="IRegion.Revision"/> or any of the renderer's properties, such as
    /// outside state read by a <see cref="StyleFormatter"/> or a custom renderer. Safe to call from any thread.
    /// </summary>
    public void InvalidateLayerCache() => Interlocked.Increment(ref _cacheEpoch);

    /// <summary>
    /// Renders a full overlay pass. The visible area used for culling and caching is taken from the canvas clip; prefer
    /// the overload taking a viewport when the canvas may be clipped to a changing dirty rectangle.
    /// </summary>
    /// <param name="canvas">The destination canvas.</param>
    /// <param name="regions">The regions to render.</param>
    /// <param name="state">The transient render state.</param>
    /// <param name="transform">The coordinate transform.</param>
    /// <param name="heatmap">The optional heatmap layer.</param>
    /// <param name="cellGrid">The optional cell grid.</param>
    /// <param name="backgroundImage">The optional background image, stretched over the content.</param>
    public void Render(SKCanvas canvas, IReadOnlyList<IRegion> regions, RegionRenderState state, ICoordinateTransform transform, HeatmapLayer? heatmap = null, ICellGrid? cellGrid = null, SKBitmap? backgroundImage = null)
        => RenderCore(canvas, regions, state, transform, null, heatmap, cellGrid, backgroundImage);

    /// <summary>
    /// Renders a full overlay pass, treating <paramref name="viewport"/> as the visible area for culling and caching.
    /// Pass the full bounds of the hosting control: cached layers then stay complete even when a frame only repaints part of it.
    /// </summary>
    /// <param name="canvas">The destination canvas.</param>
    /// <param name="regions">The regions to render.</param>
    /// <param name="state">The transient render state.</param>
    /// <param name="transform">The coordinate transform.</param>
    /// <param name="viewport">The visible area, in the canvas's local (control) coordinates.</param>
    /// <param name="heatmap">The optional heatmap layer.</param>
    /// <param name="cellGrid">The optional cell grid.</param>
    /// <param name="backgroundImage">The optional background image, stretched over the content.</param>
    public void Render(SKCanvas canvas, IReadOnlyList<IRegion> regions, RegionRenderState state, ICoordinateTransform transform, SKRect viewport, HeatmapLayer? heatmap = null, ICellGrid? cellGrid = null, SKBitmap? backgroundImage = null)
        => RenderCore(canvas, regions, state, transform, viewport, heatmap, cellGrid, backgroundImage);

    private void RenderCore(SKCanvas canvas, IReadOnlyList<IRegion> regions, RegionRenderState state, ICoordinateTransform transform, SKRect? viewport, HeatmapLayer? heatmap, ICellGrid? cellGrid, SKBitmap? backgroundImage)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();

        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(regions);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(transform);

        lock (_gate)
        {
            if (_disposed) return;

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

            // Layers that only paint a heatmap or grid pass no regions; leave the region cache alone for them.
            if (regions.Count > 0)
            {
                RenderRegions(canvas, regions, state, transform, imageRect, viewport ?? canvas.LocalClipBounds);
            }

            if (state.MarqueeBounds is { } marquee)
            {
                RenderMarquee(canvas, marquee, transform);
            }

            canvas.Restore();
        }

        LastRenderTimeMs = sw.Elapsed.TotalMilliseconds;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            _layerCache.Dispose();
            (TextMeasurer as IDisposable)?.Dispose();
            _heatmapRenderer.Dispose();
            _resources.Dispose();
            _refs = [];
            _previousRefs = [];
        }
    }

    private void RenderRegions(SKCanvas canvas, IReadOnlyList<IRegion> regions, RegionRenderState state, ICoordinateTransform transform, SKRect imageRect, SKRect viewport)
    {
        var zoom = RenderingUtilities.GetZoomFactor(transform);
        var contentAspect = RenderingUtilities.GetContentAspectRatio(transform);
        var cull = viewport;
        if (!cull.IntersectsWith(imageRect)) cull = SKRect.Empty;
        else cull.Intersect(imageRect);

        var count = regions.Count;
        EnsureCapacity(count);
        var isVisible = IsVisible;
        var measurer = TextMeasurer;
        for (var index = 0; index < count; index++)
        {
            var region = regions[index];
            var visible = isVisible is null || isVisible(region);
            // Text regions get their layout context before their revision is read: it may change their bounds.
            if (visible && region is ITextLayoutAware textAware) textAware.SetLayoutContext(measurer, contentAspect);
            _refs[index] = region;
            _revisions[index] = region.Revision;
            _visible[index] = visible;
        }

        MarkLive(count, state);

        var culling = EnableViewportCulling;
        if (!EnableLayerCaching)
        {
            _layerCache.Clear();
            for (var index = 0; index < count; index++)
            {
                if (_visible[index]) DrawRegion(canvas, _refs[index], state, transform, zoom, cull, culling && !_live[index]);
            }

            return;
        }

        var p0 = transform.ToControlSpace(new NormalizedPoint(0d, 0d));
        var px = transform.ToControlSpace(new NormalizedPoint(1d, 0d));
        var py = transform.ToControlSpace(new NormalizedPoint(0d, 1d));
        var key = new RegionLayerKey(
            transform, p0, px, py, zoom, contentAspect, imageRect, cull,
            StyleFormatter, isVisible, measurer, _registry, _registry.Version,
            Volatile.Read(ref _cacheEpoch), culling, CullingSlackPixels);
        _layerCache.BeginFrame(key);

        // Split the list into runs of non-live regions; live regions and short runs are drawn directly between them.
        _segments.Clear();
        var runStart = -1;
        for (var index = 0; index <= count; index++)
        {
            if (index < count && !_live[index])
            {
                if (runStart < 0) runStart = index;
                continue;
            }

            if (runStart >= 0)
            {
                var length = index - runStart;
                if (length >= RegionLayerCache.MinSegmentLength && _segments.Count < RegionLayerCache.MaxSegments)
                {
                    _segments.Add((runStart, length, _layerCache.Find(runStart, length, _refs, _revisions, _visible)));
                }

                runStart = -1;
            }
        }

        // Record the runs the cache did not have.
        for (var segmentIndex = 0; segmentIndex < _segments.Count; segmentIndex++)
        {
            var (start, length, entry) = _segments[segmentIndex];
            if (entry is not null) continue;

            var recording = _layerCache.BeginRecording(cull.IsEmpty ? imageRect : cull);
            _drewBlendedRegion = false;
            for (var index = start; index < start + length; index++)
            {
                if (_visible[index]) DrawRegion(recording, _refs[index], state, transform, zoom, cull, culling);
            }

            var recorded = _layerCache.EndRecording(start, length, _refs, _revisions, _visible);
            recorded.Blends = _drewBlendedRegion;
            _segments[segmentIndex] = (start, length, recorded);
        }

        _layerCache.UpdateRasterCopies(RasterizeStableLayers, canvas.TotalMatrix, cull);

        var next = 0;
        for (var index = 0; index < count;)
        {
            if (next < _segments.Count && _segments[next].Start == index)
            {
                RegionLayerCache.Draw(canvas, _segments[next].Entry!);
                index += _segments[next].Count;
                next++;
                continue;
            }

            if (_visible[index]) DrawRegion(canvas, _refs[index], state, transform, zoom, cull, culling && !_live[index]);
            index++;
        }

        _layerCache.EndFrame();
    }

    /// <summary>
    /// Marks which regions must be drawn directly this frame: hovered, selected, or recently changed.
    /// </summary>
    private void MarkLive(int count, RegionRenderState state)
    {
        // A region has "changed" when the same index held a different instance or revision last frame. Mass changes
        // (a load, an insert near the front) are not treated as live: their runs are simply re-recorded.
        var changed = 0;
        var hasPrevious = _previousCount >= 0;
        if (hasPrevious)
        {
            for (var index = 0; index < count; index++)
            {
                if (HasChanged(index)) changed++;
            }
        }

        var trackChanges = hasPrevious && changed <= Math.Max(8, count / 8);
        var hovered = state.HoveredRegionId;
        for (var index = 0; index < count; index++)
        {
            if (!trackChanges) _sticky[index] = 0;
            else if (HasChanged(index)) _sticky[index] = StickyFrames;
            else if (_sticky[index] > 0) _sticky[index]--;

            var id = _refs[index].Id;
            _live[index] = _visible[index] && (_sticky[index] > 0 || id == hovered || state.IsSelected(id));
        }

        Array.Copy(_refs, _previousRefs, count);
        Array.Copy(_revisions, _previousRevisions, count);
        if (_previousCount > count) Array.Clear(_previousRefs, count, _previousCount - count);
        _previousCount = count;
    }

    private bool HasChanged(int index) =>
        index >= _previousCount || !ReferenceEquals(_previousRefs[index], _refs[index]) || _previousRevisions[index] != _revisions[index];

    private void EnsureCapacity(int count)
    {
        if (_refs.Length < count)
        {
            var size = Math.Max(count, _refs.Length * 2);
            Array.Resize(ref _refs, size);
            Array.Resize(ref _revisions, size);
            Array.Resize(ref _visible, size);
            Array.Resize(ref _live, size);
            Array.Resize(ref _sticky, size);
            Array.Resize(ref _previousRefs, size);
            Array.Resize(ref _previousRevisions, size);
        }
        else if (_refs.Length > count)
        {
            // Drop references to regions no longer in the list.
            Array.Clear(_refs, count, _refs.Length - count);
        }
    }

    private void DrawRegion(SKCanvas canvas, IRegion region, RegionRenderState state, ICoordinateTransform transform, double zoom, SKRect cull, bool cullable)
    {
        var style = StyleFormatter?.Invoke(region, zoom) ?? region.Style;
        if (cullable && !IsInView(region, style, transform, cull))
        {
            return;
        }

        var context = new RegionRenderContext(canvas, style, state, transform, _resources);
        var blended = style.BlendMode != RegionBlendMode.Normal;
        if (blended)
        {
            // The shape is drawn into its own layer, which is then blended onto the canvas in one go, so a fill and
            // stroke that overlap don't blend with each other. Labels and decorations stay outside it.
            _drewBlendedRegion = true;
            var paint = _resources.ConfigureBlendLayerPaint(style.BlendMode);
            if (RenderingUtilities.TryGetControlBounds(region, transform, out var bounds))
            {
                var slack = (float)((2d * style.StrokeThickness) + (3d * style.PointRadiusPixels) + style.PointRingThickness + style.ArrowHeadSizePixels + 6d);
                bounds.Inflate(slack, slack);
                canvas.SaveLayer(bounds, paint);
            }
            else
            {
                canvas.SaveLayer(paint);
            }
        }

        _registry.GetRegionRenderer(region.TypeId).Render(region, in context);
        if (blended) canvas.Restore();

        for (var decorationIndex = 0; decorationIndex < region.Decorations.Count; decorationIndex++)
        {
            var decoration = region.Decorations[decorationIndex];
            _registry.GetDecorationRenderer(decoration.TypeId).Render(decoration, region, in context);
        }

        if (!string.IsNullOrWhiteSpace(region.Label))
        {
            var labelStyle = style.LabelStyle ?? DefaultLabelStyle;
            var labelAnchor = labelStyle.AnchorOverride ?? RenderingUtilities.GetLabelAnchor(region, labelStyle.Placement);
            LabelDecorationRenderer.DrawLabel(canvas, labelAnchor, region.Label, labelStyle, transform, _resources);
        }

        if (region is IHandleProvider handleProvider && (state.ShowsSelectionHandles(region.Id) || region.Id == state.HoveredRegionId))
        {
            RenderHandles(canvas, handleProvider.GetHandles(), style.DefaultHandleStyle, state, transform);
        }
    }

    /// <summary>
    /// Determines whether anything a region draws can reach the visible area: its widened bounds, its label, or its
    /// label decorations. Unknown decorations keep a region in view.
    /// </summary>
    private bool IsInView(IRegion region, RegionStyle style, ICoordinateTransform transform, SKRect cull)
    {
        if (cull.IsEmpty) return false;
        if (!RenderingUtilities.TryGetControlBounds(region, transform, out var body)) return true;

        // Covers stroke and selection overlay, point markers with ring and pin, and arrow heads.
        var slack = (float)((2d * style.StrokeThickness) + (3d * style.PointRadiusPixels) + style.PointRingThickness + style.ArrowHeadSizePixels + 6d) + CullingSlackPixels;
        body.Inflate(slack, slack);
        if (body.IntersectsWith(cull)) return true;

        if (!string.IsNullOrWhiteSpace(region.Label))
        {
            var labelStyle = style.LabelStyle ?? DefaultLabelStyle;
            var anchor = labelStyle.AnchorOverride ?? RenderingUtilities.GetLabelAnchor(region, labelStyle.Placement);
            if (LabelIntersects(anchor, region.Label, labelStyle, transform, cull)) return true;
        }

        for (var index = 0; index < region.Decorations.Count; index++)
        {
            if (region.Decorations[index] is not LabelDecoration label) return true;
            if (LabelIntersects(label.Anchor, label.Text, style.LabelStyle ?? LabelDecorationRenderer.FallbackLabelStyle, transform, cull)) return true;
        }

        return false;
    }

    private bool LabelIntersects(NormalizedPoint anchor, string text, LabelStyle style, ICoordinateTransform transform, SKRect cull)
    {
        var rect = LabelDecorationRenderer.LayoutLabel(anchor, text, style, transform, _resources).Rect;
        rect.Inflate(2f, 2f);
        return rect.IntersectsWith(cull);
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
