using SkiaSharp;

namespace Ambit.Avalonia.Rendering;

/// <summary>
/// An <see cref="ITextMeasurer"/> backed by Skia's real glyph metrics, so wrapping and bounds match what
/// <see cref="TextRegionRenderer"/> draws. Measures once at a fixed reference size and caches the result per
/// text and wrap width; the cache does not depend on the font size.
/// </summary>
public sealed class SkiaTextMeasurer : ITextMeasurer, IDisposable
{
    private const float ReferenceSize = 100f;
    private const int MaxCacheEntries = 512;

    private readonly object _gate = new();
    private readonly Dictionary<(string Text, double MaxWidthEm), TextLayout> _cache = [];
    private readonly SKFont _font = new() { Edging = SKFontEdging.Antialias, Size = ReferenceSize };

    /// <summary>
    /// Gets or sets the typeface text is measured with, or <see langword="null"/> for Skia's default. Keep it the same
    /// as the renderer's (<see cref="RegionOverlayRenderer.Typeface"/> sets both). The caller keeps ownership.
    /// </summary>
    public SKTypeface? Typeface
    {
        get => _font.Typeface;
        set
        {
            lock (_gate)
            {
                _font.Typeface = value;
                _cache.Clear();
            }
        }
    }

    /// <summary>The line height in em units; the renderer uses the same value.</summary>
    public const double LineHeightEm = EstimatingTextMeasurer.LineHeightEm;

    /// <inheritdoc />
    public TextLayout Measure(string text, double maxWidthEm)
    {
        ArgumentNullException.ThrowIfNull(text);
        lock (_gate)
        {
            var key = (text, maxWidthEm);
            if (_cache.TryGetValue(key, out var cached)) return cached;
            if (_cache.Count >= MaxCacheEntries) _cache.Clear();

            var lines = new List<string>();
            foreach (var paragraph in text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
            {
                Wrap(paragraph, maxWidthEm, lines);
            }

            var width = 0d;
            foreach (var line in lines) width = Math.Max(width, Width(line));
            var layout = new TextLayout(lines, width, lines.Count * LineHeightEm);
            _cache[key] = layout;
            return layout;
        }
    }

    /// <inheritdoc />
    public void Dispose() => _font.Dispose();

    private double Width(string text) => text.Length == 0 ? 0d : _font.MeasureText(text) / ReferenceSize;

    private void Wrap(string paragraph, double maxWidthEm, List<string> lines)
    {
        if (double.IsInfinity(maxWidthEm) || Width(paragraph) <= maxWidthEm)
        {
            lines.Add(paragraph);
            return;
        }

        var current = "";
        foreach (var word in paragraph.Split(' '))
        {
            var candidate = current.Length == 0 ? word : current + " " + word;
            if (Width(candidate) <= maxWidthEm)
            {
                current = candidate;
                continue;
            }

            if (current.Length > 0) lines.Add(current);
            var rest = word;
            while (Width(rest) > maxWidthEm && rest.Length > 1)
            {
                var take = 1;
                while (take < rest.Length - 1 && Width(rest[..(take + 1)]) <= maxWidthEm) take++;
                lines.Add(rest[..take]);
                rest = rest[take..];
            }

            current = rest;
        }

        lines.Add(current);
    }
}
