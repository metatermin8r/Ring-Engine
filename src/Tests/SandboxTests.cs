using System.Numerics;
using Engine.Core;
using Engine.Core.Objects;
using Engine.Core.Simulation;
using Engine.Core.Tags;
using Engine.Core.Tags.Editing;

namespace Tests;

/// <summary>Characters, weapons, projectiles and explosions.</summary>
public sealed class SandboxTests : IDisposable
{
    private readonly TestLevel _level = new();

    public SandboxTests()
    {
        _level.Write("slug.damage_effect", """{ "tag": "damage_effect", "version": 1, "damage": 25, "push": 60 }""");
        _level.Write("blast.damage_effect", """{ "tag": "damage_effect", "version": 1, "damage": 200, "push": 500, "radius": 5 }""");
        _level.Write("sparks.effect", """{ "tag": "effect", "version": 1, "bursts": [{ "lifetime": 0.5 }] }""");
        _level.Write("bullet.projectile", """
            { "tag": "projectile", "version": 1, "speed": 120, "impact_damage": "slug.damage_effect", "impact_effect": "sparks.effect" }
            """);
        _level.Write("frag.projectile", """
            {
              "tag": "projectile", "version": 1, "radius": 0.1, "speed": 14, "gravity": 1, "fuse": "timer", "lifetime": 2,
              "detonation_damage": "blast.damage_effect", "detonation_effect": "sparks.effect"
            }
            """);
        _level.Write("rifle.weapon", """
            {
              "tag": "weapon", "version": 1, "projectile": "bullet.projectile", "spread": 0, "magazine": 6, "spare_ammo": 10,
              "shots_per_second": 10, "reload_time": 1, "fire_effect": "sparks.effect"
            }
            """);
        _level.Write("pistol.weapon", """
            { "tag": "weapon", "version": 1, "projectile": "bullet.projectile", "spread": 0, "is_automatic": false, "magazine": 12 }
            """);
        _level.Write("trooper.biped", """
            {
              "tag": "biped", "version": 1, "weapon": "rifle.weapon", "second_weapon": "pistol.weapon", "grenade": "frag.projectile",
              "health": 50, "shield": 50, "shield_delay": 1, "shield_recharge": 50
            }
            """);
    }

    public void Dispose() => _level.Dispose();

    private static PlayerInput Input(
        float right = 0, float forward = 0, float yaw = 0, float pitch = 0, PlayerButtons buttons = PlayerButtons.None) =>
        PlayerInput.From(new Vector2(right, forward), yaw * (MathF.PI / 180), pitch * (MathF.PI / 180), buttons);

    private static void Run(World world, int ticks, PlayerInput input)
    {
        for (int i = 0; i < ticks; i++)
        {
            world.Update(input);
        }
    }

    private static Vector3 Where(World world) => world.Objects.Get(world.Player.Biped).Position;

    private static int CountType(World world, ObjectType type)
    {
        int count = 0;
        foreach (DatumHandle handle in world.Objects)
        {
            count += world.Objects.Get(handle).Type == type ? 1 : 0;
        }

        return count;
    }

    private World StartWithPlayer(Action? add = null)
    {
        _level.AddFloor();
        _level.SetPlayer("trooper.biped", Vector3.Zero);
        add?.Invoke();
        World world = _level.Start();
        Run(world, 30, Input());
        return world;
    }

    // ---- Walking ----

    [Fact]
    public void Player_StandsStill_WhenLeftAlone()
    {
        World world = StartWithPlayer();
        Vector3 before = Where(world);
        Assert.Equal(0.95f, before.Y, 0.03f);
        Run(world, 300, Input());
        Assert.True(Vector3.Distance(before, Where(world)) < 0.005f);
        Assert.Equal(1, world.Bipeds.Get(world.Player.Biped).IsOnGround);
    }

    [Fact]
    public void Input_KeepsUp_AsAWholeNumber()
    {
        Assert.Equal(0, PlayerInput.From(Vector2.Zero, 0, 0, PlayerButtons.None).MoveUp);
        Assert.Equal(127, PlayerInput.From(Vector2.Zero, 0, 0, PlayerButtons.None, up: 1).MoveUp);
        Assert.Equal(-127, PlayerInput.From(Vector2.Zero, 0, 0, PlayerButtons.None, up: -3).MoveUp);
        PlayerInput climbing = PlayerInput.From(Vector2.UnitY, 0, 0, PlayerButtons.None, up: 1);
        Assert.Equal(1, climbing.Up);
        Assert.Equal(1, climbing.Move.Length(), 0.001f);
    }

    [Fact]
    public void Biped_IgnoresUp()
    {
        World world = StartWithPlayer();
        var start = new byte[world.SnapshotSize];
        world.Save(start);
        Run(world, 60, PlayerInput.From(Vector2.UnitY, 0, 0, PlayerButtons.Jump, up: 1));

        // It keeps what was asked of it, as it keeps the rest of its controls, in case it is flying something.
        // On foot nothing reads it: once the stick is let go, the world is just as it would have been.
        Run(world, 1, PlayerInput.From(Vector2.UnitY, 0, 0, PlayerButtons.Jump));
        ulong climbing = world.Checksum();
        Assert.True(world.TryRestore(start));
        Run(world, 61, PlayerInput.From(Vector2.UnitY, 0, 0, PlayerButtons.Jump));
        Assert.Equal(climbing, world.Checksum());
    }

    [Fact]
    public void Player_WalksWhereTheyLook_AtTheirTopSpeed()
    {
        World world = StartWithPlayer();
        Run(world, 60, Input(forward: 1));
        Vector3 before = Where(world);
        Run(world, 60, Input(forward: 1));
        Assert.True(Vector3.Distance(new Vector3(0, 0, -5.5f), Where(world) - before) < 0.05f, $"{Where(world) - before}");

        // Looking left, forward is along -X. Going diagonally is no faster.
        Run(world, 60, Input(forward: 1, right: 1, yaw: 90));
        before = Where(world);
        Run(world, 60, Input(forward: 1, right: 1, yaw: 90));
        Vector3 moved = Where(world) - before;
        Assert.Equal(5.5f, moved.Length(), 0.05f);
        Assert.True(moved.X < -3 && moved.Z < -3, $"{moved}");

        Run(world, 30, Input());
        before = Where(world);
        Run(world, 30, Input());
        Assert.True(Vector3.Distance(before, Where(world)) < 0.005f);
    }

    [Fact]
    public void Jump_ReachesItsHeight_AndLandsOnce()
    {
        World world = StartWithPlayer();
        float ground = Where(world).Y;
        float highest = 0;
        for (int i = 0; i < 120; i++)
        {
            // Holding the button must not keep jumping.
            world.Update(Input(buttons: PlayerButtons.Jump));
            highest = Math.Max(highest, Where(world).Y - ground);
            Assert.True(i < 75 || Where(world).Y - ground < 0.02f);
        }

        Assert.Equal(1.4f, highest, 0.1f);
    }

    [Fact]
    public void Walls_StopThePlayer_ButStepsDoNot()
    {
        _level.Write("step.scenery", """{ "tag": "scenery", "version": 1, "size": [4, 0.3, 4] }""");
        World world = StartWithPlayer(() =>
        {
            _level.Place("scenery", "step.scenery", new Vector3(0, 0.15f, -4));
            _level.Place("scenery", "wall.scenery", new Vector3(0, 5, -12), "", new Vector3(90, 0, 0));
        });
        Run(world, 60, Input(forward: 1));
        Assert.Equal(1.25f, Where(world).Y, 0.05f);
        Run(world, 240, Input(forward: 1));
        Assert.Equal(0.95f, Where(world).Y, 0.05f);
        Assert.Equal(-11.13f, Where(world).Z, 0.06f);

        // Pushing into a wall at an angle slides along it, and it lets go cleanly.
        Run(world, 60, Input(forward: 1, yaw: 45));
        Assert.True(Where(world).X < -1.5f);
        float x = Where(world).X;
        Run(world, 60, Input(forward: -1));
        Assert.True(Where(world).Z > -8);
        Assert.Equal(x, Where(world).X, 0.4f);
    }

    [Fact]
    public void Player_ShovesLightThings_AndIsStoppedByHeavyOnes()
    {
        _level.Write("heavy.crate", """{ "tag": "crate", "version": 1, "mass": 5000 }""");
        World world = StartWithPlayer(() =>
        {
            _level.Place("crates", "ball.crate", new Vector3(0, 0.5f, -3), "light");
            _level.Place("crates", "heavy.crate", new Vector3(10, 0.5f, 0), "heavy");
        });
        Run(world, 90, Input(forward: 1));
        Assert.True(_level.Find(world, "light").Position.Z < -4);
        world.Objects.SetTransform(world.Player.Biped, new Vector3(7, 1, 0), Quaternion.Identity);
        Run(world, 180, Input(forward: 1, yaw: -90));
        Assert.Equal(10, _level.Find(world, "heavy").Position.X, 0.1f);
        Assert.True(Where(world).X < 9.2f);
    }

    [Fact]
    public void Player_CanStandOnACrate()
    {
        World world = StartWithPlayer(() => _level.Place("crates", "box.crate", new Vector3(5, 0.5f, 0), "a"));
        world.Objects.SetTransform(world.Player.Biped, new Vector3(5, 3, 0), Quaternion.Identity);
        Run(world, 120, Input());
        Assert.Equal(1.95f, Where(world).Y, 0.06f);
        Assert.Equal(1, world.Bipeds.Get(world.Player.Biped).IsOnGround);

        // When it goes, so does the player.
        world.Evaluate("(object_destroy a)");
        Run(world, 60, Input());
        Assert.Equal(0.95f, Where(world).Y, 0.05f);
    }

    [Fact]
    public void Bipeds_GetInEachOthersWay()
    {
        World world = StartWithPlayer(() => _level.Place("bipeds", "trooper.biped", new Vector3(0, 0.97f, -4), "other"));
        Run(world, 180, Input(forward: 1));
        Assert.True(Where(world).Z > -3.4f, $"{Where(world)}");
        Assert.Equal(-4, _level.Find(world, "other").Position.Z, 0.01f);
    }

    // ---- Shooting ----

    /// <summary>The Phase 6 exit goal: every part of this is made of tags.</summary>
    [Fact]
    public void Shooting_PushesACrate()
    {
        World world = StartWithPlayer(() => _level.Place("crates", "box.crate", new Vector3(0, 0.5f, -8), "target"));
        Vector3 before = _level.Find(world, "target").Position;
        Run(world, 60, Input(pitch: -7, buttons: PlayerButtons.Fire));
        Assert.True(_level.Find(world, "target").Position.Z < before.Z - 0.3f);
        Run(world, 120, Input());
        Assert.Equal(0, CountType(world, ObjectType.Projectile));
        Assert.Equal(0, CountType(world, ObjectType.EffectInstance));
    }

    [Fact]
    public void Automatic_FiresAtItsRate_RunsDry_AndReloads()
    {
        World world = StartWithPlayer();
        Run(world, 1, Input(buttons: PlayerButtons.Fire));
        Assert.Equal(5, Rounds());
        Run(world, 5, Input(buttons: PlayerButtons.Fire));
        Assert.Equal(5, Rounds());
        Run(world, 1, Input(buttons: PlayerButtons.Fire));
        Assert.Equal(4, Rounds());
        Run(world, 24, Input(buttons: PlayerButtons.Fire));
        Assert.Equal(0, Rounds());

        // Still holding the trigger: it reloads by itself, then carries on.
        Run(world, 66, Input(buttons: PlayerButtons.Fire));
        Assert.InRange(Rounds(), 4, 5);
        Assert.Equal(4, world.Bipeds.GetWeapon(world.Player.Biped)!.Value.Data.SpareRounds);
        Run(world, 400, Input(buttons: PlayerButtons.Fire));
        Assert.Equal(0, Rounds());
        Assert.Equal(0, world.Bipeds.GetWeapon(world.Player.Biped)!.Value.Data.SpareRounds);

        int Rounds() => world.Bipeds.GetWeapon(world.Player.Biped)!.Value.Data.Rounds;
    }

    [Fact]
    public void SemiAutomatic_FiresOncePerPress()
    {
        World world = StartWithPlayer();
        Run(world, 1, Input(buttons: PlayerButtons.SwapWeapon));
        Run(world, 60, Input(buttons: PlayerButtons.Fire));
        Assert.Equal(11, world.Bipeds.GetWeapon(world.Player.Biped)!.Value.Data.Rounds);
        Run(world, 5, Input());
        Run(world, 60, Input(buttons: PlayerButtons.Fire));
        Assert.Equal(10, world.Bipeds.GetWeapon(world.Player.Biped)!.Value.Data.Rounds);
    }

    [Fact]
    public void Bullets_HurtShieldsFirst_AndShieldsComeBack()
    {
        World world = StartWithPlayer(() => _level.Place("bipeds", "trooper.biped", new Vector3(0, 0.97f, -8), "target"));
        DatumHandle target = _level.FindHandle(world, "target");
        Run(world, 1, Input(buttons: PlayerButtons.Fire));
        Run(world, 10, Input());
        Assert.Equal((50f, 25f), (world.Bipeds.Get(target).Health, world.Bipeds.Get(target).Shield));
        Run(world, 120, Input());
        Assert.Equal(50, world.Bipeds.Get(target).Shield);

        // Three hits go through the shield. Health does not come back.
        Run(world, 13, Input(buttons: PlayerButtons.Fire));
        Run(world, 200, Input());
        Assert.Equal((25f, 50f), (world.Bipeds.Get(target).Health, world.Bipeds.Get(target).Shield));
        Assert.Equal(75, world.Evaluate("(object_health target)").Value.AsReal);
    }

    [Fact]
    public void Killing_DropsWeapons_AndTheyCanBePickedUp()
    {
        World world = StartWithPlayer(() => _level.Place("bipeds", "trooper.biped", new Vector3(0, 0.97f, -3), "target"));
        Assert.Equal(4, CountType(world, ObjectType.Weapon));
        Run(world, 40, Input(buttons: PlayerButtons.Fire));
        Assert.True(_level.FindHandle(world, "target").IsNone);
        Assert.Equal(4, CountType(world, ObjectType.Weapon));
        Run(world, 30, Input(forward: 1));
        Run(world, 60, Input());
        DatumHandle before = world.Bipeds.Get(world.Player.Biped).Weapon;
        Run(world, 1, Input(buttons: PlayerButtons.PickUp));
        BipedData player = world.Bipeds.Get(world.Player.Biped);
        Assert.NotEqual(before, player.Weapon);
        Assert.True(world.Objects.Exists(before));
        Run(world, 60, Input());
        Assert.Equal(4, CountType(world, ObjectType.Weapon));

        // The one that was swapped out fell to the floor.
        Assert.InRange(world.Objects.Get(before).Position.Y, 0, 0.4f);
    }

    [Fact]
    public void Walls_StopBullets()
    {
        World world = StartWithPlayer(() =>
        {
            _level.Place("scenery", "wall.scenery", new Vector3(0, 5, -4), "", new Vector3(90, 0, 0));
            _level.Place("bipeds", "trooper.biped", new Vector3(0, 0.97f, -8), "target");
        });
        Run(world, 60, Input(buttons: PlayerButtons.Fire));
        Assert.Equal(100, world.Evaluate("(object_health target)").Value.AsReal);
    }

    // ---- Grenades ----

    [Fact]
    public void Grenade_Bounces_ThenGoesOff()
    {
        World world = StartWithPlayer(() =>
        {
            _level.Place("bipeds", "trooper.biped", new Vector3(0, 0.97f, -14), "near");
            _level.Place("crates", "box.crate", new Vector3(3, 0.5f, -13), "box");
        });
        Run(world, 1, Input(buttons: PlayerButtons.Grenade));
        Assert.Equal(3, world.Bipeds.Get(world.Player.Biped).Grenades);
        float lowest = float.MaxValue;
        bool roseAgain = false;
        for (int i = 0; i < 110; i++)
        {
            world.Update(Input());
            foreach (DatumHandle handle in world.Objects)
            {
                if (world.Objects.Get(handle) is { Type: ObjectType.Projectile } grenade)
                {
                    Assert.True(grenade.Position.Y > 0.09f, "It went through the floor.");
                    roseAgain |= grenade.Position.Y > lowest + 0.1f;
                    lowest = Math.Min(lowest, grenade.Position.Y);
                }
            }
        }

        Assert.True(roseAgain);
        Assert.Equal(100, world.Evaluate("(object_health near)").Value.AsReal);
        Vector3 box = _level.Find(world, "box").Position;
        Run(world, 120, Input());
        Assert.Equal(0, CountType(world, ObjectType.Projectile));
        Assert.True(world.Evaluate("(object_health near)").Value.AsReal < 100);
        Assert.True(Vector3.Distance(box, _level.Find(world, "box").Position) > 0.3f);
        Assert.Equal(100, world.Bipeds.Get(world.Player.Biped).Health + world.Bipeds.Get(world.Player.Biped).Shield);
    }

    [Fact]
    public void Explosions_DoNotReachThroughWalls()
    {
        World world = StartWithPlayer(() =>
        {
            _level.Place("scenery", "wall.scenery", new Vector3(0, 5, -6), "", new Vector3(90, 0, 0));
            _level.Place("bipeds", "trooper.biped", new Vector3(0, 0.97f, -7.5f), "hidden");
            _level.Place("bipeds", "trooper.biped", new Vector3(2, 0.97f, -4), "exposed");
        });
        Run(world, 1, Input(pitch: -20, buttons: PlayerButtons.Grenade));
        Run(world, 160, Input());
        Assert.Equal(100, world.Evaluate("(object_health hidden)").Value.AsReal);
        Assert.True(world.Evaluate("(object_health exposed)").Value.AsReal < 100);
    }

    // ---- Dying and coming back ----

    [Fact]
    public void Player_ComesBack_AtAStart()
    {
        World world = StartWithPlayer();
        DatumHandle first = world.Player.Biped;
        Run(world, 60, Input(forward: 1));

        // They throw a grenade, and die some way from where they started. The view no longer goes far enough
        // down to drop one at their own feet, so it is not the grenade that does it.
        Run(world, 1, Input(forward: 1, pitch: -85.5f, buttons: PlayerButtons.Grenade));
        world.Bipeds.Kill(first);
        Run(world, 150, Input());
        Assert.True(world.Player.Biped.IsNone);
        Run(world, 200, Input());
        Assert.False(world.Player.Biped.IsNone);
        Assert.NotEqual(first, world.Player.Biped);
        Assert.True(Vector3.Distance(Where(world), new Vector3(0, 0.95f, 0)) < 0.1f);
        Assert.Equal(4, world.Bipeds.Get(world.Player.Biped).Grenades);
    }

    [Fact]
    public void FallingOutOfTheLevel_BringsThePlayerBack_AndTidiesUp()
    {
        World world = StartWithPlayer(() => _level.Place("crates", "box.crate", new Vector3(70, 1, 0), "lost"));
        DatumHandle first = world.Player.Biped;
        world.Objects.SetTransform(first, new Vector3(60, 1, 0), Quaternion.Identity);
        Run(world, 700, Input());
        Assert.NotEqual(first, world.Player.Biped);
        Assert.Equal(0.95f, Where(world).Y, 0.05f);
        Assert.True(_level.FindHandle(world, "lost").IsNone);

        // The floor, the player and their two weapons. What the first one dropped fell too.
        Assert.Equal(4, world.Objects.Count);
    }

    [Fact]
    public void Possess_MovesThePlayerToAnotherBiped()
    {
        World world = StartWithPlayer(() => _level.Place("bipeds", "trooper.biped", new Vector3(5, 0.97f, 0), "other"));
        DatumHandle first = world.Player.Biped;
        Run(world, 10, Input(forward: 1));
        world.Player.Possess(_level.FindHandle(world, "other"));
        Run(world, 60, Input(forward: 1));
        Vector3 left = world.Objects.Get(first).Position;
        Run(world, 60, Input(forward: 1));
        Assert.Equal(left, world.Objects.Get(first).Position);
        Assert.True(_level.Find(world, "other").Position.Z < -8);
        Assert.Throws<ArgumentException>(() => world.Player.Possess(world.Bipeds.Get(first).Weapon));
    }

    // ---- Extreme tags ----

    /// <summary>
    /// Jolt is native code, so a bad value could take down the whole program.
    /// Every value here is one that Lifeworker allows.
    /// </summary>
    [Fact]
    public void ExtremeButValidTags_NeverCrashOrBreakNumbers()
    {
        var random = new Random(12);
        string[] kinds = ["crate", "scenery", "biped", "weapon", "projectile", "damage_effect", "actor", "actor_variant", "physics_settings"];
        for (int round = 0; round < 40; round++)
        {
            using var level = new TestLevel();
            foreach (string kind in kinds)
            {
                TagDefinition definition = TagTypes.Engine.Find(kind)!;
                Tag tag = definition.CreateTag();
                foreach (TagField field in definition.Struct.Fields.Where(_ => random.Next(2) == 0))
                {
                    object? value = field.Kind switch
                    {
                        TagFieldKind.Real => Pick(field),
                        TagFieldKind.Integer => (int)Pick(field),
                        TagFieldKind.Vector => new Vector3(Pick(field), Pick(field), Pick(field)),
                        TagFieldKind.Choice => field.MakeChoice(field.Choices[random.Next(field.Choices.Length)].Value),
                        TagFieldKind.Boolean => random.Next(2) == 0,
                        TagFieldKind.Bounds => Pick(field) is float most ? new TagBounds(Math.Min(Pick(field), most), most) : null,
                        _ => null,
                    };
                    tag = value is null ? tag : (Tag)definition.Struct.With(tag, field, value);
                }

                foreach ((string name, string target) in new[]
                {
                    ("projectile", "x.projectile"), ("impact_damage", "x.damage_effect"), ("detonation_damage", "x.damage_effect"),
                    ("grenade", "x.projectile"), ("weapon", "x.weapon"), ("second_weapon", "x.weapon"),
                    ("actor_definition", "x.actor"), ("unit", "x.biped"),
                })
                {
                    if (definition.Struct.Fields.FirstOrDefault(field => field.Name == name) is TagField field)
                    {
                        tag = (Tag)definition.Struct.With(tag, field, field.MakeReference(level.FindTag(target)));
                    }
                }

                if (tag is ActorTag { CentralVisionAngle: float central, MaxVisionAngle: float widest } && central > widest)
                {
                    tag = (Tag)TagEdits.Set(definition.Struct, tag, "central_vision_angle", widest);
                }

                // The player is always on one side, so actors on another have someone to look for.
                level.WriteTag($"x.{kind}", tag is BipedTag ? (Tag)TagEdits.Set(definition.Struct, tag, "default_team", Team.Enemy) : tag);
            }

            level.Set("physics", level.Field("physics").MakeReference(level.FindTag("x.physics_settings")));
            level.AddFloor();
            level.SetPlayer("x.biped", Vector3.Zero);
            level.Place("scenery", "x.scenery", new Vector3(0, -2, 0));
            level.Place("bipeds", "x.biped", new Vector3(0, 3, -4));
            level.Place("actors", "x.actor_variant", new Vector3(3, 3, -4));
            level.Place("weapons", "x.weapon", new Vector3(1, 3, 1));
            for (int i = 0; i < 4; i++)
            {
                level.Place("crates", "x.crate", new Vector3(i % 2, 3 + i, -2), "", new Vector3(i * 30, i * 20, 0));
            }

            if (round % 4 == 0)
            {
                try
                {
                    level.GeneratePathfinding();
                }
                catch (Engine.Core.Importing.ImportException)
                {
                    // Scenery a kilometer wide makes a level too big to find paths in. Being told so is not a crash,
                    // and the level then runs without paths, as the other rounds do.
                }
            }

            World world = level.Start();
            var save = new byte[world.SnapshotSize];
            foreach (PlayerInput input in MakeInput(150, round))
            {
                world.Update(input);
                foreach (DatumHandle handle in world.Objects)
                {
                    ObjectData data = world.Objects.Get(handle);
                    Assert.True(float.IsFinite(data.Position.Length()) && float.IsFinite(data.Rotation.Length()),
                        $"Round {round}, tick {world.Tick}: a {data.Type} is at {data.Position}.");
                }
            }

            world.Save(save);
            Assert.True(world.TryRestore(save));
        }

        // The very least, the very most, or somewhere between on every scale.
        float Pick(TagField field) => random.Next(4) switch
        {
            0 => field.Min,
            1 => field.Max,
            _ when field.Min > 0 => field.Min * MathF.Pow(field.Max / field.Min, random.NextSingle()),
            _ => field.Min + (field.Max - field.Min) * MathF.Pow(random.NextSingle(), 4),
        };
    }

    // ---- Determinism ----

    /// <summary>A minute of someone running, jumping, shooting and throwing grenades at everything.</summary>
    private static List<PlayerInput> MakeInput(int ticks, int seed)
    {
        var random = new Random(seed);
        var inputs = new List<PlayerInput>();
        float yaw = 0, pitch = 0, turn = 0;
        Vector2 move = default;
        PlayerButtons held = default;
        for (int i = 0; i < ticks; i++)
        {
            if (i % 20 == 0)
            {
                move = new Vector2(random.Next(-1, 2), random.Next(-1, 2));
                turn = random.NextSingle() * 0.1f - 0.05f;
                held = random.Next(3) > 0 ? PlayerButtons.Fire : PlayerButtons.None;
            }

            yaw += turn;
            pitch = MathF.Sin(i * 0.02f) * 0.5f - 0.1f;
            PlayerButtons tapped = random.Next(25) == 0 ? (PlayerButtons)(1 << random.Next(1, 6)) : PlayerButtons.None;
            inputs.Add(PlayerInput.From(move, yaw, pitch, held | tapped));
        }

        return inputs;
    }

    private Level MakeArena()
    {
        _level.AddFloor();
        _level.AddWalls();
        _level.SetPlayer("trooper.biped", new Vector3(0, 0, 3));
        _level.Place("bipeds", "trooper.biped", new Vector3(-2, 0.97f, -2), "x");
        _level.Place("bipeds", "trooper.biped", new Vector3(2, 0.97f, -2), "y");
        for (int i = 0; i < 24; i++)
        {
            string crate = i % 3 == 0 ? "ball.crate" : "box.crate";
            _level.Place("crates", crate, new Vector3(i % 4 - 1.5f, 1 + i / 4, i / 2 % 2 - 0.5f), $"c{i}");
        }

        return _level.Load();
    }

    [Fact]
    public void Firefight_ReplaysExactly()
    {
        Level level = MakeArena();
        List<PlayerInput> input = MakeInput(1500, 3);
        ulong[] expected = Replay.Run(level, 9, 1500, [], input, new Engine.Core.Scripting.TextScriptOutput(TextWriter.Null));
        Assert.Equal(expected.Length, expected.Distinct().Count());
        for (int i = 0; i < 5; i++)
        {
            Assert.Equal(expected, Replay.Run(level, 9, 1500, [], input, new Engine.Core.Scripting.TextScriptOutput(TextWriter.Null)));
        }
    }

    [Fact]
    public void Firefight_RestoresExactly_FromAnyMoment()
    {
        Level level = MakeArena();
        const int Ticks = 1200;
        List<PlayerInput> input = MakeInput(Ticks, 4);
        World whole = _level.Start(level, 2);
        var checksums = new ulong[Ticks + 1];
        var saves = new List<(int Tick, byte[] Data)>();
        int projectiles = 0;
        for (int tick = 0; tick < Ticks; tick++)
        {
            checksums[tick] = whole.Checksum();
            if (tick % 37 == 0)
            {
                saves.Add((tick, new byte[whole.SnapshotSize]));
                whole.Save(saves[^1].Data);
                projectiles += CountType(whole, ObjectType.Projectile);
            }

            whole.Update(input[tick]);
        }

        checksums[Ticks] = whole.Checksum();
        Assert.True(projectiles > 10, "The snapshots should catch some projectiles in the air.");
        World other = _level.Start(level, 77);
        foreach ((int start, byte[] save) in saves)
        {
            Assert.True(other.TryRestore(save));
            for (int tick = start; tick < Math.Min(start + 120, Ticks); tick++)
            {
                Assert.True(checksums[tick] == other.Checksum(), $"From {start}, tick {tick} is different.");
                other.Update(input[tick]);
            }
        }
    }

    [Fact]
    public void Firefight_DoesNotAllocate()
    {
        World world = _level.Start(MakeArena(), 2);
        List<PlayerInput> input = MakeInput(5000, 5);
        int next = 0;
        SteadyState.AssertNoAllocation(() =>
        {
            for (int i = 0; i < 400; i++)
            {
                world.Update(input[next++ % input.Count]);
            }
        });
    }
}
