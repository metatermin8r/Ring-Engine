using System.Numerics;
using Engine.Core.Audio;
using Engine.Core.Importing;
using Engine.Core.Objects;
using Engine.Core.Simulation;
using Engine.Core.Tags;

namespace Tests;

/// <summary>
/// What a vehicle makes besides its way: something thrown up by a wheel that slips, by
/// what the ground is made of, a thump when it comes down from the air, something of
/// its own when it crashes, and an engine that is louder and higher the faster it goes.
/// The four are Halo's: its vehicle names material effects, a suspension sound and a
/// crash sound, and carries a looping sound scaled by its speed.
/// </summary>
public sealed class VehicleEffectTests : IDisposable
{
    private const string Player = "(list_get (players) 0)";

    private const string Buggy = """
        {
          "tag": "vehicle", "version": 1, "size": [2.2, 1.1, 4.2], "mass": 1400, "health": 100000,
          "suspension_effect": "thump.effect", "material_effects": "wheels.material_effects", "engine_sound": "engine.sound_looping"CRASH,
          "mass_points": [
            { "name": "front left", "flags": ["powered", "front_turning"], "position": [-1, -0.45, -1.45], "radius": 0.4 },
            { "name": "front right", "flags": ["powered", "front_turning"], "position": [1, -0.45, -1.45], "radius": 0.4 },
            { "name": "rear left", "flags": ["powered", "rear_turning"], "position": [-1, -0.45, 1.45], "radius": 0.4 },
            { "name": "rear right", "flags": ["powered", "rear_turning"], "position": [1, -0.45, 1.45], "radius": 0.4 }],
          "seats": [ { "label": "driver", "type": "driver", "position": [-0.5, 0.5, 0.2] } ]
        }
        """;

    private readonly TestLevel _level = new();

    public VehicleEffectTests()
    {
        foreach (string effect in (string[])["dust", "spray", "thump", "bang", "crunch"])
        {
            _level.Write($"{effect}.effect", """{ "tag": "effect", "version": 1, "bursts": [ { "lifetime": 0.1 } ] }""");
        }

        // A slipping wheel throws up spray on ice and dust on anything else.
        _level.Write("wheels.material_effects", """
            {
              "tag": "material_effects", "version": 1,
              "effects": [ { "type": "tire_slip", "default_effect": "dust.effect", "materials": [ { "material": "ice", "effect": "spray.effect" } ] } ]
            }
            """);

        // The engine is at 0.4 of its volume and 0.75 of its pitch standing still, and all of its volume and 1.5 of its pitch flat out.
        string file = Path.Combine(_level.Folder, "engine.wav");
        File.WriteAllBytes(file, ImportTests.MakeWave(22_050, 1, 16, new short[22_050]));
        Importer.ImportSound(new TagLibrary(_level.Folder, TagTypes.Engine), file, "engine", "engine.wav");
        File.Delete(file);
        string sound = Path.Combine(_level.Folder, "engine.sound");
        File.WriteAllText(sound, File.ReadAllText(sound)
            .Replace("\"zero_gain_modifier\": 1", "\"zero_gain_modifier\": 0.4", StringComparison.Ordinal)
            .Replace("\"zero_pitch_modifier\": 1", "\"zero_pitch_modifier\": 0.75", StringComparison.Ordinal)
            .Replace("\"one_pitch_modifier\": 1", "\"one_pitch_modifier\": 1.5", StringComparison.Ordinal)
            .Replace("\"random_pitch_bounds\": [0.97, 1.03]", "\"random_pitch_bounds\": [1, 1]", StringComparison.Ordinal)
            .Replace("\"minimum_distance\": 5", "\"minimum_distance\": 100", StringComparison.Ordinal)
            .Replace("\"maximum_distance\": 45", "\"maximum_distance\": 200", StringComparison.Ordinal));
        _level.Write("engine.sound_looping", """{ "tag": "sound_looping", "version": 1, "loop": "engine.sound", "gain": 0.5 }""");

        _level.Write("buggy.vehicle", Buggy.Replace("CRASH", "", StringComparison.Ordinal));
        _level.Write("loud.vehicle", Buggy.Replace("CRASH", ", \"crash_effect\": \"bang.effect\"", StringComparison.Ordinal));
        _level.Write("crash.damage_effect", """{ "tag": "damage_effect", "version": 1, "damage": 10 }""");
        _level.Write("usual.collision_damage", """
            { "tag": "collision_damage", "version": 1, "minimum_velocity": 3, "impact_speed": [4, 14], "damage_scale": [0.2, 1], "effect": "crunch.effect" }
            """);
        _level.Write("game.globals", """
            {
              "tag": "globals", "version": 1, "collision_damage": "usual.collision_damage",
              "vehicle_collision_damage": "crash.damage_effect", "vehicle_environment_collision_damage": "crash.damage_effect",
              "materials": [ { "material": "ice", "ground_friction_scale": 0.2 } ]
            }
            """);
        _level.Set("globals", _level.Field("globals").MakeReference(_level.FindTag("game.globals")));
        _level.Write("player.biped", """{ "tag": "biped", "version": 1, "health": 100000, "shield": 0 }""");
        _level.Write("ice.scenery", """{ "tag": "scenery", "version": 1, "size": [100, 1, 100], "material_type": "ice" }""");
        _level.Write("block.scenery", """{ "tag": "scenery", "version": 1, "size": [12, 6, 2] }""");
    }

    public void Dispose() => _level.Dispose();

    /// <summary>Starts a level with a buggy at (0, 40), this high, facing along negative Z, and the player beside it.</summary>
    private (World World, DatumHandle Buggy) Start(string floor = "floor.scenery", string vehicle = "buggy.vehicle", float height = 1.2f)
    {
        _level.Place("scenery", floor, new Vector3(0, -0.5f, 0), "floor");
        _level.Place("vehicles", vehicle, new Vector3(0, height, 40), "buggy");
        _level.SetPlayer("player.biped", new Vector3(-2.2f, 0, 40.2f));
        World world = _level.Start();
        return (world, _level.FindHandle(world, "buggy"));
    }

    private static void GetIn(World world) => Assert.Null(world.Evaluate($"(unit_enter_vehicle {Player} buggy \"driver\")").Error);

    private static PlayerInput Drive(float forward = 1, PlayerButtons buttons = PlayerButtons.None) => PlayerInput.From(new Vector2(0, forward), 0, 0, buttons);

    /// <summary>Runs some ticks and counts the effects of each kind that appear in them, by the tag each was made from.</summary>
    private static Dictionary<string, int> Watch(World world, int ticks, PlayerInput input = default)
    {
        var made = new Dictionary<string, int>();
        var seen = new HashSet<DatumHandle>();
        foreach (DatumHandle handle in world.Objects)
        {
            seen.Add(handle);
        }

        for (int i = 0; i < ticks; i++)
        {
            world.Update(input);
            foreach (DatumHandle handle in world.Objects)
            {
                ObjectData data = world.Objects.Get(handle);
                if (data.Type == ObjectType.EffectInstance && seen.Add(handle))
                {
                    string path = world.Level.Definitions[data.Definition].Path;
                    made[path] = made.GetValueOrDefault(path) + 1;
                }
            }
        }

        return made;
    }

    // ---- Wheels that slip ----

    [Fact]
    public void WheelsThatSpinOnIce_ThrowUpWhatIceThrowsUp()
    {
        (World world, _) = Start("ice.scenery");
        Watch(world, 60);
        GetIn(world);
        Assert.Empty(Watch(world, 30));

        // With a fifth of the grip, the engine turns the wheels faster than the ice will take.
        Dictionary<string, int> made = Watch(world, 60, Drive());
        Assert.True(made.GetValueOrDefault("spray.effect") >= 8, $"Only {made.GetValueOrDefault("spray.effect")} sprays in a second.");
        Assert.False(made.ContainsKey("dust.effect"));
    }

    [Fact]
    public void OnGroundThatGrips_WheelsThrowNothingUp_UntilTheBrakesLockThem()
    {
        (World world, DatumHandle buggy) = Start();
        Watch(world, 60);
        GetIn(world);
        Assert.Empty(Watch(world, 150, Drive()));
        Assert.True(world.Vehicles.Get(buggy).Velocity.Length() > 10);

        // The jump button is the brake, as in Halo. Locked wheels at speed throw up dust until it has all but stopped.
        Dictionary<string, int> made = Watch(world, 30, Drive(0, PlayerButtons.Jump));
        Assert.True(made.GetValueOrDefault("dust.effect") >= 4, $"Only {made.GetValueOrDefault("dust.effect")} puffs of dust.");
        Assert.False(made.ContainsKey("spray.effect"));
        Watch(world, 240, Drive(0, PlayerButtons.Jump));
        Assert.Empty(Watch(world, 60, Drive(0, PlayerButtons.Jump)));
    }

    // ---- Landing and crashing ----

    [Fact]
    public void AVehicleThatComesDownFromTheAir_ThumpsOnce()
    {
        // Set down gently, it settles on its springs without a sound.
        (World world, _) = Start();
        Assert.Empty(Watch(world, 120));

        // Dropped from three meters, it thumps as its first wheel touches, and once only.
        using var other = new VehicleEffectTests();
        (World dropped, _) = other.Start(height: 4);
        Dictionary<string, int> made = Watch(dropped, 180);
        Assert.Equal(1, made.GetValueOrDefault("thump.effect"));

        // A fall that hard is a crash into the ground as well, and nothing more than that.
        Assert.Equal(1, made.GetValueOrDefault("crunch.effect"));
        Assert.Equal(2, made.Count);
    }

    [Theory]
    [InlineData("buggy.vehicle", "crunch.effect")]
    [InlineData("loud.vehicle", "bang.effect")]
    public void ACrash_MakesTheVehiclesOwnEffect_OrTheCollisionTagsIfItHasNone(string vehicle, string effect)
    {
        _level.Place("scenery", "block.scenery", new Vector3(0, 3, 10));
        (World world, DatumHandle buggy) = Start(vehicle: vehicle);
        Watch(world, 60);
        GetIn(world);
        Dictionary<string, int> made = Watch(world, 300, Drive());
        Assert.True(world.Vehicles.Get(buggy).Damage > 0);
        Assert.True(made.GetValueOrDefault(effect) >= 1);
        Assert.False(made.ContainsKey(effect == "bang.effect" ? "crunch.effect" : "bang.effect"));
    }

    // ---- Thrusters ----

    [Fact]
    public void AFliersThrusters_ShowWhileSomeoneFliesIt_WhereItsTagPutsThem()
    {
        // A ship with a thruster on each side, three meters out, and the player beside its pilot's seat.
        _level.Write("glow.effect", """{ "tag": "effect", "version": 1, "bursts": [ { "lifetime": 0.4 } ] }""");
        _level.Write("ship.vehicle", DropshipTests.Ship.Replace("\"seats\":", """
            "thruster_effect": "glow.effect", "engine_sound": "engine.sound_looping",
            "thrusters": [ { "name": "left", "position": [-3, 0, 2] }, { "name": "right", "position": [3, 0, 2] } ],
            "seats":
            """, StringComparison.Ordinal));
        (World world, DatumHandle ship) = Start(vehicle: "ship.vehicle", height: 2.2f);
        Assert.Empty(Watch(world, 90));

        // With a pilot, each shows about seven times a second, at its own place beside the hull.
        Assert.Null(world.Evaluate($"(unit_enter_vehicle {Player} buggy \"pilot\")").Error);
        Dictionary<string, int> made = Watch(world, 60);
        Assert.InRange(made.GetValueOrDefault("glow.effect"), 12, 16);
        Vector3 hull = world.Objects.Get(ship).Position;
        var sides = new HashSet<int>();
        foreach (DatumHandle handle in world.Objects)
        {
            ObjectData data = world.Objects.Get(handle);
            if (data.Type == ObjectType.EffectInstance)
            {
                Assert.Equal(3, MathF.Abs(data.Position.X - hull.X), 0.2f);
                sides.Add(MathF.Sign(data.Position.X - hull.X));
            }
        }

        Assert.Equal(2, sides.Count);

        // And its engine is heard, as a buggy's is.
        var listener = new SoundListener { Position = hull };
        listener.HearVehicles(world);
        Assert.NotNull(listener.GetEngine(0).Sound);
    }

    // ---- The engine ----

    [Fact]
    public void AnEngine_RunsWhileThereIsADriver_LouderAndHigherTheFasterItGoes()
    {
        (World world, DatumHandle buggy) = Start();
        var listener = new SoundListener { Position = new Vector3(0, 1, 40) };
        void Run(int ticks, PlayerInput input = default)
        {
            for (int i = 0; i < ticks; i++)
            {
                world.Update(input);
                listener.HearEffects(world);
                listener.HearVehicles(world);
            }
        }

        // Nobody in it: silent.
        Run(60);
        Assert.Null(listener.GetEngine(0).Sound);

        // Somebody gets in and it starts, at the volume and pitch its sound has for standing still.
        GetIn(world);
        Run(1);
        Assert.Contains(listener.Heard, heard => heard.Path == "engine.sound");
        Run(20);
        SoundListener.EngineState idle = listener.GetEngine(0);
        Assert.NotNull(idle.Sound);
        Assert.Equal(buggy, idle.Vehicle);
        Assert.Equal(0, idle.Scale, 1);
        Assert.Equal(0.5f * 0.4f, idle.Volume, 2);
        Assert.Equal(0.75f, idle.Pitch, 2);

        // Flat out, it is at the other end of both. It only starts once.
        Run(240, Drive());
        SoundListener.EngineState fast = listener.GetEngine(0);
        Assert.True(fast.Scale > 0.9f);
        Assert.InRange(fast.Volume, 0.47f, 0.5f);
        Assert.InRange(fast.Pitch, 1.42f, 1.5f);
        Assert.DoesNotContain(listener.Heard, heard => heard.Path == "engine.sound");

        // The driver gets out and it stops, though the buggy is still rolling.
        Assert.Null(world.Evaluate("(vehicle_unload buggy \"\")").Error);
        Run(2);
        Assert.Null(listener.GetEngine(0).Sound);
        Assert.True(world.Vehicles.Get(buggy).Velocity.Length() > 5);
    }
}
