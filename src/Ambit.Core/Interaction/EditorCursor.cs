namespace Ambit;

/// <summary>
/// Identifies the cursor the editor would like the host to show.
/// </summary>
public enum EditorCursor
{
    /// <summary>The host's default cursor.</summary>
    Default,

    /// <summary>A plain arrow.</summary>
    Arrow,

    /// <summary>A four-way move cursor (over a region body).</summary>
    SizeAll,

    /// <summary>A hand cursor (over an interactive decoration).</summary>
    Hand,

    /// <summary>A crosshair (drawing or vertex handles).</summary>
    Cross,

    /// <summary>A vertical resize cursor.</summary>
    SizeNorthSouth,

    /// <summary>A horizontal resize cursor.</summary>
    SizeWestEast,

    /// <summary>A diagonal resize cursor running from top-left to bottom-right.</summary>
    SizeNorthwestSoutheast,

    /// <summary>A diagonal resize cursor running from top-right to bottom-left.</summary>
    SizeNortheastSouthwest,
}
