using Ambit.Avalonia.Controls;
using FluentAssertions;

namespace Ambit.Avalonia.Tests;

public sealed class RegionSnapshotTests
{
    private static readonly RegionStyle Style = new() { StrokeColorHex = "#FF0000" };

    private static RectangleRegion Rect(Guid? id = null, IEnumerable<IDecoration>? decorations = null) =>
        new(new NormalizedPoint(0.1, 0.1), new NormalizedPoint(0.5, 0.5), Style, id, decorations);

    [Fact]
    public void EqualSnapshot_Matches()
    {
        var regions = new IRegion[] { Rect(), Rect() };
        RegionSnapshot.Capture(regions).Matches(regions).Should().BeTrue();
    }

    [Fact]
    public void Empty_MatchesEmptyList_AndNotNonEmpty()
    {
        RegionSnapshot.Empty.Matches([]).Should().BeTrue();
        RegionSnapshot.Empty.Matches([Rect()]).Should().BeFalse();
    }

    [Fact]
    public void InPlaceMutation_ChangesSnapshot()
    {
        var region = Rect();
        var regions = new IRegion[] { region };
        var snapshot = RegionSnapshot.Capture(regions);

        region.Translate(new NormalizedVector(0.1, 0));

        snapshot.Matches(regions).Should().BeFalse();
    }

    [Fact]
    public void ReplacingWithDifferentInstanceSameId_ChangesSnapshot()
    {
        var id = Guid.NewGuid();
        var snapshot = RegionSnapshot.Capture([Rect(id)]);

        snapshot.Matches([Rect(id)]).Should().BeFalse();
    }

    [Fact]
    public void DecorationAnchorChange_ChangesSnapshot()
    {
        var label = new LabelDecoration(new NormalizedPoint(0.2, 0.2), "x");
        var regions = new IRegion[] { Rect(decorations: [label]) };
        var snapshot = RegionSnapshot.Capture(regions);

        label.Anchor = new NormalizedPoint(0.3, 0.3);

        snapshot.Matches(regions).Should().BeFalse();
    }

    [Fact]
    public void GroupIdChange_ChangesSnapshot()
    {
        var region = Rect();
        var regions = new IRegion[] { region };
        var snapshot = RegionSnapshot.Capture(regions);

        region.GroupId = Guid.NewGuid();

        snapshot.Matches(regions).Should().BeFalse();
    }
}
