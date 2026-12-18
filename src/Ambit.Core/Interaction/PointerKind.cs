namespace Ambit;

/// <summary>
/// Identifies the kind of pointing device that produced an input event.
/// Used to pick an appropriate hit-test radius (fingers need larger targets than a mouse).
/// </summary>
public enum PointerKind
{
    /// <summary>A mouse or other precise pointer.</summary>
    Mouse,

    /// <summary>A finger on a touch screen.</summary>
    Touch,

    /// <summary>A stylus or pen.</summary>
    Pen,
}
