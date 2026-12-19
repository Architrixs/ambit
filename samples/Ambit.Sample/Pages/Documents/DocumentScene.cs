using System;
using System.Collections.Generic;
using Ambit.Sample.Theme;

namespace Ambit.Sample.Pages.Documents;

/// <summary>
/// The document tools (each is a built-in shape type plus a style) and the markup the bundled sample PDF opens
/// with. Coordinates are normalised page positions, read off Assets/sample.pdf.
/// </summary>
internal static class DocumentScene
{
    /// <summary>Note text as a fraction of the page height: about 11 pt on A4.</summary>
    public const double NoteFontSize = 0.016;

    private const string RedactHex = "#000000";

    public static RegionStyle Highlight { get; } = new()
    {
        // A fully transparent stroke: a 0 px stroke would still draw a hairline.
        StrokeColorHex = "#00FFD93D",
        StrokeThickness = 1,
        FillColorHex = Tokens.AccentHex,
        FillOpacity = 0.75,
        // Multiplied like a real highlighter: the text under it stays black, only the paper turns yellow.
        BlendMode = RegionBlendMode.Multiply,
    };

    public static RegionStyle Redact { get; } = new()
    {
        StrokeColorHex = RedactHex,
        StrokeThickness = 1,
        FillColorHex = RedactHex,
        FillOpacity = 1,
    };

    public static RegionStyle Note { get; } = new()
    {
        StrokeColorHex = Tokens.InkHex,
        StrokeThickness = 2,
        LabelStyle = new LabelStyle { TextColorHex = Tokens.InkHex, BackgroundColorHex = Tokens.AccentHex },
    };

    public static RegionStyle Arrow { get; } = new()
    {
        StrokeColorHex = Tokens.RedHex,
        StrokeThickness = 3,
        ArrowHeadStyle = ArrowHeadStyle.Filled,
        ArrowHeadSizePixels = 14,
    };

    public static RegionStyle Box { get; } = new()
    {
        StrokeColorHex = Tokens.RedHex,
        StrokeThickness = 2.5,
    };

    public static RegionStyle Pen { get; } = new()
    {
        StrokeColorHex = Tokens.BlueHex,
        StrokeThickness = 3,
    };

    public static RegionStyle Ring { get; } = new()
    {
        StrokeColorHex = Tokens.RedHex,
        StrokeThickness = 3,
        PointMarkerShape = PointMarkerShape.Ring,
        PointRadiusPixels = 13,
    };

    /// <summary>The pre-made markup for one page of the bundled sample.</summary>
    public static List<IEditableRegion> SamplePage(int pageIndex) => pageIndex switch
    {
        0 => new List<IEditableRegion>
        {
            // The handover recommendation and the floor box shortfall.
            Rect(0.075, 0.451, 0.862, 0.469, Highlight),
            Rect(0.075, 0.469, 0.540, 0.487, Highlight),
            Rect(0.075, 0.770, 0.925, 0.801, Highlight),
            // A phone extension that should not leave the site.
            Rect(0.296, 0.859, 0.608, 0.881, Redact),
        },
        1 => FloorPlan(),
        2 => new List<IEditableRegion>
        {
            // The two blocking snags, and a pen underline under the rule they break.
            Rect(0.075, 0.174, 0.925, 0.207, Highlight),
            Rect(0.075, 0.208, 0.925, 0.241, Highlight),
            new PolylineRegion(new[]
            {
                new NormalizedPoint(0.330, 0.121), new NormalizedPoint(0.400, 0.118),
                new NormalizedPoint(0.480, 0.122), new NormalizedPoint(0.560, 0.118),
                new NormalizedPoint(0.622, 0.121),
            }, Pen),
        },
        _ => new List<IEditableRegion>(),
    };

    private static List<IEditableRegion> FloorPlan()
    {
        // The callout: a note, an arrow whose tail is attached to it, and a ring on snag 1 in the open plan.
        var note = new TextRegion(new NormalizedPoint(0.420, 0.175), "Snag 1 · two floor boxes missing", Note,
            fontSize: NoteFontSize);
        var ring = new PointRegion(new NormalizedPoint(0.640, 0.430), Ring);
        var arrow = new ArrowRegion(
            new NormalizedPoint(0.560, 0.200),
            new NormalizedPoint(0.660, 0.260),
            new NormalizedPoint(0.642, 0.405),
            Arrow,
            tailAttachedRegionId: note.Id);

        return new List<IEditableRegion>
        {
            // The kitchen, where the blocking leak is.
            Rect(0.700, 0.256, 0.900, 0.397, Box),
            ring,
            arrow,
            note,
        };
    }

    private static RectangleRegion Rect(double left, double top, double right, double bottom, RegionStyle style) =>
        new(new NormalizedPoint(left, top), new NormalizedPoint(right, bottom), style);
}

/// <summary>Places a note with a font sized for a page rather than a photo (the built-in default is larger).</summary>
internal sealed class DocumentNoteTool : IDrawingTool
{
    public string TypeId => TextRegion.TextTypeId;

    public DrawingGesture Gesture => DrawingGesture.SingleClick;

    public int MinVertices => 1;

    public IEditableRegion? CreateDraft(Guid id, IReadOnlyList<NormalizedPoint> points, RegionStyle style) =>
        points.Count == 0 ? null : new TextRegion(points[0], "Note", style, fontSize: DocumentScene.NoteFontSize, id: id);
}
