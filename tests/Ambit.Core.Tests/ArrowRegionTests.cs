using System.Globalization;
using System.Text.Json;
using FluentAssertions;

namespace Ambit.Core.Tests;

/// <summary>A tiny stand-in for a text box: fixed rectangular bounds that can be moved or resized from a test.</summary>
internal sealed class BoxRegion : RegionBase
{
    private NormalizedBounds _bounds;

    public BoxRegion(NormalizedBounds bounds, Guid? id = null)
        : base(id, new RegionStyle { StrokeColorHex = "#000000" }, null, null, null) => _bounds = bounds;

    public override string TypeId => "test-box";
    public override IReadOnlyList<NormalizedPoint> Vertices =>
        [new(_bounds.Left, _bounds.Top), new(_bounds.Right, _bounds.Bottom)];
    public override NormalizedBounds Bounds => _bounds;
    public override double Area => _bounds.Width * _bounds.Height;
    public override IReadOnlyList<RegionHandle> GetHandles() => [];

    public override bool HitTestBody(NormalizedPoint p, double tolerance) =>
        p.X >= _bounds.Left && p.X <= _bounds.Right && p.Y >= _bounds.Top && p.Y <= _bounds.Bottom;

    public override void MoveHandle(int handleIndex, NormalizedPoint newPosition) =>
        throw new ArgumentOutOfRangeException(nameof(handleIndex));

    public override void Translate(NormalizedVector d)
    {
        _bounds = new NormalizedBounds(_bounds.Left + d.Dx, _bounds.Top + d.Dy, _bounds.Right + d.Dx, _bounds.Bottom + d.Dy);
        Touch();
    }

    public void Resize(NormalizedBounds bounds)
    {
        _bounds = bounds;
        Touch();
    }
}

public sealed class ArrowRegionTests
{
    private static readonly RegionStyle Style = new() { StrokeColorHex = "#000000" };

    private static ArrowRegion Arrow(Guid? attached = null) =>
        new(new NormalizedPoint(0.2, 0.5), new NormalizedPoint(0.5, 0.62), new NormalizedPoint(0.8, 0.5), Style, tailAttachedRegionId: attached);

    private static RegionEditController Controller(params IEditableRegion[] regions)
    {
        var c = new RegionEditController { CoordinateTransform = IdentityTransform.Default, NudgeStep = 0.05 };
        c.SetRegions(regions);
        return c;
    }

    private static void Drag(RegionEditController c, double fromX, double fromY, double toX, double toY)
    {
        c.OnPointerPressed(new ControlPoint(fromX, fromY));
        c.OnPointerMoved(new ControlPoint((fromX + toX) / 2, (fromY + toY) / 2));
        c.OnPointerMoved(new ControlPoint(toX, toY));
        c.OnPointerReleased(new ControlPoint(toX, toY));
    }

    private static NormalizedPoint Snapped(ArrowRegion source, NormalizedBounds target)
    {
        var copy = new ArrowRegion(source.Start, source.Control, source.End, Style);
        copy.SnapTailTo(target);
        return copy.Start;
    }

    // ---- geometry ----

    [Fact]
    public void Geometry_IsQuadraticCurveWithThreeHandles()
    {
        var arrow = Arrow();

        arrow.TypeId.Should().Be("arrow");
        WellKnownRegionTypes.Arrow.Should().Be("arrow");
        arrow.IsOpenPath.Should().BeTrue();
        arrow.Area.Should().Be(0);
        arrow.Vertices.Should().Equal(arrow.Start, arrow.Control, arrow.End);
        arrow.GetHandles().Select(h => h.Index).Should().Equal(0, 1, 2);
        arrow.TailAttachedRegionId.Should().BeNull();
        arrow.TailGap.Should().Be(0.01);
    }

    [Fact]
    public void PathPoints_FlattensCurveIntoTwentyFourSegments()
    {
        var arrow = Arrow();
        var pts = arrow.PathPoints;

        pts.Should().HaveCount(25);
        pts[0].Should().Be(arrow.Start);
        pts[^1].Should().Be(arrow.End);
        // t = 0.5 is 0.25*start + 0.5*control + 0.25*end.
        pts[12].X.Should().BeApproximately(0.5, 1e-9);
        pts[12].Y.Should().BeApproximately(0.25 * 0.5 + 0.5 * 0.62 + 0.25 * 0.5, 1e-9);
    }

    [Fact]
    public void Bounds_CoverTheCurveNotTheControlPoint()
    {
        var arrow = Arrow();

        arrow.Bounds.Left.Should().BeApproximately(0.2, 1e-9);
        arrow.Bounds.Right.Should().BeApproximately(0.8, 1e-9);
        arrow.Bounds.Top.Should().BeApproximately(0.5, 1e-9);
        arrow.Bounds.Bottom.Should().BeApproximately(0.56, 1e-9);
    }

    [Fact]
    public void HitTestBody_FollowsCurveNotChord()
    {
        var arrow = Arrow();

        arrow.HitTestBody(new NormalizedPoint(0.5, 0.56), 0.01).Should().BeTrue();
        arrow.HitTestBody(new NormalizedPoint(0.5, 0.5), 0.01).Should().BeFalse();
    }

    [Fact]
    public void CreateDefaultControl_BendsAwayFromTheChord()
    {
        var a = new NormalizedPoint(0.2, 0.5);
        var b = new NormalizedPoint(0.8, 0.5);

        var control = ArrowRegion.CreateDefaultControl(a, b);

        control.X.Should().BeApproximately(0.5, 1e-9);
        Math.Abs(control.Y - 0.5).Should().BeApproximately(0.6 * 0.2, 1e-9);
        ArrowRegion.CreateDefaultControl(a, a).Should().Be(a);
    }

    [Fact]
    public void MoveHandle_UpdatesVertexInvalidatesCurveAndBumpsRevision()
    {
        var arrow = Arrow();
        var before = arrow.PathPoints;
        var rev = arrow.Revision;

        arrow.MoveHandle(2, new NormalizedPoint(0.9, 0.3));

        arrow.End.Should().Be(new NormalizedPoint(0.9, 0.3));
        arrow.PathPoints.Should().NotBeSameAs(before);
        arrow.PathPoints[^1].Should().Be(new NormalizedPoint(0.9, 0.3));
        arrow.GetHandles()[2].Position.Should().Be(new NormalizedPoint(0.9, 0.3));
        arrow.Revision.Should().BeGreaterThan(rev);
        var act = () => arrow.MoveHandle(3, new NormalizedPoint(0, 0));
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Translate_MovesAllThreePointsAndBumpsRevision()
    {
        var arrow = Arrow();
        var rev = arrow.Revision;

        arrow.Translate(new NormalizedVector(0.1, 0.1));

        arrow.Start.X.Should().BeApproximately(0.3, 1e-9);
        arrow.Control.Y.Should().BeApproximately(0.72, 1e-9);
        arrow.End.X.Should().BeApproximately(0.9, 1e-9);
        arrow.Revision.Should().BeGreaterThan(rev);
    }

    [Fact]
    public void TailAttachedRegionId_BumpsRevisionOnlyOnChange()
    {
        var arrow = Arrow();
        var id = Guid.NewGuid();
        arrow.TailAttachedRegionId = id;
        var rev = arrow.Revision;

        arrow.TailAttachedRegionId = id;

        arrow.Revision.Should().Be(rev);
    }

    [Fact]
    public void Style_ArrowHeadDefaultsAndWith()
    {
        Style.ArrowHeadStyle.Should().Be(ArrowHeadStyle.Open);
        Style.ArrowHeadSizePixels.Should().Be(12);
        Style.ArrowHeadAngleDegrees.Should().Be(28);

        var styled = Style.With(arrowHeadStyle: ArrowHeadStyle.Filled, arrowHeadSizePixels: 20, arrowHeadAngleDegrees: 35);
        styled.ArrowHeadStyle.Should().Be(ArrowHeadStyle.Filled);
        styled.ArrowHeadSizePixels.Should().Be(20);
        styled.ArrowHeadAngleDegrees.Should().Be(35);
        styled.With(strokeThickness: 3).ArrowHeadStyle.Should().Be(ArrowHeadStyle.Filled);
    }

    // ---- snapping ----

    [Fact]
    public void SnapTailTo_ExitsBoundsAlongRayFromCentreThenAddsGap()
    {
        var box = new NormalizedBounds(0.4, 0.4, 0.6, 0.6);

        var below = new ArrowRegion(new NormalizedPoint(0, 0), new NormalizedPoint(0.5, 0.9), new NormalizedPoint(0.5, 1), Style);
        below.SnapTailTo(box).Should().BeTrue();
        below.Start.X.Should().BeApproximately(0.5, 1e-9);
        below.Start.Y.Should().BeApproximately(0.61, 1e-9);
        below.SnapTailTo(box).Should().BeFalse();

        var diagonal = new ArrowRegion(new NormalizedPoint(0, 0), new NormalizedPoint(0.9, 0.9), new NormalizedPoint(1, 1), Style);
        diagonal.SnapTailTo(box);
        var d = 0.01 / Math.Sqrt(2);
        diagonal.Start.X.Should().BeApproximately(0.6 + d, 1e-9);
        diagonal.Start.Y.Should().BeApproximately(0.6 + d, 1e-9);
    }

    [Fact]
    public void SnapTailTo_ControlInsideTarget_AimsAtHeadInstead()
    {
        var box = new NormalizedBounds(0.4, 0.4, 0.6, 0.6);
        var arrow = new ArrowRegion(new NormalizedPoint(0, 0), new NormalizedPoint(0.5, 0.5), new NormalizedPoint(0.9, 0.5), Style);

        arrow.SnapTailTo(box);

        arrow.Start.X.Should().BeApproximately(0.61, 1e-9);
        arrow.Start.Y.Should().BeApproximately(0.5, 1e-9);
    }

    // ---- serialization ----

    [Fact]
    public void Factory_RoundTripsThroughJson_KeepingAttachmentAndGap()
    {
        var registry = new RegionTypeRegistry().RegisterBuiltInTypes();
        var factory = new ArrowRegionFactory();
        var target = Guid.NewGuid();
        var group = Guid.NewGuid();
        var style = Style.With(arrowHeadStyle: ArrowHeadStyle.Filled, arrowHeadSizePixels: 15);
        var original = new ArrowRegion(
            new NormalizedPoint(0.1, 0.2), new NormalizedPoint(0.3, 0.6), new NormalizedPoint(0.7, 0.4), style,
            label: "note", groupId: group, tailAttachedRegionId: target, tailGap: 0.025);

        var previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("de-DE");
        try
        {
            var dto = factory.ToDto(original, []);
            dto.SchemaVersion.Should().Be(RegionDto.CurrentSchemaVersion);
            dto.Properties["tailGap"].Should().Be("0.025");

            var loaded = JsonSerializer.Deserialize<RegionDto>(JsonSerializer.Serialize(dto))!;
            var arrow = registry.GetRegionFactory("arrow").Create(loaded, []).Should().BeOfType<ArrowRegion>().Subject;

            arrow.Id.Should().Be(original.Id);
            arrow.Vertices.Should().Equal(original.Vertices);
            arrow.TailAttachedRegionId.Should().Be(target);
            arrow.TailGap.Should().Be(0.025);
            arrow.GroupId.Should().Be(group);
            arrow.Label.Should().Be("note");
            arrow.Style.ArrowHeadStyle.Should().Be(ArrowHeadStyle.Filled);
            arrow.Style.ArrowHeadSizePixels.Should().Be(15);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public void Factory_DetachedArrowRoundTripsAndBadPropertiesFallBack()
    {
        var factory = new ArrowRegionFactory();
        var dto = factory.ToDto(Arrow(), []);
        dto.Properties["tailAttachedRegionId"].Should().BeNull();
        ((ArrowRegion)factory.Create(dto, [])).TailAttachedRegionId.Should().BeNull();

        var bad = new RegionDto
        {
            Id = Guid.NewGuid(),
            TypeId = "arrow",
            Vertices = Arrow().Vertices,
            Style = Style,
            Properties = new Dictionary<string, string?> { ["tailAttachedRegionId"] = "nope", ["tailGap"] = "-3" },
        };
        var arrow = (ArrowRegion)factory.Create(bad, []);
        arrow.TailAttachedRegionId.Should().BeNull();
        arrow.TailGap.Should().Be(ArrowRegion.DefaultTailGap);

        var wrong = () => factory.Create(new RegionDto { Id = Guid.NewGuid(), TypeId = "arrow", Vertices = [new NormalizedPoint(0, 0)], Style = Style }, []);
        wrong.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Factory_CreateDraftUsesDefaultControl()
    {
        var a = new NormalizedPoint(0.1, 0.1);
        var b = new NormalizedPoint(0.5, 0.1);

        var draft = (ArrowRegion)new ArrowRegionFactory().CreateDraft(Guid.NewGuid(), a, b, Style, []);

        draft.Control.Should().Be(ArrowRegion.CreateDefaultControl(a, b));
        new DrawingToolRegistry().TypeIds.Should().ContainInOrder("line", "point", "arrow");
    }

    // ---- hit testing ----

    [Fact]
    public void HitTest_ClickOnCurveHitsArrowAndChordMidpointDoesNot()
    {
        var arrow = Arrow();
        var c = Controller(arrow);

        c.HitTest(new ControlPoint(500, 560)).Region.Should().BeSameAs(arrow);
        c.HitTest(new ControlPoint(500, 500)).Kind.Should().Be(HitTestKind.Background);
    }

    // ---- attachment: drawing ----

    [Fact]
    public void Draw_StartingInsideARegion_AttachesTheTail()
    {
        var box = new BoxRegion(new NormalizedBounds(0.1, 0.1, 0.3, 0.2));
        var c = Controller(box);
        c.EnableDrawing("arrow");

        Drag(c, 200, 150, 700, 600);

        var arrow = c.Regions.OfType<ArrowRegion>().Single();
        arrow.TailAttachedRegionId.Should().Be(box.Id);
        (arrow.Start.Y > 0.2 || arrow.Start.X > 0.3 || arrow.Start.X < 0.1 || arrow.Start.Y < 0.1).Should().BeTrue();
        arrow.Start.Should().Be(Snapped(arrow, box.Bounds));
        arrow.End.Should().Be(new NormalizedPoint(0.7, 0.6));
    }

    [Fact]
    public void Draw_StartingOnBackgroundOrOnAnotherArrow_DoesNotAttach()
    {
        var box = new BoxRegion(new NormalizedBounds(0.1, 0.1, 0.3, 0.2));
        var existing = Arrow();
        var c = Controller(box, existing);
        c.EnableDrawing("arrow");

        Drag(c, 800, 150, 900, 300);
        Drag(c, 500, 560, 600, 800);

        c.Regions.OfType<ArrowRegion>().Where(a => a != existing).Should().HaveCount(2)
            .And.OnlyContain(a => a.TailAttachedRegionId == null);
    }

    // ---- attachment: following ----

    [Fact]
    public void MovingTheTarget_DragsTheTailAlongAndReportsTheArrow()
    {
        var box = new BoxRegion(new NormalizedBounds(0.1, 0.1, 0.3, 0.2));
        var arrow = new ArrowRegion(new NormalizedPoint(0.2, 0.3), new NormalizedPoint(0.4, 0.5), new NormalizedPoint(0.7, 0.6), Style, tailAttachedRegionId: box.Id);
        var c = Controller(box, arrow);
        var events = new List<RegionsChangedEventArgs>();
        c.RegionsChanged += (_, e) => events.Add(e);
        var start = arrow.Start;

        Drag(c, 200, 150, 500, 150);

        box.Bounds.Left.Should().BeApproximately(0.4, 1e-9);
        arrow.Start.Should().NotBe(start);
        arrow.Start.Should().Be(Snapped(arrow, box.Bounds));
        arrow.End.Should().Be(new NormalizedPoint(0.7, 0.6));
        events.Should().ContainSingle().Which.RegionIds.Should().BeEquivalentTo([box.Id, arrow.Id]);
    }

    [Fact]
    public void MovingTheArrowHead_DoesNotMoveTheTarget()
    {
        var box = new BoxRegion(new NormalizedBounds(0.1, 0.1, 0.3, 0.2));
        var arrow = new ArrowRegion(new NormalizedPoint(0.2, 0.3), new NormalizedPoint(0.4, 0.5), new NormalizedPoint(0.7, 0.6), Style, tailAttachedRegionId: box.Id);
        var c = Controller(box, arrow);

        Drag(c, 700, 600, 800, 800);

        box.Bounds.Should().Be(new NormalizedBounds(0.1, 0.1, 0.3, 0.2));
        arrow.End.Should().Be(new NormalizedPoint(0.8, 0.8));
        arrow.TailAttachedRegionId.Should().Be(box.Id);
        arrow.Start.Should().Be(Snapped(arrow, box.Bounds));
    }

    [Fact]
    public void TranslatingTheArrowBodyAlone_KeepsItAttachedAndReSnapsTheTail()
    {
        var box = new BoxRegion(new NormalizedBounds(0.1, 0.1, 0.3, 0.2));
        var arrow = new ArrowRegion(new NormalizedPoint(0.2, 0.3), new NormalizedPoint(0.4, 0.5), new NormalizedPoint(0.7, 0.6), Style, tailAttachedRegionId: box.Id);
        var c = Controller(box, arrow);
        c.Select(arrow.Id);

        c.Execute(new EditorAction(EditorCommand.NudgeDown)).Should().BeTrue();

        arrow.TailAttachedRegionId.Should().Be(box.Id);
        arrow.End.Y.Should().BeApproximately(0.65, 1e-9); // 0.05 nudge
        arrow.Start.Should().Be(Snapped(arrow, box.Bounds));
    }

    [Fact]
    public void Nudging_TheTarget_ReSnapsTheTail()
    {
        var box = new BoxRegion(new NormalizedBounds(0.1, 0.1, 0.3, 0.2));
        var arrow = new ArrowRegion(new NormalizedPoint(0.2, 0.3), new NormalizedPoint(0.4, 0.5), new NormalizedPoint(0.7, 0.6), Style, tailAttachedRegionId: box.Id);
        var c = Controller(box, arrow);
        var events = new List<RegionsChangedEventArgs>();
        c.RegionsChanged += (_, e) => events.Add(e);
        c.Select(box.Id);

        c.Execute(new EditorAction(EditorCommand.NudgeRightLarge));

        box.Bounds.Left.Should().BeApproximately(0.6, 1e-9);
        arrow.Start.Should().Be(Snapped(arrow, box.Bounds));
        events.Single().RegionIds.Should().BeEquivalentTo([box.Id, arrow.Id]);
    }

    [Fact]
    public void RefreshAttachments_PicksUpExternalResizeOfTheTarget()
    {
        var box = new BoxRegion(new NormalizedBounds(0.1, 0.1, 0.3, 0.2));
        var arrow = new ArrowRegion(new NormalizedPoint(0.2, 0.3), new NormalizedPoint(0.4, 0.5), new NormalizedPoint(0.7, 0.6), Style, tailAttachedRegionId: box.Id);
        var c = Controller(box, arrow);
        c.RefreshAttachments().Should().BeFalse();
        var rev = arrow.Revision;
        var events = new List<RegionsChangedEventArgs>();
        c.RegionsChanged += (_, e) => events.Add(e);

        box.Resize(new NormalizedBounds(0.1, 0.1, 0.3, 0.35));
        c.RefreshAttachments().Should().BeTrue();

        arrow.Revision.Should().BeGreaterThan(rev);
        arrow.Start.Should().Be(Snapped(arrow, box.Bounds));
        events.Single().Kind.Should().Be(RegionsChangeKind.Modified);
    }

    [Fact]
    public void SetRegions_SnapsLoadedArrowsAndDetachesDanglingOnes()
    {
        var box = new BoxRegion(new NormalizedBounds(0.1, 0.1, 0.3, 0.2));
        var good = new ArrowRegion(new NormalizedPoint(0.9, 0.9), new NormalizedPoint(0.4, 0.5), new NormalizedPoint(0.7, 0.6), Style, tailAttachedRegionId: box.Id);
        var dangling = new ArrowRegion(new NormalizedPoint(0.9, 0.9), new NormalizedPoint(0.4, 0.5), new NormalizedPoint(0.7, 0.6), Style, tailAttachedRegionId: Guid.NewGuid());

        Controller(box, good, dangling);

        good.Start.Should().Be(Snapped(good, box.Bounds));
        dangling.TailAttachedRegionId.Should().BeNull();
        dangling.Start.Should().Be(new NormalizedPoint(0.9, 0.9));
    }

    // ---- attachment: tail handle ----

    [Fact]
    public void DraggingTheTailHandle_OntoAnotherRegionReattaches_AndOntoBackgroundDetaches()
    {
        var a = new BoxRegion(new NormalizedBounds(0.1, 0.1, 0.3, 0.2));
        var b = new BoxRegion(new NormalizedBounds(0.6, 0.1, 0.9, 0.2));
        var arrow = new ArrowRegion(new NormalizedPoint(0.2, 0.3), new NormalizedPoint(0.4, 0.5), new NormalizedPoint(0.7, 0.6), Style, tailAttachedRegionId: a.Id);
        var c = Controller(a, b, arrow);
        var tail = arrow.Start;

        Drag(c, tail.X * 1000, tail.Y * 1000, 750, 150);

        arrow.TailAttachedRegionId.Should().Be(b.Id);
        arrow.Start.Should().Be(Snapped(arrow, b.Bounds));

        tail = arrow.Start;
        Drag(c, tail.X * 1000, tail.Y * 1000, 800, 900);

        arrow.TailAttachedRegionId.Should().BeNull();
        arrow.Start.Should().Be(new NormalizedPoint(0.8, 0.9));
    }

    [Fact]
    public void DraggingTheTailHandle_IsNotPulledBackToTheOldTargetMidDrag()
    {
        var a = new BoxRegion(new NormalizedBounds(0.1, 0.1, 0.3, 0.2));
        var arrow = new ArrowRegion(new NormalizedPoint(0.2, 0.3), new NormalizedPoint(0.4, 0.5), new NormalizedPoint(0.7, 0.6), Style, tailAttachedRegionId: a.Id);
        var c = Controller(a, arrow);
        var tail = arrow.Start;

        c.OnPointerPressed(new ControlPoint(tail.X * 1000, tail.Y * 1000));
        c.OnPointerMoved(new ControlPoint(800, 900));

        arrow.Start.Should().Be(new NormalizedPoint(0.8, 0.9));
        c.OnPointerReleased(new ControlPoint(800, 900));
    }

    [Fact]
    public void TailDroppedOnAnotherArrow_Detaches()
    {
        var a = new BoxRegion(new NormalizedBounds(0.1, 0.1, 0.3, 0.2));
        var other = Arrow();
        var arrow = new ArrowRegion(new NormalizedPoint(0.2, 0.3), new NormalizedPoint(0.4, 0.5), new NormalizedPoint(0.7, 0.9), Style, tailAttachedRegionId: a.Id);
        var c = Controller(a, other, arrow);
        var tail = arrow.Start;

        Drag(c, tail.X * 1000, tail.Y * 1000, 500, 560);

        arrow.TailAttachedRegionId.Should().BeNull();
    }

    // ---- attachment: deletion and cycles ----

    [Fact]
    public void DeletingTheTarget_DetachesTheArrowInPlace_RemovedThenModified()
    {
        var box = new BoxRegion(new NormalizedBounds(0.1, 0.1, 0.3, 0.2));
        var arrow = new ArrowRegion(new NormalizedPoint(0.2, 0.3), new NormalizedPoint(0.4, 0.5), new NormalizedPoint(0.7, 0.6), Style, tailAttachedRegionId: box.Id);
        var c = Controller(box, arrow);
        arrow.Start.Should().Be(Snapped(arrow, box.Bounds));
        var tail = arrow.Start;
        var events = new List<RegionsChangedEventArgs>();
        c.RegionsChanged += (_, e) => events.Add(e);
        c.Select(box.Id);

        c.DeleteSelected().Should().BeTrue();

        events.Select(e => e.Kind).Should().Equal(RegionsChangeKind.Removed, RegionsChangeKind.Modified);
        events[0].RegionIds.Should().Equal(box.Id);
        events[1].RegionIds.Should().Equal(arrow.Id);
        arrow.TailAttachedRegionId.Should().BeNull();
        arrow.Start.Should().Be(tail);
        c.Regions.Should().ContainSingle().Which.Should().BeSameAs(arrow);
    }

    [Fact]
    public void ArrowsCannotAttachToThemselvesOrToOtherArrows()
    {
        var first = Arrow();
        var second = Arrow();
        var self = Arrow();
        first.TailAttachedRegionId = second.Id;
        self.TailAttachedRegionId = self.Id;

        var c = Controller(first, second, self);
        c.Select(first.Id);
        c.Execute(new EditorAction(EditorCommand.NudgeRightLarge));

        first.TailAttachedRegionId.Should().BeNull();
        self.TailAttachedRegionId.Should().BeNull();
    }

    // ---- acceptance ----

    [Fact]
    public void Scenario_TextFollowsAndArrowDetachesWhenTextIsDeleted()
    {
        var text = new BoxRegion(new NormalizedBounds(0.1, 0.1, 0.3, 0.2));
        var marker = new PointRegion(new NormalizedPoint(0.7, 0.6), Style);
        var arrow = new ArrowRegion(new NormalizedPoint(0.2, 0.3), new NormalizedPoint(0.4, 0.5), marker.Position, Style, tailAttachedRegionId: text.Id);
        var c = Controller(text, arrow, marker);

        Drag(c, 200, 150, 300, 350);

        text.Bounds.Top.Should().BeApproximately(0.3, 1e-9);
        arrow.Start.Should().Be(Snapped(arrow, text.Bounds));
        arrow.End.Should().Be(marker.Position);
        marker.Position.Should().Be(new NormalizedPoint(0.7, 0.6));

        var tail = arrow.Start;
        c.Select(text.Id);
        c.DeleteSelected();

        arrow.TailAttachedRegionId.Should().BeNull();
        arrow.Start.Should().Be(tail);
        c.Regions.Should().HaveCount(2);
    }
}
