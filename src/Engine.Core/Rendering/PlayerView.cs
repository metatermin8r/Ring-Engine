using System.Globalization;
using System.Numerics;
using Engine.Core.Editor;
using Engine.Core.Objects;
using Engine.Core.Simulation;
using Engine.Core.Tags;
using Hexa.NET.ImGui;

namespace Engine.Core.Rendering;

/// <summary>Where the player sees from. Halo's editor cycles through the same three for whoever has been taken over.</summary>
public enum PlayerCamera
{
    /// <summary>Through the biped's own eyes.</summary>
    FirstPerson,

    /// <summary>From behind and above, round whichever way the player looks.</summary>
    ThirdPerson,

    /// <summary>From a place that stays put, turning to keep the player in view.</summary>
    Watching,
}

/// <summary>
/// Playing as a biped: turns the mouse and keyboard into input for the simulation,
/// and shows the world through its eyes. Game and Builder share it, so playing
/// feels the same in both.
/// </summary>
public sealed class PlayerView(WorldClock clock)
{
    private const float LookSpeed = 0.0022f;
    /// <summary>How far up or down the view goes: 85.5°, as in Halo.</summary>
    private const float HighestLook = 85.5f * (MathF.PI / 180);


    private DatumHandle _biped;
    private float _yaw;

    /// <summary>The view slides a third of what is left of the way to a step of zoom each tick. Longer than this since it last looked, it cuts.</summary>
    private const float ZoomTicks = 9;

    private float _magnification = 1;
    private float _zoomWritten;
    private string _zoomText = "";
    private float _zoomAt;

    // How many times the level had gone back to a checkpoint when it was last looked at.
    private int _reverts;
    private float _pitch;
    private Vector3 _eye;
    private Vector2 _move;
    private PlayerButtons _held;

    /// <summary>Buttons pressed since the last tick, so that a quick tap between ticks still counts.</summary>
    private PlayerButtons _tapped;

    // Which weapon was in hand when the arms were last asked about, and when it got there. This
    // is the view's own memory and nothing in the level depends on it.
    private DatumHandle _weaponInHand;
    private float _readyAt;

    public const string Help =
        "WASD move, Space jumps, left mouse fires, F is a melee, right mouse or G throws a grenade, R reloads, Q swaps weapon, E picks one up.";

    /// <summary>
    /// Where the player sees from. It only changes what is drawn: the same controls go
    /// to the level whichever it is, so a recording is the same from any of them.
    /// </summary>
    public PlayerCamera Camera { get; private set; }

    /// <summary>Where the watching camera stands.</summary>
    private Vector3 _watchFrom;

    /// <summary>True while someone is playing.</summary>
    public bool IsActive { get; private set; }

    /// <summary>The biped being played, or none while waiting to come back.</summary>
    public DatumHandle Biped => IsActive ? clock.World.Player.Biped : DatumHandle.None;

    /// <summary>Which way the player is looking. This is ahead of the simulation, so looking around never lags.</summary>
    public Quaternion Aim => Quaternion.CreateFromYawPitchRoll(AimYaw, AimPitch, 0);

    // Where the controls point, plus however far big hits have jolted the aim. The level keeps the jolt, so
    // that it is the same in a replay: the view only adds it, as the level does to what the controls say.
    private float AimYaw => _yaw + (IsActive ? clock.World.Player.AimKick.Yaw : 0);

    private float AimPitch => Math.Clamp(_pitch + (IsActive ? clock.World.Player.AimKick.Pitch : 0), -HighestLook, HighestLook);

    /// <summary>Starts playing as the biped the player controls. Returns false if there isn't one.</summary>
    public bool Enter()
    {
        IsActive = !clock.World.Player.Biped.IsNone;
        _biped = DatumHandle.None;

        // A checkpoint that was there already is not news.
        SaveSystem saves = clock.World.Saves;
        (_checkpointSeen, _revertsSeen, _savedAt) = (saves.HasCheckpoint ? saves.CheckpointTick : -1, saves.Reverts, float.NegativeInfinity);
        FollowBiped();
        if (IsActive && Camera == PlayerCamera.Watching)
        {
            // Wherever it watched from last time may be nowhere near whoever is played now.
            _watchFrom = FindOutsideView().From;
        }
        return IsActive;
    }

    public void Leave()
    {
        IsActive = false;
        _held = _tapped = PlayerButtons.None;
        (_move, _stick) = (Vector2.Zero, Vector2.Zero);
        Shake(0, 0);
    }

    /// <summary>True while the player's last input came from a controller and not the keyboard and mouse.</summary>
    public bool UsesController { get; private set; }

    /// <summary>How the player likes their controls. A program that keeps them in a file gives its own here.</summary>
    public ControlSettings Controls { get; set; } = new();

    private Vector2 _stick;
    private (float Low, float High) _shaking;
    private TriggerLatch _leftTrigger;
    private TriggerLatch _rightTrigger;

    /// <summary>
    /// Tells when a trigger counts as pulled, as Halo does for its analog buttons: by how far it has moved and
    /// not by where it is. It is pulled once it has risen a quarter of its travel above the lowest it has been
    /// since it was let go, and let go once it has fallen an eighth below the highest it has been since it
    /// was pulled. So a trigger held part way, or one that does not spring all the way back, still works.
    /// </summary>
    internal struct TriggerLatch
    {
        /// <summary>How far it must rise to count as pulled, and fall to count as let go: 64 and 32 of 255.</summary>
        public const float Rise = 64 / 255f;
        public const float Fall = 32 / 255f;

        private float _lowest;
        private float _highest;

        public bool IsDown { get; private set; }

        /// <summary>Takes a new reading, from 0 for let go to 1 for all the way in. Returns whether it counts as pulled.</summary>
        public bool Update(float value)
        {
            if (!IsDown)
            {
                _lowest = Math.Min(_lowest, value);
                if (value - _lowest >= Rise)
                {
                    (IsDown, _highest) = (true, value);
                }
            }
            else
            {
                _highest = Math.Max(_highest, value);
                if (_highest - value >= Fall)
                {
                    (IsDown, _lowest) = (false, value);
                }
            }

            return IsDown;
        }
    }

    /// <summary>Which of the first controller's buttons are down now, for a window that binds one by pressing it. A trigger counts once it is half way in.</summary>
    public static PadControls ReadPadButtons()
    {
        (TriggerLatch left, TriggerLatch right) = (default, default);
        return ReadPad(ref left, ref right, usesLatches: false).Down;
    }

    /// <summary>Reads the first controller, raw: the player's own dead zone is taken out later. One that is not there reads as let go.</summary>
    /// <param name="usesLatches">True to tell a pulled trigger by how far it has moved, which needs the two latches kept from one reading to the next.</param>
    private static PadState ReadPad(ref TriggerLatch left, ref TriggerLatch right, bool usesLatches)
    {
        Microsoft.Xna.Framework.Input.GamePadState pad =
            Microsoft.Xna.Framework.Input.GamePad.GetState(
                Microsoft.Xna.Framework.PlayerIndex.One, Microsoft.Xna.Framework.Input.GamePadDeadZone.None);
        if (!pad.IsConnected)
        {
            return default;
        }

        const float Pulled = 0.5f;
        PadControls down = PadControls.None;
        down |= Is(pad.Buttons.A) ? PadControls.A : 0;
        down |= Is(pad.Buttons.B) ? PadControls.B : 0;
        down |= Is(pad.Buttons.X) ? PadControls.X : 0;
        down |= Is(pad.Buttons.Y) ? PadControls.Y : 0;
        down |= Is(pad.Buttons.LeftStick) ? PadControls.LeftStick : 0;
        down |= Is(pad.Buttons.RightStick) ? PadControls.RightStick : 0;
        down |= Is(pad.Buttons.LeftShoulder) ? PadControls.LeftShoulder : 0;
        down |= Is(pad.Buttons.RightShoulder) ? PadControls.RightShoulder : 0;
        down |= (usesLatches ? left.Update(pad.Triggers.Left) : pad.Triggers.Left >= Pulled) ? PadControls.LeftTrigger : 0;
        down |= (usesLatches ? right.Update(pad.Triggers.Right) : pad.Triggers.Right >= Pulled) ? PadControls.RightTrigger : 0;
        down |= Is(pad.DPad.Up) ? PadControls.DpadUp : 0;
        down |= Is(pad.DPad.Down) ? PadControls.DpadDown : 0;
        down |= Is(pad.DPad.Left) ? PadControls.DpadLeft : 0;
        down |= Is(pad.DPad.Right) ? PadControls.DpadRight : 0;
        down |= Is(pad.Buttons.Start) ? PadControls.Start : 0;
        down |= Is(pad.Buttons.Back) ? PadControls.Back : 0;
        return new PadState(
            true, new Vector2(pad.ThumbSticks.Left.X, pad.ThumbSticks.Left.Y), new Vector2(pad.ThumbSticks.Right.X, pad.ThumbSticks.Right.Y), down);

        static bool Is(Microsoft.Xna.Framework.Input.ButtonState state) => state == Microsoft.Xna.Framework.Input.ButtonState.Pressed;
    }

    /// <summary>Sets the controller's motors, if that is a change. This only ever goes out: nothing in the level reads it (Law 3).</summary>
    private void Shake(float low, float high)
    {
        if ((low, high) != _shaking)
        {
            _shaking = (low, high);
            Microsoft.Xna.Framework.Input.GamePad.SetVibration(Microsoft.Xna.Framework.PlayerIndex.One, low, high);
        }
    }

    /// <summary>Reads the controls. Call once per frame, before running any ticks.</summary>
    /// <param name="look">How far the mouse moved, in pixels.</param>
    public void ReadControls(Vector2 look)
    {
        if (!IsActive)
        {
            return;
        }

        FollowBiped();
        SlideZoom();
        if (clock.World.Saves.Reverts != _reverts && !Biped.IsNone)
        {
            // The level has gone back to a checkpoint. The view goes back to where the controls had it then.
            _reverts = clock.World.Saves.Reverts;
            (_yaw, _pitch) = clock.World.Player.Look;
        }

        CinematicSystem cinematics = clock.World.Cinematics;
        if (cinematics.IsInProgress && ImGui.IsKeyPressed(ImGuiKey.Enter, false) && !ImGui.GetIO().WantTextInput)
        {
            clock.Skip();
        }

        if (!cinematics.IsLookOn && !Biped.IsNone)
        {
            // A script has stopped them looking around, so the view stays with the biped.
            BipedData data = clock.World.Bipeds.Get(Biped);
            (float kickYaw, float kickPitch) = clock.World.Player.AimKick;
            (_yaw, _pitch, look) = (data.Yaw - kickYaw, data.Pitch - kickPitch, Vector2.Zero);
        }

        // Which key and button does what is the player's to say.
        HudSystem hud = clock.World.Hud;
        bool hasAction = !hud.ActionWeapon.IsNone || !hud.ActionVehicle.IsNone || !hud.ActionDevice.IsNone;
        ActionSet held = default;
        foreach ((ImGuiKey key, ControlAction action) in Controls.Keys)
        {
            if (ImGui.IsKeyDown(key))
            {
                held.Add(action);
            }
        }

        for (int button = 0; button < 3; button++)
        {
            if (ImGui.IsMouseDown((ImGuiMouseButton)button))
            {
                held.Add(Controls.FindMouse(button));
            }
        }

        (Vector2 keys, PlayerButtons now) = held.ToInput(hasAction);
        keys = keys.LengthSquared() > 1 ? Vector2.Normalize(keys) : keys;
        bool wheel = ImGui.GetIO().MouseWheel != 0;
        ActionSet turned = default;
        turned.Add(wheel ? Controls.FindMouse(3) : ControlAction.None);
        PlayerButtons wheelDoes = turned.ToInput(hasAction).Buttons;

        // Whichever of the two was touched last is the one in use, and says how looking is read.
        (Vector2 padMove, Vector2 padLook, PlayerButtons padButtons, bool padUsed) =
            Controls.ReadPad(ReadPad(ref _leftTrigger, ref _rightTrigger, usesLatches: true), hasAction);
        UsesController = padUsed || (UsesController && look == Vector2.Zero && keys == Vector2.Zero && now == PlayerButtons.None && !wheel);
        if (UsesController)
        {
            // The level turns the view by the stick, so that it can be slowed and drawn along near a target. The
            // view follows where that has left it.
            (_yaw, _pitch) = clock.World.Player.Look;
            (_move, _stick, now) = (padMove, padLook, padButtons);
            (float low, float high) = hud.FindRumble(clock.Blend);
            Shake(low, high);
        }
        else
        {
            // Zoomed, the mouse turns the view as much slower as things look nearer, as in Halo.
            Vector2 speed = Controls.MouseSpeed * LookSpeed / (IsZoomed ? clock.World.Bipeds.FindMagnification(Biped) : 1);
            _yaw -= look.X * speed.X;
            _pitch = Math.Clamp(_pitch - look.Y * speed.Y * (Controls.IsMouseInverted ? -1 : 1), -HighestLook, HighestLook);
            (_move, _stick) = (keys, Vector2.Zero);
            Shake(0, 0);
        }

        _tapped |= now | wheelDoes;
        _held = now;
    }

    /// <summary>What the player is doing this tick. Pass this to <see cref="WorldClock.Advance"/>.</summary>
    public PlayerInput TakeInput()
    {
        PlayerInput input = UsesController
            ? PlayerInput.FromController(_move, _stick, _held | _tapped, 0, Controls.StickSpeed.X, Controls.StickSpeed.Y)
            : PlayerInput.From(_move, _yaw, _pitch, _held | _tapped);
        _tapped = PlayerButtons.None;
        return input;
    }

    /// <summary>Where the player is seeing from. Stays where they died until they come back.</summary>
    public Vector3 FindEye()
    {
        FollowBiped();
        if (!Biped.IsNone)
        {
            var tag = (BipedTag)clock.World.Objects.GetDefinition(Biped);
            _eye = clock.GetTransform(Biped).Position + new Vector3(0, BipedSystem.FindEyeOffset(clock.World.Bipeds.Get(Biped), tag), 0);
        }

        return _eye;
    }

    /// <summary>
    /// Where a script has put the camera, or null while the player sees through
    /// their own eyes: no script has the camera, none has put it anywhere yet, or
    /// it is at the eyes of the player's own biped.
    /// </summary>
    public CameraView? FindScriptedView()
    {
        CinematicSystem cinematics = clock.World.Cinematics;
        if (!IsActive || !cinematics.IsCameraScripted || (!Biped.IsNone && cinematics.CameraUnit == Biped))
        {
            return null;
        }

        DatumHandle from = cinematics.CameraObject;
        return cinematics.FindCamera(clock.World.Tick + clock.Blend, from.IsNone ? null : clock.GetTransform(from));
    }

    /// <summary>The unit whose eyes a script has put the camera at, which must not be drawn in the way. None otherwise.</summary>
    internal DatumHandle ScriptedUnit => FindScriptedView() is null ? DatumHandle.None : clock.World.Cinematics.CameraUnit;

    /// <summary>
    /// How much is seen from top to bottom, in radians. Zoomed, it is divided by how much nearer the weapon
    /// makes things look, as in Halo.
    /// </summary>
    public float FieldOfView => FindScriptedView()?.FieldOfView ?? CameraView.UsualFieldOfView / _magnification;

    /// <summary>True while the player looks through their weapon's zoom, when the weapon itself is not drawn.</summary>
    public bool IsZoomed => IsActive && !IsSeenFromOutside && !Biped.IsNone && clock.World.Bipeds.Get(Biped) is { IsDead: false, Zoom: not 0 };

    /// <summary>How many times nearer the view draws things now. It slides to each step of zoom, which is only for looks.</summary>
    public float Magnification => _magnification;

    /// <summary>Moves what is drawn towards the step of zoom the player is at. Call once per frame.</summary>
    internal void SlideZoom()
    {
        float wanted = IsZoomed ? clock.World.Bipeds.FindMagnification(Biped) : 1;
        float now = clock.World.Tick + clock.Blend;
        float passed = now - _zoomAt;
        _zoomAt = now;

        // A level that has been restarted or gone back in time is simply shown as it is.
        if (passed < 0 || passed > ZoomTicks)
        {
            _magnification = wanted;
            return;
        }

        _magnification = MathF.Abs(wanted - _magnification) < 0.01f ? wanted : _magnification + (wanted - _magnification) * Math.Min(passed / 3, 1);
    }

    /// <summary>The vehicle the player is riding in, or none.</summary>
    public DatumHandle Vehicle
    {
        get
        {
            World world = clock.World;
            return !Biped.IsNone && world.Bipeds.Get(Biped) is { IsSeated: true } rider && world.Objects.Exists(rider.Vehicle)
                ? rider.Vehicle
                : DatumHandle.None;
        }
    }

    /// <summary>True while the player rides in a vehicle, and so sees it from behind and not through their own eyes, as in Halo.</summary>
    public bool IsRiding => IsActive && !Vehicle.IsNone;

    /// <summary>True while the player's own body is in the picture: riding, or with the camera outside it.</summary>
    public bool IsSeenFromOutside => IsRiding || (IsActive && Camera != PlayerCamera.FirstPerson);

    /// <summary>
    /// Goes on to the next camera: first person, third person, then watching from
    /// where the third-person camera was, and round again. Builder gives it Backspace, as Halo's editor does.
    /// </summary>
    public void CycleCamera()
    {
        if (Camera == PlayerCamera.ThirdPerson)
        {
            _watchFrom = FindOutsideView().From;
        }

        Camera = Camera switch
        {
            PlayerCamera.FirstPerson => PlayerCamera.ThirdPerson,
            PlayerCamera.ThirdPerson => PlayerCamera.Watching,
            _ => PlayerCamera.FirstPerson,
        };
    }

    /// <summary>How far above a vehicle's weapon its gunner's view passes, and how far behind it the view is from.</summary>
    private const float GunnerViewHeight = 0.65f;
    private const float GunnerViewDistance = 4.5f;

    public Matrix4x4 FindViewMatrix()
    {
        if (FindScriptedView() is CameraView scripted)
        {
            return scripted.ToViewMatrix();
        }

        if (IsSeenFromOutside)
        {
            (Vector3 from, Vector3 at) = FindOutsideView();
            if (Camera == PlayerCamera.Watching && Vector3.Distance(_watchFrom, at) > 0.5f)
            {
                from = _watchFrom;
            }

            return Matrix4x4.CreateLookAt(from, at, Vector3.UnitY) * FindShake();
        }

        Vector3 eye = FindEye();
        return Matrix4x4.CreateLookAt(
            eye, eye + Vector3.Transform(-Vector3.UnitZ, Aim), Vector3.Transform(Vector3.UnitY, Aim)) * FindShake();
    }

    /// <summary>
    /// How far a hit has shaken the view right now, as a nudge to add after the view:
    /// nothing once the shake has died away. It comes from the damage response the
    /// level noted for the last hit, and is the view's own business: where shots go
    /// is not shaken.
    /// </summary>
    internal Matrix4x4 FindShake()
    {
        World world = clock.World;
        return IsActive
            ? FindShake(world.Hud.FindResponse()) * FindShake(world.Hud.FindFiring()) * FindScriptedShake()
            : Matrix4x4.Identity;
    }

    /// <summary>The shake a script is running, which is Halo's player effect. Each way it can move or turn has its own most.</summary>
    private Matrix4x4 FindScriptedShake()
    {
        (Vector3 move, Vector3 turn) = clock.World.Hud.FindEffectShake(clock.Blend);
        if (move == Vector3.Zero && turn == Vector3.Zero)
        {
            return Matrix4x4.Identity;
        }

        float phase = (clock.World.Tick + clock.Blend) * 1.3f;
        turn *= MathF.PI / 180;
        return Matrix4x4.CreateFromYawPitchRoll(Wobble(phase, 1) * turn.X, Wobble(phase, 2) * turn.Y, Wobble(phase, 3) * turn.Z)
            * Matrix4x4.CreateTranslation(Wobble(phase, 4) * move.X, Wobble(phase, 5) * move.Y, Wobble(phase, 6) * move.Z);
    }

    /// <summary>A wobble that never quite repeats, standing in for a random number, so that the same moment always looks the same.</summary>
    private static float Wobble(float phase, int which) =>
        MathF.Sin(phase * (1.7f + which * 0.93f) + which * 2.1f) * MathF.Sin(phase * (0.57f + which * 0.31f) + which);

    /// <summary>The shake of one response: the last hit, or the player's own last shot.</summary>
    private Matrix4x4 FindShake((DamageResponse Response, int Tick)? shown)
    {
        if (shown is not var (response, tick) || response.CameraShakeDuration <= 0)
        {
            return Matrix4x4.Identity;
        }

        float now = clock.World.Tick + clock.Blend;
        float left = 1 - (now - tick) / Math.Max(EngineInfo.ToTicks(response.CameraShakeDuration), 1);
        if (left <= 0 || now < tick)
        {
            return Matrix4x4.Identity;
        }

        // Three wobbles that never line up stand in for a random number, so the same moment always looks the same.
        float phase = (now - tick) * 1.3f;
        float turn = response.CameraShakeRandomRotation * (MathF.PI / 180) * left;
        float move = response.CameraShakeRandomTranslation * left;
        return Matrix4x4.CreateFromYawPitchRoll(Wobble(phase, 1) * turn, Wobble(phase, 2) * turn, Wobble(phase, 3) * turn)
            * Matrix4x4.CreateTranslation(Wobble(phase, 4) * move, Wobble(phase, 5) * move, 0);
    }

    /// <summary>How far above a biped's eyes the third-person view passes, and how far behind them it is from.</summary>
    private const float ThirdPersonHeight = 0.7f;
    private const float ThirdPersonDistance = 3.5f;

    /// <summary>Where the camera goes to see the player from behind, and what it looks at: their vehicle if they ride, or their head.</summary>
    private (Vector3 From, Vector3 At) FindOutsideView()
    {
        World world = clock.World;
        Vector3 back = Vector3.Transform(Vector3.UnitZ, Aim);
        Vector3 target = FindEye() + new Vector3(0, ThirdPersonHeight, 0);
        float distance = ThirdPersonDistance;
        if (IsRiding)
        {
            // From behind and above the vehicle, round whichever way the player looks. It steers towards that.
            Vector3 size = ((VehicleTag)world.Objects.GetDefinition(Vehicle)).Size;
            target = clock.GetTransform(Vehicle).Position + new Vector3(0, size.Y / 2 + 0.7f, 0);
            distance = size.Z * 1.3f + 2.5f;

            // A gunner looks along the vehicle's weapon, from nearer, so that what is in the middle of the view is what it points at.
            DatumHandle mounted = world.Bipeds.FindWeaponInUse(world.Bipeds.Get(Biped));
            if (!mounted.IsNone && mounted != world.Bipeds.Get(Biped).Weapon)
            {
                target = clock.GetTransform(mounted).Position + Vector3.Transform(new Vector3(0, GunnerViewHeight, 0), Aim);
                distance = GunnerViewDistance;
            }

        }

        // Not through a wall.
        if (RayCaster.Cast(world, target, back, distance + 0.3f, RayTarget.Scenery) is RayHit wall)
        {
            distance = Math.Max(wall.Distance - 0.3f, 0.5f);
        }

        return (target + back * distance, target);
    }

    /// <summary>
    /// What the player's arms are playing, for a biped that has arms holding a weapon that
    /// has clips for them, as in Halo. Null for any other, and the weapon is then drawn by
    /// itself as it always was.
    /// </summary>
    /// <returns>The arms' model, which the weapon's clips move, and what they are playing.</returns>
    internal (ModelTag Hands, Playing Playing)? FindFirstPerson()
    {
        World world = clock.World;
        if (Biped.IsNone || world.Bipeds.GetWeapon(Biped) is not var (data, tag)
            || world.Objects.GetDefinition(Biped) is not BipedTag { FirstPersonHands: { Slot.State: TagState.Loaded, Tag: ModelTag { HasSkeleton: true } hands } } body
            || tag.FirstPersonAnimations is not { Slot.State: TagState.Loaded, Tag: AnimationGraphTag graph }
            || hands.FindDataProblem() is not null || graph.FindDataProblem() is not null)
        {
            _weaponInHand = DatumHandle.None;
            return null;
        }

        float now = world.Tick + clock.Blend;
        BipedData biped = world.Bipeds.Get(Biped);
        if (biped.Weapon != _weaponInHand || now < _readyAt)
        {
            // It has just come to hand, or the level went back to before it did.
            (_weaponInHand, _readyAt) = (biped.Weapon, now);
        }

        const float PerSecond = EngineInfo.TicksPerSecond;
        float speed = biped.IsOnGround != 0 ? new Vector2(biped.Walking.X, biped.Walking.Z).Length() / Math.Max(body.RunSpeed, 0.01f) : 0;
        float sinceShot = data.LastShot == 0 ? -1 : (now - data.LastShot) / PerSecond;
        float reloaded = data.ReloadDone == 0 ? -1 : Math.Clamp(1 - (data.ReloadDone - now) / Math.Max(EngineInfo.ToTicks(tag.ReloadTime), 1), 0, 1);
        float sinceThrow = biped.NextGrenade == 0 ? -1 : (now - (biped.NextGrenade - EngineInfo.ToTicks(BipedSystem.SecondsBetweenGrenades))) / PerSecond;
        float sinceMelee = biped.MeleeStart == 0 || now >= biped.MeleeEnd ? -1 : (now - biped.MeleeStart) / PerSecond;
        Playing playing = Poser.FindFirstPersonPlaying(
            graph, new FirstPersonState(now / PerSecond, speed, sinceShot, reloaded, sinceThrow, (now - _readyAt) / PerSecond, sinceMelee));
        return playing.Graph is null ? null : (hands, playing);
    }

    /// <summary>Where to draw the weapon in the player's hands, with a kick when it fires and a dip as it reloads.</summary>
    internal (Vector3 Position, Quaternion Rotation) FindWeaponTransform()
    {
        Vector3 hand = BipedSystem.HandPosition;
        float tilt = 0;
        if (clock.World.Bipeds.GetWeapon(Biped) is var (data, tag))
        {
            float now = clock.World.Tick + clock.Blend;
            float sinceShot = now - data.LastShot;
            float kick = data.LastShot == 0 ? 0 : Math.Clamp(1 - sinceShot / 8, 0, 1);
            hand += new Vector3(0, kick * 0.006f, kick * 0.05f);
            tilt = kick * 0.03f;
            if (data.ReloadDone != 0)
            {
                float length = Math.Max(EngineInfo.ToTicks(tag.ReloadTime), 1);
                float done = Math.Clamp(1 - (data.ReloadDone - now) / length, 0, 1);
                float dip = Math.Min(1, 4 * Math.Min(done, 1 - done));
                hand += new Vector3(0, -0.16f * dip, 0.05f * dip);
                tilt -= 0.7f * dip;
            }
        }

        (Vector3 shove, Quaternion turn) = FindMeleeSwing();
        return (
            FindEye() + Vector3.Transform(hand + shove, Aim),
            Aim * turn * Quaternion.CreateFromAxisAngle(Vector3.UnitX, tilt));
    }

    /// <summary>
    /// How far a melee has thrown whatever is in the player's hands, seen from the
    /// eyes: out and across as the blow lands, then back. This stands in for a
    /// first-person melee clip on weapons that have none.
    /// </summary>
    internal (Vector3 Shove, Quaternion Turn) FindMeleeSwing()
    {
        if (Biped.IsNone)
        {
            return (Vector3.Zero, Quaternion.Identity);
        }

        BipedData biped = clock.World.Bipeds.Get(Biped);
        float now = clock.World.Tick + clock.Blend;
        if (biped.MeleeStart == 0 || now >= biped.MeleeEnd || biped.MeleeEnd <= biped.MeleeStart)
        {
            return (Vector3.Zero, Quaternion.Identity);
        }

        // Quickly out, and slowly back.
        float done = (now - biped.MeleeStart) / (biped.MeleeEnd - biped.MeleeStart);
        float swing = done < 0.25f ? MathF.Sin(done / 0.25f * MathF.PI / 2) : MathF.Cos((done - 0.25f) / 0.75f * MathF.PI / 2);
        return (new Vector3(-0.22f, 0.04f, -0.28f) * swing, Quaternion.CreateFromYawPitchRoll(0.9f * swing, -0.25f * swing, 0.5f * swing));
    }

    // ---- The display ----

    private const uint White = 0xE0FFFFFF;
    private const uint Shadow = 0x90000000;

    /// <summary>How long a line such as "Checkpoint saved" stays, and how long the objective does, in seconds. Each fades over its last second.</summary>
    private const float SecondsOfMessage = 3;
    private const float SecondsOfObjective = 7;

    // What the display last saw of the checkpoints, to notice a new one. Its own memory, like the arms'.
    private int _checkpointSeen = -1;
    private int _revertsSeen;
    private float _savedAt = float.NegativeInfinity;

    /// <summary>
    /// Draws the crosshair, health, shield and ammunition over the view, and what
    /// scripts have put there: markers, the timer, and help and objective text.
    /// Text is drawn even while a script has the display off, as in Halo.
    /// </summary>
    public void DrawDisplay(ImDrawListPtr lines, Vector2 position, Vector2 size)
    {
        if (!IsActive)
        {
            return;
        }

        DrawHud(lines, position, size);
        DrawCinematic(lines, position, size);
    }

    private void DrawHud(ImDrawListPtr lines, Vector2 position, Vector2 size)
    {
        Vector2 middle = position + size / 2;
        World world = clock.World;
        HudSystem hud = world.Hud;
        DrawText(lines, position, size);
        if (world.Cinematics.IsInProgress || FindScriptedView() is not null)
        {
            // A cutscene, or a view that is not the player's own, has no use for a crosshair.
            return;
        }

        if (Biped.IsNone)
        {
            Write(lines, "You died", middle - Ui.Size(0, 20), 0);
            return;
        }

        BipedData biped = world.Bipeds.Get(Biped);

        // An arrow at the edge a hit came from, as in Halo. A hit from nowhere in particular, such
        // as a fall, has no arrow, and reddens the top and bottom for a moment as every hit used to.
        float now = world.Tick + clock.Blend;
        int lastArrow = DrawHurtArrows(lines, position, size, now);

        // The flash of the damage response the level noted for the last hit, fading away.
        // Then the same for the player's own last shot, should its response have one.
        ReadOnlySpan<(DamageResponse Response, int Tick)?> flashes = [world.Hud.FindResponse(), world.Hud.FindFiring()];
        foreach ((DamageResponse Response, int Tick)? flash in flashes)
        {
            if (flash is var (response, hitTick) && response.ScreenFlashMaximumIntensity > 0)
            {
                float flashLeft = 1 - (now - hitTick) / Math.Max(EngineInfo.ToTicks(response.ScreenFlashDuration), 1);
                if (flashLeft > 0 && now >= hitTick)
                {
                    lines.AddRectFilled(position, position + size, ToColor(response.ScreenFlashColor, response.ScreenFlashMaximumIntensity * flashLeft));
                }
            }
        }
        float hurt = biped.LastHurt == 0 || biped.LastHurt <= lastArrow ? 0 : Math.Clamp(1 - (now - biped.LastHurt) / 25, 0, 1);
        if (hurt > 0)
        {
            uint red = ((uint)(hurt * 110) << 24) | 0x2020D0;
            const uint Clear = 0x002020D0;
            float edge = size.Y * 0.2f;
            Vector2 end = position + size;
            lines.AddRectFilledMultiColor(position, new Vector2(end.X, position.Y + edge), red, red, Clear, Clear);
            lines.AddRectFilledMultiColor(new Vector2(position.X, end.Y - edge), end, Clear, Clear, red, red);
        }

        if (!hud.IsShown)
        {
            return;
        }

        if (IsZoomed)
        {
            // Through a weapon's zoom, everything outside its glass is at half brightness, as Halo's scopes have
            // it, drawn before the rest of the display. Halo also blurs the view, which is not done here.
            float glass = Math.Min(size.X, size.Y) * 0.42f;
            float far = size.Length() / 2 + 2;
            lines.AddCircle(middle, (glass + far) / 2, 0x80000000, 128, far - glass);
            lines.AddCircle(middle, glass, 0xC0000000, 128, Ui.Size(3));
        }

        DrawNavpoints(lines, position, size);
        if (hud.IsCrosshairShown)
        {
            // Red while it is on an enemy closely enough for a shot to be helped all the way, as in Halo.
            uint cross = world.Player.IsAimFull ? 0xFF4040FF : White;
            lines.AddCircle(middle, Ui.Size(14), Shadow, 32, Ui.Size(3));
            lines.AddCircle(middle, Ui.Size(14), cross, 32, Ui.Size(1.5f));
            lines.AddCircleFilled(middle, Ui.Size(2), cross);
            if (IsZoomed)
            {
                // How much nearer the weapon's zoom makes things look.
                float times = world.Bipeds.FindMagnification(Biped);
                if (times != _zoomWritten)
                {
                    (_zoomWritten, _zoomText) = (times, times.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + "x");
                }

                Write(lines, _zoomText, middle + new Vector2(0, Ui.Size(24)), 0);
            }
        }

        var bar = new Vector2(Math.Min(Ui.Size(260), size.X * 0.5f), Ui.Size(12));
        Vector2 top = new(middle.X - bar.X / 2, position.Y + Ui.Size(18));
        (float mostHealth, float mostShield) = clock.World.Bipeds.FindVitality(Biped);
        float seconds = now / EngineInfo.TicksPerSecond;

        // As in Halo, the shield flashes while it is low, and the health while there is no shield left over it.
        float shieldFlash = Flash(HudPart.Shield, hud.IsShieldBlinking || (mostShield > 0 && biped.Shield < mostShield * LowShield), seconds);
        bool isHealthLow = mostShield > 0 ? biped.Shield <= 0 : biped.Health < mostHealth * 0.35f;
        float healthFlash = Flash(HudPart.Health, hud.IsHealthBlinking || isHealthLow, seconds);
        if (mostShield > 0 && hud.IsShieldShown)
        {
            DrawBar(top, bar, biped.Shield / mostShield, Mix(0xFFFFC860, 0xFFFFFFFF, shieldFlash), shieldFlash);
            top.Y += bar.Y + Ui.Size(5);
        }

        if (hud.IsHealthShown)
        {
            uint health = biped.Health < mostHealth * 0.35f ? 0xFF4040FF : 0xFF80E080;
            DrawBar(top, bar with { Y = Ui.Size(7) }, biped.Health / mostHealth, Mix(health, 0xFFFFFFFF, healthFlash), healthFlash);
            top.Y += Ui.Size(7 + 5);
        }

        // The flashlight's meter shows while it is on, and flashes when a quarter or less is left, as in Halo.
        float lightFlash = Flash(HudPart.Light, biped.IsLightOn != 0 && biped.LightUsed >= 0.75f, seconds);
        if (biped.IsLightOn != 0)
        {
            DrawBar(top, bar with { X = bar.X / 2, Y = Ui.Size(5) }, 1 - biped.LightUsed, Mix(0xFFA0F0FF, Alert, lightFlash), lightFlash);
            Write(lines, "Light", top + new Vector2(bar.X / 2 + Ui.Size(8), -Ui.Size(6)), -1, Fade(White, 0.7f), 0.8f);
            top.Y += Ui.Size(5 + 5);
        }

        if (biped.Camo > 0.02f)
        {
            Write(lines, string.Create(CultureInfo.InvariantCulture, $"Camouflage {biped.Camo * 100:0}%"),
                new Vector2(middle.X, top.Y + Ui.Size(2)), 0, Fade(0xFFFFC860, 0.5f + 0.5f * biped.Camo), 0.85f);
        }

        // How much more the vehicle they are in can take, if it can be destroyed at all.
        if (IsRiding && world.Objects.GetDefinition(Vehicle) is VehicleTag { Health: > 0 })
        {
            float left = world.Vehicles.FindHealth(Vehicle);
            DrawBar(top, bar with { Y = Ui.Size(5) }, left, left < 0.35f ? 0xFF4040FF : 0xFFC8C8C8);
        }

        Vector2 corner = position + size - Ui.Size(24, 30);
        bool isAmmoLow = false;
        string? warning = null;
        if (world.Bipeds.GetWeaponInUse(Biped) is var (weapon, weaponTag, _) && weaponTag.Magazine > 0)
        {
            // A weapon that needs no ammunition has none to count. The count flashes when the magazine is
            // nearly empty, and a word of warning shows with each flash, as Halo's "Reload" does.
            bool isReloading = weapon.ReloadDone != 0;
            isAmmoLow = !isReloading && weapon.Rounds <= weaponTag.Magazine * LowAmmo;

            warning = !isAmmoLow || weapon.Rounds > 0 ? null : weapon.SpareRounds > 0 ? "Reload" : "No ammunition";
            float ammoFlash = Flash(HudPart.Ammo, isAmmoLow, seconds);
            Write(lines, isReloading
                ? "Reloading"
                : weapon.Loaded > 0 ? string.Create(CultureInfo.InvariantCulture, $"+{weapon.Loaded}  {weapon.Rounds} / {weapon.SpareRounds}")
                : string.Create(CultureInfo.InvariantCulture, $"{weapon.Rounds} / {weapon.SpareRounds}"), corner, 1, Mix(White, Alert, ammoFlash));
            if (warning is not null && ammoFlash > 0)
            {
                Write(lines, warning, middle + Ui.Size(0, 44), 0, Fade(Alert, ammoFlash));
            }
        }

        if (!isAmmoLow)
        {
            Flash(HudPart.Ammo, false, seconds);
        }

        // A weapon with a battery shows how much of it is left, and says so when it is gone.
        if (world.Bipeds.GetWeaponInUse(Biped) is var (worn, wornTag, _) && wornTag.HasBattery)
        {
            Write(lines, string.Create(CultureInfo.InvariantCulture, $"{(1 - worn.Age) * 100:0}%"), corner, 1, worn.Age >= 0.9f ? Alert : White);
            if (worn.Age >= 1)
            {
                Write(lines, "No charge", middle + Ui.Size(0, 44), 0, Alert);
            }
        }

        // A weapon that heats up shows how hot it is, and says so while it is too hot to fire.
        if (world.Bipeds.GetWeaponInUse(Biped) is var (hot, hotTag, _) && hotTag.HeatsUp)
        {
            (float heat, bool isOverheated) = world.Bipeds.FindHeat(hot, hotTag);
            var meter = new Vector2(Ui.Size(110), Ui.Size(6));
            float share = heat / hotTag.OverheatedThreshold;
            DrawBar(corner - new Vector2(meter.X, Ui.Size(44)), meter, share, isOverheated || share > 0.8f ? Alert : 0xFF60C0FF);
            if (isOverheated)
            {
                Write(lines, "Overheated", middle + Ui.Size(0, 44), 0, Fade(Alert, 0.4f + 0.6f * FindFlash(seconds % SecondsOfPulse)));
            }
        }

        // A trigger that is charging shows how far it has got, and says when it is ready to let go.
        if (world.Bipeds.GetWeaponInUse(Biped) is var (held, heldTag, _)
            && (world.Bipeds.FindCharge(held, heldTag, 0) ?? world.Bipeds.FindCharge(held, heldTag, 1)) is float charge)
        {
            var meter = new Vector2(Ui.Size(110), Ui.Size(6));
            DrawBar(corner - new Vector2(meter.X, Ui.Size(56)), meter, charge, charge >= 1 ? 0xFF60FF90 : White);
            if (charge >= 1)
            {
                Write(lines, "Charged", middle + Ui.Size(0, 44), 0, Fade(0xFF60FF90, 0.4f + 0.6f * FindFlash(seconds % SecondsOfPulse)));
            }
        }

        // One grenade or none is shown in the warning color, as in Halo.
        Write(lines, string.Create(CultureInfo.InvariantCulture, $"Grenades {biped.Grenades}"), corner - Ui.Size(0, 26), 1, biped.Grenades <= 1 ? Alert : White);
        if (hud.IsMotionSensorShown)
        {
            DrawTracker(lines, position, size, now);
        }

        if (hud.IsTimerShown)
        {
            int timer = (hud.TimerTicks + EngineInfo.TicksPerSecond - 1) / EngineInfo.TicksPerSecond;
            // Where a script has put it, measured in from a corner as in Halo, or the top right as usual.
            (Vector2 place, int side) = hud.TimerPlace is var (x, y, from)
                ? from switch
                {
                    HudCorner.TopLeft => (new Vector2(Ui.Size(x), Ui.Size(y)), -1),
                    HudCorner.TopRight => (new Vector2(size.X - Ui.Size(x), Ui.Size(y)), 1),
                    HudCorner.BottomLeft => (new Vector2(Ui.Size(x), size.Y - Ui.Size(y)), -1),
                    HudCorner.BottomRight => (new Vector2(size.X - Ui.Size(x), size.Y - Ui.Size(y)), 1),
                    _ => (size / 2 + new Vector2(Ui.Size(x), Ui.Size(y)), 0),
                }
                : (new Vector2(size.X - Ui.Size(24), Ui.Size(18)), 1);
            Write(lines, string.Create(CultureInfo.InvariantCulture, $"{timer / 60}:{timer % 60:00}"),
                position + place, side, hud.IsTimerLow ? 0xFF4040FF : White, 1.6f);
        }

        // What the pick-up button would do, worked out by the level itself so that the two always agree.
        if (!hud.ActionWeapon.IsNone)
        {
            string found = FindName(hud.ActionWeapon);
            bool isSwap = !biped.Weapon.IsNone && !biped.SpareWeapon.IsNone;
            Write(lines, isSwap ? $"E: swap the {FindName(biped.Weapon)} for the {found}" : $"E: pick up the {found}",
                middle + Ui.Size(0, 70), 0);
        }
        else if (!hud.ActionVehicle.IsNone)
        {
            var vehicle = (VehicleTag)clock.World.Objects.GetDefinition(hud.ActionVehicle);
            int seat = hud.ActionSeat - 1;
            Write(lines, hud.ActionSeat switch
            {
                HudData.GetOut => "E: get out",
                HudData.TurnOver => "E: turn it back over",
                _ => (uint)seat >= (uint)vehicle.Seats.Count ? "E: get in" : vehicle.Seats[seat].Type switch
                {
                    VehicleSeatType.Driver => vehicle.VehicleType == VehicleType.HumanPlane ? "E: fly" : "E: drive",
                    VehicleSeatType.Gunner => "E: man the gun",
                    _ => "E: get in",
                },
            }, middle + Ui.Size(0, 70), 0);
        }

        else if (!hud.ActionDevice.IsNone)
        {
            Write(lines, $"E: use the {FindName(hud.ActionDevice)}", middle + Ui.Size(0, 70), 0);
        }

        void DrawBar(Vector2 start, Vector2 barSize, float full, uint color, float flash = 0)
        {
            // While it flashes its outline lights up too, so that an empty bar can still be seen to flash.
            lines.AddRectFilled(start - Ui.Size(1, 1), start + barSize + Ui.Size(1, 1), Mix(Shadow, 0xC0FFFFFF, flash), Ui.Size(3));
            lines.AddRectFilled(start, start + barSize with { X = barSize.X * Math.Clamp(full, 0, 1) }, color, Ui.Size(3));
        }
    }

    // ---- Flashing ----

    /// <summary>The parts of the display that flash, each from the moment it began to.</summary>
    private enum HudPart
    {
        Shield,
        Health,
        Ammo,
        Tracker,
        Light,
    }

    private const uint Alert = 0xFF4040FF;

    /// <summary>Below this much of its shield, the shield bar flashes. Halo's is a quarter too.</summary>
    private const float LowShield = 0.25f;

    /// <summary>With this much of a magazine or less, the count flashes.</summary>
    private const float LowAmmo = 0.25f;

    /// <summary>A flash is three pulses and then a rest, over and over, as in Halo: how long each pulse is, and the whole round.</summary>
    internal const float SecondsOfPulse = 0.45f;
    internal const float SecondsOfFlashRound = 3;
    private const int PulsesInARound = 3;

    // When each part began to flash, in seconds of the level's time, or NaN while it is not. The display's own memory.
    private readonly float[] _flashStart = [float.NaN, float.NaN, float.NaN, float.NaN, float.NaN];

    /// <summary>How bright a flashing part is right now, from 0 to 1. A part starts its first pulse the moment it begins to flash.</summary>
    private float Flash(HudPart part, bool isOn, float seconds)
    {
        ref float start = ref _flashStart[(int)part];
        if (!isOn)
        {
            start = float.NaN;
            return 0;
        }

        if (float.IsNaN(start) || seconds < start)
        {
            // It has just begun, or the level went back to before it did.
            start = seconds;
        }

        return FindFlash(seconds - start);
    }

    /// <summary>How bright a flash is this long after it began: half a sine wave for each pulse, then nothing until the next round.</summary>
    internal static float FindFlash(float secondsSinceStart)
    {
        float into = secondsSinceStart % SecondsOfFlashRound;
        return into < SecondsOfPulse * PulsesInARound ? MathF.Sin(MathF.PI * (into % SecondsOfPulse / SecondsOfPulse)) : 0;
    }

    /// <summary>A color part of the way from one to another, opacity included.</summary>
    private static uint Mix(uint from, uint to, float amount)
    {
        amount = Math.Clamp(amount, 0, 1);
        uint mixed = 0;
        for (int shift = 0; shift < 32; shift += 8)
        {
            float a = (from >> shift) & 0xFF;
            float b = (to >> shift) & 0xFF;
            mixed |= (uint)(a + (b - a) * amount) << shift;
        }

        return mixed;
    }

    // ---- Where a hit came from ----

    /// <summary>How long an arrow shows after a hit, in seconds. Halo's shows for a second too. Ours fades over its last quarter.</summary>
    private const float SecondsOfArrow = 1;

    /// <summary>Draws an arrow at each edge the player was hit from in the last second.</summary>
    /// <returns>The tick of the latest hit that has an arrow, or 0.</returns>
    private int DrawHurtArrows(ImDrawListPtr lines, Vector2 position, Vector2 size, float now)
    {
        HudSystem hud = clock.World.Hud;
        Vector2 middle = position + size / 2;
        float inset = Ui.Size(18);
        float half = Ui.Size(42);
        float deep = Ui.Size(20);
        int latest = 0;
        foreach (HurtEdge edge in Enum.GetValues<HurtEdge>())
        {
            int tick = hud.FindHurtTick(edge);
            latest = Math.Max(latest, tick);
            float left = SecondsOfArrow - (now - tick) / EngineInfo.TicksPerSecond;
            if (tick == 0 || left <= 0 || now < tick)
            {
                continue;
            }

            // Each points out of the screen, towards whoever did it.
            (Vector2 tip, Vector2 along) = edge switch
            {
                HurtEdge.Front => (new Vector2(middle.X, position.Y + inset), Vector2.UnitX),
                HurtEdge.Back => (new Vector2(middle.X, position.Y + size.Y - inset), -Vector2.UnitX),
                HurtEdge.Left => (new Vector2(position.X + inset, middle.Y), -Vector2.UnitY),
                _ => (new Vector2(position.X + size.X - inset, middle.Y), Vector2.UnitY),
            };
            Vector2 inward = Vector2.Normalize(middle - tip);
            uint color = Fade(0xC82020E0, left / 0.25f);
            lines.AddTriangleFilled(tip, tip + inward * deep + along * half, tip + inward * deep - along * half, color);
        }

        return latest;
    }

    // ---- The motion tracker ----

    /// <summary>How often the tracker looks again, in ticks, and how many looks it remembers for the fading dots. Halo's looks twice a second and remembers ten.</summary>
    private const int TicksPerLook = EngineInfo.TicksPerSecond / 2;
    private const int Looks = 10;

    /// <summary>How long between sweeps, and how long one takes to cross the tracker, in seconds.</summary>
    private const float SecondsBetweenSweeps = 2.1f;
    private const float SecondsOfSweep = 0.7f;

    // What the tracker saw at each of its last few looks, newest first. The display's own memory: after
    // the level goes back, it is empty until the next look.
    private readonly Blip[] _blips = new Blip[Looks * MotionTracker.MaxBlips];
    private readonly int[] _blipCounts = new int[Looks];
    private int _lookedAt = int.MinValue;
    private DatumHandle _lookedFrom;

    /// <summary>
    /// Draws the motion tracker in the bottom left corner: the player in the middle,
    /// facing up, with a dot for everyone near who is moving, firing or throwing.
    /// Nearer dots are pushed outward, as in Halo, so that a close fight is not a
    /// knot in the middle.
    /// </summary>
    private void DrawTracker(ImDrawListPtr lines, Vector2 position, Vector2 size, float now)
    {
        World world = clock.World;
        int look = world.Tick / TicksPerLook;
        if (look < _lookedAt || look - _lookedAt >= Looks || Biped != _lookedFrom)
        {
            Array.Clear(_blipCounts);
        }

        if (look != _lookedAt || Biped != _lookedFrom)
        {
            // Everything moves one look older, and the newest goes in at the front.
            int shift = Math.Clamp(look - _lookedAt, 1, Looks);
            Array.Copy(_blips, 0, _blips, shift * MotionTracker.MaxBlips, (Looks - shift) * MotionTracker.MaxBlips);
            Array.Copy(_blipCounts, 0, _blipCounts, shift, Looks - shift);
            Array.Clear(_blipCounts, 0, shift);
            _blipCounts[0] = MotionTracker.FindBlips(world, Biped, _blips.AsSpan(0, MotionTracker.MaxBlips));
            (_lookedAt, _lookedFrom) = (look, Biped);
        }

        float radius = Ui.Size(62);
        var middle = new Vector2(position.X + Ui.Size(24) + radius, position.Y + size.Y - Ui.Size(58) - radius);
        float seconds = now / EngineInfo.TicksPerSecond;
        float flash = Flash(HudPart.Tracker, world.Hud.IsMotionSensorBlinking, seconds);
        lines.AddCircleFilled(middle, radius, 0x60201810, 48);
        lines.AddCircle(middle, radius / 2, 0x30FFC860, 48, Ui.Size(1));
        lines.AddCircle(middle, radius, Mix(0xB0FFC860, 0xFFFFFFFF, flash), 48, Ui.Size(1.5f + 2 * flash));

        // A ring that spreads from the middle every couple of seconds.
        float sweep = seconds % SecondsBetweenSweeps / SecondsOfSweep;
        if (sweep < 1)
        {
            lines.AddCircle(middle, radius * sweep, Fade(0x70FFC860, 1 - sweep), 48, Ui.Size(1.5f));
        }

        float range = world.Level.Globals.MotionSensorRange;
        Vector3 from = clock.GetTransform(Biped).Position;
        Vector3 ahead = Vector3.Transform(-Vector3.UnitZ, Quaternion.CreateFromYawPitchRoll(AimYaw, 0, 0));
        var right = new Vector3(-ahead.Z, 0, ahead.X);
        for (int age = Looks - 1; age >= 0; age--)
        {
            // The newest look is drawn last and brightest. The older ones are the echoes behind it.
            float fresh = 1 - age / (float)Looks;
            foreach (ref readonly Blip blip in _blips.AsSpan(age * MotionTracker.MaxBlips, _blipCounts[age]))
            {
                Vector3 away = blip.Position - from;
                float distance = new Vector2(away.X, away.Z).Length();
                if (distance > range)
                {
                    continue;
                }

                float out_ = distance < 0.01f ? 0 : radius * MathF.Pow(distance / range, 0.7f) / distance;
                Vector2 at = middle + new Vector2(Vector3.Dot(away, right), -Vector3.Dot(away, ahead)) * out_;
                uint color = Fade(blip.IsEnemy ? Alert : 0xFFFFC860, age == 0 ? 1 : fresh * fresh * 0.45f);
                lines.AddCircleFilled(at, Ui.Size(blip.IsVehicle ? 6 : 3.5f) * (age == 0 ? 1 : 0.7f), color, 12);
            }
        }

        // The player.
        lines.AddCircleFilled(middle, Ui.Size(3), White, 12);
    }

    /// <summary>How long the bars take to slide in or out, and how long the hint to skip shows, in seconds.</summary>
    private const float SecondsOfBars = 0.5f;
    private const float SecondsOfSkipHint = 4;
    private const float SecondsToFadeBack = 0.5f;

    /// <summary>How much of the screen's height each bar covers.</summary>
    private const float BarHeight = 0.12f;

    /// <summary>
    /// Draws what scripts put over the picture for a cutscene: a fade, the bars at
    /// the top and bottom, and titles. While a cutscene is being skipped the
    /// screen is black, and the picture fades back once it is over.
    /// </summary>
    private void DrawCinematic(ImDrawListPtr lines, Vector2 position, Vector2 size)
    {
        World world = clock.World;
        CinematicSystem cinematics = world.Cinematics;
        float now = world.Tick + clock.Blend;
        Vector2 end = position + size;
        (float fade, TagColor color) = cinematics.FindFade(now);
        if (fade > 0)
        {
            lines.AddRectFilled(position, end, ToColor(color, fade));
        }

        (bool isShown, int since) = cinematics.Letterbox;
        float slid = Math.Clamp((now - since) / (SecondsOfBars * EngineInfo.TicksPerSecond), 0, 1);
        float bars = (isShown ? slid : since == 0 ? 0 : 1 - slid) * BarHeight * size.Y;
        if (bars > 0)
        {
            lines.AddRectFilled(position, new Vector2(end.X, position.Y + bars), 0xFF000000);
            lines.AddRectFilled(new Vector2(position.X, end.Y - bars), end, 0xFF000000);
        }

        TagBlock<CutsceneTitle> titles = world.Level.Scenario.CutsceneTitles;
        foreach (ref readonly TitleData shown in cinematics.Titles)
        {
            if (shown.Title <= 0 || shown.Title > titles.Count)
            {
                continue;
            }

            CutsceneTitle title = titles[shown.Title - 1];
            float seconds = (now - shown.Start) / EngineInfo.TicksPerSecond;
            float left = title.FadeInTime + title.UpTime + title.FadeOutTime - seconds;
            if (seconds < 0 || left <= 0)
            {
                continue;
            }

            float opacity = Math.Min(
                title.FadeInTime > 0 ? Math.Clamp(seconds / title.FadeInTime, 0, 1) : 1,
                title.FadeOutTime > 0 ? Math.Clamp(left / title.FadeOutTime, 0, 1) : 1);
            int align = title.Justification switch { TitleJustification.Left => -1, TitleJustification.Right => 1, _ => 0 };
            Write(
                lines, title.Text, position + size * new Vector2(title.Across, title.Down), align,
                ToColor(title.TextColor, opacity), title.TextScale, ToColor(title.ShadowColor, opacity * 0.6f));
        }

        float sinceStart = (now - cinematics.Start) / EngineInfo.TicksPerSecond;
        if (cinematics.IsInProgress && !clock.IsSkipping && sinceStart < SecondsOfSkipHint)
        {
            Write(lines, "Enter: skip", end - Ui.Size(24, 30), 1, Fade(0x90FFFFFF, SecondsOfSkipHint - sinceStart), 0.9f);
        }

        if (clock.IsSkipping)
        {
            lines.AddRectFilled(position, end, 0xFF000000);
            Write(lines, "Skipping", end - Ui.Size(24, 30), 1, 0x90FFFFFF, 0.9f);
        }
        else if (clock.SecondsSinceSkip < SecondsToFadeBack)
        {
            lines.AddRectFilled(position, end, ToColor(default, 1 - clock.SecondsSinceSkip / SecondsToFadeBack));
        }
    }

    private static uint ToColor(TagColor color, float opacity) =>
        (uint)(Math.Clamp(opacity, 0, 1) * 255) << 24 | (uint)(Math.Clamp(color.Blue, 0, 1) * 255) << 16
        | (uint)(Math.Clamp(color.Green, 0, 1) * 255) << 8 | (uint)(Math.Clamp(color.Red, 0, 1) * 255);

    /// <summary>The lines down the left, and the help text: a new checkpoint, the objective, and whatever a script is showing.</summary>
    private void DrawText(ImDrawListPtr lines, Vector2 position, Vector2 size)
    {
        World world = clock.World;
        HudSystem hud = world.Hud;
        float played = (world.Saves.Played + clock.Blend) / EngineInfo.TicksPerSecond;

        // A checkpoint with another tick is a new one, unless the level just went back to the one before.
        int checkpoint = world.Saves.HasCheckpoint ? world.Saves.CheckpointTick : -1;
        if (checkpoint != _checkpointSeen)
        {
            _savedAt = checkpoint >= 0 && world.Saves.Reverts == _revertsSeen ? played : float.NegativeInfinity;
            _checkpointSeen = checkpoint;
        }

        _revertsSeen = world.Saves.Reverts;
        Vector2 left = position + Ui.Size(24, 60);
        float sinceSave = played - _savedAt;
        if (sinceSave >= 0 && sinceSave < SecondsOfMessage)
        {
            Write(lines, "Checkpoint saved", left, -1, Fade(White, SecondsOfMessage - sinceSave));
        }

        float sinceObjective = (world.Tick + clock.Blend - hud.ObjectiveStart) / EngineInfo.TicksPerSecond;
        if (hud.Objective is string objective && sinceObjective < SecondsOfObjective)
        {
            Write(lines, objective, left + Ui.Size(0, 26), -1, Fade(0xFF80E0FF, SecondsOfObjective - sinceObjective), 1.3f);
        }

        if (hud.HelpText is string help && hud.IsHelpLit)
        {
            Write(lines, help, position + new Vector2(size.X / 2, size.Y * 0.72f), 0, White, 1.2f);
        }
    }

    /// <summary>
    /// Draws each marker over the place it points to, with how far away that is.
    /// One that is off the screen, or behind, sits at the edge and points the way to turn.
    /// </summary>
    private void DrawNavpoints(ImDrawListPtr lines, Vector2 position, Vector2 size)
    {
        World world = clock.World;
        Matrix4x4 view = FindViewMatrix();
        Matrix4x4 projection = FlyCamera.GetProjection(size.X / size.Y).ToNumerics();
        Vector2 middle = position + size / 2;
        foreach (ref readonly NavpointData navpoint in world.Hud.Navpoints)
        {
            if (navpoint.IsUsed == 0 || world.Hud.FindPlace(navpoint) is not Vector3 place)
            {
                continue;
            }

            if (navpoint.Flag < 0)
            {
                // Follow the object smoothly between ticks, as everything else that is drawn does.
                place = clock.GetTransform(navpoint.Object).Position + new Vector3(0, navpoint.Offset, 0);
            }

            TagColor tint = world.Level.Navpoints[Math.Clamp(navpoint.Kind, 0, world.Level.Navpoints.Length - 1)];
            uint color = 0xF0000000 | (uint)(tint.Blue * 255) << 16 | (uint)(tint.Green * 255) << 8 | (uint)(tint.Red * 255);
            Vector3 seen = Vector3.Transform(place, view);
            Vector4 clip = Vector4.Transform(new Vector4(seen, 1), projection);
            Vector2 onScreen = clip.W > 0.01f ? new Vector2(clip.X, -clip.Y) / clip.W : new Vector2(2, 2);
            if (MathF.Abs(onScreen.X) < 0.85f && MathF.Abs(onScreen.Y) < 0.85f)
            {
                Vector2 tip = middle + onScreen * size / 2 - Ui.Size(0, 6);
                DrawArrow(tip, Vector2.UnitY);
                Write(lines, string.Create(CultureInfo.InvariantCulture, $"{seen.Length():F0} m"), tip - Ui.Size(0, 40), 0, color);
            }
            else
            {
                // Straight behind gives no way to turn, so it points down.
                var way = new Vector2(seen.X, -seen.Y);
                way = way.LengthSquared() > 1e-6f ? Vector2.Normalize(way) : Vector2.UnitY;
                DrawArrow(middle + way * size * 0.43f, way);
            }

            void DrawArrow(Vector2 tip, Vector2 pointing)
            {
                var across = new Vector2(-pointing.Y, pointing.X);
                Vector2 back = tip - pointing * Ui.Size(18);
                lines.AddTriangleFilled(back + across * Ui.Size(11), back - across * Ui.Size(11), tip + pointing * Ui.Size(2), Shadow);
                lines.AddTriangleFilled(back + across * Ui.Size(9), back - across * Ui.Size(9), tip, color);
            }
        }
    }

    /// <summary>What to call an object on the screen: the name of its tag's file.</summary>
    private string FindName(DatumHandle handle)
    {
        World world = clock.World;
        string path = world.Level.Definitions[world.Objects.Get(handle).Definition].Path;
        return Path.GetFileNameWithoutExtension(path).Replace('_', ' ');
    }

    /// <summary>A color with its opacity scaled down over the last second it has left.</summary>
    private static uint Fade(uint color, float secondsLeft) =>
        (color & 0x00FFFFFF) | (uint)((color >> 24) * Math.Clamp(secondsLeft, 0, 1)) << 24;

    /// <param name="align">-1 to start at the point, 0 to center on it, 1 to end at it.</param>
    /// <param name="shadow">The color behind it, or 0 for black at half the text's opacity.</param>
    private static unsafe void Write(
        ImDrawListPtr lines, string text, Vector2 at, int align, uint color = White, float scale = 1, uint shadow = 0)
    {
        // The game's own size, so that how the editors look changes nothing here.
        float size = Ui.Size(Theme.GameTextSize) * scale;
        float width = ImGui.CalcTextSize(text).X * size / ImGui.GetFontSize();
        at.X -= align == 0 ? width / 2 : align > 0 ? width : 0;
        lines.AddText(ImGui.GetFont(), size, at + Vector2.One * Math.Max(scale, 1), shadow != 0 ? shadow : (color & 0xFF000000) >> 1 & 0xFF000000, text);
        lines.AddText(ImGui.GetFont(), size, at, color, text);
    }

    /// <summary>Looks where the biped is looking whenever it is a different one, such as after coming back.</summary>
    private void FollowBiped()
    {
        if (_biped != Biped && !Biped.IsNone)
        {
            BipedData data = clock.World.Bipeds.Get(Biped);
            (float kickYaw, float kickPitch) = clock.World.Player.AimKick;
            (_yaw, _pitch) = (data.Yaw - kickYaw, data.Pitch - kickPitch);
            _biped = Biped;
        }
    }
}
