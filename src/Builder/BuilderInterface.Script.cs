using System.Collections.Immutable;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using Engine.Core;
using Engine.Core.Editor;
using Engine.Core.Scripting;
using Engine.Core.Tags;
using Hexa.NET.ImGui;

namespace Builder;

/// <summary>
/// The Script tab: the level's script to read, and what each part of it is doing. It is
/// written in whatever text editor its author likes, and loads here when it is saved there.
/// </summary>
public sealed partial class BuilderInterface
{
    /// <summary>What Windows says when no program has been chosen for a type of file.</summary>
    private const int NoProgramChosen = 1155;

    /// <summary>The text that is shown, split into words. Only split again when it changes.</summary>
    private string _codeText = "";
    private string[] _codeLines = [];
    private ImmutableArray<ImmutableArray<ScriptWord>> _codeWords = [];

    /// <summary>What the running script names in the level, and the program that was found from.</summary>
    private List<(int Line, string Name, PlacedObject Placed)> _scriptUses = [];
    private (ScriptProgram Program, ScenarioTag Scenario)? _scriptUsesFrom;

    /// <summary>A line to bring into view the next time the tab is drawn, or 0, and the last one that was.</summary>
    private int _goToLine;
    private int _markedLine;

    /// <summary>Shows the Script tab, at a line.</summary>
    private void GoToLine(int line)
    {
        _goToLine = _markedLine = line;
        _layout.Show(ScriptPanel);
    }

    private void DrawScriptTab()
    {
        if (_editor is null)
        {
            return;
        }

        var scenario = (ScenarioTag)_editor.Document.Slot.Tag;
        ScriptFollower file = _editor.ScriptFile;
        if (scenario.Script.Length == 0 && scenario.ScriptSource.Length == 0)
        {
            ImGui.TextWrapped("This level has no script. A script makes things happen: doors, reinforcements, music, winning.");
            if (ImGui.Button("Start a script"))
            {
                Say(file.Start());
            }

            ImGui.SetItemTooltip("Makes a file named after the level in the data folder, for you to write in.");
            return;
        }

        DrawScriptHeading(scenario, file);
        DrawScriptProblem(file);

        // With mistakes in it, the file is what has to be seen, and not the version that is still running.
        string text = file.Problem is not null ? file.Text : scenario.Script;
        if (text != _codeText || _codeWords.IsEmpty)
        {
            _codeText = text;
            _codeLines = text.Split('\n');
            _codeWords = ScriptWords.Split(text);
        }

        ScriptProgram program = _editor.World.Scripts.Program;
        float row = ImGui.GetTextLineHeight() + (ImGui.GetStyle().CellPadding.Y * 2);
        float below = Math.Min(
            ((program.Scripts.Length + program.Globals.Length + 3) * row) + ImGui.GetStyle().ItemSpacing.Y, ImGui.GetContentRegionAvail().Y * 0.38f);
        ImGui.PushStyleColor(ImGuiCol.ChildBg, Theme.Gap);
        if (ImGui.BeginChild("code", new Vector2(0, -below), ImGuiChildFlags.None, ImGuiWindowFlags.HorizontalScrollbar))
        {
            DrawCode(file.Problem is null);
        }

        ImGui.EndChild();
        ImGui.PopStyleColor();
        if (ImGui.BeginChild("scripts"))
        {
            // Close together, to show as many as there is room for.
            ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, Ui.Size(8, 0));
            DrawScriptList(program);
            DrawGlobals(program);
            ImGui.PopStyleVar();
        }

        ImGui.EndChild();
    }

    /// <summary>Which file it is, whether that is what is loaded, and what can be done with it.</summary>
    private void DrawScriptHeading(ScenarioTag scenario, ScriptFollower file)
    {
        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted(scenario.ScriptSource.Length > 0 ? $"data/{scenario.ScriptSource}" : "It came from no file");
        ImGui.SameLine();
        if (file.File is null)
        {
            ImGui.PushStyleColor(ImGuiCol.Text, Theme.Warning);
            ImGui.TextUnformatted("not found, so this is the level's own copy");
            ImGui.PopStyleColor();
        }
        else if (file.Problem is null && !file.Differs)
        {
            ImGui.TextDisabled("up to date");
        }

        string name = FindSelectedName();
        string copy = name.Length > 0 ? $"Copy name \"{name}\"" : "Copy name";
        float width = ImGui.CalcTextSize("Open in editor").X + ImGui.CalcTextSize(copy).X
            + (ImGui.GetStyle().FramePadding.X * 4) + ImGui.GetStyle().ItemSpacing.X;
        ImGui.SameLine();
        ImGui.SetCursorPosX(ImGui.GetCursorPosX() + Math.Max(0, ImGui.GetContentRegionAvail().X - width));
        ImGui.BeginDisabled(file.File is null);
        if (ImGui.Button("Open in editor"))
        {
            OpenInEditor(file.File!);
        }

        ImGui.EndDisabled();
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
        {
            ImGui.SetTooltip(file.File is null ? "There is no file to open." : "Opens it in the program you use for .rsc files. Save it there, and it loads here.");
        }

        ImGui.SameLine();
        ImGui.BeginDisabled(name.Length == 0);
        if (ImGui.Button($"{copy}###copy"))
        {
            ImGui.SetClipboardText(name);
            _log.Add($"Copied {name}.");
        }

        ImGui.EndDisabled();
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
        {
            ImGui.SetTooltip(name.Length > 0 ? "What a script calls the thing you have selected, to paste into your editor."
                : "Select something that has a name first.");
        }
    }

    /// <summary>Says what is wrong with the file or the script, if anything is, and what is running meanwhile.</summary>
    private void DrawScriptProblem(ScriptFollower file)
    {
        ImmutableArray<ScriptError> stopped = _editor!.World.Level.ScriptErrors;
        if (file.Problem is not null)
        {
            DrawMistakes(file.Errors);
            if (file.Errors.IsEmpty)
            {
                // Not TextWrapped, which would take a percent sign in it as the start of a format.
                ImGui.PushStyleColor(ImGuiCol.Text, Theme.Error);
                ImGui.PushTextWrapPos();
                ImGui.TextUnformatted(file.Problem);
                ImGui.PopTextWrapPos();
                ImGui.PopStyleColor();
            }

            ImGui.TextWrapped(stopped.IsEmpty ? "The last good version is still running." : "The scripts have stopped until this is fixed.");
        }
        else if (!stopped.IsEmpty)
        {
            DrawMistakes(stopped);
            ImGui.TextWrapped("The scripts have stopped until this is fixed.");
        }

        if (file.Problem is null && file.Differs)
        {
            ImGui.PushStyleColor(ImGuiCol.Text, Theme.Warning);
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted("The file is not the same as the script in this level, which is what you see here.");
            ImGui.PopStyleColor();
            ImGui.SameLine();
            if (ImGui.Button("Load the file"))
            {
                Say(file.Load());
            }
        }
    }

    private void DrawMistakes(ImmutableArray<ScriptError> mistakes)
    {
        const int MostShown = 4;
        ImGui.PushStyleColor(ImGuiCol.Text, Theme.Error);
        for (int i = 0; i < Math.Min(mistakes.Length, MostShown); i++)
        {
            if (ImGui.Selectable($"Line {mistakes[i].Line}: {mistakes[i].Message}##mistake{i}"))
            {
                GoToLine(mistakes[i].Line);
            }
        }

        if (mistakes.Length > MostShown)
        {
            ImGui.TextUnformatted($"And {mistakes.Length - MostShown} more. They are all under Problems.");
        }

        ImGui.PopStyleColor();
    }

    /// <param name="isRunning">False if this is a file that could not be loaded, so nothing in it can be matched to the level.</param>
    private void DrawCode(bool isRunning)
    {
        ScriptSystem scripts = _editor!.World.Scripts;
        ImmutableArray<ScriptError> mistakes = isRunning ? _editor.World.Level.ScriptErrors : _editor.ScriptFile.Errors;
        var busy = new HashSet<int>();
        for (int i = 0; isRunning && _editor.World.Tick > 0 && i < scripts.Program.Threads.Length; i++)
        {
            busy.Add(scripts.FindLine(i, out _));
        }

        Theme.PushCode();
        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, Ui.Size(8, 2));
        float height = ImGui.GetTextLineHeightWithSpacing();
        float gutter = ImGui.CalcTextSize($"{_codeLines.Length}").X + Ui.Size(18);
        if (_goToLine > 0)
        {
            ImGui.SetScrollY(Math.Max(0, ((_goToLine - 1) * height) - (ImGui.GetWindowHeight() / 3)));
            _goToLine = 0;
        }

        ImDrawListPtr drawing = ImGui.GetWindowDrawList();
        PlacedObject? selected = FindSelectedPlace();
        var clipper = new ImGuiListClipper();
        clipper.Begin(_codeLines.Length, height);
        while (clipper.Step())
        {
            for (int i = clipper.DisplayStart; i < clipper.DisplayEnd; i++)
            {
                Vector2 corner = ImGui.GetCursorScreenPos();
                Vector4? back = mistakes.Any(mistake => mistake.Line == i + 1) ? Theme.Error with { W = 0.22f }
                    : busy.Contains(i + 1) ? Theme.Waiting with { W = 0.18f }
                    : _markedLine == i + 1 ? Vector4.One with { W = 0.09f }
                    : null;
                if (back is Vector4 color)
                {
                    float left = ImGui.GetWindowPos().X;
                    drawing.AddRectFilled(
                        new Vector2(left, corner.Y), new Vector2(left + ImGui.GetWindowWidth(), corner.Y + height), ImGui.GetColorU32(color));
                }

                string number = $"{i + 1}";
                ImGui.SetCursorPosX(ImGui.GetCursorPosX() + gutter - Ui.Size(14) - ImGui.CalcTextSize(number).X);
                ImGui.TextDisabled(number);
                DrawCodeLine(i, corner.X + gutter, isRunning, selected);
            }
        }

        clipper.End();
        ImGui.PopStyleVar();
        Theme.PopCode();
    }

    /// <param name="left">Where on the screen its first letter goes.</param>
    private void DrawCodeLine(int line, float left, bool isRunning, PlacedObject? selected)
    {
        string text = _codeLines[line];
        float x = left;
        int at = 0;
        foreach (ScriptWord word in _codeWords[line])
        {
            x += ImGui.CalcTextSize(text[at..word.Start].Replace("\t", "    ")).X;
            at = word.Start + word.Length;
            string written = text.Substring(word.Start, word.Length);
            ImGui.SameLine();
            ImGui.SetCursorScreenPos(ImGui.GetCursorScreenPos() with { X = x });
            ImGui.PushStyleColor(ImGuiCol.Text, word.Kind switch
            {
                ScriptWordKind.Bracket or ScriptWordKind.Comment => Theme.Gone,
                ScriptWordKind.Text => Theme.CodeText,
                ScriptWordKind.Number => Theme.CodeNumber,
                ScriptWordKind.Form => Theme.Accent,
                ScriptWordKind.Type => Theme.CodeType,
                _ => ImGui.GetStyle().Colors[(int)ImGuiCol.Text],
            });
            ImGui.TextUnformatted(written);
            ImGui.PopStyleColor();
            x += ImGui.CalcTextSize(written).X;
            if (isRunning && word.Kind == ScriptWordKind.Word && FindUse(line + 1, written) is PlacedObject placed)
            {
                DrawPlacedName(placed, placed == selected);
            }
        }
    }

    /// <summary>Makes the word just drawn into something to click, since it is the name of something in the level.</summary>
    private void DrawPlacedName(PlacedObject placed, bool isSelected)
    {
        ImDrawListPtr drawing = ImGui.GetWindowDrawList();
        (Vector2 start, Vector2 end) = (ImGui.GetItemRectMin(), ImGui.GetItemRectMax());
        bool isHovered = ImGui.IsItemHovered();
        if (isSelected)
        {
            drawing.AddRectFilled(start, end, ImGui.GetColorU32(Theme.Accent with { W = 0.3f }));
        }

        drawing.AddLine(start with { Y = end.Y }, end, ImGui.GetColorU32(isHovered ? Theme.Accent : Theme.Gone));
        if (isHovered)
        {
            ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
            Theme.PopCode();
            ImGui.SetTooltip("Click to select it in the level.");
            Theme.PushCode();
        }

        if (ImGui.IsItemClicked())
        {
            GoTo(placed);
        }
    }

    private PlacedObject? FindUse(int line, string name)
    {
        foreach ((int at, string called, PlacedObject placed) in FindScriptUses())
        {
            if (at == line && called == name)
            {
                return placed;
            }
        }

        return null;
    }

    private List<(int Line, string Name, PlacedObject Placed)> FindScriptUses()
    {
        (ScriptProgram, ScenarioTag) now = (_editor!.World.Level.Program, (ScenarioTag)_editor.Document.Slot.Tag);
        if (_scriptUsesFrom != now)
        {
            _scriptUses = _editor.FindScriptUses();
            _scriptUsesFrom = now;
        }

        return _scriptUses;
    }

    /// <summary>What is selected: something placed, or else the encounter or squad being worked on.</summary>
    private PlacedObject? FindSelectedPlace() =>
        _editor!.Selection is PlacedObject placed && _editor.GetElement(placed) is not null ? placed
            : _editor.Selection is null && _encounter >= 0 ? new PlacedObject("", 0, 0, _encounter, _squad) : null;

    private string FindSelectedName() => FindSelectedPlace() is PlacedObject placed ? _editor!.FindScriptName(placed) : "";

    /// <summary>Every script in the order they are written, with what each is doing.</summary>
    private void DrawScriptList(ScriptProgram program)
    {
        const ImGuiTableFlags Flags = ImGuiTableFlags.SizingFixedFit | ImGuiTableFlags.BordersInnerH;
        if (program.Scripts.IsEmpty || !ImGui.BeginTable("list", 4, Flags))
        {
            return;
        }

        ImGui.TableSetupColumn("Script");
        ImGui.TableSetupColumn("Kind");
        ImGui.TableSetupColumn("Right now", ImGuiTableColumnFlags.WidthStretch);
        ImGui.TableSetupColumn("");
        ImGui.TableHeadersRow();
        foreach (ScriptInfo script in program.Scripts)
        {
            ImGui.TableNextRow();
            ImGui.TableNextColumn();
            ImGui.PushID(script.Name);
            const ImGuiSelectableFlags RowFlags = ImGuiSelectableFlags.SpanAllColumns | ImGuiSelectableFlags.AllowOverlap;
            (string state, Vector4 color, string more, int line, bool canWake) = DescribeScript(script);
            if (ImGui.Selectable(script.Name, false, RowFlags))
            {
                _goToLine = _markedLine = line > 0 ? line : script.Line;
            }

            ImGui.TableNextColumn();
            ImGui.TextDisabled(script.Kind.ToString().ToLowerInvariant());
            ImGui.TableNextColumn();
            ImGui.PushStyleColor(ImGuiCol.Text, color);
            ImGui.TextUnformatted(state);
            ImGui.PopStyleColor();
            if (more.Length > 0)
            {
                ImGui.SameLine();
                ImGui.PushStyleColor(ImGuiCol.Text, Theme.Gone);
                ImGui.TextUnformatted(more);
                ImGui.PopStyleColor();
            }

            ImGui.TableNextColumn();
            if (script.Kind == ScriptKind.Static)
            {
                if (ImGui.SmallButton("Run"))
                {
                    RunCommand($"({script.Name})");
                }

                ImGui.SetItemTooltip("Runs it now, as typing its name in the console does. It cannot sleep when it is run this way.");
            }
            else if (canWake)
            {
                if (ImGui.SmallButton("Wake"))
                {
                    RunCommand($"(wake {script.Name})");
                }

                ImGui.SetItemTooltip("Sets it going, as another script would.");
            }

            ImGui.PopID();
        }

        ImGui.EndTable();
    }

    /// <summary>What a script is doing: in a word, then in more, and the line it is at if it is at one.</summary>
    private (string State, Vector4 Color, string More, int Line, bool CanWake) DescribeScript(ScriptInfo script)
    {
        if (script.Kind == ScriptKind.Static)
        {
            return ("runs when called", Theme.Gone, "", 0, false);
        }

        ScriptSystem scripts = _editor!.World.Scripts;
        ScriptStatus status = scripts.GetStatus(script.Thread, out int? wakes);
        switch (status)
        {
            case ScriptStatus.Dormant:
                return ("not woken", Theme.Gone, "", 0, true);
            case ScriptStatus.Finished:
                return ("finished", Theme.Gone, "", 0, false);
            case ScriptStatus.Faulted:
                return ("stopped by a mistake", Theme.Error, "The console says which.", 0, false);
        }

        if (_editor.World.Tick == 0)
        {
            return ("not started", Theme.Gone, "", 0, false);
        }

        int line = scripts.FindLine(script.Thread, out int interval);
        if (interval > 0)
        {
            string condition = ScriptWords.FindCondition(((ScenarioTag)_editor.Document.Slot.Tag).Script, line) ?? "something is true";
            return ("waiting", Theme.Waiting, $"at line {line}, until {condition}, checked every {(interval == 1 ? "tick" : $"{interval} ticks")}", line, false);
        }

        if (wakes is null)
        {
            return ("asleep", Theme.Waiting, line > 0 ? $"at line {line}, until something wakes it" : "until something wakes it", line, true);
        }

        int left = wakes.Value - _editor.World.Tick;
        return left > 1 && line > 0
            ? ("asleep", Theme.Waiting, string.Create(
                CultureInfo.InvariantCulture, $"at line {line}, for {(float)left / EngineInfo.TicksPerSecond:0.0} more seconds"), line, false)
            : ("running", Theme.Running, script.Kind == ScriptKind.Continuous && line == 0 ? "every tick" : line > 0 ? $"at line {line}" : "", line, false);
    }

    /// <summary>Each global, with what it is at the moment.</summary>
    private void DrawGlobals(ScriptProgram program)
    {
        if (program.Globals.IsEmpty || !ImGui.BeginTable("globals", 3, ImGuiTableFlags.SizingFixedFit | ImGuiTableFlags.BordersInnerH))
        {
            return;
        }

        ImGui.TableSetupColumn("Value");
        ImGui.TableSetupColumn("Type");
        ImGui.TableSetupColumn("Right now", ImGuiTableColumnFlags.WidthStretch);
        ImGui.TableHeadersRow();
        ScriptSystem scripts = _editor!.World.Scripts;
        for (int i = 0; i < program.Globals.Length; i++)
        {
            ScriptGlobal global = program.Globals[i];
            ScriptValue value = scripts.GetGlobal(i);
            ImGui.TableNextRow();
            ImGui.TableNextColumn();
            if (ImGui.Selectable(global.Name, false, ImGuiSelectableFlags.SpanAllColumns))
            {
                _goToLine = _markedLine = global.Line;
            }

            ImGui.TableNextColumn();
            ImGui.TextDisabled(global.Type == ScriptType.ObjectList ? "object_list" : global.Type.ToString().ToLowerInvariant());
            ImGui.TableNextColumn();
            ImGui.PushStyleColor(ImGuiCol.Text, Theme.CodeNumber);
            ImGui.TextUnformatted(value.Type == ScriptType.Real ? value.AsReal.ToString("0.###", CultureInfo.InvariantCulture)
                : TextScriptOutput.Format(value, scripts.Describe(value)));
            ImGui.PopStyleColor();
        }

        ImGui.EndTable();
    }

    /// <summary>In Properties: the lines of the script that name something, to click.</summary>
    private void DrawScriptUses(PlacedObject placed)
    {
        ImGui.SeparatorText("In the script");
        if (!_editor!.World.Level.ScriptErrors.IsEmpty)
        {
            ImGui.TextDisabled("The script has mistakes, so this cannot be told.");
            return;
        }

        List<int> lines = [.. FindScriptUses().Where(use => use.Placed == placed).Select(use => use.Line).Distinct().Order()];
        if (lines.Count == 0)
        {
            ImGui.TextDisabled("The script does not use it.");
            return;
        }

        ImGui.TextUnformatted("Used on line");
        foreach (int line in lines)
        {
            ImGui.SameLine();
            if (ImGui.GetContentRegionAvail().X < ImGui.CalcTextSize("0000").X)
            {
                ImGui.NewLine();
            }

            if (ImGui.TextLink($"{line}"))
            {
                GoToLine(line);
            }
        }

        ImGui.PushTextWrapPos();
        ImGui.TextDisabled("If you rename or delete it, the scripts stop until the script is changed too.");
        ImGui.PopTextWrapPos();
    }

    private void OpenInEditor(string file)
    {
        try
        {
            using Process? opened = Process.Start(new ProcessStartInfo(file) { UseShellExecute = true });
        }
        catch (Win32Exception exception) when (exception.NativeErrorCode == NoProgramChosen)
        {
            // Windows then asks which program to use, and can be told to remember it.
            try
            {
                using Process? asked = Process.Start(new ProcessStartInfo(file) { UseShellExecute = true, Verb = "openas" });
            }
            catch (Win32Exception problem)
            {
                _log.Add($"{file} could not be opened. {problem.Message}", isError: true);
            }
        }
        catch (Win32Exception exception)
        {
            _log.Add($"{file} could not be opened. {exception.Message}", isError: true);
        }
    }

    private void Say(IEnumerable<EditorMessage> messages)
    {
        foreach (EditorMessage message in messages)
        {
            _log.Add(message.Text, message.IsError);
        }
    }
}
