using System.Text.Json;
using FluentAssertions;

namespace Ambit.Core.Tests;

// The browser build disables reflection-based System.Text.Json, so everything Ambit serializes must go
// through the source-generated context.
public sealed class AmbitJsonContextTests
{
    [Fact]
    public void EveryBuiltInShape_RoundTripsThroughTheSourceGeneratedContextAlone()
    {
        var style = RegionStyle.Default.With(strokeDashPattern: new[] { 4d, 2d }, pointRingColorHex: "#FFD93D");
        var note = new TextRegion(new NormalizedPoint(0.6, 0.2), "gate", style);
        var regions = new IRegion[]
        {
            new RectangleRegion(new NormalizedPoint(0.1, 0.1), new NormalizedPoint(0.3, 0.3), style, label: "A", groupId: Guid.NewGuid()),
            new EllipseRegion(new NormalizedPoint(0.4, 0.4), new NormalizedPoint(0.5, 0.6), style),
            new PolygonRegion(new[] { new NormalizedPoint(0.1, 0.5), new NormalizedPoint(0.2, 0.6), new NormalizedPoint(0.1, 0.7) }, style),
            new PolylineRegion(new[] { new NormalizedPoint(0.5, 0.1), new NormalizedPoint(0.6, 0.2) }, style),
            new LineRegion(new NormalizedPoint(0.7, 0.7), new NormalizedPoint(0.9, 0.8), style),
            new PointRegion(new NormalizedPoint(0.25, 0.55), style),
            note,
            new ArrowRegion(new NormalizedPoint(0.58, 0.22), new NormalizedPoint(0.4, 0.3), new NormalizedPoint(0.25, 0.55), style, tailAttachedRegionId: note.Id),
        };
        var registry = new RegionTypeRegistry().RegisterBuiltInTypes();
        var dtos = regions.Select(registry.ToDto).ToList();

        // Only the generated metadata is available here, exactly like a trimmed build.
        var options = new JsonSerializerOptions { TypeInfoResolver = AmbitJsonContext.Default };
        var json = JsonSerializer.Serialize(dtos, AmbitJsonContext.Default.ListRegionDto);
        var back = JsonSerializer.Deserialize(json, AmbitJsonContext.Default.ListRegionDto)!;

        back.Should().HaveCount(regions.Length);
        JsonSerializer.Serialize(back, options).Should().Be(json);
        var rebuilt = back.Select(registry.CreateRegion).ToList();
        rebuilt.Select(r => r.TypeId).Should().Equal(regions.Select(r => r.TypeId));
        rebuilt.OfType<ArrowRegion>().Single().TailAttachedRegionId.Should().Be(note.Id);
        rebuilt[0].Style.StrokeDashPattern.Should().Equal(4d, 2d);
    }
}
