namespace Ambit;

/// <summary>
/// Drawing tool for <see cref="PointRegion"/>; a single click places the marker.
/// </summary>
public sealed class PointDrawingTool : IDrawingTool
{
    /// <inheritdoc />
    public string TypeId => PointRegion.PointTypeId;

    /// <inheritdoc />
    public DrawingGesture Gesture => DrawingGesture.SingleClick;

    /// <inheritdoc />
    public int MinVertices => 1;

    /// <inheritdoc />
    public IEditableRegion? CreateDraft(Guid id, IReadOnlyList<NormalizedPoint> points, RegionStyle style) =>
        points.Count == 0 ? null : new PointRegion(points[0], style, id);
}
