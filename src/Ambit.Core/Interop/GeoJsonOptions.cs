namespace Ambit;

/// <summary>
/// Options for <see cref="GeoJsonConverter"/>. The coordinates are image coordinates, not geographic ones.
/// </summary>
public sealed class GeoJsonOptions
{
    /// <summary>
    /// Gets or sets the image width in pixels. Set together with <see cref="ImageHeight"/> to export and import pixel
    /// coordinates; leave both unset for normalized 0..1 coordinates.
    /// </summary>
    public double? ImageWidth { get; set; }

    /// <summary>
    /// Gets or sets the image height in pixels. Pixel coordinates are y-down, with the origin at the top-left.
    /// </summary>
    public double? ImageHeight { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether style is written to, and read from, the <c>style</c> property.
    /// </summary>
    public bool IncludeStyle { get; set; } = true;
}
