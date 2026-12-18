namespace Ambit;

/// <summary>
/// Represents immutable persisted region data.
/// </summary>
public interface IRegion
{
    /// <summary>
    /// Gets the unique region identifier.
    /// </summary>
    Guid Id { get; }

    /// <summary>
    /// Gets the open-ended type identifier for the region.
    /// </summary>
    string TypeId { get; }

    /// <summary>
    /// Gets the normalized region vertices.
    /// </summary>
    IReadOnlyList<NormalizedPoint> Vertices { get; }

    /// <summary>
    /// Gets the attached decorations.
    /// </summary>
    IReadOnlyList<IDecoration> Decorations { get; }

    /// <summary>
    /// Gets the persisted visual styling.
    /// </summary>
    RegionStyle Style { get; }

    /// <summary>
    /// Gets the optional user-facing label text.
    /// </summary>
    string? Label { get; }

    /// <summary>
    /// Gets the points of the path used to hit-test an open-path region (see <see cref="IsOpenPath"/>).
    /// Defaults to <see cref="Vertices"/>; curved shapes return a flattened sampling of the curve.
    /// </summary>
    IReadOnlyList<NormalizedPoint> PathPoints => Vertices;

    /// <summary>
    /// Gets a counter incremented on every in-place mutation (handle move, translation, vertex insertion, group change).
    /// Consumers use it for exact change detection without serializing the region.
    /// </summary>
    int Revision { get; }

    /// <summary>
    /// Gets the optional group identifier; regions sharing the same non-null value select and move together.
    /// </summary>
    Guid? GroupId { get; }

    /// <summary>
    /// Gets a value indicating whether the region is a thin open path (for example a line or polyline)
    /// that is hit-tested by distance to the path rather than by enclosed area.
    /// </summary>
    bool IsOpenPath { get; }

    /// <summary>
    /// Gets the normalized area used to prefer the smallest enclosing shape during hit-testing; zero for open paths.
    /// </summary>
    double Area { get; }
}
