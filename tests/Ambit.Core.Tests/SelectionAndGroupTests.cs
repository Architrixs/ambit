using FluentAssertions;
using Xunit;

namespace Ambit.Core.Tests;

public class SelectionAndGroupTests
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

    private static ControlPoint P(double x, double y) => new(x, y);

    private static void Marquee(RegionEditController c, ControlPoint from, ControlPoint to, InputModifiers mods = InputModifiers.None)
    {
        c.OnPointerPressed(from, PointerKind.Mouse, mods);
        c.OnPointerMoved(to);
        c.OnPointerReleased(to);
    }

    [Theory]
    [InlineData(InputModifiers.Shift)]
    [InlineData(InputModifiers.Ctrl)]
    public void ModifierClick_TogglesBodyInSelection(InputModifiers mods)
    {
        var a = Rect(0.1, 0.1, 0.3, 0.3);
        var b = Rect(0.5, 0.5, 0.9, 0.9);
        var c = Create(a, b);

        c.OnPointerPressed(P(200, 200), PointerKind.Mouse, InputModifiers.None);
        c.OnPointerReleased(P(200, 200));
        c.OnPointerPressed(P(700, 700), PointerKind.Mouse, mods);
        c.OnPointerReleased(P(700, 700));
        c.SelectedRegionIds.Should().BeEquivalentTo([a.Id, b.Id]);
        c.SelectedRegionId.Should().Be(b.Id);

        c.OnPointerPressed(P(700, 700), PointerKind.Mouse, mods);
        c.OnPointerReleased(P(700, 700));
        c.SelectedRegionIds.Should().Equal(a.Id);
        c.State.Should().NotBe(RegionEditState.DraggingRegion);
    }

    [Fact]
    public void PlainClick_ReplacesSelection_ButKeepsMultiSelectionWhenPressingSelectedBody()
    {
        var a = Rect(0.1, 0.1, 0.3, 0.3);
        var b = Rect(0.5, 0.5, 0.9, 0.9);
        var c = Create(a, b);
        c.Select(a.Id);
        c.Select(b.Id, additive: true);

        c.OnPointerPressed(P(200, 200));
        c.OnPointerMoved(P(250, 200));
        c.OnPointerReleased(P(250, 200));
        c.SelectedRegionIds.Should().HaveCount(2);
        b.Bounds.Left.Should().BeApproximately(0.55, 1e-9);

        c.Select(a.Id);
        c.OnPointerPressed(P(700, 700));
        c.OnPointerReleased(P(700, 700));
        c.SelectedRegionIds.Should().Equal(b.Id);
    }

    [Fact]
    public void Marquee_Replace_SelectsIntersectingRegions()
    {
        var a = Rect(0.1, 0.1, 0.3, 0.3);
        var b = Rect(0.5, 0.5, 0.9, 0.9);
        var c = Create(a, b);
        c.Select(b.Id);

        c.OnPointerPressed(P(50, 50));
        c.OnPointerMoved(P(250, 250));
        c.State.Should().Be(RegionEditState.MarqueeSelecting);
        c.MarqueeBounds.Should().NotBeNull();
        c.BuildRenderState().MarqueeBounds.Should().Be(c.MarqueeBounds);
        c.OnPointerReleased(P(250, 250));

        c.State.Should().NotBe(RegionEditState.MarqueeSelecting);
        c.MarqueeBounds.Should().BeNull();
        c.SelectedRegionIds.Should().Equal(a.Id);
    }

    [Fact]
    public void Marquee_Additive_KeepsExistingSelection()
    {
        var a = Rect(0.1, 0.1, 0.3, 0.3);
        var b = Rect(0.5, 0.5, 0.9, 0.9);
        var c = Create(a, b);
        c.Select(b.Id);

        Marquee(c, P(50, 50), P(250, 250), InputModifiers.Shift);

        c.SelectedRegionIds.Should().BeEquivalentTo([a.Id, b.Id]);
    }

    [Fact]
    public void Marquee_SkipsHiddenRegions_AndSelectsNothingWhenEmpty()
    {
        var a = Rect(0.1, 0.1, 0.3, 0.3);
        var b = Rect(0.2, 0.2, 0.4, 0.4);
        var c = Create(a, b);
        c.IsRegionVisible = r => r.Id != a.Id;

        Marquee(c, P(50, 50), P(500, 500));
        c.SelectedRegionIds.Should().Equal(b.Id);

        Marquee(c, P(900, 900), P(980, 980));
        c.SelectedRegionIds.Should().BeEmpty();
    }

    [Fact]
    public void ClickWithoutDrag_OnBackground_ClearsSelectionAndSelectsNothing()
    {
        var a = Rect(0.1, 0.1, 0.3, 0.3);
        var c = Create(a);
        c.Select(a.Id);

        c.OnPointerPressed(P(800, 800));
        c.SelectedRegionIds.Should().BeEmpty();
        c.OnPointerReleased(P(800, 800));

        c.SelectedRegionIds.Should().BeEmpty();
        c.State.Should().Be(RegionEditState.Idle);
    }

    [Fact]
    public void CancelActiveOperation_CancelsMarquee()
    {
        var a = Rect(0.1, 0.1, 0.3, 0.3);
        var c = Create(a);

        c.OnPointerPressed(P(50, 50));
        c.OnPointerMoved(P(250, 250));
        c.MarqueeBounds.Should().NotBeNull();
        c.State.Should().Be(RegionEditState.MarqueeSelecting);
        c.CancelActiveOperation();
        c.State.Should().Be(RegionEditState.Idle);
        c.OnPointerReleased(P(250, 250));

        c.MarqueeBounds.Should().BeNull();
        c.SelectedRegionIds.Should().BeEmpty();
    }

    [Fact]
    public void Marquee_DoesNotStartWhileDrawing()
    {
        var c = Create();
        c.EnableDrawing(RectangleRegion.RectangleTypeId);
        c.OnPointerPressed(P(50, 50));
        c.State.Should().Be(RegionEditState.DrawingNewRegion);
    }

    [Fact]
    public void GroupSelected_NeedsTwoRegions_AssignsOneGroupAndRaisesModified()
    {
        var a = Rect(0.1, 0.1, 0.3, 0.3);
        var b = Rect(0.5, 0.5, 0.9, 0.9);
        var c = Create(a, b);
        RegionsChangedEventArgs? args = null;
        c.RegionsChanged += (_, e) => args = e;

        c.Select(a.Id);
        c.GroupSelected().Should().BeFalse();
        args.Should().BeNull();

        c.SelectAll();
        c.GroupSelected().Should().BeTrue();
        a.GroupId.Should().NotBeNull().And.Be(b.GroupId);
        args!.Kind.Should().Be(RegionsChangeKind.Modified);
        args.RegionIds.Should().BeEquivalentTo([a.Id, b.Id]);
    }

    [Fact]
    public void SelectingAnyGroupMember_SelectsWholeGroup_AndMovesTogether()
    {
        var a = Rect(0.1, 0.1, 0.3, 0.3);
        var b = Rect(0.5, 0.5, 0.7, 0.7);
        var other = Rect(0.8, 0.1, 0.9, 0.2);
        var c = Create(a, b, other);
        c.SelectAll();
        c.Select(a.Id);
        c.Select(b.Id, additive: true);
        c.GroupSelected();
        c.ClearSelection();

        c.Select(a.Id);
        c.SelectedRegionIds.Should().BeEquivalentTo([a.Id, b.Id]);
        c.SelectedRegionId.Should().Be(a.Id);

        c.ClearSelection();
        c.OnPointerPressed(P(600, 600));
        c.OnPointerMoved(P(650, 600));
        c.OnPointerReleased(P(650, 600));
        a.Bounds.Left.Should().BeApproximately(0.15, 1e-9);
        b.Bounds.Left.Should().BeApproximately(0.55, 1e-9);
        other.Bounds.Left.Should().BeApproximately(0.8, 1e-9);
    }

    [Fact]
    public void Marquee_OnOneMember_SelectsWholeGroup_AndToggleTogglesAll()
    {
        var a = Rect(0.1, 0.1, 0.3, 0.3);
        var b = Rect(0.6, 0.6, 0.8, 0.8);
        var c = Create(a, b);
        c.SelectAll();
        c.GroupSelected();
        c.ClearSelection();

        Marquee(c, P(50, 50), P(250, 250));
        c.SelectedRegionIds.Should().BeEquivalentTo([a.Id, b.Id]);

        c.ToggleSelection(b.Id);
        c.SelectedRegionIds.Should().BeEmpty();
        c.ToggleSelection(a.Id);
        c.SelectedRegionIds.Should().BeEquivalentTo([a.Id, b.Id]);
    }

    [Fact]
    public void HiddenGroupMembers_AreNeverSelected()
    {
        var a = Rect(0.1, 0.1, 0.3, 0.3);
        var b = Rect(0.6, 0.6, 0.8, 0.8);
        var c = Create(a, b);
        c.SelectAll();
        c.GroupSelected();
        c.ClearSelection();
        c.IsRegionVisible = r => r.Id != b.Id;

        c.Select(a.Id);
        c.SelectedRegionIds.Should().Equal(a.Id);
        c.SelectAll();
        c.SelectedRegionIds.Should().Equal(a.Id);
    }

    [Fact]
    public void DeleteSelected_DeletesWholeGroups()
    {
        var a = Rect(0.1, 0.1, 0.3, 0.3);
        var b = Rect(0.5, 0.5, 0.7, 0.7);
        var other = Rect(0.8, 0.1, 0.9, 0.2);
        var c = Create(a, b, other);
        c.Select(a.Id);
        c.Select(b.Id, additive: true);
        c.GroupSelected();
        c.ClearSelection();
        c.Select(a.Id);

        c.DeleteSelected().Should().BeTrue();

        c.Regions.Should().Equal(other);
    }

    [Fact]
    public void UngroupSelected_ClearsWholeGroupAndRaisesModified()
    {
        var a = Rect(0.1, 0.1, 0.3, 0.3);
        var b = Rect(0.5, 0.5, 0.7, 0.7);
        var c = Create(a, b);
        c.SelectAll();
        c.GroupSelected();
        c.ClearSelection();
        c.Select(a.Id);
        RegionsChangedEventArgs? args = null;
        c.RegionsChanged += (_, e) => args = e;

        c.UngroupSelected().Should().BeTrue();

        a.GroupId.Should().BeNull();
        b.GroupId.Should().BeNull();
        args!.Kind.Should().Be(RegionsChangeKind.Modified);
        args.RegionIds.Should().BeEquivalentTo([a.Id, b.Id]);
        c.UngroupSelected().Should().BeFalse();

        c.Select(a.Id);
        c.SelectedRegionIds.Should().Equal(a.Id);
    }

    [Fact]
    public void SelectAll_SelectsVisibleOnly()
    {
        var a = Rect(0.1, 0.1, 0.3, 0.3);
        var b = Rect(0.5, 0.5, 0.7, 0.7);
        var c = Create(a, b);
        c.IsRegionVisible = r => r.Id == a.Id;

        c.SelectAll();

        c.SelectedRegionIds.Should().Equal(a.Id);
    }

    [Fact]
    public void RenderState_ShowsHandlesOnlyOnPrimaryWhenMultiSelected()
    {
        var a = Rect(0.1, 0.1, 0.3, 0.3);
        var b = Rect(0.5, 0.5, 0.7, 0.7);
        var c = Create(a, b);

        c.Select(a.Id);
        c.BuildRenderState().ShowsSelectionHandles(a.Id).Should().BeTrue();

        c.Select(b.Id, additive: true);
        var state = c.BuildRenderState();
        state.ShowsSelectionHandles(b.Id).Should().BeTrue();
        state.ShowsSelectionHandles(a.Id).Should().BeFalse();
    }

    [Fact]
    public void Groups_SurviveSerializationAndStillMoveTogether()
    {
        var a = Rect(0.1, 0.1, 0.3, 0.3);
        var b = new EllipseRegion(new NormalizedPoint(0.5, 0.5), new NormalizedPoint(0.7, 0.7), Style);
        var c = Create(a, b);
        c.SelectAll();
        c.GroupSelected();

        var registry = new RegionTypeRegistry().RegisterBuiltInTypes();
        var dtos = c.Regions.Select(r => registry.ToDto(r)).ToArray();
        var reloaded = Create(dtos.Select(registry.CreateRegion).ToArray());

        reloaded.Regions.Select(r => r.GroupId).Distinct().Should().ContainSingle().Which.Should().NotBeNull();
        reloaded.OnPointerPressed(P(200, 200));
        reloaded.OnPointerMoved(P(300, 200));
        reloaded.OnPointerReleased(P(300, 200));

        reloaded.Regions[0].Bounds.Left.Should().BeApproximately(0.2, 1e-9);
        reloaded.Regions[1].Bounds.Left.Should().BeApproximately(0.6, 1e-9);
    }
}
