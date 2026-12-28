using System.Numerics;
using Engine.Core.Simulation;
using Engine.Core.Tags;

namespace Engine.Core.Objects;

/// <summary>What the player has done since a script last asked, for teaching them the controls.</summary>
[Flags]
public enum PlayerActions
{
    None = 0,
    Jump = 1 << 0,
    PrimaryTrigger = 1 << 1,
    GrenadeTrigger = 1 << 2,
    Action = 1 << 3,
    LookUp = 1 << 4,
    LookDown = 1 << 5,
    LookLeft = 1 << 6,
    LookRight = 1 << 7,
    MoveForward = 1 << 8,
    MoveBack = 1 << 9,
    MoveLeft = 1 << 10,
    MoveRight = 1 << 11,
    Zoom = 1 << 12,
    LookEveryWay = LookUp | LookDown | LookLeft | LookRight,
    MoveEveryWay = MoveForward | MoveBack | MoveLeft | MoveRight,
}

/// <summary>
/// The part of what is on the screen that scripts set or read, so it is saved
/// with everything else. All times are ticks. How any of it is drawn, and anything
/// that only makes it look better, is not here.
/// </summary>
public struct HudData
{
    /// <summary>1 while a script has the whole display off, or one part of it.</summary>
    public int IsHidden;
    public int IsHealthHidden;
    public int IsShieldHidden;
    public int IsCrosshairHidden;

    /// <summary>The help text: one more than the message's place in the scenario, or 0 for none. And whether it is showing.</summary>
    public int HelpText;
    public int IsHelpShown;

    /// <summary>The objective, numbered the same way, and the tick it was set.</summary>
    public int Objective;
    public int ObjectiveStart;

    /// <summary>What is left on the timer, and below what it counts as nearly out.</summary>
    public int TimerTicks;
    public int TimerWarningTicks;
    public int IsTimerShown;
    public int IsTimerPaused;

    public PlayerActions Actions;

    /// <summary>Which way the player was looking when the actions were last cleared, in radians, and whether that is known yet.</summary>
    public float StartYaw;
    public float StartPitch;
    public int HasStart;

    /// <summary>The weapon the player would pick up by pressing the button now, or none.</summary>
    public DatumHandle ActionWeapon;

    /// <summary>
    /// The vehicle the button would act on, or none. And what it would do: get into
    /// a seat, counted from 1, get out again, or turn the vehicle back over.
    /// </summary>
    public DatumHandle ActionVehicle;
    public int ActionSeat;

    /// <summary>The switch the button would work now, or none.</summary>
    public DatumHandle ActionDevice;

    /// <summary>1 while a script has the motion tracker off.</summary>
    public int IsMotionSensorHidden;

    /// <summary>1 while a script has each of these flashing, to point it out to the player.</summary>
    public int IsHealthBlinking;
    public int IsShieldBlinking;
    public int IsMotionSensorBlinking;

    /// <summary>
    /// The tick the player was last hit from in front, from behind, from the left and
    /// from the right, or 0 for never. Halo keeps four such counters, one for each edge
    /// of the screen, and the arrows are drawn from them.
    /// </summary>
    public int HurtFront;
    public int HurtBack;
    public int HurtLeft;
    public int HurtRight;

    /// <summary>
    /// The damage response the player is being shown: one more than its place in the
    /// level's list, or 0 for none. Then the tick of the hit, and 1 if it landed on
    /// their shield. The flash and the shake are drawn from these.
    /// </summary>
    public int Response;
    public int ResponseTick;
    public int ResponseIsShielded;

    /// <summary>
    /// The response the player is being shown for firing their weapon, kept the same
    /// way, and the tick of the shot. It is apart from the one above so that firing
    /// does not wipe away the flash of being hit.
    /// </summary>
    public int Firing;
    public int FiringTick;

    /// <summary>
    /// The shake a script has set up, which is Halo's player effect: the most the view
    /// moves, in meters, the most it turns, in degrees, and how hard each motor of a
    /// controller shakes, from 0 to 1.
    /// </summary>
    public Vector3 EffectTranslation;
    public Vector3 EffectRotation;
    public float EffectVibrateLeft;
    public float EffectVibrateRight;

    /// <summary>
    /// How it is running. It rises to its intensity over the attack, from its start,
    /// and holds. Once stopped it falls from the level it had then to nothing over the
    /// decay. All times are ticks, and a stop of 0 means it has not been stopped.
    /// </summary>
    public float EffectIntensity;
    public float EffectStopLevel;
    public int EffectStart;
    public int EffectAttack;
    public int EffectStop;
    public int EffectDecay;

    /// <summary>
    /// Where a script has put the timer: how far across and down from a corner, and 1 if
    /// it has put it anywhere. Otherwise it is drawn where it always was.
    /// </summary>
    public int TimerX;
    public int TimerY;
    public HudCorner TimerCorner;
    public int HasTimerPlace;

    /// <summary>1 while a script has the help text flashing, and the tick the flashing started from.</summary>
    public int IsHelpFlashing;
    public int HelpFlashStart;

    public const int GetOut = -1;
    public const int TurnOver = -2;
}

/// <summary>A marker that points the player to a place.</summary>
/// <summary>An edge of the screen, for the arrow that shows where a hit came from.</summary>
public enum HurtEdge
{
    Front,
    Back,
    Left,
    Right,
}

/// <summary>Where on the screen something is measured from. The names are Halo's.</summary>
public enum HudCorner
{
    TopLeft,
    TopRight,
    BottomLeft,
    BottomRight,
    Center,
}

public struct NavpointData
{
    public int IsUsed;

    /// <summary>Which kind of marker: a place in <see cref="Level.Navpoints"/>.</summary>
    public int Kind;

    /// <summary>The cutscene flag it is on, or -1 if it is on an object.</summary>
    public int Flag;

    public DatumHandle Object;

    /// <summary>How far above the flag or the middle of the object it floats.</summary>
    public float Offset;
}

/// <summary>
/// Keeps the part of the display that scripts control: what is hidden, the help
/// and objective text, the timer, the markers that point to places, and what the
/// player has done with the controls. Drawing it is for whoever shows the level.
/// </summary>
public sealed class HudSystem
{
    /// <summary>How far the player must turn for it to count as having looked that way, in radians.</summary>
    private const float LookAngle = 0.1f;

    /// <summary>How hard the player must push for it to count as having moved that way.</summary>
    private const float MoveAmount = 0.5f;

    private readonly World _world;

    internal HudSystem(World world) => _world = world;

    private ref HudData Data => ref _world.State.Hud;

    /// <summary>False while a script has the whole display off. Text still shows.</summary>
    public bool IsShown => Data.IsHidden == 0;

    public bool IsHealthShown => Data.IsHealthHidden == 0;

    public bool IsShieldShown => Data.IsShieldHidden == 0;

    public bool IsCrosshairShown => Data.IsCrosshairHidden == 0;

    /// <summary>False while a script has the motion tracker off.</summary>
    public bool IsMotionSensorShown => Data.IsMotionSensorHidden == 0;

    /// <summary>True while a script has the health bar, the shield bar or the motion tracker flashing.</summary>
    public bool IsHealthBlinking => Data.IsHealthBlinking != 0;

    public bool IsShieldBlinking => Data.IsShieldBlinking != 0;

    public bool IsMotionSensorBlinking => Data.IsMotionSensorBlinking != 0;

    /// <summary>The tick the player was last hit from one side, or 0 for never.</summary>
    public int FindHurtTick(HurtEdge edge) => edge switch
    {
        HurtEdge.Front => Data.HurtFront,
        HurtEdge.Back => Data.HurtBack,
        HurtEdge.Left => Data.HurtLeft,
        _ => Data.HurtRight,
    };

    /// <summary>
    /// Notes which side the player was just hit from, for the arrows. The side is
    /// worked out from the way the hit pushed, or failing that from where whoever did
    /// it stands, against the way the player faces at that moment: the arrow does not
    /// turn afterwards, as Halo's does not. A hit from nowhere in particular, such as
    /// a fall, sets none.
    /// </summary>
    /// <param name="isShielded">True if the hit landed on their shield.</param>
    /// <param name="isFriendly">True if it was a friend who did it.</param>
    internal void NoteHurt(Vector3 position, in BipedData biped, in DamageHit hit, bool isShielded, bool isFriendly)
    {
        NoteResponse(hit, isShielded, isFriendly);

        Vector3 from = -hit.Push;
        from.Y = 0;
        if (from.LengthSquared() < 1e-6f && _world.Objects.Exists(hit.Attacker) && hit.Attacker != biped.Object)
        {
            from = _world.Objects.Get(hit.Attacker).Position - position;
            from.Y = 0;
        }

        ref HudData hud = ref Data;
        if (hit.Effect?.Has(DamageFlags.IndicatorPointsDown) == true)
        {
            hud.HurtBack = _world.Tick;
        }
        else if (from.LengthSquared() >= 1e-6f)
        {
            Quaternion facing = Quaternion.CreateFromYawPitchRoll(biped.Yaw, 0, 0);
            float ahead = Vector3.Dot(from, Vector3.Transform(-Vector3.UnitZ, facing));
            float right = Vector3.Dot(from, Vector3.Transform(Vector3.UnitX, facing));
            if (MathF.Abs(ahead) >= MathF.Abs(right))
            {
                (ahead > 0 ? ref hud.HurtFront : ref hud.HurtBack) = _world.Tick;
            }
            else
            {
                (right > 0 ? ref hud.HurtRight : ref hud.HurtLeft) = _world.Tick;
            }
        }
    }

    /// <summary>
    /// What the player is being shown for the last hit that had anything to show, and
    /// the tick it landed. Null if there has been none.
    /// </summary>
    public (DamageResponse Response, int Tick)? FindResponse()
    {
        HudData hud = Data;
        return (uint)(hud.Response - 1) < (uint)_world.Level.DamageResponses.Length
            && _world.Level.DamageResponses[hud.Response - 1].Find(hud.ResponseIsShielded != 0) is DamageResponse response
            ? (response, hud.ResponseTick)
            : null;
    }

    /// <summary>
    /// Notes which damage response a hit on the player calls for: a friend's hit takes
    /// the one the globals name for that, and any other takes its damage effect's, or
    /// failing that the globals' default. A new one takes over unless the one showing
    /// matters more and has longer left than the new one lasts, as in Halo.
    /// </summary>
    private void NoteResponse(in DamageHit hit, bool isShielded, bool isFriendly)
    {
        GlobalsTag globals = _world.Level.Globals;
        DamageResponseTag? tag = isFriendly && globals.FriendlyFireDamageResponse.Tag is DamageResponseTag friendly
            ? friendly
            : hit.Effect?.DamageResponse.Tag ?? globals.DefaultDamageResponse.Tag;
        Show(tag, isShielded);
    }

    /// <summary>The response the player is being shown for firing, and the tick of the shot, or null.</summary>
    public (DamageResponse Response, int Tick)? FindFiring()
    {
        HudData hud = Data;
        return (uint)(hud.Firing - 1) < (uint)_world.Level.DamageResponses.Length
            && _world.Level.DamageResponses[hud.Firing - 1].Find(isShielded: false) is DamageResponse response
            ? (response, hud.FiringTick)
            : null;
    }

    /// <summary>Notes what the player is shown for firing a weapon, if its tag names anything: Halo's firing damage.</summary>
    internal void NoteFiring(WeaponTag weapon)
    {
        int index = _world.Level.FindDamageResponse(weapon.PlayerFiringResponse.Tag);
        if (index >= 0)
        {
            (Data.Firing, Data.FiringTick) = (index + 1, _world.Tick);
        }
    }

    /// <summary>Notes what the player is shown for swinging a weapon, if its tag names anything: Halo's player melee response.</summary>
    internal void NoteMelee(WeaponTag weapon) => Show(weapon.PlayerMeleeResponse.Tag, isShielded: false);

    private void Show(DamageResponseTag? tag, bool isShielded)
    {
        int index = _world.Level.FindDamageResponse(tag);
        if (index < 0 || tag!.Find(isShielded) is not { Duration: > 0 } next)
        {
            return;
        }

        if (FindResponse() is var (showing, since))
        {
            int left = since + EngineInfo.ToTicks(showing.Duration) - _world.Tick;
            if (showing.ScreenFlashPriority > next.ScreenFlashPriority && left > EngineInfo.ToTicks(next.Duration))
            {
                return;
            }
        }

        (Data.Response, Data.ResponseTick, Data.ResponseIsShielded) = (index + 1, _world.Tick, isShielded ? 1 : 0);
    }

    /// <summary>The help text to show now, or null.</summary>
    public string? HelpText => Data.IsHelpShown != 0 ? FindText(Data.HelpText) : null;

    // ---- The shake a script runs: Halo's player effect ----

    internal void SetEffectTranslation(Vector3 most) => Data.EffectTranslation = most;

    internal void SetEffectRotation(Vector3 most) => Data.EffectRotation = most;

    internal void SetEffectVibrate(float left, float right) =>
        (Data.EffectVibrateLeft, Data.EffectVibrateRight) = (Math.Clamp(left, 0, 1), Math.Clamp(right, 0, 1));

    /// <summary>Starts the shake, rising to an intensity from 0 to 1 over some seconds, and holding there until it is stopped.</summary>
    internal void StartEffect(float intensity, float attack)
    {
        ref HudData hud = ref Data;
        (hud.EffectIntensity, hud.EffectStart, hud.EffectAttack) = (Math.Clamp(intensity, 0, 1), _world.Tick, EngineInfo.ToTicks(Math.Max(attack, 0)));
        (hud.EffectStop, hud.EffectStopLevel, hud.EffectDecay) = (0, 0, 0);
    }

    /// <summary>Lets the shake die away over some seconds, from however strong it is now.</summary>
    internal void StopEffect(float decay)
    {
        float level = FindEffectLevel(0);
        ref HudData hud = ref Data;
        (hud.EffectStopLevel, hud.EffectStop, hud.EffectDecay) = (level, Math.Max(_world.Tick, 1), EngineInfo.ToTicks(Math.Max(decay, 0)));
    }

    /// <summary>How strong the scripted shake is now, from 0 to 1.</summary>
    /// <param name="blend">How far the picture is between this tick and the next, from 0 to 1.</param>
    public float FindEffectLevel(float blend)
    {
        HudData hud = Data;
        float now = _world.Tick + blend;
        if (hud.EffectStop != 0)
        {
            return hud.EffectDecay <= 0 ? 0 : hud.EffectStopLevel * Math.Clamp(1 - (now - hud.EffectStop) / hud.EffectDecay, 0, 1);
        }

        return hud.EffectIntensity <= 0 ? 0
            : hud.EffectIntensity * (hud.EffectAttack <= 0 ? 1 : Math.Clamp((now - hud.EffectStart) / hud.EffectAttack, 0, 1));
    }

    /// <summary>The most the scripted shake moves the view, in meters, and turns it, in degrees, at the strength it has now.</summary>
    public (Vector3 Translation, Vector3 Rotation) FindEffectShake(float blend)
    {
        float level = FindEffectLevel(blend);
        return (Data.EffectTranslation * level, Data.EffectRotation * level);
    }

    /// <summary>
    /// How hard a controller should be shaking now: for what the player was last hit
    /// by, for their own last shot, and for a shake that a script is running, whichever
    /// is the strongest. Its heavy motor and its light one, each from 0 to 1. This is
    /// only ever read to work the controller, never by the level (Law 3).
    /// </summary>
    /// <param name="blend">How far the picture is between this tick and the next, from 0 to 1.</param>
    public (float Low, float High) FindRumble(float blend)
    {
        // Everything that is shaking it is added together and stopped at full, as in Halo.
        (float low, float high) = (0, 0);
        if (FindResponse() is var (hit, hitTick))
        {
            (low, high) = hit.FindVibration((_world.Tick + blend - hitTick) * EngineInfo.SecondsPerTick);
        }

        if (FindFiring() is var (shot, shotTick))
        {
            (float shotLow, float shotHigh) = shot.FindVibration((_world.Tick + blend - shotTick) * EngineInfo.SecondsPerTick);
            (low, high) = (low + shotLow, high + shotHigh);
        }

        // Halo's two numbers are the left motor and the right, which on a controller are the heavy one and the light one.
        float level = FindEffectLevel(blend);
        return (Math.Min(low + Data.EffectVibrateLeft * level, 1), Math.Min(high + Data.EffectVibrateRight * level, 1));
    }

    /// <summary>How long the help text is lit, and then dark, while it flashes.</summary>
    private const float SecondsPerFlash = 0.5f;

    /// <summary>False in the dark half of each flash, while a script has the help text flashing.</summary>
    public bool IsHelpLit =>
        Data.IsHelpFlashing == 0 || (_world.Tick - Data.HelpFlashStart) / EngineInfo.ToTicks(SecondsPerFlash) % 2 == 0;

    /// <summary>Where a script has put the timer, measured from a corner of the screen, or null for where it usually is.</summary>
    public (int X, int Y, HudCorner Corner)? TimerPlace =>
        Data.HasTimerPlace != 0 ? (Data.TimerX, Data.TimerY, Data.TimerCorner) : null;

    /// <summary>The objective, or null if none has been set. It is shown for a while from <see cref="ObjectiveStart"/>.</summary>
    public string? Objective => FindText(Data.Objective);

    /// <summary>The tick the objective was set.</summary>
    public int ObjectiveStart => Data.ObjectiveStart;

    public bool IsTimerShown => Data.IsTimerShown != 0;

    /// <summary>Ticks left on the timer.</summary>
    public int TimerTicks => Data.TimerTicks;

    /// <summary>True once the timer is below the time a script called nearly out.</summary>
    public bool IsTimerLow => Data.TimerTicks < Data.TimerWarningTicks;

    /// <summary>The weapon the player would pick up by pressing the button now, or none.</summary>
    public DatumHandle ActionWeapon => _world.Objects.Exists(Data.ActionWeapon) ? Data.ActionWeapon : DatumHandle.None;

    /// <summary>The vehicle the button would act on now, or none. See <see cref="HudData.ActionSeat"/> for what it would do.</summary>
    public DatumHandle ActionVehicle => _world.Objects.Exists(Data.ActionVehicle) ? Data.ActionVehicle : DatumHandle.None;

    public int ActionSeat => Data.ActionSeat;

    /// <summary>The switch the button would work now, or none.</summary>
    public DatumHandle ActionDevice => _world.Objects.Exists(Data.ActionDevice) ? Data.ActionDevice : DatumHandle.None;

    /// <summary>The markers, used or not.</summary>
    public ReadOnlySpan<NavpointData> Navpoints => _world.State.Navpoints.Items;

    /// <summary>Where a marker is now, or null if the object it was on is gone.</summary>
    public Vector3? FindPlace(in NavpointData navpoint)
    {
        if (navpoint.Flag >= 0)
        {
            return navpoint.Flag < _world.Level.Flags.Length
                ? _world.Level.Flags[navpoint.Flag].Position + new Vector3(0, navpoint.Offset, 0)
                : null;
        }

        return _world.Objects.Exists(navpoint.Object)
            ? _world.Objects.Get(navpoint.Object).Position + new Vector3(0, navpoint.Offset, 0)
            : null;
    }

    internal void Update()
    {
        ref HudData hud = ref Data;
        if (hud.TimerTicks > 0 && hud.IsTimerPaused == 0)
        {
            hud.TimerTicks--;
        }

        // A marker on something that is gone points nowhere.
        foreach (ref NavpointData navpoint in _world.State.Navpoints.Items)
        {
            if (navpoint.IsUsed != 0 && navpoint.Flag < 0 && !_world.Objects.Exists(navpoint.Object))
            {
                navpoint = default;
            }
        }

        DatumHandle player = _world.Player.Biped;
        if (player.IsNone)
        {
            (hud.ActionWeapon, hud.ActionVehicle, hud.ActionSeat, hud.ActionDevice) = (DatumHandle.None, DatumHandle.None, 0, DatumHandle.None);
            return;
        }

        ref readonly BipedData biped = ref _world.State.Bipeds.Get(_world.Objects.Get(player).Details);
        if (hud.HasStart == 0)
        {
            (hud.StartYaw, hud.StartPitch, hud.HasStart) = (biped.Yaw, biped.Pitch, 1);
        }

        float turn = MathF.IEEERemainder(biped.Yaw - hud.StartYaw, MathF.Tau);
        float lift = biped.Pitch - hud.StartPitch;
        hud.Actions |=
            ((biped.Buttons & PlayerButtons.Jump) != 0 ? PlayerActions.Jump : 0)
            | ((biped.Buttons & PlayerButtons.Fire) != 0 ? PlayerActions.PrimaryTrigger : 0)
            | ((biped.Buttons & PlayerButtons.Grenade) != 0 ? PlayerActions.GrenadeTrigger : 0)
            | ((biped.Buttons & PlayerButtons.PickUp) != 0 ? PlayerActions.Action : 0)
            | ((biped.Buttons & PlayerButtons.Zoom) != 0 ? PlayerActions.Zoom : 0)
            | (lift >= LookAngle ? PlayerActions.LookUp : 0)
            | (lift <= -LookAngle ? PlayerActions.LookDown : 0)
            | (turn >= LookAngle ? PlayerActions.LookLeft : 0)
            | (turn <= -LookAngle ? PlayerActions.LookRight : 0)
            | (biped.Move.Y >= MoveAmount ? PlayerActions.MoveForward : 0)
            | (biped.Move.Y <= -MoveAmount ? PlayerActions.MoveBack : 0)
            | (biped.Move.X <= -MoveAmount ? PlayerActions.MoveLeft : 0)
            | (biped.Move.X >= MoveAmount ? PlayerActions.MoveRight : 0);
    }

    // ---- What scripts ask for ----

    internal void Show(bool isShown) => Data.IsHidden = isShown ? 0 : 1;

    internal void ShowMotionSensor(bool isShown) => Data.IsMotionSensorHidden = isShown ? 0 : 1;

    internal void BlinkHealth(bool isOn) => Data.IsHealthBlinking = isOn ? 1 : 0;

    internal void BlinkShield(bool isOn) => Data.IsShieldBlinking = isOn ? 1 : 0;

    internal void BlinkMotionSensor(bool isOn) => Data.IsMotionSensorBlinking = isOn ? 1 : 0;

    internal void SetHelpText(int message) => Data.HelpText = message + 1;

    internal void ShowHelpText(bool isShown) => Data.IsHelpShown = isShown ? 1 : 0;

    internal void FlashHelpText(bool isOn) => (Data.IsHelpFlashing, Data.HelpFlashStart) = (isOn ? 1 : 0, _world.Tick);

    /// <summary>Starts the flashing again from lit, if it is flashing.</summary>
    internal void RestartHelpFlash() => Data.HelpFlashStart = _world.Tick;

    internal void SetTimerPlace(int x, int y, HudCorner corner) =>
        (Data.TimerX, Data.TimerY, Data.TimerCorner, Data.HasTimerPlace) = (x, y, corner, 1);

    /// <summary>Takes away what is only shown for a while: the objective. What shows the state of things stays.</summary>
    internal void ClearMessages() => (Data.Objective, Data.ObjectiveStart) = (0, 0);

    internal void SetObjective(int message) => (Data.Objective, Data.ObjectiveStart) = (message + 1, _world.Tick);

    /// <summary>Sets the timer going from a time, and shows it.</summary>
    internal void StartTimer(int ticks) =>
        (Data.TimerTicks, Data.IsTimerShown, Data.IsTimerPaused) = (Math.Max(ticks, 0), 1, 0);

    internal void SetTimerWarning(int ticks) => Data.TimerWarningTicks = Math.Max(ticks, 0);

    internal void ShowTimer(bool isShown) => Data.IsTimerShown = isShown ? 1 : 0;

    internal void PauseTimer(bool isPaused) => Data.IsTimerPaused = isPaused ? 1 : 0;

    /// <summary>True if the player has done all of these since the actions were last cleared.</summary>
    internal bool HasDone(PlayerActions actions) => (Data.Actions & actions) == actions;

    /// <summary>Forgets what the player has done. Looking is measured from wherever they look next.</summary>
    internal void ClearActions() => (Data.Actions, Data.HasStart) = (PlayerActions.None, 0);

    /// <summary>
    /// Puts a marker on a flag or an object. One that is already there changes to
    /// the new kind and height. Returns false if every marker is in use.
    /// </summary>
    /// <param name="flag">The flag, or -1 for an object.</param>
    internal bool AddNavpoint(int kind, int flag, DatumHandle target, float offset)
    {
        Span<NavpointData> navpoints = _world.State.Navpoints.Items;
        int slot = Find(flag, target);
        for (int i = 0; slot < 0 && i < navpoints.Length; i++)
        {
            slot = navpoints[i].IsUsed == 0 ? i : -1;
        }

        if (slot < 0)
        {
            return false;
        }

        navpoints[slot] = new NavpointData
        {
            IsUsed = 1,
            Kind = kind,
            Flag = flag,
            Object = flag >= 0 ? DatumHandle.None : target,
            Offset = offset,
        };
        return true;
    }

    /// <inheritdoc cref="AddNavpoint"/>
    internal void RemoveNavpoint(int flag, DatumHandle target)
    {
        if (Find(flag, target) is >= 0 and int slot)
        {
            _world.State.Navpoints.Items[slot] = default;
        }
    }

    private int Find(int flag, DatumHandle target)
    {
        Span<NavpointData> navpoints = _world.State.Navpoints.Items;
        for (int i = 0; i < navpoints.Length; i++)
        {
            if (navpoints[i].IsUsed != 0 && navpoints[i].Flag == flag && (flag >= 0 || navpoints[i].Object == target))
            {
                return i;
            }
        }

        return -1;
    }

    internal void ShowHealth(bool isShown) => Data.IsHealthHidden = isShown ? 0 : 1;

    internal void ShowShield(bool isShown) => Data.IsShieldHidden = isShown ? 0 : 1;

    internal void ShowCrosshair(bool isShown) => Data.IsCrosshairHidden = isShown ? 0 : 1;

    /// <param name="message">One more than the message's place in the scenario.</param>
    private string? FindText(int message) =>
        message > 0 && message <= _world.Level.Scenario.HudMessages.Count ? _world.Level.Scenario.HudMessages[message - 1].Text : null;
}
