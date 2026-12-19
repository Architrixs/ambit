namespace Ambit;

/// <summary>
/// Defines the persisted styling for a region instance.
/// </summary>
public sealed class RegionStyle
{
    /// <summary>
    /// Gets the library default style (sky-blue stroke with translucent fill).
    /// </summary>
    public static RegionStyle Default { get; } = new()
    {
        StrokeColorHex = "#38BDF8",
        StrokeThickness = 2.0d,
        FillColorHex = "#0EA5E9",
        FillOpacity = 0.25d,
    };

    /// <summary>
    /// Gets or initializes the stroke color in hex format.
    /// </summary>
    public required string StrokeColorHex { get; init; }

    /// <summary>
    /// Gets or initializes the stroke thickness in control pixels.
    /// </summary>
    public double StrokeThickness { get; init; } = 2.0;

    /// <summary>
    /// Gets or initializes the optional stroke dash pattern.
    /// </summary>
    public double[]? StrokeDashPattern { get; init; }

    /// <summary>
    /// Gets or initializes the optional fill color in hex format.
    /// </summary>
    public string? FillColorHex { get; init; }

    /// <summary>
    /// Gets or initializes the fill opacity.
    /// </summary>
    public double FillOpacity { get; init; } = 0.25;

    /// <summary>
    /// Gets or initializes the default handle style for interactive editing.
    /// </summary>
    public HandleStyle DefaultHandleStyle { get; init; } = HandleStyle.Default;

    /// <summary>
    /// Gets or initializes the optional label style.
    /// </summary>
    public LabelStyle? LabelStyle { get; init; }

    /// <summary>
    /// Gets or initializes the marker shape used by <see cref="PointRegion"/>.
    /// </summary>
    public PointMarkerShape PointMarkerShape { get; init; } = PointMarkerShape.Dot;

    /// <summary>
    /// Gets or initializes the marker radius in control pixels used by <see cref="PointRegion"/>; it does not scale with zoom.
    /// </summary>
    public double PointRadiusPixels { get; init; } = 5.0;

    /// <summary>
    /// Gets or initializes the optional outer highlight ring color (hex) drawn around a point marker.
    /// </summary>
    public string? PointRingColorHex { get; init; }

    /// <summary>
    /// Gets or initializes the thickness of the point marker's outer ring in control pixels.
    /// </summary>
    public double PointRingThickness { get; init; } = 2.0;

    /// <summary>
    /// Gets or initializes how the head of an <see cref="ArrowRegion"/> is drawn.
    /// </summary>
    public ArrowHeadStyle ArrowHeadStyle { get; init; } = ArrowHeadStyle.Open;

    /// <summary>
    /// Gets or initializes how the shape mixes with what is drawn under it. <see cref="RegionBlendMode.Multiply"/>
    /// works like a highlighter: dark text under a yellow fill stays dark. Labels are always drawn normally.
    /// </summary>
    public RegionBlendMode BlendMode { get; init; } = RegionBlendMode.Normal;

    /// <summary>
    /// Gets or initializes the length of each arrowhead stroke in control pixels; it does not scale with zoom.
    /// </summary>
    public double ArrowHeadSizePixels { get; init; } = 12.0;

    /// <summary>
    /// Gets or initializes the angle between the arrow shaft and each arrowhead stroke, in degrees.
    /// </summary>
    public double ArrowHeadAngleDegrees { get; init; } = 28.0;

    /// <summary>
    /// Creates a copy of this style with the specified overrides.
    /// Eliminates verbose manual cloning seen in host code (e.g. CloneWithStyle).
    /// </summary>
    public RegionStyle With(
        string? strokeColorHex = null,
        double? strokeThickness = null,
        double[]? strokeDashPattern = null,
        bool clearStrokeDashPattern = false,
        string? fillColorHex = null,
        bool clearFillColorHex = false,
        double? fillOpacity = null,
        HandleStyle? defaultHandleStyle = null,
        LabelStyle? labelStyle = null,
        bool clearLabelStyle = false,
        PointMarkerShape? pointMarkerShape = null,
        double? pointRadiusPixels = null,
        string? pointRingColorHex = null,
        bool clearPointRingColorHex = false,
        double? pointRingThickness = null,
        ArrowHeadStyle? arrowHeadStyle = null,
        double? arrowHeadSizePixels = null,
        double? arrowHeadAngleDegrees = null,
        RegionBlendMode? blendMode = null)
    {
        return new RegionStyle
        {
            StrokeColorHex = strokeColorHex ?? StrokeColorHex,
            StrokeThickness = strokeThickness ?? StrokeThickness,
            StrokeDashPattern = clearStrokeDashPattern ? null : (strokeDashPattern ?? StrokeDashPattern),
            FillColorHex = clearFillColorHex ? null : (fillColorHex ?? FillColorHex),
            FillOpacity = fillOpacity ?? FillOpacity,
            DefaultHandleStyle = defaultHandleStyle ?? DefaultHandleStyle,
            LabelStyle = clearLabelStyle ? null : (labelStyle ?? LabelStyle),
            PointMarkerShape = pointMarkerShape ?? PointMarkerShape,
            PointRadiusPixels = pointRadiusPixels ?? PointRadiusPixels,
            PointRingColorHex = clearPointRingColorHex ? null : (pointRingColorHex ?? PointRingColorHex),
            PointRingThickness = pointRingThickness ?? PointRingThickness,
            ArrowHeadStyle = arrowHeadStyle ?? ArrowHeadStyle,
            ArrowHeadSizePixels = arrowHeadSizePixels ?? ArrowHeadSizePixels,
            ArrowHeadAngleDegrees = arrowHeadAngleDegrees ?? ArrowHeadAngleDegrees,
            BlendMode = blendMode ?? BlendMode,
        };
    }
}

/// <summary>
/// Describes how a <see cref="PointRegion"/> marker is drawn.
/// </summary>
public enum PointMarkerShape
{
    /// <summary>A filled dot.</summary>
    Dot,

    /// <summary>A hollow ring.</summary>
    Ring,

    /// <summary>A crosshair with the point at its centre.</summary>
    Cross,

    /// <summary>A map-pin whose tip sits on the point.</summary>
    Pin,
}

/// <summary>
/// Describes how the head of an <see cref="ArrowRegion"/> is drawn.
/// </summary>
public enum ArrowHeadStyle
{
    /// <summary>No head; the arrow is a plain curve.</summary>
    None,

    /// <summary>An open V made of two strokes.</summary>
    Open,

    /// <summary>A filled triangle.</summary>
    Filled,
}

/// <summary>
/// Describes how a region's pixels mix with what is drawn under it.
/// </summary>
public enum RegionBlendMode
{
    /// <summary>Drawn on top, covering what is under it by the colour's opacity.</summary>
    Normal,

    /// <summary>
    /// Multiplied with what is under it, so it only ever darkens: a yellow fill tints white paper and leaves black
    /// text black, like a highlighter pen.
    /// </summary>
    Multiply,
}
