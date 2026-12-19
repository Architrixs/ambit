using SkiaSharp;

namespace Ambit.Avalonia.Rendering;

/// <summary>
/// Everything outside the regions themselves that decides how a cached layer looks. When any of it changes, every
/// cached layer is dropped.
/// </summary>
internal readonly record struct RegionLayerKey(
    ICoordinateTransform Transform,
    ControlPoint Origin,
    ControlPoint UnitX,
    ControlPoint UnitY,
    double Zoom,
    double ContentAspect,
    SKRect ImageRect,
    SKRect CullRect,
    Func<IRegion, double, RegionStyle?>? StyleFormatter,
    Func<IRegion, bool>? IsVisible,
    ITextMeasurer TextMeasurer,
    RegionRenderRegistry Registry,
    int RegistryVersion,
    int Epoch,
    bool Culling,
    float CullingSlack);

/// <summary>
/// One cached run of consecutive, non-live regions: a recorded <see cref="SKPicture"/> and, once the run has been
/// reused, optionally a device-pixel raster copy of it.
/// </summary>
internal sealed class RegionLayerEntry : IDisposable
{
    public RegionLayerEntry(int start, int count, SKPicture picture, IRegion[] refs, int[] revisions, bool[] visible)
    {
        Start = start;
        Count = count;
        Picture = picture;
        Regions = new IRegion[count];
        Revisions = new int[count];
        Visible = new bool[count];
        Array.Copy(refs, start, Regions, 0, count);
        Array.Copy(revisions, start, Revisions, 0, count);
        Array.Copy(visible, start, Visible, 0, count);
    }

    /// <summary>Gets the index of the first region in the run.</summary>
    public int Start { get; }

    /// <summary>Gets the number of regions in the run.</summary>
    public int Count { get; }

    /// <summary>Gets the recorded drawing of the run.</summary>
    public SKPicture Picture { get; }

    /// <summary>Gets the region references the picture was recorded from.</summary>
    public IRegion[] Regions { get; }

    /// <summary>Gets each region's <see cref="IRegion.Revision"/> at recording time.</summary>
    public int[] Revisions { get; }

    /// <summary>Gets each region's visibility at recording time.</summary>
    public bool[] Visible { get; }

    /// <summary>
    /// Gets or sets a value indicating whether the run blends with what is under it. Such a run is never copied to a
    /// bitmap: the copy is drawn over transparency, which would lose the blend.
    /// </summary>
    public bool Blends { get; set; }

    /// <summary>Gets or sets how many frames reused the entry after it was recorded.</summary>
    public int Hits { get; set; }

    /// <summary>Gets or sets a value indicating whether the current frame uses the entry.</summary>
    public bool Used { get; set; }

    /// <summary>Gets or sets the raster copy, in device pixels; <see langword="null"/> when not rasterized.</summary>
    public SKImage? Image { get; set; }

    /// <summary>Gets or sets the surface backing <see cref="Image"/>.</summary>
    public SKSurface? Surface { get; set; }

    /// <summary>Gets or sets the canvas matrix the raster copy was made under.</summary>
    public SKMatrix ImageMatrix { get; set; }

    /// <summary>Gets or sets the device-pixel rectangle the raster copy covers.</summary>
    public SKRectI ImageRect { get; set; }

    /// <summary>
    /// Determines whether the entry was recorded from exactly these regions, in this order, at these revisions and visibilities.
    /// </summary>
    public bool Matches(int start, int count, IRegion[] refs, int[] revisions, bool[] visible)
    {
        if (start != Start || count != Count) return false;
        for (var index = 0; index < count; index++)
        {
            var source = start + index;
            if (!ReferenceEquals(Regions[index], refs[source])
                || Revisions[index] != revisions[source]
                || Visible[index] != visible[source])
            {
                return false;
            }
        }

        return true;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        Image?.Dispose();
        Image = null;
        Picture.Dispose();
    }
}

/// <summary>
/// Retains recorded drawings of the runs of regions that are not changing, so a frame only re-draws the few regions
/// that are hovered, selected or being edited. Not thread-safe; the owning renderer serializes access.
/// </summary>
internal sealed class RegionLayerCache : IDisposable
{
    /// <summary>Runs shorter than this are drawn directly; recording them saves too little.</summary>
    internal const int MinSegmentLength = 8;

    /// <summary>The most runs cached per frame; any further runs are drawn directly.</summary>
    internal const int MaxSegments = 16;

    /// <summary>The most runs kept as raster copies, which cost one device-sized bitmap each.</summary>
    internal const int MaxRasterLayers = 2;

    private const long MaxRasterPixels = 4096L * 4096L;

    private readonly SKPictureRecorder _recorder = new();
    private readonly List<(SKSurface Surface, int Width, int Height)> _surfacePool = [];
    private List<RegionLayerEntry> _entries = [];
    private List<RegionLayerEntry> _next = [];
    private RegionLayerKey _key;
    private bool _hasKey;
    private int _cursor;

    /// <summary>Gets the number of cached runs.</summary>
    public int EntryCount => _entries.Count;

    /// <summary>Gets the number of cached runs that currently hold a raster copy.</summary>
    public int RasterCount
    {
        get
        {
            var count = 0;
            foreach (var entry in _entries)
            {
                if (entry.Image is not null) count++;
            }

            return count;
        }
    }

    /// <summary>
    /// Starts a frame: drops everything when <paramref name="key"/> differs from the previous frame's.
    /// </summary>
    public void BeginFrame(in RegionLayerKey key)
    {
        if (!_hasKey || !key.Equals(_key))
        {
            DisposeEntries(_entries);
            _key = key;
            _hasKey = true;
        }

        _cursor = 0;
        _next.Clear();
    }

    /// <summary>
    /// Finds the previous frame's entry for exactly this run and marks it used, or returns <see langword="null"/>.
    /// Runs must be looked up in increasing <paramref name="start"/> order within a frame.
    /// </summary>
    public RegionLayerEntry? Find(int start, int count, IRegion[] refs, int[] revisions, bool[] visible)
    {
        while (_cursor < _entries.Count && _entries[_cursor].Start < start)
        {
            _cursor++;
        }

        if (_cursor >= _entries.Count) return null;
        var entry = _entries[_cursor];
        if (!entry.Matches(start, count, refs, revisions, visible)) return null;

        _cursor++;
        entry.Used = true;
        entry.Hits++;
        _next.Add(entry);
        return entry;
    }

    /// <summary>Begins recording a new run; finish with <see cref="EndRecording"/>.</summary>
    public SKCanvas BeginRecording(SKRect cullRect) => _recorder.BeginRecording(cullRect);

    /// <summary>Finishes the recording started by <see cref="BeginRecording"/> and stores it for this frame.</summary>
    public RegionLayerEntry EndRecording(int start, int count, IRegion[] refs, int[] revisions, bool[] visible)
    {
        var entry = new RegionLayerEntry(start, count, _recorder.EndRecording(), refs, revisions, visible) { Used = true };
        _next.Add(entry);
        return entry;
    }

    /// <summary>
    /// Gives raster copies to the largest reused runs of this frame (at most <see cref="MaxRasterLayers"/>) and takes
    /// them from the rest. A copy is reused while the canvas matrix and device rectangle stay the same.
    /// </summary>
    /// <param name="enabled">Whether raster copies are allowed at all.</param>
    /// <param name="matrix">The destination canvas's total matrix.</param>
    /// <param name="localRect">The area to cover, in the canvas's local coordinates.</param>
    public void UpdateRasterCopies(bool enabled, SKMatrix matrix, SKRect localRect)
    {
        var deviceRect = default(SKRectI);
        var allowed = enabled && TryGetDeviceRect(matrix, localRect, out deviceRect);

        RegionLayerEntry? first = null;
        RegionLayerEntry? second = null;
        if (allowed)
        {
            foreach (var entry in _next)
            {
                if (entry.Hits < 1 || entry.Blends) continue;
                if (first is null || entry.Count > first.Count)
                {
                    second = first;
                    first = entry;
                }
                else if (second is null || entry.Count > second.Count)
                {
                    second = entry;
                }
            }
        }

        // Release copies first so their surfaces can be reused by the ones about to be made.
        foreach (var entry in _next)
        {
            var keep = ReferenceEquals(entry, first) || (MaxRasterLayers > 1 && ReferenceEquals(entry, second));
            if (!keep || entry.ImageMatrix != matrix || entry.ImageRect != deviceRect)
            {
                ReleaseRaster(entry);
            }
        }

        if (first is not null) EnsureRaster(first, matrix, deviceRect);
        if (second is not null && MaxRasterLayers > 1) EnsureRaster(second, matrix, deviceRect);
    }

    /// <summary>
    /// Draws a cached run: its raster copy blitted 1:1 in device pixels when it has one, otherwise its picture.
    /// </summary>
    public static void Draw(SKCanvas canvas, RegionLayerEntry entry)
    {
        if (entry.Image is { } image)
        {
            canvas.Save();
            canvas.ResetMatrix();
            canvas.DrawImage(image, entry.ImageRect.Left, entry.ImageRect.Top);
            canvas.Restore();
            return;
        }

        canvas.DrawPicture(entry.Picture);
    }

    /// <summary>Ends a frame: disposes the entries this frame did not use.</summary>
    public void EndFrame()
    {
        foreach (var entry in _entries)
        {
            if (!entry.Used)
            {
                ReleaseRaster(entry);
                entry.Dispose();
            }
        }

        (_entries, _next) = (_next, _entries);
        _next.Clear();
        foreach (var entry in _entries)
        {
            entry.Used = false;
        }
    }

    /// <summary>Disposes every cached run and pooled surface.</summary>
    public void Clear()
    {
        DisposeEntries(_entries);
        DisposeEntries(_next);
        foreach (var pooled in _surfacePool)
        {
            pooled.Surface.Dispose();
        }

        _surfacePool.Clear();
        _hasKey = false;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        Clear();
        _recorder.Dispose();
    }

    private static bool TryGetDeviceRect(SKMatrix matrix, SKRect localRect, out SKRectI deviceRect)
    {
        deviceRect = default;
        // Only scale and translate keep a 1:1 device blit exact.
        if (matrix.SkewX != 0f || matrix.SkewY != 0f || matrix.Persp0 != 0f || matrix.Persp1 != 0f || matrix.Persp2 != 1f)
        {
            return false;
        }

        if (localRect.IsEmpty) return false;
        var mapped = matrix.MapRect(localRect);
        deviceRect = SKRectI.Ceiling(mapped, true);
        var area = (long)deviceRect.Width * deviceRect.Height;
        return deviceRect.Width > 0 && deviceRect.Height > 0 && area <= MaxRasterPixels;
    }

    private void EnsureRaster(RegionLayerEntry entry, SKMatrix matrix, SKRectI deviceRect)
    {
        if (entry.Image is not null) return;

        var surface = RentSurface(deviceRect.Width, deviceRect.Height);
        if (surface is null) return;

        var canvas = surface.Canvas;
        canvas.Clear(SKColors.Transparent);
        canvas.Save();
        canvas.Translate(-deviceRect.Left, -deviceRect.Top);
        canvas.Concat(ref matrix);
        canvas.DrawPicture(entry.Picture);
        canvas.Restore();

        entry.Surface = surface;
        entry.Image = surface.Snapshot();
        entry.ImageMatrix = matrix;
        entry.ImageRect = deviceRect;
    }

    private void ReleaseRaster(RegionLayerEntry entry)
    {
        entry.Image?.Dispose();
        entry.Image = null;
        if (entry.Surface is { } surface)
        {
            entry.Surface = null;
            if (_surfacePool.Count < MaxRasterLayers) _surfacePool.Add((surface, entry.ImageRect.Width, entry.ImageRect.Height));
            else surface.Dispose();
        }
    }

    private SKSurface? RentSurface(int width, int height)
    {
        for (var index = _surfacePool.Count - 1; index >= 0; index--)
        {
            var pooled = _surfacePool[index];
            _surfacePool.RemoveAt(index);
            if (pooled.Width == width && pooled.Height == height)
            {
                return pooled.Surface;
            }

            pooled.Surface.Dispose();
        }

        return SKSurface.Create(new SKImageInfo(width, height, SKImageInfo.PlatformColorType, SKAlphaType.Premul));
    }

    private void DisposeEntries(List<RegionLayerEntry> entries)
    {
        foreach (var entry in entries)
        {
            ReleaseRaster(entry);
            entry.Dispose();
        }

        entries.Clear();
    }
}
