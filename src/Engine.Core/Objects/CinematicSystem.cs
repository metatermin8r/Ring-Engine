using System.Numerics;
using Engine.Core.Simulation;
using Engine.Core.Tags;

namespace Engine.Core.Objects;

/// <summary>Where a camera is, which way it looks and how much it sees.</summary>
/// <param name="Rotation">Turns a camera that looks along negative Z, with Y up, to look the way this one does.</param>
/// <param name="FieldOfView">How much it sees from top to bottom, in radians.</param>
public readonly record struct CameraView(Vector3 Position, Quaternion Rotation, float FieldOfView)
{
    /// <summary>How much the game and its editors see from top to bottom, in radians, when nothing says otherwise.</summary>
    public const float UsualFieldOfView = MathF.PI / 3;

    public Matrix4x4 ToViewMatrix() => Matrix4x4.CreateLookAt(
        Position, Position + Vector3.Transform(-Vector3.UnitZ, Rotation), Vector3.Transform(Vector3.UnitY, Rotation));

    /// <summary>The view part of the way from one to another.</summary>
    public static CameraView Blend(in CameraView from, in CameraView to, float amount) => new(
        Vector3.Lerp(from.Position, to.Position, amount),
        Quaternion.Slerp(from.Rotation, to.Rotation, amount),
        float.Lerp(from.FieldOfView, to.FieldOfView, amount));
}

/// <summary>What the scripted camera is looking from.</summary>
public enum CameraKind
{
    /// <summary>No script has put it anywhere yet, so it sees what the player sees.</summary>
    None,

    /// <summary>One of the level's camera points.</summary>
    Point,

    /// <summary>The eyes of a unit.</summary>
    FirstPerson,
}

/// <summary>Which way the screen is fading.</summary>
public enum FadeKind
{
    None,

    /// <summary>From a color to the picture.</summary>
    In,

    /// <summary>From the picture to a color, where it stays.</summary>
    Out,
}

/// <summary>
/// What scripts have asked of the camera and the screen for a cutscene. It is here
/// so that a checkpoint taken part way through one brings it back as it was. All
/// times are ticks. How any of it is drawn is not here.
/// </summary>
public struct CinematicData
{
    /// <summary>1 between cinematic_start and cinematic_stop, and the tick it began.</summary>
    public int IsInProgress;
    public int Start;

    /// <summary>1 while a script has the camera.</summary>
    public int IsCameraScripted;

    /// <summary>1 while the player's controls do nothing but look around, and 1 while looking around is off too.</summary>
    public int IsInputOff;
    public int IsLookOff;

    /// <summary>Whether the bars at the top and bottom are wanted, and the tick that last changed.</summary>
    public int IsLetterboxShown;
    public int LetterboxStart;

    public CameraKind Camera;

    /// <summary>Which of the level's camera points, for a camera at one.</summary>
    public int Point;

    /// <summary>The object a camera point is measured from, or the unit whose eyes the camera is at. None for a point in the level.</summary>
    public DatumHandle Object;

    /// <summary>Where the camera was when it was last sent somewhere, and whether it was anywhere.</summary>
    public int HasFrom;
    public FramedPosition FromPosition;
    public Quaternion FromRotation;
    public float FromFieldOfView;

    /// <summary>The ticks the move began, and will end.</summary>
    public int MoveStart;
    public int MoveEnd;

    public FadeKind Fade;
    public TagColor FadeColor;
    public int FadeStart;
    public int FadeEnd;
}

/// <summary>A title that a script has put on the screen.</summary>
public struct TitleData
{
    /// <summary>One more than the title's place in the scenario, or 0 for none.</summary>
    public int Title;

    /// <summary>The tick it starts to appear, which can be a while off.</summary>
    public int Start;
}

/// <summary>
/// Keeps what scripts ask of the camera and the screen during a cutscene: where
/// the camera is and where it is going, fades, the bars at the top and bottom,
/// titles, and whether the player's controls work. Cutscenes run in the live
/// level, as in Halo, so everything else carries on as usual. Drawing any of
/// this is for whoever shows the level.
/// </summary>
public sealed class CinematicSystem
{
    private readonly World _world;

    internal CinematicSystem(World world) => _world = world;

    private ref CinematicData Data => ref _world.State.Cinematic;

    /// <summary>True between cinematic_start and cinematic_stop.</summary>
    public bool IsInProgress => Data.IsInProgress != 0;

    /// <summary>The tick the cutscene began.</summary>
    public int Start => Data.Start;

    /// <summary>True while a script has the camera.</summary>
    public bool IsCameraScripted => Data.IsCameraScripted != 0;

    /// <summary>False while a script has turned the player's controls off. They can still look around.</summary>
    public bool IsInputOn => Data.IsInputOff == 0;

    /// <summary>False while a script has stopped the player looking around.</summary>
    public bool IsLookOn => Data.IsLookOff == 0;

    /// <summary>Whether the bars at the top and bottom are wanted, and the tick that last changed.</summary>
    public (bool IsShown, int Since) Letterbox => (Data.IsLetterboxShown != 0, Data.LetterboxStart);

    /// <summary>The titles that scripts have asked for, showing or not.</summary>
    public ReadOnlySpan<TitleData> Titles => _world.State.Titles.Items;

    /// <summary>Ticks until the camera gets where it was last sent.</summary>
    public int TimeLeft => Math.Max(Data.MoveEnd - _world.Tick, 0);

    /// <summary>
    /// The object the scripted camera depends on: the one its camera point is
    /// measured from, or the unit whose eyes it is at. None if there is no such object now.
    /// </summary>
    public DatumHandle CameraObject => _world.Objects.Exists(Data.Object) ? Data.Object : DatumHandle.None;

    /// <summary>The unit whose eyes the scripted camera is at, or none.</summary>
    public DatumHandle CameraUnit => IsCameraScripted && Data.Camera == CameraKind.FirstPerson ? CameraObject : DatumHandle.None;

    /// <summary>
    /// How much of the screen a fade covers, from 0 to 1, and in what color.
    /// </summary>
    /// <param name="tick">The tick, which may be part way between two.</param>
    public (float Amount, TagColor Color) FindFade(float tick)
    {
        ref readonly CinematicData data = ref Data;
        if (data.Fade == FadeKind.None)
        {
            return (0, default);
        }

        float done = data.FadeEnd > data.FadeStart ? Math.Clamp((tick - data.FadeStart) / (data.FadeEnd - data.FadeStart), 0, 1) : 1;
        return (data.Fade == FadeKind.Out ? done : 1 - done, data.FadeColor);
    }

    /// <summary>Where the scripted camera is, or null while no script has the camera or it sees what the player sees.</summary>
    /// <param name="tick">The tick, which may be part way between two.</param>
    public CameraView? FindCamera(float tick)
    {
        DatumHandle handle = CameraObject;
        return FindCamera(tick, handle.IsNone ? null : (_world.Objects.Get(handle).Position, _world.Objects.Get(handle).Rotation));
    }

    /// <summary>The same, for drawing, which knows where <see cref="CameraObject"/> is between ticks.</summary>
    /// <param name="place">Where that object is, or null if there is none.</param>
    public CameraView? FindCamera(float tick, (Vector3 Position, Quaternion Rotation)? place) =>
        IsCameraScripted ? FindView(tick, place) : null;

    private CameraView? FindView(float tick, (Vector3 Position, Quaternion Rotation)? place)
    {
        ref readonly CinematicData data = ref Data;
        if (FindTarget(place) is not CameraView target)
        {
            return null;
        }

        if (data.HasFrom == 0 || tick >= data.MoveEnd || data.MoveEnd <= data.MoveStart)
        {
            return target;
        }

        // Camera moves ease in and out, as Halo's do.
        float done = Math.Clamp((tick - data.MoveStart) / (data.MoveEnd - data.MoveStart), 0, 1);
        return CameraView.Blend(
            new CameraView(_world.At(data.FromPosition), data.FromRotation, data.FromFieldOfView), target, done * done * (3 - 2 * done));
    }

    /// <summary>Where the camera is heading.</summary>
    private CameraView? FindTarget((Vector3 Position, Quaternion Rotation)? place)
    {
        ref readonly CinematicData data = ref Data;
        switch (data.Camera)
        {
            case CameraKind.Point when (uint)data.Point < (uint)_world.Level.CameraPoints.Length:
                CameraView point = _world.Level.CameraPoints[data.Point];
                return place is var (position, rotation)
                    ? point with { Position = position + Vector3.Transform(point.Position, rotation), Rotation = rotation * point.Rotation }
                    : point;
            case CameraKind.FirstPerson when place is var (middle, _) && !CameraObject.IsNone:
                return FindEyes(CameraObject, middle);
            default:
                return null;
        }
    }

    /// <summary>What a biped sees, given where its middle is.</summary>
    private CameraView? FindEyes(DatumHandle unit, Vector3 middle)
    {
        if (_world.Objects.Get(unit).Type != ObjectType.Biped)
        {
            return null;
        }

        BipedData biped = _world.Bipeds.Get(unit);
        var tag = (BipedTag)_world.Objects.GetDefinition(unit);
        return new CameraView(
            middle + new Vector3(0, BipedSystem.EyeOffset(tag), 0),
            Quaternion.CreateFromYawPitchRoll(biped.Yaw, biped.Pitch, 0), CameraView.UsualFieldOfView);
    }

    // ---- What scripts ask for ----

    internal void StartCinematic()
    {
        if (Data.IsInProgress == 0)
        {
            (Data.IsInProgress, Data.Start) = (1, _world.Tick);
        }
    }

    internal void StopCinematic() => Data.IsInProgress = 0;

    internal void TakeCamera(bool isScripted) => Data.IsCameraScripted = isScripted ? 1 : 0;

    internal void EnableInput(bool isOn) => Data.IsInputOff = isOn ? 0 : 1;

    internal void EnableLook(bool isOn) => Data.IsLookOff = isOn ? 0 : 1;

    internal void ShowLetterbox(bool isShown)
    {
        if (isShown != (Data.IsLetterboxShown != 0))
        {
            (Data.IsLetterboxShown, Data.LetterboxStart) = (isShown ? 1 : 0, _world.Tick);
        }
    }

    /// <summary>Sends the camera to a camera point, over some ticks. With none, it cuts.</summary>
    /// <param name="from">An object the point is measured from, or none for a point in the level.</param>
    internal void SetCamera(int point, int ticks, DatumHandle from)
    {
        LeaveFrom(ticks);
        (Data.Camera, Data.Point, Data.Object) = (CameraKind.Point, point, from);
    }

    /// <summary>Puts the camera at a unit's eyes, at once.</summary>
    internal void SetCameraFirstPerson(DatumHandle unit)
    {
        LeaveFrom(0);
        (Data.Camera, Data.Point, Data.Object) = (CameraKind.FirstPerson, 0, unit);
    }

    /// <summary>
    /// Notes where the camera is now, as the place a move starts from. A move that
    /// interrupts another starts from wherever that one had got to. With no script
    /// having put the camera anywhere, it starts from the player's eyes.
    /// </summary>
    private void LeaveFrom(int ticks)
    {
        ref CinematicData data = ref Data;
        DatumHandle handle = CameraObject;
        (Vector3, Quaternion)? place = handle.IsNone ? null : (_world.Objects.Get(handle).Position, _world.Objects.Get(handle).Rotation);
        DatumHandle player = _world.Player.Biped;
        CameraView? now = ticks <= 0 ? null
            : FindCamera(_world.Tick, place) ?? (player.IsNone ? null : FindEyes(player, _world.Objects.Get(player).Position));
        data.HasFrom = now is null ? 0 : 1;
        CameraView from = now ?? default;
        (data.FromPosition, data.FromRotation, data.FromFieldOfView) = (_world.Keep(from.Position), from.Rotation, from.FieldOfView);
        (data.MoveStart, data.MoveEnd) = (_world.Tick, _world.Tick + Math.Max(ticks, 0));
    }

    /// <param name="kind">In to clear from a color, out to go to one and stay.</param>
    internal void StartFade(FadeKind kind, TagColor color, int ticks) =>
        (Data.Fade, Data.FadeColor, Data.FadeStart, Data.FadeEnd) = (kind, color, _world.Tick, _world.Tick + Math.Max(ticks, 0));

    /// <summary>
    /// Puts a title on the screen, starting after some ticks. One that is already
    /// there starts again. With every place taken, the one that began first makes way.
    /// </summary>
    internal void ShowTitle(int title, int delay)
    {
        Span<TitleData> titles = _world.State.Titles.Items;
        TagBlock<CutsceneTitle> tags = _world.Level.Scenario.CutsceneTitles;
        int slot = -1;
        for (int i = 0; i < titles.Length; i++)
        {
            ref TitleData shown = ref titles[i];
            if (shown.Title != 0 && (shown.Title > tags.Count || _world.Tick >= shown.Start + tags[shown.Title - 1].FindTicks()))
            {
                // It has been and gone.
                shown = default;
            }

            if (shown.Title == title + 1)
            {
                slot = i;
            }
        }

        for (int i = 0; slot < 0 && i < titles.Length; i++)
        {
            slot = titles[i].Title == 0 ? i : -1;
        }

        if (slot < 0)
        {
            slot = 0;
            for (int i = 1; i < titles.Length; i++)
            {
                slot = titles[i].Start < titles[slot].Start ? i : slot;
            }
        }

        titles[slot] = new TitleData { Title = title + 1, Start = _world.Tick + Math.Max(delay, 0) };
    }
}
