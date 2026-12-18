using FluentAssertions;
using Xunit;

namespace Ambit.Core.Tests;

public class VisibilityAndPointerKindTests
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
    public void HiddenRegion_IsNotHit()
    {
        var a = Rect(0.2, 0.2, 0.6, 0.6);
        var c = Create(a);
        c.HitTest(new ControlPoint(400, 400)).Kind.Should().Be(HitTestKind.Body);

        c.IsRegionVisible = r => r.Id != a.Id;

        c.HitTest(new ControlPoint(400, 400)).Kind.Should().Be(HitTestKind.Background);
        c.HitTest(new ControlPoint(200, 200)).Kind.Should().Be(HitTestKind.Background); // handle position
    }

    [Fact]
    public void HiddenRegion_CannotBeSelectedOrDragged()
    {
        var a = Rect(0.2, 0.2, 0.6, 0.6);
        var c = Create(a);
        c.IsRegionVisible = _ => false;

        c.Select(a.Id);
        c.ToggleSelection(a.Id);
        c.OnPointerPressed(new ControlPoint(400, 400));
        c.OnPointerMoved(new ControlPoint(500, 500));
        c.OnPointerReleased(new ControlPoint(500, 500));

        c.SelectedRegionIds.Should().BeEmpty();
        c.State.Should().Be(RegionEditState.Idle);
        a.Bounds.Left.Should().BeApproximately(0.2, 1e-9);
    }

    [Fact]
    public void HidingPrunesSelection_AndUnhidingRestoresHits()
    {
        var a = Rect(0.1, 0.1, 0.3, 0.3);
        var b = Rect(0.5, 0.5, 0.9, 0.9);
        var c = Create(a, b);
        c.Select(a.Id);
        c.Select(b.Id, additive: true);
        var raised = 0;
        c.RenderStateChanged += (_, _) => raised++;

        c.IsRegionVisible = r => r.Id != a.Id;

        c.SelectedRegionIds.Should().Equal(b.Id);
        raised.Should().BeGreaterThan(0);

        c.IsRegionVisible = null;
        c.HitTest(new ControlPoint(200, 200)).Region.Should().BeSameAs(a);
        c.Select(a.Id);
        c.SelectedRegionId.Should().Be(a.Id);
    }

    [Fact]
    public void InvalidateVisibility_PicksUpClosureStateAndRaisesRedraw()
    {
        var a = Rect(0.1, 0.1, 0.3, 0.3);
        var c = Create(a);
        var hide = false;
        c.IsRegionVisible = _ => !hide;
        c.Select(a.Id);
        var raised = 0;
        c.RenderStateChanged += (_, _) => raised++;

        hide = true;
        c.InvalidateVisibility();

        raised.Should().Be(1);
        c.SelectedRegionIds.Should().BeEmpty();
    }

    [Fact]
    public void Hiding_LeavesRegionsAndDtosUntouched()
    {
        var a = Rect(0.1, 0.1, 0.3, 0.3);
        var c = Create(a);
        c.IsRegionVisible = _ => false;

        c.Regions.Should().ContainSingle().Which.Should().BeSameAs(a);
        a.Revision.Should().Be(0);
    }

    [Fact]
    public void LastPointerKind_TracksEveryPointerEvent_AndFlowsToRenderState()
    {
        var c = Create(Rect(0.2, 0.2, 0.6, 0.6));
        c.LastPointerKind.Should().Be(PointerKind.Mouse);
        c.BuildRenderState().HandleScale.Should().Be(1.0);

        c.OnPointerMoved(new ControlPoint(10, 10), PointerKind.Touch);
        c.LastPointerKind.Should().Be(PointerKind.Touch);
        var state = c.BuildRenderState();
        state.LastPointerKind.Should().Be(PointerKind.Touch);
        state.HandleScale.Should().BeApproximately(22.0 / 12.0, 1e-9);

        c.OnPointerPressed(new ControlPoint(10, 10), PointerKind.Pen);
        c.LastPointerKind.Should().Be(PointerKind.Pen);
        c.OnPointerReleased(new ControlPoint(10, 10), PointerKind.Mouse);
        c.LastPointerKind.Should().Be(PointerKind.Mouse);
        c.OnPointerDoubleTapped(new ControlPoint(10, 10), PointerKind.Touch);
        c.LastPointerKind.Should().Be(PointerKind.Touch);
    }

    [Fact]
    public void HandleScale_IsCapped()
    {
        var c = Create();
        c.HandleGrabRadiusTouchPixels = 100;
        c.OnPointerMoved(new ControlPoint(1, 1), PointerKind.Touch);
        c.BuildRenderState().HandleScale.Should().Be(2.0);
    }
}
