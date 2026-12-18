namespace Ambit;

/// <summary>
/// Measures text so a <see cref="TextRegion"/> can report accurate <see cref="IEditableRegion.Bounds"/> without
/// knowing about any UI framework. Results are in em units: multiply by a font size to get that size's extent.
/// </summary>
public interface ITextMeasurer
{
    /// <summary>
    /// Lays out <paramref name="text"/> at a reference em size, wrapping at <paramref name="maxWidthEm"/>.
    /// Results scale linearly with the font size, so one measurement serves every zoom level.
    /// </summary>
    /// <param name="text">The text to measure; newlines start new lines.</param>
    /// <param name="maxWidthEm">The wrap width in em units, or <see cref="double.PositiveInfinity"/> for no wrapping.</param>
    /// <returns>The wrapped lines and their overall size in em units.</returns>
    TextLayout Measure(string text, double maxWidthEm);
}

/// <summary>
/// The wrapped lines of a piece of text and their overall size, in em units.
/// </summary>
/// <param name="Lines">The lines after wrapping.</param>
/// <param name="Width">The width of the widest line, in em units.</param>
/// <param name="Height">The total height, in em units.</param>
public sealed record TextLayout(IReadOnlyList<string> Lines, double Width, double Height);
