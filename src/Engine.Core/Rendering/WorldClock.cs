using System.Numerics;
using Engine.Core.Audio;
using Engine.Core.Objects;
using Engine.Core.Simulation;

namespace Engine.Core.Rendering;

/// <summary>
/// Runs a world at its fixed rate however fast the screen updates, and works out
/// where things should appear between ticks. The simulation never sees real time;
/// this only decides how many ticks to run (Law 3).
/// </summary>
public sealed class WorldClock(World world)
{
    private const float SecondsPerTick = EngineInfo.SecondsPerTick;

    /// <summary>After a long pause, such as dragging the window, carry on from here and not race to catch up.</summary>
    private const int MostTicksAtOnce = 6;

    /// <summary>How long a frame may spend running ticks while a cutscene is skipped, so the window still answers.</summary>
    private const double SecondsOfSkippingAtOnce = 0.012;

    /// <summary>A cutscene that has not ended after this many skipped ticks is left to play. Ten minutes.</summary>
    private const int MostTicksToSkip = 10 * 60 * EngineInfo.TicksPerSecond;

    private readonly Snapshot[] _before = new Snapshot[GameState.MaxObjects];
    private readonly System.Diagnostics.Stopwatch _skipTimer = new();
    private float _waiting;
    private int _skipped;

    public World World { get; } = world;

    /// <summary>Where the level is heard from. A front-end gives it something to play sound with.</summary>
    public SoundListener Listener { get; } = new();

    /// <summary>Hears what is said in each tick, to play it and to show it as text.</summary>
    public SpeechPlayer Speech { get; } = new();

    /// <summary>How far it is from the last tick to the next, from 0 to 1.</summary>
    public float Blend => _waiting / SecondsPerTick;

    /// <summary>True while a cutscene is being skipped. Nothing should be drawn of the level until it is over.</summary>
    public bool IsSkipping { get; private set; }

    /// <summary>How long ago a skip ended, in seconds of real time, for fading the picture back in.</summary>
    public float SecondsSinceSkip { get; private set; } = float.PositiveInfinity;

    /// <summary>
    /// Skips the cutscene that is playing, if one is. The level runs on without
    /// being drawn or heard until the cutscene ends, so everything is left
    /// exactly as if it had been watched. This only decides how fast ticks run,
    /// which the simulation never sees (Law 3).
    /// </summary>
    public void Skip()
    {
        if (World.Cinematics.IsInProgress && !IsSkipping)
        {
            (IsSkipping, _skipped) = (true, 0);
        }
    }

    /// <summary>Runs as many ticks as the elapsed time calls for.</summary>
    /// <param name="readInput">Called once for each tick, for what the player is doing. Null if nobody is at the controls.</param>
    public void Advance(float seconds, Func<PlayerInput>? readInput = null)
    {
        if (IsSkipping)
        {
            RunSkip(readInput);
            return;
        }

        SecondsSinceSkip += seconds;
        _waiting += seconds;
        for (int i = 0; _waiting >= SecondsPerTick; i++)
        {
            if (i == MostTicksAtOnce)
            {
                _waiting = 0;
                return;
            }

            Remember();
            int reverts = World.Saves.Reverts;
            int tick = World.Tick;
            World.Update(readInput?.Invoke());
            if (World.Saves.Reverts != reverts || World.Tick <= tick)
            {
                // Everything is back where it was at the checkpoint, or at the start, and must not be seen sliding there.
                Jump();
            }

            Listener.HearEffects(World);
            Listener.HearScriptSounds(World);
            Listener.HearLoopingSounds(World);
            Listener.HearVehicles(World);
            Listener.HearWarnings(World);
            Listener.HearConversations(World);
            Speech.Collect(World, Listener);
            _waiting -= SecondsPerTick;
        }
    }

    private void RunSkip(Func<PlayerInput>? readInput)
    {
        _skipTimer.Restart();
        while (World.Cinematics.IsInProgress && _skipped < MostTicksToSkip)
        {
            World.Update(readInput?.Invoke());
            _skipped++;
            if (_skipTimer.Elapsed.TotalSeconds >= SecondsOfSkippingAtOnce)
            {
                return;
            }
        }

        // What starts in the tick that ends the cutscene is heard, such as a line said as soon as it is over.
        Listener.HearEffects(World);
        Listener.HearScriptSounds(World);
        Listener.HearLoopingSounds(World);
        Listener.HearVehicles(World);
        Listener.HearWarnings(World);
        Listener.HearConversations(World);
        Speech.Collect(World, Listener);
        (IsSkipping, SecondsSinceSkip, _waiting) = (false, 0, 0);
        Jump();
    }

    /// <summary>Call after a reset, restore or edit, so nothing slides from its old place to its new one.</summary>
    public void Jump() => Array.Clear(_before);

    /// <summary>Where to draw an object: between its last two positions. New objects appear where they are.</summary>
    public (Vector3 Position, Quaternion Rotation) GetTransform(DatumHandle handle)
    {
        ObjectData now = World.Objects.Get(handle);
        Snapshot before = _before[handle.Index];
        return before.Handle == handle
            ? (Vector3.Lerp(before.Position, now.Position, Blend), Quaternion.Slerp(before.Rotation, now.Rotation, Blend))
            : (now.Position, now.Rotation);
    }

    private void Remember()
    {
        foreach (DatumHandle handle in World.Objects)
        {
            ObjectData data = World.Objects.Get(handle);
            _before[handle.Index] = new Snapshot(handle, data.Position, data.Rotation);
        }
    }

    private readonly record struct Snapshot(DatumHandle Handle, Vector3 Position, Quaternion Rotation);
}
