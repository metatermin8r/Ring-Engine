using System.Numerics;
using Hexa.NET.ImGui;

namespace Engine.Core.Editor;

/// <summary>
/// Sizes in the interfaces are written for a display at 100%. These make them the
/// same size to the eye on a display that is scaled up.
/// </summary>
public static class Ui
{
    /// <summary>1.5 on a display set to 150%.</summary>
    public static float Scale => ImGui.GetStyle().FontScaleDpi;

    public static float Size(float size) => size * Scale;

    public static Vector2 Size(float width, float height) => new Vector2(width, height) * Scale;
}
