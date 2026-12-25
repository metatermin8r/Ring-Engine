using System.Numerics;
using Engine.Core.Importing;
using Engine.Core.Objects;
using Engine.Core.Scripting;
using Engine.Core.Simulation;
using Engine.Core.Tags;
using Engine.Core.Tags.Editing;

namespace Tests;

/// <summary>
/// Ground that slides, slows and hurts, done Halo's two ways. What a surface is made
/// of changes how it holds a vehicle, by five scales in the globals. And a script
/// hurts whatever is in a place, which is how Halo makes lava.
/// </summary>
public sealed class GroundTests : IDisposable
{
    private const string Buggy = """
        {
          "tag": "vehicle", "version": 1, "size": [2.2, 1.1, 4.2], "mass": 1400,
          "mass_points": [
            { "name": "front left", "flags": ["powered", "front_turning"], "position": [-1, -0.45, -1.45], "radius": 0.4 },
            { "name": "front right", "flags": ["powered", "front_turning"], "position": [1, -0.45, -1.45], "radius": 0.4 },
            { "name": "rear left", "flags": ["powered", "rear_turning"], "position": [-1, -0.45, 1.45], "radius": 0.4 },
            { "name": "rear right", "flags": ["powered", "rear_turning"], "position": [1, -0.45, 1.45], "radius": 0.4 }],
          "seats": [ { "label": "driver", "type": "driver", "position": [-0.5, 0.5, 0.2] } ]
        }
        """;

    private readonly TestLevel _level = new();

    public GroundTests()
    {
        _level.Write("buggy.vehicle", Buggy);
        _level.Write("player.biped", """{ "tag": "biped", "version": 1, "health": 100, "shield": 0 }""");
        _level.Write("guard.biped", """{ "tag": "biped", "version": 1, "default_team": "enemy", "health": 100, "shield": 0 }""");
        _level.Write("box.crate", """{ "tag": "crate", "version": 1, "health": 25 }""");
        foreach (string material in (string[])["stone", "wood", "ice", "sand"])
        {
            _level.Write($"{material}.scenery", $$"""{ "tag": "scenery", "version": 1, "size": [100, 1, 100], "material_type": "{{material}}" }""");
        }

        // Ice has a fifth of the grip and needs flatter ground. Sand is softer, settles sooner and grips a little less. Nothing is said of wood.
        _level.Write("game.globals", """
            {
              "tag": "globals", "version": 1,
              "materials": [
                { "material": "ice", "ground_friction_scale": 0.2, "ground_friction_normal_k1_scale": 1.25, "ground_friction_normal_k0_scale": 1.25 },
                { "material": "sand", "ground_friction_scale": 0.7, "ground_depth_scale": 1.6, "ground_damp_fraction_scale": 1.6 }
              ]
            }
            """);
        _level.Set("globals", _level.Field("globals").MakeReference(_level.FindTag("game.globals")));

        // Ten points each time, to one thing or to everything within five meters.
        _level.Write("burn.damage_effect", """{ "tag": "damage_effect", "version": 2, "damage_lower_bound": 10, "damage_upper_bound": [10, 10] }""");
        _level.Write("blast.damage_effect", """{ "tag": "damage_effect", "version": 2, "damage_lower_bound": 10, "damage_upper_bound": [10, 10], "radius": 5 }""");
    }

    public void Dispose() => _level.Dispose();

    private static void Run(World world, int ticks, PlayerInput input = default)
    {
        for (int i = 0; i < ticks; i++)
        {
            world.Update(input);
        }
    }

    // ---- What the ground is made of ----

    /// <summary>Starts a level whose floor is of one material, with the buggy on it and the player in its seat.</summary>
    private (World World, DatumHandle Buggy) Drive(string material)
    {
        _level.Place("scenery", $"{material}.scenery", new Vector3(0, -0.5f, 0), "floor");
        _level.Place("vehicles", "buggy.vehicle", new Vector3(30, 1.2f, 40), "buggy");
        _level.SetPlayer("player.biped", new Vector3(27.8f, 0, 40.2f));
        World world = _level.Start();
        Run(world, 60);
        Run(world, 1, PlayerInput.From(Vector2.Zero, 0, 0, PlayerButtons.PickUp));
        Run(world, 30);
        Assert.True(world.Bipeds.Get(world.State.Player.Biped).IsSeated);
        return (world, _level.FindHandle(world, "buggy"));
    }

    /// <summary>
    /// How far the buggy gets with the throttle held for three seconds, how hard it slows once it is let go, in
    /// meters a second each second, and how high it sat at rest.
    /// </summary>
    private (float Driven, float Slowing, float Height) Measure(string material)
    {
        (World world, DatumHandle buggy) = Drive(material);
        float height = world.Objects.Get(buggy).Position.Y;
        float start = world.Objects.Get(buggy).Position.Z;
        Run(world, 180, PlayerInput.From(new Vector2(0, 1), 0, 0, PlayerButtons.None));
        float driven = start - world.Objects.Get(buggy).Position.Z;
        float speed = world.Vehicles.Get(buggy).Velocity.Length();
        Run(world, 600);
        Assert.True(world.Vehicles.Get(buggy).Velocity.Length() < 0.2f, $"The buggy is still moving on {material} after ten seconds.");
        float rolled = start - world.Objects.Get(buggy).Position.Z - driven;
        return (driven, speed * speed / (2 * rolled), height);
    }

    [Fact]
    public void OnIce_AVehicleIsSlowToGetGoing_AndRollsOnALongWay()
    {
        (float driven, float slowing, _) = Measure("stone");
        using var other = new GroundTests();
        (float drivenOnIce, float slowingOnIce, _) = other.Measure("ice");

        // A fifth of the grip is all its wheels have to push with, and all they have to stop with: a fifth of gravity, about 2.
        Assert.True(drivenOnIce < driven * 0.6f, $"It went {drivenOnIce} m on ice and {driven} m on stone.");
        Assert.True(slowingOnIce < slowing * 0.5f, $"It slowed by {slowingOnIce} m/s each second on ice and {slowing} on stone.");
        Assert.InRange(slowingOnIce, 1.5f, 2.8f);
    }

    [Fact]
    public void OnSand_AVehicleSitsLower_AndHasLessGrip()
    {
        (float driven, _, float height) = Measure("stone");
        using var other = new GroundTests();
        (float drivenOnSand, _, float heightOnSand) = other.Measure("sand");

        // Its springs are softer by 1.6, so it sits three tenths of their reach lower: 9 cm of 30.
        Assert.InRange(height - heightOnSand, 0.07f, 0.11f);
        Assert.True(drivenOnSand <= driven);
    }

    [Fact]
    public void AMaterialTheGlobalsSayNothingOf_HoldsAVehicleAsStoneDoes()
    {
        (float driven, float slowing, float height) = Measure("stone");
        using var other = new GroundTests();
        Assert.Equal((driven, slowing, height), other.Measure("wood"));
    }

    [Fact]
    public void AMaterialsNormalScales_MakeAVehicleNeedFlatterGround()
    {
        // The engine pushes with all it has on ground flatter than 0.7 and not at all on ground steeper than 0.5.
        var vehicle = (VehicleTag)_level.FindTag("buggy.vehicle").Tag;
        var globals = (GlobalsTag)_level.FindTag("game.globals").Tag;
        Assert.Equal(1, VehicleSystem.FindTraction(vehicle, 0.8f, null));
        Assert.Equal(1, VehicleSystem.FindTraction(vehicle, 0.8f, globals.FindMaterial(MaterialType.Sand)));
        Assert.Null(globals.FindMaterial(MaterialType.Wood));

        // On ice both limits are a quarter higher: 0.875 and 0.625.
        GlobalsMaterial ice = globals.FindMaterial(MaterialType.Ice)!;
        Assert.Equal(0.7f, VehicleSystem.FindTraction(vehicle, 0.8f, ice), 3);
        Assert.Equal(0, VehicleSystem.FindTraction(vehicle, 0.6f, ice));
        Assert.Equal(1, VehicleSystem.FindTraction(vehicle, 0.9f, ice));
    }

    // ---- Scripts that hurt ----

    /// <summary>
    /// Starts a level with the player and a crate in a volume called pit, three guards in a row outside it, and
    /// a cutscene flag by the first guard. The script may name the two damage effects.
    /// </summary>
    private World StartPit(string script = "")
    {
        _level.AddFloor();
        _level.SetPlayer("player.biped", new Vector3(0, 0, 6));
        _level.Place("crates", "box.crate", new Vector3(2, 0.5f, 6), "box");
        _level.Place("bipeds", "guard.biped", new Vector3(-4, 0.97f, -5), "first");
        _level.Place("bipeds", "guard.biped", new Vector3(0, 0.97f, -5), "second");
        _level.Place("bipeds", "guard.biped", new Vector3(8, 0.97f, -5), "third");
        _level.AddElement("trigger_volumes", ("name", "pit"), ("position", new Vector3(-4, 0, 4)), ("size", new Vector3(8, 3, 4)));
        _level.AddElement("trigger_volumes", ("name", "empty"), ("position", new Vector3(20, 0, 20)), ("size", new Vector3(2, 3, 2)));
        _level.AddElement("cutscene_flags", ("name", "spot"), ("position", new Vector3(-4, 0.97f, -2)));
        TagField field = _level.Field("references");
        TagField damage = field.Element!.Fields.First(part => part.Name == "damage_effect");
        var block = (ITagBlock)field.Get(_level.Document.Slot.Tag);
        foreach (string name in (string[])["burn", "blast"])
        {
            TagStruct element = TagEdits.Set(field.Element, field.Element.Create(), "damage_effect", damage.MakeReference(_level.FindTag(name + ".damage_effect")));
            block = TagEdits.Insert(field, block, block.Count, element);
        }

        _level.Set("references", block);
        _level.Set("script", script);
        World world = _level.Start();
        Assert.Empty(world.Level.ScriptErrors);
        Run(world, 2);
        return world;
    }

    private float Lost(World world, string name) => 100 - world.Bipeds.Get(_level.FindHandle(world, name)).Health;

    private static float PlayerLost(World world) => 100 - world.Bipeds.Get(world.State.Player.Biped).Health;

    private static void Do(World world, string source) => Assert.Null(world.Evaluate(source).Error);

    [Fact]
    public void DamageObject_HurtsTheOneThingItNames()
    {
        World world = StartPit();
        Do(world, "(damage_object \"burn\" second)");
        Assert.Equal((0, 10, 0), (Lost(world, "first"), Lost(world, "second"), Lost(world, "third")));
        Assert.Equal(0, PlayerLost(world));

        // A crate with 25 points is gone after the third.
        Do(world, "(damage_object \"burn\" box)");
        Do(world, "(damage_object \"burn\" box)");
        Run(world, 2);
        Assert.False(_level.FindHandle(world, "box").IsNone);
        Do(world, "(damage_object \"burn\" box)");
        Run(world, 2);
        Assert.False(world.Objects.Exists(_level.FindHandle(world, "box")));

        // Something that is not there is not an error.
        Do(world, "(damage_object \"burn\" box)");
    }

    [Fact]
    public void DamageNew_HurtsWhateverIsNearAFlag_AsAnExplosionThereWould()
    {
        // The flag is 3 m from the first guard, 5 m from the second and 12 m from the third. The blast reaches 5 m.
        World world = StartPit();
        Do(world, "(damage_new \"blast\" spot)");
        Assert.InRange(Lost(world, "first"), 3, 10);
        Assert.Equal(0, Lost(world, "third"));
        Assert.Equal(0, PlayerLost(world));

        // An effect with no radius reaches nothing from a flag.
        float before = Lost(world, "first");
        Do(world, "(damage_new \"burn\" spot)");
        Assert.Equal(before, Lost(world, "first"));
    }

    [Fact]
    public void DamageObjectsAndPlayers_HurtAWholeList_AndEveryPlayer()
    {
        World world = StartPit();
        Do(world, "(damage_players \"burn\")");
        Assert.Equal(10, PlayerLost(world));
        Assert.Equal(0, Lost(world, "first"));

        // Everything in the pit: the player and the crate, and no guard.
        Assert.Equal(2, world.Evaluate("(list_count (volume_return_objects pit))").Value.AsInteger);
        Assert.Equal(0, world.Evaluate("(list_count (volume_return_objects empty))").Value.AsInteger);
        Do(world, "(damage_objects \"burn\" (volume_return_objects pit))");
        Assert.Equal(20, PlayerLost(world));
        Assert.Equal((0, 0, 0), (Lost(world, "first"), Lost(world, "second"), Lost(world, "third")));
        Do(world, "(damage_objects \"burn\" (volume_return_objects empty))");
        Assert.Equal(20, PlayerLost(world));
    }

    [Fact]
    public void AScriptThatBurnsWhateverIsInAVolume_IsGroundThatHurts()
    {
        // Lava, as Halo's scripts make it: four times a second, to whoever is standing in it.
        World world = StartPit("""
            (script continuous lava
              (damage_objects "burn" (volume_return_objects pit))
              (sleep 15))
            """);
        Run(world, 60);
        Assert.InRange(PlayerLost(world), 40, 50);
        Assert.Equal((0, 0, 0), (Lost(world, "first"), Lost(world, "second"), Lost(world, "third")));

        // Out of it, the player is left alone. In it long enough, they die.
        float before = PlayerLost(world);
        Do(world, "(object_set_position (list_get (players) 0) 0 0.97 12)");
        Run(world, 60);
        Assert.Equal(before, PlayerLost(world));
        Do(world, "(object_set_position (list_get (players) 0) 0 0.97 6)");
        DatumHandle player = world.State.Player.Biped;
        bool died = false;
        for (int i = 0; i < 120 && !died; i++)
        {
            Run(world, 1);

            // Dead. With no clip to lie down by, a body is taken away at once.
            died = !world.Objects.Exists(player) || world.Bipeds.Get(player).IsDead;
        }

        Assert.True(died);
    }

    [Fact]
    public void ImportingAScript_ListsTheDamageEffectsItNames_AndRefusesOneThatIsNotThere()
    {
        _level.AddFloor();
        _level.AddElement("trigger_volumes", ("name", "pit"), ("position", new Vector3(-4, 0, 4)), ("size", new Vector3(8, 3, 4)));
        _level.Document.Save();
        var library = new TagLibrary(_level.Folder, TagTypes.Engine);
        string folder = Directory.CreateTempSubdirectory("ring-ground-").FullName;
        try
        {
            string script = Path.Combine(folder, "level.rsc");
            File.WriteAllText(script, "(script continuous lava (damage_objects \"burn\" (volume_return_objects pit)) (sleep 15))");
            Importer.ImportScript(library, script, "level", "level.rsc");
            var scenario = (ScenarioTag)new TagLibrary(_level.Folder, TagTypes.Engine).Load("level.scenario")!.Tag;
            Assert.Equal(["burn"], scenario.References.Select(reference => reference.DamageName));
            Level level = Level.Load(new TagLibrary(_level.Folder, TagTypes.Engine).Load("level.scenario")!);
            Assert.Empty(level.ScriptErrors);
            Assert.Single(level.ScriptDamage);

            File.WriteAllText(script, "(script startup a (damage_players \"nothing/here\"))");
            Assert.Contains("there is no damage effect tag at nothing/here.damage_effect",
                Assert.Throws<ImportException>(() => Importer.ImportScript(library, script, "level", "level.rsc")).Message);

            // In the console, one the script never named cannot be named either.
            using var world = new World(level, new ScriptLog());
            Assert.Contains("is not one of the damage effects", world.Evaluate("(damage_players \"blast\")").Error);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
