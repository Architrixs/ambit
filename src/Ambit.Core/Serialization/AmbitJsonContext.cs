using System.Text.Json.Serialization;

namespace Ambit;

/// <summary>
/// Source-generated System.Text.Json metadata for Ambit's DTOs. Use it instead of reflection-based
/// serialization so saving and loading keep working in trimmed and AOT builds (for example the browser):
/// <c>JsonSerializer.Serialize(dtos, AmbitJsonContext.Default.ListRegionDto)</c>.
/// </summary>
[JsonSerializable(typeof(RegionDto))]
[JsonSerializable(typeof(List<RegionDto>))]
[JsonSerializable(typeof(RegionDto[]))]
[JsonSerializable(typeof(DecorationDto))]
[JsonSerializable(typeof(NormalizedPoint))]
[JsonSerializable(typeof(RegionStyle))]
public sealed partial class AmbitJsonContext : JsonSerializerContext
{
}
