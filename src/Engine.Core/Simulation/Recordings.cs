using System.Collections.Immutable;
using System.Numerics;
using Engine.Core.Objects;
using Engine.Core.Scripting;
using Engine.Core.Tags;

namespace Engine.Core.Simulation;

/// <summary>What happens to a unit when its recording runs out.</summary>
internal enum PlaybackEnd
{
    /// <summary>Its controls are let go, and it is its own again.</summary>
    Stop,
    /// <summary>It is removed from the level.</summary>
    Delete,
    /// <summary>A vehicle that flies is left hanging where it is, until its recording is killed or another is played on it.</summary>
    Hover,
}

/// <summary>
/// One recording being played on one unit, as an entry in Halo's table of them is:
/// the unit, how far through it is, where in the stream it has read to, and the
/// controls as of now. Whole numbers only, so that the state block has no gaps.
/// </summary>
internal struct PlaybackData
{
    /// <summary>The biped or vehicle being worked. None for a free entry.</summary>
    public DatumHandle Unit;

    /// <summary>Which of the level's recordings.</summary>
    public int Recording;

    /// <summary>How many ticks of it have been played.</summary>
    public int Tick;

    /// <summary>How far through its stream the reading has got, and how many more ticks the controls stay as they are.</summary>
    public int Offset;
    public int Wait;

    /// <summary>The controls as of the tick last read: the fields of a <see cref="PlayerInput"/>.</summary>
    public int MoveRight;
    public int MoveForward;
    public int MoveUp;
    public int Yaw;
    public int Pitch;
    public int Buttons;

    /// <summary>The buttons as of the tick before, so that a vehicle with nobody in it can tell a press from a hold.</summary>
    public int LastButtons;

    /// <summary>A <see cref="PlaybackEnd"/>.</summary>
    public int End;

    /// <summary>1 once the recording has run out and a vehicle is being held where it is.</summary>
    public int IsHolding;

    public readonly PlayerInput Input => new((sbyte)MoveRight, (sbyte)MoveForward, (sbyte)MoveUp, (ushort)Yaw, (short)Pitch, (PlayerButtons)Buttons);
}

/// <summary>
/// Plays recordings back, as Halo: Combat Evolved's recorded animations are played.
/// A recording is what someone did at the controls, tick by tick. Each tick this
/// hands the next of it to the unit, just as a player's input or an actor's mind
/// would have, and the simulation does the rest. Because the simulation always gives
/// the same result, the unit does what it did when it was recorded, as long as it
/// starts from the same place and nothing in its way has changed.
///
/// A biped is worked through its own controls. A vehicle is worked directly, with
/// nobody in its driver's seat needed, and whatever a driver does meanwhile is ignored.
/// </summary>
public sealed class RecordingSystem
{
    private readonly World _world;

    internal RecordingSystem(World world) => _world = world;

    private Span<PlaybackData> Entries => _world.State.Playbacks.Items;

    /// <summary>True while a recording is being played on a unit, or is holding it where it ended.</summary>
    public bool IsPlaying(DatumHandle unit) => Find(unit) >= 0;

    /// <summary>How many ticks a unit's recording has left to play. 0 if none is playing.</summary>
    public int FindTimeLeft(DatumHandle unit)
    {
        int entry = Find(unit);
        return entry < 0 || Entries[entry].IsHolding != 0 ? 0 : _world.Level.Scenario.Recordings[Entries[entry].Recording].Length - Entries[entry].Tick;
    }

    private int Find(DatumHandle unit)
    {
        if (unit.IsNone)
        {
            return -1;
        }

        Span<PlaybackData> entries = Entries;
        for (int i = 0; i < entries.Length; i++)
        {
            if (entries[i].Unit == unit)
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>
    /// Starts playing a recording on a biped or a vehicle, from wherever it is, taking
    /// the place of any it was playing. Returns false, changing nothing, if it is
    /// neither, is dead or wrecked, the recording cannot be played, or as many are
    /// playing as can be.
    /// </summary>
    internal bool Play(DatumHandle unit, int recording, PlaybackEnd end)
    {
        ScenarioTag scenario = _world.Level.Scenario;
        if ((uint)recording >= (uint)scenario.Recordings.Count || !_world.Objects.Exists(unit)
            || scenario.Recordings[recording].ControlVersion != RecordingStream.ControlVersion
            || RecordingStream.Count(scenario.FindRecordingData(recording)) != scenario.Recordings[recording].Length)
        {
            return false;
        }

        ObjectType type = _world.Objects.Get(unit).Type;
        bool canPlay = type == ObjectType.Biped ? _world.Bipeds.IsAlive(unit) : type == ObjectType.Vehicle && !_world.Vehicles.IsWreck(unit);
        int entry = Find(unit);
        if (entry < 0)
        {
            entry = Find(DatumHandle.None, isFree: true);
        }

        if (!canPlay || entry < 0)
        {
            return false;
        }

        if (type == ObjectType.Biped)
        {
            // Whatever it was walking to, it is not going there now.
            _world.Navigation.Halt(unit);
        }

        Entries[entry] = new PlaybackData { Unit = unit, Recording = recording, End = (int)end };
        return true;
    }

    private int Find(DatumHandle unit, bool isFree)
    {
        Span<PlaybackData> entries = Entries;
        for (int i = 0; i < entries.Length; i++)
        {
            if (isFree ? entries[i].Unit.IsNone : entries[i].Unit == unit)
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>Stops whatever recording is playing on a unit, or holding it, and lets its controls go. Returns false if there was none.</summary>
    internal bool Kill(DatumHandle unit)
    {
        int entry = Find(unit);
        if (entry < 0)
        {
            return false;
        }

        Release(ref Entries[entry]);
        return true;
    }

    /// <summary>
    /// What a recording has at the controls of a vehicle this tick, in the shape a
    /// vehicle takes its driver's controls in. False if none is playing on it.
    /// </summary>
    internal bool TryFindControls(DatumHandle vehicle, out BipedData controls)
    {
        controls = default;
        int entry = Find(vehicle);
        if (entry < 0)
        {
            return false;
        }

        ref readonly PlaybackData playback = ref Entries[entry];
        PlayerInput input = playback.Input;
        controls.Move = input.Move;
        controls.MoveUp = input.Up;
        controls.Yaw = input.YawRadians;
        controls.Pitch = input.PitchRadians;
        controls.Buttons = input.Buttons;
        controls.LastButtons = (PlayerButtons)playback.LastButtons;
        return true;
    }

    /// <summary>
    /// Reads the next tick of every recording that is playing and hands it to its unit.
    /// This comes after players and actors have had their say and before anything moves,
    /// so a recording has the last word on what a unit does.
    /// </summary>
    internal void Update()
    {
        Span<PlaybackData> entries = Entries;
        for (int i = 0; i < entries.Length; i++)
        {
            ref PlaybackData playback = ref entries[i];
            if (playback.Unit.IsNone)
            {
                continue;
            }

            // A unit that is gone, dead or wrecked has nothing left to work.
            if (!_world.Objects.Exists(playback.Unit))
            {
                playback = default;
                continue;
            }

            bool isBiped = _world.Objects.Get(playback.Unit).Type == ObjectType.Biped;
            if (isBiped ? !_world.Bipeds.IsAlive(playback.Unit) : _world.Vehicles.IsWreck(playback.Unit))
            {
                Release(ref playback);
                continue;
            }

            if (playback.IsHolding != 0)
            {
                continue;
            }

            PlayerInput input = playback.Input;
            playback.LastButtons = playback.Buttons;
            if (!RecordingStream.Read(_world.Level.Scenario.FindRecordingData(playback.Recording), ref playback.Offset, ref playback.Wait, ref input))
            {
                Finish(ref playback, isBiped);
                continue;
            }

            (playback.MoveRight, playback.MoveForward, playback.MoveUp) = (input.MoveRight, input.MoveForward, input.MoveUp);
            (playback.Yaw, playback.Pitch, playback.Buttons) = (input.Yaw, input.Pitch, (int)input.Buttons);
            playback.Tick++;
            if (isBiped)
            {
                ref BipedData biped = ref _world.State.Bipeds.Get(_world.Objects.Get(playback.Unit).Details);
                (biped.Yaw, biped.Pitch) = (input.YawRadians, input.PitchRadians);
                (biped.Move, biped.MoveUp, biped.Buttons) = (input.Move, input.Up, input.Buttons);
            }
        }
    }

    private void Finish(ref PlaybackData playback, bool isBiped)
    {
        DatumHandle unit = playback.Unit;
        switch ((PlaybackEnd)playback.End)
        {
            case PlaybackEnd.Delete:
                // Its riders are put down first, as when any vehicle goes. The object system does the removing (Law 5).
                playback = default;
                _world.Objects.Destroy(unit);
                break;
            case PlaybackEnd.Hover when !isBiped && _world.Vehicles.SetHovering(unit, true):
                // Held by controls that ask for nothing, facing the way it ended.
                (playback.MoveRight, playback.MoveForward, playback.MoveUp, playback.Buttons, playback.LastButtons) = (0, 0, 0, 0, 0);
                playback.IsHolding = 1;
                break;
            default:
                Release(ref playback);
                break;
        }
    }

    /// <summary>Frees an entry, and lets go of the controls of a biped it was working.</summary>
    private void Release(ref PlaybackData playback)
    {
        DatumHandle unit = playback.Unit;
        playback = default;
        if (_world.Objects.Exists(unit) && _world.Objects.Get(unit).Type == ObjectType.Biped)
        {
            ref BipedData biped = ref _world.State.Bipeds.Get(_world.Objects.Get(unit).Details);
            (biped.Move, biped.MoveUp, biped.Buttons) = (Vector2.Zero, 0, PlayerButtons.None);
        }
    }

    /// <summary>Puts a unit where a recording began, facing as it did then, and at rest.</summary>
    internal bool Place(DatumHandle unit, int recording)
    {
        ScenarioTag scenario = _world.Level.Scenario;
        if ((uint)recording >= (uint)scenario.Recordings.Count || !_world.Objects.Exists(unit)
            || _world.Objects.Get(unit).Type is not (ObjectType.Biped or ObjectType.Vehicle))
        {
            return false;
        }

        Recording start = scenario.Recordings[recording];
        _world.Objects.SetTransform(unit, start.StartPosition, Angles.ToQuaternion(start.StartRotation));
        return true;
    }
}

/// <summary>The script functions for recordings. The first five are Halo: Combat Evolved's, under its names.</summary>
internal static class RecordingVerbs
{
    public static ImmutableArray<ScriptVerb> All { get; } =
    [
        new("recording_play", ScriptType.Boolean, [ScriptType.Object, ScriptType.Recording],
            "Plays a recording on a biped or a vehicle, from wherever it is. False if it could not be played.",
            (context, arguments) => Play(context, arguments, PlaybackEnd.Stop)),
        new("recording_play_and_delete", ScriptType.Boolean, [ScriptType.Object, ScriptType.Recording],
            "Plays a recording on a biped or a vehicle, and removes it from the level when the recording ends.",
            (context, arguments) => Play(context, arguments, PlaybackEnd.Delete)),
        new("recording_play_and_hover", ScriptType.Boolean, [ScriptType.Object, ScriptType.Recording],
            "Plays a recording on a vehicle that flies, and leaves it hanging where it ends, until recording_kill or another recording.",
            (context, arguments) => Play(context, arguments, PlaybackEnd.Hover)),
        new("recording_kill", ScriptType.Void, [ScriptType.Object],
            "Stops whatever recording is playing on a biped or a vehicle, or holding it where it ended.",
            (context, arguments) =>
            {
                context.World.Recordings.Kill(context.GetObject(arguments[0]));
                return ScriptValue.Void;
            }),
        new("recording_time", ScriptType.Short, [ScriptType.Object],
            "How many ticks the recording playing on a biped or a vehicle has left. 0 if none is.",
            (context, arguments) => new ScriptValue(context.World.Recordings.FindTimeLeft(context.GetObject(arguments[0])), ScriptType.Short)),
        new("recording_place", ScriptType.Void, [ScriptType.Object, ScriptType.Recording],
            "Puts a biped or a vehicle where a recording began, facing as it did then. Halo has no such function: its scripts move the unit to a flag first.",
            (context, arguments) =>
            {
                if (!context.World.Recordings.Place(context.GetObject(arguments[0]), arguments[1].Bits))
                {
                    context.Output.Print("recording_place was ignored, because that is not a biped or a vehicle in the level.");
                }

                return ScriptValue.Void;
            }),
    ];

    private static ScriptValue Play(ScriptContext context, ReadOnlySpan<ScriptValue> arguments, PlaybackEnd end) =>
        ScriptValue.FromBoolean(context.World.Recordings.Play(context.GetObject(arguments[0]), arguments[1].Bits, end));
}
