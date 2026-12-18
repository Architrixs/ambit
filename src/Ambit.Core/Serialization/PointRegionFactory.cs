namespace Ambit;

/// <summary>
/// Serializes and materializes <see cref="PointRegion"/> instances.
/// </summary>
public sealed class PointRegionFactory : IRegionFactory
{
    /// <inheritdoc />
    public string TypeId => PointRegion.PointTypeId;

    /// <inheritdoc />
    public IEditableRegion Create(RegionDto dto, IReadOnlyList<IDecoration> decorations)
    {
        BuiltInFactoryHelpers.ValidateVertexCount(dto, expectedCount: 1);
        return new PointRegion(dto.Vertices[0], dto.Style, dto.Id, decorations, dto.Label, dto.GroupId);
    }

    /// <inheritdoc />
    public RegionDto ToDto(IRegion region, IReadOnlyList<DecorationDto> decorations)
    {
        var point = region as PointRegion ?? throw new ArgumentException("Region must be a PointRegion.", nameof(region));
        return BuiltInFactoryHelpers.CreateVertexRegionDto(point, decorations);
    }
}
