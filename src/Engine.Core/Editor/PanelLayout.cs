using System.Globalization;
using System.Numerics;
using System.Text;
using Hexa.NET.ImGui;

namespace Engine.Core.Editor;

/// <summary>Where a panel is, as shares of the room there is: 0.5 wide is half the width.</summary>
public readonly record struct PanelPlace(float X, float Y, float Width, float Height)
{
    /// <summary>The smallest share of the room a panel may take, each way.</summary>
    public const float Smallest = 0.05f;

    /// <summary>The nearest place that is all inside the room.</summary>
    public PanelPlace Fit()
    {
        float width = Math.Clamp(Width, Smallest, 1);
        float height = Math.Clamp(Height, Smallest, 1);
        return new PanelPlace(Math.Clamp(X, 0, 1 - width), Math.Clamp(Y, 0, 1 - height), width, height);
    }
}

/// <summary>
/// Windows inside the main window that can be dragged about and resized. Each is
/// remembered as a share of the room, so the arrangement keeps its shape when the
/// main window changes size, and can be kept in a file between runs.
/// </summary>
public sealed class PanelLayout
{
    private readonly string? _file;
    private readonly string[] _names;
    private readonly PanelPlace[] _defaults;
    private readonly PanelPlace[] _places;

    /// <summary>True for each panel that has to be put in its place when it is next drawn.</summary>
    private readonly bool[] _moves;

    private Vector2 _position;
    private Vector2 _size;
    private bool _hasChanged;

    /// <param name="file">Where to remember the arrangement, or null to start from the usual one every time.</param>
    public PanelLayout(string? file, params (string Name, PanelPlace Place)[] panels)
    {
        _file = file;
        _names = [.. panels.Select(panel => panel.Name)];
        _defaults = [.. panels.Select(panel => panel.Place.Fit())];
        _places = [.. _defaults];
        _moves = new bool[panels.Length];
        Array.Fill(_moves, true);
        if (file is not null && File.Exists(file))
        {
            try
            {
                Read(File.ReadAllText(file));
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // The usual arrangement will do.
            }
        }
    }

    /// <summary>The file a program keeps its arrangement in, or null if there is nowhere to keep one.</summary>
    /// <param name="program">Such as <c>builder</c>.</param>
    public static string? FindFile(string program)
    {
        string folder = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return folder.Length == 0 ? null : Path.Combine(folder, EngineInfo.Name, $"{program}-layout.txt");
    }

    public PanelPlace Get(string name) => _places[Find(name)];

    /// <summary>Puts every panel back where it started.</summary>
    public void Reset()
    {
        _defaults.CopyTo(_places, 0);
        Array.Fill(_moves, true);
        _hasChanged = true;
    }

    /// <summary>Takes an arrangement as written by <see cref="Write"/>. Anything it cannot make sense of is left as it was.</summary>
    public void Read(string text)
    {
        foreach (string line in text.Split('\n'))
        {
            string[] halves = line.Split('=');
            int panel = halves.Length == 2 ? Array.IndexOf(_names, halves[0].Trim()) : -1;
            string[] numbers = halves.Length == 2 ? halves[1].Split(',') : [];
            var values = new float[4];
            bool isGood = panel >= 0 && numbers.Length == values.Length;
            for (int i = 0; isGood && i < values.Length; i++)
            {
                isGood = float.TryParse(numbers[i], NumberStyles.Float, CultureInfo.InvariantCulture, out values[i])
                    && float.IsFinite(values[i]);
            }

            if (isGood)
            {
                _places[panel] = new PanelPlace(values[0], values[1], values[2], values[3]).Fit();
                _moves[panel] = true;
            }
        }
    }

    /// <summary>The arrangement as text, one panel to a line.</summary>
    public string Write()
    {
        var text = new StringBuilder();
        for (int i = 0; i < _names.Length; i++)
        {
            PanelPlace place = _places[i];
            text.Append(CultureInfo.InvariantCulture, $"{_names[i]} = {place.X:F4}, {place.Y:F4}, {place.Width:F4}, {place.Height:F4}\n");
        }

        return text.ToString();
    }

    /// <summary>Call once per frame, before drawing any panel, with the room there is for them.</summary>
    public void SetRoom(Vector2 position, Vector2 size)
    {
        if (position != _position || size != _size)
        {
            (_position, _size) = (position, size);
            Array.Fill(_moves, true);
        }

        // Wait until the mouse is let go, so a drag is written once and not on every frame of it.
        if (_hasChanged && !ImGui.IsMouseDown(ImGuiMouseButton.Left))
        {
            _hasChanged = false;
            Save();
        }
    }

    /// <summary>Starts a panel, as <c>ImGui.Begin</c> does. Finish it with <c>ImGui.End</c> whatever this returns.</summary>
    public bool Begin(string name, ImGuiWindowFlags flags = ImGuiWindowFlags.None)
    {
        int panel = Find(name);
        if (_moves[panel])
        {
            (Vector2 position, Vector2 size) = FindPixels(_places[panel]);
            ImGui.SetNextWindowPos(position);
            ImGui.SetNextWindowSize(size);
        }

        bool isOpen = ImGui.Begin(name, flags | ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoSavedSettings);
        if (_moves[panel])
        {
            _moves[panel] = false;
            return isOpen;
        }

        // See whether it has been dragged or resized since it was last put somewhere.
        (Vector2 expectedPosition, Vector2 expectedSize) = FindPixels(_places[panel]);
        Vector2 nowPosition = ImGui.GetWindowPos();
        Vector2 nowSize = ImGui.GetWindowSize();
        if (IsApart(nowPosition, expectedPosition) || IsApart(nowSize, expectedSize))
        {
            Vector2 start = (nowPosition - _position) / _size;
            Vector2 share = nowSize / _size;
            _places[panel] = new PanelPlace(start.X, start.Y, share.X, share.Y);
            _hasChanged = true;
        }

        // Once it is let go, bring back any part that has ended up outside the room.
        if (!ImGui.IsMouseDown(ImGuiMouseButton.Left) && _places[panel].Fit() != _places[panel])
        {
            _places[panel] = _places[panel].Fit();
            _moves[panel] = true;
        }

        return isOpen;
    }

    private (Vector2 Position, Vector2 Size) FindPixels(PanelPlace place) =>
        (_position + new Vector2(place.X, place.Y) * _size, new Vector2(place.Width, place.Height) * _size);

    /// <summary>ImGui keeps windows on whole pixels, so being a pixel out does not mean it has moved.</summary>
    private static bool IsApart(Vector2 a, Vector2 b) => MathF.Abs(a.X - b.X) > 1 || MathF.Abs(a.Y - b.Y) > 1;

    private int Find(string name)
    {
        int panel = Array.IndexOf(_names, name);
        return panel >= 0 ? panel : throw new ArgumentException($"There is no panel called {name}.", nameof(name));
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
            File.WriteAllText(_file, Write());
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Not worth stopping for. The arrangement just will not be remembered.
        }
    }
}
