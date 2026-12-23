using System.Numerics;
using Engine.Core.Importing;
using Engine.Core.Objects;
using Engine.Core.Rendering;
using Engine.Core.Simulation;
using Engine.Core.Tags;
using Engine.Core.Tags.Editing;

namespace Tests;

/// <summary>
/// What scripts ask of the camera and the screen for a cutscene: camera points,
/// moves between them, fades, the bars, titles, and the player's controls. The
/// level is a floor with a player, a crate, two camera points and two titles.
/// </summary>
public sealed class CinematicTests : IDisposable
{
    private const string Player = "(list_get (players) 0)";
    private const float Narrow = 30 * (MathF.PI / 180);

    private readonly TestLevel _level = new();

    public CinematicTests()
    {
        _level.Write("player.biped", """{ "tag": "biped", "version": 1 }""");
        _level.AddFloor();
        _level.SetPlayer("player.biped", new Vector3(0, 0, 6));
        _level.Place("crates", "box.crate", new Vector3(2, 0.5f, 5), "box");
        AddTo("camera_points", ("name", "high"), ("position", new Vector3(0, 10, 0)), ("rotation", new Vector3(90, 0, 0)));
        AddTo("camera_points", ("name", "low"), ("position", new Vector3(8, 2, 0)), ("field_of_view", 30f));
        AddTo("cutscene_titles", ("name", "chapter"), ("text", "Chapter One"), ("fade_in_time", 0.5f), ("up_time", 1f), ("fade_out_time", 0.5f));
        AddTo("cutscene_titles", ("name", "place"), ("text", "Somewhere"));
    }

    public void Dispose() => _level.Dispose();

    private void AddTo(string blockName, params (string Field, object Value)[] values)
    {
        TagField field = _level.Field(blockName);
        TagStruct element = field.Element!.Create();
        foreach ((string name, object value) in values)
        {
            element = TagEdits.Set(field.Element, element, name, value);
        }

        var block = (ITagBlock)field.Get(_level.Document.Slot.Tag);
        _level.Set(blockName, TagEdits.Insert(field, block, block.Count, element));
    }

    private static void Run(World world, string source) => Assert.Null(world.Evaluate(source).Error);

    private static int Ask(World world, string source)
    {
        Engine.Core.Scripting.ScriptEvaluation result = world.Evaluate(source);
        Assert.Null(result.Error);
        return result.Value.AsInteger;
    }

    private static void Step(World world, int ticks = 1, Vector2 move = default, float yaw = 0, float pitch = 0, PlayerButtons buttons = PlayerButtons.None)
    {
        for (int i = 0; i < ticks; i++)
        {
            world.Update(PlayerInput.From(move, yaw, pitch, buttons));
        }
    }

    private static void AssertNear(Vector3 expected, Vector3 actual, float within = 0.001f) =>
        Assert.True(Vector3.Distance(expected, actual) <= within, $"Expected {expected}, and got {actual}.");

    // ---- The camera ----

    [Fact]
    public void Camera_IsThePlayersUntilAScriptPutsItSomewhere()
    {
        World world = _level.Start();
        Assert.False(world.Cinematics.IsCameraScripted);
        Assert.Null(world.Cinematics.FindCamera(world.Tick));

        // With the camera taken and put nowhere, it still sees what the player sees.
        Run(world, "(camera_control true)");
        Assert.True(world.Cinematics.IsCameraScripted);
        Assert.Null(world.Cinematics.FindCamera(world.Tick));

        Run(world, "(camera_set high 0)");
        CameraView view = world.Cinematics.FindCamera(world.Tick)!.Value;
        AssertNear(new Vector3(0, 10, 0), view.Position);
        AssertNear(-Vector3.UnitX, Vector3.Transform(-Vector3.UnitZ, view.Rotation));
        Assert.Equal(CameraView.UsualFieldOfView, view.FieldOfView);

        // Given back, the camera point is remembered for the next time.
        Run(world, "(camera_control false)");
        Assert.Null(world.Cinematics.FindCamera(world.Tick));
        Run(world, "(camera_control true)");
        AssertNear(new Vector3(0, 10, 0), world.Cinematics.FindCamera(world.Tick)!.Value.Position);
        Assert.Contains("no camera point called 'nowhere'", world.Evaluate("(camera_set nowhere 0)").Error);
    }

    [Fact]
    public void Camera_MovesOverTicks_EasingInAndOut()
    {
        World world = _level.Start();
        Run(world, "(camera_control true)");
        Run(world, "(camera_set high 0)");
        Run(world, "(camera_set low 100)");
        Assert.Equal(100, Ask(world, "(camera_time)"));
        AssertNear(new Vector3(0, 10, 0), world.Cinematics.FindCamera(world.Tick)!.Value.Position);

        Step(world, 25);
        Assert.Equal(75, Ask(world, "(camera_time)"));
        CameraView early = world.Cinematics.FindCamera(world.Tick)!.Value;

        // A quarter of the time in, it has gone less than a quarter of the way.
        Assert.InRange(early.Position.X, 0.5f, 1.9f);

        Step(world, 25);
        CameraView half = world.Cinematics.FindCamera(world.Tick)!.Value;
        AssertNear(new Vector3(4, 6, 0), half.Position);
        Assert.Equal((CameraView.UsualFieldOfView + Narrow) / 2, half.FieldOfView, 0.0001f);

        // Between ticks, for drawing, it is between the two.
        float between = world.Cinematics.FindCamera(world.Tick + 0.5f)!.Value.Position.X;
        Step(world);
        Assert.InRange(between, half.Position.X, world.Cinematics.FindCamera(world.Tick)!.Value.Position.X);

        Step(world, 60);
        Assert.Equal(0, Ask(world, "(camera_time)"));
        CameraView end = world.Cinematics.FindCamera(world.Tick)!.Value;
        AssertNear(new Vector3(8, 2, 0), end.Position);
        Assert.Equal(Narrow, end.FieldOfView, 0.0001f);
    }

    [Fact]
    public void ACameraMoveThatInterruptsAnother_StartsFromWhereThatOneHadGot()
    {
        World world = _level.Start();
        Run(world, "(camera_control true)");
        Run(world, "(camera_set high 0)");
        Run(world, "(camera_set low 100)");
        Step(world, 50);
        Vector3 reached = world.Cinematics.FindCamera(world.Tick)!.Value.Position;
        Run(world, "(camera_set high 40)");
        AssertNear(reached, world.Cinematics.FindCamera(world.Tick)!.Value.Position);
        Step(world, 40);
        AssertNear(new Vector3(0, 10, 0), world.Cinematics.FindCamera(world.Tick)!.Value.Position);

        // With no ticks, it cuts, whatever was going on.
        Run(world, "(camera_set low 100)");
        Step(world, 10);
        Run(world, "(camera_set high 0)");
        AssertNear(new Vector3(0, 10, 0), world.Cinematics.FindCamera(world.Tick)!.Value.Position);
    }

    [Fact]
    public void TheFirstMove_StartsFromThePlayersEyes()
    {
        World world = _level.Start();
        Step(world, 30, yaw: 0.5f);
        var tag = (BipedTag)world.Objects.GetDefinition(world.Player.Biped);
        Vector3 eyes = world.Objects.Get(world.Player.Biped).Position + new Vector3(0, BipedSystem.EyeOffset(tag), 0);
        Run(world, "(camera_set high 60)");
        Run(world, "(camera_control true)");
        CameraView view = world.Cinematics.FindCamera(world.Tick)!.Value;
        AssertNear(eyes, view.Position);
        AssertNear(
            Vector3.Transform(-Vector3.UnitZ, Quaternion.CreateFromYawPitchRoll(0.5f, 0, 0)),
            Vector3.Transform(-Vector3.UnitZ, view.Rotation), 0.01f);
    }

    [Fact]
    public void ACameraPoint_CanBeMeasuredFromAnObject()
    {
        World world = _level.Start();
        Step(world, 30);
        DatumHandle box = _level.FindHandle(world, "box");
        world.Objects.SetTransform(box, new Vector3(20, 3, 0), Quaternion.CreateFromYawPitchRoll(MathF.PI / 2, 0, 0));
        Run(world, "(camera_control true)");
        Run(world, "(camera_set_relative low 0 box)");
        Assert.Equal(box, world.Cinematics.CameraObject);

        // The point is 8 m along the box's own X axis, which now points along negative Z.
        CameraView view = world.Cinematics.FindCamera(world.Tick)!.Value;
        AssertNear(new Vector3(20, 5, -8), view.Position);
        AssertNear(-Vector3.UnitX, Vector3.Transform(-Vector3.UnitZ, view.Rotation));

        // Drawing says where the box is between ticks, and the camera goes with it.
        AssertNear(new Vector3(8, 2, 0), world.Cinematics.FindCamera(world.Tick, (Vector3.Zero, Quaternion.Identity))!.Value.Position);

        // Without the box, the point is one in the level again.
        Run(world, "(object_destroy box)");
        AssertNear(new Vector3(8, 2, 0), world.Cinematics.FindCamera(world.Tick)!.Value.Position);
    }

    [Fact]
    public void Camera_CanSeeThroughAUnitsEyes()
    {
        World world = _level.Start();
        Step(world, 30, yaw: 1, pitch: 0.2f);
        Run(world, "(camera_control true)");
        Run(world, $"(camera_set_first_person {Player})");
        Assert.Equal(world.Player.Biped, world.Cinematics.CameraUnit);
        var tag = (BipedTag)world.Objects.GetDefinition(world.Player.Biped);
        CameraView view = world.Cinematics.FindCamera(world.Tick)!.Value;
        AssertNear(world.Objects.Get(world.Player.Biped).Position + new Vector3(0, BipedSystem.EyeOffset(tag), 0), view.Position);
        AssertNear(
            Vector3.Transform(-Vector3.UnitZ, Quaternion.CreateFromYawPitchRoll(1, 0.2f, 0)),
            Vector3.Transform(-Vector3.UnitZ, view.Rotation), 0.01f);

        // Seen through the player's own eyes, the game draws what it always does.
        var clock = new WorldClock(world);
        var player = new PlayerView(clock);
        Assert.True(player.Enter());
        Assert.Null(player.FindScriptedView());
        Run(world, "(camera_set high 0)");
        AssertNear(new Vector3(0, 10, 0), player.FindScriptedView()!.Value.Position);
        Assert.Equal(CameraView.UsualFieldOfView, player.FieldOfView);

        world.Evaluate("(camera_set_first_person box)");
        Assert.Contains("not a biped", _level.Log.ToString());
    }

    // ---- The screen ----

    [Fact]
    public void Fades_GoToAColorAndBack()
    {
        World world = _level.Start();
        Assert.Equal(0, world.Cinematics.FindFade(world.Tick).Amount);
        Run(world, "(fade_out 1 0.5 0 20)");
        Step(world, 5);
        (float amount, TagColor color) = world.Cinematics.FindFade(world.Tick);
        Assert.Equal((0.25f, new TagColor(1, 0.5f, 0)), (amount, color));

        // It stays once it is there.
        Step(world, 100);
        Assert.Equal(1, world.Cinematics.FindFade(world.Tick).Amount);

        Run(world, "(fade_in 0 0 0 10)");
        Assert.Equal((1, new TagColor(0, 0, 0)), world.Cinematics.FindFade(world.Tick));
        Step(world, 4);
        Assert.Equal(0.6f, world.Cinematics.FindFade(world.Tick).Amount, 0.0001f);
        Step(world, 6);
        Assert.Equal(0, world.Cinematics.FindFade(world.Tick).Amount);

        // With no ticks, it is there at once.
        Run(world, "(fade_out 0 0 0 0)");
        Assert.Equal(1, world.Cinematics.FindFade(world.Tick).Amount);
    }

    [Fact]
    public void Letterbox_AndTheCutsceneItself_AreSwitches()
    {
        World world = _level.Start();
        Assert.False(world.Cinematics.IsInProgress);
        Assert.False(world.Cinematics.Letterbox.IsShown);
        Step(world, 7);
        Run(world, "(cinematic_start)");
        Run(world, "(cinematic_show_letterbox true)");
        Step(world, 3);

        // Asking again changes nothing, so the bars do not slide in twice.
        Run(world, "(cinematic_start)");
        Run(world, "(cinematic_show_letterbox true)");
        Assert.Equal((true, 7), (world.Cinematics.IsInProgress, world.Cinematics.Start));
        Assert.Equal((true, 7), world.Cinematics.Letterbox);

        Run(world, "(cinematic_show_letterbox false)");
        Run(world, "(cinematic_stop)");
        Assert.False(world.Cinematics.IsInProgress);
        Assert.Equal((false, 10), world.Cinematics.Letterbox);
    }

    [Fact]
    public void Titles_StartNowOrLater_AndMakeWayWhenThereAreTooMany()
    {
        World world = _level.Start();
        Step(world, 10);
        Run(world, "(cinematic_set_title chapter)");
        Run(world, "(cinematic_set_title_delayed place 1.5)");
        Assert.Equal([(1, 10), (2, 100), (0, 0), (0, 0)], world.Cinematics.Titles.ToArray().Select(title => (title.Title, title.Start)));

        // Shown again, a title starts again in the same place.
        Step(world, 5);
        Run(world, "(cinematic_set_title chapter)");
        Assert.Equal((1, 15), (world.Cinematics.Titles[0].Title, world.Cinematics.Titles[0].Start));

        // Once one has been and gone, its place is free. The chapter lasts two seconds.
        Step(world, 120);
        Run(world, "(cinematic_set_title place)");
        Assert.Equal([(0, 0), (2, 135), (0, 0), (0, 0)], world.Cinematics.Titles.ToArray().Select(title => (title.Title, title.Start)));
        Assert.Contains("no cutscene title called 'nothing'", world.Evaluate("(cinematic_set_title nothing)").Error);
    }

    // ---- The controls ----

    [Fact]
    public void WithInputOff_ThePlayerCanOnlyLookAround()
    {
        World world = _level.Start();
        Step(world, 30);
        DatumHandle biped = world.Player.Biped;
        Vector3 start = world.Objects.Get(biped).Position;
        Run(world, "(player_enable_input false)");
        Assert.False(world.Cinematics.IsInputOn);
        Step(world, 60, move: new Vector2(0, 1), yaw: 0.7f, buttons: PlayerButtons.Jump | PlayerButtons.Fire);
        AssertNear(start, world.Objects.Get(biped).Position, 0.01f);
        Assert.Equal((0.7f, PlayerButtons.None), (world.Bipeds.Get(biped).Yaw, world.Bipeds.Get(biped).Buttons), new LookComparer());

        // With looking off as well, nothing they do reaches the biped.
        Assert.False(Ask(world, "(player_camera_control false)") != 0);
        Step(world, 10, yaw: 2);
        Assert.Equal(0.7f, world.Bipeds.Get(biped).Yaw, 0.001f);

        Assert.True(Ask(world, "(player_camera_control true)") != 0);
        Run(world, "(player_enable_input true)");
        Step(world, 60, move: new Vector2(0, 1), yaw: 2);
        Assert.Equal(2, world.Bipeds.Get(biped).Yaw, 0.001f);
        Assert.True(Vector3.Distance(start, world.Objects.Get(biped).Position) > 1);
    }

    private sealed class LookComparer : IEqualityComparer<(float Yaw, PlayerButtons Buttons)>
    {
        public bool Equals((float Yaw, PlayerButtons Buttons) x, (float Yaw, PlayerButtons Buttons) y) =>
            MathF.Abs(x.Yaw - y.Yaw) < 0.001f && x.Buttons == y.Buttons;

        public int GetHashCode((float Yaw, PlayerButtons Buttons) obj) => 0;
    }

    // ---- Running in the live level ----

    private const string Cutscene = """
        (script startup show
          (sleep 20)
          (fade_out 0 0 0 0)
          (cinematic_start)
          (cinematic_show_letterbox true)
          (player_enable_input false)
          (camera_control true)
          (camera_set high 0)
          (fade_in 0 0 0 30)
          (cinematic_set_title chapter)
          (camera_set low 200)
          (sleep (camera_time))
          (object_create_anew box)
          (camera_control false)
          (cinematic_show_letterbox false)
          (player_enable_input true)
          (cinematic_stop))
        """;

    [Fact]
    public void ACutscene_IsSavedAndRestoredPartWayThrough()
    {
        _level.Set("script", Cutscene);
        World world = _level.Start();
        Step(world, 120);
        Assert.True(world.Cinematics.IsInProgress && world.Cinematics.IsCameraScripted && !world.Cinematics.IsInputOn);
        byte[] snapshot = new byte[world.SnapshotSize];
        world.Save(snapshot);
        Vector3 seenFrom = world.Cinematics.FindCamera(world.Tick)!.Value.Position;
        Step(world, 150);
        Assert.False(world.Cinematics.IsInProgress || world.Cinematics.IsCameraScripted);
        ulong end = world.Checksum();

        Assert.True(world.TryRestore(snapshot));
        Assert.True(world.Cinematics.IsInProgress && world.Cinematics.Letterbox.IsShown);
        AssertNear(seenFrom, world.Cinematics.FindCamera(world.Tick)!.Value.Position);
        Assert.Equal(1, world.Cinematics.Titles[0].Title);
        Step(world, 150);
        Assert.Equal(end, world.Checksum());

        // Starting again clears it all.
        Run(world, "(fade_out 1 1 1 0)");
        world.Reset(0);
        Assert.Equal(0, world.Cinematics.FindFade(world.Tick).Amount);
        Assert.Equal(0, world.Cinematics.Titles[0].Title);
    }

    [Fact]
    public void SkippingACutscene_LeavesTheLevelAsIfItHadBeenWatched()
    {
        _level.Set("script", Cutscene);
        World watched = _level.Start();
        Step(watched, 221);
        Assert.False(watched.Cinematics.IsInProgress);

        using World world = _level.Start();
        var clock = new WorldClock(world);
        PlayerInput nothing = PlayerInput.From(Vector2.Zero, 0, 0, PlayerButtons.None);

        // Outside a cutscene there is nothing to skip.
        clock.Skip();
        Assert.False(clock.IsSkipping);
        for (int i = 0; i < 60; i++)
        {
            clock.Advance(Engine.Core.EngineInfo.SecondsPerTick, () => nothing);
        }

        Assert.True(world.Cinematics.IsInProgress);
        clock.Skip();
        Assert.True(clock.IsSkipping);

        // However little real time goes by, the level runs on until the cutscene is over, and no further.
        for (int i = 0; i < 1000 && clock.IsSkipping; i++)
        {
            clock.Advance(0, () => nothing);
        }

        Assert.False(clock.IsSkipping);
        Assert.False(world.Cinematics.IsInProgress);
        Assert.Equal(0, clock.SecondsSinceSkip);
        Assert.Equal((watched.Tick, watched.Checksum()), (world.Tick, world.Checksum()));
        watched.Dispose();
    }

    [Fact]
    public void RunningACutscene_DoesNotAllocate()
    {
        World world = _level.Start();
        Run(world, "(cinematic_start)");
        Run(world, "(camera_control true)");
        Run(world, "(camera_set high 0)");
        Run(world, "(camera_set_relative low 600 box)");
        Run(world, "(fade_in 0 0 0 600)");
        Run(world, "(cinematic_set_title chapter)");
        Run(world, "(player_enable_input false)");
        int tick = 0;
        SteadyState.AssertNoAllocation(() =>
        {
            for (int i = 0; i < 30; i++)
            {
                tick++;
                world.Update(PlayerInput.From(new Vector2(MathF.Sin(tick * 0.1f), 0), tick * 0.01f, 0, PlayerButtons.None));
                Assert.True(world.Cinematics.FindCamera(world.Tick + 0.5f).HasValue);
                Assert.True(world.Cinematics.FindFade(world.Tick).Amount > 0);
            }
        });
    }

    // ---- The titles file ----

    [Fact]
    public void ImportingAScript_TakesTheTitlesFileBesideIt()
    {
        _level.Document.Save();
        var library = new TagLibrary(_level.Folder, TagTypes.Engine);
        string folder = Directory.CreateTempSubdirectory("ring-titles-").FullName;
        try
        {
            string script = Path.Combine(folder, "level.rsc");
            string titles = Path.Combine(folder, "level.titles");
            File.WriteAllText(script, "(script startup a (cinematic_set_title chapter))");

            // With no titles file, the level's own are kept.
            Importer.ImportScript(library, script, "level", "level.rsc");
            var scenario = (ScenarioTag)new TagLibrary(_level.Folder, TagTypes.Engine).Load("level.scenario")!.Tag;
            Assert.Equal(["chapter", "place"], scenario.CutsceneTitles.Select(title => title.Name));

            // With one, the file says which titles there are and what they read. One the level had keeps its times.
            File.WriteAllText(titles, "; chapters\nnew_one = Arrival\nchapter = Chapter Two\n");
            Importer.ImportScript(library, script, "level", "level.rsc");
            scenario = (ScenarioTag)new TagLibrary(_level.Folder, TagTypes.Engine).Load("level.scenario")!.Tag;
            Assert.Equal(
                [("new_one", "Arrival", 1f), ("chapter", "Chapter Two", 0.5f)],
                scenario.CutsceneTitles.Select(title => (title.Name, title.Text, title.FadeInTime)));

            File.WriteAllText(titles, "new_one = Arrival\n");
            Assert.Contains("no cutscene title called 'chapter'",
                Assert.Throws<ImportException>(() => Importer.ImportScript(library, script, "level", "level.rsc")).Message);
            File.WriteAllText(titles, "chapter = One\nchapter = Two\n");
            Assert.Contains("already called 'chapter'",
                Assert.Throws<ImportException>(() => Importer.ImportScript(library, script, "level", "level.rsc")).Message);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
