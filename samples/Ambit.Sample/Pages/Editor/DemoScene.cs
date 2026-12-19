using System;
using Ambit.Sample.Extensibility;
using Ambit.Sample.Theme;

namespace Ambit.Sample.Pages.Editor;

/// <summary>
/// The scene the editor opens with. It puts every Ambit 2.0 feature on screen at once over the Schönbrunn photo:
/// zones with labels, a dashed active zone, a polygon, a tripwire with a custom decoration, a grouped pair, and a
/// callout (a text note whose arrow is attached to it and points at a ringed point).
/// </summary>
internal static class DemoScene
{
    private static readonly LabelStyle InkLabel = new()
    {
        TextColorHex = "#FFFFFF",
        BackgroundColorHex = Tokens.InkHex,
        FontSize = 12,
        Placement = LabelPlacement.TopLeft,
    };

    /// <summary>The style new shapes start with.</summary>
    public static RegionStyle DefaultDrawStyle { get; } = new()
    {
        StrokeColorHex = Tokens.BlueHex,
        StrokeThickness = 2.5,
        FillColorHex = Tokens.BlueHex,
        FillOpacity = 0.18,
        LabelStyle = InkLabel,
        PointRingColorHex = Tokens.AccentHex,
        ArrowHeadStyle = ArrowHeadStyle.Filled,
    };

    public static IEditableRegion[] Build()
    {
        // Layout over the panorama (normalised x, y): the palace sits mid-frame at y 0.65-0.73 with its forecourt
        // and the main gate above it, the parterre runs down from it, the woods fill the left, the fountains sit
        // left and right, and the city is up top. Labels are a fixed pixel size (one label is ~8% of the image
        // height when fitted), so each one gets its own patch: Palace above its left corner, the parterre label
        // inside its zone, the tripwire off to the east road and the callout (pointing at the entrance avenue,
        // above the Palace label) in the open city to the upper right.

        // Palace block: a plain labelled zone.
        var palace = new RectangleRegion(
            new NormalizedPoint(0.418, 0.652),
            new NormalizedPoint(0.540, 0.728),
            new RegionStyle
            {
                StrokeColorHex = Tokens.BlueHex,
                StrokeThickness = 2.5,
                FillColorHex = Tokens.BlueHex,
                FillOpacity = 0.2,
                LabelStyle = InkLabel,
            },
            label: "Palace");

        // The parterre: the "live" zone, dashed, with a yellow label on the other corner.
        var parterre = new RectangleRegion(
            new NormalizedPoint(0.425, 0.752),
            new NormalizedPoint(0.552, 0.975),
            new RegionStyle
            {
                StrokeColorHex = Tokens.GreenHex,
                StrokeThickness = 3,
                StrokeDashPattern = new[] { 8.0, 5.0 },
                FillColorHex = Tokens.GreenHex,
                FillOpacity = 0.16,
                LabelStyle = new LabelStyle
                {
                    TextColorHex = Tokens.InkHex,
                    BackgroundColorHex = Tokens.AccentHex,
                    FontSize = 12,
                    Placement = LabelPlacement.CenterInside,
                },
            },
            label: "Active zone · parterre");

        // The west woods as a free polygon.
        var woods = new PolygonRegion(
            new[]
            {
                new NormalizedPoint(0.020, 0.600),
                new NormalizedPoint(0.250, 0.545),
                new NormalizedPoint(0.395, 0.690),
                new NormalizedPoint(0.360, 0.975),
                new NormalizedPoint(0.030, 0.975),
            },
            new RegionStyle
            {
                StrokeColorHex = Tokens.RedHex,
                StrokeThickness = 2.5,
                FillColorHex = Tokens.RedHex,
                FillOpacity = 0.14,
                LabelStyle = InkLabel,
            },
            label: "West woods");

        // Tripwire across the road that leaves the palace eastwards, with the sample's own direction decoration
        // (not part of Ambit.Core).
        var tripStart = new NormalizedPoint(0.600, 0.655);
        var tripEnd = new NormalizedPoint(0.600, 0.745);
        var direction = new DirectionIndicatorDecoration(
            new NormalizedPoint(tripStart.X, (tripStart.Y + tripEnd.Y) / 2), directionSign: 1)
        {
            StrokeColorHex = Tokens.AccentHex,
            ArrowSize = 1.3f,
        };
        var tripwire = new LineRegion(
            tripStart,
            tripEnd,
            new RegionStyle
            {
                StrokeColorHex = Tokens.AccentHex,
                StrokeThickness = 4,
                LabelStyle = InkLabel,
            },
            decorations: new IDecoration[] { direction },
            label: "Tripwire");

        // Two fountains, one group: click either and both select and move together.
        var fountains = Guid.NewGuid();
        var fountainStyle = new RegionStyle
        {
            StrokeColorHex = Tokens.InkHex,
            StrokeThickness = 2.5,
            FillColorHex = Tokens.AccentHex,
            FillOpacity = 0.35,
            LabelStyle = InkLabel,
        };
        var fountainWest = new EllipseRegion(
            new NormalizedPoint(0.212, 0.795), new NormalizedPoint(0.280, 0.885), fountainStyle,
            label: "Fountain W", groupId: fountains);
        var fountainEast = new EllipseRegion(
            new NormalizedPoint(0.678, 0.795), new NormalizedPoint(0.746, 0.885), fountainStyle,
            label: "Fountain E", groupId: fountains);

        // The callout: note -> arrow (tail attached to the note) -> ringed point on the entrance avenue.
        var note = new TextRegion(
            new NormalizedPoint(0.640, 0.300),
            "Entrance",
            new RegionStyle
            {
                StrokeColorHex = Tokens.InkHex,
                LabelStyle = new LabelStyle { TextColorHex = Tokens.InkHex, BackgroundColorHex = Tokens.AccentHex },
            },
            fontSize: 0.05);

        var gate = new PointRegion(
            new NormalizedPoint(0.4805, 0.482),
            new RegionStyle
            {
                StrokeColorHex = Tokens.InkHex,
                FillColorHex = Tokens.RedHex,
                PointMarkerShape = PointMarkerShape.Dot,
                PointRadiusPixels = 7,
                PointRingColorHex = Tokens.AccentHex,
                PointRingThickness = 3,
            });

        var arrowStart = new NormalizedPoint(0.635, 0.335);
        // The target sits on the avenue above the forecourt, well clear of the Palace label below it.
        var arrowEnd = new NormalizedPoint(0.489, 0.468);
        var arrow = new ArrowRegion(
            arrowStart,
            new NormalizedPoint(0.540, 0.300),
            arrowEnd,
            new RegionStyle
            {
                StrokeColorHex = Tokens.InkHex,
                StrokeThickness = 3,
                ArrowHeadStyle = ArrowHeadStyle.Filled,
                ArrowHeadSizePixels = 16,
            },
            tailAttachedRegionId: note.Id);

        return new IEditableRegion[]
        {
            woods, palace, parterre, tripwire, fountainWest, fountainEast, gate, arrow, note,
        };
    }
}
