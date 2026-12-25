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

    private static string[] Kinds(IReadOnlyList<(string Name, Vector3 Position)> markers) => [.. markers.Select(marker => marker.Name).Distinct()];

    // ---- What a shape gets ----

    [Fact]
    public void ACrateAMeterEachWay_CanBeVaultedMountedAndHoistedOnto_AtItsMiddle()
    {
        IReadOnlyList<(string Name, Vector3 Position)> markers = Importer.PlanCrateMarkers(Crate("1, 1, 1"), new GlobalsTag(), 32);
        Assert.Equal(["hint_vault_crouch", "hint_mount_crouch", "hint_hoist_crouch"], Kinds(markers));
        Assert.All(markers, marker => Assert.Equal(new Vector3(0, 0.5f, 0), marker.Position));
    }

    [Fact]
    public void ALongLowBar_GetsARowOfMarkers_AMeterApartAlongItsTop()
    {
        IReadOnlyList<(string Name, Vector3 Position)> markers = Importer.PlanCrateMarkers(Crate("0.6, 0.8, 6"), new GlobalsTag(), 32);

        // Too low to need a hoist.
        Assert.Equal(["hint_vault_crouch", "hint_mount_crouch"], Kinds(markers));
        Assert.Equal(
            [-2.5f, -1.5f, -0.5f, 0.5f, 1.5f, 2.5f],
            markers.Where(marker => marker.Name == "hint_vault_crouch").Select(marker => marker.Position.Z));
        Assert.All(markers, marker => Assert.Equal((0f, 0.4f), (marker.Position.X, marker.Position.Y)));
    }

    [Theory]
    [InlineData("2, 1.9, 2", "hint_hoist_stand", 4)]
    [InlineData("2, 1.2, 2", "hint_mount_crouch,hint_hoist_crouch", 8)]
    [InlineData("0.4, 1, 3", "hint_vault_crouch", 3)]
    public void WhichKinds_GoesByHowTallItIs_AndWhetherThereIsRoomToStand(string size, string kinds, int count)
    {
        IReadOnlyList<(string Name, Vector3 Position)> markers = Importer.PlanCrateMarkers(Crate(size), new GlobalsTag(), 32);
        Assert.Equal(kinds.Split(','), Kinds(markers));
        Assert.Equal(count, markers.Count);
    }

    [Theory]
    [InlineData("1, 0.2, 1", "box")]
    [InlineData("1, 3, 1", "box")]
    [InlineData("1, 1, 1", "sphere")]
    [InlineData("1, 2, 1", "capsule")]
    public void ACrateTooLowOrTooTall_OrWithNoFlatTop_GetsNone(string size, string shape) =>
        Assert.Empty(Importer.PlanCrateMarkers(Crate(size, shape), new GlobalsTag(), 32));

    [Fact]
    public void ABigCrate_GetsFewerMarkers_WhenThereIsNotRoomForOneEveryMeter()
    {
        IReadOnlyList<(string Name, Vector3 Position)> markers = Importer.PlanCrateMarkers(Crate("6, 1, 6"), new GlobalsTag(), 32);
        Assert.Equal(["hint_mount_crouch", "hint_hoist_crouch"], Kinds(markers));
        Assert.Equal(32, markers.Count);
        Assert.Empty(Importer.PlanCrateMarkers(Crate("6, 1, 6"), new GlobalsTag(), 1));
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
    public void GeneratingForALevel_PutsTheMarkersOnEachCratesModel_AndKeepsItsOtherMarkers()
    {
        AddBar("""{ "name": "handle", "node": -1, "position": [0, 0.2, 1] }, { "name": "hint_mount_crouch", "node": -1, "position": [9, 9, 9] }""");
        _level.Place("crates", "box.crate", new Vector3(4, 0.5f, 4));
        ImportResult result = _level.GenerateCrateMarkers();
        Assert.Equal(["bar.model"], result.Tags);

        // The box has no model, which is said. The bar's marker placed by hand is replaced, and its handle kept.
        Assert.Contains(result.Warnings, warning => warning.Contains("box.crate has no model"));
        Assert.Equal(13, Bar.Markers.Count);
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
    public void AnActorThatVaults_JumpsACrateWhoseMarkersWereGenerated_WhereverItCrossesIt()
    {
        _level.Write("trooper.biped", """{ "tag": "biped", "version": 1 }""");
        _level.Write("vaulter.actor", """
            { "tag": "actor", "version": 1, "max_vision_distance": 0, "hearing_distance": 0, "idle_facing_range": 0, "flags": ["vault_crouch"] }
            """);
        _level.Write("vaulter.actor_variant", """
            { "tag": "actor_variant", "version": 1, "actor_definition": "vaulter.actor", "unit": "trooper.biped", "flags": ["cannot_use_ranged_weapons"] }
            """);
        AddBar();
        _level.Place("actors", "vaulter.actor_variant", new Vector3(-6, 0.97f, 1.9f), "walker");
        _level.GenerateCrateMarkers();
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
