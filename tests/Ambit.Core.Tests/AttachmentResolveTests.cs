using FluentAssertions;
using Xunit;

namespace Ambit.Core.Tests;

// During a drag the controller only re-snaps the arrows the drag can affect. These tests check that this targeted
// resolve leaves nothing for a full resolve (RefreshAttachments) to do, after every pointer move.
public sealed class AttachmentResolveTests
{
    private static readonly RegionStyle Style = new() { StrokeColorHex = "#00AAFF" };

    private static List<IEditableRegion> BuildScene(Random rnd, Guid group)
    {
        var regions = new List<IEditableRegion>();
        var targets = new List<IEditableRegion>();
        for (var i = 0; i < 10; i++)
        {
            var x = 0.05 + (i % 5) * 0.18;
            var y = 0.1 + (i / 5) * 0.4;
            IEditableRegion target = i % 2 == 0
                ? new RectangleRegion(new NormalizedPoint(x, y), new NormalizedPoint(x + 0.1, y + 0.1), Style, groupId: i == 4 ? group : null)
                : new TextRegion(new NormalizedPoint(x, y), "note " + i, Style);
            regions.Add(target);
            targets.Add(target);
        }

        // Some targets get two arrows, some none; one arrow is grouped with its target's group partner.
        for (var i = 0; i < 12; i++)
        {
            var target = targets[rnd.Next(targets.Count)];
            var b = target.Bounds;
            var start = new NormalizedPoint(b.Right + 0.05, b.Bottom + 0.05);
            regions.Add(new ArrowRegion(start, new NormalizedPoint(start.X + 0.03, start.Y + 0.02), new NormalizedPoint(start.X + 0.06, start.Y + 0.06),
                Style, groupId: i == 0 ? group : null, tailAttachedRegionId: target.Id));
        }

        // An unattached arrow and a plain rectangle that nothing points at.
        regions.Add(new ArrowRegion(new NormalizedPoint(0.5, 0.95), new NormalizedPoint(0.55, 0.93), new NormalizedPoint(0.6, 0.95), Style));
        regions.Add(new RectangleRegion(new NormalizedPoint(0.8, 0.85), new NormalizedPoint(0.9, 0.95), Style));
        return regions;
    }

    private static (Guid Id, string State)[] Capture(RegionEditController c) =>
        c.Regions.Select(r => (r.Id, $"{r.Revision}|{(r as IAttachingRegion)?.TailAttachedRegionId}|{string.Join(";", r.Vertices)}")).ToArray();

    private static void AssertFullResolveIsNoOp(RegionEditController c)
    {
        var before = Capture(c);
        c.RefreshAttachments();
        Capture(c).Should().Equal(before, "the targeted resolve should already have snapped every affected arrow");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(42)]
    [InlineData(1234)]
    public void TargetedDragResolve_MatchesFullResolve_AfterRandomMoves(int seed)
    {
        var rnd = new Random(seed);
        var group = Guid.NewGuid();
        var c = new RegionEditController { CoordinateTransform = IdentityTransform.Default };
        c.SetRegions(BuildScene(rnd, group));
        var t = IdentityTransform.Default;
        var checkedMoves = 0;

        for (var gesture = 0; gesture < 60; gesture++)
        {
            var region = c.Regions[rnd.Next(c.Regions.Count)];
            ControlPoint press;
            if (rnd.Next(3) == 0)
            {
                // Handle drag: arrow tail/control/head, rectangle corner, or text wrap width.
                var handles = region.GetHandles();
                press = t.ToControlSpace(handles[rnd.Next(handles.Count)].Position);
                c.ClearSelection();
            }
            else
            {
                var b = region.Bounds;
                press = t.ToControlSpace(new NormalizedPoint((b.Left + b.Right) / 2, (b.Top + b.Bottom) / 2));
                c.Select(region.Id);
                // Sometimes drag a multi-selection.
                if (rnd.Next(3) == 0) c.Select(c.Regions[rnd.Next(c.Regions.Count)].Id, additive: true);
            }

            c.OnPointerPressed(press);
            var dragging = c.State is RegionEditState.DraggingRegion or RegionEditState.DraggingHandle;
            var at = press;
            for (var move = 0; move < 5; move++)
            {
                at = new ControlPoint(Math.Clamp(at.X + rnd.Next(-30, 31), 0, 1000), Math.Clamp(at.Y + rnd.Next(-30, 31), 0, 1000));
                c.OnPointerMoved(at);
                if (!dragging) continue;
                AssertFullResolveIsNoOp(c);
                checkedMoves++;
            }

            c.OnPointerReleased(at);
            AssertFullResolveIsNoOp(c);
        }

        checkedMoves.Should().BeGreaterThan(50);
    }

    [Fact]
    public void DraggingTarget_MovesEveryArrowAttachedToIt()
    {
        var target = new RectangleRegion(new NormalizedPoint(0.4, 0.4), new NormalizedPoint(0.5, 0.5), Style);
        var a = new ArrowRegion(new NormalizedPoint(0.6, 0.6), new NormalizedPoint(0.65, 0.62), new NormalizedPoint(0.7, 0.7), Style, tailAttachedRegionId: target.Id);
        var b = new ArrowRegion(new NormalizedPoint(0.3, 0.6), new NormalizedPoint(0.25, 0.62), new NormalizedPoint(0.2, 0.7), Style, tailAttachedRegionId: target.Id);
        var c = new RegionEditController { CoordinateTransform = IdentityTransform.Default };
        c.SetRegions([target, a, b]);
        var tailA = a.Vertices[0];
        var tailB = b.Vertices[0];

        c.OnPointerPressed(new ControlPoint(450, 450));
        c.OnPointerMoved(new ControlPoint(450, 350));

        a.Vertices[0].Should().NotBe(tailA);
        b.Vertices[0].Should().NotBe(tailB);
        AssertFullResolveIsNoOp(c);
        c.OnPointerReleased(new ControlPoint(450, 350));
    }

    [Fact]
    public void TargetsAddedOrRemoved_AreSeenByTheLookup()
    {
        var target = new RectangleRegion(new NormalizedPoint(0.4, 0.4), new NormalizedPoint(0.5, 0.5), Style);
        var arrow = new ArrowRegion(new NormalizedPoint(0.6, 0.6), new NormalizedPoint(0.65, 0.62), new NormalizedPoint(0.7, 0.7), Style, tailAttachedRegionId: target.Id);
        var c = new RegionEditController { CoordinateTransform = IdentityTransform.Default };
        c.SetRegions([arrow]);
        arrow.TailAttachedRegionId.Should().BeNull("the target is not in the list");

        c.SetRegions([target, arrow]);
        arrow.TailAttachedRegionId = target.Id;
        c.RefreshAttachments();
        arrow.TailAttachedRegionId.Should().Be(target.Id);

        c.Select(target.Id);
        c.DeleteSelected();
        arrow.TailAttachedRegionId = target.Id;
        c.RefreshAttachments();
        arrow.TailAttachedRegionId.Should().BeNull("the target was deleted");
    }
}
