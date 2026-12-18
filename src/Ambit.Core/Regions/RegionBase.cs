namespace Ambit;

/// <summary>
/// Provides the common state shared by editable regions: identity, style, label, decorations,
/// group membership and the mutation <see cref="Revision"/> counter. Derive from this class to
/// create a custom region and implement only the geometry members.
/// </summary>
public abstract class RegionBase : IEditableRegion
{
    private readonly IDecoration[] _decorations;
    private Guid? _groupId;
    private string? _label;

    /// <summary>
    /// Initializes a new instance of the <see cref="RegionBase"/> class.
    /// </summary>
    /// <param name="id">The optional region identifier; a new one is generated when <see langword="null"/>.</param>
    /// <param name="style">The persisted region style.</param>
    /// <param name="label">The optional region label.</param>
    /// <param name="decorations">The optional attached decorations.</param>
    /// <param name="groupId">The optional group identifier shared by regions that move together.</param>
    protected RegionBase(
        Guid? id,
        RegionStyle style,
        string? label,
        IEnumerable<IDecoration>? decorations,
        Guid? groupId)
    {
        ArgumentNullException.ThrowIfNull(style);

        Id = id ?? Guid.NewGuid();
        Style = style;
        _label = label;
        _decorations = decorations?.ToArray() ?? Array.Empty<IDecoration>();
        _groupId = groupId;
    }

    /// <inheritdoc />
    public Guid Id { get; }

    /// <inheritdoc />
    public RegionStyle Style { get; }

    /// <inheritdoc />
    public string? Label => _label;

    /// <inheritdoc />
    public virtual bool TrySetLabel(string? label)
    {
        if (_label == label) return true;
        _label = label;
        Touch();
        return true;
    }

    /// <inheritdoc />
    public IReadOnlyList<IDecoration> Decorations => _decorations;

    /// <inheritdoc />
    public int Revision { get; private set; }

    /// <inheritdoc />
    public Guid? GroupId
    {
        get => _groupId;
        set
        {
            if (_groupId == value) return;
            _groupId = value;
            Touch();
        }
    }

    /// <inheritdoc />
    public abstract string TypeId { get; }

    /// <inheritdoc />
    public abstract IReadOnlyList<NormalizedPoint> Vertices { get; }

    /// <inheritdoc />
    public virtual IReadOnlyList<NormalizedPoint> PathPoints => Vertices;

    /// <inheritdoc />
    public abstract NormalizedBounds Bounds { get; }

    /// <inheritdoc />
    public abstract double Area { get; }

    /// <inheritdoc />
    public virtual bool IsOpenPath => false;

    /// <inheritdoc />
    public abstract IReadOnlyList<RegionHandle> GetHandles();

    /// <inheritdoc />
    public abstract bool HitTestBody(NormalizedPoint point, double toleranceNormalized);

    /// <inheritdoc />
    public abstract void MoveHandle(int handleIndex, NormalizedPoint newPosition);

    /// <inheritdoc />
    public abstract void Translate(NormalizedVector delta);

    /// <summary>
    /// Increments <see cref="Revision"/>. Call after every in-place mutation of the region's geometry.
    /// </summary>
    protected void Touch() => Revision++;
}
