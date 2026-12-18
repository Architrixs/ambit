namespace Ambit;

/// <summary>
/// Drawing tool for <see cref="ArrowRegion"/>: drag from the tail to the head. The curve starts with a gentle bend.
/// When the drag starts inside another region, <see cref="RegionEditController"/> attaches the tail to it.
/// </summary>
public sealed class ArrowDrawingTool : IDrawingTool
{
    /// <inheritdoc />
    public string TypeId => ArrowRegion.ArrowTypeId;

    /// <inheritdoc />
    public DrawingGesture Gesture => DrawingGesture.DragBox;

    /// <inheritdoc />
    public int MinVertices => 2;

    /// <inheritdoc />
    public IEditableRegion? CreateDraft(Guid id, IReadOnlyList<NormalizedPoint> points, RegionStyle style)
    {
        if (points.Count == 0) return null;
        var a = points[0];
        var b = points[^1];
        return new ArrowRegion(a, ArrowRegion.CreateDefaultControl(a, b), b, style, id);
    }
}
