using System.Numerics;
using Engine.Core.Audio;
using Engine.Core.Objects;
using Engine.Core.Rendering;
using Engine.Core.Simulation;
using Engine.Core.Tags;

namespace Tests;

/// <summary>The sounds of effects: weapons firing, running dry and reloading, shots landing, things going off.</summary>
public sealed class SoundTests : IDisposable
{
    private readonly TestLevel _level = new();

    public SoundTests()
    {
        foreach (string name in (string[])["bang", "click", "clack", "draw", "thud", "boom"])
        {
            // Nothing is ever played in a test, so a name is all a sound needs.
            _level.Write($"{name}.sound", $$"""{ "tag": "sound", "version": 1, "permutations": [{ "name": "{{name}}" }, { "name": "{{name}} again" }] }""");
            _level.Write($"{name}.effect", $$"""{ "tag": "effect", "version": 1, "sound": "{{name}}.sound" }""");
        }

        _level.Write("sparks.effect", """{ "tag": "effect", "version": 1, "bursts": [{ "lifetime": 0.5 }], "sound": "thud.sound" }""");
        _level.Write("slug.damage_effect", """{ "tag": "damage_effect", "version": 1, "damage": 25 }""");
        _level.Write("bullet.projectile", """
            { "tag": "projectile", "version": 1, "speed": 120, "impact_damage": "slug.damage_effect", "impact_effect": "sparks.effect" }
            """);
        _level.Write("frag.projectile", """
            { "tag": "projectile", "version": 1, "radius": 0.1, "speed": 6, "gravity": 1, "fuse": "timer", "lifetime": 1, "detonation_effect": "boom.effect" }
            """);
        _level.Write("rifle.weapon", """
            {
              "tag": "weapon", "version": 3, "projectile": "bullet.projectile", "magazine": 3, "spare_ammo": 3, "shots_per_second": 10,
              "reload_time": 0.5, "firing_effect": "bang.effect", "empty_effect": "click.effect", "reloading_effect": "clack.effect"
            }
            """);
        _level.Write("pistol.weapon", """
            { "tag": "weapon", "version": 3, "projectile": "bullet.projectile", "is_automatic": false, "ready_effect": "draw.effect" }
            """);
        _level.Write("trooper.biped", """
            { "tag": "biped", "version": 1, "weapon": "rifle.weapon", "second_weapon": "pistol.weapon", "grenade": "frag.projectile" }
            """);
        _level.AddFloor();
        _level.SetPlayer("trooper.biped", Vector3.Zero);
    }

    public void Dispose() => _level.Dispose();

    private static PlayerInput Press(PlayerButtons buttons = PlayerButtons.None, float pitch = 0) =>
        PlayerInput.From(Vector2.Zero, 0, pitch * (MathF.PI / 180), buttons);

    /// <summary>Runs the level, and returns the name of every sound that started, in order.</summary>
    private static List<string> Listen(World world, SoundListener listener, int ticks, PlayerInput input)
    {
        List<string> heard = [];
        for (int i = 0; i < ticks; i++)
        {
            world.Update(input);
            listener.HearEffects(world);
            heard.AddRange(listener.Heard.Select(sound => Path.GetFileNameWithoutExtension(sound.Path)));
        }

        return heard;
    }

    private World Start()
    {
        World world = _level.Start();
        for (int i = 0; i < 30; i++)
        {
            world.Update(Press());
        }

        return world;
    }

    // ---- Weapons ----

    [Fact]
    public void AWeapon_IsHeardFiring_Reloading_AndRunningDry()
    {
        World world = Start();
        var listener = new SoundListener();

        // Three shots at the sky empty it, and it reloads by itself with the three it has left.
        PlayerInput fire = Press(PlayerButtons.Fire, pitch: 80);
        Assert.Equal(["bang", "bang", "bang", "clack"], Listen(world, listener, 25, fire));
        Assert.Equal(["bang", "bang", "bang"], Listen(world, listener, 60, fire));

        // Now there is nothing left at all. Holding the trigger says nothing, and each new pull clicks once.
        Assert.Empty(Listen(world, listener, 30, fire));
        Assert.Empty(Listen(world, listener, 5, Press()));
        Assert.Equal(["click"], Listen(world, listener, 20, fire));
        Assert.Empty(Listen(world, listener, 5, Press()));
        Assert.Equal(["click"], Listen(world, listener, 20, fire));
    }

    [Fact]
    public void TakingAWeaponInHand_IsHeard()
    {
        World world = Start();
        var listener = new SoundListener();
        Assert.Equal(["draw"], Listen(world, listener, 5, Press(PlayerButtons.SwapWeapon)));

        // The rifle has no sound for it, so going back is silent.
        Assert.Empty(Listen(world, listener, 5, Press()));
        Assert.Empty(Listen(world, listener, 5, Press(PlayerButtons.SwapWeapon)));
    }

    [Fact]
    public void AShotLanding_AndAGrenadeGoingOff_AreHeardWhereTheyHappen()
    {
        World world = Start();
        var listener = new SoundListener { Position = new Vector3(0, 1, 0) };

        // Straight down at the floor, which is so near that the shot lands in the tick it is fired.
        world.Update(Press(PlayerButtons.Fire, pitch: -80));
        listener.HearEffects(world);
        Assert.Equal(["bang.sound", "thud.sound"], listener.Heard.Select(sound => sound.Path).Order());
        HeardSound bang = listener.Heard.Single(sound => sound.Path == "bang.sound");
        HeardSound thud = listener.Heard.Single(sound => sound.Path == "thud.sound");
        Assert.Equal(1, bang.Volume);
        Assert.InRange(bang.Position.Y, 0.3f, 2);
        Assert.InRange(thud.Position.Y, -0.1f, 0.1f);

        // Its sparks last half a second, but it is heard once.
        Assert.Empty(Listen(world, listener, 20, Press()));
        Assert.Equal(["boom"], Listen(world, listener, 90, Press(PlayerButtons.Grenade)));
    }

    [Fact]
    public void ASound_IsQuieterFromFurtherAway_AndSilentBeyondItsReach()
    {
        // A sound is at full volume within 5 m and gone at 45 m, unless its tag says otherwise.
        var sound = (SoundTag)_level.FindTag("bang.sound").Tag;
        var near = new SoundListener();
        var far = new SoundListener { Position = new Vector3(25, 0, 0) };
        var gone = new SoundListener { Position = new Vector3(100, 0, 0) };
        Assert.Equal(1, near.Play(sound, Vector3.Zero, 10, 1).Volume);
        Assert.Equal(0.5f, far.Play(sound, Vector3.Zero, 10, 1).Volume, 3);
        Assert.Equal(0, gone.Play(sound, Vector3.Zero, 10, 1).Volume);
    }

    [Fact]
    public void AnEffectWithOnlyASound_LastsOneTick()
    {
        World world = Start();
        var listener = new SoundListener();
        world.Update(Press(PlayerButtons.SwapWeapon));
        Assert.Equal(1, Count(world));
        listener.HearEffects(world);
        Assert.Single(listener.Heard);
        world.Update(Press());
        Assert.Equal(0, Count(world));

        static int Count(World world)
        {
            int count = 0;
            foreach (DatumHandle handle in world.Objects)
            {
                count += world.Objects.Get(handle).Type == ObjectType.EffectInstance ? 1 : 0;
            }

            return count;
        }
    }

    [Fact]
    public void AWeaponFileFromBeforeTheRename_StillLoads()
    {
        _level.Write("old.weapon", """{ "tag": "weapon", "version": 2, "fire_effect": "bang.effect" }""");
        var weapon = (WeaponTag)_level.FindTag("old.weapon").Tag;
        Assert.Equal("bang.effect", weapon.FiringEffect.Slot!.Path);
        Assert.True(weapon.EmptyEffect.IsNone && weapon.ReloadingEffect.IsNone && weapon.ReadyEffect.IsNone);
    }

    // ---- Determinism ----

    [Fact]
    public void ACheckpoint_SoundsTheSameAgain()
    {
        World world = Start();
        var listener = new SoundListener();
        Listen(world, listener, 8, Press(PlayerButtons.Fire, pitch: -30));
        var snapshot = new byte[world.SnapshotSize];
        world.Save(snapshot);
        List<(string, int)> first = Hear();
        Assert.True(first.Count >= 6, $"Only {first.Count} sounds.");
        Assert.True(world.TryRestore(snapshot));
        Assert.Equal(first, Hear());

        // Which version of each sound is picked is part of what has to match.
        List<(string, int)> Hear()
        {
            List<(string, int)> heard = [];
            for (int i = 0; i < 80; i++)
            {
                world.Update(Press(PlayerButtons.Fire, pitch: -30));
                listener.HearEffects(world);
                heard.AddRange(listener.Heard.Select(sound => (sound.Path, sound.Version)));
            }

            return heard;
        }
    }

    [Fact]
    public void ScriptsCanTurnSoundDown_WithoutChangingTheLevel()
    {
        World world = Start();
        var log = (Engine.Core.Scripting.TextScriptOutput)world.Output;
        ulong before = world.Checksum();
        Assert.Null(world.Evaluate("(sound_enable false)").Error);
        Assert.Null(world.Evaluate("(sound_set_master_gain 0.25)").Error);
        Assert.Equal((false, 0.25f), (log.Sound.IsOn, log.Sound.Gain));
        Assert.Null(world.Evaluate("(sound_set_master_gain 7)").Error);
        Assert.Equal(1, log.Sound.Gain);
        Assert.Equal(before, world.Checksum());
    }

    // ---- Too many at once ----

    [Fact]
    public void WithNoRoomLeft_ALouderSoundTakesThePlaceOfTheQuietest()
    {
        float[] volumes = [0.5f, 0.2f, 0.9f, 0.1f];
        bool[] none = new bool[4];
        Assert.Equal(3, SoundPlayer.FindOneToReplace(volumes, none, 0.3f));
        Assert.Equal(-1, SoundPlayer.FindOneToReplace(volumes, none, 0.05f));
        Assert.Equal(-1, SoundPlayer.FindOneToReplace(volumes, none, 0.1f));

        // Speech is never cut off for another sound, however quiet it is.
        bool[] speech = [false, false, false, true];
        Assert.Equal(1, SoundPlayer.FindOneToReplace(volumes, speech, 0.3f));
        Assert.Equal(-1, SoundPlayer.FindOneToReplace(volumes, speech, 0.15f));
        Assert.Equal(-1, SoundPlayer.FindOneToReplace(volumes, [true, true, true, true], 1));
        Assert.Equal(-1, SoundPlayer.FindOneToReplace([], [], 1));
    }

    // ---- The demo ----

    [Fact]
    public void TheDemo_SoundsLikeAFight()
    {
        var library = new TagLibrary(Path.Combine(Repository.Root, "tags"), TagTypes.Engine);
        using var world = new World(Level.Load(library.Load("levels/demo.scenario")!), new ScriptLog());
        var clock = new WorldClock(world);
        var heard = new HashSet<string>();
        for (int i = 0; i < 1800; i++)
        {
            world.Update();
            clock.Listener.HearEffects(world);
            heard.UnionWith(clock.Listener.Heard.Select(sound => sound.Path));
        }

        Assert.Superset(
            new HashSet<string> { "sound/weapons/rifle/fire.sound", "sound/weapons/rifle/reload.sound", "sound/effects/bullet_impact.sound" }, heard);

        // Every weapon moment and every effect in the demo has a sound that can be played. All but a death, and a thruster's
        // glow: that appears several times a second, and the engine's own sound is what goes with it.
        foreach (string path in library.ListFiles().Where(path => path.EndsWith(".effect", StringComparison.Ordinal)
            && path is not ("effects/death.effect" or "effects/thruster.effect")))
        {
            var effect = (EffectTag)library.Load(path)!.Tag;
            Assert.True(effect.Sound.Tag is { Permutations.Count: > 0 } sound && sound.FindDataProblem() is null, path);
        }

        foreach (string path in library.ListFiles().Where(path => path.EndsWith(".weapon", StringComparison.Ordinal)))
        {
            // One that needs no ammunition, such as a vehicle's, is never empty, reloaded or taken in hand.
            var weapon = (WeaponTag)library.Load(path)!.Tag;
            bool isCarried = weapon.Magazine > 0;
            Assert.False(
                weapon.FiringEffect.IsNone || (isCarried && (weapon.EmptyEffect.IsNone || weapon.ReloadingEffect.IsNone || weapon.ReadyEffect.IsNone)), path);
        }
    }
}
