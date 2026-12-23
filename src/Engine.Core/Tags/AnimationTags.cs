using System.Runtime.InteropServices;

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

    /// <summary>Not played but looked up: one pose for each step from looking straight down to straight up.</summary>
    AimStill,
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

    /// <summary>What a first-person clip's name starts with, as in Halo: "first-person idle".</summary>
    public const string FirstPersonName = "first-person";

    /// <summary>What a machine's clips are called in their source files. The names are Halo's.</summary>
    public const string DevicePositionName = "device position";
    public const string DevicePowerName = "device power";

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

    [TagField("For a machine: the clip that is looked up by how open it is, from its first frame for shut to its last for open. -1 for none. A clip named device position goes here.", IndexOf = nameof(Animations), IsImported = true)]
    public int DevicePosition { get; private set; } = -1;

    [TagField("For a machine: the clip that would be looked up by its power. Nothing uses it yet. A clip named device power goes here.", IndexOf = nameof(Animations), IsImported = true)]
    public int DevicePower { get; private set; } = -1;

    [TagField("Every frame of every clip: where each bone is compared with its parent. Then, for each clip, which bones it moves.", IsImported = true)]
    public TagData Frames { get; private set; } = TagData.Empty;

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

public sealed class AnimationUnit : TagStruct
{
    [TagField("The stance, such as stand.", IsImported = true)]
    public string Label { get; private set; } = "";

    [TagField("The clips for this stance, by what is in hand.", MaxCount = 16, IsImported = true)]
    public TagBlock<AnimationWeapon> Weapons { get; private set; } = TagBlock<AnimationWeapon>.Empty;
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
