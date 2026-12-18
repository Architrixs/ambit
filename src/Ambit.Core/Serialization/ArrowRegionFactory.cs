using System.Globalization;

namespace Ambit;

/// <summary>
/// Serializes and materializes <see cref="ArrowRegion"/> instances.
/// </summary>
public sealed class ArrowRegionFactory : IRegionFactory
{
    private const string TailAttachedRegionIdProperty = "tailAttachedRegionId";
    private const string TailGapProperty = "tailGap";

    /// <inheritdoc />
    public string TypeId => ArrowRegion.ArrowTypeId;

    /// <inheritdoc />
    public IEditableRegion Create(RegionDto dto, IReadOnlyList<IDecoration> decorations)
    {
        BuiltInFactoryHelpers.ValidateVertexCount(dto, expectedCount: 3);

        Guid? attached = dto.Properties.TryGetValue(TailAttachedRegionIdProperty, out var rawId) && Guid.TryParse(rawId, out var parsedId)
            ? parsedId
            : null;
        var gap = dto.Properties.TryGetValue(TailGapProperty, out var rawGap)
            && double.TryParse(rawGap, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsedGap)
            && parsedGap >= 0d
                ? parsedGap
                : ArrowRegion.DefaultTailGap;

        return new ArrowRegion(
            dto.Vertices[0], dto.Vertices[1], dto.Vertices[2], dto.Style, dto.Id, decorations, dto.Label,
            dto.GroupId, attached, gap);
    }

    /// <inheritdoc />
    public IEditableRegion CreateDraft(Guid id, NormalizedPoint a, NormalizedPoint b, RegionStyle style, IReadOnlyList<IDecoration> decorations) =>
        new ArrowRegion(a, ArrowRegion.CreateDefaultControl(a, b), b, style, id, decorations);

    /// <inheritdoc />
    public RegionDto ToDto(IRegion region, IReadOnlyList<DecorationDto> decorations)
    {
        var arrow = region as ArrowRegion ?? throw new ArgumentException("Region must be an ArrowRegion.", nameof(region));
        return new RegionDto
        {
            Id = arrow.Id,
            TypeId = arrow.TypeId,
            Vertices = arrow.Vertices.ToArray(),
            Decorations = decorations.ToArray(),
            Style = arrow.Style,
            Label = arrow.Label,
            GroupId = arrow.GroupId,
            SchemaVersion = RegionDto.CurrentSchemaVersion,
            Properties = new Dictionary<string, string?>
            {
                [TailAttachedRegionIdProperty] = arrow.TailAttachedRegionId?.ToString(),
                [TailGapProperty] = arrow.TailGap.ToString("R", CultureInfo.InvariantCulture),
            },
        };
    }
}
