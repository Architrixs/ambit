using System.Text.Json;
using FluentAssertions;

namespace Ambit.Core.Tests;

public sealed class PointRegionTests
{
    private static readonly RegionStyle Style = new() { StrokeColorHex = "#000000" };

    [Fact]
    public void Geometry_IsSingleVertexWithZeroSizeBoundsAndNoHandles()
    {
        var point = new PointRegion(new NormalizedPoint(0.3, 0.4), Style);

        point.TypeId.Should().Be("point");
        point.Vertices.Should().Equal(new NormalizedPoint(0.3, 0.4));
        point.Bounds.Width.Should().Be(0);
        point.Bounds.Height.Should().Be(0);
        point.Area.Should().Be(0);
        point.IsOpenPath.Should().BeFalse();
        point.GetHandles().Should().BeEmpty();
        WellKnownRegionTypes.Point.Should().Be("point");
    }

    [Fact]
    public void MoveHandle_Throws()
    {
        var point = new PointRegion(new NormalizedPoint(0.3, 0.4), Style);
        var act = () => point.MoveHandle(0, new NormalizedPoint(0.5, 0.5));
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void HitTestBody_UsesTolerance()
    {
        var point = new PointRegion(new NormalizedPoint(0.5, 0.5), Style);

        point.HitTestBody(new NormalizedPoint(0.505, 0.5), 0.01).Should().BeTrue();
        point.HitTestBody(new NormalizedPoint(0.52, 0.5), 0.01).Should().BeFalse();
    }

    [Fact]
    public void Translate_MovesClampsAndBumpsRevision()
    {
        var point = new PointRegion(new NormalizedPoint(0.5, 0.5), Style);
        var revision = point.Revision;

        point.Translate(new NormalizedVector(0.1, -0.1));
        point.Position.X.Should().BeApproximately(0.6, 1e-9);
        point.Position.Y.Should().BeApproximately(0.4, 1e-9);
        point.Revision.Should().BeGreaterThan(revision);

        point.Translate(new NormalizedVector(5, -5));
        point.Position.Should().Be(new NormalizedPoint(1, 0));
    }

    [Fact]
    public void Style_PointMarkerDefaultsAndWith()
    {
        Style.PointMarkerShape.Should().Be(PointMarkerShape.Dot);
        Style.PointRadiusPixels.Should().Be(5);
        Style.PointRingColorHex.Should().BeNull();

        var styled = Style.With(pointMarkerShape: PointMarkerShape.Pin, pointRadiusPixels: 8, pointRingColorHex: "#FFA500", pointRingThickness: 3);
        styled.PointMarkerShape.Should().Be(PointMarkerShape.Pin);
        styled.PointRadiusPixels.Should().Be(8);
        styled.PointRingColorHex.Should().Be("#FFA500");
        styled.PointRingThickness.Should().Be(3);
        styled.With(clearPointRingColorHex: true).PointRingColorHex.Should().BeNull();
        styled.With(strokeThickness: 1).PointRadiusPixels.Should().Be(8);
    }

    [Fact]
    public void Factory_RoundTripsThroughDtoAndJson_KeepingMarkerStyle()
    {
        var registry = new RegionTypeRegistry().RegisterBuiltInTypes();
        var factory = new PointRegionFactory();
        var group = Guid.NewGuid();
        var style = Style.With(pointMarkerShape: PointMarkerShape.Cross, pointRadiusPixels: 9, pointRingColorHex: "#FFA500", pointRingThickness: 3);
        var original = new PointRegion(new NormalizedPoint(0.2, 0.7), style, label: "P1", groupId: group);

        var dto = factory.ToDto(original, []);
        dto.SchemaVersion.Should().Be(RegionDto.CurrentSchemaVersion);
        dto.GroupId.Should().Be(group);

        var json = JsonSerializer.Serialize(dto);
        var loaded = JsonSerializer.Deserialize<RegionDto>(json)!;
        var restored = registry.GetRegionFactory("point").Create(loaded, []);

        var point = restored.Should().BeOfType<PointRegion>().Subject;
        point.Id.Should().Be(original.Id);
        point.Position.Should().Be(original.Position);
        point.Label.Should().Be("P1");
        point.GroupId.Should().Be(group);
        point.Style.PointMarkerShape.Should().Be(PointMarkerShape.Cross);
        point.Style.PointRadiusPixels.Should().Be(9);
        point.Style.PointRingColorHex.Should().Be("#FFA500");
        point.Style.PointRingThickness.Should().Be(3);
    }

    [Fact]
    public void Factory_LoadsLegacyStyleJsonWithoutMarkerFields()
    {
        var json = $$$"""
            {"Id":"{{{Guid.NewGuid()}}}","TypeId":"point","Vertices":[{"X":0.1,"Y":0.2}],
             "Style":{"StrokeColorHex":"#112233"}}
            """;
        var dto = JsonSerializer.Deserialize<RegionDto>(json)!;

        var point = (PointRegion)new PointRegionFactory().Create(dto, []);

        point.Style.PointMarkerShape.Should().Be(PointMarkerShape.Dot);
        point.Style.PointRadiusPixels.Should().Be(5);
    }

    [Fact]
    public void Factory_RejectsWrongVertexCount()
    {
        var dto = new RegionDto
        {
            Id = Guid.NewGuid(),
            TypeId = "point",
            Vertices = [new NormalizedPoint(0, 0), new NormalizedPoint(1, 1)],
            Style = Style,
        };
        var act = () => new PointRegionFactory().Create(dto, []);
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Controller_SingleClickDrawsPointAndRaisesAdded()
    {
        var controller = new RegionEditController { CoordinateTransform = IdentityTransform.Default };
        controller.ActiveDrawTypeId = WellKnownRegionTypes.Point;
        RegionsChangedEventArgs? args = null;
        controller.RegionsChanged += (_, e) => args = e;

        controller.OnPointerPressed(new ControlPoint(250, 750));
        controller.OnPointerReleased(new ControlPoint(250, 750));

        var point = controller.Regions.Should().ContainSingle().Subject.Should().BeOfType<PointRegion>().Subject;
        point.Position.X.Should().BeApproximately(0.25, 1e-9);
        point.Position.Y.Should().BeApproximately(0.75, 1e-9);
        args.Should().NotBeNull();
        args!.Kind.Should().Be(RegionsChangeKind.Added);
        controller.State.Should().Be(RegionEditState.Idle);
    }

    [Fact]
    public void Controller_DragMovesPointAndDeleteRemovesIt()
    {
        var point = new PointRegion(new NormalizedPoint(0.5, 0.5), Style);
        var controller = new RegionEditController { CoordinateTransform = IdentityTransform.Default };
        controller.SetRegions([point]);

        controller.OnPointerPressed(new ControlPoint(503, 502));
        controller.OnPointerMoved(new ControlPoint(703, 602));
        controller.OnPointerReleased(new ControlPoint(703, 602));

        point.Position.X.Should().BeApproximately(0.7, 0.01);
        point.Position.Y.Should().BeApproximately(0.6, 0.01);
        controller.SelectedRegionId.Should().Be(point.Id);

        controller.DeleteSelected().Should().BeTrue();
        controller.Regions.Should().BeEmpty();
    }
}
