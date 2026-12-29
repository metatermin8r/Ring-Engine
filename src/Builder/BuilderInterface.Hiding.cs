using System.Numerics;
using Engine.Core.Editor;
using Engine.Core.Rendering;
using Hexa.NET.ImGui;

namespace Builder;

/// <summary>Hiding things while editing, to see and click past them, and opening their tags in Lifeworker.</summary>
public sealed partial class BuilderInterface
{
    private readonly LifeworkerLink _lifeworker = new();

    /// <summary>What to leave out when drawing the level, or null for nothing. While playing, everything is there.</summary>
    public HiddenSet? Hidden => Player is null ? _editor?.Hidden.FindInView() : null;

    private bool IsHidden(string block, int index, int encounter = -1, int squad = -1, int hint = -1) =>
        _editor!.Hidden.Contains(new PlacedObject(block, index, 0, encounter, squad, hint));

    /// <summary>A conversation is not anywhere, so there is nothing of it to hide.</summary>
    private static bool CanHide(PlacedObject placed) => placed.Block != LevelEditor.ConversationBlock;

    /// <summary>
    /// Draws the eye at the end of the line of Contents that was just drawn. It shows while the mouse is on the line,
    /// and stays, crossed out, while everything on the line is hidden.
    /// </summary>
    private void DrawEye(string id, IEnumerable<PlacedObject> things)
    {
        (Vector2 low, Vector2 high) = (ImGui.GetItemRectMin(), ImGui.GetItemRectMax());
        if (!ImGui.IsItemVisible())
        {
            return;
        }

        HiddenThings hidden = _editor!.Hidden;
        List<PlacedObject> all = [.. things.Where(CanHide)];
        bool isHidden = all.Count > 0 && all.All(hidden.Contains);

        // Pressing the eye makes it what the mouse is busy with. It has to stay where it is until the button is let go.
        bool isHovered = ImGui.IsWindowHovered(ImGuiHoveredFlags.AllowWhenBlockedByActiveItem) && ImGui.IsMouseHoveringRect(low, high);
        if (all.Count == 0 || !(isHidden || isHovered))
        {
            return;
        }

        var size = new Vector2(Ui.Size(24), high.Y - low.Y);
        ImGui.SameLine(high.X - ImGui.GetWindowPos().X - size.X);
        Vector2 start = ImGui.GetCursorScreenPos();
        if (ImGui.InvisibleButton($"eye{id}", size))
        {
            hidden.Set(all, !isHidden);
        }

        string icon = Theme.IconOr(isHidden ? Icons.Hidden : Icons.Eye, isHidden ? "+" : "-");
        ImGui.GetWindowDrawList().AddText(
            start + (size - ImGui.CalcTextSize(icon)) / 2, ImGui.GetColorU32(ImGui.IsItemHovered() ? ImGuiCol.Text : ImGuiCol.TextDisabled), icon);
        string what = all.Count > 1 ? "these" : "this";
        ImGui.SetItemTooltip(isHidden ? $"Show {what} again." : $"Hide {what} while editing. Nothing in the level changes.");
    }

    private void HideSelected()
    {
        if (_editor?.Selection is PlacedObject selected && CanHide(selected))
        {
            _editor.Hidden.Set([selected], !_editor.Hidden.Contains(selected));
        }
    }

    /// <summary>What can be done with one thing in Contents, on a right click.</summary>
    private void DrawItemMenu(PlacedObject placed, string tag)
    {
        if (!ImGui.BeginPopupContextItem($"menu{placed.Block}{placed.Index}.{placed.Part}.{placed.Hint}"))
        {
            return;
        }

        _editor!.Selection = placed;
        if (CanHide(placed))
        {
            if (ImGui.MenuItem("Look at it", "F"))
            {
                LookAtSelected();
            }

            if (ImGui.MenuItem(_editor.Hidden.Contains(placed) ? "Show" : "Hide", "H"))
            {
                HideSelected();
            }
        }

        if (tag.Length > 0 && ImGui.MenuItem("Edit tag"))
        {
            OpenInLifeworker(tag);
        }

        ImGui.EndPopup();
    }

    /// <summary>Opens a tag in Lifeworker. What is saved there shows here within a second.</summary>
    private void OpenInLifeworker(string tag)
    {
        if (_lifeworker.Open(_workspace.Library.Folder, tag) is string problem)
        {
            _log.Add(problem, isError: true);
        }
        else
        {
            _log.Add($"Opened {tag} in Lifeworker. What you save there shows here.");
        }
    }
}
