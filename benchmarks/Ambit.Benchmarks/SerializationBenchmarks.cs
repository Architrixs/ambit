using System.Text.Json;
using BenchmarkDotNet.Attributes;

namespace Ambit.Benchmarks;

/// <summary>
/// Saving and loading 1000 mixed shapes: GeoJSON export, and the DTO + System.Text.Json round trip a host uses to persist regions.
/// </summary>
[MemoryDiagnoser]
public class SerializationBenchmarks
{
    private readonly IRegionTypeRegistry _registry = new RegionTypeRegistry().RegisterBuiltInTypes();
    private List<IEditableRegion> _regions = null!;

    [Params(1000)]
    public int Shapes { get; set; }

    [GlobalSetup]
    public void Setup() => _regions = Scene.Build(Shapes);

    [Benchmark(Description = "GeoJSON export")]
    public string GeoJsonExport() => GeoJsonConverter.ToGeoJson(_regions);

    [Benchmark(Description = "DTO JSON round trip")]
    public int DtoJsonRoundTrip()
    {
        var dtos = new List<RegionDto>(_regions.Count);
        foreach (var region in _regions) dtos.Add(_registry.ToDto(region));
        var json = JsonSerializer.Serialize(dtos);

        var loaded = JsonSerializer.Deserialize<List<RegionDto>>(json)!;
        var count = 0;
        foreach (var dto in loaded)
        {
            _registry.CreateRegion(dto);
            count++;
        }

        return count;
    }
}
