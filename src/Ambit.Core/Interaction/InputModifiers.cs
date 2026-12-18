namespace Ambit;

/// <summary>
/// Keyboard modifiers held during a pointer event.
/// </summary>
[Flags]
public enum InputModifiers
{
    /// <summary>
    /// No modifier is held.
    /// </summary>
    None = 0,

    /// <summary>
    /// Shift is held.
    /// </summary>
    Shift = 1,

    /// <summary>
    /// Ctrl (or Cmd on macOS) is held.
    /// </summary>
    Ctrl = 2,

    /// <summary>
    /// Alt is held.
    /// </summary>
    Alt = 4,
}
