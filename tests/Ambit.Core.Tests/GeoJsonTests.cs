using System.Text.Json;
using System.Text.Json.Nodes;
using FluentAssertions;

namespace Ambit.Core.Tests;

public sealed class GeoJsonTests
{
    private static readonly RegionStyle Style = new()
    {
        StrokeColorHex = "#112233",
        StrokeThickness = 3.5,
        FillColorHex = "#445566",
        FillOpacity = 0.4,
    };

    private static NormalizedPoint P(double x, double y) => new(x, y);

    private static List<IRegion> AllTypes()
    {
        var attached = Guid.NewGuid();
        return
        [
            new RectangleRegion(P(0.1, 0.2), P(0.5, 0.6), Style, label: "rect", lockAspectRatio: true),
            new EllipseRegion(P(0.2, 0.1), P(0.7, 0.4), Style, groupId: Guid.NewGuid()),
            new PolygonRegion([P(0.1, 0.1), P(0.9, 0.1), P(0.5, 0.8)], Style),
            new PolygonRegion([P(0.1, 0.1), P(0.5, 0.8), P(0.9, 0.1)], Style),
            new PolylineRegion([P(0.1, 0.1), P(0.4, 0.5), P(0.9, 0.2)], Style),
            new LineRegion(P(0.1, 0.9), P(0.8, 0.3), Style),
            new PointRegion(P(0.33, 0.66), Style, label: "pt"),
            new ArrowRegion(P(0.1, 0.1), P(0.5, 0.0), P(0.9, 0.7), Style, tailAttachedRegionId: attached, tailGap: 0.02),
            new TextRegion(P(0.3, 0.4), "hello \"world\"", Style, fontSize: 0.05, maxWidth: 0.3),
        ];
    }

    private static JsonNode Export(IEnumerable<IRegion> regions, GeoJsonOptions? options = null) =>
        JsonNode.Parse(GeoJsonConverter.ToGeoJson(regions, options))!;

    private static double[] Pos(JsonNode? n) => [n![0]!.GetValue<double>(), n[1]!.GetValue<double>()];

    [Fact]
    public void Export_ProducesFeatureCollectionWithAmbitProperties()
    {
        var rect = new RectangleRegion(P(0.1, 0.2), P(0.5, 0.6), Style, label: "r", groupId: Guid.NewGuid());
        var root = Export([rect]);

        root["type"]!.GetValue<string>().Should().Be("FeatureCollection");
        var feature = root["features"]![0]!;
        feature["type"]!.GetValue<string>().Should().Be("Feature");
        feature["properties"]!["ambitId"]!.GetValue<string>().Should().Be(rect.Id.ToString());
        feature["properties"]!["ambitType"]!.GetValue<string>().Should().Be("rectangle");
        feature["properties"]!["label"]!.GetValue<string>().Should().Be("r");
        feature["properties"]!["groupId"]!.GetValue<string>().Should().Be(rect.GroupId.ToString());
    }

    [Fact]
    public void Export_Rectangle_IsClosedCounterClockwiseRing()
    {
        var ring = Export([new RectangleRegion(P(0.1, 0.2), P(0.5, 0.6), Style)])["features"]![0]!["geometry"]!;
        ring["type"]!.GetValue<string>().Should().Be("Polygon");
        var coords = ring["coordinates"]![0]!.AsArray();
        coords.Should().HaveCount(5);
        Pos(coords[0]).Should().Equal(Pos(coords[4]));
        Pos(coords[0]).Should().Equal(0.1, 0.2);
        Pos(coords[1]).Should().Equal(0.5, 0.2);

        var area = 0d;
        for (var i = 0; i < 4; i++)
        {
            var a = Pos(coords[i]);
            var b = Pos(coords[i + 1]);
            area += a[0] * b[1] - b[0] * a[1];
        }

        area.Should().BePositive();
    }

    [Fact]
    public void Export_Ellipse_IsSixtyFourPointPolygon()
    {
        var geometry = Export([new EllipseRegion(P(0.2, 0.1), P(0.6, 0.5), Style)])["features"]![0]!["geometry"]!;
        geometry["type"]!.GetValue<string>().Should().Be("Polygon");
        geometry["coordinates"]![0]!.AsArray().Should().HaveCount(65);
    }

    [Fact]
    public void Export_PolygonClockwise_IsReversedAndFlagged()
    {
        // (0.1,0.1) -> (0.9,0.1) -> (0.5,0.8) is clockwise as written numerically.
        var polygon = new PolygonRegion([P(0.1, 0.1), P(0.5, 0.8), P(0.9, 0.1)], Style);
        var feature = Export([polygon])["features"]![0]!;
        Pos(feature["geometry"]!["coordinates"]![0]![0]).Should().Equal(0.9, 0.1);
        feature["properties"]!["ambitReversed"]!.GetValue<bool>().Should().BeTrue();
    }

    [Fact]
    public void Export_LinesAndPoints_UseNativeGeometry()
    {
        var root = Export([
            new PolylineRegion([P(0.1, 0.1), P(0.4, 0.5), P(0.9, 0.2)], Style),
            new LineRegion(P(0.1, 0.9), P(0.8, 0.3), Style),
            new PointRegion(P(0.3, 0.6), Style),
        ]);

        var features = root["features"]!;
        features[0]!["geometry"]!["type"]!.GetValue<string>().Should().Be("LineString");
        features[0]!["geometry"]!["coordinates"]!.AsArray().Should().HaveCount(3);
        features[1]!["geometry"]!["coordinates"]!.AsArray().Should().HaveCount(2);
        features[2]!["geometry"]!["type"]!.GetValue<string>().Should().Be("Point");
        Pos(features[2]!["geometry"]!["coordinates"]).Should().Equal(0.3, 0.6);
    }

    [Fact]
    public void Export_Arrow_IsFlattenedLineStringWithControlProperties()
    {
        var arrow = new ArrowRegion(P(0.1, 0.1), P(0.5, 0.0), P(0.9, 0.7), Style);
        var feature = Export([arrow])["features"]![0]!;
        feature["geometry"]!["type"]!.GetValue<string>().Should().Be("LineString");
        feature["geometry"]!["coordinates"]!.AsArray().Should().HaveCount(ArrowRegion.FlattenSegments + 1);
        Pos(feature["properties"]!["arrowStart"]).Should().Equal(0.1, 0.1);
        Pos(feature["properties"]!["arrowControl"]).Should().Equal(0.5, 0.0);
        Pos(feature["properties"]!["arrowEnd"]).Should().Equal(0.9, 0.7);
    }

    [Fact]
    public void Export_Text_IsPointWithTextProperties()
    {
        var feature = Export([new TextRegion(P(0.3, 0.4), "note", Style, fontSize: 0.05)])["features"]![0]!;
        feature["geometry"]!["type"]!.GetValue<string>().Should().Be("Point");
        feature["properties"]!["text"]!.GetValue<string>().Should().Be("note");
        feature["properties"]!["fontSize"]!.GetValue<double>().Should().Be(0.05);
    }

    [Fact]
    public void Export_Scaled_UsesPixelsYDown()
    {
        var options = new GeoJsonOptions { ImageWidth = 200, ImageHeight = 100 };
        var feature = Export([new PointRegion(P(0.5, 0.25), Style)], options)["features"]![0]!;
        Pos(feature["geometry"]!["coordinates"]).Should().Equal(100, 25);
    }

    [Fact]
    public void Export_Normalized_WhenOnlyOneSizeIsSet()
    {
        var options = new GeoJsonOptions { ImageWidth = 200 };
        var feature = Export([new PointRegion(P(0.5, 0.25), Style)], options)["features"]![0]!;
        Pos(feature["geometry"]!["coordinates"]).Should().Equal(0.5, 0.25);
    }

    [Fact]
    public void Export_Style_CanBeSwitchedOff()
    {
        var region = new PointRegion(P(0.5, 0.5), Style);
        var on = Export([region])["features"]![0]!["properties"]!["style"]!;
        on["stroke"]!.GetValue<string>().Should().Be("#112233");
        on["fill"]!.GetValue<string>().Should().Be("#445566");
        on["thickness"]!.GetValue<double>().Should().Be(3.5);
        on["fillOpacity"]!.GetValue<double>().Should().Be(0.4);

        var off = Export([region], new GeoJsonOptions { IncludeStyle = false })["features"]![0]!["properties"]!.AsObject();
        off.ContainsKey("style").Should().BeFalse();
    }

    [Fact]
    public void RoundTrip_AllBuiltInTypes_Normalized()
    {
        var regions = AllTypes();
        var result = GeoJsonConverter.FromGeoJson(GeoJsonConverter.ToGeoJson(regions));

        result.Skipped.Should().Be(0);
        AssertSame(regions, result.Regions, 1e-9);
    }

    [Fact]
    public void RoundTrip_AllBuiltInTypes_Scaled()
    {
        var options = new GeoJsonOptions { ImageWidth = 4000, ImageHeight = 3000 };
        var regions = AllTypes();
        var result = GeoJsonConverter.FromGeoJson(GeoJsonConverter.ToGeoJson(regions, options), options: options);

        result.Skipped.Should().Be(0);
        AssertSame(regions, result.Regions, 1e-9);
    }

    [Fact]
    public void RoundTrip_DtosBuildRegionsThroughRegistry()
    {
        var registry = new RegionTypeRegistry().RegisterBuiltInTypes();
        var regions = AllTypes();
        var result = GeoJsonConverter.FromGeoJson(GeoJsonConverter.ToGeoJson(regions), registry);

        var rebuilt = result.Regions.Select(registry.CreateRegion).ToList();
        rebuilt.Should().HaveCount(regions.Count);
        ((RectangleRegion)rebuilt[0]).LockAspectRatio.Should().BeTrue();
        ((TextRegion)rebuilt[8]).Text.Should().Be("hello \"world\"");
        ((TextRegion)rebuilt[8]).MaxWidth.Should().Be(0.3);
        ((ArrowRegion)rebuilt[7]).TailAttachedRegionId.Should().Be(((ArrowRegion)regions[7]).TailAttachedRegionId);
        ((ArrowRegion)rebuilt[7]).TailGap.Should().Be(0.02);
        rebuilt[0].Label.Should().Be("rect");
        rebuilt[1].GroupId.Should().Be(regions[1].GroupId);
    }

    [Fact]
    public void Import_Style_RoundTripsAndCanBeIgnored()
    {
        var json = GeoJsonConverter.ToGeoJson([new PointRegion(P(0.5, 0.5), Style)]);

        var dto = GeoJsonConverter.FromGeoJson(json).Regions[0];
        dto.Style.StrokeColorHex.Should().Be("#112233");
        dto.Style.FillColorHex.Should().Be("#445566");
        dto.Style.StrokeThickness.Should().Be(3.5);
        dto.Style.FillOpacity.Should().Be(0.4);

        var ignored = GeoJsonConverter.FromGeoJson(json, options: new GeoJsonOptions { IncludeStyle = false }).Regions[0];
        ignored.Style.StrokeColorHex.Should().Be(RegionStyle.Default.StrokeColorHex);
    }

    [Fact]
    public void Import_ForeignGeoJson_MapsByGeometryAndDropsClosingVertex()
    {
        const string json = """
        {"type":"FeatureCollection","features":[
          {"type":"Feature","geometry":{"type":"Point","coordinates":[0.25,0.5]},"properties":{"name":"x"}},
          {"type":"Feature","geometry":{"type":"LineString","coordinates":[[0,0],[0.5,0.5],[1,0]]},"properties":null},
          {"type":"Feature","geometry":{"type":"Polygon","coordinates":[[[0,0],[1,0],[1,1],[0,0]]]},"properties":{}}
        ]}
        """;

        var result = GeoJsonConverter.FromGeoJson(json);

        result.Skipped.Should().Be(0);
        result.Regions.Select(r => r.TypeId).Should().Equal("point", "polyline", "polygon");
        result.Regions[0].Vertices.Should().Equal(P(0.25, 0.5));
        result.Regions[1].Vertices.Should().HaveCount(3);
        result.Regions[2].Vertices.Should().Equal(P(0, 0), P(1, 0), P(1, 1));
    }

    [Fact]
    public void Import_ForeignGeoJson_PixelsAreScaledDown()
    {
        const string json = """{"type":"Feature","geometry":{"type":"Point","coordinates":[100,50]},"properties":{}}""";
        var options = new GeoJsonOptions { ImageWidth = 200, ImageHeight = 100 };

        GeoJsonConverter.FromGeoJson(json, options: options).Regions[0].Vertices[0].Should().Be(P(0.5, 0.5));
    }

    [Fact]
    public void Import_SkipsMultiGeometriesAndBrokenFeatures()
    {
        const string json = """
        {"type":"FeatureCollection","features":[
          {"type":"Feature","geometry":{"type":"MultiPoint","coordinates":[[0,0],[1,1]]},"properties":{}},
          {"type":"Feature","geometry":{"type":"GeometryCollection","geometries":[]},"properties":{}},
          {"type":"Feature","geometry":null,"properties":{}},
          {"type":"Feature","geometry":{"type":"LineString","coordinates":[[0,0]]},"properties":{}},
          {"type":"Feature","geometry":{"type":"Point","coordinates":["a","b"]},"properties":{}},
          {"type":"Feature","geometry":{"type":"Point","coordinates":[0.5,0.5]},"properties":{}}
        ]}
        """;

        var result = GeoJsonConverter.FromGeoJson(json);

        result.Regions.Should().HaveCount(1);
        result.Skipped.Should().Be(5);
    }

    [Fact]
    public void Import_UnknownAmbitType_FallsBackToGeometryWhenRegistryGiven()
    {
        const string json = """{"type":"Feature","geometry":{"type":"Point","coordinates":[0.5,0.5]},"properties":{"ambitType":"star"}}""";

        GeoJsonConverter.FromGeoJson(json).Regions[0].TypeId.Should().Be("star");
        var registry = new RegionTypeRegistry().RegisterBuiltInTypes();
        GeoJsonConverter.FromGeoJson(json, registry).Regions[0].TypeId.Should().Be("point");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Import_EmptyInput_ThrowsArgumentException(string json) =>
        FluentActions.Invoking(() => GeoJsonConverter.FromGeoJson(json)).Should().Throw<ArgumentException>();

    [Theory]
    [InlineData("{not json")]
    [InlineData("[]")]
    [InlineData("""{"type":"Point","coordinates":[0,0]}""")]
    [InlineData("""{"type":"FeatureCollection"}""")]
    public void Import_InvalidGeoJson_ThrowsJsonException(string json) =>
        FluentActions.Invoking(() => GeoJsonConverter.FromGeoJson(json)).Should().Throw<JsonException>();

    [Fact]
    public void Options_NonPositiveSize_Throws() =>
        FluentActions.Invoking(() => GeoJsonConverter.ToGeoJson([], new GeoJsonOptions { ImageWidth = 0, ImageHeight = 10 }))
            .Should().Throw<ArgumentException>();

    private static void AssertSame(IReadOnlyList<IRegion> expected, IReadOnlyList<RegionDto> actual, double tolerance)
    {
        actual.Should().HaveCount(expected.Count);
        for (var i = 0; i < expected.Count; i++)
        {
            var region = expected[i];
            var dto = actual[i];
            dto.TypeId.Should().Be(region.TypeId);
            dto.Id.Should().Be(region.Id);
            dto.Label.Should().Be(region.Label);
            dto.GroupId.Should().Be(region.GroupId);
            dto.Vertices.Should().HaveCount(region.Vertices.Count, region.TypeId);
            for (var v = 0; v < region.Vertices.Count; v++)
            {
                dto.Vertices[v].X.Should().BeApproximately(region.Vertices[v].X, tolerance, region.TypeId);
                dto.Vertices[v].Y.Should().BeApproximately(region.Vertices[v].Y, tolerance, region.TypeId);
            }
        }
    }
}
