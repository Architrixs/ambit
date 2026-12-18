namespace Ambit;

/// <summary>
/// Represents a single-position marker. The marker is drawn at a fixed screen size (see
/// <see cref="RegionStyle.PointRadiusPixels"/>), has no resize handles and moves by dragging its body.
/// </summary>
public sealed class PointRegion : RegionBase
{
    /// <summary>The built-in type identifier for point regions.</summary>
    public const string PointTypeId = "point";

    private NormalizedPoint _position;

    /// <summary>
    /// Initializes a new instance of the <see cref="PointRegion"/> class.
    /// </summary>
    /// <param name="position">The marked position.</param>
    /// <param name="style">The persisted region style.</param>
    /// <param name="id">The optional region identifier.</param>
    /// <param name="decorations">The optional attached decorations.</param>
    /// <param name="label">The optional region label.</param>
    /// <param name="groupId">The optional group identifier.</param>
    public PointRegion(
        NormalizedPoint position,
        RegionStyle style,
        Guid? id = null,
        IEnumerable<IDecoration>? decorations = null,
        string? label = null,
        Guid? groupId = null)
        : base(id, style, label, decorations, groupId)
    {
        _position = position;
    }

    /// <summary>Gets the marked position.</summary>
    public NormalizedPoint Position => _position;

    /// <inheritdoc />
    public override string TypeId => PointTypeId;

    /// <inheritdoc />
    public override IReadOnlyList<NormalizedPoint> Vertices => [_position];

    /// <inheritdoc />
    public override NormalizedBounds Bounds => new(_position.X, _position.Y, _position.X, _position.Y);

    /// <inheritdoc />
    public override double Area => 0d;

    /// <inheritdoc />
    public override IReadOnlyList<RegionHandle> GetHandles() => [];

    /// <inheritdoc />
    public override bool HitTestBody(NormalizedPoint point, double toleranceNormalized)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(toleranceNormalized);
        var dx = point.X - _position.X;
        var dy = point.Y - _position.Y;
        return dx * dx + dy * dy <= toleranceNormalized * toleranceNormalized;
    }

    /// <inheritdoc />
    /// <exception cref="ArgumentOutOfRangeException">Always; point regions have no handles.</exception>
    public override void MoveHandle(int handleIndex, NormalizedPoint newPosition) =>
        throw new ArgumentOutOfRangeException(nameof(handleIndex), "Point regions have no handles.");

    /// <inheritdoc />
    public override void Translate(NormalizedVector delta)
    {
        _position = new NormalizedPoint(
            Math.Clamp(_position.X + delta.Dx, 0d, 1d),
            Math.Clamp(_position.Y + delta.Dy, 0d, 1d));
        Touch();
    }
}
