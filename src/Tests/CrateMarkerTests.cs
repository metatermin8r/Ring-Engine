using System.Numerics;
using Engine.Core.Importing;
using Engine.Core.Navigation;
using Engine.Core.Objects;
using Engine.Core.Simulation;
using Engine.Core.Tags;

namespace Tests;

/// <summary>
/// Working out where a crate can be vaulted, mounted and hoisted onto from its shape,
/// so that nobody has to place the markers on a plain box by hand.
/// </summary>
public sealed class CrateMarkerTests : IDisposable
{
    private readonly TestLevel _level = new();

    public void Dispose() => _level.Dispose();

    private CrateTag Crate(string size, string shape = "box")
    {
        _level.Write("some.crate", $$"""{ "tag": "crate", "version": 1, "shape": "{{shape}}", "size": [{{size}}] }""");
        _level.ReloadTags();
        return (CrateTag)_level.FindTag("some.crate").Tag;
    }

    private static string[] Kinds(IReadOnlyList<(string Name, Vector3 Position, Vector3 Rotation)> markers) =>
        [.. markers.Select(marker => marker.Name).Distinct()];

    private IReadOnlyList<(string Name, Vector3 Position, Vector3 Rotation)> Plan(string size, string shape = "box", int room = 32) =>
        Importer.PlanCrateMarkers(Crate(size, shape), new GlobalsTag(), room);

    // ---- What a shape gets ----

    [Fact]
    public void ACrateAMeterEachWay_CanBeVaultedMountedAndHoistedOnto_AtItsMiddle_AndHiddenBehindOnEachSide()
    {
        IReadOnlyList<(string Name, Vector3 Position, Vector3 Rotation)> markers = Plan("1, 1, 1");
        Assert.Equal(["hint_vault_crouch", "hint_mount_crouch", "hint_hoist_crouch", "hint_bunker"], Kinds(markers));
        Assert.All(markers.Take(3), marker => Assert.Equal(new Vector3(0, 0.5f, 0), marker.Position));

        // One at the foot of each side, turned to point out of it.
        Assert.Equal(
            [(new Vector3(0.5f, -0.5f, 0), 90f), (new Vector3(0, -0.5f, 0.5f), 0f), (new Vector3(-0.5f, -0.5f, 0), -90f), (new Vector3(0, -0.5f, -0.5f), 180f)],
            markers.Skip(3).Select(marker => (marker.Position, marker.Rotation.X)));
    }

    [Fact]
    public void ALongLowBar_GetsARowOfMarkers_AMeterApartAlongItsTop_AndAlongEachSide()
    {
        IReadOnlyList<(string Name, Vector3 Position, Vector3 Rotation)> markers = Plan("0.6, 0.8, 6");

        // Too low to need a hoist.
        Assert.Equal(["hint_vault_crouch", "hint_mount_crouch", "hint_bunker"], Kinds(markers));
        Assert.Equal(
            [-2.5f, -1.5f, -0.5f, 0.5f, 1.5f, 2.5f],
            markers.Where(marker => marker.Name == "hint_vault_crouch").Select(marker => marker.Position.Z));
        Assert.All(markers.Where(marker => marker.Name != "hint_bunker"), marker => Assert.Equal((0f, 0.4f), (marker.Position.X, marker.Position.Y)));

        // Six along each long side and one at each end.
        Assert.Equal(14, markers.Count(marker => marker.Name == "hint_bunker"));
        Assert.Equal(6, markers.Count(marker => marker.Name == "hint_bunker" && marker.Position.X == 0.3f));
    }

    [Theory]
    [InlineData("2, 1.9, 2", "hint_hoist_stand,hint_corner_left,hint_corner_right", 12)]
    [InlineData("2, 1.2, 2", "hint_mount_crouch,hint_hoist_crouch,hint_bunker", 16)]
    [InlineData("0.4, 1, 3", "hint_vault_crouch,hint_bunker", 11)]
    [InlineData("1, 3, 1", "hint_corner_left,hint_corner_right", 8)]
    [InlineData("0.6, 0.5, 0.6", "hint_vault_crouch,hint_mount_crouch", 2)]
    public void WhichKinds_GoesByHowTallItIs_AndWhetherThereIsRoomToStand(string size, string kinds, int count)
    {
        IReadOnlyList<(string Name, Vector3 Position, Vector3 Rotation)> markers = Plan(size);
        Assert.Equal(kinds.Split(','), Kinds(markers));
        Assert.Equal(count, markers.Count);
    }

    [Fact]
    public void ATallCratesCorners_AreNamedForTheSideTheOpenGroundIsOn()
    {
        // On the side that faces +X, someone facing the crate looks along -X, with +Z to their left.
        IReadOnlyList<(string Name, Vector3 Position, Vector3 Rotation)> side = [.. Plan("2, 2, 2").Where(marker => marker.Position.X == 1)];
        Assert.Equal(
            [("hint_corner_left", new Vector3(1, -1, 0.7f)), ("hint_corner_right", new Vector3(1, -1, -0.7f))],
            side.Select(marker => (marker.Name, marker.Position)));
        Assert.All(side, marker => Assert.Equal(90, marker.Rotation.X));
    }

    [Fact]
    public void ACrateThatLiesFlat_IsMarkedOnItsTopAndUnderside_ForWhenItIsStoodOnItsEdge()
    {
        // A slab 2 m by 1.3 m and 0.4 m thick hides nobody as it lies. On its long edge it is a wall 1.3 m tall.
        IReadOnlyList<(string Name, Vector3 Position, Vector3 Rotation)> cover = [.. Plan("2, 0.4, 1.3").Where(marker => marker.Name == "hint_bunker")];
        Assert.Equal(
            [new Vector3(-0.5f, 0.2f, 0), new Vector3(-0.5f, -0.2f, 0), new Vector3(0.5f, 0.2f, 0), new Vector3(0.5f, -0.2f, 0)],
            cover.Select(marker => marker.Position));

        // Each points out of the face it is on: up from the top, and down from the underside.
        Assert.All(cover, marker => Assert.Equal(
            marker.Position.Y > 0 ? Vector3.UnitY : -Vector3.UnitY,
            Vector3.Transform(Vector3.UnitZ, Engine.Core.Simulation.Angles.ToQuaternion(marker.Rotation)),
            (a, b) => Vector3.Distance(a, b) < 0.001f));

        // One too narrow to be worth standing up gets none.
        Assert.DoesNotContain(Plan("2, 0.4, 0.6"), marker => marker.Name == "hint_bunker");
    }

    [Theory]
    [InlineData("0.6, 0.2, 0.6", "box")]
    [InlineData("1, 1, 1", "sphere")]
    [InlineData("1, 2, 1", "capsule")]
    public void ACrateTooLowForAnything_OrWithNoFlatSides_GetsNone(string size, string shape) => Assert.Empty(Plan(size, shape));

    [Fact]
    public void ABigCrate_GetsFewerMarkers_WhenThereIsNotRoomForOneEveryMeter()
    {
        IReadOnlyList<(string Name, Vector3 Position, Vector3 Rotation)> markers = Plan("6, 1, 6");
        Assert.Equal(["hint_mount_crouch", "hint_hoist_crouch", "hint_bunker"], Kinds(markers));

        // Three along each side where there would have been six, and three each way across the top.
        Assert.Equal(12, markers.Count(marker => marker.Name == "hint_bunker"));
        Assert.Equal(9, markers.Count(marker => marker.Name == "hint_mount_crouch"));
        Assert.Empty(Plan("6, 1, 6", room: 1));
    }

    // ---- Putting them on the models ----

    private void AddBar(string markers = "")
    {
        _level.Write("bar.model", $$"""{ "tag": "model", "version": 1, "markers": [{{markers}}] }""");
        _level.Write("bar.crate", """{ "tag": "crate", "version": 1, "model": "bar.model", "size": [0.6, 0.8, 6], "mass": 90000 }""");
        _level.AddFloor();
        _level.Place("crates", "bar.crate", new Vector3(0, 0.4f, 0), "bar");
    }

    private ModelTag Bar => (ModelTag)_level.FindTag("bar.model").Tag;

    [Fact]
    public void GeneratingForOneCrate_AsLifeworkerDoes_PutsTheSameMarkersOnItsModel()
    {
        AddBar("");
        var library = new TagLibrary(_level.Folder, TagTypes.Engine);
        ImportResult result = Importer.GenerateCrateMarkersFor(library, "bar.crate");
        Assert.Equal(["bar.model"], result.Tags);
        int made = ((ModelTag)new TagLibrary(_level.Folder, TagTypes.Engine).Load("bar.model")!.Tag).Markers.Count;
        Assert.True(made > 0);

        // The same again changes nothing, and what the level's own generator would make is what is there.
        Assert.Empty(Importer.GenerateCrateMarkersFor(new TagLibrary(_level.Folder, TagTypes.Engine), "bar.crate").Tags);
        _level.ReloadTags();
        _level.Place("crates", "bar.crate", new Vector3(4, 0.5f, 4));
        Assert.Empty(_level.GenerateCrateMarkers().Tags);

        // A crate with no model, and something that is not a crate, are said and not crashed on.
        Assert.Contains("no model", Assert.Single(Importer.GenerateCrateMarkersFor(library, "box.crate").Warnings));
        Assert.Throws<ImportException>(() => Importer.GenerateCrateMarkersFor(library, "bar.model"));
    }

    [Fact]
    public void GeneratingForALevel_PutsTheMarkersOnEachCratesModel_AndKeepsItsOtherMarkers()
    {
        AddBar("""{ "name": "handle", "node": -1, "position": [0, 0.2, 1] }, { "name": "hint_mount_crouch", "node": -1, "position": [9, 9, 9] }""");
        _level.Place("crates", "box.crate", new Vector3(4, 0.5f, 4));
        ImportResult result = _level.GenerateCrateMarkers();
        Assert.Equal(["bar.model"], result.Tags);

        // The box has no model, which is said. The bar's marker placed by hand is replaced, and its handle kept.
        Assert.Contains(result.Warnings, warning => warning.Contains("box.crate has no model"));
        Assert.Equal(27, Bar.Markers.Count);
        Assert.Equal(new Vector3(0, 0.2f, 1), Bar.Markers[Bar.FindMarker("handle")].Position);
        Assert.DoesNotContain(Bar.Markers, marker => marker.Position == new Vector3(9, 9, 9));
        Assert.Equal(6, Bar.Markers.Count(marker => marker.Name == "hint_vault_crouch"));

        // It is on disk, and doing it again changes nothing.
        Assert.Contains("hint_vault_crouch", File.ReadAllText(Path.Combine(_level.Folder, "bar.model")));
        Assert.Empty(_level.GenerateCrateMarkers().Tags);
    }

    [Fact]
    public void AModelWhoseSourceFileHasSuchMarkers_IsLeftAlone()
    {
        AddBar("""{ "name": "hint_vault_crouch", "node": -1, "position": [0, 0.4, 2], "from_source": true }""");
        ImportResult result = _level.GenerateCrateMarkers();
        Assert.Empty(result.Tags);
        Assert.Contains(result.Warnings, warning => warning.Contains("from its source file"));
        Assert.Single(Bar.Markers);
    }

    [Fact]
    public void AnActorThatVaults_JumpsACrateWhoseMarkersWereGenerated_WhereverItCrossesIt() => VaultTheBar(hasModel: true);

    [Fact]
    public void ACrateWithNoModel_HasTheMarkersItsShapeWouldBeGiven_WithoutAnyoneGeneratingThem() => VaultTheBar(hasModel: false);

    private void VaultTheBar(bool hasModel)
    {
        _level.Write("trooper.biped", """{ "tag": "biped", "version": 1 }""");
        _level.Write("vaulter.actor", """
            { "tag": "actor", "version": 1, "max_vision_distance": 0, "hearing_distance": 0, "idle_facing_range": 0, "flags": ["vault_crouch"] }
            """);
        _level.Write("vaulter.actor_variant", """
            { "tag": "actor_variant", "version": 1, "actor_definition": "vaulter.actor", "unit": "trooper.biped", "flags": ["cannot_use_ranged_weapons"] }
            """);
        if (hasModel)
        {
            AddBar();
            _level.GenerateCrateMarkers();
        }
        else
        {
            _level.Write("bar.crate", """{ "tag": "crate", "version": 1, "size": [0.6, 0.8, 6], "mass": 90000 }""");
            _level.AddFloor();
            _level.Place("crates", "bar.crate", new Vector3(0, 0.4f, 0), "bar");
        }

        _level.Place("actors", "vaulter.actor_variant", new Vector3(-6, 0.97f, 1.9f), "walker");
        Assert.Empty(_level.GeneratePathfinding());
        World world = _level.Start();
        for (int i = 0; i < 20; i++)
        {
            world.Update();
        }

        // Nearly two meters off the bar's middle, where one marker placed by hand would not have reached.
        DatumHandle walker = _level.FindHandle(world, "walker");
        Assert.True(world.Navigation.WalkTo(walker, new Vector3(6, 0, 1.9f)));
        (float strayed, float highest) = (0, 0);
        for (int i = 0; i < 600 && world.Navigation.Get(walker).State == WalkState.Walking; i++)
        {
            world.Update();
            Vector3 feet = world.Objects.Get(walker).Position - new Vector3(0, 0.95f, 0);
            (strayed, highest) = (Math.Max(strayed, MathF.Abs(feet.Z - 1.9f)), Math.Max(highest, feet.Y));
        }

        Assert.Equal(WalkState.Arrived, world.Navigation.Get(walker).State);
        Assert.True(strayed < 0.5f, $"It strayed {strayed} m.");
        Assert.True(highest > 0.8f, $"Its feet only got {highest} m up.");
    }
}
