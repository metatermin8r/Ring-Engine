using System.Numerics;
using Engine.Core.Rendering;
using Engine.Core.Tags;

namespace Tests;

/// <summary>
/// Limbs that reach the weapon in hand: the IK layer of the poser. Tried on the
/// repository's own trooper, its first-person arms, the rifle and the pistol.
/// </summary>
public sealed class ReachTests
{
    private const string LeftHand = "left hand";

    private readonly TagLibrary _library = new(Path.Combine(Repository.Root, "tags"), TagTypes.Engine);
    private readonly Poser _poser = new();
    private readonly Matrix4x4[] _bones = new Matrix4x4[ModelTag.MaxNodes];

    private T Load<T>(string path)
        where T : Tag => (T)_library.Load(path)!.Tag;

    private ModelTag Trooper => Load<ModelTag>("objects/characters/trooper/trooper.model");

    private AnimationGraphTag Clips => Load<AnimationGraphTag>("objects/characters/trooper/trooper.animation_graph");

    private ModelTag Rifle => Load<ModelTag>("objects/weapons/rifle/rifle.model");

    private static int Node(ModelTag model, string name) => Enumerable.Range(0, model.Nodes.Count).First(i => model.Nodes[i].Name == name);

    /// <summary>Poses the trooper holding a weapon, with or without reaching, and says where the hand's marker and the weapon's ended up.</summary>
    private (Vector3 Hand, Vector3 Target, Vector3 Elbow, Vector3 Shoulder, Vector3 Wrist) Pose(
        ModelTag weapon, Playing playing, bool reaches, string label = "rifle")
    {
        ModelTag body = Trooper;
        AnimationGraphTag graph = Clips;
        _poser.FindBones(body, playing, _bones);
        (string hand, string grip) = graph.FindMarkers(AnimationGraphTag.Standing, label);
        Matrix4x4 place = _poser.FindHeld(body, hand, weapon, grip)!.Value;
        if (reaches)
        {
            _poser.ReachFor(body, graph.FindIkPoints(AnimationGraphTag.Standing, label), weapon, place, _bones);
        }

        Matrix4x4 target = Poser.FindRestMarker(weapon, weapon.FindMarker(LeftHand)) * place;
        return (
            _poser.FindMarker(body, body.FindMarker(LeftHand)).Translation, target.Translation,
            _poser.FindNode(Node(body, "l forearm")).Translation, _poser.FindNode(Node(body, "l upperarm")).Translation,
            _poser.FindNode(Node(body, "l hand")).Translation);
    }

    private Playing Idle(float seconds, float pitch = 0)
    {
        AnimationGraphTag graph = Clips;
        return new Playing(
            graph, graph.Find("stand", "rifle", AnimationAction.Idle), seconds,
            Aim: graph.FindExactly("stand", "rifle", AnimationAction.AimStill), Pitch: pitch);
    }

    [Fact]
    public void TheLeftHand_LandsOnTheWeaponsMarker_WhateverThePose()
    {
        foreach ((float seconds, float pitch) in new[] { (0f, 0f), (0.7f, 0.6f), (1.3f, -0.8f), (0.2f, 1.2f) })
        {
            var bare = Pose(Rifle, Idle(seconds, pitch), reaches: false);
            var reached = Pose(Rifle, Idle(seconds, pitch), reaches: true);
            Assert.True(Vector3.Distance(reached.Hand, reached.Target) < 0.002f, $"At {seconds} s it was {Vector3.Distance(reached.Hand, reached.Target)} m off.");

            // The bones are as long as they were, and the elbow is on the side the clip had it.
            Assert.Equal(Vector3.Distance(bare.Shoulder, bare.Elbow), Vector3.Distance(reached.Shoulder, reached.Elbow), 0.001f);
            Assert.Equal(Vector3.Distance(bare.Elbow, bare.Wrist), Vector3.Distance(reached.Elbow, reached.Wrist), 0.001f);
            Assert.Equal(bare.Shoulder, reached.Shoulder);
            Assert.True(Vector3.Dot(Bend(bare), Bend(reached)) > 0);
        }

        // Which way the elbow sticks out from the line between the shoulder and the wrist.
        static Vector3 Bend((Vector3 Hand, Vector3 Target, Vector3 Elbow, Vector3 Shoulder, Vector3 Wrist) pose)
        {
            Vector3 along = Vector3.Normalize(pose.Wrist - pose.Shoulder);
            Vector3 out_ = pose.Elbow - pose.Shoulder;
            return out_ - along * Vector3.Dot(out_, along);
        }
    }

    [Fact]
    public void TheRightHand_AndTheRestOfTheBody_AreLeftAlone()
    {
        ModelTag body = Trooper;
        Pose(Rifle, Idle(0.4f), reaches: false);
        Matrix4x4[] before = [.. _bones];
        Pose(Rifle, Idle(0.4f), reaches: true);
        var moved = Enumerable.Range(0, body.Nodes.Count).Where(i => before[i] != _bones[i]).Select(i => body.Nodes[i].Name).ToList();
        Assert.Equal(["l upperarm", "l forearm", "l hand"], moved);
    }

    [Fact]
    public void AWeaponHeldWithAnotherWeaponsClips_IsReachedForToo()
    {
        // The trooper has no clips for a pistol, so it holds one as it would a rifle, and its left hand is left in the air.
        var pistol = Load<ModelTag>("objects/weapons/pistol/pistol.model");
        var bare = Pose(pistol, Idle(0.5f), reaches: false, "pistol");
        var reached = Pose(pistol, Idle(0.5f), reaches: true, "pistol");
        Assert.True(Vector3.Distance(bare.Hand, bare.Target) > 0.1f);
        Assert.True(Vector3.Distance(reached.Hand, reached.Target) < 0.002f);
    }

    [Fact]
    public void WhileAClipMovesTheArm_ItLetsGoOfTheWeapon()
    {
        // Half way through reloading, the left hand is off at the magazine, and stays there.
        AnimationGraphTag graph = Clips;
        int reload = graph.FindExactly("stand", "rifle", AnimationAction.Reload1);
        Playing reloading = Idle(1) with { Overlay = reload, OverlaySeconds = graph.GetDuration(reload) / 2 };
        var bare = Pose(Rifle, reloading, reaches: false);
        var reached = Pose(Rifle, reloading, reaches: true);
        Assert.True(Vector3.Distance(bare.Hand, bare.Target) > 0.05f);
        Assert.Equal(bare.Hand, reached.Hand);

        // Once the clip is over the hand is back on the weapon.
        Playing after = Idle(1) with { Overlay = reload, OverlaySeconds = graph.GetDuration(reload) + 0.1f };
        var back = Pose(Rifle, after, reaches: true);
        Assert.True(Vector3.Distance(back.Hand, back.Target) < 0.002f);
    }

    [Fact]
    public void APlaceOutOfReach_HasTheArmGoStraightTowardsIt()
    {
        ModelTag body = Trooper;
        _poser.FindBones(body, Idle(0), _bones);
        var shoulder = _poser.FindNode(Node(body, "l upperarm")).Translation;
        float upper = Vector3.Distance(shoulder, _poser.FindNode(Node(body, "l forearm")).Translation);
        float lower = Vector3.Distance(_poser.FindNode(Node(body, "l forearm")).Translation, _poser.FindNode(Node(body, "l hand")).Translation);
        var far = new Vector3(-3, 2, -4);
        Assert.True(_poser.Reach(body, body.FindMarker(LeftHand), Matrix4x4.CreateTranslation(far), _bones));
        Vector3 wrist = _poser.FindNode(Node(body, "l hand")).Translation;
        Vector3 elbow = _poser.FindNode(Node(body, "l forearm")).Translation;
        Assert.Equal(upper + lower, Vector3.Distance(shoulder, wrist), 0.002f);
        Assert.True(Vector3.Dot(Vector3.Normalize(wrist - shoulder), Vector3.Normalize(elbow - shoulder)) > 0.999f);
    }

    [Fact]
    public void AMachineThatHasSunk_KeepsItsFeetWhereTheyWere_AndFoldsItsLegs()
    {
        var walker = Load<ModelTag>("objects/machines/walker/walker.model");
        var walk = Load<AnimationGraphTag>("objects/machines/walker/walker.animation_graph");
        string[] legs = ["leg_front_left", "leg_front_right", "leg_back_left", "leg_back_right"];
        int[] feet = [.. Enumerable.Range(0, walker.Markers.Count).Where(i => walker.Markers[i].Name.StartsWith(ModelTag.FootMarker, StringComparison.Ordinal))];
        Assert.Equal(4, feet.Length);

        // Part of the way along its walk, with two of its legs lifted, and sunk by a little, by half and all the way.
        foreach (float sunk in new[] { 0.4f, 1.6f, 3.2f })
        {
            _poser.FindBones(walker, Poser.FindDevicePlaying(walk, 0.31f), _bones);
            Vector3[] before = [.. feet.Select(foot => _poser.FindMarker(walker, foot).Translation)];
            var joints = legs.Select(leg => (
                Hip: _poser.FindNode(Node(walker, leg)).Translation,
                Knee: _poser.FindNode(Node(walker, leg + "_shin")).Translation,
                Ankle: _poser.FindNode(Node(walker, leg + "_foot")).Translation)).ToArray();
            Matrix4x4 hull = _bones[0];

            Assert.Equal(4, _poser.PlantFeet(walker, new Vector3(0, sunk, 0), _bones));
            Assert.Equal(hull, _bones[0]);
            for (int i = 0; i < 4; i++)
            {
                // Every foot is up by as much as the model went down, flat as it was, and so is back on the ground.
                Matrix4x4 foot = _poser.FindMarker(walker, feet[i]);
                Assert.True(Vector3.Distance(before[i] + new Vector3(0, sunk, 0), foot.Translation) < 0.002f, $"Foot {i} was {foot.Translation} after sinking {sunk}.");
                Assert.True(Vector3.Transform(Vector3.UnitY, Quaternion.CreateFromRotationMatrix(foot)).Y > 0.999f);
            }

            for (int i = 0; i < 4; i++)
            {
                // The hip is where it was, the bones are as long as they were, and the knee has gone in under the
                // hull: towards its middle, which is behind a front leg and ahead of a back one.
                Vector3 hip = _poser.FindNode(Node(walker, legs[i])).Translation;
                Vector3 knee = _poser.FindNode(Node(walker, legs[i] + "_shin")).Translation;
                Vector3 ankle = _poser.FindNode(Node(walker, legs[i] + "_foot")).Translation;
                Assert.Equal(joints[i].Hip, hip);
                Assert.Equal(Vector3.Distance(joints[i].Hip, joints[i].Knee), Vector3.Distance(hip, knee), 0.001f);
                Assert.Equal(Vector3.Distance(joints[i].Knee, joints[i].Ankle), Vector3.Distance(knee, ankle), 0.001f);
                float inward = Vector3.Dot(knee - hip, Vector3.Normalize((Matrix4x4.Identity.Translation - (hip - _poser.FindNode(0).Translation)) with { X = 0, Y = 0 }));
                float was = Vector3.Dot(joints[i].Knee - joints[i].Hip, Vector3.Normalize((-(joints[i].Hip - _poser.FindNode(0).Translation)) with { X = 0, Y = 0 }));
                Assert.True(inward > was + sunk * 0.2f, $"Leg {i}'s knee went {inward} m in, from {was}, after sinking {sunk}.");
            }
        }
    }

    [Fact]
    public void AModelWithNoFeet_IsLeftAsItWas()
    {
        ModelTag body = Trooper;
        _poser.FindBones(body, Idle(0), _bones);
        Matrix4x4[] before = [.. _bones];
        Assert.Equal(0, _poser.PlantFeet(body, new Vector3(0, 1, 0), _bones));
        Assert.Equal(before, _bones);
    }

    [Fact]
    public void AMarkerWithTooFewBonesAboveIt_OrNoSuchMarker_ChangesNothing()
    {
        ModelTag body = Trooper;
        _poser.FindBones(body, Idle(0), _bones);
        Matrix4x4[] before = [.. _bones];

        // A marker on no bone has nothing above it to bend.
        Assert.False(_poser.Reach(Rifle, Rifle.FindMarker("grip"), Matrix4x4.CreateTranslation(1, 1, 1), _bones));
        Assert.Equal(before, _bones);

        // A weapon with no marker of the name the point asks for is held as the clip has it.
        var none = Load<ModelTag>("objects/machines/door/door.model");
        _poser.ReachFor(body, Clips.FindIkPoints("stand", "rifle"), none, Matrix4x4.Identity, _bones);
        Assert.Equal(before, _bones);
    }

    [Fact]
    public void ThePlayersArms_ReachTheWeaponToo()
    {
        // The repository's first-person clips were made against their weapons, so they name no points of their own.
        // The trooper's do for a test: the same two markers, on the arms and on the rifle.
        var arms = Load<ModelTag>("objects/characters/trooper/arms.model");
        var graph = Load<AnimationGraphTag>("objects/weapons/rifle/first_person.animation_graph");
        Assert.Empty(graph.FirstPersonIkPoints);
        TagBlock<AnimationIkPoint> points = Clips.FindIkPoints("stand", "rifle");
        Assert.Equal((LeftHand, LeftHand), (points[0].Marker, points[0].AttachToMarker));
        Playing playing = Poser.FindFirstPersonPlaying(graph, new FirstPersonState(0.5f, Speed: 1));
        _poser.FindBones(arms, playing, _bones);
        Matrix4x4 place = _poser.FindHeld(arms, ModelTag.HandMarker, Rifle, ModelTag.GripMarker)!.Value;
        Vector3 before = _poser.FindMarker(arms, arms.FindMarker(LeftHand)).Translation;
        _poser.ReachFor(arms, points, Rifle, place, _bones);
        Assert.NotEqual(before, _poser.FindMarker(arms, arms.FindMarker(LeftHand)).Translation);
        Vector3 target = (Poser.FindRestMarker(Rifle, Rifle.FindMarker(LeftHand)) * place).Translation;
        Assert.True(Vector3.Distance(_poser.FindMarker(arms, arms.FindMarker(LeftHand)).Translation, target) < 0.002f);
    }
}
