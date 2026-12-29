using System.Numerics;
using Hexa.NET.ImGui;

namespace Engine.Core.Editor;

/// <summary>Where a panel starts out. Panels on the same side share it, as tabs.</summary>
public enum PanelSide
{
    Middle,
    Left,
    Right,

    /// <summary>Under the middle and the left. The right goes all the way down beside it, unless <see cref="PanelShares.IsLeftTall"/>.</summary>
    Bottom,
}

/// <summary>How much room each side starts with, as a share of what is there when it is made.</summary>
/// <param name="IsLeftTall">True if the left goes all the way down and the right stops above the bottom, instead of the other way round.</param>
public readonly record struct PanelShares(float Left, float Right, float Bottom, bool IsLeftTall = false);

/// <summary>
/// Panels that fill the main window between them, side by side or as tabs. ImGui does the
/// docking: dragging the line between two panels resizes both, and dragging a tab moves its
/// panel. This gives them their first arrangement, and keeps what they are changed to in a file.
/// </summary>
public sealed class PanelLayout
{
    private readonly string? _file;
    private readonly (string Name, PanelSide Side)[] _panels;

    /// <summary>The first line of the file. A file for other panels than these is not used, since it would leave the new ones loose.</summary>
    private readonly string _heading;

    private bool _isStarted;
    private bool _arranges;

    /// <summary>The panel to bring in front of the others it shares a place with, and in how many frames.</summary>
    private string? _shows;
    private int _showsIn;

    /// <param name="file">Where to remember the arrangement, or null to start from the usual one every time.</param>
    /// <param name="panels">Every panel. The first on each side is the one in front.</param>
    public PanelLayout(string? file, params (string Name, PanelSide Side)[] panels)
    {
        _file = file;
        _panels = panels;
        _heading = $"; {string.Join(", ", panels.Select(panel => panel.Name))}";
    }

    public PanelShares Shares { get; init; } = new(Left: 0.24f, Right: 0.23f, Bottom: 0.31f);

    /// <summary>The file a program keeps its arrangement in, or null if there is nowhere to keep one.</summary>
    /// <param name="program">Such as <c>builder</c>.</param>
    public static string? FindFile(string program)
    {
        string folder = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return folder.Length == 0 ? null : Path.Combine(folder, EngineInfo.Name, $"{program}-panels.ini");
    }

    /// <summary>Turns docking on. Call once, after ImGui is started and before its first frame.</summary>
    public static void Prepare()
    {
        ImGui.GetIO().ConfigFlags |= ImGuiConfigFlags.DockingEnable;
        ImGui.GetIO().IniSavingRate = 1;
    }

    /// <summary>Puts every panel back where it started.</summary>
    public void Reset() => _arranges = true;

    /// <summary>Brings a panel in front of the others it shares a place with.</summary>
    public void Show(string name) => (_shows, _showsIn) = (Check(name), 0);

    /// <summary>Call once per frame, before drawing any panel, with the room there is for them.</summary>
    public void SetRoom(Vector2 position, Vector2 size)
    {
        if (!_isStarted)
        {
            _isStarted = true;
            _arranges = !Load();
        }

        const ImGuiWindowFlags Flags = ImGuiWindowFlags.NoDecoration | ImGuiWindowFlags.NoMove | ImGuiWindowFlags.NoSavedSettings
            | ImGuiWindowFlags.NoBringToFrontOnFocus | ImGuiWindowFlags.NoNavFocus | ImGuiWindowFlags.NoDocking | ImGuiWindowFlags.NoBackground;
        ImGui.SetNextWindowPos(position);
        ImGui.SetNextWindowSize(size);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Vector2.Zero);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize, 0);
        ImGui.Begin("panels", Flags);
        ImGui.PopStyleVar(2);
        uint room = ImGui.GetID("room");
        if (_arranges)
        {
            _arranges = false;
            Arrange(room, size);
        }

        ImGui.DockSpace(room, Vector2.Zero);
        ImGui.End();

        if (_shows is not null && _showsIn-- <= 0)
        {
            ImGui.SetWindowFocus(FindTitle(_shows, _shows));
            _shows = null;
        }

        if (ImGui.GetIO().WantSaveIniSettings)
        {
            ImGui.GetIO().WantSaveIniSettings = false;
            Save();
        }
    }

    /// <summary>Starts a strip across the main window that cannot be moved, such as a toolbar. Finish it with <c>ImGui.End</c>.</summary>
    public static void BeginBar(string name, Vector2 position, Vector2 size)
    {
        ImGui.SetNextWindowPos(position);
        ImGui.SetNextWindowSize(size);
        ImGui.Begin(name, ImGuiWindowFlags.NoDecoration | ImGuiWindowFlags.NoMove | ImGuiWindowFlags.NoSavedSettings
            | ImGuiWindowFlags.NoBringToFrontOnFocus);
    }

    /// <summary>Starts a panel, as <c>ImGui.Begin</c> does. Finish it with <c>ImGui.End</c> whatever this returns.</summary>
    /// <param name="title">What its tab says, if that is more than its name.</param>
    /// <returns>False if it is behind another panel, and so need not be drawn.</returns>
    public bool Begin(string name, string? title = null, ImGuiWindowFlags flags = ImGuiWindowFlags.None) =>
        ImGui.Begin(FindTitle(Check(name), title ?? name), flags | ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoFocusOnAppearing);

    /// <summary>ImGui knows a window by what follows the ###, so the words before it can change.</summary>
    private static string FindTitle(string name, string title) => $"{title}###{name}";

    private unsafe void Arrange(uint room, Vector2 size)
    {
        ImGuiP.DockBuilderRemoveNode(room);
        ImGuiP.DockBuilderAddNode(room, (ImGuiDockNodeFlags)ImGuiDockNodeFlagsPrivate.Space);
        ImGuiP.DockBuilderSetNodeSize(room, size);
        var places = new uint[4];
        uint rest = room;
        foreach (PanelSide side in Shares.IsLeftTall
            ? [PanelSide.Left, PanelSide.Bottom, PanelSide.Right]
            : (ReadOnlySpan<PanelSide>)[PanelSide.Right, PanelSide.Bottom, PanelSide.Left])
        {
            (ImGuiDir direction, float share) = side switch
            {
                PanelSide.Left => (ImGuiDir.Left, Shares.Left),
                PanelSide.Right => (ImGuiDir.Right, Shares.Right),
                _ => (ImGuiDir.Down, Shares.Bottom),
            };
            places[(int)side] = ImGuiP.DockBuilderSplitNode(rest, direction, share, null, &rest);
        }

        places[(int)PanelSide.Middle] = rest;
        foreach ((string name, PanelSide side) in _panels)
        {
            ImGuiP.DockBuilderDockWindow(FindTitle(name, name), places[(int)side]);
        }

        ImGuiP.DockBuilderFinish(room);

        // ImGui settles which tab is in front once it has seen them all, so the right one is brought forward after that.
        _shows = _panels.FirstOrDefault(panel => panel.Side == PanelSide.Bottom).Name;
        _showsIn = 2;
    }

    private string Check(string name) => _panels.Any(panel => panel.Name == name)
        ? name : throw new ArgumentException($"There is no panel called {name}.", nameof(name));

    /// <summary>Returns false if there is no arrangement to use.</summary>
    private bool Load()
    {
        try
        {
            if (_file is null || !File.Exists(_file))
            {
                return false;
            }

            string text = File.ReadAllText(_file);
            if (!text.StartsWith(_heading + "\n", StringComparison.Ordinal) || !text.Contains("DockSpace", StringComparison.Ordinal))
            {
                return false;
            }

            ImGui.LoadIniSettingsFromMemory(text);
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // The usual arrangement will do.
            return false;
        }
    }

    private void Save()
    {
        if (_file is null)
        {
            return;
        }

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
            File.WriteAllText(_file, $"{_heading}\n{ImGui.SaveIniSettingsToMemoryS()}");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Not worth stopping for. The arrangement just will not be remembered.
        }
    }
}
