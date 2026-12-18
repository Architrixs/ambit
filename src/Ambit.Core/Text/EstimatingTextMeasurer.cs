namespace Ambit;

/// <summary>
/// A framework-free <see cref="ITextMeasurer"/> that assumes every glyph is the same width. Good enough for headless
/// use and tests; the Avalonia package ships a measurer based on real font metrics.
/// </summary>
public sealed class EstimatingTextMeasurer : ITextMeasurer
{
    /// <summary>The assumed glyph width in em units.</summary>
    public const double GlyphWidthEm = 0.55;

    /// <summary>The line height in em units.</summary>
    public const double LineHeightEm = 1.2;

    /// <inheritdoc />
    public TextLayout Measure(string text, double maxWidthEm)
    {
        ArgumentNullException.ThrowIfNull(text);
        var lines = new List<string>();
        foreach (var paragraph in text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
        {
            Wrap(paragraph, maxWidthEm, lines);
        }

        var width = 0d;
        foreach (var line in lines) width = Math.Max(width, line.Length * GlyphWidthEm);
        return new TextLayout(lines, width, lines.Count * LineHeightEm);
    }

    private static void Wrap(string paragraph, double maxWidthEm, List<string> lines)
    {
        var maxChars = double.IsInfinity(maxWidthEm) ? int.MaxValue : Math.Max(1, (int)Math.Floor(maxWidthEm / GlyphWidthEm));
        if (paragraph.Length <= maxChars)
        {
            lines.Add(paragraph);
            return;
        }

        var current = "";
        foreach (var word in paragraph.Split(' '))
        {
            var candidate = current.Length == 0 ? word : current + " " + word;
            if (candidate.Length <= maxChars)
            {
                current = candidate;
                continue;
            }

            if (current.Length > 0) lines.Add(current);
            var rest = word;
            while (rest.Length > maxChars)
            {
                lines.Add(rest[..maxChars]);
                rest = rest[maxChars..];
            }

            current = rest;
        }

        lines.Add(current);
    }
}
