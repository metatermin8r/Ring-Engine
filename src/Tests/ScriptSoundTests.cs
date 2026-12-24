using System.Numerics;
using Engine.Core.Actors;
using Engine.Core.Audio;
using Engine.Core.Importing;
using Engine.Core.Objects;
using Engine.Core.Simulation;
using Engine.Core.Tags;
using Engine.Core.Tags.Editing;

namespace Tests;

/// <summary>
/// Sounds that scripts start, and how long a line of speech keeps its speaker
/// busy. Both go by the length stored in the sound's tag. The level has a sound
/// two seconds long, one half a second long, a crate, and a player.
/// </summary>
public sealed class ScriptSoundTests : IDisposable
{
    private const int Rate = 22_050;

    private readonly TestLevel _level = new();

    public ScriptSoundTests()
    {
        MakeSound("long", 2);
        MakeSound("short", 0.5f);
        _level.Write("player.biped", """{ "tag": "biped", "version": 1 }""");
        _level.AddFloor();
        _level.SetPlayer("player.biped", new Vector3(0, 0, 6));
        _level.Place("crates", "box.crate", new Vector3(2, 0.5f, 5), "box");
    }

    public void Dispose() => _level.Dispose();

    /// <summary>Brings in a silent sound of a length, as Tool would from a WAV file.</summary>
    private void MakeSound(string name, float seconds)
    {
        string file = Path.Combine(_level.Folder, name + ".wav");
        File.WriteAllBytes(file, ImportTests.MakeWave(Rate, 1, 16, new short[(int)(Rate * seconds)]));
        Importer.ImportSound(new TagLibrary(_level.Folder, TagTypes.Engine), file, name, name + ".wav");
        File.Delete(file);
    }

    /// <summary>Lists the sounds the level's script may name, as importing a script would.</summary>
    private void Refer(params string[] sounds)
    {
        TagField field = _level.Field("references");
        TagField sound = field.Element!.Fields.First(part => part.Name == "sound");
        var block = (ITagBlock)field.Get(_level.Document.Slot.Tag);
        foreach (string name in sounds)
        {
            TagStruct element = TagEdits.Set(field.Element, field.Element.Create(), "sound", sound.MakeReference(_level.FindTag(name + ".sound")));
            block = TagEdits.Insert(field, block, block.Count, element);
        }

        _level.Set("references", block);
    }

    /// <summary>Makes a looping sound of the three silent sounds, and lists it as one the level's script may name.</summary>
    private void ReferLoop(string name)
    {
        MakeSound("intro", 0.5f);
        MakeSound("round", 1);
        MakeSound("outro", 0.5f);
        _level.Write(name + ".sound_looping", """
            { "tag": "sound_looping", "version": 1, "start": "intro.sound", "loop": "round.sound", "end": "outro.sound", "alternate_loop": "long.sound" }
            """);
        TagField field = _level.Field("references");
        TagField looping = field.Element!.Fields.First(part => part.Name == "sound_looping");
        var block = (ITagBlock)field.Get(_level.Document.Slot.Tag);
        TagStruct element = TagEdits.Set(field.Element, field.Element.Create(), "sound_looping", looping.MakeReference(_level.FindTag(name + ".sound_looping")));
        _level.Set("references", TagEdits.Insert(field, block, block.Count, element));
    }

    private static void Tick(World world, SoundListener listener, int ticks)
    {
        for (int i = 0; i < ticks; i++)
        {
            world.Update();
            listener.HearEffects(world);
            listener.HearLoopingSounds(world);
        }
    }

    // ---- Looping sounds ----

    [Fact]
    public void ALoopingSound_GoesOnUntilAScriptStopsIt_AndTheLevelKeepsOnlyWhatWasAsked()
    {
        ReferLoop("music");
        World world = _level.Start();
        Assert.False(world.LoopingSounds.IsPlaying(0));
        Run(world, "(sound_looping_start \"music\" none 0.5)");
        Assert.True(world.LoopingSounds.IsPlaying(0));
        LoopingSoundData asked = world.LoopingSounds.Slots[0];
        Assert.Equal((1, 0.5f, world.Tick, 0), (asked.Sound, asked.Scale, asked.Start, asked.IsAlternate));

        // Long after any sound of its own would have ended, it is still going.
        for (int i = 0; i < 600; i++)
        {
            world.Update();
        }

        Assert.True(world.LoopingSounds.IsPlaying(0));

        // Louder, and on its alternate. Starting it again changes nothing else.
        Run(world, "(sound_looping_set_scale \"music\" 0.9)");
        Run(world, "(sound_looping_set_alternate \"music\" true)");
        Run(world, "(sound_looping_start \"music\" none 0.9)");
        LoopingSoundData changed = world.LoopingSounds.Slots[0];
        Assert.Equal((0.9f, asked.Start, 1), (changed.Scale, changed.Start, changed.IsAlternate));
        Run(world, "(sound_looping_stop \"music\")");
        Assert.False(world.LoopingSounds.IsPlaying(0));
    }

    [Fact]
    public void WhoeverPlaysTheLevel_HearsItsStartThenItsLoop_AndItsEndWhenItStops()
    {
        ReferLoop("music");
        World world = _level.Start();
        var listener = new SoundListener();
        Tick(world, listener, 5);
        Assert.Equal(0, listener.GetLoopPhase(0));
        Run(world, "(sound_looping_start \"music\" none 1)");
        Tick(world, listener, 1);

        // The start plays for its half second, and then the loop takes over and stays.
        Assert.Equal(1, listener.GetLoopPhase(0));
        Assert.Contains(listener.Heard, sound => sound.Path == "intro.sound");
        Tick(world, listener, 20);
        Assert.Equal(1, listener.GetLoopPhase(0));
        Tick(world, listener, 15);
        Assert.Equal(2, listener.GetLoopPhase(0));
        Tick(world, listener, 300);
        Assert.Equal(2, listener.GetLoopPhase(0));

        // Stopped, its end is heard and nothing is left going.
        Run(world, "(sound_looping_stop \"music\")");
        Tick(world, listener, 1);
        Assert.Equal(0, listener.GetLoopPhase(0));
        Assert.Contains(listener.Heard, sound => sound.Path == "outro.sound");
    }

    [Fact]
    public void AfterGoingBack_AMusicStillAskedFor_ComesInOnItsLoop_AndOneNotYetAskedForIsGone()
    {
        ReferLoop("music");
        World world = _level.Start();
        var listener = new SoundListener();
        var before = new byte[world.SnapshotSize];
        world.Save(before);
        Run(world, "(sound_looping_start \"music\" none 1)");
        Tick(world, listener, 120);
        var during = new byte[world.SnapshotSize];
        world.Save(during);
        ulong checksum = world.Checksum();
        Tick(world, listener, 120);

        // Back to while it was going, by someone who was not listening then: straight into the loop, with no start.
        Assert.True(world.TryRestore(during));
        Assert.Equal(checksum, world.Checksum());
        var late = new SoundListener();
        Tick(world, late, 1);
        Assert.Equal(2, late.GetLoopPhase(0));
        Assert.DoesNotContain(late.Heard, sound => sound.Path == "intro.sound");

        // Back to before it was asked for, it is not going, and no end is played for it.
        Assert.True(world.TryRestore(before));
        Tick(world, listener, 1);
        Assert.False(world.LoopingSounds.IsPlaying(0));
        Assert.Equal(0, listener.GetLoopPhase(0));
    }

    [Fact]
    public void LoopingSounds_CostNoMemoryToKeepGoing()
    {
        ReferLoop("music");
        World world = _level.Start();
        var listener = new SoundListener();
        Run(world, "(sound_looping_start \"music\" none 1)");
        Tick(world, listener, 60);
        SteadyState.AssertNoAllocation(() => Tick(world, listener, 120));
    }

    private static void Run(World world, string source) => Assert.Null(world.Evaluate(source).Error);

    private static int Count(World world, string source)
    {
        Engine.Core.Scripting.ScriptEvaluation result = world.Evaluate(source);
        Assert.Null(result.Error);
        return result.Value.AsInteger;
    }

    private static void Step(World world, int ticks = 1)
    {
        for (int i = 0; i < ticks; i++)
        {
            world.Update();
        }
    }

    // ---- From scripts ----

    [Fact]
    public void AScript_CanWaitForASoundToEnd()
    {
        Refer("long", "short");
        _level.Set("script", """
            (script startup play
              (sound_impulse_start "long" box 1)
              (sleep (sound_impulse_time "long"))
              (print "over"))
            """);
        World world = _level.Start();
        Step(world, 100);
        Assert.Equal(20, Count(world, "(sound_impulse_time \"long\")"));
        Assert.DoesNotContain("over", _level.Log.ToString());
        Step(world, 25);
        Assert.Contains("over", _level.Log.ToString());
        Assert.Equal(0, Count(world, "(sound_impulse_time \"long\")"));

        // One that was never started has no time left either.
        Assert.Equal(0, Count(world, "(sound_impulse_time \"short\")"));
    }

    [Fact]
    public void ASound_CanBeStopped_AndStartingItAgainStartsItOver()
    {
        Refer("long", "short");
        World world = _level.Start();
        Run(world, "(sound_impulse_start \"long\" none 0.5)");
        Step(world, 30);
        Assert.Equal(90, Count(world, "(sound_impulse_time \"long\")"));
        Run(world, "(sound_impulse_start \"long\" none 1)");
        Assert.Equal(120, Count(world, "(sound_impulse_time \"long\")"));
        Assert.Equal(1, world.ScriptSounds.Slots.ToArray().Count(slot => slot.Sound != 0));

        Run(world, "(sound_impulse_stop \"long\")");
        Assert.Equal(0, Count(world, "(sound_impulse_time \"long\")"));
        Assert.Equal(0, world.ScriptSounds.Slots.ToArray().Count(slot => slot.Sound != 0));
    }

    [Fact]
    public void AScript_CanOnlyNameTheLevelsSounds()
    {
        Refer("long");
        World world = _level.Start();
        Assert.Contains("'short' is not one of the sounds", world.Evaluate("(sound_impulse_start \"short\" none 1)").Error);
        Assert.Contains("Expected the path of a sound in quotes", world.Evaluate("(sound_impulse_start box none 1)").Error);
    }

    [Fact]
    public void ThereIsOnlyRoomForSoMany()
    {
        string[] names = [.. Enumerable.Range(0, GameState.MaxScriptSounds + 1).Select(i => $"extra{i}")];
        foreach (string name in names)
        {
            File.Copy(Path.Combine(_level.Folder, "long.sound"), Path.Combine(_level.Folder, name + ".sound"));
            File.Copy(Path.Combine(_level.Folder, "long.sound.data"), Path.Combine(_level.Folder, name + ".sound.data"));
        }

        Refer(names);
        World world = _level.Start();
        foreach (string name in names)
        {
            Run(world, $"(sound_impulse_start \"{name}\" none 1)");
        }

        Assert.Equal(GameState.MaxScriptSounds, world.ScriptSounds.Slots.ToArray().Count(slot => slot.Sound != 0));
        Assert.Contains("16 sounds from scripts are playing already", _level.Log.ToString());

        // Once they have ended there is room again.
        Step(world, 125);
        Run(world, $"(sound_impulse_start \"{names[^1]}\" none 1)");
        Assert.Equal(120, Count(world, $"(sound_impulse_time \"{names[^1]}\")"));
    }

    // ---- What is heard ----

    [Fact]
    public void WhoeverPlaysTheLevel_HearsItWhereItComesFrom_AndStopsItWhenAScriptDoes()
    {
        Refer("long", "short");
        World world = _level.Start();
        var listener = new SoundListener { Position = new Vector3(0, 1, 6) };
        Run(world, "(sound_impulse_start \"long\" box 0.5)");
        Run(world, "(sound_impulse_start \"short\" none 1)");
        world.Update();
        listener.HearEffects(world);
        listener.HearScriptSounds(world);
        HeardSound far = listener.Heard.Single(sound => sound.Path == "long.sound");
        HeardSound near = listener.Heard.Single(sound => sound.Path == "short.sound");
        Assert.Equal(_level.Find(world, "box").Position, far.Position);
        Assert.Equal((0.5f, 1), (far.Volume, near.Volume));
        Assert.Equal(listener.Position, near.Position);

        // It is started once, however long it goes on.
        world.Update();
        listener.HearEffects(world);
        listener.HearScriptSounds(world);
        Assert.Empty(listener.Heard);
    }

    // ---- Speech ----

    [Fact]
    public void ASpeaker_IsBusyForAsLongAsItsLineLasts()
    {
        _level.Write("voice.dialogue", """{ "tag": "dialogue", "version": 1, "pain_body_major": "long.sound", "surprise": "short.sound" }""");
        _level.Write("talker.biped", """{ "tag": "biped", "version": 1, "default_team": "enemy", "shield": 0, "health": 1000, "dialogue": "voice.dialogue" }""");
        _level.Write("mute.biped", """{ "tag": "biped", "version": 1, "default_team": "enemy", "shield": 0, "health": 1000 }""");
        _level.Write("mind.actor", """{ "tag": "actor", "version": 1 }""");
        _level.Write("talker.actor_variant", """{ "tag": "actor_variant", "version": 1, "actor_definition": "mind.actor", "unit": "talker.biped" }""");
        _level.Write("mute.actor_variant", """{ "tag": "actor_variant", "version": 1, "actor_definition": "mind.actor", "unit": "mute.biped" }""");
        _level.Place("actors", "talker.actor_variant", new Vector3(-20, 0.97f, -20), "talker");
        _level.Place("actors", "mute.actor_variant", new Vector3(20, 0.97f, -20), "mute");
        _level.SetEncounter("test", "flags", EncounterFlags.InitiallyBraindead);
        _level.GeneratePathfinding();
        World world = _level.Start();
        Step(world, 5);
        DatumHandle talker = _level.FindHandle(world, "talker");
        DatumHandle mute = _level.FindHandle(world, "mute");

        // A bad hit makes each cry out. One has a sound for that, two seconds long. The other gets the usual time.
        world.Bipeds.Hurt(talker, 500, Vector3.Zero, DatumHandle.None);
        world.Bipeds.Hurt(mute, 500, Vector3.Zero, DatumHandle.None);
        Assert.Equal(120, world.Actors.Get(talker).NextSpeech - world.Tick);
        Assert.Equal(75, world.Actors.Get(mute).NextSpeech - world.Tick);
        Assert.Equal(2, world.Actors.Spoken.Length);
    }

    [Fact]
    public void AScriptsLine_KeepsTheActorItComesFromQuiet()
    {
        Refer("long");
        _level.Write("mute.biped", """{ "tag": "biped", "version": 1, "default_team": "enemy", "shield": 0, "health": 1000 }""");
        _level.Write("mind.actor", """{ "tag": "actor", "version": 1 }""");
        _level.Write("mute.actor_variant", """{ "tag": "actor_variant", "version": 1, "actor_definition": "mind.actor", "unit": "mute.biped" }""");
        _level.Place("actors", "mute.actor_variant", new Vector3(20, 0.97f, -20), "speaker");
        _level.SetEncounter("test", "flags", EncounterFlags.InitiallyBraindead);
        _level.GeneratePathfinding();
        World world = _level.Start();
        Step(world, 5);
        Run(world, "(sound_impulse_start \"long\" (list_get (ai_actors test) 0) 1)");
        DatumHandle speaker = _level.FindHandle(world, "speaker");
        Assert.Equal(120, world.Actors.Get(speaker).NextSpeech - world.Tick);

        // A hit it would have cried out at passes in silence, because it is still saying its line.
        Step(world, 10);
        world.Bipeds.Hurt(speaker, 500, Vector3.Zero, DatumHandle.None);
        Assert.Equal(0, world.Actors.Spoken.Length);
    }

    // ---- Laws 2 and 3, and importing ----

    [Fact]
    public void SoundsFromScripts_GoWithASnapshot_AndDoNotAllocate()
    {
        Refer("long", "short");
        _level.Set("script", """
            (script continuous beep
              (sound_impulse_start "short" box 1)
              (sleep (sound_impulse_time "short")))
            """);
        World world = _level.Start();
        Step(world, 10);
        var snapshot = new byte[world.SnapshotSize];
        world.Save(snapshot);
        ulong checksum = world.Checksum();
        Run(world, "(sound_impulse_start \"long\" none 1)");
        Step(world, 40);
        Assert.True(world.TryRestore(snapshot));
        Assert.Equal(checksum, world.Checksum());
        Assert.Equal(0, Count(world, "(sound_impulse_time \"long\")"));

        var listener = new SoundListener();
        SteadyState.AssertNoAllocation(() =>
        {
            for (int i = 0; i < 90; i++)
            {
                world.Update();
                listener.HearEffects(world);
                listener.HearScriptSounds(world);
            }
        });
    }

    [Fact]
    public void ImportingAScript_ListsTheSoundsItNames_AndRefusesOneThatIsNotThere()
    {
        _level.Document.Save();
        var library = new TagLibrary(_level.Folder, TagTypes.Engine);
        string folder = Directory.CreateTempSubdirectory("ring-sounds-").FullName;
        try
        {
            string script = Path.Combine(folder, "level.rsc");
            File.WriteAllText(script, """
                (script startup a
                  (sound_impulse_start "short" none 1)
                  (sound_impulse_start "long" box 1)
                  (sleep (sound_impulse_time "short")))
                """);
            Importer.ImportScript(library, script, "level", "level.rsc");
            var scenario = (ScenarioTag)new TagLibrary(_level.Folder, TagTypes.Engine).Load("level.scenario")!.Tag;
            Assert.Equal(["short", "long"], scenario.References.Select(reference => reference.SoundName));

            // The level it makes can be loaded and run as it is.
            Level level = Level.Load(new TagLibrary(_level.Folder, TagTypes.Engine).Load("level.scenario")!);
            Assert.Empty(level.ScriptErrors);
            Assert.Equal(2, level.ScriptSounds.Length);

            File.WriteAllText(script, "(script startup a (sound_impulse_start \"nothing/here\" none 1))");
            Assert.Contains("there is no sound tag at nothing/here.sound",
                Assert.Throws<ImportException>(() => Importer.ImportScript(library, script, "level", "level.rsc")).Message);
            scenario = (ScenarioTag)new TagLibrary(_level.Folder, TagTypes.Engine).Load("level.scenario")!.Tag;
            Assert.Equal(2, scenario.References.Count);

            // A script that names none leaves the level with none.
            File.WriteAllText(script, "(script startup a (print \"quiet\"))");
            Importer.ImportScript(library, script, "level", "level.rsc");
            scenario = (ScenarioTag)new TagLibrary(_level.Folder, TagTypes.Engine).Load("level.scenario")!.Tag;
            Assert.Empty(scenario.References);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void ASoundsLength_ComesFromItsTag()
    {
        var sound = (SoundTag)_level.FindTag("long.sound").Tag;
        Assert.Equal(2, sound.GetSeconds(0), 0.001f);
        Assert.Equal(0, sound.GetSeconds(1));
        Assert.Equal(0.5f, ((SoundTag)_level.FindTag("short.sound").Tag).GetSeconds(0), 0.001f);

        // Whoever plays a sound picks the same version as the level did, since both go by the tick and the source.
        Assert.Equal(SoundTag.PickVersion(7, 123, 45), SoundListener.FindVersion(7, 123, 45));
        Assert.Equal(0, SoundTag.PickVersion(0, 123, 45));
    }
}
