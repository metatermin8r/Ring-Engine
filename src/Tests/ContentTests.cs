using System.Numerics;
using Engine.Core.Objects;
using Engine.Core.Simulation;
using Engine.Core.Tags;

namespace Tests;

/// <summary>
/// What is in the repository for the engine to play: the trooper's clips for throwing
/// itself about, and who carries the seeker. The engine plays a clip if a character
/// has one, so a character without one just goes without.
/// </summary>
public sealed class ContentTests
{
    private static TagLibrary Library => new(Path.Combine(Repository.Root, "tags"), TagTypes.Engine);

    private static World Start(string level) => new(Level.Load(Library.Load(level)!), new ScriptLog());

    /// <summary>How many living enemies carry a weapon whose shots home, and how many carry any.</summary>
    private static (int Seekers, int Armed) CountSeekers(World world)
    {
        (int seekers, int armed) = (0, 0);
        foreach (DatumHandle details in world.State.Bipeds)
        {
            BipedData biped = world.State.Bipeds.Get(details);
            if (biped.Team == Team.Enemy && !biped.IsDead && !biped.Weapon.IsNone)
            {
                armed++;
                seekers += ((WeaponTag)world.Objects.GetDefinition(biped.Weapon)).Projectile.Tag!.GuidedAngularVelocity > 0 ? 1 : 0;
            }
        }

        return (seekers, armed);
    }

    [Fact]
    public void TheCoilPistol_ChargesOnItsOneButton_AndTheSkirmisherHoldsItLongEnough()
    {
        // Set up as Halo's plasma pistol is: the first trigger charges, and charged it fires the second trigger's shot.
        var pistol = (WeaponTag)Library.Load("objects/weapons/coil/coil_pistol.weapon")!.Tag;
        Assert.False(pistol.IsAutomatic);
        Assert.True(pistol.ChargingTime > 0);
        Assert.Equal(OverchargedAction.None, pistol.OverchargedAction);
        Assert.Equal(SecondaryTriggerMode.Normal, pistol.SecondaryTriggerMode);
        Assert.False(pistol.SecondaryTriggerOverridesGrenades);
        WeaponTrigger charged = Assert.Single(pistol.SecondaryTrigger);
        Assert.NotNull(charged.Projectile.Tag);
        Assert.NotSame(pistol.Projectile.Tag, charged.Projectile.Tag);

        // A charged shot leaves it too hot to fire, as a charged shot should.
        Assert.True(charged.HeatGeneratedPerRound >= pistol.OverheatedThreshold);

        // The enemy that carries it holds the trigger for a whole burst, so its shortest burst must outlast the charge.
        var skirmisher = (ActorVariantTag)Library.Load("objects/characters/trooper/skirmisher.actor_variant")!.Tag;
        Assert.Equal("objects/weapons/coil/coil_pistol.weapon", skirmisher.Weapon.Slot!.Path);
        Assert.Equal(SpecialFireMode.Overcharge, skirmisher.SpecialFireMode);
        Assert.True(skirmisher.SpecialFireChance > 0);
        Assert.True(skirmisher.BurstDuration.Min > pistol.ChargingTime);
    }

    [Fact]
    public void TheGrenadier_FiresItsLauncherWithTheGrenadeButton()
    {
        var rifle = (WeaponTag)Library.Load("objects/weapons/rifle/grenadier.weapon")!.Tag;
        Assert.True(rifle.SecondaryTriggerOverridesGrenades);
        Assert.Equal(SecondaryTriggerMode.Normal, rifle.SecondaryTriggerMode);
        WeaponTrigger launcher = Assert.Single(rifle.SecondaryTrigger);
        Assert.NotNull(launcher.Projectile.Tag!.DetonationDamage.Tag);
        Assert.InRange(launcher.RoundsPerShot, 2, rifle.Magazine);
    }

    [Theory]
    [InlineData("levels/room/room.scenario")]
    [InlineData("levels/yard.scenario")]
    public void BothNewWeapons_LieNearWhereThePlayerStarts(string level)
    {
        using World world = Start(level);
        world.Update();
        Vector3 player = world.Objects.Get(world.State.Player.Biped).Position;
        var near = new List<string>();
        foreach (DatumHandle handle in world.Objects)
        {
            ObjectData data = world.Objects.Get(handle);
            if (data.Type == ObjectType.Weapon && world.State.Weapons.Get(data.Details).Owner.IsNone && Vector3.Distance(data.Position, player) < 4)
            {
                near.Add(world.Level.Definitions[data.Definition].Path);
            }
        }

        Assert.Contains("objects/weapons/coil/coil_pistol.weapon", near);
        Assert.Contains("objects/weapons/rifle/grenadier.weapon", near);
        Assert.Contains("objects/weapons/rifle/marksman.weapon", near);
        Assert.Contains("objects/weapons/rifle/volley.weapon", near);
    }

    [Fact]
    public void TheVolleyRifle_LoadsMoreOfItsOwnShots_WithTheGrenadeButton()
    {
        var rifle = (WeaponTag)Library.Load("objects/weapons/rifle/volley.weapon")!.Tag;
        Assert.Equal(SecondaryTriggerMode.LoadsMultiplePrimaryAmmunition, rifle.SecondaryTriggerMode);
        Assert.True(rifle.LoadsShots && rifle.SecondaryTriggerOverridesGrenades);
        Assert.InRange(rifle.MaximumAlternateShotsLoaded, 1, rifle.Magazine - 1);
        Assert.NotNull(Assert.Single(rifle.SecondaryTrigger).ChargingEffect.Tag);
    }

    [Fact]
    public void TheBuggysGun_GetsHot_AndCoolsAgain()
    {
        var gun = (WeaponTag)Library.Load("objects/vehicles/buggy/gun.weapon")!.Tag;
        Assert.True(gun.HeatsUp);

        // At its full rate it gains heat faster than it loses it, so held down it overheats.
        Assert.True(gun.HeatGeneratedPerRound * gun.FinalShotsPerSecond > gun.HeatLossPerSecond);
        Assert.True(gun.OverheatedHeatLossPerSecond > 0);
    }

    [Fact]
    public void TheYardsSleepers_AreAsleepWhenTheyArePlaced_AndAShotWakesThem()
    {
        using World world = Start("levels/yard.scenario");
        for (int i = 0; i < 30; i++)
        {
            world.Update();
        }

        Assert.Null(world.Evaluate("(sleepers)").Error);
        world.Update();
        Assert.Equal(2, world.Evaluate("(ai_living_count sleepers)").Value.AsInteger);
        DatumHandle first = world.Evaluate("(list_get (ai_actors sleepers) 0)").Value.AsHandle;
        DatumHandle second = world.Evaluate("(list_get (ai_actors sleepers) 1)").Value.AsHandle;
        for (int i = 0; i < 120; i++)
        {
            world.Update();
        }

        Assert.True(world.Actors.IsAsleep(first) && world.Actors.IsAsleep(second), "They should sleep through the yard as it starts.");

        // A loud noise beside them.
        world.Actors.MakeNoise(NoiseVolume.Loud, world.Objects.Get(first).Position + new Vector3(2, 0, 0), world.State.Player.Biped, isAtSource: true);
        world.Update();
        world.Update();
        Assert.False(world.Actors.IsAsleep(first) || world.Actors.IsAsleep(second));
    }

    [Fact]
    public void TheScout_IsABuggyWhoseDriverWorksItsGun()
    {
        var scout = (VehicleTag)Library.Load("objects/vehicles/buggy/scout.vehicle")!.Tag;
        Assert.Empty(scout.FindWarnings());
        Assert.Equal(-1, scout.FindSeat(VehicleSeatType.Gunner));
        Assert.Equal(scout.FindSeat(VehicleSeatType.Driver), scout.FindGunnerSeat());

        // In the yard, a player who gets in has the gun, and firing fires it.
        using World world = Start("levels/yard.scenario");
        for (int i = 0; i < 30; i++)
        {
            world.Update();
        }

        Assert.Null(world.Evaluate("(vehicle_load_magic scout \"driver\" (players))").Error);
        DatumHandle player = world.State.Player.Biped;
        Assert.True(world.Bipeds.GetWeaponInUse(player) is { IsMounted: true });
        for (int i = 0; i < 20; i++)
        {
            world.Update(PlayerInput.From(Vector2.Zero, 0, 0, PlayerButtons.Fire));
        }

        Assert.True(world.Bipeds.GetWeaponInUse(player)!.Value.Data.LastShot > 0);
    }

    [Fact]
    public void InTheYard_WhoeverRidesWithThePlayer_IsWhoSpeaks_AndCoilBoltsAreHalfKeptFromRiders()
    {
        using World world = Start("levels/yard.scenario");
        for (int i = 0; i < 30; i++)
        {
            world.Update();
        }

        // On foot there is nobody in the player's vehicle, so it cannot begin.
        Assert.False(world.Evaluate("(ai_conversation ride)").Value.AsBoolean);
        Assert.Null(world.Evaluate("(vehicle_load_magic buggy \"driver\" (players))").Error);
        Assert.Null(world.Evaluate("(vehicle_load_magic buggy \"passenger\" (list_get (ai_actors crew) 0))").Error);
        DatumHandle rider = world.Evaluate("(list_get (vehicle_riders buggy) 1)").Value.AsHandle;
        Assert.True(world.Evaluate("(ai_conversation ride)").Value.AsBoolean);
        int talk = world.Level.Scenario.AiConversations.ToList().FindIndex(item => item.Name == "ride");
        DatumHandle speaker = world.Actors.Conversations.States[talk].Speakers[0];
        Assert.False(speaker.IsNone);
        Assert.Equal(world.State.Player.Biped, world.Vehicles.FindDriver(world.Bipeds.Get(speaker).Vehicle));
        Assert.NotEqual(world.State.Player.Biped, speaker);
        Assert.False(rider.IsNone);

        var bolt = (DamageEffectTag)Library.Load("objects/weapons/coil/coil_bolt.damage_effect")!.Tag;
        Assert.Equal(0.5f, bolt.VehiclePassthroughPenalty);
    }

    [Fact]
    public void TheJammedRifle_HasATriggerThatSticks_AndLiesInTheYard()
    {
        var rifle = (WeaponTag)Library.Load("objects/weapons/rifle/jammed.weapon")!.Tag;
        Assert.True((rifle.TriggerFlags & TriggerFlags.SticksWhenDropped) != 0);
        Assert.True(rifle.Magazine > 0, "It must run out, or it would never stop.");
        using World world = Start("levels/yard.scenario");
        world.Update();
        Assert.False(world.Evaluate("(list_get jammed 0)").Value.AsHandle.IsNone);
    }

    [Fact]
    public void TheRoomsFirstConversation_NamesWhoeverSpeaksFirst()
    {
        var room = (ScenarioTag)Library.Load("levels/room/room.scenario")!.Tag;
        Assert.Equal("spokesman", Assert.Single(room.ObjectNames).Name);
        Assert.Contains(room.AiConversations, talk => talk.Participants.Any(part => part.SetNewName == "spokesman"));
        Assert.Contains("spokesman", room.Script, StringComparison.Ordinal);
    }

    [Fact]
    public void TheTrooper_HasClipsForSleeping()
    {
        var graph = (AnimationGraphTag)Library.Load("objects/characters/trooper/trooper.animation_graph")!.Tag;
        Assert.True(graph.HasUnit(AnimationGraphTag.Asleep));
        Assert.True(graph.FindExactly(AnimationGraphTag.Asleep, "rifle", AnimationAction.Idle) >= 0);
        Assert.False(graph.HasUnit("no such set"));
    }

    [Fact]
    public void TheRoom_NamesTheYardAsTheLevelAfterIt_AndItsCrateIsWhereWinningIs()
    {
        TagLibrary library = Library;
        var room = (ScenarioTag)library.Load("levels/room/room.scenario")!.Tag;
        Assert.Equal("levels/yard.scenario", room.NextLevel);
        Assert.True(library.Load(room.NextLevel) is { State: TagState.Loaded, Tag: ScenarioTag });
        Assert.Contains("(game_won)", room.Script, StringComparison.Ordinal);

        using World world = Start("levels/room/room.scenario");
        world.Update();
        Assert.Null(world.Evaluate("(object_create reward)").Error);
        Assert.True(world.Evaluate("(volume_test_object prize reward)").Value.AsBoolean);
    }

    [Fact]
    public void TheMarksmanRifle_ZoomsTwice_AndIsOnlyExactAndHelpedWhenZoomed()
    {
        var rifle = (WeaponTag)Library.Load("objects/weapons/rifle/marksman.weapon")!.Tag;
        Assert.Equal((2, 2f, 8f), (rifle.ZoomLevels, rifle.FindMagnification(1), rifle.FindMagnification(2)));
        Assert.True(rifle.AimAssistsOnlyWhenZoomed);
        Assert.True((rifle.TriggerFlags & TriggerFlags.UseErrorWhenUnzoomed) != 0);
        Assert.True(rifle.MinimumError > 1, "Fired from the hip it should stray.");
        Assert.Equal(MovementPenalized.WhenZoomed, rifle.MovementPenalized);
        Assert.NotNull(rifle.ZoomInEffect.Tag!.Sound.Tag);
        Assert.NotNull(rifle.ZoomOutEffect.Tag!.Sound.Tag);

        // The pistol has one step, and the buggy's gun spins up.
        var pistol = (WeaponTag)Library.Load("objects/weapons/pistol/pistol.weapon")!.Tag;
        Assert.Equal((1, 2f), (pistol.ZoomLevels, pistol.FindMagnification(1)));
        var gun = (WeaponTag)Library.Load("objects/vehicles/buggy/gun.weapon")!.Tag;
        Assert.True(gun.FinalShotsPerSecond > gun.ShotsPerSecond && gun.AccelerationTime > 0);
    }

    [Fact]
    public void TheSkirmisherInTheRoom_FiresChargedShots()
    {
        // It comes to the door with the second wave. A charge is lost if it has to dive from a grenade or is shot dead
        // while it holds the trigger, so one game may see none. Of five games, each half a minute, some must.
        Level room = Level.Load(Library.Load("levels/room/room.scenario")!);
        int games = 0;
        for (ulong seed = 0; seed < 5; seed++)
        {
            using var world = new World(room, new ScriptLog(), seed);
            world.Update();
            Assert.Null(world.Evaluate("(ai_place backup)").Error);
            bool charged = false;
            for (int i = 0; i < 1800 && !charged; i++)
            {
                world.Update();
                foreach (DatumHandle handle in world.Objects)
                {
                    ObjectData data = world.Objects.Get(handle);
                    charged |= data.Type == ObjectType.Projectile && world.Level.Definitions[data.Definition].Path == "objects/weapons/coil/coil_charge.projectile";
                }
            }

            games += charged ? 1 : 0;
        }

        Assert.True(games > 0, "Nobody fired a charged bolt in any of five games.");
    }

    [Fact]
    public void TheYard_HasIceAndSandToDriveOn_AndLavaThatHurts()
    {
        // The globals say how ice and sand hold a vehicle, and the yard has a slab of each.
        var globals = (GlobalsTag)Library.Load("globals/globals.globals")!.Tag;
        Assert.True(globals.FindMaterial(MaterialType.Ice)!.GroundFrictionScale < 0.5f);
        Assert.True(globals.FindMaterial(MaterialType.Sand)!.GroundDepthScale > 1);
        using World world = Start("levels/yard.scenario");
        world.Update();
        var slabs = new List<MaterialType>();
        foreach (DatumHandle handle in world.Objects)
        {
            if (world.Objects.GetDefinition(handle) is SceneryTag scenery && scenery.Size.Y < 0.1f)
            {
                slabs.Add(scenery.MaterialType);
            }
        }

        Assert.Contains(MaterialType.Ice, slabs);
        Assert.Contains(MaterialType.Sand, slabs);

        // Standing on the lava takes the player's shield down, by the level's script. Standing anywhere else does not.
        DatumHandle player = world.State.Player.Biped;
        float whole = world.Bipeds.Get(player).Shield;
        for (int i = 0; i < 60; i++)
        {
            world.Update();
        }

        Assert.Equal(whole, world.Bipeds.Get(player).Shield);
        Assert.Null(world.Evaluate("(object_set_position (list_get (players) 0) -5 1 9)").Error);
        for (int i = 0; i < 60; i++)
        {
            world.Update();
        }

        Assert.True(world.Bipeds.Get(player).Shield < whole - 25);
    }

    [Fact]
    public void TheBuggy_HasAnEngineToHear_AndThrowsUpWhatItsWheelsSlipOn()
    {
        var buggy = (VehicleTag)Library.Load("objects/vehicles/buggy/buggy.vehicle")!.Tag;
        Assert.NotNull(buggy.SuspensionEffect.Tag);

        // Its engine goes round, and is louder and higher flat out than standing still.
        SoundTag engine = buggy.EngineSound.Tag!.Loop.Tag!;
        Assert.Equal(SoundClass.VehicleEngine, engine.SoundClass);
        Assert.True(engine.OneGainModifier > engine.ZeroGainModifier);
        Assert.True(engine.OnePitchModifier > engine.ZeroPitchModifier);

        // Dust as a rule, and something of their own for ice and for sand, which the yard has slabs of.
        MaterialEffectsTag thrown = buggy.MaterialEffects.Tag!;
        TagSlot dust = thrown.Find(MaterialEffectType.TireSlip, MaterialType.Stone)!;
        Assert.NotSame(dust, thrown.Find(MaterialEffectType.TireSlip, MaterialType.Ice));
        Assert.NotSame(dust, thrown.Find(MaterialEffectType.TireSlip, MaterialType.Sand));
        Assert.Null(thrown.Find(MaterialEffectType.Walk, MaterialType.Stone));
    }

    [Fact]
    public void TheTrooper_HasAClipForAMelee_AndForLandingSoftAndHard()
    {
        var graph = (AnimationGraphTag)Library.Load("objects/characters/trooper/trooper.animation_graph")!.Tag;
        foreach ((AnimationAction action, string name) in ((AnimationAction, string)[])
            [(AnimationAction.Melee, "stand rifle melee"), (AnimationAction.LandSoft, "stand rifle land-soft"), (AnimationAction.LandHard, "stand rifle land-hard")])
        {
            int clip = graph.FindExactly(AnimationGraphTag.Standing, "rifle", action);
            Assert.True(clip >= 0, $"The trooper has no clip for {action}.");
            Assert.Equal(name, graph.Animations[clip].Name);
            Assert.InRange(graph.GetDuration(clip), 0.3f, 1);
        }

        // A hard landing takes longer to get up from than a soft one.
        Assert.True(
            graph.GetDuration(graph.FindExactly(AnimationGraphTag.Standing, "rifle", AnimationAction.LandHard))
            > graph.GetDuration(graph.FindExactly(AnimationGraphTag.Standing, "rifle", AnimationAction.LandSoft)));
    }

    [Fact]
    public void TheTrooper_HasAClipForEachWayItThrowsItselfAbout()
    {
        var graph = (AnimationGraphTag)Library.Load("objects/characters/trooper/trooper.animation_graph")!.Tag;
        (AnimationAction Action, string Name)[] wanted =
        [
            (AnimationAction.DiveFront, "stand rifle dive-front"), (AnimationAction.DiveLeft, "stand rifle dive-left"),
            (AnimationAction.DiveRight, "stand rifle dive-right"), (AnimationAction.Vault, "stand rifle vault"),
            (AnimationAction.Mount, "stand rifle mount"), (AnimationAction.HoistCrouch, "stand rifle hoist-crouch"),
            (AnimationAction.HoistStand, "stand rifle hoist-stand"), (AnimationAction.Knock, "stand rifle knock"),
            (AnimationAction.Leap, "stand rifle leap"),
        ];
        int pelvis = graph.Nodes.ToList().FindIndex(node => node.Name == "pelvis");
        int head = graph.Nodes.ToList().FindIndex(node => node.Name == "head");
        Assert.True(pelvis >= 0 && head >= 0);
        foreach ((AnimationAction action, string name) in wanted)
        {
            int clip = graph.FindExactly(AnimationGraphTag.Standing, "rifle", action);
            Assert.True(clip >= 0, $"The trooper has no clip for {action}.");
            Assert.Equal(name, graph.Animations[clip].Name);

            // Each is over in under a second, as the jump or the shove it goes with is.
            Assert.InRange(graph.GetDuration(clip), 0.4f, 1);

            // A dive tips the whole body over, so it moves the hips. The others leave the hips to whatever is underneath.
            Assert.Equal(name.Contains("dive", StringComparison.Ordinal), graph.Moves(clip, pelvis));
        }

        // Crouched, it has none of them, and goes without.
        Assert.Equal(-1, graph.FindExactly(AnimationGraphTag.Crouching, "rifle", AnimationAction.DiveFront));
    }

    [Fact]
    public void ATrooperThatDives_PlaysItsDiveClip_OverWhateverElseItIsDoing()
    {
        using World world = Start("levels/walker.scenario");
        world.Update();
        DatumHandle trooper = DatumHandle.None;
        foreach (DatumHandle details in world.State.Bipeds)
        {
            BipedData biped = world.State.Bipeds.Get(details);
            trooper = biped.Team == Team.Enemy && trooper.IsNone ? biped.Object : trooper;
        }

        Assert.False(trooper.IsNone);
        var graph = ((BipedTag)world.Objects.GetDefinition(trooper)).AnimationGraph.Tag!;
        Assert.Equal(0, world.Bipeds.Get(trooper).Overlay);
        world.Bipeds.PlayOver(trooper, AnimationAction.DiveLeft);
        BipedData diving = world.Bipeds.Get(trooper);
        Assert.Equal("stand rifle dive-left", graph.Animations[diving.Overlay - 1].Name);
        Assert.Equal(world.Tick, diving.OverlayStart);
    }

    [Fact]
    public void SomeOfTheEnemies_InTheRoomAndRoundTheWalker_CarryTheSeeker()
    {
        // One of the two on the room's porch, and one of the two who come to the door once the player is half way across.
        using (World room = Start("levels/room/room.scenario"))
        {
            room.Update();
            Assert.Equal((1, 5), CountSeekers(room));
            Assert.Null(room.Evaluate("(ai_place backup)").Error);
            room.Update();
            Assert.Equal((2, 7), CountSeekers(room));
        }

        // One in each of the two groups on the ground that the walker goes past.
        using World walker = Start("levels/walker.scenario");
        walker.Update();
        Assert.Equal((2, 6), CountSeekers(walker));
    }
}
