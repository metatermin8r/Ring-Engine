using System.Numerics;
using Hexa.NET.ImGui;

namespace Engine.Core.Editor;

/// <summary>
/// How every editor window looks: its colors, spacing, letters and icons. Panels are
/// dark, fields are darker, and one accent color marks what is chosen or switched on.
/// </summary>
public static class Theme
{
    /// <summary>How big the letters are, on a display at 100%.</summary>
    public const float TextSize = 15;

    /// <summary>The name of whatever a panel is about.</summary>
    public const float TitleSize = 18;

    public static readonly Vector4 Accent = FromHex(0xE0A23C);
    public static readonly Vector4 Error = FromHex(0xFF7A6E);
    public static readonly Vector4 Warning = FromHex(0xFF9E45);

    /// <summary>For something that is part of the level but does not exist right now.</summary>
    public static readonly Vector4 Gone = FromHex(0x747A85);

    /// <summary>What shows between panels.</summary>
    public static readonly Vector4 Gap = FromHex(0x101114);

    private static readonly Vector4 Section = FromHex(0x25282E);
    private static readonly Vector4 SectionHovered = FromHex(0x30343B);

    /// <summary>Sets the letters and the look. Call once, before the first frame.</summary>
    /// <param name="scale">1.5 on a display set to 150%.</param>
    public static void Apply(float scale)
    {
        AddFonts();
        ImGuiStylePtr style = ImGui.GetStyle();
        style.WindowPadding = new Vector2(10, 8);
        style.FramePadding = new Vector2(8, 4);
        style.ItemSpacing = new Vector2(8, 5);
        style.ItemInnerSpacing = new Vector2(6, 4);
        style.IndentSpacing = 16;
        style.ScrollbarSize = 11;
        style.GrabMinSize = 10;
        style.FrameRounding = 4;
        style.ChildRounding = 4;
        style.PopupRounding = 5;
        style.TabRounding = 4;
        style.GrabRounding = 3;
        style.ScrollbarRounding = 6;
        style.SeparatorTextPadding = new Vector2(0, 4);
        style.SeparatorTextBorderSize = 1;
        style.FrameBorderSize = 1;
        style.ScaleAllSizes(scale);
        style.FontSizeBase = TextSize;
        style.FontScaleDpi = scale;

        Set(0xDADCE0, ImGuiCol.Text);
        Set(0x8E949F, ImGuiCol.TextDisabled);
        Set(0x1B1D21, ImGuiCol.WindowBg, ImGuiCol.TitleBgCollapsed);
        Set(0x16181B, ImGuiCol.MenuBarBg, ImGuiCol.TitleBg);
        Set(0x202329, ImGuiCol.TitleBgActive);
        Set(0x23262B, ImGuiCol.PopupBg);
        Set(0x30333A, ImGuiCol.Border, ImGuiCol.Separator, ImGuiCol.TableBorderLight, ImGuiCol.TableBorderStrong);

        // Somewhere to type or pick is darker than its panel. Something to press is lighter.
        Set(0x121316, ImGuiCol.FrameBg);
        Set(0x1F2227, ImGuiCol.FrameBgHovered);
        Set(0x282B31, ImGuiCol.FrameBgActive);
        Set(0x2D3037, ImGuiCol.Button);
        Set(0x3B3F48, ImGuiCol.ButtonHovered);
        Set(0x494E59, ImGuiCol.ButtonActive);

        // What is chosen is the accent color, but dim enough to read white letters on.
        Set(0x4D3C1E, ImGuiCol.Header, ImGuiCol.TabSelected);
        Set(0x5C4824, ImGuiCol.HeaderActive);
        Set(0x31353C, ImGuiCol.HeaderHovered, ImGuiCol.TabHovered);
        Set(0x202329, ImGuiCol.Tab, ImGuiCol.TabDimmed);
        Set(0x3A3020, ImGuiCol.TabDimmedSelected);
        Set(0xE0A23C, ImGuiCol.CheckMark, ImGuiCol.TabSelectedOverline, ImGuiCol.DragDropTarget, ImGuiCol.NavCursor,
            ImGuiCol.SeparatorActive, ImGuiCol.ResizeGripActive, ImGuiCol.TextLink, ImGuiCol.InputTextCursor);
        Set(0x8A6A33, ImGuiCol.SliderGrab, ImGuiCol.SeparatorHovered, ImGuiCol.ResizeGripHovered);
        Set(0xB3853C, ImGuiCol.SliderGrabActive);
        Set(0x5C4824, ImGuiCol.TextSelectedBg);
        Set(0x30333A, ImGuiCol.ResizeGrip);

        Set(0x1B1D21, ImGuiCol.ScrollbarBg);
        Set(0x3A3E46, ImGuiCol.ScrollbarGrab);
        Set(0x4B505A, ImGuiCol.ScrollbarGrabHovered, ImGuiCol.ScrollbarGrabActive);

        void Set(uint hex, params ReadOnlySpan<ImGuiCol> parts)
        {
            foreach (ImGuiCol part in parts)
            {
                style.Colors[(int)part] = FromHex(hex);
            }
        }
    }

    /// <summary>
    /// Makes the bars that open and close a section plain, since otherwise they have the
    /// color of something chosen. Finish with <see cref="PopSection"/>, right after the bar.
    /// </summary>
    public static void PushSection()
    {
        ImGui.PushStyleColor(ImGuiCol.Header, Section);
        ImGui.PushStyleColor(ImGuiCol.HeaderHovered, SectionHovered);
        ImGui.PushStyleColor(ImGuiCol.HeaderActive, SectionHovered);
    }

    public static void PopSection() => ImGui.PopStyleColor(3);

    /// <summary>Writes the name of whatever a panel is about, a little bigger than the rest.</summary>
    public static void Title(string text)
    {
        ImGui.PushFont(ImGui.GetFont(), TitleSize);
        ImGui.TextWrapped(text);
        ImGui.PopFont();
    }

    /// <summary>Puts an icon before some words, or gives just the words if this computer has no icons.</summary>
    /// <param name="icon">One of <see cref="Icons"/>.</param>
    public static unsafe string WithIcon(char icon, string text) =>
        ImGui.GetFont().Handle->IsGlyphInFont(icon) ? $"{icon} {text}" : text;

    /// <summary>
    /// Letters and icons both come from Windows, so neither is kept in the repository.
    /// Without the first ImGui uses its own, and without the second the words do alone.
    /// </summary>
    private static unsafe void AddFonts()
    {
        string folder = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
        string letters = Path.Combine(folder, "segoeui.ttf");
        if (!File.Exists(letters))
        {
            return;
        }

        ImFontAtlasPtr fonts = ImGui.GetIO().Fonts;
        fonts.AddFontFromFileTTF(letters, GameTextSize);

        // Windows 11 has the first and Windows 10 the second. The icons used here have the same numbers in both.
        string? icons = new[] { "SegoeIcons.ttf", "segmdl2.ttf" }
            .Select(name => Path.Combine(folder, name)).FirstOrDefault(File.Exists);
        if (icons is null)
        {
            return;
        }

        ImFontConfigPtr config = ImGui.ImFontConfig();
        config.MergeMode = true;

        // Icons are drawn to fill their line, so they sit too high beside letters unless moved down.
        config.GlyphOffset = new Vector2(0, 4.5f);
        fonts.AddFontFromFileTTF(icons, GameTextSize, config);
        config.Destroy();
    }

    /// <summary>How big letters are in the game itself, whose display is not part of any editor's look.</summary>
    public const float GameTextSize = 18;

    private static Vector4 FromHex(uint hex) =>
        new((hex >> 16 & 0xFF) / 255f, (hex >> 8 & 0xFF) / 255f, (hex & 0xFF) / 255f, 1);
}

/// <summary>The icons the editors use, by their numbers in the icon fonts that come with Windows.</summary>
public static class Icons
{
    public const char Play = '\uE768';
    public const char Pause = '\uE769';
    public const char Step = '\uE893';
    public const char Reset = '\uE72C';
    public const char Person = '\uE77B';
    public const char Save = '\uE74E';
    public const char Warning = '\uE7BA';
    public const char Add = '\uE710';
}
