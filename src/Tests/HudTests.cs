using System.Numerics;
using Engine.Core.Importing;
using Engine.Core.Objects;
using Engine.Core.Simulation;
using Engine.Core.Tags;
using Engine.Core.Tags.Editing;

namespace Tests;

/// <summary>
/// The part of the display that scripts control: what is hidden, help and objective
/// text, the timer, markers on places, and what the player has done with the
/// controls. The level is a floor with a player, a crate, a flag and two messages.
/// </summary>
public sealed class HudTests : IDisposable
{
    private const string Player = "(list_get (players) 0)";

    private readonly TestLevel _level = new();

    public HudTests()
    {
        _level.Write("player.biped", """{ "tag": "biped", "version": 1 }""");
        _level.Write("gun.weapon", """{ "tag": "weapon", "version": 3 }""");
        _level.AddFloor();
        _level.SetPlayer("player.biped", new Vector3(0, 0, 6));
        _level.Place("crates", "box.crate", new Vector3(2, 0.5f, 5), "box");
        AddTo("cutscene_flags", ("name", "far"), ("position", new Vector3(6, 1, -2)));
        AddTo("hud_messages", ("name", "go"), ("text", "Reach the far door"));
        AddTo("hud_messages", ("name", "hint"), ("text", "Press E to pick up a weapon"));
    }

    public void Dispose() => _level.Dispose();

    private void AddTo(string blockName, params (string Field, object Value)[] values)
    {
        TagField field = _level.Field(blockName);
        TagStruct element = field.Element!.Create();
        foreach ((string name, object value) in values)
        {
            element = TagEdits.Set(field.Element, element, name, value);
        }

        var block = (ITagBlock)field.Get(_level.Document.Slot.Tag);
        _level.Set(blockName, TagEdits.Insert(field, block, block.Count, element));
    }

    private static void Run(World world, string source) => Assert.Null(world.Evaluate(source).Error);

    private static bool IsTrue(World world, string source)
    {
        Engine.Core.Scripting.ScriptEvaluation result = world.Evaluate(source);
        Assert.Null(result.Error);
        return result.Value.AsBoolean;
    }

    private static void Step(World world, int ticks = 1, Vector2 move = default, float yaw = 0, float pitch = 0, PlayerButtons buttons = PlayerButtons.None)
    {
        for (int i = 0; i < ticks; i++)
        {
            world.Update(PlayerInput.From(move, yaw, pitch, buttons));
        }
    }

    private static int CountNavpoints(World world)
    {
        int count = 0;
        foreach (NavpointData navpoint in world.Hud.Navpoints)
        {
            count += navpoint.IsUsed;
        }

        return count;
    }

    // ---- Text and parts ----

    [Fact]
    public void Text_IsShownByName()
    {
        World world = _level.Start();
        Assert.Null(world.Hud.HelpText);
        Assert.Null(world.Hud.Objective);

        // Help text waits to be shown, as in Halo.
        Run(world, "(hud_set_help_text hint)");
        Assert.Null(world.Hud.HelpText);
        Run(world, "(show_hud_help_text true)");
        Assert.Equal("Press E to pick up a weapon", world.Hud.HelpText);
        Run(world, "(show_hud_help_text false)");
        Assert.Null(world.Hud.HelpText);

        Step(world, 5);
        Run(world, "(hud_set_objective_text go)");
        Assert.Equal(("Reach the far door", 5), (world.Hud.Objective, world.Hud.ObjectiveStart));
        Assert.Contains("no message called 'nothing'", world.Evaluate("(hud_set_help_text nothing)").Error);
    }

    [Fact]
    public void Parts_CanBeHidden()
    {
        World world = _level.Start();
        Assert.True(world.Hud.IsShown && world.Hud.IsHealthShown && world.Hud.IsShieldShown && world.Hud.IsCrosshairShown);
        Assert.False(IsTrue(world, "(show_hud false)"));
        Run(world, "(hud_show_health false)");
        Run(world, "(hud_show_shield false)");
        Run(world, "(hud_show_crosshair false)");
        Assert.False(world.Hud.IsShown || world.Hud.IsHealthShown || world.Hud.IsShieldShown || world.Hud.IsCrosshairShown);
        Assert.True(IsTrue(world, "(show_hud true)"));
        Run(world, "(hud_show_shield true)");
        Assert.True(world.Hud.IsShown && world.Hud.IsShieldShown && !world.Hud.IsHealthShown);
    }

    [Fact]
    public void TheTimer_CountsDownToNothing()
    {
        World world = _level.Start();
        Assert.False(world.Hud.IsTimerShown);
        Run(world, "(hud_set_timer_time 0 2)");
        Run(world, "(hud_set_timer_warning_time 0 1)");
        Assert.True(world.Hud.IsTimerShown);
        Step(world, 30);
        Assert.Equal((90, false), (world.Hud.TimerTicks, world.Hud.IsTimerLow));
        Step(world, 31);
        Assert.Equal((59, true), (world.Hud.TimerTicks, world.Hud.IsTimerLow));

        Run(world, "(pause_hud_timer true)");
        Step(world, 30);
        Assert.Equal(59, world.Evaluate("(hud_get_timer_ticks)").Value.AsInteger);
        Run(world, "(pause_hud_timer false)");
        Step(world, 100);
        Assert.Equal(0, world.Hud.TimerTicks);
        Assert.True(IsTrue(world, "(<= (hud_get_timer_ticks) 0)"));

        // Hidden, it still counts; and a minute is 3,600 ticks.
        Run(world, "(hud_set_timer_time 1 30)");
        Run(world, "(show_hud_timer false)");
        Step(world, 10);
        Assert.Equal((5390, false), (world.Hud.TimerTicks, world.Hud.IsTimerShown));
    }

    // ---- Markers ----

    [Fact]
    public void AMarker_SitsOnAFlagOrAnObject()
    {
        World world = _level.Start();
        Run(world, $"(activate_nav_point_flag default {Player} far 0.5)");
        Assert.Equal(1, CountNavpoints(world));
        Assert.Equal(new Vector3(6, 1.5f, -2), world.Hud.FindPlace(world.Hud.Navpoints[0]));

        // Asking again for the same flag changes the marker that is there.
        Run(world, $"(activate_nav_point_flag default {Player} far 2)");
        Assert.Equal(1, CountNavpoints(world));
        Assert.Equal(new Vector3(6, 3, -2), world.Hud.FindPlace(world.Hud.Navpoints[0]));

        Run(world, $"(activate_nav_point_object default {Player} box 1)");
        Assert.Equal(2, CountNavpoints(world));
        Vector3 box = _level.Find(world, "box").Position;
        Assert.Equal(box + Vector3.UnitY, world.Hud.FindPlace(world.Hud.Navpoints[1]));

        // It goes when the object does, or when a script takes it off.
        Run(world, "(object_destroy box)");
        Step(world);
        Assert.Equal(1, CountNavpoints(world));
        Run(world, $"(deactivate_nav_point_flag {Player} far)");
        Assert.Equal(0, CountNavpoints(world));
    }

    [Fact]
    public void AMarker_IsOnlyForAPlayer_AndThereAreOnlySoMany()
    {
        for (int i = 0; i <= GameState.MaxNavpoints; i++)
        {
            AddTo("cutscene_flags", ("name", $"spot{i}"), ("position", new Vector3(i, 1, 0)));
        }

        World world = _level.Start();
        Run(world, "(activate_nav_point_flag default box far 0)");
        Assert.Equal(0, CountNavpoints(world));
        Assert.Contains("not a player", _level.Log.ToString());

        for (int i = 0; i <= GameState.MaxNavpoints; i++)
        {
            Run(world, $"(activate_nav_point_flag default {Player} spot{i} 0)");
        }

        Assert.Equal(GameState.MaxNavpoints, CountNavpoints(world));
        Assert.Contains("16 markers are showing already", _level.Log.ToString());
    }

    [Fact]
    public void KindsOfMarker_ComeFromGlobals_BesidesTheDefault()
    {
        _level.Write("game.globals", """
            { "tag": "globals", "version": 1, "navpoints": [ { "name": "red", "color": [1, 0, 0] } ] }
            """);
        _level.Set("globals", _level.Field("globals").MakeReference(_level.FindTag("game.globals")));
        World world = _level.Start();
        Run(world, $"(activate_nav_point_flag red {Player} far 0)");
        Assert.Equal(1, world.Hud.Navpoints[0].Kind);
        Assert.Equal(new TagColor(1, 0, 0), world.Level.Navpoints[1]);
        Assert.Contains("no kind of navpoint called 'blue'", world.Evaluate($"(activate_nav_point_flag blue {Player} far 0)").Error);

        _level.Write("bad.globals", """
            { "tag": "globals", "version": 1, "navpoints": [ { "name": "default" }, { "name": "red" }, { "name": "red" } ] }
            """);
        List<TagIssue> issues = TagValidator.Validate(_level.FindTag("bad.globals"));
        Assert.Contains(issues, issue => issue.IsError && issue.Field == "navpoints[0].name");
        Assert.Contains(issues, issue => issue.IsError && issue.Field == "navpoints[2].name");
    }

    // ---- The controls ----

    [Fact]
    public void WhatThePlayerHasDone_IsRememberedUntilItIsCleared()
    {
        World world = _level.Start();
        Step(world);
        Assert.False(IsTrue(world, "(player_action_test_jump)"));
        Step(world, buttons: PlayerButtons.Jump | PlayerButtons.Fire);
        Step(world, buttons: PlayerButtons.Grenade | PlayerButtons.PickUp);
        Assert.True(IsTrue(world, "(and (player_action_test_jump) (player_action_test_primary_trigger))"));
        Assert.True(IsTrue(world, "(and (player_action_test_grenade_trigger) (player_action_test_action))"));
        Run(world, "(player_action_test_reset)");
        Assert.False(IsTrue(world, "(or (player_action_test_jump) (player_action_test_action))"));
    }

    [Fact]
    public void Looking_IsMeasuredFromWhereThePlayerLookedWhenItWasCleared()
    {
        World world = _level.Start();
        Step(world);
        Step(world, yaw: 0.05f);
        Assert.False(IsTrue(world, "(player_action_test_look_relative_left)"));
        Step(world, yaw: 0.2f);
        Assert.True(IsTrue(world, "(player_action_test_look_relative_left)"));
        Assert.False(IsTrue(world, "(player_action_test_look_relative_right)"));

        // Cleared while looking left: staying there is not looking left again.
        Run(world, "(player_action_test_reset)");
        Step(world, yaw: 0.2f);
        Assert.False(IsTrue(world, "(player_action_test_look_relative_left)"));
        Step(world, yaw: 0.05f);
        Step(world, yaw: 0.35f);
        Step(world, yaw: 0.2f, pitch: 0.3f);
        Assert.False(IsTrue(world, "(player_action_test_look_relative_all_directions)"));
        Step(world, yaw: 0.2f, pitch: -0.3f);
        Assert.True(IsTrue(world, "(and (player_action_test_look_relative_up) (player_action_test_look_relative_down))"));
        Assert.True(IsTrue(world, "(player_action_test_look_relative_all_directions)"));
    }

    [Fact]
    public void Moving_CountsEachWay()
    {
        World world = _level.Start();
        Step(world, move: new Vector2(0, 1));
        Step(world, move: new Vector2(0, -1));
        Step(world, move: new Vector2(1, 0));
        Assert.False(IsTrue(world, "(player_action_test_move_relative_all_directions)"));
        Step(world, move: new Vector2(-1, 0));
        Assert.True(IsTrue(world, "(player_action_test_move_relative_all_directions)"));
    }

    [Fact]
    public void ThePrompt_IsWhatThePickUpButtonWouldDo()
    {
        _level.Place("weapons", "gun.weapon", new Vector3(0.6f, 0.3f, 6), "gun");
        _level.Place("weapons", "gun.weapon", new Vector3(20, 0.3f, 6), "far_gun");
        World world = _level.Start();
        DatumHandle gun = _level.FindHandle(world, "gun");
        Assert.True(world.Hud.ActionWeapon.IsNone);
        Step(world);
        Assert.Equal(gun, world.Hud.ActionWeapon);

        // Pressing it takes that weapon, and then there is nothing left in reach.
        Step(world, buttons: PlayerButtons.PickUp);
        Assert.Equal(gun, world.Bipeds.Get(world.Player.Biped).Weapon);
        Assert.True(world.Hud.ActionWeapon.IsNone);
        Step(world, 3);
        Assert.True(world.Hud.ActionWeapon.IsNone);
    }

    // ---- Laws 2 and 8 ----

    [Fact]
    public void TheDisplay_GoesWithASnapshot()
    {
        World world = _level.Start();
        Run(world, "(hud_set_objective_text go)");
        Run(world, $"(activate_nav_point_flag default {Player} far 1)");
        Step(world, 3);
        var snapshot = new byte[world.SnapshotSize];
        world.Save(snapshot);
        ulong checksum = world.Checksum();

        Run(world, "(show_hud false)");
        Run(world, "(hud_set_timer_time 1 0)");
        Run(world, $"(deactivate_nav_point_flag {Player} far)");
        Step(world, 3, buttons: PlayerButtons.Jump);
        Assert.NotEqual(checksum, world.Checksum());

        Assert.True(world.TryRestore(snapshot));
        Assert.Equal(checksum, world.Checksum());
        Assert.True(world.Hud.IsShown && !world.Hud.IsTimerShown);
        Assert.Equal(1, CountNavpoints(world));
        Assert.False(IsTrue(world, "(player_action_test_jump)"));
    }

    [Fact]
    public void AScript_CanRunTheDisplay_AndPutsItBackWhenTheLevelStartsAgain()
    {
        _level.Set("script", """
            (script startup lesson
              (hud_set_help_text hint)
              (show_hud_help_text true)
              (sleep_until (player_action_test_jump) 5)
              (show_hud_help_text false)
              (hud_set_objective_text go))
            """);
        World world = _level.Start();
        Step(world, 10);
        Assert.Equal("Press E to pick up a weapon", world.Hud.HelpText);
        Assert.Null(world.Hud.Objective);
        Step(world, buttons: PlayerButtons.Jump);
        Step(world, 40);
        Assert.Null(world.Hud.HelpText);
        Assert.Equal("Reach the far door", world.Hud.Objective);

        world.Reset(0);
        Assert.Null(world.Hud.Objective);
        Assert.False(IsTrue(world, "(player_action_test_jump)"));
    }

    [Fact]
    public void RunningTheDisplay_DoesNotAllocate()
    {
        World world = _level.Start();
        Run(world, "(hud_set_timer_time 59 0)");
        Run(world, $"(activate_nav_point_object default {Player} box 1)");
        Run(world, $"(activate_nav_point_flag default {Player} far 1)");
        int tick = 0;
        SteadyState.AssertNoAllocation(() =>
        {
            for (int i = 0; i < 30; i++)
            {
                tick++;
                world.Update(PlayerInput.From(new Vector2(MathF.Sin(tick * 0.1f), 0), tick * 0.01f, 0, PlayerButtons.None));
                Assert.True(world.Hud.FindPlace(world.Hud.Navpoints[0]).HasValue);
            }
        });
    }

    // ---- The messages file ----

    [Fact]
    public void ImportingAScript_TakesTheMessagesFileBesideIt()
    {
        _level.Document.Save();
        var library = new TagLibrary(_level.Folder, TagTypes.Engine);
        string folder = Directory.CreateTempSubdirectory("ring-messages-").FullName;
        try
        {
            string script = Path.Combine(folder, "level.rsc");
            string messages = Path.Combine(folder, "level.messages");
            File.WriteAllText(script, "(script startup a (hud_set_objective_text find_key))");

            // With no messages file, the level's own are kept, and the script cannot name one it lacks.
            Assert.Contains("no message called 'find_key'",
                Assert.Throws<ImportException>(() => Importer.ImportScript(library, script, "level", "level.rsc")).Message);

            File.WriteAllText(messages, "; what the player is told\n\nfind_key = Find the key = it is upstairs\n  hint=Look up\n");
            Importer.ImportScript(library, script, "level", "level.rsc");
            var scenario = (ScenarioTag)new TagLibrary(_level.Folder, TagTypes.Engine).Load("level.scenario")!.Tag;
            Assert.Equal(
                [("find_key", "Find the key = it is upstairs"), ("hint", "Look up")],
                scenario.HudMessages.Select(line => (line.Name, line.Text)));

            File.WriteAllText(messages, "find_key = Find the key\njust some words\n");
            Assert.Contains("Line 2", Assert.Throws<ImportException>(() => Importer.ImportScript(library, script, "level", "level.rsc")).Message);
            File.WriteAllText(messages, "find_key = Find the key\nfind_key = Find it again\n");
            Assert.Contains("already called 'find_key'",
                Assert.Throws<ImportException>(() => Importer.ImportScript(library, script, "level", "level.rsc")).Message);

            // Nothing was written by the two that failed.
            scenario = (ScenarioTag)new TagLibrary(_level.Folder, TagTypes.Engine).Load("level.scenario")!.Tag;
            Assert.Equal(2, scenario.HudMessages.Count);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
