using FluentAssertions;

namespace Ambit.Core.Tests;

/// <summary>
/// Minimal custom region built on <see cref="RegionBase"/>. Mirrors the snippet in docs/guide/extensibility.md and the README.
/// </summary>
public sealed class TriangleRegion : RegionBase
{
    public const string TriangleTypeId = "triangle";

    private NormalizedPoint[] _vertices;

    public TriangleRegion(
        IEnumerable<NormalizedPoint> vertices,
        RegionStyle style,
        Guid? id = null,
        IEnumerable<IDecoration>? decorations = null,
        string? label = null,
        Guid? groupId = null)
        : base(id, style, label, decorations, groupId)
    {
        _vertices = vertices.ToArray();
    }

    public override string TypeId => TriangleTypeId;
    public override IReadOnlyList<NormalizedPoint> Vertices => _vertices;
    public override NormalizedBounds Bounds => GeometryUtilities.GetBounds(_vertices);
    public override double Area => 0.5 * Math.Abs(
        (_vertices[1].X - _vertices[0].X) * (_vertices[2].Y - _vertices[0].Y) -
        (_vertices[2].X - _vertices[0].X) * (_vertices[1].Y - _vertices[0].Y));

    public override IReadOnlyList<RegionHandle> GetHandles() =>
        _vertices.Select((v, i) => new RegionHandle(i, v, "vertex")).ToArray();

    public override bool HitTestBody(NormalizedPoint point, double toleranceNormalized) =>
        GeometryUtilities.IsPointInPolygon(point, _vertices, toleranceNormalized);

    public override void MoveHandle(int handleIndex, NormalizedPoint newPosition)
    {
        _vertices[handleIndex] = newPosition;
        Touch();
    }

    public override void Translate(NormalizedVector delta)
    {
        _vertices = GeometryUtilities.TranslateAll(_vertices, delta).ToArray();
        Touch();
    }
}

public sealed class RegionBaseTests
{
    private static readonly RegionStyle Style = new() { StrokeColorHex = "#FF0000" };
    private static readonly NormalizedPoint[] Points = [new(0.1, 0.1), new(0.5, 0.1), new(0.3, 0.5)];

    private static TriangleRegion Create(Guid? id = null, Guid? groupId = null, IEnumerable<IDecoration>? decorations = null) =>
        new(Points, Style, id, decorations, "tri", groupId);

    [Fact]
    public void Constructor_StoresCommonState()
    {
        var id = Guid.NewGuid();
        var group = Guid.NewGuid();
        var region = Create(id, group);

        region.Id.Should().Be(id);
        region.Style.Should().BeSameAs(Style);
        region.Label.Should().Be("tri");
        region.GroupId.Should().Be(group);
        region.Decorations.Should().BeEmpty();
        region.Revision.Should().Be(0);
        region.IsOpenPath.Should().BeFalse();
    }

    [Fact]
    public void Constructor_GeneratesIdWhenNull_AndRejectsNullStyle()
    {
        Create().Id.Should().NotBe(Guid.Empty);
        var act = () => new TriangleRegion(Points, null!);
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Mutations_IncrementRevision()
    {
        var region = Create();
        region.MoveHandle(0, new NormalizedPoint(0.2, 0.2));
        region.Revision.Should().Be(1);
        region.Translate(new NormalizedVector(0.1, 0d));
        region.Revision.Should().Be(2);
    }

    [Fact]
    public void GroupId_TouchesOnlyWhenValueChanges()
    {
        var region = Create();
        var group = Guid.NewGuid();

        region.GroupId = group;
        region.Revision.Should().Be(1);
        region.GroupId = group;
        region.Revision.Should().Be(1);
        region.GroupId = null;
        region.Revision.Should().Be(2);
        region.GroupId = null;
        region.Revision.Should().Be(2);
    }

    [Fact]
    public void BuiltInRegions_DeriveFromRegionBase()
    {
        new RectangleRegion(Points[0], Points[1], Style).Should().BeAssignableTo<RegionBase>();
        new LineRegion(Points[0], Points[1], Style).Should().BeAssignableTo<RegionBase>();
        new PolygonRegion(Points, Style).Should().BeAssignableTo<RegionBase>();
    }
}
