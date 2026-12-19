using SkiaSharp;

namespace Ambit.Avalonia.Rendering;

/// <summary>
/// Reuses common Skia resources across render calls.
/// </summary>
public sealed class SkiaRenderResources : IDisposable
{
    private readonly Dictionary<string, SKColor> _colorCache = new(StringComparer.Ordinal);
    private readonly Dictionary<string, SKPathEffect?> _pathEffectCache = new(StringComparer.Ordinal);
    private readonly Dictionary<(string Text, float Size), TextCacheEntry> _textCache = [];
    private readonly SKFont _measureFont = new() { Edging = SKFontEdging.Antialias };
    private readonly SKPaint _blendLayerPaint = new();

    /// <summary>The most text entries kept before the cache is emptied; bounds memory when many sizes go by during a zoom.</summary>
    internal const int MaxTextCacheEntries = 2048;

    /// <summary>
    /// Initializes a new instance of the <see cref="SkiaRenderResources"/> class.
    /// </summary>
    public SkiaRenderResources()
    {
        StrokePaint = new SKPaint { IsAntialias = true, IsStroke = true, Style = SKPaintStyle.Stroke };
        FillPaint = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Fill };
        OverlayPaint = new SKPaint { IsAntialias = true, IsStroke = true, Style = SKPaintStyle.Stroke };
        HandleFillPaint = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Fill };
        HandleStrokePaint = new SKPaint { IsAntialias = true, IsStroke = true, Style = SKPaintStyle.Stroke };
        TextPaint = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Fill };
        LabelBackgroundPaint = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Fill };
        HeatmapPaint = new SKPaint { IsAntialias = true };
        SharedPath = new SKPath();
        SharedRoundRect = new SKRoundRect();
        TextFont = new SKFont { Edging = SKFontEdging.Antialias };
    }

    /// <summary>
    /// Gets the font used to measure and shape label and note text. It mirrors <see cref="TextPaint"/>'s font settings,
    /// so text drawn through it matches what <see cref="SKCanvas.DrawText(string, float, float, SKPaint)"/> would draw.
    /// </summary>
    internal SKFont TextFont { get; }

    /// <summary>Gets the number of cached text entries; for tests.</summary>
    internal int TextCacheCount => _textCache.Count;

    /// <summary>
    /// Gets the reusable stroke paint.
    /// </summary>
    public SKPaint StrokePaint { get; }

    /// <summary>
    /// Gets the reusable fill paint.
    /// </summary>
    public SKPaint FillPaint { get; }

    /// <summary>
    /// Gets the reusable overlay paint.
    /// </summary>
    public SKPaint OverlayPaint { get; }

    /// <summary>
    /// Gets the reusable handle fill paint.
    /// </summary>
    public SKPaint HandleFillPaint { get; }

    /// <summary>
    /// Gets the reusable handle stroke paint.
    /// </summary>
    public SKPaint HandleStrokePaint { get; }

    /// <summary>
    /// Gets the reusable text paint.
    /// </summary>
    public SKPaint TextPaint { get; }

    /// <summary>
    /// Gets the reusable label background paint.
    /// </summary>
    public SKPaint LabelBackgroundPaint { get; }

    /// <summary>
    /// Gets the reusable heatmap paint.
    /// </summary>
    public SKPaint HeatmapPaint { get; }

    /// <summary>Gets the sampling used to scale the heatmap up smoothly.</summary>
    public SKSamplingOptions HeatmapSampling { get; } = new(SKCubicResampler.Mitchell);

    /// <summary>
    /// Gets the reusable shared path.
    /// </summary>
    public SKPath SharedPath { get; }

    /// <summary>
    /// Gets the reusable round-rect helper.
    /// </summary>
    public SKRoundRect SharedRoundRect { get; }

    /// <summary>
    /// Gets an SK color from a CSS-style hex string.
    /// </summary>
    /// <param name="hex">The source color string.</param>
    /// <returns>The parsed color.</returns>
    public SKColor GetColor(string hex)
    {
        if (_colorCache.TryGetValue(hex, out var cached))
        {
            return cached;
        }

        if (!SKColor.TryParse(hex, out var parsed))
        {
            throw new ArgumentException($"Invalid color value '{hex}'.", nameof(hex));
        }

        _colorCache[hex] = parsed;
        return parsed;
    }

    /// <summary>
    /// Configures the reusable stroke paint from a region style.
    /// </summary>
    /// <param name="style">The source style.</param>
    /// <returns>The configured stroke paint.</returns>
    public SKPaint ConfigureStrokePaint(RegionStyle style)
    {
        StrokePaint.Color = GetColor(style.StrokeColorHex);
        StrokePaint.StrokeWidth = (float)style.StrokeThickness;
        StrokePaint.PathEffect = GetPathEffect(style.StrokeDashPattern);
        return StrokePaint;
    }

    /// <summary>
    /// Configures the reusable fill paint from a region style.
    /// </summary>
    /// <param name="style">The source style.</param>
    /// <returns>The configured fill paint, or <see langword="null"/> when no fill should be rendered.</returns>
    public SKPaint? ConfigureFillPaint(RegionStyle style)
    {
        if (string.IsNullOrWhiteSpace(style.FillColorHex))
        {
            return null;
        }

        var fillColor = GetColor(style.FillColorHex);
        FillPaint.Color = fillColor.WithAlpha((byte)Math.Clamp((int)Math.Round(style.FillOpacity * 255d), 0, 255));
        return FillPaint;
    }

    /// <summary>
    /// Configures the reusable overlay paint.
    /// </summary>
    /// <param name="color">The overlay color.</param>
    /// <param name="strokeThickness">The overlay stroke thickness.</param>
    /// <returns>The configured overlay paint.</returns>
    public SKPaint ConfigureOverlayPaint(SKColor color, float strokeThickness)
    {
        OverlayPaint.Color = color;
        OverlayPaint.StrokeWidth = strokeThickness;
        OverlayPaint.PathEffect = null;
        return OverlayPaint;
    }

    /// <summary>
    /// Configures the reusable handle paints from a handle style.
    /// </summary>
    /// <param name="style">The source handle style.</param>
    public void ConfigureHandlePaints(HandleStyle style)
    {
        HandleFillPaint.Color = GetColor(style.FillColorHex);
        HandleStrokePaint.Color = GetColor(style.StrokeColorHex);
        HandleStrokePaint.StrokeWidth = 1.5f;
    }

    /// <summary>
    /// Configures the reusable text paint. It carries only the colour; size and typeface live on the font from
    /// <see cref="ConfigureTextFont"/>: <c>canvas.DrawText(text, x, y, SKTextAlign.Left, font, paint)</c>.
    /// </summary>
    /// <param name="textColorHex">The text color.</param>
    /// <returns>The configured text paint.</returns>
    public SKPaint ConfigureTextPaint(string textColorHex)
    {
        TextPaint.Color = GetColor(textColorHex);
        return TextPaint;
    }

    /// <summary>
    /// Gets the reusable text font at a size, in the renderer's typeface (see <see cref="RegionOverlayRenderer.Typeface"/>).
    /// Use it to measure and draw text in custom renderers.
    /// </summary>
    /// <param name="fontSize">The font size in pixels.</param>
    /// <returns>The configured font.</returns>
    public SKFont ConfigureTextFont(float fontSize)
    {
        TextFont.Size = fontSize;
        return TextFont;
    }

    /// <summary>
    /// Configures the reusable label background paint.
    /// </summary>
    /// <param name="backgroundColorHex">The background color.</param>
    /// <returns>The configured background paint, or <see langword="null"/> when no background is requested.</returns>
    public SKPaint? ConfigureLabelBackgroundPaint(string? backgroundColorHex)
    {
        if (string.IsNullOrWhiteSpace(backgroundColorHex))
        {
            return null;
        }

        LabelBackgroundPaint.Color = GetColor(backgroundColorHex);
        return LabelBackgroundPaint;
    }

    /// <summary>
    /// Gets the cached measurement for a string at a font size, measuring it on first use. Repeated frames with the
    /// same labels then measure and shape nothing and allocate nothing.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="fontSize">The font size in pixels.</param>
    /// <returns>The cache entry; its <see cref="TextCacheEntry.Width"/> is the advance width in pixels.</returns>
    internal TextCacheEntry GetText(string text, float fontSize)
    {
        if (_textCache.TryGetValue((text, fontSize), out var cached))
        {
            return cached;
        }

        if (_textCache.Count >= MaxTextCacheEntries)
        {
            ClearTextCache();
        }

        // Measured once per text and size; a miss may allocate, a hit never does.
        _measureFont.Size = fontSize;
        var entry = new TextCacheEntry(_measureFont.MeasureText(text));
        _textCache[(text, fontSize)] = entry;
        return entry;
    }

    /// <summary>
    /// Gets the shaped text blob for a cache entry, building it on first use. Returns <see langword="null"/> for text
    /// with no glyphs. The blob is owned by the cache; a recorded picture that draws it keeps its own reference.
    /// </summary>
    /// <param name="entry">The entry returned by <see cref="GetText"/> for the same text and size.</param>
    /// <param name="text">The text.</param>
    /// <param name="fontSize">The font size in pixels.</param>
    /// <returns>The text blob positioned at the origin, or <see langword="null"/>.</returns>
    internal SKTextBlob? GetTextBlob(TextCacheEntry entry, string text, float fontSize)
    {
        if (!entry.HasBlob)
        {
            TextFont.Size = fontSize;
            entry.Blob = text.Length == 0 ? null : SKTextBlob.Create(text, TextFont, default);
            entry.HasBlob = true;
        }

        return entry.Blob;
    }

    /// <summary>
    /// Gets the font metrics at a font size without allocating.
    /// </summary>
    /// <param name="fontSize">The font size in pixels.</param>
    /// <returns>The metrics.</returns>
    internal SKFontMetrics GetFontMetrics(float fontSize)
    {
        TextFont.Size = fontSize;
        TextFont.GetFontMetrics(out var metrics);
        return metrics;
    }

    /// <summary>
    /// Configures the reusable paint a blended region's layer is composited with.
    /// </summary>
    /// <param name="mode">The blend mode.</param>
    /// <returns>The configured paint.</returns>
    internal SKPaint ConfigureBlendLayerPaint(RegionBlendMode mode)
    {
        _blendLayerPaint.BlendMode = mode switch
        {
            RegionBlendMode.Multiply => SKBlendMode.Multiply,
            _ => SKBlendMode.SrcOver,
        };
        return _blendLayerPaint;
    }

    /// <summary>
    /// Sets the typeface used for labels and notes, or <see langword="null"/> for Skia's default, and drops the
    /// text cache. The caller keeps ownership of the typeface.
    /// </summary>
    /// <param name="typeface">The typeface.</param>
    internal void SetTypeface(SKTypeface? typeface)
    {
        _measureFont.Typeface = typeface;
        TextFont.Typeface = typeface;
        ClearTextCache();
    }

    /// <summary>Disposes every cached text blob and empties the text cache.</summary>
    internal void ClearTextCache()
    {
        foreach (var entry in _textCache.Values)
        {
            entry.Blob?.Dispose();
        }

        _textCache.Clear();
    }

    /// <inheritdoc />
    public void Dispose()
    {
        ClearTextCache();
        TextFont.Dispose();
        _blendLayerPaint.Dispose();
        _measureFont.Dispose();
        StrokePaint.Dispose();
        FillPaint.Dispose();
        OverlayPaint.Dispose();
        HandleFillPaint.Dispose();
        HandleStrokePaint.Dispose();
        TextPaint.Dispose();
        LabelBackgroundPaint.Dispose();
        HeatmapPaint.Dispose();
        SharedPath.Dispose();
        SharedRoundRect.Dispose();

        foreach (var pathEffect in _pathEffectCache.Values)
        {
            pathEffect?.Dispose();
        }
    }

    private SKPathEffect? GetPathEffect(double[]? pattern)
    {
        if (pattern is null || pattern.Length == 0)
        {
            return null;
        }

        var key = string.Join(",", pattern);
        if (_pathEffectCache.TryGetValue(key, out var cached))
        {
            return cached;
        }

        var dashPattern = new float[pattern.Length];
        for (var index = 0; index < pattern.Length; index++)
        {
            dashPattern[index] = (float)pattern[index];
        }

        var effect = SKPathEffect.CreateDash(dashPattern, 0f);
        _pathEffectCache[key] = effect;
        return effect;
    }
}

/// <summary>
/// A cached text measurement and, once drawn, its shaped blob.
/// </summary>
/// <param name="width">The advance width in pixels.</param>
internal sealed class TextCacheEntry(float width)
{
    /// <summary>Gets the advance width in pixels.</summary>
    public float Width { get; } = width;

    /// <summary>Gets or sets the shaped blob; <see langword="null"/> until built or for text with no glyphs.</summary>
    public SKTextBlob? Blob { get; set; }

    /// <summary>Gets or sets a value indicating whether <see cref="Blob"/> has been built.</summary>
    public bool HasBlob { get; set; }
}
