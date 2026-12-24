using System.Numerics;
using Engine.Core.Importing;
using Engine.Core.Rendering;
using Engine.Core.Tags;

namespace Tests;

/// <summary>
/// Models made of rigid parts on pivots, with no skeleton: a machine or a vehicle
/// as it usually comes out of a modelling program. Tool takes the parts as the
/// bones. The file is the repository's stand-in dropship, made by
/// scripts/make-dropship.cs, imported here into a folder of its own.
/// </summary>
public sealed class RigidPartsTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "ring-parts-" + Guid.NewGuid().ToString("N"));
    private readonly string _source = Path.Combine(Repository.Root, "data", "objects", "vehicles", "dropship", "dropship.glb");

    public RigidPartsTests() => Directory.CreateDirectory(Path.Combine(_folder, "tags"));

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private TagLibrary NewLibrary() => new(Path.Combine(_folder, "tags"), TagTypes.Engine);

    private (ModelTag Model, AnimationGraphTag Graph) Import()
    {
        Importer.ImportModel(NewLibrary(), _source, "ship", "ship.glb");
        Importer.ImportAnimations(NewLibrary(), _source, "ship", "ship.glb");
        return ((ModelTag)NewLibrary().Load("ship.model")!.Tag, (AnimationGraphTag)NewLibrary().Load("ship.animation_graph")!.Tag);
    }

    /// <summary>Where every corner that one part moves is, with a clip this far through.</summary>
    private static Vector3[] Place(ModelTag model, AnimationGraphTag graph, string part, float seconds)
    {
        int bone = model.Nodes.ToList().FindIndex(node => node.Name == part);
        var bones = new Matrix4x4[model.Nodes.Count];
        new Poser().FindBones(model, new Playing(graph, Animation: 0, Seconds: seconds, Holds: true), bones);
        return [.. Enumerable.Range(0, model.VertexCount).Where(i => model.Skin[i].Bone0 == bone)
            .Select(i => Vector3.Transform(model.Vertices[i].Position, bones[bone]))];
    }

    [Fact]
    public void AFileWithClipsAndNoSkeleton_HasItsPartsAsItsBones_EachMovingItsOwnCorners()
    {
        (ModelTag model, AnimationGraphTag graph) = Import();
        Assert.True(model.HasSkeleton);
        Assert.Equal(
            ["hull", "ramp", "engine left", "engine right", "gear front left", "gear front right", "gear rear left", "gear rear right"],
            model.Nodes.Select(node => node.Name));
        Assert.Equal([-1, 0, 0, 0, 0, 0, 0, 0], model.Nodes.Select(node => node.Parent));
        Assert.Equal(model.Nodes.Select(node => node.Name), graph.Nodes.Select(node => node.Name));

        // Every corner is moved by one part and nothing else, and every part moves some.
        Assert.All(Enumerable.Range(0, model.VertexCount), i => Assert.Equal(255, model.Skin[i].Weight0));
        Assert.Equal(Enumerable.Range(0, 8), Enumerable.Range(0, model.VertexCount).Select(i => (int)model.Skin[i].Bone0).Distinct().Order());

        // At rest it is as the file has it: flying, with the ramp standing shut across the back of the bay.
        Vector3[] ramp = Place(model, graph, "ramp", 0);
        Assert.InRange(ramp.Max(corner => corner.Y), 2.39f, 2.41f);
        Assert.InRange(ramp.Min(corner => corner.Z), 4.49f, 4.51f);
        Assert.Equal(new Vector3(10.8f, 4.45f, 12.045f), model.Size);
    }

    [Fact]
    public void ItsClip_MovesEachPartAboutItsOwnPivot_AndLeavesTheHullAlone()
    {
        (ModelTag model, AnimationGraphTag graph) = Import();
        AnimationClip clip = Assert.Single(graph.Animations);
        Assert.Equal(("dropship", 49, 24f), (clip.Name, clip.FrameCount, clip.FramesPerSecond));
        Assert.Equal([false, true, true, true, true, true, true, true], Enumerable.Range(0, 8).Select(bone => graph.Moves(0, bone)));

        // Half way, the legs are down by 0.6 m and the engines point at the ground. The ramp has not started.
        Vector3[] before = Place(model, graph, "gear rear left", 0);
        Vector3[] halfWay = Place(model, graph, "gear rear left", 1);
        Assert.All(before.Zip(halfWay), pair => Assert.True(Vector3.Distance(pair.First - new Vector3(0, 0.6f, 0), pair.Second) < 0.001f));
        Vector3[] engine = Place(model, graph, "engine left", 1);
        Assert.InRange(engine.Max(corner => corner.Y) - engine.Min(corner => corner.Y), 3.19f, 3.51f);
        Assert.Equal(Place(model, graph, "ramp", 0), Place(model, graph, "ramp", 1));
        Assert.Equal(Place(model, graph, "hull", 0), Place(model, graph, "hull", 2));

        // At the end the ramp has swung down behind, about its foot, which has not moved.
        Vector3[] ramp = Place(model, graph, "ramp", 2);
        Assert.True(ramp.Max(corner => corner.Z) > 6.5f && ramp.Min(corner => corner.Y) < -0.7f);
        Assert.InRange(ramp.Min(corner => Vector3.Distance(corner with { X = 0 }, new Vector3(0, 0, 4.5f))), 0, 0.25f);

        // The hull never moves, so nothing would travel by this clip as a platform does.
        Assert.Empty(graph.DevicePath);
    }

    [Fact]
    public void ImportingItAgain_ChangesNothing()
    {
        Import();
        byte[] model = File.ReadAllBytes(Path.Combine(_folder, "tags", "ship.model"));
        byte[] graph = File.ReadAllBytes(Path.Combine(_folder, "tags", "ship.animation_graph.data"));
        Import();
        Assert.Equal(model, File.ReadAllBytes(Path.Combine(_folder, "tags", "ship.model")));
        Assert.Equal(graph, File.ReadAllBytes(Path.Combine(_folder, "tags", "ship.animation_graph.data")));
    }

    [Fact]
    public void AMaterialThatGlowsInTheFile_GlowsInTheModel_AndTheRestDoNot()
    {
        (ModelTag model, _) = Import();
        ModelMaterial lamp = Assert.Single(model.Materials, material => material.Name == "lamp");
        Assert.True(lamp.Glows);
        Assert.True(lamp.EmissionColor is { Red: > 0.9f, Green: > 0.8f, Blue: > 0.6f }, $"The lamps glow {lamp.EmissionColor}.");
        Assert.Null(lamp.Emission.Slot);
        Assert.Equal(["lamp", "port light", "starboard light"], model.Materials.Where(material => material.Glows).Select(material => material.Name));

        // A glow that was turned off by hand stays off when the file is imported again, like anything else changed here.
        string path = Path.Combine(_folder, "tags", "ship.model");
        string text = File.ReadAllText(path);
        int at = text.IndexOf("\"emission_color\": [1,", StringComparison.Ordinal);
        Assert.True(at > 0);
        File.WriteAllText(path, string.Concat(text.AsSpan(0, at), "\"emission_color\": [0,", text.AsSpan(at + "\"emission_color\": [1,".Length)));
        (model, _) = Import();
        Assert.Equal(0, Assert.Single(model.Materials, material => material.Name == "lamp").EmissionColor.Red);
    }

    // ---- The stand-in's vehicle tag, which says which frames are its legs and which its hatch ----

    private static (ModelTag Model, VehicleTag Vehicle) LoadShip()
    {
        var library = new TagLibrary(Path.Combine(Repository.Root, "tags"), TagTypes.Engine);
        return ((ModelTag)library.Load("objects/vehicles/dropship/dropship.model")!.Tag, (VehicleTag)library.Load("objects/vehicles/dropship/dropship.vehicle")!.Tag);
    }

    /// <summary>Where every corner that one part moves is, with the ship's legs and hatch this far along.</summary>
    private static Vector3[] PlaceShip(ModelTag model, VehicleTag vehicle, string part, float landing, float hatch)
    {
        int bone = model.Nodes.ToList().FindIndex(node => node.Name == part);
        var bones = new Matrix4x4[model.Nodes.Count];
        new Poser().FindVehicleBones(model, vehicle, landing, hatch, bones);
        return [.. Enumerable.Range(0, model.VertexCount).Where(i => model.Skin[i].Bone0 == bone)
            .Select(i => Vector3.Transform(model.Vertices[i].Position, bones[bone]))];
    }

    [Fact]
    public void AVehiclesLegsAndItsHatch_AreLookedUpSeparately_InTheOneClip()
    {
        (ModelTag model, VehicleTag vehicle) = LoadShip();
        Assert.Equal(0, vehicle.AnimationGraph.Tag!.VehicleLanding);
        float LowestLeg(float landing, float hatch) => PlaceShip(model, vehicle, "gear rear left", landing, hatch).Min(corner => corner.Y);
        float RampTop(float landing, float hatch) => PlaceShip(model, vehicle, "ramp", landing, hatch).Max(corner => corner.Y);

        // Flying with the hatch shut, as the model is made.
        Assert.Equal(-0.35f, LowestLeg(0, 0), 2);
        Assert.Equal(2.4f, RampTop(0, 0), 2);

        // Legs down with the hatch still shut, which is how it lands.
        Assert.Equal(-0.95f, LowestLeg(1, 0), 2);
        Assert.Equal(2.4f, RampTop(1, 0), 2);

        // Hatch open with the legs still up, which the clip never shows: it opens only after landing.
        Assert.Equal(-0.35f, LowestLeg(0, 1), 2);
        Assert.True(RampTop(0, 1) < 0.3f);
        Assert.InRange(RampTop(0, 0.5f), 1, 2.3f);
    }

    [Fact]
    public void TheStandInsSolidRamp_IsWhereItsDrawnRampIs_ShutAndOpen()
    {
        (ModelTag model, VehicleTag vehicle) = LoadShip();
        int ramp = vehicle.CollisionBoxes.ToList().FindIndex(box => box.Name == "ramp");
        foreach (float hatch in (float[])[0, 0.5f, 1])
        {
            (Vector3 middle, Quaternion turn) = vehicle.FindBox(ramp, hatch);
            Vector3[] drawn = PlaceShip(model, vehicle, "ramp", 1, hatch);
            Vector3 drawnMiddle = (drawn.Aggregate(Vector3.Min) + drawn.Aggregate(Vector3.Max)) / 2;
            Assert.True(Vector3.Distance(middle, drawnMiddle) < 0.15f, $"With the hatch {hatch} open, the solid ramp is at {middle} and the drawn one at {drawnMiddle}.");
            _ = turn;
        }
    }
}
