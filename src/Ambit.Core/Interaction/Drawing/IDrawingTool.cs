namespace Ambit;

/// <summary>
/// Describes how a shape is created with the pointer.
/// </summary>
public enum DrawingGesture
{
    /// <summary>Press at one corner, drag, release at the opposite corner (rectangle, ellipse, line).</summary>
    DragBox,

    /// <summary>Click to add each vertex; double-tap or <see cref="RegionEditController.CommitDrawing"/> finishes (polygon, polyline).</summary>
    ClickVertices,

    /// <summary>A single press commits the shape immediately (for example a point marker).</summary>
    SingleClick,
}

/// <summary>
/// Creates the live draft and final region for one region type while the user draws.
/// Register custom tools via <see cref="DrawingToolRegistry.Register"/>.
/// </summary>
public interface IDrawingTool
{
    /// <summary>
    /// Gets the region type identifier this tool draws; matched against <see cref="RegionEditController.ActiveDrawTypeId"/>.
    /// </summary>
    string TypeId { get; }

    /// <summary>
    /// Gets how the shape is drawn.
    /// </summary>
    DrawingGesture Gesture { get; }

    /// <summary>
    /// Gets the minimum number of vertices required to commit a <see cref="DrawingGesture.ClickVertices"/> shape.
    /// The controller pads live drafts up to this count so previews are always valid.
    /// </summary>
    int MinVertices { get; }

    /// <summary>
    /// Builds a region from the current gesture points. Called for every pointer move (live preview) and once more on commit.
    /// </summary>
    /// <param name="id">The stable identifier shared by all drafts of this drawing.</param>
    /// <param name="points">
    /// For <see cref="DrawingGesture.DragBox"/> the anchor and the live cursor; for <see cref="DrawingGesture.ClickVertices"/>
    /// the committed vertices followed by the live cursor (at least <see cref="MinVertices"/> entries);
    /// for <see cref="DrawingGesture.SingleClick"/> the clicked point.
    /// </param>
    /// <param name="style">The style captured when drawing started.</param>
    /// <returns>The region, or <see langword="null"/> if one cannot be built from these points.</returns>
    IEditableRegion? CreateDraft(Guid id, IReadOnlyList<NormalizedPoint> points, RegionStyle style);
}
