namespace Ambit;

/// <summary>
/// Drawing tool for <see cref="TextRegion"/>; a single click places a note with default text, and the controller
/// then raises <see cref="RegionEditController.TextEditRequested"/> so the user can type.
/// </summary>
public sealed class TextDrawingTool : IDrawingTool
{
    /// <summary>The text a new note starts with.</summary>
    public const string DefaultText = "Text";

    /// <inheritdoc />
    public string TypeId => TextRegion.TextTypeId;

    /// <inheritdoc />
    public DrawingGesture Gesture => DrawingGesture.SingleClick;

    /// <inheritdoc />
    public int MinVertices => 1;

    /// <inheritdoc />
    public IEditableRegion? CreateDraft(Guid id, IReadOnlyList<NormalizedPoint> points, RegionStyle style) =>
        points.Count == 0 ? null : new TextRegion(points[0], DefaultText, style, id: id);
}
