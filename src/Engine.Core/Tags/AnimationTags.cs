using System.Numerics;
using System.Runtime.InteropServices;
using Engine.Core.Simulation;

namespace Engine.Core.Tags;

/// <summary>
/// What a character can be doing that it may have a clip for. The names are Halo's.
/// The engine decides which one applies. A character only supplies the clips.
/// </summary>
public enum AnimationAction
{
    Idle,
    MoveFront,
    MoveBack,
    MoveLeft,
    MoveRight,
    Airborne,

    /// <summary>For a body: what someone killed in the air plays until they land, and what they play on landing. Halo's names.</summary>
    AirborneDead,
    LandingDead,

    // These are laid over whatever else is playing, once, and take over only the bones they move.
    ThrowGrenade,
    SurpriseFront,
    Berserk,
    Panic,
    Fire1,
    Reload1,
    Melee,
    LandSoft,
    LandHard,

    /// <summary>Getting into a seat, and getting out of one. Looked up under the seat's label, as Halo's seat clips are.</summary>
    Enter,
    Exit,

    /// <summary>Not played but looked up: one pose for each step from looking straight down to straight up.</summary>
    AimStill,

    /// <summary>Laid over whatever else is playing, once, as it jumps over a crate that has a vault marker.</summary>
    Vault,

    /// <summary>The same, as it jumps onto a crate that has a mount marker, and as it pulls itself up one of middling height, or a tall one.</summary>
    Mount,
    HoistCrouch,
    HoistStand,

    /// <summary>The same, as it shoves over a crate that is in its way.</summary>
    Knock,

    /// <summary>The same, as an actor leaves the ground to leap at its enemy with a melee.</summary>
    Leap,

    /// <summary>The same, as an actor throws itself out of the way of a grenade or towards cover: ahead, or to one side. The names are Halo's.</summary>
    DiveFront,
    DiveLeft,
    DiveRight,
}

/// <summary>How a hit is answered with a clip. The names are Halo's: s-ping, h-ping, s-kill and h-kill.</summary>
public enum DamageKind
{
    /// <summary>A light hit that it lives through: a flinch, laid over whatever it is doing.</summary>
    SoftPing,
    /// <summary>A heavy hit that it lives through: a stagger of the whole body, which stops it for a moment.</summary>
    HardPing,
    /// <summary>Killed by something like a pistol shot: it crumples.</summary>
    SoftKill,
    /// <summary>Killed by something like a rocket: it is thrown.</summary>
    HardKill,
}

/// <summary>Which side of the character the hit came from. The names are Halo's.</summary>
public enum DamageDirection
{
    Front,
    Back,
    Left,
    Right,
}

/// <summary>The part of the character that was hit. The names are Halo's.</summary>
public enum DamageRegion
{
    Gut,
    Chest,
    Head,
    LeftArm,
    LeftHand,
    LeftLeg,
    LeftFoot,
    RightArm,
    RightHand,
    RightLeg,
    RightFoot,
}

/// <summary>
/// What the arms of a player can be doing with a weapon. The names are Halo's: a
/// clip called "first-person reload-full" fills ReloadFull.
/// </summary>
public enum FirstPersonAction
{
    /// <summary>Played all the time, underneath the rest.</summary>
    Idle,

    /// <summary>Mixed in with idle, more of it the faster the player goes.</summary>
    Moving,

    // These are laid over those two, once.
    Fire1,
    ReloadFull,
    ThrowGrenade,
    Ready,
    Melee,
}

/// <summary>
/// Every clip a character has, slotted by stance, then weapon, then action, as in
/// Halo's model_animations tag. Made by Tool from glTF files, which slots each clip
/// by its name, such as "stand rifle move-front".
/// </summary>
/// <remarks>
/// Not art: which slots are filled decides which clip the simulation picks, so
/// changing this makes old checkpoints unusable.
/// </remarks>
[Tag("animation_graph", 1)]
public sealed class AnimationGraphTag : Tag
{
    /// <summary>The stance of a character that is on its feet.</summary>
    public const string Standing = "stand";

    /// <summary>The set of clips for crouching, as Halo names it.</summary>
    public const string Crouching = "crouch";

    /// <summary>The set of clips for someone asleep, as in Halo. A character without one crouches.</summary>
    public const string Asleep = "asleep";

    /// <summary>What a first-person clip's name starts with, as in Halo: "first-person idle".</summary>
    public const string FirstPersonName = "first-person";

    /// <summary>What a machine's clips are called in their source files. The names are Halo's.</summary>
    public const string DevicePositionName = "device position";
    public const string DevicePowerName = "device power";
    public const string VehicleLandingName = "landing";

    [TagField("The file or folder it was imported from.", IsImported = true)]
    public string Source { get; private set; } = "";

    [TagField("Turns it to face the other way when it is imported. Set this the same as on the model it moves.")]
    public bool TurnAround { get; private set; }

    [TagField("The bones the clips move, each after its parent. A model's bones are found among these by name.", MaxCount = ModelTag.MaxNodes, IsImported = true)]
    public TagBlock<ModelNode> Nodes { get; private set; } = TagBlock<ModelNode>.Empty;

    [TagField("The clips.", MaxCount = 256, IsImported = true)]
    public TagBlock<AnimationClip> Animations { get; private set; } = TagBlock<AnimationClip>.Empty;

    [TagField("Which clip is played for what, by stance.", MaxCount = 16, IsImported = true)]
    public TagBlock<AnimationUnit> Units { get; private set; } = TagBlock<AnimationUnit>.Empty;

    [TagField("For a weapon's first-person clips: which clip the player's arms play for what. A clip named first-person idle goes in the slot for idle.", MaxCount = 16, IsImported = true)]
    public TagBlock<FirstPersonSlot> FirstPerson { get; private set; } = TagBlock<FirstPersonSlot>.Empty;

    [TagField("For a weapon's first-person clips: where on the weapon the player's arms reach to. See the same block on a stance's weapon.", MaxCount = 4)]
    public TagBlock<AnimationIkPoint> FirstPersonIkPoints { get; private set; } = TagBlock<AnimationIkPoint>.Empty;

    [TagField("For a machine: the clip that is looked up by how open it is, from its first frame for shut to its last for open. -1 for none. A clip named device position goes here.", IndexOf = nameof(Animations), IsImported = true)]
    public int DevicePosition { get; private set; } = -1;

    [TagField("For a machine: the clip that would be looked up by its power. Nothing uses it yet. A clip named device power goes here.", IndexOf = nameof(Animations), IsImported = true)]
    public int DevicePower { get; private set; } = -1;

    [TagField("For a vehicle: the clip its legs and its hatch are looked up in, by the frames its vehicle tag gives. -1 for none. A clip named landing goes here.", IndexOf = nameof(Animations), IsImported = true)]
    public int VehicleLanding { get; private set; } = -1;

    [TagField("For a machine: how far the first bone has moved at each frame of the device position clip, from where it is at the first. A platform travels along these. Empty if that bone stays where it is.", MaxCount = MaxDevicePathPoints, IsImported = true)]
    public TagBlock<DevicePathPoint> DevicePath { get; private set; } = TagBlock<DevicePathPoint>.Empty;

    [TagField("For a machine: its other clips that move the first bone, each with the path it takes. A script can have a platform go by one of these in place of the device position clip, as Halo's position tracks do. Each is measured from wherever the machine stands when it is chosen.", MaxCount = MaxDeviceTracks, IsImported = true)]
    public TagBlock<DeviceTrack> DeviceTracks { get; private set; } = TagBlock<DeviceTrack>.Empty;

    /// <summary>The most other clips a machine can go by.</summary>
    public const int MaxDeviceTracks = 16;

    [TagField("Every frame of every clip: where each bone is compared with its parent. Then, for each clip, which bones it moves.", IsImported = true)]
    public TagData Frames { get; private set; } = TagData.Empty;

    /// <summary>How many slots a stance has for clips that answer a hit: one for each kind, direction and region.</summary>
    private static readonly int DamageDirections = Enum.GetValues<DamageDirection>().Length;
    private static readonly int DamageRegions = Enum.GetValues<DamageRegion>().Length;
    private static readonly int DamageSlots = Enum.GetValues<DamageKind>().Length * DamageDirections * DamageRegions;

    // Worked out once, the first time it is asked for, which is as a level loads: see FindDamage.
    private readonly Lazy<int[][]> _damage;

    public AnimationGraphTag() => _damage = new Lazy<int[][]>(MakeDamageTable);

    /// <summary>
    /// The clip a character answers a hit with, or -1 if it has none. When the exact
    /// one is missing another is used, in Halo 2's order: the same part hit from
    /// another side, then the parts nearer the middle of the body, a foot giving
    /// way to its leg and then the gut, a hand to its arm and then the chest. The
    /// rest is ours. For dying, the other kind of death is tried in the same
    /// order, and then any clip for dying, so one is enough. A stagger with no
    /// clip makes do with a flinch. A flinch never becomes a stagger, and neither
    /// is ever answered with a clip for dying.
    /// </summary>
    /// <remarks>
    /// Looked up in a table that is worked out once for the whole graph, not searched
    /// for each time. Ask for it once before a level runs, so that it is not made
    /// during a tick.
    /// </remarks>
    public int FindDamage(string unit, DamageKind kind, DamageDirection direction, DamageRegion region)
    {
        int stance = FindUnit(unit);
        return stance < 0 ? -1 : _damage.Value[stance][FindDamageSlot(kind, direction, region)];
    }

    private static int FindDamageSlot(DamageKind kind, DamageDirection direction, DamageRegion region) =>
        ((int)kind * DamageDirections + (int)direction) * DamageRegions + (int)region;

    /// <summary>The stance with a label, or the character's first if it has none of that name. -1 if it has no stances.</summary>
    private int FindUnit(string unit)
    {
        for (int i = 0; i < Units.Count; i++)
        {
            if (Units[i].Label == unit)
            {
                return i;
            }
        }

        return Units.Count > 0 ? 0 : -1;
    }

    /// <summary>Which parts stand in for a part with no clip of its own, in order. The part itself comes first.</summary>
    private static DamageRegion[] FindRegions(DamageRegion region) => region switch
    {
        DamageRegion.LeftFoot => [region, DamageRegion.LeftLeg, DamageRegion.Gut, DamageRegion.Chest, DamageRegion.Head],
        DamageRegion.RightFoot => [region, DamageRegion.RightLeg, DamageRegion.Gut, DamageRegion.Chest, DamageRegion.Head],
        DamageRegion.LeftLeg or DamageRegion.RightLeg => [region, DamageRegion.Gut, DamageRegion.Chest, DamageRegion.Head],
        DamageRegion.LeftHand => [region, DamageRegion.LeftArm, DamageRegion.Chest, DamageRegion.Gut, DamageRegion.Head],
        DamageRegion.RightHand => [region, DamageRegion.RightArm, DamageRegion.Chest, DamageRegion.Gut, DamageRegion.Head],
        DamageRegion.LeftArm or DamageRegion.RightArm => [region, DamageRegion.Chest, DamageRegion.Gut, DamageRegion.Head],
        DamageRegion.Head => [region, DamageRegion.Chest, DamageRegion.Gut],
        DamageRegion.Chest => [region, DamageRegion.Gut, DamageRegion.Head],
        _ => [region, DamageRegion.Chest, DamageRegion.Head],
    };

    private int[][] MakeDamageTable()
    {
        DamageKind[] kinds = Enum.GetValues<DamageKind>();
        DamageDirection[] directions = Enum.GetValues<DamageDirection>();
        var table = new int[Units.Count][];
        for (int i = 0; i < Units.Count; i++)
        {
            // What the character has, slot by slot.
            var filled = new int[DamageSlots];
            Array.Fill(filled, -1);
            foreach (AnimationDamageSlot slot in Units[i].Damage)
            {
                int place = FindDamageSlot(slot.Kind, slot.Direction, slot.Region);
                filled[place] = filled[place] < 0 && (uint)slot.Animation < (uint)Animations.Count ? slot.Animation : filled[place];
            }

            // What it uses for each, which may be another's.
            table[i] = new int[DamageSlots];
            foreach (DamageKind kind in kinds)
            {
                foreach (DamageDirection direction in directions)
                {
                    foreach (DamageRegion region in Enum.GetValues<DamageRegion>())
                    {
                        table[i][FindDamageSlot(kind, direction, region)] = Resolve(filled, kind, direction, region);
                    }
                }
            }
        }

        return table;

        int Resolve(int[] filled, DamageKind kind, DamageDirection direction, DamageRegion region)
        {
            DamageKind[] tries = kind switch
            {
                DamageKind.SoftKill => [kind, DamageKind.HardKill],
                DamageKind.HardKill => [kind, DamageKind.SoftKill],
                DamageKind.HardPing => [kind, DamageKind.SoftPing],
                _ => [kind],
            };
            foreach (DamageKind tried in tries)
            {
                foreach (DamageRegion part in FindRegions(region))
                {
                    foreach (DamageDirection side in directions.OrderBy(other => other == direction ? 0 : 1))
                    {
                        if (filled[FindDamageSlot(tried, side, part)] is >= 0 and int clip)
                        {
                            return clip;
                        }
                    }
                }
            }

            // Any clip for dying is better than being left standing. A hit it lives through can go unanswered.
            for (int i = FindDamageSlot(DamageKind.SoftKill, 0, 0); i < filled.Length && kind >= DamageKind.SoftKill; i++)
            {
                if (filled[i] >= 0)
                {
                    return filled[i];
                }
            }

            return -1;
        }
    }

    /// <summary>A kind of answer's name as it is written in a clip's name, which is Halo's: s-ping, h-ping, s-kill or h-kill.</summary>
    public static string GetName(DamageKind kind) => kind switch
    {
        DamageKind.SoftPing => "s-ping",
        DamageKind.HardPing => "h-ping",
        DamageKind.SoftKill => "s-kill",
        _ => "h-kill",
    };

    /// <summary>A part's name as it is written in a clip's name: LeftArm is left-arm.</summary>
    public static string GetName(DamageRegion region) => GetName(region.ToString());

    /// <summary>How many bytes say which bones one clip moves: a bit for each of the most bones there can be.</summary>
    public const int MaskSize = 16;

    private int FrameCount
    {
        get
        {
            int frames = 0;
            for (int i = 0; i < Animations.Count; i++)
            {
                frames += Animations[i].FrameCount;
            }

            return frames;
        }
    }

    /// <summary>The clip with a name, as it was called where it came from, or -1. This is how a script asks for one.</summary>
    public int FindNamed(string name)
    {
        for (int i = 0; i < Animations.Count; i++)
        {
            if (string.Equals(Animations[i].Name, name, StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>
    /// True if a clip moves a bone. A clip laid over another takes over only the bones
    /// it moves, and leaves the rest to what is underneath. Only valid when <see cref="FindDataProblem"/> returns null.
    /// </summary>
    /// <param name="node">One of this graph's bones.</param>
    public bool Moves(int animation, int node) =>
        (Frames.Bytes[FrameCount * Nodes.Count * NodePose.SizeInBytes + animation * MaskSize + node / 8] >> (node % 8) & 1) != 0;

    /// <summary>How long a clip takes to play once, in seconds.</summary>
    public float GetDuration(int animation) => (Animations[animation].FrameCount - 1) / Animations[animation].FramesPerSecond;

    /// <summary>The most points a machine's path keeps. A longer clip is thinned to this many.</summary>
    public const int MaxDevicePathPoints = 256;

    /// <summary>
    /// How far a machine's first bone has moved when the machine is this open, in the
    /// model's own directions. The points are evenly spaced from shut to open, and
    /// it goes straight from each to the next. False if the clip does not move that bone.
    /// </summary>
    /// <param name="position">From 0 for shut to 1 for open.</param>
    /// <param name="track">Which path: 0 for the device position clip's, or one more than its place among the other tracks.</param>
    public bool TryFindDeviceOffset(float position, out Vector3 offset, int track = 0)
    {
        offset = default;
        TagBlock<DevicePathPoint> path = FindDevicePath(track);
        if (path.Count < 2)
        {
            return false;
        }

        float along = Math.Clamp(position, 0, 1) * (path.Count - 1);
        int before = Math.Min((int)along, path.Count - 2);
        offset = Vector3.Lerp(path[before].Offset, path[before + 1].Offset, along - before);
        return true;
    }

    /// <summary>The path of one of a machine's tracks. A track that is not there is the device position clip's.</summary>
    private TagBlock<DevicePathPoint> FindDevicePath(int track) =>
        track > 0 && track <= DeviceTracks.Count ? DeviceTracks[track - 1].Points : DevicePath;

    /// <summary>The clip a machine's model is looked up in for one of its tracks. -1 if it has none.</summary>
    public int FindDeviceClip(int track) => track > 0 && track <= DeviceTracks.Count ? DeviceTracks[track - 1].Animation : DevicePosition;

    /// <summary>Which track a clip of this name is: one more than its place among the tracks, 0 for the device position clip, or -1 if no track has that name.</summary>
    public int FindDeviceTrack(string name)
    {
        if (name == DevicePositionName)
        {
            return 0;
        }

        for (int i = 0; i < DeviceTracks.Count; i++)
        {
            if (DeviceTracks[i].Name == name)
            {
                return i + 1;
            }
        }

        return -1;
    }

    /// <summary>
    /// How far a machine has turned when it is this open, from how it was placed. It
    /// turns evenly from each point of its path to the next. No turn at all if the
    /// clip does not move its first bone.
    /// </summary>
    /// <param name="position">From 0 for shut to 1 for open.</param>
    /// <param name="track">Which path, as for <see cref="TryFindDeviceOffset"/>.</param>
    public Quaternion FindDeviceTurn(float position, int track = 0)
    {
        TagBlock<DevicePathPoint> path = FindDevicePath(track);
        if (path.Count < 2)
        {
            return Quaternion.Identity;
        }

        float along = Math.Clamp(position, 0, 1) * (path.Count - 1);
        int before = Math.Min((int)along, path.Count - 2);
        Vector3 from = path[before].Rotation;
        Vector3 to = path[before + 1].Rotation;
        return from == Vector3.Zero && to == Vector3.Zero
            ? Quaternion.Identity
            : Quaternion.Slerp(Angles.ToQuaternion(from), Angles.ToQuaternion(to), along - before);
    }

    /// <summary>
    /// True if a clip that goes round passes one of its frames during one tick. A frame
    /// is passed on the tick the clip reaches it, so frame 0 is passed as the clip starts
    /// and again each time it comes round.
    /// </summary>
    /// <param name="frame">The frame, or -1 for none. One at or past the clip's last frame is never passed.</param>
    /// <param name="ticks">How many ticks the clip has been playing, counting this one. 0 on the tick it starts.</param>
    public bool Passes(int animation, int frame, int ticks)
    {
        AnimationClip clip = Animations[animation];
        int last = clip.FrameCount - 1;
        if (frame < 0 || frame >= last || ticks < 0)
        {
            return false;
        }

        // How many times round it has reached the frame by now, and by the tick before.
        float perTick = clip.FramesPerSecond * EngineInfo.SecondsPerTick;
        return MathF.Floor((ticks * perTick - frame) / last) > MathF.Floor(((ticks - 1) * perTick - frame) / last);
    }

    /// <summary>The frames of one clip, one bone after another. Only valid when <see cref="FindDataProblem"/> returns null.</summary>
    public ReadOnlySpan<NodePose> GetFrames(int animation)
    {
        int first = 0;
        for (int i = 0; i < animation; i++)
        {
            first += Animations[i].FrameCount;
        }

        return MemoryMarshal.Cast<byte, NodePose>(Frames.Bytes).Slice(first * Nodes.Count, Animations[animation].FrameCount * Nodes.Count);
    }

    /// <summary>
    /// The clip to play, or -1 if there is nothing suitable. A stance or weapon the
    /// character has no clips for uses its first. A direction it has no clip for
    /// uses the one for going forward, and anything else falls back to standing idle.
    /// </summary>
    /// <param name="weapon">The weapon's label, or "" for none in hand.</param>
    public int Find(string unit, string weapon, AnimationAction action)
    {
        if (FindSet(unit, weapon) is not AnimationWeapon held)
        {
            return -1;
        }

        int found = FindIn(held, action);
        if (found < 0 && action is AnimationAction.MoveBack or AnimationAction.MoveLeft or AnimationAction.MoveRight)
        {
            found = FindIn(held, AnimationAction.MoveFront);
        }

        return found >= 0 ? found : FindIn(held, AnimationAction.Idle);
    }

    /// <summary>The clip in a slot, or -1 if it is empty. Nothing else is used in its place, as it is for <see cref="Find"/>.</summary>
    public int FindExactly(string unit, string weapon, AnimationAction action) =>
        FindSet(unit, weapon) is AnimationWeapon held ? FindIn(held, action) : -1;

    /// <summary>
    /// The two markers that meet when a weapon is held: the one on the character, and
    /// the one on the weapon. As in Halo, each kind of weapon names its own.
    /// </summary>
    /// <param name="weapon">The weapon's label.</param>
    public (string Hand, string Grip) FindMarkers(string unit, string weapon) =>
        FindSet(unit, weapon) is AnimationWeapon held ? (held.HandMarker, held.GripMarker) : (ModelTag.HandMarker, ModelTag.GripMarker);

    /// <summary>Where a character's limbs reach to on a weapon of some kind, for a stance. None if it has no clips for either.</summary>
    /// <param name="weapon">The weapon's label.</param>
    public TagBlock<AnimationIkPoint> FindIkPoints(string unit, string weapon) =>
        FindSet(unit, weapon) is AnimationWeapon held ? held.IkPoints : TagBlock<AnimationIkPoint>.Empty;

    /// <summary>The clip the player's arms play for something, or -1 if this graph has none for it.</summary>
    public int FindFirstPerson(FirstPersonAction action)
    {
        for (int i = 0; i < FirstPerson.Count; i++)
        {
            if (FirstPerson[i].Action == action)
            {
                return (uint)FirstPerson[i].Animation < (uint)Animations.Count ? FirstPerson[i].Animation : -1;
            }
        }

        return -1;
    }

    /// <summary>An action's name as it is written in a clip's name, which is Halo's: Fire1 is fire-1.</summary>
    public static string GetName(AnimationAction action) => GetName(action.ToString());

    /// <summary>The same for the arms of a player, with what such a clip's name starts with: ReloadFull is first-person reload-full.</summary>
    public static string GetName(FirstPersonAction action) => $"{FirstPersonName} {GetName(action.ToString())}";

    private static string GetName(string name)
    {
        var result = new System.Text.StringBuilder();
        for (int i = 0; i < name.Length; i++)
        {
            if (i > 0 && (char.IsUpper(name[i]) || char.IsDigit(name[i])))
            {
                result.Append('-');
            }

            result.Append(char.ToLowerInvariant(name[i]));
        }

        return result.ToString();
    }

    /// <summary>The clips for a stance and a weapon, or the character's first of each if it has none for those.</summary>
    /// <summary>True if it has a set of clips by this name. A set that is asked for and not there is answered with the first.</summary>
    public bool HasUnit(string unit)
    {
        for (int i = 0; i < Units.Count; i++)
        {
            if (Units[i].Label == unit)
            {
                return true;
            }
        }

        return false;
    }

    private AnimationWeapon? FindSet(string unit, string weapon)
    {
        if (Units.Count == 0)
        {
            return null;
        }

        // Counted loops throughout, because this runs for every biped on every tick and must not allocate.
        AnimationUnit stance = Units[0];
        for (int i = 1; i < Units.Count && stance.Label != unit; i++)
        {
            stance = Units[i].Label == unit ? Units[i] : stance;
        }

        if (stance.Weapons.Count == 0)
        {
            return null;
        }

        AnimationWeapon held = stance.Weapons[0];
        for (int i = 1; i < stance.Weapons.Count && held.Label != weapon; i++)
        {
            held = stance.Weapons[i].Label == weapon ? stance.Weapons[i] : held;
        }

        return held;
    }

    public override string? FindDataProblem()
    {
        long frames = 0;
        foreach (AnimationClip clip in Animations)
        {
            if (clip.FrameCount < 1)
            {
                return $"The clip '{clip.Name}' has no frames.";
            }

            frames += clip.FrameCount;
        }

        // A graph with no bones has nothing to say about which bones its clips move.
        if (Frames.Bytes.Length != frames * Nodes.Count * NodePose.SizeInBytes + (Nodes.Count > 0 ? (long)Animations.Count * MaskSize : 0))
        {
            return "The frames do not match the number of clips, frames and bones.";
        }

        for (int i = 0; i < Nodes.Count; i++)
        {
            if (Nodes[i].Parent >= i)
            {
                return "A bone comes before its parent.";
            }
        }

        return null;
    }

    private static int FindIn(AnimationWeapon weapon, AnimationAction action)
    {
        for (int i = 0; i < weapon.Animations.Count; i++)
        {
            if (weapon.Animations[i].Action == action)
            {
                return weapon.Animations[i].Animation;
            }
        }

        return -1;
    }
}

public sealed class AnimationClip : TagStruct
{
    [TagField("Its name in the source: the file's name, or the clip's own if the file has several.", IsImported = true)]
    public string Name { get; private set; } = "";

    [TagField("How many frames it has. The last is the same as the first, so that it can go round.", Min = 1, Max = 100_000, IsImported = true)]
    public int FrameCount { get; private set; } = 1;

    [TagField("How fast it was made to be played.", Unit = "per s", Min = 1, Max = 240, IsImported = true)]
    public float FramesPerSecond { get; private set; } = 30;

    [TagField("The frame on which the left foot comes down, or -1 if it never does. Importing again keeps what you put here.", Min = -1, Max = 100_000)]
    public int LeftFootFrameIndex { get; private set; } = -1;

    [TagField("The frame on which the right foot comes down, or -1 if it never does. Importing again keeps what you put here.", Min = -1, Max = 100_000)]
    public int RightFootFrameIndex { get; private set; } = -1;

    [TagField("The frame on which what it shows takes effect, such as the blow of a melee, as in Halo. -1 for a third of the way through. Importing again keeps what you put here.", Min = -1, Max = 100_000)]
    public int KeyFrameIndex { get; private set; } = -1;
}

public sealed class DevicePathPoint : TagStruct
{
    [TagField("How far the machine's middle is from where it started.", Unit = "m", IsImported = true)]
    public Vector3 Offset { get; private set; }

    [TagField("How far the machine's first bone has turned from how it started: yaw, pitch and roll. A machine that walks a path turns as it goes.", Unit = "°", IsImported = true)]
    public Vector3 Rotation { get; private set; }
}

/// <summary>Another clip a machine can go by, and the path it takes: one of Halo's position tracks.</summary>
public sealed class DeviceTrack : TagStruct
{
    [TagField("The clip's name, which is what a script calls the track.", IsImported = true)]
    public string Name { get; private set; } = "";

    [TagField("Which clip it is.", IsImported = true)]
    public int Animation { get; private set; } = -1;

    [TagField("Where the clip takes the machine, as for the device position clip.", MaxCount = AnimationGraphTag.MaxDevicePathPoints, IsImported = true)]
    public TagBlock<DevicePathPoint> Points { get; private set; } = TagBlock<DevicePathPoint>.Empty;
}

public sealed class AnimationUnit : TagStruct
{
    [TagField("The stance, such as stand.", IsImported = true)]
    public string Label { get; private set; } = "";

    [TagField("The clips for this stance, by what is in hand.", MaxCount = 16, IsImported = true)]
    public TagBlock<AnimationWeapon> Weapons { get; private set; } = TagBlock<AnimationWeapon>.Empty;

    [TagField("The clips that answer a hit, whatever is in hand: flinching, staggering and dying. A clip named stand s-kill front gut goes here.", MaxCount = 176, IsImported = true)]
    public TagBlock<AnimationDamageSlot> Damage { get; private set; } = TagBlock<AnimationDamageSlot>.Empty;
}

/// <summary>A clip that answers one kind of hit, from one side, on one part.</summary>
public sealed class AnimationDamageSlot : TagStruct
{
    [TagField("What the hit did.", IsImported = true)]
    public DamageKind Kind { get; private set; }

    [TagField("Which side it came from.", IsImported = true)]
    public DamageDirection Direction { get; private set; }

    [TagField("Which part it landed on.", IsImported = true)]
    public DamageRegion Region { get; private set; }

    [TagField("The clip to play.", IndexOf = nameof(AnimationGraphTag.Animations), IsImported = true)]
    public int Animation { get; private set; } = -1;
}

public sealed class AnimationWeapon : TagStruct
{
    [TagField("Which weapons these are for, such as rifle. It is matched against a weapon's label.", IsImported = true)]
    public string Label { get; private set; } = "";

    [TagField("The marker on the weapon's model that goes in the hand. Importing again keeps what you put here.")]
    public string GripMarker { get; private set; } = ModelTag.GripMarker;

    [TagField("The marker on the character's model that the weapon is held at. Importing again keeps what you put here.")]
    public string HandMarker { get; private set; } = ModelTag.HandMarker;

    [TagField("Which clip is played for each thing the character can be doing.", MaxCount = 64, IsImported = true)]
    public TagBlock<AnimationSlot> Animations { get; private set; } = TagBlock<AnimationSlot>.Empty;

    [TagField("Limbs that reach for the weapon whatever the clip does, as in Halo: such as the left hand, to hold the barrel. Importing again keeps what you put here.", MaxCount = 4)]
    public TagBlock<AnimationIkPoint> IkPoints { get; private set; } = TagBlock<AnimationIkPoint>.Empty;
}

/// <summary>
/// A marker on a character that is pulled onto a marker on the weapon it holds, by
/// bending the two bones above it. The fields are Halo's.
/// </summary>
public sealed class AnimationIkPoint : TagStruct
{
    [TagField("The marker on the character's model, such as left hand. The bone it is on and the two above that are the ones that move.")]
    public string Marker { get; private set; } = "";

    [TagField("The marker on the weapon's model that it is pulled onto. A weapon with no marker of this name is held as the clip has it.")]
    public string AttachToMarker { get; private set; } = "";
}

public sealed class FirstPersonSlot : TagStruct
{
    [TagField("What the player's arms are doing.", IsImported = true)]
    public FirstPersonAction Action { get; private set; }

    [TagField("The clip to play.", IndexOf = nameof(AnimationGraphTag.Animations), IsImported = true)]
    public int Animation { get; private set; } = -1;
}

public sealed class AnimationSlot : TagStruct
{
    [TagField("What the character is doing.", IsImported = true)]
    public AnimationAction Action { get; private set; }

    [TagField("The clip to play.", IndexOf = nameof(AnimationGraphTag.Animations), IsImported = true)]
    public int Animation { get; private set; } = -1;
}
