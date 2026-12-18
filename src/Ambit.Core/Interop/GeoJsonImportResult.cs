namespace Ambit;

/// <summary>
/// The outcome of <see cref="GeoJsonConverter.FromGeoJson"/>.
/// </summary>
public sealed class GeoJsonImportResult
{
    /// <summary>
    /// Initializes a new instance of the <see cref="GeoJsonImportResult"/> class.
    /// </summary>
    /// <param name="regions">The imported regions.</param>
    /// <param name="skipped">The number of features that could not be imported.</param>
    public GeoJsonImportResult(IReadOnlyList<RegionDto> regions, int skipped)
    {
        Regions = regions;
        Skipped = skipped;
    }

    /// <summary>Gets the imported regions, ready for <see cref="IRegionTypeRegistry.CreateRegion"/>.</summary>
    public IReadOnlyList<RegionDto> Regions { get; }

    /// <summary>Gets the number of features skipped (multi-geometries, missing or malformed geometry, unusable data).</summary>
    public int Skipped { get; }
}
