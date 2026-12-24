using System.Numerics;
using Engine.Core.Editor;
using Engine.Core.Objects;
using Engine.Core.Simulation;
using Engine.Core.Tags;

namespace Tests;

/// <summary>
/// Recordings: what someone did at the controls, played back on a biped or a vehicle.
/// The level is a floor, a named biped, a ship that flies, and the player.
/// </summary>
public sealed class RecordingTests : IDisposable
{
    private const float HalfHeight = 0.95f;

    private readonly TestLevel _level = new();

    public RecordingTests()
    {
        _level.Write("player.biped", """{ "tag": "biped", "version": 1, "health": 100, "shield": 0 }""");
        _level.Write("friend.biped", """{ "tag": "biped", "version": 1, "default_team": "ally", "health": 100, "shield": 0 }""");
        _level.Write("mind.actor", """{ "tag": "actor", "version": 1, "max_vision_distance": 0, "hearing_distance": 0, "idle_facing_range": 0 }""");
        _level.Write("soldier.actor_variant", """
            { "tag": "actor_variant", "version": 1, "actor_definition": "mind.actor", "unit": "friend.biped", "flags": ["cannot_use_ranged_weapons"] }
            """);
        _level.Write("ship.vehicle", DropshipTests.Ship);
        _level.AddFloor();
    }

    public void Dispose() => _level.Dispose();

    private static void Run(World world, int ticks)
    {
        for (int i = 0; i < ticks; i++)
        {
            world.Update();
        }
    }

    /// <summary>A walk: forwards, a turn to the left while going on, a jump, and back the way it came.</summary>
    private static PlayerInput[] MakeWalk()
    {
        var ticks = new List<PlayerInput>();
        for (int i = 0; i < 300; i++)
        {
            float yaw = i < 90 ? 0 : i < 150 ? (i - 90) * 0.02f : 1.2f;
            PlayerButtons buttons = i == 170 ? PlayerButtons.Jump : PlayerButtons.None;
            ticks.Add(PlayerInput.From(new Vector2(i is > 200 and < 220 ? 0.5f : 0, i < 240 ? 1 : -1), yaw, i > 100 ? 0.1f : 0, buttons));
        }

        return [.. ticks];
    }

    /// <summary>A flight: straight up, forwards while turning, a slide to the right, and a stop.</summary>
    private static PlayerInput[] MakeFlight()
    {
        var ticks = new List<PlayerInput>();
        for (int i = 0; i < 480; i++)
        {
            PlayerButtons buttons = i < 150 ? PlayerButtons.Jump : PlayerButtons.None;
            float yaw = i < 200 ? 0 : Math.Min((i - 200) * 0.01f, 1.5f);
            ticks.Add(PlayerInput.From(new Vector2(i is > 330 and < 400 ? 1 : 0, i is > 150 and < 330 ? 1 : 0), yaw, 0, buttons, i > 420 ? -0.3f : 0));
        }

        return [.. ticks];
    }

    // ---- How a recording is written down ----

    [Fact]
    public void AStream_GivesBackEveryTickAsItWas_AndIsShortWhereNothingChanges()
    {
        var random = new Random(7);
        var ticks = new List<PlayerInput>();
        PlayerInput now = default;
        for (int i = 0; i < 4000; i++)
        {
            // Mostly nothing changes, sometimes one thing does, and now and then everything.
            int roll = random.Next(10);
            now = roll < 6 ? now
                : roll < 9 ? now with { Yaw = (ushort)random.Next(65536) }
                : new PlayerInput((sbyte)random.Next(-127, 128), (sbyte)random.Next(-127, 128), (sbyte)random.Next(-127, 128),
                    (ushort)random.Next(65536), (short)random.Next(-16384, 16385), (PlayerButtons)random.Next(256));
            ticks.Add(now);
        }

        byte[] stream = RecordingStream.Write(ticks.ToArray());
        Assert.Equal(4000, RecordingStream.Count(stream));
        (int offset, int wait) = (0, 0);
        PlayerInput read = default;
        foreach (PlayerInput tick in ticks)
        {
            Assert.True(RecordingStream.Read(stream, ref offset, ref wait, ref read));
            Assert.Equal(tick, read);
        }

        Assert.False(RecordingStream.Read(stream, ref offset, ref wait, ref read));

        // Written out whole, a tick is nine bytes. This is a quarter of that.
        Assert.True(stream.Length < 4000 * 9 / 4, $"It took {stream.Length} bytes.");

        // Ten seconds of standing still is five bytes, and a stream cut short says so.
        Assert.Equal(5, RecordingStream.Write(new PlayerInput[600]).Length);
        Assert.Equal(-1, RecordingStream.Count(stream.AsSpan(0, stream.Length - 1)));
        Assert.Equal(0, RecordingStream.Count([]));
    }

    // ---- Playing one on a biped ----

    /// <summary>Starts with the player at the middle, a named biped beside them, and the walk recorded.</summary>
    private World StartWithAWalk()
    {
        _level.Place("bipeds", "friend.biped", new Vector3(6, HalfHeight, 0), "extra");
        _level.SetPlayer("player.biped", Vector3.Zero);
        _level.AddRecording("walk", "", MakeWalk());
        return _level.Start();
    }

    [Fact]
    public void ARecording_TakesABipedWhereThePlayersControlsTookIt()
    {
        // By hand, in one level.
        PlayerInput[] walk = MakeWalk();
        World world = StartWithAWalk();
        Vector3 start = world.Objects.Get(world.Player.Biped).Position;
        foreach (PlayerInput tick in walk)
        {
            world.Update(tick);
        }

        Vector3 byHand = world.Objects.Get(world.Player.Biped).Position;
        float looked = world.Bipeds.Get(world.Player.Biped).Yaw;
        Assert.True(Vector3.Distance(start, byHand) > 8, $"The walk only went from {start} to {byHand}.");

        // Played back, in another just like it: the same place exactly, looking the same way.
        World again = _level.Start();
        Assert.True(again.Evaluate("(recording_play (list_get (players) 0) walk)").Value.AsBoolean);
        Assert.Equal(300, again.Evaluate("(recording_time (list_get (players) 0))").Value.AsInteger);
        Run(again, 120);
        Assert.Equal(180, again.Evaluate("(recording_time (list_get (players) 0))").Value.AsInteger);
        Assert.True(again.Recordings.IsPlaying(again.Player.Biped));
        Run(again, 180);
        Assert.Equal(byHand, again.Objects.Get(again.Player.Biped).Position);
        Assert.Equal(looked, again.Bipeds.Get(again.Player.Biped).Yaw);

        // One tick more and it is over: the controls are let go and it stands still.
        Run(again, 1);
        Assert.False(again.Recordings.IsPlaying(again.Player.Biped));
        Assert.Equal(0, again.Evaluate("(recording_time (list_get (players) 0))").Value.AsInteger);
        Assert.Equal(Vector2.Zero, again.Bipeds.Get(again.Player.Biped).Move);
    }

    [Fact]
    public void ItPlaysOnAnyBiped_FromWhereverThatBipedIs()
    {
        World world = StartWithAWalk();
        DatumHandle extra = _level.FindHandle(world, "extra");
        Vector3 playerStart = world.Objects.Get(world.Player.Biped).Position;
        Vector3 extraStart = world.Objects.Get(extra).Position;
        Assert.True(world.Evaluate("(recording_play extra walk)").Value.AsBoolean);
        Assert.True(world.Evaluate("(recording_play (list_get (players) 0) walk)").Value.AsBoolean);
        Run(world, 301);

        // Both made the same moves, six meters apart. The player starts a finger's width off the ground and the other
        // on it, so they are not quite in step, which is all it takes for two walks to end a stride apart.
        Vector3 playerMoved = world.Objects.Get(world.Player.Biped).Position - playerStart;
        Vector3 extraMoved = world.Objects.Get(extra).Position - extraStart;
        Assert.True(playerMoved.Length() > 8 && Vector3.Distance(playerMoved, extraMoved) < 0.5f, $"One went {playerMoved} and the other {extraMoved}.");
    }

    [Fact]
    public void AnActor_DoesWhatTheRecordingSays_AndThinksAgainAfterwards()
    {
        _level.AddSquad("friends", "one", "soldier.actor_variant", [(new Vector3(6, HalfHeight, 0), 0f)]);
        _level.SetPlayer("player.biped", new Vector3(-20, 0, -20));
        _level.AddRecording("walk", "", MakeWalk());
        _level.GeneratePathfinding();
        World world = _level.Start();
        Run(world, 30);
        DatumHandle actor = world.Evaluate("(list_get (ai_actors friends) 0)").Value.AsHandle;
        Vector3 post = world.Objects.Get(actor).Position;
        Assert.True(world.Evaluate("(recording_play (list_get (ai_actors friends) 0) walk)").Value.AsBoolean);
        Run(world, 200);

        // Left to itself it would have stayed at its post. It has gone where the recording goes.
        Assert.True(Vector3.Distance(post, world.Objects.Get(actor).Position) > 6, $"It is at {world.Objects.Get(actor).Position}.");
        Assert.Equal(0, world.State.Actors.Items[world.Objects.Get(actor).Details.Index].IsThinking);

        // When it ends, it is its own again, and goes back to where it belongs.
        Run(world, 102);
        Assert.False(world.Recordings.IsPlaying(actor));
        Run(world, 600);
        Assert.True(Vector3.Distance(post, world.Objects.Get(actor).Position) < 1.5f, $"It is at {world.Objects.Get(actor).Position}.");
    }

    [Fact]
    public void PlayAndDelete_RemovesTheUnit_AndKillingARecordingStopsItThere()
    {
        World world = StartWithAWalk();
        DatumHandle extra = _level.FindHandle(world, "extra");
        Assert.True(world.Evaluate("(recording_play_and_delete extra walk)").Value.AsBoolean);
        Assert.True(world.Evaluate("(recording_play (list_get (players) 0) walk)").Value.AsBoolean);
        Run(world, 100);
        Assert.Null(world.Evaluate("(recording_kill (list_get (players) 0))").Error);
        Assert.False(world.Recordings.IsPlaying(world.Player.Biped));
        Vector3 stopped = world.Objects.Get(world.Player.Biped).Position;
        Run(world, 201);

        // The player stopped where the recording was killed, give or take coming to a halt. The other is gone.
        Assert.True(Vector3.Distance(stopped, world.Objects.Get(world.Player.Biped).Position) < 1);
        Assert.False(world.Objects.Exists(extra));
        Assert.False(world.Recordings.IsPlaying(extra));
    }

    [Fact]
    public void ARecording_StopsWhenItsUnitDies_AndOnlySoManyPlayAtOnce()
    {
        for (int i = 0; i < GameState.MaxPlaybacks + 1; i++)
        {
            _level.Place("bipeds", "friend.biped", new Vector3(-30 + i * 3, HalfHeight, 12), $"walker{i}");
        }

        World world = StartWithAWalk();
        for (int i = 0; i < GameState.MaxPlaybacks; i++)
        {
            Assert.True(world.Evaluate($"(recording_play walker{i} walk)").Value.AsBoolean);
        }

        // The table is full, so one more is refused. Playing again on one that is already playing takes no new place.
        Assert.False(world.Evaluate($"(recording_play walker{GameState.MaxPlaybacks} walk)").Value.AsBoolean);
        Assert.True(world.Evaluate("(recording_play walker0 walk)").Value.AsBoolean);
        Run(world, 30);
        world.Bipeds.Hurt(_level.FindHandle(world, "walker3"), new DamageHit { Amount = 1000 });
        Run(world, 2);
        Assert.True(world.Evaluate($"(recording_play walker{GameState.MaxPlaybacks} walk)").Value.AsBoolean);

        // Something that is not a unit cannot be played on.
        Assert.False(world.Evaluate("(recording_play floor walk)").Value.AsBoolean);
    }

    // ---- Playing one on a vehicle ----

    /// <summary>Starts with the ship just above where it rests, the player beside it, and the flight recorded on the ship.</summary>
    private (World World, DatumHandle Ship) StartWithAFlight()
    {
        _level.Place("vehicles", "ship.vehicle", new Vector3(0, 2.25f, 0), "ship");
        _level.SetPlayer("player.biped", new Vector3(-5, 0, -3));
        _level.AddRecording("flight", "ship", MakeFlight(), new Vector3(0, 2.25f, 0));
        World world = _level.Start();
        return (world, _level.FindHandle(world, "ship"));
    }

    [Fact]
    public void ARecording_FliesAShipWithNobodyInIt_WhereAPilotsControlsTookIt()
    {
        PlayerInput[] flight = MakeFlight();
        (World world, DatumHandle ship) = StartWithAFlight();
        Run(world, 120);
        Assert.True(world.Vehicles.Enter(world.Player.Biped, ship, 0));
        foreach (PlayerInput tick in flight)
        {
            world.Update(tick);
        }

        ObjectData byHand = world.Objects.Get(ship);
        Assert.True(byHand.Position.Y > 6 && new Vector2(byHand.Position.X, byHand.Position.Z).Length() > 20, $"The flight only got to {byHand.Position}.");

        (World again, DatumHandle shipAgain) = (_level.Start(), default);
        shipAgain = _level.FindHandle(again, "ship");
        Run(again, 120);
        Assert.True(again.Evaluate("(recording_play_and_hover ship flight)").Value.AsBoolean);
        Run(again, 480);
        Assert.True(again.Vehicles.FindDriver(shipAgain).IsNone);
        Assert.True(Vector3.Distance(byHand.Position, again.Objects.Get(shipAgain).Position) < 0.05f,
            $"By hand it got to {byHand.Position}, and played back to {again.Objects.Get(shipAgain).Position}.");
        Assert.True(MathF.Abs(Quaternion.Dot(byHand.Rotation, again.Objects.Get(shipAgain).Rotation)) > 0.9999f);
    }

    [Fact]
    public void PlayAndHover_LeavesTheShipHangingWhereItEnds_UntilTheRecordingIsKilled()
    {
        (World world, DatumHandle ship) = StartWithAFlight();
        Run(world, 60);
        Assert.True(world.Evaluate("(recording_play_and_hover ship flight)").Value.AsBoolean);
        Run(world, 600);
        Assert.Equal(0, world.Evaluate("(recording_time ship)").Value.AsInteger);
        Assert.True(world.Recordings.IsPlaying(ship));
        Vector3 held = world.Objects.Get(ship).Position;
        Assert.True(held.Y > 6, $"The ship is at {held}.");
        Run(world, 300);
        Assert.True(Vector3.Distance(held, world.Objects.Get(ship).Position) < 0.3f, $"It drifted from {held} to {world.Objects.Get(ship).Position}.");

        // Killed, nothing is flying it, and it starts to fall.
        Assert.Null(world.Evaluate("(recording_kill ship)").Error);
        Assert.False(world.Recordings.IsPlaying(ship));
        Run(world, 60);
        Assert.True(world.Objects.Get(ship).Position.Y < held.Y - 2, $"The ship is at {world.Objects.Get(ship).Position}.");
    }

    [Fact]
    public void PlainPlay_LetsTheShipGoWhenItEnds_AndADriversControlsAreIgnoredMeanwhile()
    {
        (World world, DatumHandle ship) = StartWithAFlight();
        Run(world, 60);
        Assert.True(world.Vehicles.Enter(world.Player.Biped, ship, 0));
        Assert.True(world.Evaluate("(recording_play ship flight)").Value.AsBoolean);

        // The player holds hard back and down the whole time. The ship goes up and away as recorded.
        for (int i = 0; i < 480; i++)
        {
            world.Update(PlayerInput.From(new Vector2(0, -1), 3, 0, PlayerButtons.Crouch));
        }

        Vector3 end = world.Objects.Get(ship).Position;
        Assert.True(end.Y > 6 && new Vector2(end.X, end.Z).Length() > 20, $"The ship is at {end}.");
        Run(world, 2);
        Assert.False(world.Recordings.IsPlaying(ship));
    }

    [Fact]
    public void RecordingPlace_PutsAUnitWhereTheRecordingBegan()
    {
        _level.Place("vehicles", "ship.vehicle", new Vector3(0, 2.25f, 0), "ship");
        _level.SetPlayer("player.biped", new Vector3(-5, 0, -3));
        _level.AddRecording("flight", "ship", MakeFlight(), new Vector3(12, 9, -7), yaw: 1.2f);
        World world = _level.Start();
        Run(world, 60);
        Assert.Null(world.Evaluate("(recording_place ship flight)").Error);
        ObjectData ship = _level.Find(world, "ship");
        Assert.True(Vector3.Distance(ship.Position, new Vector3(12, 9, -7)) < 0.01f, $"The ship is at {ship.Position}.");
        Vector3 nose = Vector3.Transform(-Vector3.UnitZ, ship.Rotation);
        Assert.True(MathF.Abs(MathF.Atan2(-nose.X, -nose.Z) - 1.2f) < 0.01f, $"Its nose points along {nose}.");
    }

    // ---- Keeping ----

    [Fact]
    public void PlaybackInProgress_GoesTheSameWayFromASnapshot_AndCostsNoMemory()
    {
        _level.Place("bipeds", "friend.biped", new Vector3(6, HalfHeight, 8), "extra");
        _level.AddRecording("walk", "", MakeWalk());
        (World world, DatumHandle ship) = StartWithAFlight();
        Run(world, 60);
        Assert.True(world.Evaluate("(recording_play_and_hover ship flight)").Value.AsBoolean);
        Assert.True(world.Evaluate("(recording_play extra walk)").Value.AsBoolean);
        Run(world, 150);
        var snapshot = new byte[world.SnapshotSize];
        world.Save(snapshot);
        Run(world, 500);
        ulong after = world.Checksum();
        Assert.True(world.TryRestore(snapshot));
        Assert.Equal(330, world.Recordings.FindTimeLeft(ship));
        Run(world, 500);
        Assert.Equal(after, world.Checksum());
        Assert.True(world.TryRestore(snapshot));
        SteadyState.AssertNoAllocation(() => Run(world, 120));
    }

    [Fact]
    public void RecordingsAreKeptWithTheLevel_InItsDataFile_AndADamagedOneWillNotPlay()
    {
        _level.SetPlayer("player.biped", Vector3.Zero);
        _level.AddRecording("walk", "", MakeWalk(), end: new Vector3(1, 2, 3));
        _level.AddRecording("flight", "ship", MakeFlight());
        _level.Document.Save();
        Assert.True(File.Exists(Path.Combine(_level.Folder, "level.scenario.data")));

        // Read back from disk, each has its own controls again.
        var library = new TagLibrary(_level.Folder, TagTypes.Engine);
        var scenario = (ScenarioTag)library.Load("level.scenario")!.Tag;
        Assert.Equal(["walk", "flight"], scenario.Recordings.Select(recording => recording.Name));
        Assert.Equal((300, 480), (scenario.Recordings[0].Length, scenario.Recordings[1].Length));
        Assert.Equal(RecordingStream.Write(MakeFlight()), scenario.FindRecordingData(1).ToArray());
        Assert.Equal(new Vector3(1, 2, 3), scenario.Recordings[0].EndPosition);
        Assert.Empty(scenario.FindWarnings());

        // Taking the first away leaves the second whole, at the front of the data.
        ScenarioTag fewer = RecordingEdits.Remove(_level.Document.Slot.Definition.Struct, scenario, 0);
        Assert.Equal("flight", Assert.Single(fewer.Recordings).Name);
        Assert.Equal(0, fewer.Recordings[0].DataOffset);
        Assert.Equal(RecordingStream.Write(MakeFlight()), fewer.FindRecordingData(0).ToArray());
        Assert.Equal(0, RecordingEdits.Remove(_level.Document.Slot.Definition.Struct, fewer, 0).RecordingData.Bytes.Length);

        // One whose length does not match what it holds is warned about, and refuses to play.
        _level.SetElement("recordings", 0, "length", 299);
        Assert.Contains("damaged", Assert.Single(((ScenarioTag)_level.Document.Slot.Tag).FindWarnings()).Message);
        World world = _level.Start(Level.Load(_level.Document.Slot));
        Assert.False(world.Evaluate("(recording_play (list_get (players) 0) walk)").Value.AsBoolean);
    }

    [Fact]
    public void ALevelWithNoRecordings_HasNoDataFile()
    {
        _level.SetPlayer("player.biped", Vector3.Zero);
        _level.Document.Save();
        Assert.False(File.Exists(Path.Combine(_level.Folder, "level.scenario.data")));
    }

    // ---- Making one in the editor ----

    private readonly StringWriter _said = new();

    /// <summary>Opens the level for editing, running, with the player at the controls of their own biped.</summary>
    private LevelEditor OpenEditor()
    {
        var editor = new LevelEditor(_level.Document, new Engine.Core.Scripting.TextScriptOutput(_said)) { IsRunning = true };
        Assert.Null(editor.Possess(Vector3.Zero, Quaternion.Identity));
        return editor;
    }

    /// <summary>Lets time pass in the editor with these at the controls, one for each tick.</summary>
    private static void Play(LevelEditor editor, ReadOnlySpan<PlayerInput> ticks)
    {
        PlayerInput[] left = ticks.ToArray();
        int next = 0;
        while (next < left.Length)
        {
            int before = next;
            editor.Update(1 / 60f, () => left[Math.Min(next++, left.Length - 1)]);
            Assert.True(next - before <= 1, "More than one tick went by in a sixtieth of a second.");
        }
    }

    [Fact]
    public void SetUpLines_AreRunBeforeATake_KeptWithIt_AndRunAgainToCheckIt()
    {
        // Someone stands in the way, and the set-up line takes them out of it.
        _level.SetPlayer("player.biped", Vector3.Zero);
        _level.Place("bipeds", "friend.biped", new Vector3(0, HalfHeight, -2), "blocker");
        LevelEditor editor = OpenEditor();
        Play(editor, new PlayerInput[30]);

        // A line that cannot run stops the take before it starts.
        Assert.Contains("did not run", editor.StartRecording("(object_destroy nobody_by_this_name)"));
        Assert.False(editor.IsRecording);

        Assert.Null(editor.StartRecording("; clear the way\n\n  (object_destroy blocker)  \n"));
        Assert.True(editor.FindLive(new PlacedObject("bipeds", 0)).IsNone);
        var walk = new PlayerInput[150];
        Array.Fill(walk, PlayerInput.From(new Vector2(0, 1), 0, 0, PlayerButtons.None));
        Play(editor, walk);
        Assert.True(editor.World.Objects.Get(editor.World.Player.Biped).Position.Z < -8);
        Assert.Null(editor.StopRecording("through", out string summary));
        Assert.Contains("ends where you did", summary);
        var scenario = (ScenarioTag)editor.Document.Slot.Tag;
        Assert.Equal("(object_destroy blocker)", scenario.Recordings[0].Setup);
        Assert.True(Assert.Single(RecordingCheck.CheckAll(Level.Load(editor.Document.Slot))).IsGood);

        // Without the line the check would have walked into whoever was in the way.
        _level.SetElement("recordings", 0, "setup", "");
        RecordingResult blocked = Assert.Single(RecordingCheck.CheckAll(Level.Load(_level.Document.Slot)));
        Assert.True(blocked.Distance > 3, $"Blocked, it still ended {blocked.Distance} m off.");

        // And one that no longer runs is said so.
        _level.SetElement("recordings", 0, "setup", "(object_destroy gone)");
        Assert.Contains("did not run", Assert.Single(RecordingCheck.CheckAll(Level.Load(_level.Document.Slot))).Problem);
    }

    [Fact]
    public void ATake_IsRecordedAlongsideAnEarlierOne_ByTheLinesThatPlayIt()
    {
        _level.SetPlayer("player.biped", new Vector3(8, 0, 8));
        _level.Place("vehicles", "ship.vehicle", new Vector3(0, 2.25f, 0), "ship");
        _level.AddRecording("flight", "ship", MakeFlight(), new Vector3(0, 2.25f, 0));
        _level.AddRecording("walk", "", MakeWalk(), new Vector3(8, HalfHeight, 8));
        LevelEditor editor = OpenEditor();
        Assert.Equal("(recording_place ship flight)\n(recording_play_and_hover ship flight)\n", editor.MakeAlongsideLines(0));
        Assert.Equal(
            "(recording_place (list_get (players) 0) walk)\n(recording_play (list_get (players) 0) walk)\n", editor.MakeAlongsideLines(1));

        Play(editor, new PlayerInput[30]);
        DatumHandle ship = editor.FindLive(new PlacedObject("vehicles", 0));
        Assert.Null(editor.StartRecording(editor.MakeAlongsideLines(0)));
        Assert.True(editor.World.Recordings.IsPlaying(ship));
        Play(editor, new PlayerInput[120]);
        Assert.Equal(360, editor.World.Recordings.FindTimeLeft(ship));
        Assert.Null(editor.StopRecording("beside", out _));
        Assert.Equal("(recording_place ship flight)\n(recording_play_and_hover ship flight)", ((ScenarioTag)editor.Document.Slot.Tag).Recordings[2].Setup);
    }

    [Fact]
    public void WhatThePlayerDoes_IsRecorded_NamedAndKeptInTheLevel_WithWhereItEndsFromAFreshStart()
    {
        _level.SetPlayer("player.biped", new Vector3(3, 0, 4));
        LevelEditor editor = OpenEditor();
        Play(editor, new PlayerInput[60]);
        Assert.Null(editor.StartRecording());
        Assert.True(editor.IsRecording);
        Vector3 start = editor.World.Objects.Get(editor.World.Player.Biped).Position;
        Play(editor, MakeWalk());
        Assert.Equal(300, editor.RecordedTicks);
        Vector3 byHand = editor.World.Objects.Get(editor.World.Player.Biped).Position;

        // A name scripts could not write is refused, and the take waits for a better one.
        Assert.Contains("letters", editor.StopRecording("my walk", out _));
        Assert.Contains("name", editor.StopRecording("", out _));
        Assert.True(editor.IsRecording && editor.HasRecordingEnded);
        Assert.Null(editor.StopRecording("walk", out string summary));
        Assert.False(editor.IsRecording);
        Assert.Contains("300 ticks", summary);
        Assert.Contains("ends where you did", summary);

        var scenario = (ScenarioTag)editor.Document.Slot.Tag;
        Recording walk = Assert.Single(scenario.Recordings);
        Assert.Equal(("walk", "", false, 300), (walk.Name, walk.UnitName, walk.Unchecked, walk.Length));
        Assert.True(Vector3.Distance(walk.StartPosition, start) < 0.001f);
        Assert.True(Vector3.Distance(walk.EndPosition, byHand) < 0.25f, $"By hand it ended at {byHand}, and it is kept as ending at {walk.EndPosition}.");
        Assert.Equal(RecordingStream.Write(MakeWalk()), scenario.FindRecordingData(0).ToArray());

        // It plays in the level it was made in, which did not start its scripts again for it, and the same name cannot be used twice.
        editor.Update(0);
        Assert.DoesNotContain("started again", _said.ToString());
        Assert.True(editor.World.Evaluate("(recording_play (list_get (players) 0) walk)").Value.AsBoolean);
        Assert.Null(editor.StartRecording());
        Assert.Contains("already", editor.StopRecording("walk", out _));
        editor.DiscardRecording();
        Assert.False(editor.IsRecording);

        // Checked as Tool checks it, it ends where it is said to. Undo takes it out of the level again.
        Assert.True(Assert.Single(RecordingCheck.CheckAll(Level.Load(editor.Document.Slot))).IsGood);
        editor.Document.Undo();
        Assert.Empty(((ScenarioTag)editor.Document.Slot.Tag).Recordings);
    }

    [Fact]
    public void RecordedWhileDriving_ItIsTheVehicleThatIsRecorded_AndAChangeToItsTagShowsUpAsDrift()
    {
        _level.Place("vehicles", "ship.vehicle", new Vector3(0, 2.25f, 0), "ship");
        _level.SetPlayer("player.biped", new Vector3(-5, 0, -3));
        LevelEditor editor = OpenEditor();
        Play(editor, new PlayerInput[120]);
        DatumHandle ship = _level.FindHandle(editor.World, "ship");
        Assert.True(editor.World.Vehicles.Enter(editor.World.Player.Biped, ship, 0));
        Assert.Null(editor.StartRecording());
        Play(editor, MakeFlight());
        Vector3 byHand = editor.World.Objects.Get(ship).Position;
        Assert.Null(editor.StopRecording("flight", out string summary));
        Recording flight = Assert.Single(((ScenarioTag)editor.Document.Slot.Tag).Recordings);
        Assert.Equal(("flight", "ship", false, 480), (flight.Name, flight.UnitName, flight.Unchecked, flight.Length));
        Assert.True(Vector3.Distance(flight.EndPosition, byHand) < 1, $"By hand it ended at {byHand}, and it is kept as ending at {flight.EndPosition}. {summary}");
        RecordingResult result = Assert.Single(RecordingCheck.CheckAll(Level.Load(editor.Document.Slot)));
        Assert.True(result.IsGood, $"It ends {result.Distance} m and {result.Angle} degrees off.");

        // The ship is made quicker off the mark. The same controls now take it somewhere else, and the check says how far off.
        Assert.Contains("\"speed_acceleration\": 10", DropshipTests.Ship);
        _level.Write("ship.vehicle", DropshipTests.Ship.Replace("\"speed_acceleration\": 10", "\"speed_acceleration\": 16"));
        _level.ReloadTags();
        result = Assert.Single(RecordingCheck.CheckAll(Level.Load(editor.Document.Slot)));
        Assert.False(result.IsGood);
        Assert.Null(result.Problem);
        Assert.True(result.Distance > 3, $"It ends {result.Distance} m off.");
    }

    [Fact]
    public void ARecordingOfSomethingWithNoName_IsKept_ButCannotBeChecked()
    {
        _level.Place("vehicles", "ship.vehicle", new Vector3(0, 2.25f, 0));
        _level.SetPlayer("player.biped", new Vector3(-5, 0, -3));
        LevelEditor editor = OpenEditor();
        Play(editor, new PlayerInput[120]);
        DatumHandle ship = DatumHandle.None;
        foreach (DatumHandle handle in editor.World.Objects)
        {
            ship = editor.World.Objects.Get(handle).Type == ObjectType.Vehicle ? handle : ship;
        }

        Assert.True(editor.World.Vehicles.Enter(editor.World.Player.Biped, ship, 0));
        Assert.Null(editor.StartRecording());
        Play(editor, MakeFlight().AsSpan(0, 120));
        Assert.Null(editor.StopRecording("hop", out string summary));
        Assert.Contains("no name", summary);
        Assert.True(Assert.Single(((ScenarioTag)editor.Document.Slot.Tag).Recordings).Unchecked);
        RecordingResult result = Assert.Single(RecordingCheck.CheckAll(Level.Load(editor.Document.Slot)));
        Assert.False(result.IsGood);
        Assert.Contains("no name", result.Problem);
    }

    [Fact]
    public void LeavingTheControls_EndsTheTake_AndNothingAtAllIsNotARecording()
    {
        _level.SetPlayer("player.biped", new Vector3(3, 0, 4));
        LevelEditor editor = OpenEditor();
        Play(editor, new PlayerInput[30]);
        Assert.Null(editor.StartRecording());
        Assert.Contains("Nothing was recorded", editor.StopRecording("nothing", out _));
        Assert.False(editor.IsRecording);

        Assert.Null(editor.StartRecording());
        Play(editor, MakeWalk().AsSpan(0, 50));
        for (int i = 0; i < 20; i++)
        {
            editor.Update(1 / 60f);
        }

        Assert.True(editor.HasRecordingEnded);
        Assert.Equal(50, editor.RecordedTicks);
        Play(editor, MakeWalk().AsSpan(0, 50));
        Assert.Equal(50, editor.RecordedTicks);
        Assert.Null(editor.StopRecording("short", out _));
        Assert.Equal(50, Assert.Single(((ScenarioTag)editor.Document.Slot.Tag).Recordings).Length);

        // With nobody at the controls there is nobody to record.
        var empty = new TestLevel();
        try
        {
            var nobody = new LevelEditor(empty.Document, new Engine.Core.Scripting.TextScriptOutput(_said));
            Assert.Contains("Tab", nobody.StartRecording());
        }
        finally
        {
            empty.Dispose();
        }
    }

    [Fact]
    public void TheEditor_PlaysARecordingOnWhateverIsSelected_AndDeletesOne()
    {
        _level.Place("bipeds", "friend.biped", new Vector3(6, HalfHeight, 0), "extra");
        _level.SetPlayer("player.biped", Vector3.Zero);
        _level.AddRecording("walk", "extra", MakeWalk(), new Vector3(-4, HalfHeight, -4));
        _level.AddRecording("other", "", MakeWalk().AsSpan(0, 10));
        LevelEditor editor = OpenEditor();
        Play(editor, new PlayerInput[10]);
        Assert.Contains("Select", editor.PlayRecording(0, fromStart: true));
        editor.Selection = editor.ListObjects().First(item => item.Name.StartsWith("extra", StringComparison.Ordinal)).Placed;
        Assert.Null(editor.PlayRecording(0, fromStart: true));
        DatumHandle extra = _level.FindHandle(editor.World, "extra");
        Assert.True(Vector3.Distance(editor.World.Objects.Get(extra).Position, new Vector3(-4, HalfHeight, -4)) < 0.1f);
        Assert.True(editor.World.Recordings.IsPlaying(extra));

        editor.DeleteRecording(0);
        Assert.Equal("other", Assert.Single(((ScenarioTag)editor.Document.Slot.Tag).Recordings).Name);
        editor.Update(0);
        Assert.True(editor.World.Evaluate("(recording_play extra other)").Value.AsBoolean);
    }
}
