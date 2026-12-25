using System.Numerics;
using Engine.Core.Navigation;
using Engine.Core.Objects;
using Engine.Core.Simulation;
using Engine.Core.Tags;
using Xunit.Abstractions;

namespace Tests;

/// <summary>
/// Jumping over a crate in the way, as in Halo 2: the crate's model says where with a
/// marker, the actor says whether, and nothing is planned for it.
/// </summary>
public sealed class VaultTests : IDisposable
{
    private readonly TestLevel _level = new();
    private readonly ITestOutputHelper _report;

    public VaultTests(ITestOutputHelper report)
    {
        _report = report;
        _level.Write("moves.animation_graph", """
            {
              "tag": "animation_graph", "version": 1, "animations": [{ "name": "idle" }, { "name": "vault" }],
              "units": [{ "label": "stand", "weapons": [{ "label": "unarmed", "animations": [{ "action": "idle", "animation": 0 },
                { "action": "vault", "animation": 1 }] }] }]
            }
            """);
        _level.Write("trooper.biped", """{ "tag": "biped", "version": 1, "animation_graph": "moves.animation_graph" }""");
        foreach ((string name, string flags) in ((string, string)[])[("vaulter", "\"vault_crouch\""), ("plain", "")])
        {
            _level.Write($"{name}.actor", $$"""
                { "tag": "actor", "version": 1, "max_vision_distance": 0, "hearing_distance": 0, "idle_facing_range": 0, "flags": [{{flags}}] }
                """);
            _level.Write($"{name}.actor_variant", $$"""
                { "tag": "actor_variant", "version": 1, "actor_definition": "{{name}}.actor", "unit": "trooper.biped", "flags": ["cannot_use_ranged_weapons"] }
                """);
        }
    }

    public void Dispose() => _level.Dispose();

    /// <summary>
    /// A heavy crate 6 m long lying across the way, with a marker on its model, and
    /// someone sent from one side of it to the other.
    /// </summary>
    /// <param name="marker">Where on the crate the vault marker is, or null for a crate with none.</param>
    /// <returns>How far to one side they went, how high their feet got, how long it took, and whether their vault clip played.</returns>
    private (float Strayed, float Highest, int Ticks, bool Played) Cross(string mind, Vector3? marker, float height = 0.8f)
    {
        string markers = marker is Vector3 at
            ? $$"""{ "name": "hint_vault_crouch", "node": -1, "position": [{{at.X}}, {{at.Y}}, {{at.Z}}] }"""
            : "";
        _level.Write("bar.model", $$"""{ "tag": "model", "version": 1, "markers": [{{markers}}] }""");
        _level.Write("bar.crate", $$"""{ "tag": "crate", "version": 1, "model": "bar.model", "size": [0.6, {{height}}, 6], "mass": 90000 }""");
        _level.AddFloor();
        _level.Place("crates", "bar.crate", new Vector3(0, height / 2, 0), "bar");
        _level.Place("actors", $"{mind}.actor_variant", new Vector3(-6, 0.97f, 0), "walker");
        Assert.Empty(_level.GeneratePathfinding());
        World world = _level.Start();
        for (int i = 0; i < 20; i++)
        {
            world.Update();
        }

        DatumHandle walker = _level.FindHandle(world, "walker");
        Vector3 bar = _level.Find(world, "bar").Position;
        Assert.True(world.Navigation.WalkTo(walker, new Vector3(6, 0, 0)));
        (float strayed, float highest, bool played) = (0, 0, false);
        int start = world.Tick;
        do
        {
            world.Update();
            Vector3 feet = world.Objects.Get(walker).Position - new Vector3(0, 0.95f, 0);
            strayed = Math.Max(strayed, MathF.Abs(feet.Z));
            highest = Math.Max(highest, feet.Y);
            played |= world.Bipeds.Get(walker).Overlay == 2;
        }
        while (world.Navigation.Get(walker).State == WalkState.Walking && world.Tick < start + 1200);

        _report.WriteLine($"{mind}: strayed {strayed:F2} m, got {highest:F2} m up, took {world.Tick - start} ticks, clip {played}");
        Assert.Equal(WalkState.Arrived, world.Navigation.Get(walker).State);
        Assert.True(Vector3.Distance(bar, _level.Find(world, "bar").Position) < 0.05f, "The crate should not have moved.");
        return (strayed, highest, world.Tick - start, played);
    }

    [Fact]
    public void AnActorThatVaults_JumpsOverACrateWithAMarker_AndPlaysItsClip()
    {
        (float strayed, float highest, int ticks, bool played) = Cross("vaulter", new Vector3(0, 0.4f, 0));
        Assert.True(strayed < 0.5f, $"It strayed {strayed} m.");
        Assert.True(highest > 0.8f, $"Its feet only got {highest} m up.");
        Assert.True(played, "Its vault clip should have played.");

        // Twelve meters straight, where going round the end is about seventeen.
        Assert.True(ticks < 145, $"It took {ticks} ticks.");
    }

    [Fact]
    public void AnActorThatDoesNot_GoesRoundTheSameCrate()
    {
        (float strayed, _, _, bool played) = Cross("plain", new Vector3(0, 0.4f, 0));
        Assert.True(strayed > 2.5f, $"It strayed only {strayed} m.");
        Assert.False(played);
    }

    [Fact]
    public void ACrateWithNoMarker_IsGoneRound_ByAnActorThatVaults()
    {
        (float strayed, _, _, _) = Cross("vaulter", null);
        Assert.True(strayed > 2.5f, $"It strayed only {strayed} m.");
    }

    [Theory]
    [InlineData(2, true)]
    [InlineData(-2, false)]
    public void AMarkerOffItsLine_IsNotGoneLookingFor_ButIsUsedIfTheWayRoundPassesIt(float along, bool vaults)
    {
        // It sets off round the end of the crate at positive z. A marker it passes on the way is vaulted at; one
        // on the other half of the crate is never met.
        (float strayed, float highest, _, _) = Cross("vaulter", new Vector3(0, 0.4f, along));
        Assert.Equal(vaults, highest > 0.8f);
        Assert.Equal(vaults, strayed < 2.6f);
        Assert.True(strayed > 1.5f, $"It strayed only {strayed} m.");
    }

    [Fact]
    public void ACrateTooTallToJump_IsGoneRound_MarkerOrNot()
    {
        (float strayed, float highest, _, _) = Cross("vaulter", new Vector3(0, 0.7f, 0), height: 1.4f);
        Assert.True(strayed > 2.5f, $"It strayed only {strayed} m.");
        Assert.True(highest < 0.3f, $"Its feet got {highest} m up.");
    }

    // ---- Mounting and hoisting: the last resorts ----

    /// <summary>
    /// A wall with one gap 2 m wide and a crate too heavy to shove sitting in it, so the
    /// only way through is over the crate. Whoever is sent through never jumps onto a
    /// crate just for being stuck: its actor says so. What it does do is in its flags.
    /// </summary>
    /// <param name="flags">The actor's flags, as they are written in its file.</param>
    /// <param name="marker">The name of the marker on the crate's model, in its middle. None if empty.</param>
    /// <param name="height">How tall the crate is.</param>
    /// <returns>How it ended, how high its feet got, and which clip was laid over it, counted from 1, or 0.</returns>
    private (WalkState State, float Highest, int Clip) CrossByThePluggedGap(string flags, string marker, float height)
    {
        _level.Write("climbs.animation_graph", """
            {
              "tag": "animation_graph", "version": 1,
              "animations": [{ "name": "idle" }, { "name": "mount" }, { "name": "hoist crouch" }, { "name": "hoist stand" }],
              "units": [{ "label": "stand", "weapons": [{ "label": "unarmed", "animations": [{ "action": "idle", "animation": 0 },
                { "action": "mount", "animation": 1 }, { "action": "hoist_crouch", "animation": 2 }, { "action": "hoist_stand", "animation": 3 }] }] }]
            }
            """);
        _level.Write("climber.biped", """{ "tag": "biped", "version": 1, "animation_graph": "climbs.animation_graph" }""");
        _level.Write("climber.actor", $$"""
            {
              "tag": "actor", "version": 1, "max_vision_distance": 0, "hearing_distance": 0, "idle_facing_range": 0,
              "obstacle_leap_max_size": "tiny", "flags": [{{flags}}]
            }
            """);
        _level.Write("climber.actor_variant", """
            { "tag": "actor_variant", "version": 1, "actor_definition": "climber.actor", "unit": "climber.biped", "flags": ["cannot_use_ranged_weapons"] }
            """);
        string markers = marker.Length == 0 ? "" : $$"""{ "name": "{{marker}}", "node": -1, "position": [0, 0, 0] }""";
        _level.Write("plug.model", $$"""{ "tag": "model", "version": 1, "markers": [{{markers}}] }""");
        _level.Write("plug.crate", $$"""{ "tag": "crate", "version": 1, "model": "plug.model", "size": [2, {{height}}, 2], "mass": 90000 }""");
        _level.Write("wide.scenery", """{ "tag": "scenery", "version": 1, "size": [60, 4, 1] }""");
        _level.AddFloor();
        _level.Place("scenery", "wide.scenery", new Vector3(-31, 2, 0));
        _level.Place("scenery", "wide.scenery", new Vector3(31, 2, 0));
        _level.Place("crates", "plug.crate", new Vector3(0, height / 2, 0));
        _level.Place("actors", "climber.actor_variant", new Vector3(0, 0.97f, 6), "walker");
        Assert.Empty(_level.GeneratePathfinding());
        World world = _level.Start();
        for (int i = 0; i < 20; i++)
        {
            world.Update();
        }

        DatumHandle walker = _level.FindHandle(world, "walker");
        Assert.True(world.Navigation.WalkTo(walker, new Vector3(0, 0, -6)));
        (float highest, int clip) = (0, 0);
        int start = world.Tick;
        do
        {
            world.Update();
            highest = Math.Max(highest, world.Objects.Get(walker).Position.Y - 0.95f);
            clip = Math.Max(clip, world.Bipeds.Get(walker).Overlay);
        }
        while (world.Navigation.Get(walker).State == WalkState.Walking && world.Tick < start + 2000);

        _report.WriteLine($"[{flags}] {marker} on {height} m: {world.Navigation.Get(walker).State}, got {highest:F2} m up, clip {clip}, {world.Tick - start} ticks");
        return (world.Navigation.Get(walker).State, highest, clip);
    }

    [Fact]
    public void StuckAtACrateMarkedForIt_AnActorThatMounts_JumpsOntoIt()
    {
        (WalkState state, float highest, int clip) = CrossByThePluggedGap("\"mount_crouch\"", "hint_mount_crouch", 1);
        Assert.Equal(WalkState.Arrived, state);
        Assert.True(highest > 0.95f, $"Its feet only got {highest} m up.");
        Assert.Equal(2, clip);
    }

    [Theory]
    [InlineData("", "hint_mount_crouch")]
    [InlineData("\"mount_crouch\"", "")]
    [InlineData("\"mount_crouch\"", "hint_vault_crouch")]
    public void WithoutTheFlag_OrWithoutTheMarker_NobodyMounts(string flags, string marker) =>
        Assert.Equal(WalkState.GaveUp, CrossByThePluggedGap(flags, marker, 1).State);

    [Theory]
    [InlineData("hoist_crouch", 1.35f, 3)]
    [InlineData("hoist_stand", 1.9f, 4)]
    public void StuckAtACrateTooTallToJump_AnActorThatHoists_GetsUpOntoIt(string kind, float height, int clip)
    {
        (WalkState state, float highest, int played) = CrossByThePluggedGap($"\"{kind}\"", $"hint_{kind}", height);
        Assert.Equal(WalkState.Arrived, state);
        Assert.True(highest > height - 0.05f, $"Its feet only got {highest} m up a crate {height} m tall.");
        Assert.Equal(clip, played);
    }

    [Theory]
    [InlineData("hoist_crouch", "hint_hoist_crouch", 1.9f)]
    [InlineData("hoist_stand", "hint_hoist_stand", 1.35f)]
    [InlineData("hoist_stand", "hint_hoist_stand", 2.6f)]
    [InlineData("hoist_stand", "hint_hoist_crouch", 1.9f)]
    [InlineData("hoist_crouch", "hint_hoist_stand", 1.35f)]
    public void AHoist_NeedsACrateOfItsOwnHeight_AndItsOwnMarker(string kind, string marker, float height)
    {
        (WalkState state, float highest, _) = CrossByThePluggedGap($"\"{kind}\"", marker, height);
        Assert.Equal(WalkState.GaveUp, state);
        Assert.True(highest < 0.3f, $"Its feet got {highest} m up.");
    }
}
