using FluentAssertions;
using Xunit;

namespace Ambit.Core.Tests;

public class EditorCommandTests
{
    private static readonly RegionStyle Style = new() { StrokeColorHex = "#FF0000" };

    private static RectangleRegion Rect(double l, double t, double r, double b) =>
        new(new NormalizedPoint(l, t), new NormalizedPoint(r, b), Style);

    private static RegionEditController Create(params IEditableRegion[] regions)
    {
        var c = new RegionEditController { CoordinateTransform = IdentityTransform.Default };
        c.SetRegions(regions);
        return c;
    }

    [Fact]
    public void Delete_RemovesSelection_AndReportsNothingWhenEmpty()
    {
        var a = Rect(0.1, 0.1, 0.3, 0.3);
        var c = Create(a);
        c.Execute(EditorCommand.Delete).Should().BeFalse();
        c.Select(a.Id);
        c.Execute(EditorCommand.Delete).Should().BeTrue();
        c.Regions.Should().BeEmpty();
    }

    [Fact]
    public void Cancel_ClearsSelectionWhenIdle_ThenReportsFalse()
    {
        var a = Rect(0.1, 0.1, 0.3, 0.3);
        var c = Create(a);
        c.Select(a.Id);
        c.Execute(EditorCommand.Cancel).Should().BeTrue();
        c.SelectedRegionIds.Should().BeEmpty();
        c.Execute(EditorCommand.Cancel).Should().BeFalse();
    }

    [Fact]
    public void Cancel_AbortsDraw_AndKeepsSelection()
    {
        var a = Rect(0.1, 0.1, 0.2, 0.2);
        var c = Create(a);
        c.Select(a.Id);
        c.EnableDrawing("rectangle");
        c.OnPointerPressed(new ControlPoint(500, 500));
        c.State.Should().Be(RegionEditState.DrawingNewRegion);

        c.Execute(EditorCommand.Cancel).Should().BeTrue();
        c.State.Should().Be(RegionEditState.Idle);
        c.DrawingRegion.Should().BeNull();
        c.SelectedRegionIds.Should().ContainSingle();
    }

    [Fact]
    public void CommitDrawing_OnlyTrueWhileDrawing()
    {
        var c = Create();
        c.Execute(EditorCommand.CommitDrawing).Should().BeFalse();
        c.EnableDrawing("polygon");
        c.OnPointerPressed(new ControlPoint(100, 100));
        c.OnPointerReleased(new ControlPoint(100, 100));
        c.OnPointerPressed(new ControlPoint(500, 100));
        c.OnPointerReleased(new ControlPoint(500, 100));
        c.OnPointerPressed(new ControlPoint(500, 500));
        c.OnPointerReleased(new ControlPoint(500, 500));
        c.Execute(EditorCommand.CommitDrawing).Should().BeTrue();
        c.Regions.Should().ContainSingle();
    }

    [Fact]
    public void SelectTool_LeavesDrawMode()
    {
        var c = Create();
        c.Execute(EditorCommand.SelectTool).Should().BeFalse();
        c.EnableDrawing("rectangle");
        c.Execute(EditorCommand.SelectTool).Should().BeTrue();
        c.ActiveDrawTypeId.Should().BeNull();
    }

    [Fact]
    public void ActivateTool_FollowsRegistrationOrder()
    {
        var c = Create();
        c.DrawingTools.TypeIds.Should().StartWith(["rectangle", "ellipse", "polygon", "polyline", "line", "point"]);
        c.Execute(new EditorAction(EditorCommand.ActivateTool, 1)).Should().BeTrue();
        c.ActiveDrawTypeId.Should().Be("rectangle");
        c.Execute(new EditorAction(EditorCommand.ActivateTool, 6)).Should().BeTrue();
        c.ActiveDrawTypeId.Should().Be("point");
    }

    [Fact]
    public void ActivateTool_CustomToolComesAfterBuiltIns_AndReplacingKeepsPosition()
    {
        var c = Create();
        c.DrawingTools.Register(new StubTool("custom"));
        c.Execute(new EditorAction(EditorCommand.ActivateTool, 9)).Should().BeTrue();
        c.ActiveDrawTypeId.Should().Be("custom");

        c.DrawingTools.Register(new RectangleDrawingTool());
        c.DrawingTools.TypeIds[0].Should().Be("rectangle");
        c.DrawingTools.TypeIds.Should().HaveCount(9);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(9)]
    [InlineData(-1)]
    public void ActivateTool_OutOfRange_ReturnsFalse(int n)
    {
        var c = Create();
        c.Execute(new EditorAction(EditorCommand.ActivateTool, n)).Should().BeFalse();
        c.ActiveDrawTypeId.Should().BeNull();
    }

    [Fact]
    public void Nudge_MovesSelection_RaisesModifiedOnce()
    {
        var a = Rect(0.2, 0.2, 0.4, 0.4);
        var b = Rect(0.5, 0.5, 0.6, 0.6);
        var c = Create(a, b);
        c.NudgeStep = 0.01;
        c.Select(a.Id);
        c.Select(b.Id, additive: true);
        var events = new List<RegionsChangedEventArgs>();
        c.RegionsChanged += (_, e) => events.Add(e);

        c.Execute(EditorCommand.NudgeRight).Should().BeTrue();
        a.Bounds.Left.Should().BeApproximately(0.21, 1e-9);
        b.Bounds.Left.Should().BeApproximately(0.51, 1e-9);
        events.Should().ContainSingle().Which.Kind.Should().Be(RegionsChangeKind.Modified);
        events[0].RegionIds.Should().HaveCount(2);

        c.Execute(EditorCommand.NudgeDownLarge).Should().BeTrue();
        a.Bounds.Top.Should().BeApproximately(0.30, 1e-9);
        c.Execute(EditorCommand.NudgeLeft).Should().BeTrue();
        c.Execute(EditorCommand.NudgeUp).Should().BeTrue();
    }

    [Fact]
    public void Nudge_WithNoSelection_ReturnsFalse()
    {
        var c = Create(Rect(0.2, 0.2, 0.4, 0.4));
        c.Execute(EditorCommand.NudgeLeft).Should().BeFalse();
    }

    [Fact]
    public void Nudge_DefaultStepIsAboutOnePixel()
    {
        var a = Rect(0.2, 0.2, 0.4, 0.4);
        var c = Create(a);
        c.Select(a.Id);
        var before = a.Bounds.Left;
        c.Execute(EditorCommand.NudgeRight);
        (a.Bounds.Left - before).Should().BeGreaterThan(0).And.BeLessThan(0.01);
    }

    private sealed class StubTool(string id) : IDrawingTool
    {
        public string TypeId => id;
        public DrawingGesture Gesture => DrawingGesture.DragBox;
        public int MinVertices => 2;
        public IEditableRegion? CreateDraft(Guid id, IReadOnlyList<NormalizedPoint> points, RegionStyle style) => null;
    }
}

// Run these once multi-select lands: Group/Ungroup/SelectAll wiring.
public class EditorCommandSelectionWiringTests
{
    [Fact]
    public void SelectAll_SelectsEveryRegion()
    {
        var c = new RegionEditController { CoordinateTransform = IdentityTransform.Default };
        c.SetRegions([
            new RectangleRegion(new NormalizedPoint(0.1, 0.1), new NormalizedPoint(0.2, 0.2), RegionStyle.Default),
            new RectangleRegion(new NormalizedPoint(0.5, 0.5), new NormalizedPoint(0.6, 0.6), RegionStyle.Default)]);
        c.Execute(EditorCommand.SelectAll).Should().BeTrue();
        c.SelectedRegionIds.Should().HaveCount(2);
    }
}
