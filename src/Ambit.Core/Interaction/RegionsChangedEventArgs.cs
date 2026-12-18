namespace Ambit;

/// <summary>
/// Describes how the region collection was mutated.
/// </summary>
public enum RegionsChangeKind
{
    /// <summary>One or more regions were added.</summary>
    Added,

    /// <summary>One or more regions were removed.</summary>
    Removed,

    /// <summary>One or more existing regions were modified (moved, reshaped, or a decoration toggled).</summary>
    Modified,

    /// <summary>The whole collection was replaced.</summary>
    Reset,
}

/// <summary>
/// Event data for <see cref="RegionEditController.RegionsChanged"/>.
/// </summary>
public sealed class RegionsChangedEventArgs : EventArgs
{
    /// <summary>
    /// Initializes a new instance of the <see cref="RegionsChangedEventArgs"/> class.
    /// </summary>
    /// <param name="kind">The kind of change.</param>
    /// <param name="regionIds">The identifiers of the affected regions.</param>
    public RegionsChangedEventArgs(RegionsChangeKind kind, IReadOnlyList<Guid> regionIds)
    {
        ArgumentNullException.ThrowIfNull(regionIds);
        Kind = kind;
        RegionIds = regionIds;
    }

    /// <summary>
    /// Gets the kind of change.
    /// </summary>
    public RegionsChangeKind Kind { get; }

    /// <summary>
    /// Gets the identifiers of the affected regions (empty for <see cref="RegionsChangeKind.Reset"/>).
    /// </summary>
    public IReadOnlyList<Guid> RegionIds { get; }
}
