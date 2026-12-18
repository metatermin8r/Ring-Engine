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

    [TagField("Every frame of every clip: where each bone is compared with its parent.", IsImported = true)]
    public TagData Frames { get; private set; } = TagData.Empty;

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
        if (Units.Count == 0)
        {
            return -1;
        }

        // Counted loops throughout, because this runs for every biped on every tick and must not allocate.
        AnimationUnit stance = Units[0];
        for (int i = 1; i < Units.Count && stance.Label != unit; i++)
        {
            stance = Units[i].Label == unit ? Units[i] : stance;
        }

        if (stance.Weapons.Count == 0)
        {
            return -1;
        }

        AnimationWeapon held = stance.Weapons[0];
        for (int i = 1; i < stance.Weapons.Count && held.Label != weapon; i++)
        {
            held = stance.Weapons[i].Label == weapon ? stance.Weapons[i] : held;
        }

        int found = FindIn(held, action);
        if (found < 0 && action is AnimationAction.MoveBack or AnimationAction.MoveLeft or AnimationAction.MoveRight)
        {
            found = FindIn(held, AnimationAction.MoveFront);
        }

        return found >= 0 ? found : FindIn(held, AnimationAction.Idle);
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

        if (Frames.Bytes.Length != frames * Nodes.Count * NodePose.SizeInBytes)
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

    [TagField("Which clip is played for each thing the character can be doing.", MaxCount = 64, IsImported = true)]
    public TagBlock<AnimationSlot> Animations { get; private set; } = TagBlock<AnimationSlot>.Empty;
}

public sealed class AnimationSlot : TagStruct
{
    [TagField("What the character is doing.", IsImported = true)]
    public AnimationAction Action { get; private set; }

    [TagField("The clip to play.", IndexOf = nameof(AnimationGraphTag.Animations), IsImported = true)]
    public int Animation { get; private set; } = -1;
}
