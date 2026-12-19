using System.Globalization;
using System.Numerics;
using Engine.Core.Editor;
using Engine.Core.Objects;
using Engine.Core.Simulation;
using Engine.Core.Tags;
using Hexa.NET.ImGui;

namespace Engine.Core.Rendering;

/// <summary>
/// Playing as a biped: turns the mouse and keyboard into input for the simulation,
/// and shows the world through its eyes. Game and Builder share it, so playing
/// feels the same in both.
/// </summary>
public sealed class PlayerView(WorldClock clock)
{
    private const float LookSpeed = 0.0022f;
    private const float HighestLook = MathF.PI / 2 - 0.01f;

    private static readonly (ImGuiKey Key, PlayerButtons Button)[] Keys =
    [
        (ImGuiKey.Space, PlayerButtons.Jump),
        (ImGuiKey.R, PlayerButtons.Reload),
        (ImGuiKey.G, PlayerButtons.Grenade),
        (ImGuiKey.Q, PlayerButtons.SwapWeapon),
        (ImGuiKey.E, PlayerButtons.PickUp),
    ];

    private DatumHandle _biped;
    private float _yaw;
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
        "WASD move, Space jumps, left mouse fires, right mouse or G throws a grenade, R reloads, Q swaps weapon, E picks one up.";

    /// <summary>True while someone is playing.</summary>
    public bool IsActive { get; private set; }

    /// <summary>The biped being played, or none while waiting to come back.</summary>
    public DatumHandle Biped => IsActive ? clock.World.Player.Biped : DatumHandle.None;

    /// <summary>Which way the player is looking. This is ahead of the simulation, so looking around never lags.</summary>
    public Quaternion Aim => Quaternion.CreateFromYawPitchRoll(_yaw, _pitch, 0);

    /// <summary>Starts playing as the biped the player controls. Returns false if there isn't one.</summary>
    public bool Enter()
    {
        IsActive = !clock.World.Player.Biped.IsNone;
        _biped = DatumHandle.None;
        FollowBiped();
        return IsActive;
    }

    public void Leave()
    {
        IsActive = false;
        _held = _tapped = PlayerButtons.None;
        _move = Vector2.Zero;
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
        _yaw -= look.X * LookSpeed;
        _pitch = Math.Clamp(_pitch - look.Y * LookSpeed, -HighestLook, HighestLook);
        _move = new Vector2(Axis(ImGuiKey.D, ImGuiKey.A), Axis(ImGuiKey.W, ImGuiKey.S));
        PlayerButtons now = PlayerButtons.None;
        foreach ((ImGuiKey key, PlayerButtons button) in Keys)
        {
            now |= ImGui.IsKeyDown(key) ? button : PlayerButtons.None;
        }

        now |= ImGui.IsMouseDown(ImGuiMouseButton.Left) ? PlayerButtons.Fire : PlayerButtons.None;
        now |= ImGui.IsMouseDown(ImGuiMouseButton.Right) ? PlayerButtons.Grenade : PlayerButtons.None;
        _tapped |= now | (ImGui.GetIO().MouseWheel != 0 ? PlayerButtons.SwapWeapon : PlayerButtons.None);
        _held = now;

        static float Axis(ImGuiKey positive, ImGuiKey negative) =>
            (ImGui.IsKeyDown(positive) ? 1 : 0) - (ImGui.IsKeyDown(negative) ? 1 : 0);
    }

    /// <summary>What the player is doing this tick. Pass this to <see cref="WorldClock.Advance"/>.</summary>
    public PlayerInput TakeInput()
    {
        PlayerInput input = PlayerInput.From(_move, _yaw, _pitch, _held | _tapped);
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
            _eye = clock.GetTransform(Biped).Position + new Vector3(0, BipedSystem.EyeOffset(tag), 0);
        }

        return _eye;
    }

    public Matrix4x4 FindViewMatrix()
    {
        Vector3 eye = FindEye();
        return Matrix4x4.CreateLookAt(
            eye, eye + Vector3.Transform(-Vector3.UnitZ, Aim), Vector3.Transform(Vector3.UnitY, Aim));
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
        float speed = biped.IsOnGround != 0 ? new Vector2(biped.Velocity.X, biped.Velocity.Z).Length() / Math.Max(body.RunSpeed, 0.01f) : 0;
        float sinceShot = data.NextShot == 0 ? -1 : (now - (data.NextShot - Math.Max(EngineInfo.ToTicks(1 / tag.ShotsPerSecond), 1))) / PerSecond;
        float reloaded = data.ReloadDone == 0 ? -1 : Math.Clamp(1 - (data.ReloadDone - now) / Math.Max(EngineInfo.ToTicks(tag.ReloadTime), 1), 0, 1);
        float sinceThrow = biped.NextGrenade == 0 ? -1 : (now - (biped.NextGrenade - EngineInfo.ToTicks(BipedSystem.SecondsBetweenGrenades))) / PerSecond;
        Playing playing = Poser.FindFirstPersonPlaying(
            graph, new FirstPersonState(now / PerSecond, speed, sinceShot, reloaded, sinceThrow, (now - _readyAt) / PerSecond));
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
            float sinceShot = now - (data.NextShot - Math.Max(EngineInfo.ToTicks(1 / tag.ShotsPerSecond), 1));
            float kick = data.NextShot == 0 ? 0 : Math.Clamp(1 - sinceShot / 8, 0, 1);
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

        return (
            FindEye() + Vector3.Transform(hand, Aim),
            Aim * Quaternion.CreateFromAxisAngle(Vector3.UnitX, tilt));
    }

    // ---- The display ----

    /// <summary>Draws the crosshair, health, shield and ammunition over the view.</summary>
    public void DrawDisplay(ImDrawListPtr lines, Vector2 position, Vector2 size)
    {
        const uint White = 0xE0FFFFFF;
        const uint Shadow = 0x90000000;
        if (!IsActive)
        {
            return;
        }

        Vector2 middle = position + size / 2;
        World world = clock.World;
        if (Biped.IsNone)
        {
            Write("You died", middle - Ui.Size(0, 20), centered: true);
            return;
        }

        BipedData biped = world.Bipeds.Get(Biped);
        var tag = (BipedTag)world.Objects.GetDefinition(Biped);

        // A red edge for a moment after being hurt.
        float hurt = biped.LastHurt == 0 ? 0 : Math.Clamp(1 - (world.Tick + clock.Blend - biped.LastHurt) / 25, 0, 1);
        if (hurt > 0)
        {
            uint red = ((uint)(hurt * 110) << 24) | 0x2020D0;
            const uint Clear = 0x002020D0;
            float edge = size.Y * 0.2f;
            Vector2 end = position + size;
            lines.AddRectFilledMultiColor(position, new Vector2(end.X, position.Y + edge), red, red, Clear, Clear);
            lines.AddRectFilledMultiColor(new Vector2(position.X, end.Y - edge), end, Clear, Clear, red, red);
        }

        lines.AddCircle(middle, Ui.Size(14), Shadow, 32, Ui.Size(3));
        lines.AddCircle(middle, Ui.Size(14), White, 32, Ui.Size(1.5f));
        lines.AddCircleFilled(middle, Ui.Size(2), White);

        var bar = new Vector2(Math.Min(Ui.Size(260), size.X * 0.5f), Ui.Size(12));
        Vector2 top = new(middle.X - bar.X / 2, position.Y + Ui.Size(18));
        (float mostHealth, float mostShield) = clock.World.Bipeds.FindVitality(Biped);
        if (mostShield > 0)
        {
            DrawBar(top, bar, biped.Shield / mostShield, 0xFFFFC860);
            top.Y += bar.Y + Ui.Size(5);
        }

        DrawBar(top, bar with { Y = Ui.Size(7) }, biped.Health / mostHealth, biped.Health < mostHealth * 0.35f ? 0xFF4040FF : 0xFF80E080);

        Vector2 corner = position + size - Ui.Size(24, 30);
        if (world.Bipeds.GetWeapon(Biped) is var (weapon, _))
        {
            Write(weapon.ReloadDone != 0
                ? "Reloading"
                : string.Create(CultureInfo.InvariantCulture, $"{weapon.Rounds} / {weapon.SpareRounds}"), corner, alignRight: true);
        }

        Write(string.Create(CultureInfo.InvariantCulture, $"Grenades {biped.Grenades}"), corner - Ui.Size(0, 26), alignRight: true);

        void DrawBar(Vector2 start, Vector2 barSize, float full, uint color)
        {
            lines.AddRectFilled(start - Ui.Size(1, 1), start + barSize + Ui.Size(1, 1), Shadow, Ui.Size(3));
            lines.AddRectFilled(start, start + barSize with { X = barSize.X * Math.Clamp(full, 0, 1) }, color, Ui.Size(3));
        }

        void Write(string text, Vector2 at, bool centered = false, bool alignRight = false)
        {
            float width = ImGui.CalcTextSize(text).X;
            at.X -= centered ? width / 2 : alignRight ? width : 0;
            lines.AddText(at + Vector2.One, Shadow | 0xF0000000, text);
            lines.AddText(at, White, text);
        }
    }

    /// <summary>Looks where the biped is looking whenever it is a different one, such as after coming back.</summary>
    private void FollowBiped()
    {
        if (_biped != Biped && !Biped.IsNone)
        {
            BipedData data = clock.World.Bipeds.Get(Biped);
            (_yaw, _pitch) = (data.Yaw, data.Pitch);
            _biped = Biped;
        }
    }
}
