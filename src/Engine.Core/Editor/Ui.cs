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

    /// <summary>Carries on along the line if the next thing fits on it, and otherwise starts another.</summary>
    /// <param name="width">How wide the next thing is.</param>
    public static void SameLineIfRoom(float width)
    {
        ImGui.SameLine();
        if (ImGui.GetContentRegionAvail().X < width)
        {
            ImGui.NewLine();
        }
    }

    public static float FindButtonWidth(string label) => ImGui.CalcTextSize(label).X + ImGui.GetStyle().FramePadding.X * 2;

    /// <summary>The width of a checkbox or a radio button, with its label.</summary>
    public static float FindCheckboxWidth(string label) =>
        ImGui.GetFrameHeight() + ImGui.GetStyle().ItemInnerSpacing.X + ImGui.CalcTextSize(label).X;
}
