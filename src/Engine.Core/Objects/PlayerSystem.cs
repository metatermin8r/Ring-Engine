using System.Numerics;
using Engine.Core.Simulation;
using Engine.Core.Tags;

namespace Engine.Core.Objects;

/// <summary>
/// Passes the player's input to the biped they control. When it dies the level goes
/// back to its last checkpoint, or if it has none, the player comes back at a start.
/// </summary>
public sealed class PlayerSystem
{
    private const float SecondsToReturn = 3;

    private readonly World _world;

    internal PlayerSystem(World world) => _world = world;

    /// <summary>The biped the player controls, or none if there is no player or they are dead.</summary>
    public DatumHandle Biped => _world.Bipeds.IsAlive(Data.Biped) ? Data.Biped : DatumHandle.None;

    private ref PlayerData Data => ref _world.State.Player;

    /// <summary>Puts the player in control of a different biped. The old one is left standing.</summary>
    public void Possess(DatumHandle biped)
    {
        if (_world.Objects.Get(biped).Type != ObjectType.Biped)
        {
            throw new ArgumentException("Only a biped can be possessed.", nameof(biped));
        }

        Release(Biped);
        Data.Biped = biped;
        Data.Return = 0;
    }

    /// <summary>Creates the player's biped at one of the level's starts, if it has any.</summary>
    /// <returns>The new biped, or none.</returns>
    internal DatumHandle Start()
    {
        Level level = _world.Level;
        if (level.Scenario.Player.Slot is not TagSlot slot || level.PlayerStarts.IsEmpty)
        {
            return DatumHandle.None;
        }

        // With only one start there is nothing to choose, so leave the random numbers alone.
        int index = level.PlayerStarts.Length == 1 ? 0 : (int)_world.State.Random.Below((uint)level.PlayerStarts.Length);
        (Vector3 position, Quaternion rotation) = level.PlayerStarts[index];
        Data.Biped = _world.Objects.Create(level.FindDefinition(slot), position, rotation);
        if (!Data.Biped.IsNone)
        {
            _world.State.Bipeds.Get(_world.Objects.Get(Data.Biped).Details).Team = Team.Player;
        }

        return Data.Biped;
    }

    /// <param name="input">What the player is doing, or null if nobody is at the controls.</param>
    internal void Update(PlayerInput? input)
    {
        if (Biped.IsNone)
        {
            WaitToReturn();
            return;
        }

        if (input is not PlayerInput now)
        {
            Release(Biped);
            return;
        }

        ref BipedData biped = ref _world.State.Bipeds.Get(_world.Objects.Get(Biped).Details);
        CinematicSystem cinematics = _world.Cinematics;
        if (cinematics.IsLookOn)
        {
            biped.Yaw = now.YawRadians;
            biped.Pitch = now.PitchRadians;
        }

        if (!cinematics.IsInputOn)
        {
            // As in Halo, they can still look around, and nothing else. Whatever else moves the biped is left to.
            biped.Move = Vector2.Zero;
            biped.MoveUp = 0;
            biped.Buttons = PlayerButtons.None;
            return;
        }

        // Whoever is at the controls has the last word on where it goes.
        _world.Navigation.Halt(Biped);
        biped.Move = now.Move;
        biped.MoveUp = now.Up;
        biped.Buttons = now.Buttons;
    }

    private void WaitToReturn()
    {
        // Levels without a player never had a biped to lose.
        if (Data.Biped.IsNone)
        {
            return;
        }

        if (Data.Return == 0)
        {
            Data.Return = _world.Tick + EngineInfo.ToTicks(SecondsToReturn);
        }
        else if (_world.Tick >= Data.Return)
        {
            // Going back happens once this tick is over. If it then turns out it cannot, the wait starts again.
            Data.Return = 0;
            if (!_world.Saves.AskToRevert())
            {
                Start();
            }
        }
    }

    /// <summary>Lets go of the controls, so the biped stops instead of carrying on walking.</summary>
    private void Release(DatumHandle handle)
    {
        if (!handle.IsNone)
        {
            ref BipedData biped = ref _world.State.Bipeds.Get(_world.Objects.Get(handle).Details);
            biped.Move = Vector2.Zero;
            biped.Buttons = PlayerButtons.None;
        }
    }
}
