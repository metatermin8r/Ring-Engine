using System.Numerics;
using Engine.Core.Actors;
using Engine.Core.Audio;
using Engine.Core.Importing;
using Engine.Core.Objects;
using Engine.Core.Scripting;
using Engine.Core.Simulation;
using Engine.Core.Tags;
using Engine.Core.Tags.Editing;

namespace Tests;

/// <summary>
/// Conversations: who is found to take part, lines said in turn for as long as
/// their sounds last, what stops one, and what it asks of those taking part.
/// The level is a floor, a player, and friends on the ally side. The sounds are
/// silent: "hello" lasts a second, "reply" half a second and "other" two.
/// </summary>
public sealed class ConversationTests : IDisposable
{
    private const float HalfHeight = 0.97f;
    private const int Rate = 22_050;

    private readonly TestLevel _level = new();

    public ConversationTests()
    {
        MakeSound("hello", 1);
        MakeSound("reply", 0.5f);
        MakeSound("other", 2);
        _level.Write("player.biped", """{ "tag": "biped", "version": 1, "health": 100000 }""");
        _level.Write("friend.biped", """{ "tag": "biped", "version": 1, "default_team": "ally", "health": 100, "shield": 0, "dialogue_variant_number": 2 }""");
        _level.Write("guard.biped", """{ "tag": "biped", "version": 1, "default_team": "enemy", "health": 100, "shield": 0 }""");

        // Looks straight ahead, and makes up its mind quickly.
        _level.Write("mind.actor", """
            {
              "tag": "actor", "version": 1, "max_vision_distance": 30, "hearing_distance": 40, "non_combat_perception_time": 0.2,
              "surprise_distance": 0, "idle_facing_range": 0
            }
            """);
        _level.Write("friend.actor_variant", """
            { "tag": "actor_variant", "version": 1, "actor_definition": "mind.actor", "unit": "friend.biped", "flags": ["cannot_use_ranged_weapons"] }
            """);
        _level.Write("medic.actor_variant", """
            { "tag": "actor_variant", "version": 1, "actor_definition": "mind.actor", "unit": "friend.biped", "flags": ["cannot_use_ranged_weapons"] }
            """);
        _level.Write("guard.actor_variant", """
            { "tag": "actor_variant", "version": 1, "actor_definition": "mind.actor", "unit": "guard.biped", "flags": ["cannot_use_ranged_weapons"] }
            """);
        _level.AddFloor();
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

    /// <summary>Adds a squad with an actor at each place, facing along negative Z.</summary>
    private void AddSquad(string encounter, string name, string kind, IEnumerable<Vector3> feet, params (string Field, object Value)[] settings) =>
        _level.AddSquad(encounter, name, kind + ".actor_variant", feet.Select(place => (place + new Vector3(0, HalfHeight, 0), 0f)), settings);

    private TagField Conversations => _level.Field("ai_conversations");

    private TagField Part(string name) => Conversations.Element!.Fields.First(field => field.Name == name);

    private static TagStruct Make(TagField block, params (string Field, object Value)[] values)
    {
        TagStruct element = block.Element!.Create();
        foreach ((string field, object value) in values)
        {
            element = TagEdits.Set(block.Element, element, field, value);
        }

        return element;
    }

    private static ITagBlock Fill(TagField field, TagStruct parent, IEnumerable<TagStruct> elements)
    {
        var block = (ITagBlock)field.Get(parent);
        foreach (TagStruct element in elements)
        {
            block = TagEdits.Insert(field, block, block.Count, element);
        }

        return block;
    }

    private TagStruct Participant(params (string Field, object Value)[] values) => Make(Part("participants"), values);

    /// <summary>A line said by a participant with one sound, or with none.</summary>
    private TagStruct Line(int participant, string? sound, params (string Field, object Value)[] values) =>
        Voices(participant, sound is null ? [] : [(0, sound)], values);

    /// <summary>A line with a sound for each of several voices.</summary>
    private TagStruct Voices(int participant, (int Number, string Sound)[] sounds, params (string Field, object Value)[] values)
    {
        TagField lines = Part("lines");
        TagField variants = lines.Element!.Fields.First(field => field.Name == "variants");
        TagField reference = variants.Element!.Fields.First(field => field.Name == "sound");
        TagStruct line = Make(lines, [("participant", participant), .. values]);
        return TagEdits.Set(lines.Element, line, "variants", Fill(variants, line, sounds.Select(sound => Make(
            variants, ("variant_number", sound.Number), ("sound", reference.MakeReference(_level.FindTag(sound.Sound + ".sound")))))));
    }

    private void AddConversation(string name, TagStruct[] participants, TagStruct[] lines, params (string Field, object Value)[] values)
    {
        TagStruct conversation = Make(Conversations, [("name", name), .. values]);
        conversation = TagEdits.Set(Conversations.Element!, conversation, "participants", Fill(Part("participants"), conversation, participants));
        conversation = TagEdits.Set(Conversations.Element!, conversation, "lines", Fill(Part("lines"), conversation, lines));
        var block = (ITagBlock)Conversations.Get(_level.Document.Slot.Tag);
        _level.Set("ai_conversations", TagEdits.Insert(Conversations, block, block.Count, conversation));
    }

    /// <summary>Starts the level with the player at a place, facing along negative Z.</summary>
    private World Start(Vector3? player = null, float yaw = 0)
    {
        _level.SetPlayer("player.biped", player ?? new Vector3(0, 0, 4), yaw);
        _level.GeneratePathfinding();
        return _level.Start();
    }

    private static bool IsTrue(World world, string script)
    {
        ScriptEvaluation result = world.Evaluate(script);
        Assert.Null(result.Error);
        return result.Value.AsBoolean;
    }

    private static int Count(World world, string script)
    {
        ScriptEvaluation result = world.Evaluate(script);
        Assert.Null(result.Error);
        return result.Value.AsInteger;
    }

    private static void Tell(World world, string script) => Assert.Null(world.Evaluate(script).Error);

    private static void Run(World world, int ticks)
    {
        for (int i = 0; i < ticks; i++)
        {
            world.Update();
        }
    }

    private static void RunUntil(World world, Func<bool> isDone, int limit)
    {
        for (int i = 0; i < limit && !isDone(); i++)
        {
            world.Update();
        }

        Assert.True(isDone(), $"It had not happened after {limit} ticks.");
    }

    private static ConversationData State(World world, int index = 0) => world.Actors.Conversations.States[index];

    private static ConversationStatus Status(World world, int index = 0) => State(world, index).Status;

    private static void PutPlayer(World world, Vector3 feet) =>
        world.Objects.SetTransform(world.Player.Biped, feet + new Vector3(0, 0.96f, 0), Quaternion.Identity);

    /// <summary>Two friends side by side, three meters apart, in front of the player.</summary>
    private void AddTwoFriends() => AddSquad("friends", "pair", "friend", [new Vector3(-1.5f, 0, 0), new Vector3(1.5f, 0, 0)]);

    // ---- Lines in turn ----

    [Fact]
    public void AConversation_SaysItsLinesInTurn_EachForAsLongAsItsSoundLasts()
    {
        AddTwoFriends();
        AddConversation("talk", [Participant(), Participant()],
            [Line(0, "hello"), Line(1, "reply", ("line_delay_time", 0.5f)), Line(0, "other")]);
        World world = Start();
        Assert.Equal((0, Conversations_NoLine), (Count(world, "(ai_conversation_status talk)"), Count(world, "(ai_conversation_line talk)")));
        Assert.True(IsTrue(world, "(ai_conversation talk)"));

        // Two different friends were found, and the first line starts on the next tick.
        ConversationData begun = State(world);
        Assert.Equal(0b11, begun.Present);
        Assert.NotEqual(begun.Speakers[0], begun.Speakers[1]);
        Assert.False(begun.Speakers[0].IsNone || begun.Speakers[1].IsNone);
        world.Update();
        ConversationData first = State(world);
        Assert.Equal((ConversationStatus.Playing, 0, 1, 60), (first.Status, first.Line, first.IsSaid, first.LineEnd - first.LineStart));
        Assert.Equal((3, 0), (Count(world, "(ai_conversation_status talk)"), Count(world, "(ai_conversation_line talk)")));

        // The second waits half a second after the first is over.
        RunUntil(world, () => State(world).Line == 1 && State(world).IsSaid != 0, 200);
        ConversationData second = State(world);
        Assert.Equal(30, second.LineEnd - second.LineStart);
        Assert.InRange(second.LineStart - first.LineEnd, 30, 31);

        RunUntil(world, () => State(world).Line == 2 && State(world).IsSaid != 0, 200);
        Assert.Equal(120, State(world).LineEnd - State(world).LineStart);
        RunUntil(world, () => Status(world) == ConversationStatus.Finished, 200);
        Assert.Equal((6, Conversations_NoLine), (Count(world, "(ai_conversation_status talk)"), Count(world, "(ai_conversation_line talk)")));

        // It can be played again.
        Assert.True(IsTrue(world, "(ai_conversation talk)"));
        Assert.Equal(ConversationStatus.Playing, Status(world));
    }

    private const int Conversations_NoLine = Engine.Core.Actors.Conversations.NoLine;

    [Fact]
    public void AParticipant_CanGiveWhoeverFillsItAName_ThatScriptsAndLaterConversationsUse()
    {
        // The level lists the name, the first conversation gives it to its second speaker, and the second
        // conversation asks for whoever has it.
        AddTwoFriends();
        _level.AddElement("object_names", ("name", "sarge"));
        AddConversation("talk", [Participant(), Participant(("set_new_name", "sarge"))], [Line(0, "hello"), Line(1, "reply")]);
        AddConversation("later", [Participant(("use_this_object", "sarge"))], [Line(0, "other")]);
        World world = Start();

        // Until it is given out, the name is nobody's.
        Assert.True(world.Objects.FindPlaced(Level.FirstFreeName).IsNone);
        Assert.False(IsTrue(world, "(ai_conversation later)"));
        Assert.True(IsTrue(world, "(ai_conversation talk)"));
        DatumHandle named = State(world).Speakers[1];
        Assert.Equal(named, world.Objects.FindPlaced(Level.FirstFreeName));
        Assert.Equal(named, world.Evaluate("(list_get sarge 0)").Value.AsHandle);

        // It is kept in a snapshot, like everything else.
        byte[] saved = new byte[world.SnapshotSize];
        world.Save(saved);
        RunUntil(world, () => Status(world) == ConversationStatus.Finished, 400);
        Assert.True(IsTrue(world, "(ai_conversation later)"));
        Assert.Equal(named, State(world, 1).Speakers[0]);
        Assert.True(world.TryRestore(saved));
        Assert.Equal(named, world.Objects.FindPlaced(Level.FirstFreeName));

        // Gone, they no longer have it, and creating it by name makes nothing.
        Tell(world, "(object_destroy sarge)");
        Assert.True(world.Objects.FindPlaced(Level.FirstFreeName).IsNone);
        Tell(world, "(object_create sarge)");
        Tell(world, "(object_create_anew sarge)");
        Assert.True(world.Objects.FindPlaced(Level.FirstFreeName).IsNone);
    }

    // ---- Halo's other ways of picking ----

    /// <summary>A private at the player's side and their sergeant further off. The private's kind names the sergeant's as its leader.</summary>
    private void AddPrivateAndSergeant(Vector3 sergeant)
    {
        _level.Write("sergeant.actor", """{ "tag": "actor", "version": 1, "idle_facing_range": 0 }""");
        _level.Write("private.actor", """{ "tag": "actor", "version": 1, "idle_facing_range": 0, "leader_type": "sergeant.actor" }""");
        foreach (string rank in (string[])["sergeant", "private"])
        {
            _level.Write($"{rank}.actor_variant", $$"""
                { "tag": "actor_variant", "version": 1, "actor_definition": "{{rank}}.actor", "unit": "friend.biped", "flags": ["cannot_use_ranged_weapons"] }
                """);
        }

        AddSquad("friends", "men", "private", [new Vector3(1, 0, 2)]);
        AddSquad("friends", "lead", "sergeant", [sergeant]);
    }

    private static bool IsSergeant(World world, DatumHandle unit) => world.Level.Leaders[world.Actors.Get(unit).Variant - 1];

    [Theory]
    [InlineData(ConversationSelection.FriendlyActor, false)]
    [InlineData(ConversationSelection.PreferSergeant, true)]
    [InlineData(ConversationSelection.RadioSergeant, true)]
    public void AParticipant_CanPreferASergeant_WhoIsOfAKindThatAnotherKindFollows(ConversationSelection selection, bool picksSergeant)
    {
        // The sergeant is five meters further off than the private, and still within reach.
        AddPrivateAndSergeant(new Vector3(6, 0, 2));
        AddConversation("talk", [Participant(("selection_type", selection))], [Line(0, "hello")], ("trigger_distance", 12f));
        World world = Start();
        Assert.True(IsTrue(world, "(ai_conversation talk)"));
        Assert.Equal(picksSergeant, IsSergeant(world, State(world).Speakers[0]));
    }

    [Theory]
    [InlineData(ConversationSelection.PreferSergeant, true)]
    [InlineData(ConversationSelection.RadioSergeant, true)]
    [InlineData(ConversationSelection.FriendlyActor, true)]
    public void ASergeantOutOfReach_IsStillHeardOnTheRadio_AndOtherwiseSomeoneNearerIsTaken(ConversationSelection selection, bool begins)
    {
        AddPrivateAndSergeant(new Vector3(40, 0, -40));
        AddConversation("talk", [Participant(("selection_type", selection))], [Line(0, "hello")], ("trigger_distance", 12f));
        World world = Start();
        Assert.Equal(begins, IsTrue(world, "(ai_conversation talk)"));
        Assert.Equal(selection == ConversationSelection.RadioSergeant, IsSergeant(world, State(world).Speakers[0]));
    }

    [Fact]
    public void WithNoSergeantInTheLevel_TheRadioOneCannotBegin_AndThePreferenceTakesAnyone()
    {
        AddTwoFriends();
        AddConversation("radio", [Participant(("selection_type", ConversationSelection.RadioSergeant))], [Line(0, "hello")]);
        AddConversation("near", [Participant(("selection_type", ConversationSelection.PreferSergeant))], [Line(0, "hello")]);
        World world = Start();
        Assert.False(IsTrue(world, "(ai_conversation radio)"));
        Assert.True(IsTrue(world, "(ai_conversation near)"));
    }

    [Theory]
    [InlineData(ConversationSelection.InPlayersVehicle, true, true)]
    [InlineData(ConversationSelection.InPlayersVehicle, false, false)]
    [InlineData(ConversationSelection.NotInAVehicle, true, true)]
    public void AParticipant_CanBeWhoeverRidesWithThePlayer_OrSomeoneOnFoot(ConversationSelection selection, bool playerRides, bool begins)
    {
        _level.Write("cart.vehicle", """
            {
              "tag": "vehicle", "version": 1, "size": [2.2, 1.1, 4.2], "mass": 1400,
              "mass_points": [
                { "name": "front left", "flags": ["powered", "front_turning"], "position": [-1, -0.45, -1.45], "radius": 0.4 },
                { "name": "front right", "flags": ["powered", "front_turning"], "position": [1, -0.45, -1.45], "radius": 0.4 },
                { "name": "rear left", "flags": ["powered"], "position": [-1, -0.45, 1.45], "radius": 0.4 },
                { "name": "rear right", "flags": ["powered"], "position": [1, -0.45, 1.45], "radius": 0.4 }],
              "seats": [
                { "label": "driver", "type": "driver", "position": [-0.5, 0.45, 0.2] },
                { "label": "passenger", "type": "passenger", "position": [0.5, 0.45, 0.2] }]
            }
            """);
        _level.Place("vehicles", "cart.vehicle", new Vector3(0, 1.2f, -4), "cart");
        AddTwoFriends();
        AddConversation("talk", [Participant(("selection_type", selection))], [Line(0, "hello")]);
        World world = Start();
        Run(world, 30);
        DatumHandle rider = world.Evaluate("(list_get (ai_actors friends) 0)").Value.AsHandle;
        Tell(world, "(vehicle_load_magic cart \"passenger\" (list_get (ai_actors friends) 0))");
        if (playerRides)
        {
            Tell(world, "(vehicle_load_magic cart \"driver\" (players))");
        }

        Run(world, 2);
        Assert.Equal(begins, IsTrue(world, "(ai_conversation talk)"));
        if (begins)
        {
            // In the player's vehicle it is the one riding along. On foot it is the one who is not.
            Assert.Equal(selection == ConversationSelection.InPlayersVehicle, State(world).Speakers[0] == rider);
        }
    }

    [Fact]
    public void ANameToGive_MustBeListedInTheLevel()
    {
        AddTwoFriends();
        AddConversation("talk", [Participant(), Participant(("set_new_name", "sarge"))], [Line(0, "hello")]);
        Assert.Contains(_level.Scenario.FindProblems(), problem => problem.Field.EndsWith("set_new_name", StringComparison.Ordinal));
        _level.AddElement("object_names", ("name", "sarge"));
        Assert.DoesNotContain(_level.Scenario.FindProblems(), problem => problem.Field.EndsWith("set_new_name", StringComparison.Ordinal));

        // It may not be the name of something placed as well.
        _level.AddElement("object_names", ("name", "sarge"));
        Assert.Contains(_level.Scenario.FindProblems(), problem => problem.Message.Contains("already called 'sarge'", StringComparison.Ordinal));
    }

    [Fact]
    public void AScript_CanWaitForAConversationToEnd()
    {
        AddTwoFriends();
        AddConversation("talk", [Participant(), Participant()], [Line(0, "hello"), Line(1, "reply")]);
        _level.Set("script", """
            (script startup chat
              (ai_conversation talk)
              (sleep_until (= (ai_conversation_status talk) 6) 1)
              (print "over"))
            """);
        World world = Start();
        Run(world, 80);
        Assert.DoesNotContain("over", _level.Log.ToString());
        Run(world, 20);
        Assert.Contains("over", _level.Log.ToString());
    }

    [Fact]
    public void WhoeverIsSpeaking_AndWhoeverIsListening_SayNothingOfTheirOwn()
    {
        AddTwoFriends();
        AddConversation("talk", [Participant(), Participant()], [Line(0, "other")]);
        World world = Start();
        Tell(world, "(ai_conversation talk)");
        world.Update();
        ConversationData data = State(world);
        foreach (DatumHandle biped in new[] { data.Speakers[0], data.Speakers[1] })
        {
            ActorData actor = world.Actors.Get(biped);
            Assert.Equal(data.LineEnd, actor.NextSpeech);
        }
    }

    // ---- Who takes part ----

    [Fact]
    public void WithNobodyToTakePart_ItCannotBegin_UnlessItKeepsTrying()
    {
        AddSquad("friends", "late", "friend", [new Vector3(0, 0, 0)]);
        _level.SetEncounter("friends", "flags", EncounterFlags.NotInitiallyCreated);
        AddConversation("once", [Participant()], [Line(0, "hello")]);
        AddConversation("patient", [Participant()], [Line(0, "hello")], ("flags", ConversationFlags.KeepTryingToPlay));
        World world = Start();
        Assert.False(IsTrue(world, "(ai_conversation once)"));
        Assert.Equal(5, Count(world, "(ai_conversation_status once)"));
        Assert.True(IsTrue(world, "(ai_conversation patient)"));
        Assert.Equal(1, Count(world, "(ai_conversation_status patient)"));
        Run(world, 30);
        Assert.Equal(ConversationStatus.TryingToBegin, Status(world, 1));

        // It begins as soon as someone turns up.
        Tell(world, "(ai_place friends)");
        Run(world, 2);
        Assert.Equal((ConversationStatus.CouldNotBegin, ConversationStatus.Playing), (Status(world, 0), Status(world, 1)));
    }

    [Fact]
    public void ThePlayerMustBeWithinTheTriggerDistance()
    {
        AddSquad("friends", "one", "friend", [new Vector3(0, 0, 0)]);
        AddConversation("near", [Participant()], [Line(0, "hello")], ("trigger_distance", 5f));
        AddConversation("patient", [Participant()], [Line(0, "hello")],
            ("trigger_distance", 5f), ("flags", ConversationFlags.KeepTryingToPlay));
        World world = Start(player: new Vector3(0, 0, 20));
        Assert.False(IsTrue(world, "(ai_conversation near)"));
        Assert.True(IsTrue(world, "(ai_conversation patient)"));
        Run(world, 10);
        Assert.Equal(ConversationStatus.TryingToBegin, Status(world, 1));

        PutPlayer(world, new Vector3(0, 0, 4));
        Run(world, 2);
        Assert.Equal(ConversationStatus.Playing, Status(world, 1));

        // Nobody is in two at once, so the first still cannot begin.
        Assert.False(IsTrue(world, "(ai_conversation near)"));
        Tell(world, "(ai_conversation_stop patient)");
        Assert.True(IsTrue(world, "(ai_conversation near)"));
    }

    [Fact]
    public void AFriendlyActor_IsTheNearestOneOnThePlayersSide()
    {
        AddSquad("friends", "far", "friend", [new Vector3(0, 0, -12)]);
        AddSquad("friends", "near", "friend", [new Vector3(0, 0, -6)]);
        AddSquad("others", "medic", "medic", [new Vector3(6, 0, -14)]);

        // The guard is nearest of all, with its back to everyone.
        AddSquad("foes", "guard", "guard", [new Vector3(0, 0, 0)]);
        _level.SetEncounter("foes", "flags", EncounterFlags.InitiallyBraindead);
        _level.SetEncounter("friends", "flags", EncounterFlags.InitiallyBraindead);
        _level.SetEncounter("others", "flags", EncounterFlags.InitiallyBraindead);
        int medic = ((ScenarioTag)_level.Document.Slot.Tag).ActorPalette.Count - 2;
        AddConversation("friendly", [Participant()], [Line(0, "hello")]);
        AddConversation("anyone", [Participant(("selection_type", ConversationSelection.AnyActor))], [Line(0, "hello")]);
        AddConversation("by_kind", [Participant(("actor_type", medic))], [Line(0, "hello")]);
        AddConversation("by_place", [Participant(("encounter_name", "others"))], [Line(0, "hello")]);
        AddConversation("by_name", [Participant(("use_this_object", "box"))], [Line(0, "hello")]);
        _level.Place("crates", "box.crate", new Vector3(8, 0.5f, 0), "box");
        World world = Start();
        Assert.Equal("medic.actor_variant", ((ScenarioTag)_level.Document.Slot.Tag).ActorPalette[medic].Actor.Slot!.Path);
        Assert.True(IsTrue(world, "(ai_conversation friendly)"));
        Assert.Equal(_level.FindHandle(world, "near"), State(world, 0).Speakers[0]);
        Assert.True(IsTrue(world, "(ai_conversation anyone)"));
        Assert.Equal(_level.FindHandle(world, "guard"), State(world, 1).Speakers[0]);
        Assert.True(IsTrue(world, "(ai_conversation by_kind)"));
        Assert.Equal(_level.FindHandle(world, "medic"), State(world, 2).Speakers[0]);

        // The only one in that encounter is already talking.
        Assert.False(IsTrue(world, "(ai_conversation by_place)"));

        // Anything placed can be named, and a crate can speak as well as anyone.
        Assert.True(IsTrue(world, "(ai_conversation by_name)"));
        Assert.Equal(_level.FindHandle(world, "box"), State(world, 4).Speakers[0]);
    }

    [Fact]
    public void AnOptionalParticipant_IsLeftOut_AndAnAlternateStandsIn()
    {
        AddSquad("friends", "one", "friend", [new Vector3(0, 0, 0)]);
        AddSquad("absent", "nobody", "friend", [new Vector3(5, 0, 0)]);
        _level.SetEncounter("absent", "flags", EncounterFlags.NotInitiallyCreated);

        // The second participant is wanted from an encounter with nobody in it.
        TagStruct missing = Participant(("encounter_name", "absent"), ("flags", ConversationParticipantFlags.Optional));
        AddConversation("short", [Participant(("encounter_name", "friends")), missing], [Line(0, "hello"), Line(1, "other"), Line(0, "reply")]);
        TagStruct wanted = Participant(("encounter_name", "absent"), ("flags", ConversationParticipantFlags.HasAlternate));
        TagStruct standIn = Participant(("encounter_name", "friends"), ("flags", ConversationParticipantFlags.IsAlternate));
        AddConversation("stand_in", [wanted, standIn], [Line(0, "other"), Line(1, "reply")]);
        World world = Start();
        Assert.True(IsTrue(world, "(ai_conversation short)"));
        Assert.Equal(0b01, State(world).Present);
        world.Update();
        RunUntil(world, () => State(world).Line == 2, 100);
        RunUntil(world, () => Status(world) == ConversationStatus.Finished, 100);
        Assert.InRange(world.Tick, 90, 100);

        // With nobody for the first, the second says its own lines.
        Assert.True(IsTrue(world, "(ai_conversation stand_in)"));
        Assert.Equal((0b10, 1), (State(world, 1).Present, State(world, 1).Line));

        // Once someone is there for the first, the stand-in is not wanted.
        Tell(world, "(ai_conversation_stop stand_in)");
        Tell(world, "(ai_place absent)");
        Assert.True(IsTrue(world, "(ai_conversation stand_in)"));
        Assert.Equal((0b01, 0), (State(world, 1).Present, State(world, 1).Line));
    }

    [Fact]
    public void ALine_IsSaidInTheSpeakersOwnVoice_IfItHasOne()
    {
        AddSquad("friends", "one", "friend", [new Vector3(0, 0, 0)]);

        // The friend's biped is voice 2. A voice from nowhere has no number, and gets the first.
        AddConversation("talk", [Participant(), Participant(("selection_type", ConversationSelection.Disembodied))],
            [Voices(0, [(0, "hello"), (2, "other")]), Voices(1, [(7, "reply"), (2, "other")]), Voices(0, [(5, "reply")]), Line(0, null)]);
        World world = Start();
        Tell(world, "(ai_conversation talk)");
        world.Update();
        Assert.Equal((1, 120), (State(world).Variant, State(world).LineEnd - State(world).LineStart));
        Assert.Same(_level.FindTag("other.sound").Tag, world.Actors.Conversations.FindSound(0));
        RunUntil(world, () => State(world).Line == 1 && State(world).IsSaid != 0, 200);
        Assert.Equal((0, 30), (State(world).Variant, State(world).LineEnd - State(world).LineStart));
        Assert.True(world.Actors.Conversations.FindSpeaker(0).IsNone);

        // With no sound for its voice, it gets the first there is.
        RunUntil(world, () => State(world).Line == 2 && State(world).IsSaid != 0, 200);
        Assert.Equal((0, 30), (State(world).Variant, State(world).LineEnd - State(world).LineStart));

        // A line with no sound at all is over at once.
        RunUntil(world, () => State(world).Line == 3 && State(world).IsSaid != 0, 200);
        Assert.Equal((-1, 0), (State(world).Variant, State(world).LineEnd - State(world).LineStart));
        Assert.Null(world.Actors.Conversations.FindSound(0));
        Run(world, 2);
        Assert.Equal(ConversationStatus.Finished, Status(world));
    }

    // ---- What stops it ----

    [Fact]
    public void ADeath_StopsIt_OnlyIfItSaysSo()
    {
        AddTwoFriends();
        AddSquad("friends", "third", "friend", [new Vector3(0, 0, -30)]);
        TagStruct[] lines = [Line(0, "other"), Line(1, "other"), Line(0, "hello")];
        AddConversation("fragile", [Participant(), Participant()], lines, ("flags", ConversationFlags.StopIfDeath));
        AddConversation("sturdy", [Participant(), Participant()], lines);
        World world = Start();
        Tell(world, "(ai_conversation fragile)");
        Run(world, 10);
        world.Bipeds.Hurt(State(world).Speakers[1], 1000, Vector3.Zero, DatumHandle.None);
        Run(world, 2);
        Assert.Equal(7, Count(world, "(ai_conversation_status fragile)"));
        Assert.Equal(Conversations_NoLine, Count(world, "(ai_conversation_line fragile)"));

        // The other goes on without whoever died: a speaker is cut off, and its later lines are left out.
        Assert.True(IsTrue(world, "(ai_conversation sturdy)"));
        Run(world, 10);
        ConversationData before = State(world, 1);
        Assert.Equal((0, 1), (before.Line, before.IsSaid));
        world.Bipeds.Hurt(before.Speakers[0], 1000, Vector3.Zero, DatumHandle.None);
        Run(world, 3);
        Assert.Equal((ConversationStatus.Playing, 1), (Status(world, 1), State(world, 1).Line));
        RunUntil(world, () => Status(world, 1) == ConversationStatus.Finished, 130);
    }

    [Fact]
    public void BeingHurt_OrAnEnemy_StopsIt_OnlyIfItSaysSo()
    {
        AddTwoFriends();
        AddSquad("foes", "guard", "guard", [new Vector3(0, 0, -40)]);
        _level.SetEncounter("foes", "flags", EncounterFlags.InitiallyBraindead);
        TagStruct[] parts = [Participant(), Participant()];
        TagStruct[] lines = [Line(0, "other"), Line(1, "other")];
        AddConversation("hurt", parts, lines, ("flags", ConversationFlags.StopIfDamaged));
        AddConversation("seen", parts, lines, ("flags", ConversationFlags.StopIfVisibleEnemy));
        AddConversation("known", parts, lines, ("flags", ConversationFlags.StopIfAlertedToEnemy));
        AddConversation("calm", parts, lines);
        World world = Start();

        Tell(world, "(ai_conversation calm)");
        Run(world, 5);
        world.Bipeds.Hurt(State(world, 3).Speakers[0], 5, Vector3.Zero, DatumHandle.None);
        Run(world, 5);
        Assert.Equal(ConversationStatus.Playing, Status(world, 3));
        Tell(world, "(ai_conversation_stop calm)");

        Tell(world, "(ai_conversation hurt)");
        Run(world, 5);
        Assert.Equal(ConversationStatus.Playing, Status(world, 0));
        world.Bipeds.Hurt(State(world, 0).Speakers[1], 5, Vector3.Zero, DatumHandle.None);
        Run(world, 2);
        Assert.Equal(ConversationStatus.Aborted, Status(world, 0));

        // Told where the guard is, they know of an enemy without seeing it.
        Tell(world, "(ai_conversation known)");
        Tell(world, "(ai_conversation seen)");
        Assert.Equal((ConversationStatus.Playing, ConversationStatus.CouldNotBegin), (Status(world, 2), Status(world, 1)));
        Tell(world, "(ai_magically_see_unit friends (list_get (ai_actors foes) 0))");
        Run(world, 2);
        Assert.Equal(ConversationStatus.Aborted, Status(world, 2));

        // One that would stop at once does not begin.
        Assert.False(IsTrue(world, "(ai_conversation known)"));
        Assert.Equal(ConversationStatus.CouldNotBegin, Status(world, 2));
    }

    [Fact]
    public void SeeingAnEnemy_StopsIt()
    {
        AddTwoFriends();
        AddSquad("foes", "guard", "guard", [new Vector3(0, 0, -10)]);
        _level.SetEncounter("foes", "flags", EncounterFlags.NotInitiallyCreated);
        AddConversation("seen", [Participant(), Participant()], [Line(0, "other"), Line(1, "other")],
            ("flags", ConversationFlags.StopIfVisibleEnemy));
        World world = Start();
        Tell(world, "(ai_conversation seen)");
        Run(world, 30);
        Assert.Equal(ConversationStatus.Playing, Status(world));

        // The guard appears right in front of them.
        Tell(world, "(ai_place foes)");
        RunUntil(world, () => Status(world) == ConversationStatus.Aborted, 60);
    }

    [Fact]
    public void AScript_CanStopOne_AndLetOneGoOn()
    {
        AddTwoFriends();
        AddConversation("talk", [Participant(), Participant()],
            [Line(0, "reply", ("flags", ConversationLineFlags.WaitAfterUntilToldToAdvance)),
             Line(1, "reply", ("flags", ConversationLineFlags.WaitAfterUntilToldToAdvance)), Line(0, "hello")]);
        AddConversation("patient", [Participant(("encounter_name", "friends")), Participant(("encounter_name", "friends"))],
            [Line(0, "hello")], ("flags", ConversationFlags.KeepTryingToPlay));
        World world = Start();
        Tell(world, "(ai_conversation talk)");
        Run(world, 60);
        Assert.Equal((4, 0), (Count(world, "(ai_conversation_status talk)"), Count(world, "(ai_conversation_line talk)")));
        Run(world, 60);
        Assert.Equal(ConversationStatus.WaitingToAdvance, Status(world));
        Tell(world, "(ai_conversation_advance talk)");
        Run(world, 3);
        Assert.Equal((ConversationStatus.Playing, 1), (Status(world), State(world).Line));

        // Told during the line, it does not stop to wait.
        Tell(world, "(ai_conversation_advance talk)");
        Run(world, 40);
        Assert.Equal((ConversationStatus.Playing, 2), (Status(world), State(world).Line));

        // Both friends are taken, so the other can only try. Stopping that forgets it was asked for.
        Assert.True(IsTrue(world, "(ai_conversation patient)"));
        Assert.Equal(ConversationStatus.TryingToBegin, Status(world, 1));
        Tell(world, "(ai_conversation_stop patient)");
        Assert.Equal(ConversationStatus.None, Status(world, 1));
        Tell(world, "(ai_conversation_stop talk)");
        Assert.Equal(ConversationStatus.Aborted, Status(world));
    }

    // ---- What it asks of them ----

    [Fact]
    public void Listeners_LookAtWhoeverIsSpeaking_AndEveryoneAtWhoeverIsSpokenTo()
    {
        AddTwoFriends();
        AddConversation("talk", [Participant(), Participant()],
            [Line(0, "other", ("flags", ConversationLineFlags.EveryoneLookAtSpeaker)),
             Line(1, "other", ("flags", ConversationLineFlags.EveryoneLookAtAddressee), ("addressee", ConversationAddressee.Player))]);
        World world = Start(player: new Vector3(0, 0, 8));
        Run(world, 30);
        Tell(world, "(ai_conversation talk)");
        ConversationData data = State(world);
        Vector3 speaker = world.Objects.Get(data.Speakers[0]).Position;
        Vector3 listener = world.Objects.Get(data.Speakers[1]).Position;
        Run(world, 100);

        // Both started out facing along negative Z. The listener has turned to the speaker, who has not moved.
        float wanted = MathF.Atan2(-(speaker.X - listener.X), -(speaker.Z - listener.Z));
        Assert.Equal(wanted, world.Bipeds.Get(data.Speakers[1]).Yaw, 0.05f);
        Assert.Equal(0, world.Bipeds.Get(data.Speakers[0]).Yaw, 0.05f);

        // On the second line both look at the player, who is behind them.
        RunUntil(world, () => State(world).Line == 1 && State(world).IsSaid != 0, 60);
        Run(world, 100);
        foreach (DatumHandle biped in new[] { data.Speakers[0], data.Speakers[1] })
        {
            Vector3 from = world.Objects.Get(biped).Position;
            Vector3 to = world.Objects.Get(world.Player.Biped).Position - from;
            float yaw = world.Bipeds.Get(biped).Yaw;
            var facing = new Vector3(-MathF.Sin(yaw), 0, -MathF.Cos(yaw));
            Assert.True(Vector3.Dot(facing, Vector3.Normalize(to with { Y = 0 })) > 0.98f);
        }
    }

    [Fact]
    public void ToldToStopOtherActions_TheyStandStill()
    {
        foreach (string name in new[] { "walker", "stopper" })
        {
            float x = name == "walker" ? -20 : 20;
            AddSquad(name, "patrol", "friend", [new Vector3(x, 0, 0)], ("initial_state", SquadState.MovingLoop));
            _level.AddMovePosition(name, "patrol", new Vector3(x, 0, -25));
            _level.AddMovePosition(name, "patrol", new Vector3(x, 0, 25));
        }

        AddConversation("walking", [Participant(("encounter_name", "walker"))], [Line(0, "other")]);
        AddConversation("standing", [Participant(("encounter_name", "stopper"))], [Line(0, "other")],
            ("flags", ConversationFlags.StopOtherActions));
        World world = Start();
        Run(world, 60);
        Tell(world, "(ai_conversation walking)");
        Tell(world, "(ai_conversation standing)");
        Run(world, 20);
        Vector3 walker = world.Objects.Get(State(world, 0).Speakers[0]).Position;
        Vector3 stopper = world.Objects.Get(State(world, 1).Speakers[0]).Position;
        Run(world, 60);
        Assert.True(Vector3.Distance(walker, world.Objects.Get(State(world, 0).Speakers[0]).Position) > 1);
        Assert.True(Vector3.Distance(stopper, world.Objects.Get(State(world, 1).Speakers[0]).Position) < 0.1f);

        // It goes back to its rounds afterwards.
        RunUntil(world, () => Status(world, 1) == ConversationStatus.Finished, 100);
        Run(world, 120);
        Assert.True(Vector3.Distance(stopper, world.Objects.Get(State(world, 1).Speakers[0]).Position) > 1);
    }

    [Fact]
    public void ALineThatWaitsForItsSpeaker_HasThemComeUpToThePlayer()
    {
        AddSquad("friends", "one", "friend", [new Vector3(0, 0, -20)]);
        AddConversation("talk", [Participant()], [Line(0, "hello", ("flags", ConversationLineFlags.WaitUntilSpeakerNearby))],
            ("run_to_player_dist", 4f));
        World world = Start(player: new Vector3(0, 0, 6));
        Tell(world, "(ai_conversation talk)");
        Run(world, 5);
        Assert.Equal((2, 0), (Count(world, "(ai_conversation_status talk)"), Count(world, "(ai_conversation_line talk)")));
        DatumHandle friend = State(world).Speakers[0];
        RunUntil(world, () => Status(world) == ConversationStatus.Playing && State(world).IsSaid != 0, 1200);
        float distance = Vector3.Distance(world.Objects.Get(friend).Position, world.Objects.Get(world.Player.Biped).Position);
        Assert.InRange(distance, 1, 4.1f);

        // It stops there to say its line.
        Vector3 place = world.Objects.Get(friend).Position;
        Run(world, 30);
        Assert.True(Vector3.Distance(place, world.Objects.Get(friend).Position) < 0.5f);
    }

    [Fact]
    public void ThePlayer_MayHaveToBeInView_OrLookingTheirWay()
    {
        AddSquad("friends", "one", "friend", [new Vector3(0, 0, -6)]);
        AddConversation("seen", [Participant()], [Line(0, "hello")], ("flags", ConversationFlags.PlayerMustBeVisible));
        AddConversation("watched", [Participant()], [Line(0, "hello")], ("flags", ConversationFlags.PlayerMustBeLooking));

        // A wall stands between them. The player faces the friend through it.
        _level.Place("scenery", "wall.scenery", new Vector3(0, 15, 0), "wall", new Vector3(90, 0, 0));
        World world = Start(player: new Vector3(0, 0, 6));
        Assert.False(IsTrue(world, "(ai_conversation seen)"));
        Assert.True(IsTrue(world, "(ai_conversation watched)"));
        Tell(world, "(ai_conversation_stop watched)");

        // Round the end of the wall they can see each other, but the player is not looking that way.
        PutPlayer(world, new Vector3(12, 0, -6));
        Assert.True(IsTrue(world, "(ai_conversation seen)"));
        Tell(world, "(ai_conversation_stop seen)");
        Assert.False(IsTrue(world, "(ai_conversation watched)"));
    }

    // ---- What is heard ----

    [Fact]
    public void ALine_IsHeardWhereItsSpeakerIs_AndAVoiceFromNowhereBesideTheListener()
    {
        AddSquad("friends", "one", "friend", [new Vector3(0, 0, 0)]);
        AddConversation("talk", [Participant(), Participant(("selection_type", ConversationSelection.Disembodied))],
            [Line(0, "hello"), Line(1, "other")]);
        World world = Start();
        var listener = new SoundListener { Position = new Vector3(0, 1, 6) };
        Tell(world, "(ai_conversation talk)");
        world.Update();
        listener.HearEffects(world);
        listener.HearConversations(world);
        HeardSound heard = Assert.Single(listener.Heard);
        Assert.Equal(("hello.sound", world.Objects.Get(State(world).Speakers[0]).Position), (heard.Path, heard.Position));

        // It is started once, however long it goes on.
        world.Update();
        listener.HearEffects(world);
        listener.HearConversations(world);
        Assert.Empty(listener.Heard);
        for (int i = 0; i < 200 && listener.Heard.Count == 0; i++)
        {
            world.Update();
            listener.HearEffects(world);
            listener.HearConversations(world);
        }

        heard = Assert.Single(listener.Heard);
        Assert.Equal(("other.sound", listener.Position, 1f), (heard.Path, heard.Position, heard.Volume));
    }

    // ---- The laws ----

    [Fact]
    public void AConversation_CarriesOnFromASnapshot()
    {
        AddTwoFriends();
        AddConversation("talk", [Participant(), Participant()],
            [Line(0, "hello", ("flags", ConversationLineFlags.EveryoneLookAtSpeaker)), Line(1, "reply", ("line_delay_time", 0.25f)), Line(0, "other")]);
        World world = Start();
        Tell(world, "(ai_conversation talk)");
        Run(world, 40);
        var snapshot = new byte[world.SnapshotSize];
        world.Save(snapshot);
        Run(world, 300);
        ulong after = world.Checksum();
        Assert.Equal(ConversationStatus.Finished, Status(world));

        Assert.True(world.TryRestore(snapshot));
        Assert.Equal((ConversationStatus.Playing, 0), (Status(world), State(world).Line));
        Run(world, 300);
        Assert.Equal(after, world.Checksum());
    }

    [Fact]
    public void Conversations_DoNotAllocate()
    {
        AddTwoFriends();
        AddSquad("absent", "nobody", "friend", [new Vector3(5, 0, 0)]);
        _level.SetEncounter("absent", "flags", EncounterFlags.NotInitiallyCreated);
        AddConversation("talk", [Participant(("encounter_name", "friends")), Participant(("encounter_name", "friends"))],
            [Line(0, "other", ("flags", ConversationLineFlags.EveryoneLookAtSpeaker)), Line(1, "other"), Line(0, "other")],
            ("flags", ConversationFlags.StopIfVisibleEnemy | ConversationFlags.StopOtherActions));
        AddConversation("patient", [Participant(("encounter_name", "absent"))], [Line(0, "hello")],
            ("flags", ConversationFlags.KeepTryingToPlay | ConversationFlags.PlayerMustBeVisible));
        World world = Start();
        Tell(world, "(ai_conversation talk)");
        Tell(world, "(ai_conversation patient)");
        Run(world, 30);
        SteadyState.AssertNoAllocation(() => world.Update());
        Assert.Equal((ConversationStatus.Playing, ConversationStatus.TryingToBegin), (Status(world, 0), Status(world, 1)));
    }

    [Fact]
    public void ALineOrParticipant_ThatNamesSomethingMissing_IsAProblem()
    {
        AddTwoFriends();
        AddConversation("talk", [Participant(("use_this_object", "nobody")), Participant(("encounter_name", "nowhere"))],
            [Line(2, "hello"), Line(0, "hello", ("addressee", ConversationAddressee.Participant), ("addressee_participant", 5))]);
        AddConversation("talk", [], []);
        var scenario = (ScenarioTag)_level.Document.Slot.Tag;
        string[] fields = [.. scenario.FindProblems().Select(problem => problem.Field)];
        Assert.Equal(
            [
                "ai_conversations[1].name", "ai_conversations[0].participants[0].use_this_object",
                "ai_conversations[0].participants[1].encounter_name", "ai_conversations[0].lines[0].participant",
                "ai_conversations[0].lines[1].addressee_participant",
            ],
            fields);
    }
}
