using System.Text.Json;
using System.Text.Json.Serialization;
using FluentAssertions;

namespace Ambit.Core.Tests;

public sealed class RegionRevisionAndGroupTests
{
    private static readonly RegionStyle Style = new() { StrokeColorHex = "#FF0000" };
    private static readonly NormalizedPoint A = new(0.1, 0.1);
    private static readonly NormalizedPoint B = new(0.5, 0.4);
    private static readonly NormalizedPoint C = new(0.2, 0.6);

    private static readonly JsonSerializerOptions Options = new() { Converters = { new PointConverter() } };

    // NormalizedPoint is a struct with a validating constructor, so hosts supply a converter for System.Text.Json.
    private sealed class PointConverter : JsonConverter<NormalizedPoint>
    {
        public override NormalizedPoint Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            using var doc = JsonDocument.ParseValue(ref reader);
            return new NormalizedPoint(doc.RootElement.GetProperty("X").GetDouble(), doc.RootElement.GetProperty("Y").GetDouble());
        }

        public override void Write(Utf8JsonWriter writer, NormalizedPoint value, JsonSerializerOptions options)
        {
            writer.WriteStartObject();
            writer.WriteNumber("X", value.X);
            writer.WriteNumber("Y", value.Y);
            writer.WriteEndObject();
        }
    }

    private static IEditableRegion[] AllRegions() =>
    [
        new RectangleRegion(A, B, Style),
        new EllipseRegion(A, B, Style),
        new PolygonRegion([A, B, C], Style),
        new PolylineRegion([A, B, C], Style),
        new LineRegion(A, B, Style),
    ];

    [Fact]
    public void Revision_StartsAtZero_AndBumpsOnTranslateMoveHandleAndGroupChange()
    {
        foreach (var region in AllRegions())
        {
            region.Revision.Should().Be(0, region.TypeId);

            region.Translate(new NormalizedVector(0.01, 0.01));
            var afterTranslate = region.Revision;
            afterTranslate.Should().BeGreaterThan(0, region.TypeId);

            region.MoveHandle(0, new NormalizedPoint(0.05, 0.05));
            var afterMove = region.Revision;
            afterMove.Should().BeGreaterThan(afterTranslate, region.TypeId);

            region.GroupId = Guid.NewGuid();
            region.Revision.Should().BeGreaterThan(afterMove, region.TypeId);
        }
    }

    [Fact]
    public void GroupId_SettingSameValue_DoesNotBumpRevision()
    {
        var group = Guid.NewGuid();
        var region = new LineRegion(A, B, Style, groupId: group);

        region.GroupId = group;

        region.Revision.Should().Be(0);
        region.GroupId.Should().Be(group);
    }

    [Fact]
    public void InsertVertex_BumpsRevision()
    {
        var polygon = new PolygonRegion([A, B, C], Style);
        var polyline = new PolylineRegion([A, B, C], Style);

        polygon.InsertVertex(0, new NormalizedPoint(0.3, 0.2));
        polyline.InsertVertex(0, new NormalizedPoint(0.3, 0.2));

        polygon.Revision.Should().Be(1);
        polyline.Revision.Should().Be(1);
    }

    [Fact]
    public void IsOpenPath_TrueOnlyForLineAndPolyline()
    {
        var open = AllRegions().ToDictionary(r => r.TypeId, r => r.IsOpenPath);

        open[LineRegion.LineTypeId].Should().BeTrue();
        open[PolylineRegion.PolylineTypeId].Should().BeTrue();
        open[RectangleRegion.RectangleTypeId].Should().BeFalse();
        open[EllipseRegion.EllipseTypeId].Should().BeFalse();
        open[PolygonRegion.PolygonTypeId].Should().BeFalse();
    }

    [Fact]
    public void Area_MatchesExpectedPerType()
    {
        new RectangleRegion(new NormalizedPoint(0.1, 0.1), new NormalizedPoint(0.5, 0.4), Style).Area.Should().BeApproximately(0.12, 1e-9);
        new EllipseRegion(new NormalizedPoint(0.1, 0.1), new NormalizedPoint(0.5, 0.4), Style).Area.Should().BeApproximately(0.12, 1e-9);
        new PolygonRegion([new NormalizedPoint(0, 0), new NormalizedPoint(0.5, 0), new NormalizedPoint(0, 0.5)], Style)
            .Area.Should().BeApproximately(0.125, 1e-9);
        new LineRegion(A, B, Style).Area.Should().Be(0);
        new PolylineRegion([A, B, C], Style).Area.Should().Be(0);
    }

    [Fact]
    public void GroupId_RoundTripsThroughDtoForAllBuiltInFactories()
    {
        var group = Guid.NewGuid();
        var factories = new IRegionFactory[]
        {
            new RectangleRegionFactory(), new EllipseRegionFactory(), new PolygonRegionFactory(),
            new PolylineRegionFactory(), new LineRegionFactory(),
        };
        var regions = new IEditableRegion[]
        {
            new RectangleRegion(A, B, Style, groupId: group),
            new EllipseRegion(A, B, Style, groupId: group),
            new PolygonRegion([A, B, C], Style, groupId: group),
            new PolylineRegion([A, B, C], Style, groupId: group),
            new LineRegion(A, B, Style, groupId: group),
        };

        for (var i = 0; i < regions.Length; i++)
        {
            var dto = factories[i].ToDto(regions[i], []);
            dto.GroupId.Should().Be(group);
            dto.SchemaVersion.Should().Be(RegionDto.CurrentSchemaVersion);
            factories[i].Create(dto, []).GroupId.Should().Be(group);
        }
    }

    [Fact]
    public void LegacyJsonWithoutGroupIdOrSchemaVersion_StillLoads()
    {
        const string json = """
        {
          "Id": "7b0e2d3c-9a4f-4f55-8a43-0d0c5f4f9a11",
          "TypeId": "rectangle",
          "Vertices": [ { "X": 0.1, "Y": 0.2 }, { "X": 0.6, "Y": 0.7 } ],
          "Style": { "StrokeColorHex": "#112233" },
          "Label": "legacy"
        }
        """;

        var dto = JsonSerializer.Deserialize<RegionDto>(json, Options)!;

        dto.GroupId.Should().BeNull();
        dto.SchemaVersion.Should().BeNull();
        var region = new RectangleRegionFactory().Create(dto, []);
        region.GroupId.Should().BeNull();
        region.Label.Should().Be("legacy");
        region.Bounds.Left.Should().BeApproximately(0.1, 1e-9);
    }
}
