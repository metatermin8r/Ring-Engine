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

    private const float HighestLook = 85.5f * (MathF.PI / 180);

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

    /// <summary>
    /// Turns the player's view by something other than the controls, for good: what they stand on turning
    /// under them. It is kept with the jolts, which the view already adds to where the controls point.
    /// Nothing happens for anyone but the player's own biped.
    /// </summary>
    /// <param name="yaw">How far to turn it, in radians.</param>
    internal void TurnView(DatumHandle biped, float yaw)
    {
        if (biped == Data.Biped && !biped.IsNone)
        {
            Data.KickYaw = MathF.IEEERemainder(Data.KickYaw + yaw, MathF.Tau);
        }
    }

    /// <summary>
    /// Points the player's view the way their biped has just been turned by a script, and keeps it there. The
    /// controls go on from that: where a mouse points is the player's own business, so the difference is kept
    /// here, with the jolts.
    /// </summary>
    internal void FaceView(DatumHandle biped)
    {
        if (biped == Data.Biped && _world.Objects.Exists(biped))
        {
            BipedData turned = _world.Bipeds.Get(biped);
            Data.KickYaw = MathF.IEEERemainder(turned.Yaw - Data.LookYaw, MathF.Tau);
            Data.KickPitch = turned.Pitch - Data.LookPitch;
        }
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
        FollowLook();
    }

    /// <summary>Starts the controls' idea of where the view points from where the biped is looking, as when it is new to the player.</summary>
    private void FollowLook()
    {
        if (_world.Objects.Exists(Data.Biped))
        {
            BipedData biped = _world.Bipeds.Get(Data.Biped);
            (Data.LookYaw, Data.LookPitch, Data.LookPegged, Data.LookPeggedPitch) = (biped.Yaw - Data.KickYaw, biped.Pitch - Data.KickPitch, 0, 0);
        }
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
            FollowLook();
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
        var body = (BipedTag)_world.Objects.GetDefinition(Biped);
        Data.Device = (int)now.Device;
        if (!cinematics.IsLookOn)
        {
            // A script has the view. The controls take it up again from wherever that leaves it.
            FollowLook();
        }
        else if (now.Device == PlayerDevice.Controller)
        {
            TurnByStick(biped, body, now);
            biped.Yaw = Data.LookYaw + Data.KickYaw;
            biped.Pitch = Math.Clamp(Data.LookPitch + Data.KickPitch, -HighestLook, HighestLook);
        }
        else
        {
            (Data.LookYaw, Data.LookPitch, Data.LookPegged, Data.LookPeggedPitch) = (now.YawRadians, now.PitchRadians, 0, 0);
            biped.Yaw = now.YawRadians + Data.KickYaw;
            biped.Pitch = Math.Clamp(now.PitchRadians + Data.KickPitch, -HighestLook, HighestLook);
        }

        ChooseAimTarget(biped, body);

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

    // ---- Looking with a controller, and help with aiming ----

    /// <summary>The fastest a target can cross the view and still be followed, in radians a second: to the side, and up or down.</summary>
    private const float FastestFollowedYaw = 180 * (MathF.PI / 180);
    private const float FastestFollowedPitch = 90 * (MathF.PI / 180);

    /// <summary>How many candidates are tried for a clear line to them before giving up on helping at all.</summary>
    private const int AimTries = 4;

    /// <summary>The enemy the player's aim is being helped towards, or none.</summary>
    public DatumHandle AimTarget => _world.Bipeds.IsAlive(Data.AimTarget) ? Data.AimTarget : DatumHandle.None;

    /// <summary>True while the player's aim is on an enemy closely enough for shots to bend at full strength: Halo's red crosshair.</summary>
    public bool IsAimFull => !AimTarget.IsNone && Data.AutoaimStrength >= 1;

    /// <summary>
    /// Who a homing shot that the player fires now would follow: whoever their aim is
    /// on, if it is near enough for shots to be bent towards them at all, as in Halo.
    /// It is the same for a mouse and a controller. Aiming at nobody, the shot flies straight.
    /// </summary>
    internal DatumHandle FindHomingTarget(DatumHandle shooter) =>
        shooter == Data.Biped && Data.AutoaimStrength > 0 ? AimTarget : DatumHandle.None;

    /// <summary>What the last tick's input was made with.</summary>
    public PlayerDevice Device => (PlayerDevice)Data.Device;

    /// <summary>Where the controls have the view pointing, in radians, before any jolt. A view that follows a controller reads this.</summary>
    public (float Yaw, float Pitch) Look => (Data.LookYaw, Data.LookPitch);

    /// <summary>
    /// A tick made with a controller, as a mouse would have made it: looking where
    /// that tick left the view. Call it after the tick. A recording keeps this, since
    /// it is played back on whoever it is given to, and nothing helps them aim.
    /// </summary>
    public PlayerInput AsRecorded(PlayerInput input) =>
        input.Device == PlayerDevice.Controller ? input.AsMouse(Data.LookYaw, Data.LookPitch) : input;

    /// <summary>
    /// Turns the view by a controller's stick, at the rates in the globals: faster
    /// the further over it is, and faster still the longer it is held at full tilt, as
    /// in Halo. Then magnetism, which only a controller gets: near a target the stick
    /// turns the view less, and the view follows the target across by itself. The
    /// player's own sensitivity comes with the input and scales the stick's turning.
    /// </summary>
    private void TurnByStick(in BipedData biped, BipedTag body, PlayerInput now)
    {
        GlobalsTag globals = _world.Level.Globals;
        // How far a stick must be pushed to count at all is the player's own setting, taken out before the input is made.
        Vector2 stick = now.Look;

        // A timer runs while the stick is held over one way, and starts again the moment it is let back. Each way has
        // its own, with its own time and its own top speed, as in Halo 2. In Halo: Combat Evolved only turning to
        // either side speeds up.
        Data.LookPegged = MathF.Abs(stick.X) >= globals.LookPegThreshold ? Data.LookPegged + 1 : 0;
        Data.LookPeggedPitch = MathF.Abs(stick.Y) >= globals.LookPegThreshold ? Data.LookPeggedPitch + 1 : 0;
        float boost = FindBoost(Data.LookPegged, globals.LookAccelerationScale, globals.LookAccelerationTime);
        float boostPitch = FindBoost(Data.LookPeggedPitch, globals.LookPitchAccelerationScale, globals.LookPitchAccelerationTime);
        const float RadiansPerDegree = MathF.PI / 180;
        float seconds = EngineInfo.SecondsPerTick;

        // Each way goes through the look function by itself: most of the stick's travel is for fine aim. Stick right
        // turns the view right, which is a smaller yaw. Zoomed, it turns as much slower as things look nearer.
        // Stunned by a hit, it turns slower by the share the globals give, as the body does.
        Vector2 speed = now.LookSpeed * (1 - biped.TurnPenalty) / _world.Bipeds.FindMagnification(biped.Object);
        var turn = new Vector2(
            -globals.FindLook(stick.X) * globals.LookYawRate * speed.X * RadiansPerDegree * boost * seconds,
            globals.FindLook(stick.Y) * globals.LookPitchRate * speed.Y * RadiansPerDegree * boostPitch * seconds);
        float held = Data.MagnetismStrength;
        if (held > 0 && !AimTarget.IsNone && (stick != Vector2.Zero || now.Move != Vector2.Zero))
        {
            // How far the target moves across the view this tick, seen from the player's eyes as both move.
            Vector3 eye = _world.Bipeds.FindEye(biped, body);
            Vector3 to = FindAimPoint(AimTarget, eye, BipedSystem.AimRotation(biped)) - eye;
            Vector3 next = to + (_world.Bipeds.Get(AimTarget).Velocity - biped.Velocity) * seconds;
            float acrossYaw = MathF.IEEERemainder(MathF.Atan2(-next.X, -next.Z) - MathF.Atan2(-to.X, -to.Z), MathF.Tau);
            float acrossPitch = MathF.Atan2(next.Y, new Vector2(next.X, next.Z).Length()) - MathF.Atan2(to.Y, new Vector2(to.X, to.Z).Length());
            var follow = new Vector2(
                Math.Clamp(acrossYaw, -FastestFollowedYaw * seconds, FastestFollowedYaw * seconds),
                Math.Clamp(acrossPitch, -FastestFollowedPitch * seconds, FastestFollowedPitch * seconds));
            turn = follow * (held * globals.MagnetismAdhesion) + turn * (1 - held * globals.MagnetismFriction);
        }

        Data.LookYaw += turn.X;
        Data.LookPitch = Math.Clamp(Data.LookPitch + turn.Y, -HighestLook, HighestLook);
    }

    /// <summary>How many times as fast a stick turns the view when it has been held over for so many ticks: from 1, in a straight line, to the most.</summary>
    private static float FindBoost(int ticksHeld, float most, float seconds)
    {
        int ticksToFull = EngineInfo.ToTicks(seconds);
        return 1 + (most - 1) * (ticksToFull > 0 ? Math.Clamp((float)ticksHeld / ticksToFull, 0, 1) : 1);
    }

    /// <summary>
    /// 1 out to a share of a limit, falling in a straight line to 0 at the limit, and 0
    /// beyond. This is the falloff a community specification gives Halo's aim assist,
    /// with the share made a field, since where Halo's full strength ends is disputed.
    /// </summary>
    private static float FindStrength(float value, float limit, float share)
    {
        float full = limit * Math.Clamp(share, 0, 1);
        return limit <= 0 || value >= limit ? 0 : value <= full ? 1 : (limit - value) / (limit - full);
    }

    /// <summary>
    /// Where on an enemy a shot is helped towards: the point on the line up its middle
    /// that is nearest to where the player is aiming, moved towards the aim by its
    /// tag's autoaim width, or as far as the aim if that is nearer. Halo uses the line
    /// from the pelvis to the head. A biped here has no such bones, so it is the upper
    /// part of the body.
    /// </summary>
    private Vector3 FindAimPoint(DatumHandle target, Vector3 eye, Quaternion aim)
    {
        var tag = (BipedTag)_world.Objects.GetDefinition(target);
        Vector3 middle = _world.Objects.Get(target).Position;
        Vector3 forward = Vector3.Transform(-Vector3.UnitZ, aim);
        float half = tag.Size.Y / 2;
        Vector3 low = middle - new Vector3(0, half * 0.1f, 0);
        Vector3 high = middle + new Vector3(0, Math.Max(half - tag.Radius, half * 0.1f), 0);

        // The nearest point on that line to the line of aim: try a few places along it, which is plenty for a line so short.
        (Vector3 best, float nearest) = (low, float.MaxValue);
        for (int i = 0; i <= 8; i++)
        {
            Vector3 point = Vector3.Lerp(low, high, i / 8f);
            Vector3 toPoint = point - eye;
            Vector3 onAim = eye + forward * Math.Max(Vector3.Dot(toPoint, forward), 0);
            float off = Vector3.Distance(point, onAim);
            if (off < nearest)
            {
                (best, nearest) = (point, off);
            }
        }

        Vector3 nearestOnAim = eye + forward * Math.Max(Vector3.Dot(best - eye, forward), 0);
        Vector3 towardAim = nearestOnAim - best;
        return towardAim.LengthSquared() < 1e-8f ? best : best + Vector3.Normalize(towardAim) * Math.Min(tag.AutoaimWidth, nearest);
    }

    /// <summary>
    /// Chooses who the player's aim is helped towards this tick, by Halo: Combat
    /// Evolved's rules as a community specification gives them. Only a living enemy on
    /// foot or in a seat counts, and not one that is fully camouflaged or flagged to be
    /// ignored. Candidates are ranked by how strongly shots would bend to them, then how
    /// strongly the view would be held, then nearness, then how close to the aim, then
    /// their place among the bipeds, and the first with a clear line to it wins. This
    /// runs for a mouse too, which turns the crosshair red and bends nothing.
    /// </summary>
    private void ChooseAimTarget(in BipedData biped, BipedTag body)
    {
        (Data.AimTarget, Data.AutoaimStrength, Data.MagnetismStrength) = (DatumHandle.None, 0, 0);
        if (biped.IsSeated || biped.Weapon.IsNone || _world.Objects.GetDefinition(biped.Weapon) is not WeaponTag weapon
            || (weapon.AutoaimAngle <= 0 && weapon.MagnetismAngle <= 0) || (weapon.AimAssistsOnlyWhenZoomed && biped.Zoom == 0))
        {
            return;
        }

        // Zoomed, the angles are divided by how much nearer things look and the ranges multiplied by it, as in Halo.
        float zoom = weapon.FindMagnification(biped.Zoom);

        const float DegreesPerRadian = 180 / MathF.PI;
        Vector3 eye = _world.Bipeds.FindEye(biped, body);
        Quaternion aim = BipedSystem.AimRotation(biped);
        Vector3 forward = Vector3.Transform(-Vector3.UnitZ, aim);
        float reach = Math.Max(weapon.AutoaimRange, weapon.MagnetismRange) * zoom;
        Span<DatumHandle> tried = stackalloc DatumHandle[AimTries];
        for (int attempt = 0; attempt < AimTries; attempt++)
        {
            (DatumHandle best, float bestAuto, float bestMagnet, float bestDistance, float bestAngle, Vector3 bestPoint) =
                (DatumHandle.None, 0f, 0f, 0f, 0f, default(Vector3));
            foreach (DatumHandle details in _world.State.Bipeds)
            {
                ref readonly BipedData other = ref _world.State.Bipeds.Get(details);
                if (other.Object == biped.Object || other.IsDead || other.Camo >= 1 || tried[..attempt].Contains(other.Object)
                    || !_world.Actors.Allegiances.AreEnemies(biped.Team, other.Team)
                    || (((BipedTag)_world.Objects.GetDefinition(other.Object)).Flags & BipedFlags.IgnoredByAutoaiming) != 0
                    || Vector3.Distance(_world.Objects.Get(other.Object).Position, eye) > reach + 3)
                {
                    continue;
                }

                Vector3 point = FindAimPoint(other.Object, eye, aim);
                Vector3 to = point - eye;
                float distance = to.Length();
                if (distance < 0.01f)
                {
                    continue;
                }

                float angle = MathF.Acos(Math.Clamp(Vector3.Dot(to / distance, forward), -1, 1)) * DegreesPerRadian;
                float auto = FindStrength(distance, weapon.AutoaimRange * zoom, weapon.AimAssistFullStrength)
                    * FindStrength(angle, weapon.AutoaimAngle / zoom, weapon.AimAssistFullStrength);
                float magnet = FindStrength(distance, weapon.MagnetismRange * zoom, weapon.AimAssistFullStrength)
                    * FindStrength(angle, weapon.MagnetismAngle / zoom, weapon.AimAssistFullStrength);
                if (auto <= 0 && magnet <= 0)
                {
                    continue;
                }

                // The bipeds are gone through in order of their places, so on a tie in everything the lower place stays.
                bool isBetter = best.IsNone || auto > bestAuto || (auto == bestAuto && (magnet > bestMagnet
                    || (magnet == bestMagnet && (distance < bestDistance || (distance == bestDistance && angle < bestAngle)))));
                if (isBetter)
                {
                    (best, bestAuto, bestMagnet, bestDistance, bestAngle, bestPoint) = (other.Object, auto, magnet, distance, angle, point);
                }
            }

            if (best.IsNone)
            {
                return;
            }

            Vector3 line = bestPoint - eye;
            if (RayCaster.Cast(_world, eye, line / bestDistance, bestDistance, RayTarget.Sight, 0, biped.Object) is null)
            {
                (Data.AimTarget, Data.AutoaimStrength, Data.MagnetismStrength) = (best, bestAuto, bestMagnet);
                return;
            }

            tried[attempt] = best;
        }
    }

    /// <summary>
    /// Bends a shot towards the enemy the player's aim is being helped to, if this is
    /// the player firing with a controller. The shot turns towards the point on them by
    /// as much as the help is strong, and never further from where it was aimed than
    /// the weapon's deviation angle, or its autoaim angle if that is more, as in Halo.
    /// A mouse's shots are never bent: that was decided, and is not Halo's way.
    /// </summary>
    /// <returns>Which way the shot goes.</returns>
    internal Quaternion BendShot(DatumHandle shooter, WeaponTag weapon, Vector3 eye, Quaternion aim)
    {
        if (shooter != Data.Biped || Data.Device != (int)PlayerDevice.Controller || AimTarget.IsNone || Data.AutoaimStrength <= 0)
        {
            return aim;
        }

        Vector3 forward = Vector3.Transform(-Vector3.UnitZ, aim);
        Vector3 to = FindAimPoint(AimTarget, eye, aim) - eye;
        if (to.LengthSquared() < 1e-6f)
        {
            return aim;
        }

        Vector3 bent = Vector3.Normalize(Vector3.Lerp(forward, Vector3.Normalize(to), Data.AutoaimStrength));
        float most = Math.Max(weapon.DeviationAngle, weapon.AutoaimAngle) * (MathF.PI / 180) / _world.Bipeds.FindMagnification(shooter);
        float off = MathF.Acos(Math.Clamp(Vector3.Dot(bent, forward), -1, 1));
        if (off > most && off > 1e-5f)
        {
            bent = Vector3.Normalize(Vector3.Lerp(forward, bent, most / off));
        }

        return Quaternion.CreateFromYawPitchRoll(MathF.Atan2(-bent.X, -bent.Z), MathF.Asin(Math.Clamp(bent.Y, -1, 1)), 0);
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
