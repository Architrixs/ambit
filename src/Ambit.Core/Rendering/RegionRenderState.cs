namespace Ambit;

/// <summary>
/// Carries transient rendering state that is layered on top of persisted region data.
/// </summary>
public sealed class RegionRenderState
{
    /// <summary>
    /// Gets the identifier of the region currently under the pointer, if any.
    /// </summary>
    public Guid? HoveredRegionId { get; init; }

    /// <summary>
    /// Gets the identifier of the primary selected region, if any.
    /// </summary>
    public Guid? SelectedRegionId { get; init; }

    /// <summary>
    /// Gets all selected region identifiers, if any.
    /// </summary>
    public IReadOnlyList<Guid>? SelectedRegionIds { get; init; }

    /// <summary>
    /// Gets the selected cell set for grid rendering, if any.
    /// </summary>
    public IReadOnlySet<(int Row, int Col)>? SelectedCells { get; init; }

    /// <summary>
    /// Gets the handle index currently under the pointer, if any.
    /// </summary>
    public int? HoveredHandleIndex { get; init; }

    /// <summary>
    /// Gets the cell coordinates currently under the pointer in cell paint mode, if any.
    /// </summary>
    public (int Row, int Col)? HoveredCell { get; init; }

    /// <summary>
    /// Determines whether a region is selected (primary or part of <see cref="SelectedRegionIds"/>).
    /// </summary>
    /// <param name="id">The region identifier.</param>
    /// <returns><see langword="true"/> if the region is selected.</returns>
    public bool IsSelected(Guid id) =>
        id == SelectedRegionId || (SelectedRegionIds is { } ids && ids.Contains(id));
}
