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

    /// <summary>How long after taking someone over before walking into another does it again, so a crowd is not run through in a blink.</summary>
    private const float SecondsBetweenBumps = 0.5f;

    /// <summary>How far apart two bipeds can be and still count as touching, on top of how wide they are.</summary>
    private const float BumpReach = 0.15f;

    private readonly World _world;

    internal PlayerSystem(World world) => _world = world;

    /// <summary>The biped the player controls, or none if there is no player or they are dead.</summary>
    public DatumHandle Biped => _world.Bipeds.IsAlive(Data.Biped) ? Data.Biped : DatumHandle.None;

    /// <summary>
    /// True while walking into another biped takes it over, as Halo's
    /// <c>cheat_bump_possession</c> does. It is for trying a level out, and for
    /// getting into whoever is to be recorded.
    /// </summary>
    public bool IsBumpPossessionOn => Data.BumpPossession != 0;

    private ref PlayerData Data => ref _world.State.Player;

    /// <summary>How far big hits have jolted the player's aim in all, in radians. The view adds this to where the controls point.</summary>
    public (float Yaw, float Pitch) AimKick => (Data.KickYaw, Data.KickPitch);

    private const float HighestLook = MathF.PI / 2 - 0.01f;

    /// <summary>
    /// Jolts the player's aim, as a big hit does in Halo: mostly upwards, and a little
    /// to one side. It is for good, so it changes where their next shot goes, which is
    /// why it happens here and not in the view.
    /// </summary>
    /// <param name="angle">The most it moves by, in radians.</param>
    internal void Kick(float angle)
    {
        Data.KickPitch += angle * (0.5f + 0.5f * _world.State.Random.NextUnit());
        Data.KickYaw += angle * (_world.State.Random.NextUnit() - 0.5f);
    }

    /// <summary>Turns taking over whoever the player walks into on or off.</summary>
    public void SetBumpPossession(bool isOn) => Data.BumpPossession = isOn ? 1 : 0;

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
            biped.Yaw = now.YawRadians + Data.KickYaw;
            biped.Pitch = Math.Clamp(now.PitchRadians + Data.KickPitch, -HighestLook, HighestLook);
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
        if (Data.BumpPossession != 0 && _world.Tick >= Data.BumpAgain && now.Move != Vector2.Zero && !biped.IsSeated
            && FindBumped(Biped, biped.Yaw, now.Move) is { IsNone: false } bumped)
        {
            Possess(bumped);
            Data.BumpAgain = _world.Tick + EngineInfo.ToTicks(SecondsBetweenBumps);
        }
    }

    /// <summary>
    /// Who the player is walking into: the nearest living biped on foot that theirs
    /// touches, and that lies the way they are pushing. Standing beside someone, or
    /// backing away from them, takes nobody over.
    /// </summary>
    private DatumHandle FindBumped(DatumHandle player, float yaw, Vector2 move)
    {
        Vector3 from = _world.Objects.Get(player).Position;
        var size = (BipedTag)_world.Objects.GetDefinition(player);
        Vector3 pushing = Vector3.Transform(new Vector3(move.X, 0, -move.Y), Quaternion.CreateFromYawPitchRoll(yaw, 0, 0));
        pushing = Vector3.Normalize(pushing);
        DatumHandle nearest = DatumHandle.None;
        float nearestDistance = float.MaxValue;
        foreach (DatumHandle details in _world.State.Bipeds)
        {
            BipedData other = _world.State.Bipeds.Get(details);
            if (other.Object == player || other.IsDead || other.IsSeated)
            {
                continue;
            }

            var otherSize = (BipedTag)_world.Objects.GetDefinition(other.Object);
            Vector3 away = _world.Objects.Get(other.Object).Position - from;
            float apart = new Vector2(away.X, away.Z).Length();
            if (apart > size.Radius + otherSize.Radius + BumpReach || apart >= nearestDistance
                || away.Y > size.Height || away.Y < -otherSize.Height)
            {
                continue;
            }

            // Within half a right angle or so of the way they are pushing.
            if (apart > 0 && (away.X * pushing.X + away.Z * pushing.Z) / apart < 0.5f)
            {
                continue;
            }

            (nearest, nearestDistance) = (other.Object, apart);
        }

        return nearest;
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
