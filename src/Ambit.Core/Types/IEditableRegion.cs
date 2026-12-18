namespace Ambit;

/// <summary>
/// Represents a region that supports hit-testing, handle editing, and translation.
/// </summary>
public interface IEditableRegion : IRegion, IHitTestable, IHandleProvider
{
    /// <summary>
    /// Gets the axis-aligned bounding box of the region.
    /// </summary>
    NormalizedBounds Bounds { get; }

    /// <summary>
    /// Gets or sets the optional group identifier. Setting a different value increments <see cref="IRegion.Revision"/>.
    /// </summary>
    new Guid? GroupId { get; set; }

    /// <summary>
    /// Attempts to replace the region label (used by in-place text editing).
    /// </summary>
    /// <param name="label">The new label text, or <see langword="null"/> to clear it.</param>
    /// <returns><see langword="true"/> when the label was applied; regions that don't support it return <see langword="false"/>.</returns>
    bool TrySetLabel(string? label) => false;

    /// <summary>
    /// Translates the region by the specified normalized delta.
    /// </summary>
    /// <param name="delta">The translation delta.</param>
    void Translate(NormalizedVector delta);
}
