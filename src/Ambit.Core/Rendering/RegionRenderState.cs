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
    /// Gets the pointing device used last, so touch and pen can get bigger handles.
    /// </summary>
    public PointerKind LastPointerKind { get; init; } = PointerKind.Mouse;

    /// <summary>
    /// Gets the factor applied to handle radii when drawing; 1 for mouse, larger for touch and pen.
    /// </summary>
    public double HandleScale { get; init; } = 1.0;

    /// <summary>
    /// Gets the rubber-band selection rectangle while one is being dragged, otherwise <see langword="null"/>.
    /// </summary>
    public NormalizedBounds? MarqueeBounds { get; init; }

    /// <summary>
    /// Determines whether a region should show its selection handles: the primary region when several are
    /// selected, or the one selected region otherwise.
    /// </summary>
    /// <param name="id">The region identifier.</param>
    /// <returns><see langword="true"/> if handles should be drawn.</returns>
    public bool ShowsSelectionHandles(Guid id) =>
        SelectedRegionIds is { Count: > 1 } ? id == SelectedRegionId : IsSelected(id);

    /// <summary>
    /// Determines whether a region is selected (primary or part of <see cref="SelectedRegionIds"/>).
    /// </summary>
    /// <param name="id">The region identifier.</param>
    /// <returns><see langword="true"/> if the region is selected.</returns>
    public bool IsSelected(Guid id) =>
        id == SelectedRegionId || (SelectedRegionIds is { } ids && ids.Contains(id));
}
