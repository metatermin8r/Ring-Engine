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
