using System.Numerics;
using Hexa.NET.ImGui;

namespace Engine.Core.Editor;

/// <summary>How the editors write a tag's path, so that its own name is what is read first: an icon for its type, its name, then its folder, dimly.</summary>
public static class TagLabel
{
    /// <summary>Such as <c>rifle</c> for <c>objects/weapons/rifle/rifle.weapon</c>.</summary>
    public static string FindName(string path)
    {
        string file = path[(path.LastIndexOf('/') + 1)..];
        return file.Contains('.') ? file[..file.LastIndexOf('.')] : file;
    }

    /// <summary>Such as <c>objects/weapons/rifle</c>. Empty for one in the top folder.</summary>
    public static string FindFolder(string path) => path.Contains('/') ? path[..path.LastIndexOf('/')] : "";

    /// <summary>Such as <c>weapon</c>.</summary>
    public static string FindType(string path) => path[(path.LastIndexOf('.') + 1)..];

    /// <summary>A name as it is written for people, such as "Damage effect" for <c>damage_effect</c>.</summary>
    public static string Nice(string name) => name.Length == 0 ? "" : char.ToUpperInvariant(name[0]) + name[1..].Replace('_', ' ');

    /// <summary>
    /// The tags whose paths have every word typed, best first: those whose names start with what was typed,
    /// then those with shorter names. An underscore can be typed as a space.
    /// </summary>
    public static IEnumerable<string> Search(IEnumerable<string> paths, string search) => paths
        .Where(path => IsFound(path, search))
        .OrderByDescending(path => FindName(path).Replace('_', ' ').StartsWith(search.Trim(), StringComparison.OrdinalIgnoreCase))
        .ThenBy(path => FindName(path).Length)
        .ThenBy(path => path, StringComparer.Ordinal);

    public static bool IsFound(string path, string search) => SearchText.Matches($"{path} {path.Replace('_', ' ')}", search);

    /// <summary>The icon and color of a type of tag. Types that are used together look alike.</summary>
    public static (char Icon, uint Color) FindIcon(string type) => type switch
    {
        "scenario" or "structure" or "navmesh" or "lightmap" => (Icons.Map, 0xFF62E062),
        "sky" or "fog" or "wind" or "weather_particle_system" => (Icons.Cloud, 0xFFC4C4A8),
        "scenery" => (Icons.Scenery, 0xFFDEB88F),
        "crate" => (Icons.Crate, 0xFF5B9AC7),
        "biped" => (Icons.Person, 0xFF7AC08F),
        "actor" or "actor_variant" => (Icons.People, 0xFFFFC458),
        "weapon" or "projectile" => (Icons.Target, 0xFFC9C9C9),
        "device_machine" => (Icons.Gear, 0xFFE09AB7),
        "vehicle" => (Icons.Car, 0xFF6AC3E0),
        "sound" or "sound_looping" or "dialogue" => (Icons.Sound, 0xFFE0C06A),
        "bitmap" => (Icons.Picture, 0xFF8F8FD9),
        "decal" => (Icons.Palette, 0xFF8F8FD9),
        "light" or "lens_flare" => (Icons.Light, 0xFF7FE0F5),
        "model" => (Icons.Box, 0xFFB7B7E8),
        "animation_graph" => (Icons.Walk, 0xFFB7B7E8),
        "effect" or "damage_effect" or "material_effects" or "damage_response" or "collision_damage" => (Icons.Effect, 0xFF6A8CF0),
        _ => (Icons.Settings, 0xFFA9AEB8),
    };

    /// <summary>Writes one over whatever was just drawn, such as an empty row of a list, and cuts it off where that ends.</summary>
    /// <param name="start">The top left of the letters.</param>
    /// <param name="right">Where to stop.</param>
    /// <param name="note">What to write dimly after the name.</param>
    public static void Draw(ImDrawListPtr lines, Vector2 start, float right, string path, string note)
    {
        (char icon, uint color) = FindIcon(FindType(path));
        lines.PushClipRect(start, new Vector2(right, start.Y + ImGui.GetTextLineHeightWithSpacing()), true);
        lines.AddText(start, color, Theme.IconOr(icon, ""));
        string name = FindName(path);
        start.X += Ui.Size(22);
        lines.AddText(start, ImGui.GetColorU32(ImGuiCol.Text), name);
        start.X += ImGui.CalcTextSize(name).X + Ui.Size(8);
        lines.AddText(start, ImGui.GetColorU32(ImGuiCol.TextDisabled), note);
        lines.PopClipRect();
    }

    /// <summary>A row of a list that stands for a tag. Returns true when clicked.</summary>
    /// <param name="note">What to write dimly after the name, or null for its folder.</param>
    public static bool Selectable(string path, bool isChosen, string? note = null)
    {
        Vector2 start = ImGui.GetCursorScreenPos();
        float right = start.X + ImGui.GetContentRegionAvail().X;
        bool isClicked = ImGui.Selectable($"###{path}", isChosen);
        Draw(ImGui.GetWindowDrawList(), start, right, path, note ?? FindFolder(path));
        return isClicked;
    }
}
