namespace Slit.Core;

/// <summary>
/// Which Ctrl keys Slit believes are down, from the key events it has seen.
///
/// A release can go missing: Windows does not show Slit the keyboard while
/// its secure desktop is up (Ctrl+Alt+Del, a permission prompt) or while a
/// window running as administrator has it (Ctrl+Shift+Esc). So the belief is
/// checked against what Windows reports before it is relied on.
/// </summary>
public readonly record struct ControlKeys(bool LeftDown, bool RightDown)
{
    public bool IsHeld => LeftDown || RightDown;

    /// <summary>The keys after one of them went down or came up.</summary>
    public ControlKeys After(bool isRightKey, bool isDown) =>
        isRightKey ? this with { RightDown = isDown } : this with { LeftDown = isDown };

    /// <summary>
    /// The keys once Windows has been asked whether any Ctrl is really down.
    /// It can only take keys away. It never adds one: AltGr makes Windows
    /// report a Ctrl that Slit leaves out on purpose.
    /// </summary>
    public ControlKeys ConfirmedBy(bool anyControlDown) => anyControlDown ? this : default;
}
