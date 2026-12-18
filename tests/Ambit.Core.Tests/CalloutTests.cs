using FluentAssertions;

namespace Ambit.Core.Tests;

// The ggplot-style callout: a text note, a curved arrow leaving it, and a highlighted point at the head.
public sealed class CalloutTests
{
    private static readonly RegionStyle Style = RegionStyle.Default;

    private static (RegionEditController Controller, TextRegion Text, ArrowRegion Arrow, PointRegion Point) Build()
    {
        var text = new TextRegion(new NormalizedPoint(0.60, 0.20), "subaru", Style);
        var point = new PointRegion(
            new NormalizedPoint(0.25, 0.55),
            Style.With(pointRingColorHex: "#F59E0B"));
        var arrow = new ArrowRegion(
            new NormalizedPoint(0.58, 0.22),
            new NormalizedPoint(0.35, 0.25),
            point.Vertices[0],
            Style,
            tailAttachedRegionId: text.Id);

        var controller = new RegionEditController { ContentAspectRatio = 16d / 9d };
        controller.SetRegions(new IEditableRegion[] { text, arrow, point });
        return (controller, text, arrow, point);
    }

    [Fact]
    public void Arrow_TailSitsOnTheNoteEdge_WithTheHeadLeftOnThePoint()
    {
        var (_, text, arrow, point) = Build();

        arrow.Vertices[2].Should().Be(point.Vertices[0]);
        var bounds = text.Bounds;
        // The tail was snapped to just outside the note, not left at the hand-typed start.
        var tail = arrow.Vertices[0];
        var outside = tail.X < bounds.Left || tail.X > bounds.Right || tail.Y < bounds.Top || tail.Y > bounds.Bottom;
        outside.Should().BeTrue();
    }

    [Fact]
    public void EditingTheText_MakesTheNoteWiderAndTheTailFollows()
    {
        var (controller, text, arrow, _) = Build();
        var before = arrow.Vertices[0];
        var widthBefore = text.Bounds.Right - text.Bounds.Left;

        controller.CommitText(text.Id, "subaru outback legacy").Should().BeTrue();

        (text.Bounds.Right - text.Bounds.Left).Should().BeGreaterThan(widthBefore);
        arrow.Vertices[0].Should().NotBe(before);
        arrow.TailAttachedRegionId.Should().Be(text.Id);
    }

    [Fact]
    public void DeletingTheNote_LeavesTheArrowWhereItWasAndDetached()
    {
        var (controller, text, arrow, _) = Build();
        var tail = arrow.Vertices[0];

        controller.Select(text.Id);
        controller.DeleteSelected().Should().BeTrue();

        controller.Regions.Should().Contain(arrow);
        arrow.TailAttachedRegionId.Should().BeNull();
        arrow.Vertices[0].Should().Be(tail);
    }

    [Fact]
    public void WholeCallout_RoundTripsThroughJson_AndKeepsTheAttachment()
    {
        var (controller, text, arrow, _) = Build();
        var registry = new RegionTypeRegistry().RegisterBuiltInTypes();

        var json = System.Text.Json.JsonSerializer.Serialize(controller.Regions.Select(registry.ToDto).ToList());
        var loaded = System.Text.Json.JsonSerializer.Deserialize<List<RegionDto>>(json)!
            .Select(registry.CreateRegion).ToList();

        loaded.Should().HaveCount(3);
        loaded.OfType<TextRegion>().Single().Text.Should().Be("subaru");
        loaded.OfType<ArrowRegion>().Single().TailAttachedRegionId.Should().Be(text.Id);
        loaded.OfType<PointRegion>().Single().Style.PointRingColorHex.Should().Be("#F59E0B");
        loaded.OfType<ArrowRegion>().Single().Vertices.Should().BeEquivalentTo(arrow.Vertices);
    }
}
