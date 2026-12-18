using System.Globalization;

namespace Ambit;

/// <summary>
/// Serializes and materializes <see cref="TextRegion"/> instances. The anchor is the single vertex;
/// text, font size and wrap width live in the property bag.
/// </summary>
public sealed class TextRegionFactory : IRegionFactory
{
    private const string TextProperty = "text";
    private const string FontSizeProperty = "fontSize";
    private const string MaxWidthProperty = "maxWidth";

    /// <inheritdoc />
    public string TypeId => TextRegion.TextTypeId;

    /// <inheritdoc />
    public IEditableRegion Create(RegionDto dto, IReadOnlyList<IDecoration> decorations)
    {
        BuiltInFactoryHelpers.ValidateVertexCount(dto, expectedCount: 1);
        var text = dto.Properties.TryGetValue(TextProperty, out var rawText) ? rawText ?? string.Empty : string.Empty;
        var fontSize = TextRegion.DefaultFontSize;
        if (dto.Properties.TryGetValue(FontSizeProperty, out var rawSize)
            && double.TryParse(rawSize, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsedSize)
            && parsedSize > 0d)
        {
            fontSize = parsedSize;
        }

        double? maxWidth = null;
        if (dto.Properties.TryGetValue(MaxWidthProperty, out var rawWidth)
            && double.TryParse(rawWidth, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsedWidth)
            && parsedWidth > 0d)
        {
            maxWidth = parsedWidth;
        }

        return new TextRegion(dto.Vertices[0], text, dto.Style, fontSize, maxWidth, dto.Id, decorations, dto.Label, dto.GroupId);
    }

    /// <inheritdoc />
    public RegionDto ToDto(IRegion region, IReadOnlyList<DecorationDto> decorations)
    {
        var text = region as TextRegion ?? throw new ArgumentException("Region must be a TextRegion.", nameof(region));
        var properties = new Dictionary<string, string?>
        {
            [TextProperty] = text.Text,
            [FontSizeProperty] = text.FontSize.ToString("R", CultureInfo.InvariantCulture),
        };
        if (text.MaxWidth is { } maxWidth) properties[MaxWidthProperty] = maxWidth.ToString("R", CultureInfo.InvariantCulture);

        return new RegionDto
        {
            Id = text.Id,
            TypeId = text.TypeId,
            Vertices = text.Vertices.ToArray(),
            Decorations = decorations.ToArray(),
            Style = text.Style,
            Label = text.Label,
            GroupId = text.GroupId,
            SchemaVersion = RegionDto.CurrentSchemaVersion,
            Properties = properties,
        };
    }
}
