using System.Numerics;
using Engine.Core.Actors;
using Engine.Core.Editor;
using Engine.Core.Simulation;
using Engine.Core.Tags;
using Hexa.NET.ImGui;

namespace Builder;

/// <summary>
/// The Squads tab: one encounter at a time, with a row for each squad, so that they can be compared.
/// What only one squad needs, such as how it is topped up, is under Properties.
/// </summary>
public sealed partial class BuilderInterface
{
    /// <summary>What firing positions are used for, and the settings that say so while attacking and while defending.</summary>
    private static readonly (string Name, string Help, string Attacking, string Defending)[] PositionUses =
    [
        ("Fight", "Where they fight from.", "attacking", "defending"),
        ("Search", "Where they look from for an enemy they have lost.", "attacking_search", "defending_search"),
        ("Guard", "Where they stand in the guarding states.", "attacking_guard", "defending_guard"),
    ];

    private static readonly string[] StateNames =
    [
        "Stand still", "Sleep", "Stand on guard", "Loop the route", "Route and back",
        "Route, any order", "Route, at random", "Keep to one spot", "Guard one spot",
        "Guard, moving about", "Search", "Flee",
    ];

    private static readonly string[] ConditionNames =
    [
        "(never)", "three quarters of their health is left", "half their health is left", "a quarter of their health is left",
        "anybody is dead", "a quarter are dead", "half are dead", "three quarters are dead", "one is left", "all are dead",
    ];

    /// <summary>Which encounter the tab shows. It stays when something outside every encounter is selected.</summary>
    private int _shownEncounter;
    private int _use;
    private bool _whileDefending;

    /// <summary>The groups lit up in the level, or null while the tab is not in front.</summary>
    private PositionGroups? _litGroups;

    /// <summary>True once the value being dragged or typed has changed, so that all of it is undone at once.</summary>
    private bool _valueHasChanged;

    private static uint FindGroupColor(PositionGroup group) => ((int)group % 8) switch
    {
        0 => 0xFFFFC458,
        1 => 0xFF4AB3F0,
        2 => 0xFFF08BC5,
        3 => 0xFF5AD47B,
        4 => 0xFF8A8AF0,
        5 => 0xFFD0E06E,
        6 => 0xFF60E0E8,
        _ => 0xFFC8C8C8,
    };

    private static PositionGroups ToGroups(PositionGroup group) => (PositionGroups)(1 << (int)group);

    /// <summary>The groups a squad may use, for what is chosen at the top of the tab.</summary>
    private PositionGroups FindUsed(Squad squad) => (_use, _whileDefending) switch
    {
        (0, false) => squad.Attacking,
        (1, false) => squad.AttackingSearch,
        (2, false) => squad.AttackingGuard,
        (0, true) => squad.Defending,
        (1, true) => squad.DefendingSearch,
        _ => squad.DefendingGuard,
    };

    private void DrawSquadsTab()
    {
        if (_editor is null)
        {
            return;
        }

        _shownEncounter = _encounter >= 0 ? _encounter : _shownEncounter;
        DrawEncounterList();
        ImGui.SameLine();
        ImGui.BeginChild("encounter", Vector2.Zero, ImGuiChildFlags.None, ImGuiWindowFlags.HorizontalScrollbar);

        // Adding or removing something above changes the level at once, so look at it afresh.
        TagBlock<Encounter> encounters = ((ScenarioTag)_editor.Document.Slot.Tag).Encounters;
        if (_shownEncounter < encounters.Count)
        {
            DrawEncounter(encounters[_shownEncounter]);
        }
        else
        {
            ImGui.TextDisabled("An encounter is one fight in one place, made of squads. Add one to begin.");
        }

        ImGui.EndChild();
    }

    private void DrawEncounterList()
    {
        TagBlock<Encounter> encounters = ((ScenarioTag)_editor!.Document.Slot.Tag).Encounters;
        _shownEncounter = Math.Clamp(_shownEncounter, 0, Math.Max(encounters.Count - 1, 0));
        ImGui.BeginChild("encounters", Ui.Size(120, 0), ImGuiChildFlags.Borders | ImGuiChildFlags.ResizeX);
        for (int i = 0; i < encounters.Count; i++)
        {
            string name = encounters[i].Name.Length > 0 ? encounters[i].Name : $"encounter {i + 1}";
            if (ImGui.Selectable($"{name}###{i}", i == _shownEncounter))
            {
                _shownEncounter = i;
                Choose(-1);
            }

            ImGui.SetItemTooltip($"{encounters[i].Squads.Count} squads, {encounters[i].Squads.Sum(squad => squad.FindSize(Difficulty.Normal))} placed");
        }

        if (ImGui.Button("New encounter", new Vector2(-1, 0)))
        {
            AddGroup(-1);
            _shownEncounter = _encounter >= 0 ? _encounter : _shownEncounter;
        }

        ImGui.EndChild();
    }

    /// <summary>Works on a squad of the encounter shown, or on the encounter itself, and shows it under Properties.</summary>
    private void Choose(int squad)
    {
        _editor!.Selection = _shownSelection = null;
        WorkOn(_shownEncounter, squad);
        _isNewGroup = true;
    }

    private void DrawEncounter(Encounter encounter)
    {
        List<(int Squad, string Note)> notes = [.. LevelEditor.FindSquadNotes(encounter)];
        DrawEncounterSettings(encounter);
        DrawSquadTable(encounter, notes);
        if (ImGui.Button("New squad"))
        {
            AddGroup(_shownEncounter);
            return;
        }

        ImGui.SameLine();
        if (ImGui.Button("New platoon"))
        {
            if (_editor!.AddPlatoon(_shownEncounter) < 0)
            {
                _log.Add("There is no room for another.", isError: true);
            }

            return;
        }

        ImGui.SetItemTooltip("Squads that change together as the fight goes: they can switch to defending, or fall back.");
        for (int i = 0; i < encounter.Platoons.Count; i++)
        {
            ImGui.PushID(i);
            bool isRemoved = DrawPlatoon(encounter, i);
            ImGui.PopID();
            if (isRemoved)
            {
                break;
            }
        }

        foreach ((int squad, string note) in notes)
        {
            ImGui.TextColored(Theme.Warning, $"{LevelEditor.DescribeSquad(encounter.Squads[squad], squad)} {note}.");
        }
    }

    private void DrawEncounterSettings(Encounter encounter)
    {
        Label("Side", isFirst: true);
        if (Pick("team", (int)encounter.TeamIndex, Enum.GetValues<Team>().Length, Ui.Size(110),
            i => i == 0 ? "By character" : ((Team)i).ToString()) is int team)
        {
            _editor!.SetEncounter(_shownEncounter, "team_index", (Team)team);
        }

        Label("Lost enemies");
        if (Pick("search", (int)encounter.SearchBehavior, Enum.GetValues<SearchBehavior>().Length, Ui.Size(125),
            i => i switch { 0 => "Search", 1 => "Never search", _ => "Search for longer" }) is int search)
        {
            _editor!.SetEncounter(_shownEncounter, "search_behavior", (SearchBehavior)search);
        }

        Label("Positions to");
        for (int i = 0; i < PositionUses.Length; i++)
        {
            ImGui.SameLine(0, Ui.Size(4));
            if (Theme.Toggle(PositionUses[i].Name, _use == i))
            {
                _use = i;
            }

            ImGui.SetItemTooltip(PositionUses[i].Help);
        }

        Label("while");
        ImGui.SameLine(0, Ui.Size(4));
        if (Theme.Toggle("Attacking", !_whileDefending))
        {
            _whileDefending = false;
        }

        ImGui.SameLine(0, Ui.Size(4));
        if (Theme.Toggle("Defending", _whileDefending))
        {
            _whileDefending = true;
        }

        ImGui.SetItemTooltip("Squads attack until a platoon or a script tells them to defend.");

        static void Label(string text, bool isFirst = false)
        {
            if (!isFirst)
            {
                ImGui.SameLine(0, Ui.Size(16));
            }

            ImGui.AlignTextToFramePadding();
            ImGui.TextDisabled(text);
            ImGui.SameLine();
        }
    }

    private void DrawSquadTable(Encounter encounter, List<(int Squad, string Note)> notes)
    {
        // A column for each group that has positions, or that a squad names.
        var counts = new int[Enum.GetValues<PositionGroup>().Length];
        foreach (FiringPosition position in encounter.FiringPositions)
        {
            counts[(int)position.GroupIndex]++;
        }

        PositionGroups named = PositionGroups.None;
        foreach (Squad squad in encounter.Squads)
        {
            named |= squad.Attacking | squad.AttackingSearch | squad.AttackingGuard
                | squad.Defending | squad.DefendingSearch | squad.DefendingGuard;
        }

        PositionGroup[] groups = [.. Enum.GetValues<PositionGroup>().Where(group => counts[(int)group] > 0 || (named & ToGroups(group)) != 0)];
        PositionGroups hovered = PositionGroups.None;
        const ImGuiTableFlags Flags = ImGuiTableFlags.SizingFixedFit | ImGuiTableFlags.BordersInnerH | ImGuiTableFlags.NoHostExtendX;

        // As wide as its columns need. The panel scrolls sideways if that is more than there is.
        if (!ImGui.BeginTable("squads", groups.Length + 9, Flags, Ui.Size(750 + (groups.Length * 32), 0)))
        {
            return;
        }

        float width = Ui.Size(24);
        Header("Squad", "Click one to see all its settings under Properties.");
        Header("Who", "What they are. One of them can be something else: see their starting locations.");
        Header("Count", "How many are placed. Drag it, or double-click to type. The + places one more in the level.");
        Header("Starts by", "What they do when they are placed.");
        Header("After a fight", "What they do once they have lost every enemy.");
        foreach (PositionGroup group in groups)
        {
            ImGui.TableNextColumn();
            ImGui.PushStyleColor(ImGuiCol.Text, FindGroupColor(group));
            if (ImGui.Button($"{group}##head", new Vector2(width, 0)))
            {
                PlacePositions(group);
            }

            ImGui.PopStyleColor();
            hovered |= ImGui.IsItemHovered() ? ToGroups(group) : PositionGroups.None;
            ImGui.SetItemTooltip($"{counts[(int)group]} positions. Click to place more.");
        }

        ImGui.TableNextColumn();
        PositionGroup? free = Enum.GetValues<PositionGroup>().Cast<PositionGroup?>().FirstOrDefault(group => !groups.Contains(group!.Value));
        ImGui.BeginDisabled(free is null);
        if (ImGui.Button("+##head", new Vector2(width, 0)) && free is PositionGroup next)
        {
            PlacePositions(next);
        }

        ImGui.EndDisabled();
        ImGui.SetItemTooltip("Place firing positions in a new group.");
        Header("Platoon", "The platoon it is in. Platoons are listed under this table.");
        Header("Falls back to", "The squad its members join when its platoon falls back.");
        Header("Route", "How many move positions it has: places to walk between. Click to add more.");
        for (int i = 0; i < encounter.Squads.Count; i++)
        {
            ImGui.PushID(i);
            DrawSquadRow(encounter, i, groups, notes, ref hovered);
            ImGui.PopID();
        }

        ImGui.EndTable();

        // The level lights up the group under the mouse, or those the chosen squad uses, or all of them.
        bool hasSquad = _encounter == _shownEncounter && _squad >= 0 && _squad < encounter.Squads.Count;
        _litGroups = hovered != PositionGroups.None ? hovered : hasSquad ? FindUsed(encounter.Squads[_squad]) : (PositionGroups)(-1);

        static void Header(string text, string help)
        {
            ImGui.TableNextColumn();
            ImGui.AlignTextToFramePadding();
            ImGui.TextDisabled(text);
            ImGui.SetItemTooltip(help);
        }
    }

    private void DrawSquadRow(
        Encounter encounter, int index, PositionGroup[] groups, List<(int Squad, string Note)> notes, ref PositionGroups hovered)
    {
        Squad squad = encounter.Squads[index];
        ImGui.TableNextRow();
        if (_encounter == _shownEncounter && _squad == index)
        {
            ImGui.TableSetBgColor(ImGuiTableBgTarget.RowBg0, ImGui.GetColorU32(ImGuiCol.Header));
        }

        ImGui.TableNextColumn();
        ImGui.AlignTextToFramePadding();
        string name = LevelEditor.DescribeSquad(squad, index);
        List<string> doubts = [.. notes.Where(note => note.Squad == index).Select(note => $"{name} {note.Note}.")];
        if (doubts.Count > 0)
        {
            ImGui.PushStyleColor(ImGuiCol.Text, Theme.Warning);
        }

        if (ImGui.Selectable($"{name}###name", false, ImGuiSelectableFlags.None, new Vector2(MathF.Max(ImGui.CalcTextSize(name).X, Ui.Size(60)), 0)))
        {
            Choose(index);
        }

        if (doubts.Count > 0)
        {
            ImGui.PopStyleColor();
            ImGui.SetItemTooltip(string.Join('\n', doubts));
        }

        ImGui.TableNextColumn();
        TagSlot? actor = _editor!.FindSquadActor(squad);
        ImGui.SetNextItemWidth(Ui.Size(90));
        if (ImGui.BeginCombo("##who", actor is null ? "(nobody yet)" : NameTag(actor.Path), ImGuiComboFlags.NoArrowButton))
        {
            foreach (string path in _paths.Where(path => path.EndsWith(ActorType, StringComparison.Ordinal)))
            {
                if (ImGui.Selectable($"{NameTag(path)}###{path}", path == actor?.Path))
                {
                    Choose(index);
                    Report(_workspace.Library.Load(path) is { State: TagState.Loaded } what
                        ? _editor.SetSquadActor(_shownEncounter, index, what) : $"{path} could not be loaded.");
                }
            }

            ImGui.EndCombo();
        }

        ImGui.TableNextColumn();
        int count = squad.Count;
        ImGui.SetNextItemWidth(Ui.Size(36));
        bool isChanged = ImGui.DragInt("##count", ref count, 0.1f, 0, GameState.MaxSquadSize, "%d", ImGuiSliderFlags.AlwaysClamp);
        bool continues = Continues(isChanged);
        if (isChanged)
        {
            Choose(index);
            Set("count", count, continues);
        }

        ImGui.SetItemTooltip(squad.Count == 0 ? "Nobody is placed. A squad like this is somewhere for others to fall back to."
            : squad.InsaneCount >= 0 ? $"{squad.InsaneCount} on impossible." : "The same at every difficulty.");
        ImGui.SameLine(0, Ui.Size(2));
        ImGui.BeginDisabled(actor is null);
        if (ImGui.Button("+##member"))
        {
            Choose(index);
            StartPlacing(actor!.Path);
        }

        ImGui.EndDisabled();
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
        {
            ImGui.SetTooltip(actor is null ? "Choose who they are first." : "Place one more: click in the level.");
        }

        ImGui.TableNextColumn();
        if (Pick("starts", (int)squad.InitialState, StateNames.Length, Ui.Size(112), i => StateNames[i], isCell: true) is int starts)
        {
            Choose(index);
            Set("initial_state", (SquadState)starts);
        }

        ImGui.TableNextColumn();
        if (Pick("returns", (int)squad.ReturnState, StateNames.Length, Ui.Size(112), i => i == 0 ? "Carry on" : StateNames[i], isCell: true) is int returns)
        {
            Choose(index);
            Set("return_state", (SquadState)returns);
        }

        PositionGroups used = FindUsed(squad);
        foreach (PositionGroup group in groups)
        {
            ImGui.TableNextColumn();
            bool isUsed = (used & ToGroups(group)) != 0;
            uint color = isUsed ? FindGroupColor(group) : ImGui.GetColorU32(ImGuiCol.FrameBg);
            ImGui.PushStyleColor(ImGuiCol.Button, color);
            ImGui.PushStyleColor(ImGuiCol.ButtonHovered, isUsed ? color : ImGui.GetColorU32(ImGuiCol.ButtonHovered));
            ImGui.PushStyleColor(ImGuiCol.Text, 0xFF141110);
            if (ImGui.Button($"{(isUsed ? group.ToString() : "")}###{group}", new Vector2(Ui.Size(24), 0)))
            {
                Choose(index);
                (_, _, string attacking, string defending) = PositionUses[_use];
                Set(_whileDefending ? defending : attacking, used ^ ToGroups(group));
            }

            ImGui.PopStyleColor(3);
            hovered |= ImGui.IsItemHovered() ? ToGroups(group) : PositionGroups.None;
            ImGui.SetItemTooltip($"{name} {(isUsed ? "uses" : "does not use")} {group} to {PositionUses[_use].Name.ToLowerInvariant()} "
                + $"while {(_whileDefending ? "defending" : "attacking")}. Click to change.");
        }

        ImGui.TableNextColumn();
        ImGui.TableNextColumn();
        if (Pick("platoon", squad.Platoon, encounter.Platoons.Count, Ui.Size(72), i => NamePlatoon(encounter, i), "None", isCell: true) is int platoon)
        {
            Choose(index);
            Set("platoon", platoon);
        }

        ImGui.TableNextColumn();
        if (Pick("falls back", squad.ManeuverToSquad, encounter.Squads.Count, Ui.Size(72),
            i => LevelEditor.DescribeSquad(encounter.Squads[i], i), "Nowhere", except: index, isCell: true) is int to)
        {
            Choose(index);
            Set("maneuver_to_squad", to);
        }

        ImGui.TableNextColumn();
        if (ImGui.Button($"{squad.MovePositions.Count} +###route"))
        {
            Choose(index);
            StartPlacing(MovePosition);
        }

        ImGui.SetItemTooltip("Add move positions: click along the ground, in the order they walk.");

        void Set(string setting, object value, bool continues = false) => _editor.SetSquad(_shownEncounter, index, setting, value, continues);
    }

    /// <summary>One platoon, as sentences.</summary>
    /// <returns>True if it was removed.</returns>
    private bool DrawPlatoon(Encounter encounter, int index)
    {
        Platoon platoon = encounter.Platoons[index];
        ImGui.Separator();
        string name = platoon.Name;
        ImGui.SetNextItemWidth(Ui.Size(110));
        bool isChanged = ImGui.InputTextWithHint("##name", $"platoon {index + 1}", ref name, 64);
        bool continues = Continues(isChanged);
        if (isChanged)
        {
            Set("name", name, continues);
        }

        ImGui.SameLine();
        List<string> members = [];
        for (int i = 0; i < encounter.Squads.Count; i++)
        {
            if (encounter.Squads[i].Platoon == index)
            {
                members.Add(LevelEditor.DescribeSquad(encounter.Squads[i], i));
            }
        }

        ImGui.TextDisabled(members.Count > 0 ? string.Join(", ", members) : "no squads yet: choose it in their Platoon column");
        DrawFlag("Starts out defending", PlatoonFlags.StartInDefendingState);
        DrawFlag("Runs when falling back, without stopping to fight", PlatoonFlags.FleeWhenManeuvering);
        ImGui.SameLine(0, Ui.Size(16));
        if (ImGui.Button("Remove"))
        {
            _editor!.DeletePlatoon(_shownEncounter, index);
            return true;
        }

        DrawEvent("switches between attacking and defending", "change_attacking_defending_state_when", platoon.ChangeAttackingDefendingStateWhen,
            "happens_to", platoon.HappensTo);
        DrawEvent("falls back", "maneuver_when", platoon.ManeuverWhen, "maneuver_happens_to", platoon.ManeuverHappensTo);
        return false;

        void Set(string setting, object value, bool continues = false) =>
            _editor!.SetPlatoon(_shownEncounter, index, setting, value, continues);

        void DrawFlag(string label, PlatoonFlags flag)
        {
            ImGui.SameLine(0, Ui.Size(16));
            bool isOn = (platoon.Flags & flag) != 0;
            if (ImGui.Checkbox(label, ref isOn))
            {
                Set("flags", platoon.Flags ^ flag);
            }
        }

        void DrawEvent(string what, string whenSetting, PlatoonCondition when, string whoSetting, int who)
        {
            ImGui.PushID(whenSetting);
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted("When");
            ImGui.SameLine();
            if (Pick("when", (int)when, ConditionNames.Length, Ui.Size(250), i => ConditionNames[i]) is int condition)
            {
                Set(whenSetting, (PlatoonCondition)condition);
            }

            if (when != PlatoonCondition.Never)
            {
                ImGui.SameLine();
                if (Pick("who", who, encounter.Platoons.Count, Ui.Size(130), i => NamePlatoon(encounter, i), "this platoon", except: index) is int target)
                {
                    Set(whoSetting, target);
                }
            }

            ImGui.SameLine();
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted(when == PlatoonCondition.Never ? $"it {what}." : $"{what}.");
            ImGui.PopID();
        }
    }

    private void PlacePositions(PositionGroup group)
    {
        // Keep the squad that is chosen, if it is one of these: its use of the group can be ticked next.
        Choose(_encounter == _shownEncounter ? _squad : -1);
        _group = group;
        StartPlacing(FiringPosition);
    }

    /// <summary>A list to pick from. Returns what was picked, or null if nothing was.</summary>
    /// <param name="none">What to call -1, or null if one has to be picked.</param>
    /// <param name="except">One to leave out.</param>
    /// <param name="isCell">True in a table, where there is no room for an arrow.</param>
    private static int? Pick(string id, int value, int count, float width, Func<int, string> describe, string? none = null, int except = -1, bool isCell = false)
    {
        int? picked = null;
        ImGui.SetNextItemWidth(width);
        string shown = value >= 0 && value < count ? describe(value) : value < 0 && none is not null ? none : $"{value}?";
        if (ImGui.BeginCombo($"##{id}", shown, isCell ? ImGuiComboFlags.NoArrowButton : ImGuiComboFlags.None))
        {
            for (int i = none is null ? 0 : -1; i < count; i++)
            {
                if ((i < 0 || i != except) && ImGui.Selectable($"{(i < 0 ? none : describe(i))}###{i}", i == value))
                {
                    picked = i;
                }
            }

            ImGui.EndCombo();
        }

        return picked;
    }

    /// <summary>Call right after something that is dragged or typed in. True if a change to it carries on from one before.</summary>
    private bool Continues(bool isChanged)
    {
        _valueHasChanged &= !ImGui.IsItemActivated();
        bool continues = _valueHasChanged;
        _valueHasChanged |= isChanged;
        return continues;
    }

    private static string NamePlatoon(Encounter encounter, int index) =>
        encounter.Platoons[index].Name.Length > 0 ? encounter.Platoons[index].Name : $"platoon {index + 1}";

    /// <summary>Two kinds of character can both have a sergeant, so the folder is given too when it says more.</summary>
    private static string NameTag(string path)
    {
        string name = Path.GetFileNameWithoutExtension(path);
        string folder = Path.GetFileName(Path.GetDirectoryName(path)) ?? "";
        return folder.Length == 0 || name.StartsWith(folder, StringComparison.Ordinal) ? name : $"{folder} {name}";
    }
}
