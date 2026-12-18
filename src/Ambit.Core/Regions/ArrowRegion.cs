namespace Ambit;

/// <summary>
/// Represents a curved arrow: a quadratic Bezier from a tail (<see cref="Start"/>) to a head (<see cref="End"/>)
/// bent towards <see cref="Control"/>. The head sits on the end only. The tail can be attached to another
/// region (see <see cref="TailAttachedRegionId"/>) so it follows that region around.
/// </summary>
public sealed class ArrowRegion : RegionBase, IAttachingRegion
{
    /// <summary>The built-in type identifier for arrow regions.</summary>
    public const string ArrowTypeId = "arrow";

    /// <summary>The default value of <see cref="TailGap"/>.</summary>
    public const double DefaultTailGap = 0.01;

    /// <summary>The number of segments the curve is flattened into for hit-testing and bounds.</summary>
    public const int FlattenSegments = 24;

    private const string VertexHandleKind = "vertex";
    private const double SnapEpsilon = 1e-12;

    private NormalizedPoint[] _vertices;
    private NormalizedPoint[]? _pathPoints;
    private RegionHandle[]? _cachedHandles;
    private Guid? _tailAttachedRegionId;

    /// <summary>
    /// Initializes a new instance of the <see cref="ArrowRegion"/> class.
    /// </summary>
    /// <param name="start">The tail.</param>
    /// <param name="control">The curve control point; the curve bends towards it.</param>
    /// <param name="end">The head.</param>
    /// <param name="style">The persisted region style.</param>
    /// <param name="id">The optional region identifier.</param>
    /// <param name="decorations">The optional attached decorations.</param>
    /// <param name="label">The optional region label.</param>
    /// <param name="groupId">The optional group identifier.</param>
    /// <param name="tailAttachedRegionId">The optional region the tail is attached to.</param>
    /// <param name="tailGap">The normalized gap between the tail and the attached region's bounds.</param>
    public ArrowRegion(
        NormalizedPoint start,
        NormalizedPoint control,
        NormalizedPoint end,
        RegionStyle style,
        Guid? id = null,
        IEnumerable<IDecoration>? decorations = null,
        string? label = null,
        Guid? groupId = null,
        Guid? tailAttachedRegionId = null,
        double tailGap = DefaultTailGap)
        : base(id, style, label, decorations, groupId)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(tailGap);
        _vertices = [start, control, end];
        _tailAttachedRegionId = tailAttachedRegionId;
        TailGap = tailGap;
    }

    /// <summary>Gets the tail.</summary>
    public NormalizedPoint Start => _vertices[0];

    /// <summary>Gets the curve control point.</summary>
    public NormalizedPoint Control => _vertices[1];

    /// <summary>Gets the head.</summary>
    public NormalizedPoint End => _vertices[2];

    /// <inheritdoc />
    public override string TypeId => ArrowTypeId;

    /// <inheritdoc />
    public override IReadOnlyList<NormalizedPoint> Vertices => _vertices;

    /// <inheritdoc />
    public override bool IsOpenPath => true;

    /// <inheritdoc />
    public override double Area => 0d;

    /// <summary>
    /// Gets the curve flattened into <see cref="FlattenSegments"/> segments (so <c>FlattenSegments + 1</c> points).
    /// </summary>
    public override IReadOnlyList<NormalizedPoint> PathPoints => _pathPoints ??= Flatten(_vertices[0], _vertices[1], _vertices[2]);

    /// <inheritdoc />
    public override NormalizedBounds Bounds => GeometryUtilities.GetBounds(PathPoints);

    /// <inheritdoc />
    public Guid? TailAttachedRegionId
    {
        get => _tailAttachedRegionId;
        set
        {
            if (_tailAttachedRegionId == value) return;
            _tailAttachedRegionId = value;
            Touch();
        }
    }

    /// <inheritdoc />
    public double TailGap { get; }

    /// <summary>
    /// Computes a control point that gives a click-drag from <paramref name="start"/> to <paramref name="end"/>
    /// a visible bend: the chord midpoint pushed sideways by <paramref name="bend"/> times the chord length.
    /// </summary>
    /// <param name="start">The tail.</param>
    /// <param name="end">The head.</param>
    /// <param name="bend">The sideways offset as a fraction of the chord length.</param>
    /// <returns>The control point; the chord midpoint when the chord has no length.</returns>
    public static NormalizedPoint CreateDefaultControl(NormalizedPoint start, NormalizedPoint end, double bend = 0.2)
    {
        var dx = end.X - start.X;
        var dy = end.Y - start.Y;
        return new NormalizedPoint(
            (start.X + end.X) / 2d - dy * bend,
            (start.Y + end.Y) / 2d + dx * bend);
    }

    /// <inheritdoc />
    public override IReadOnlyList<RegionHandle> GetHandles() => _cachedHandles ??=
    [
        new RegionHandle(0, _vertices[0], VertexHandleKind),
        new RegionHandle(1, _vertices[1], VertexHandleKind),
        new RegionHandle(2, _vertices[2], VertexHandleKind),
    ];

    /// <inheritdoc />
    public override bool HitTestBody(NormalizedPoint point, double toleranceNormalized) =>
        GeometryUtilities.IsPointNearPolyline(point, PathPoints, toleranceNormalized, closed: false);

    /// <inheritdoc />
    public override void MoveHandle(int handleIndex, NormalizedPoint newPosition)
    {
        if (handleIndex is < 0 or > 2)
        {
            throw new ArgumentOutOfRangeException(nameof(handleIndex));
        }

        _vertices[handleIndex] = newPosition;
        Invalidate();
    }

    /// <inheritdoc />
    public override void Translate(NormalizedVector delta)
    {
        var adjusted = GeometryUtilities.ConstrainTranslationToUnitBounds(_vertices, delta);
        _vertices = GeometryUtilities.TranslateAll(_vertices, adjusted).ToArray();
        foreach (var dec in Decorations)
        {
            if (dec is IAnchorableDecoration anchorable)
            {
                anchorable.Anchor = GeometryUtilities.Translate(anchorable.Anchor, adjusted);
            }
        }

        Invalidate();
    }

    /// <inheritdoc />
    /// <remarks>
    /// The tail lands where the ray from the centre of <paramref name="target"/> towards <see cref="Control"/> leaves
    /// the bounds rectangle, then moves <see cref="TailGap"/> further out along the same ray. When the control point
    /// sits inside the target the head is used as the direction instead.
    /// </remarks>
    public bool SnapTailTo(NormalizedBounds target)
    {
        var cx = (target.Left + target.Right) / 2d;
        var cy = (target.Top + target.Bottom) / 2d;
        var aim = Contains(target, _vertices[1]) ? _vertices[2] : _vertices[1];
        var dx = aim.X - cx;
        var dy = aim.Y - cy;
        var length = Math.Sqrt(dx * dx + dy * dy);
        if (length < SnapEpsilon) return false;

        dx /= length;
        dy /= length;
        var halfW = target.Width / 2d;
        var halfH = target.Height / 2d;
        var t = Math.Min(
            Math.Abs(dx) > SnapEpsilon ? halfW / Math.Abs(dx) : double.PositiveInfinity,
            Math.Abs(dy) > SnapEpsilon ? halfH / Math.Abs(dy) : double.PositiveInfinity);
        t += TailGap;

        var snapped = new NormalizedPoint(cx + dx * t, cy + dy * t);
        var old = _vertices[0];
        if (Math.Abs(snapped.X - old.X) < SnapEpsilon && Math.Abs(snapped.Y - old.Y) < SnapEpsilon) return false;

        _vertices[0] = snapped;
        Invalidate();
        return true;
    }

    private static bool Contains(NormalizedBounds b, NormalizedPoint p) =>
        p.X >= b.Left && p.X <= b.Right && p.Y >= b.Top && p.Y <= b.Bottom;

    private static NormalizedPoint[] Flatten(NormalizedPoint a, NormalizedPoint c, NormalizedPoint b)
    {
        var points = new NormalizedPoint[FlattenSegments + 1];
        for (var i = 0; i <= FlattenSegments; i++)
        {
            var t = (double)i / FlattenSegments;
            var u = 1d - t;
            points[i] = new NormalizedPoint(
                u * u * a.X + 2d * u * t * c.X + t * t * b.X,
                u * u * a.Y + 2d * u * t * c.Y + t * t * b.Y);
        }

        return points;
    }

    private void Invalidate()
    {
        _pathPoints = null;
        _cachedHandles = null;
        Touch();
    }
}
