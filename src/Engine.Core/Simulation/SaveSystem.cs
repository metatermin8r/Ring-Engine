using Engine.Core.Actors;
using Engine.Core.Objects;

namespace Engine.Core.Simulation;

/// <summary>What kind of save has been asked for. The three are Halo's.</summary>
internal enum SaveKind
{
    None,
    /// <summary>Save at the end of this tick, whatever is going on.</summary>
    Now,
    /// <summary>Save as soon as it is safe, and give up after a few seconds.</summary>
    Soon,
    /// <summary>Save as soon as it is safe, however long that takes.</summary>
    WhenSafe,
}

/// <summary>
/// A save or a revert that has been asked for and not done yet. This is ordinary
/// state: going back to a checkpoint takes it back like everything else.
/// </summary>
internal struct SaveRequest
{
    public SaveKind Kind;

    /// <summary>When a <see cref="SaveKind.Soon"/> request is dropped.</summary>
    public int GiveUpTick;

    /// <summary>1 to go back to the last checkpoint at the end of this tick.</summary>
    public int IsRevertWanted;

    /// <summary>1 to start the level again from the beginning at the end of this tick.</summary>
    public int IsResetWanted;
}

/// <summary>
/// What is known about the checkpoints themselves. It is in the state block, so
/// snapshots save it and checksums cover it, but going back to a checkpoint
/// leaves it as it is. Otherwise a revert would forget that it had happened.
/// </summary>
internal struct SaveData
{
    public int HasLatest;
    public int HasPrevious;

    /// <summary>Which of the two slots the latest checkpoint is in. The other holds the one before.</summary>
    public int Latest;

    /// <summary>The tick each one goes back to.</summary>
    public int LatestTick;
    public int PreviousTick;

    /// <summary>How many times in a row the latest checkpoint has been gone back to soon after it.</summary>
    public int QuickReverts;

    /// <summary>How many times the level has gone back to a checkpoint.</summary>
    public int Reverts;

    /// <summary>1 during the first tick after going back.</summary>
    public int HasReverted;

    /// <summary>Ticks run since the level started. Unlike the tick, it never goes back.</summary>
    public int Played;

    public int IsWon;
}

/// <summary>
/// Checkpoints: saving the level when a script asks and it is safe, and going
/// back when the player dies. A checkpoint is a copy of the whole state block, so
/// it cannot be inside it. The two copies are kept here beside it, and a snapshot
/// of the world includes them.
/// </summary>
public sealed class SaveSystem
{
    /// <summary>How long a save that waits for safety waits before it gives up. Halo's wait is this long.</summary>
    private const float SecondsToGiveUp = 8;

    /// <summary>How long after the player was last hurt, or last seen or heard by an enemy, it is still not safe.</summary>
    private const float SecondsOfDanger = 3;

    /// <summary>Going back within this long of a checkpoint counts as going back quickly.</summary>
    private const float SecondsForQuick = 15;

    /// <summary>This many quick ones in a row, and the checkpoint is taken to be a trap. Halo 3 goes back further on about the fifth.</summary>
    private const int QuickRevertsToGoBack = 5;

    private readonly World _world;
    private readonly byte[][] _slots;

    internal SaveSystem(World world)
    {
        _world = world;
        _slots = [new byte[world.State.SizeInBytes], new byte[world.State.SizeInBytes]];
    }

    /// <summary>True if there is a checkpoint to go back to.</summary>
    public bool HasCheckpoint => Data.HasLatest != 0;

    /// <summary>The tick the latest checkpoint goes back to. Only means something if there is one.</summary>
    public int CheckpointTick => Data.LatestTick;

    /// <summary>True while a save has been asked for and not yet made or given up.</summary>
    public bool IsSaving => Request.Kind != SaveKind.None;

    /// <summary>True during the first tick after going back to a checkpoint.</summary>
    public bool HasReverted => Data.HasReverted != 0;

    /// <summary>How many times the level has gone back to a checkpoint. It only goes up.</summary>
    public int Reverts => Data.Reverts;

    /// <summary>Ticks run since the level started. Unlike the tick, going back to a checkpoint does not take it back.</summary>
    public int Played => Data.Played;

    public bool IsWon => Data.IsWon != 0;

    /// <summary>Size of both checkpoints together, as written by <see cref="Write"/>.</summary>
    internal int SizeInBytes => _slots[0].Length + _slots[1].Length;

    private ref SaveData Data => ref _world.State.Saves;

    private ref SaveRequest Request => ref _world.State.SaveRequest;

    /// <summary>
    /// True if now is a fair moment to save: the player is alive and standing on
    /// something, has not been hurt lately, and no enemy has seen or heard them
    /// lately. A level without a player is always safe.
    /// </summary>
    public bool IsSafe()
    {
        if (_world.State.Player.Biped.IsNone)
        {
            return true;
        }

        DatumHandle player = _world.Player.Biped;
        if (player.IsNone)
        {
            return false;
        }

        int tick = _world.Tick;
        int danger = EngineInfo.ToTicks(SecondsOfDanger);
        BipedData body = _world.Bipeds.Get(player);
        bool flies = _world.Objects.GetDefinition(player) is Tags.BipedTag { Flies: true };
        if ((body.IsOnGround == 0 && !flies) || (body.LastHurt > 0 && tick - body.LastHurt < danger))
        {
            return false;
        }

        foreach (DatumHandle details in _world.State.Bipeds)
        {
            ref readonly ActorData actor = ref _world.State.Actors.Items[details.Index];
            if (!actor.IsActive || actor.IsBraindead != 0
                || !_world.Actors.Allegiances.AreEnemies(_world.State.Bipeds.Get(details).Team, body.Team))
            {
                continue;
            }

            foreach (ref readonly Prop prop in (ReadOnlySpan<Prop>)actor.Props)
            {
                if (prop.Unit == player && prop.Knowledge != Knowledge.Glimpsed
                    && (prop.IsVisible != 0 || tick - prop.LastSensed < danger))
                {
                    return false;
                }
            }
        }

        return true;
    }

    /// <summary>Asks for a save. One that is already waiting is replaced.</summary>
    internal void Ask(SaveKind kind) => Request = Request with
    {
        Kind = kind,
        GiveUpTick = _world.Tick + EngineInfo.ToTicks(SecondsToGiveUp),
    };

    internal void Cancel() => Request.Kind = SaveKind.None;

    /// <summary>Goes back to the last checkpoint once this tick is over.</summary>
    /// <returns>False if there is none to go back to.</returns>
    internal bool AskToRevert()
    {
        Request.IsRevertWanted = HasCheckpoint ? 1 : 0;
        return HasCheckpoint;
    }

    /// <summary>Asks for the level to start again from the beginning, with the seed it had, once this tick is over.</summary>
    internal void AskToReset() => Request.IsResetWanted = 1;

    internal void Win()
    {
        if (Data.IsWon == 0)
        {
            Data.IsWon = 1;
            _world.Output.Print("The level is won.");
        }
    }

    /// <summary>
    /// Runs once a tick is over, which is the only time the state is whole. Goes
    /// back if that was asked for; otherwise saves if that was, and it is time.
    /// </summary>
    internal void Update()
    {
        if (Request.IsResetWanted != 0)
        {
            // Everything goes, this request with it. Halo's map_reset keeps the seed, and so does this.
            _world.Output.Print("The level starts again.");
            _world.Reset(_world.State.Seed);
            return;
        }

        Data.Played++;
        Data.HasReverted = 0;
        if (Request.IsRevertWanted != 0)
        {
            Request.IsRevertWanted = 0;
            if (Revert())
            {
                return;
            }
        }

        // A dead player is never saved, since going back to that would only kill them again.
        bool isDead = !_world.State.Player.Biped.IsNone && _world.Player.Biped.IsNone;
        switch (Request.Kind)
        {
            case SaveKind.None:
                break;
            case SaveKind.Now when isDead:
                Request.Kind = SaveKind.None;
                break;
            case SaveKind.Now:
                Save();
                break;
            case SaveKind.Soon or SaveKind.WhenSafe when IsSafe():
                Save();
                break;
            case SaveKind.Soon when _world.Tick >= Request.GiveUpTick:
                Request.Kind = SaveKind.None;
                break;
        }
    }

    /// <summary>Drops both checkpoints. They were of a level that has since been edited, so they no longer fit it.</summary>
    internal void Forget()
    {
        Data.HasLatest = 0;
        Data.HasPrevious = 0;
        Data.QuickReverts = 0;
    }

    internal void Write(Span<byte> destination)
    {
        _slots[0].CopyTo(destination);
        _slots[1].CopyTo(destination[_slots[0].Length..]);
    }

    internal void Read(ReadOnlySpan<byte> source)
    {
        source[.._slots[0].Length].CopyTo(_slots[0]);
        source[_slots[0].Length..].CopyTo(_slots[1]);
    }

    private void Save()
    {
        // The copy must not hold the request, or going back to it would save all over again.
        Request = default;
        ref SaveData data = ref Data;
        if (data.HasLatest != 0)
        {
            // The older of the two is written over, and the latest becomes the one before.
            data.Latest ^= 1;
            data.HasPrevious = 1;
            data.PreviousTick = data.LatestTick;
        }

        data.HasLatest = 1;
        data.LatestTick = _world.Tick;
        data.QuickReverts = 0;
        _world.State.Serialize(_slots[data.Latest]);
        _world.Output.Print("Checkpoint saved.");
    }

    private bool Revert()
    {
        SaveData keep = Data;
        if (keep.HasLatest == 0)
        {
            return false;
        }

        bool isQuick = _world.Tick - keep.LatestTick < EngineInfo.ToTicks(SecondsForQuick);
        keep.QuickReverts = isQuick ? keep.QuickReverts + 1 : 0;
        bool goesFurther = keep.QuickReverts >= QuickRevertsToGoBack && keep.HasPrevious != 0;
        if (goesFurther)
        {
            // The latest one is a trap, so it is dropped and the one before takes its place.
            keep.Latest ^= 1;
            keep.LatestTick = keep.PreviousTick;
            keep.HasPrevious = 0;
            keep.QuickReverts = 0;
        }

        if (!_world.State.TryDeserialize(_slots[keep.Latest], _world.Level.Fingerprint))
        {
            // Nothing has been changed. This only happens to a copy that was damaged outside the game.
            Forget();
            return false;
        }

        keep.Reverts++;
        keep.HasReverted = 1;
        Data = keep;
        _world.Output.Print(goesFurther ? "Back to the checkpoint before the last one." : "Back to the last checkpoint.");
        return true;
    }
}
