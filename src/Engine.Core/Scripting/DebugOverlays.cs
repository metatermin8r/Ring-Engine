namespace Engine.Core.Scripting;

/// <summary>
/// Things an editor can draw over a level to show what actors are thinking. Scripts
/// and the console switch them with functions named after these, as in Halo:
/// <c>(ai_render_props true)</c>. Whether anything is drawn is up to the front-end.
/// </summary>
[Flags]
public enum DebugOverlays
{
    None = 0,

    /// <summary>Where characters can walk, and where each one is going.</summary>
    Paths = 1 << 0,

    /// <summary>The edge of what each actor can see.</summary>
    VisionCones = 1 << 1,

    /// <summary>Where each actor thinks its enemies are.</summary>
    Props = 1 << 2,

    /// <summary>What each actor is doing.</summary>
    States = 1 << 3,
    FiringPositions = 1 << 4,

    /// <summary>How much the selected actor likes each firing position.</summary>
    Evaluations = 1 << 5,

    /// <summary>What each character is saying, written above its head.</summary>
    Speech = 1 << 6,

    /// <summary>Whether any of the others are drawn at all. Turning this off leaves them as they are set.</summary>
    Everything = 1 << 30,
}
