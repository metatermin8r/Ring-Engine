using System.Numerics;
using Engine.Core.Rendering;
using Engine.Core.Simulation;
using Engine.Core.Tags;
using Engine.Core.Tags.Editing;

namespace Engine.Core.Editor;

/// <summary>A clip as a preview lists it.</summary>
/// <param name="Name">The slot it fills, such as "stand rifle move-front", or its own name if it fills none.</param>
/// <param name="Animation">Which of the graph's clips it is.</param>
public sealed record PreviewClip(string Name, int Animation);

/// <summary>
/// What a preview of a tag shows: a model, the clips that move it, and what it holds.
/// Worked out again every frame from the tags as they are, so an edit that has not
/// been saved yet is seen at once.
/// </summary>
/// <param name="Model">The model that stands at the middle: a character, or anything else by itself. Null if there is nothing to show.</param>
/// <param name="Graph">The clips that move the model, or null.</param>
/// <param name="Held">The model in the character's hand, or null.</param>
/// <param name="Label">The label of the weapon in hand, which picks the clips. "" for none.</param>
/// <param name="Hand">The marker on the character that the weapon is held at.</param>
/// <param name="Grip">The marker on the weapon that goes there.</param>
/// <param name="Stowed">The model of the weapon the character carries and is not holding, or null.</param>
/// <param name="StowAt">The marker on the character that the stowed weapon is drawn at.</param>
/// <param name="Problem">Why there is nothing to show, or why something is left out. Null if all is well.</param>
/// <param name="IsDevice">True for a machine, whose clip is looked up by how open it is and not played.</param>
/// <param name="IsFirstPerson">
/// True for a player's arms holding a weapon. The model is then the arms, which have the
/// eye at their origin, and the clips are the weapon's first-person ones.
/// </param>
public sealed record PreviewScene(
    ModelTag? Model, AnimationGraphTag? Graph, ModelTag? Held, string Label, string Hand, string Grip,
    ModelTag? Stowed, string StowAt, string? Problem, bool IsDevice = false, bool IsFirstPerson = false)
{
    /// <summary>What to give as the weapon to have nothing in hand.</summary>
    public const string NoWeapon = "";

    /// <summary>True for the kinds of tag that have a preview.</summary>
    public static bool Supports(Tag tag) => tag is ModelTag or AnimationGraphTag or BipedTag or DeviceMachineTag or WeaponTag;

    /// <summary>
    /// Finds who to show with a tag when it is first opened: the first biped that uses a
    /// character's model or clips, or for anything else the first biped that carries a
    /// weapon made of it. This reads every tag, so do it once and remember the answer.
    /// </summary>
    /// <returns>The paths of a biped and a weapon. Either may be null.</returns>
    public static (string? Holder, string? Weapon) FindHolder(TagLibrary library, TagSlot open)
    {
        if (open.Tag is BipedTag or DeviceMachineTag)
        {
            return (open.Path, null);
        }

        List<TagUse> uses = library.FindReferences(open.Path);
        if (open.Tag is WeaponTag held)
        {
            // Whoever carries it, with it in hand. If it has clips for a player's arms, somebody who has arms.
            List<TagUse> carriers = uses.FindAll(use => IsA<BipedTag>(library, use.Path));
            TagUse? carrier = held.FirstPersonAnimations.IsNone ? null : carriers.Find(use => HasHands(library, use.Path));
            return ((carrier ?? carriers.FirstOrDefault())?.Path, open.Path);
        }

        if (open.Tag is AnimationGraphTag { FirstPerson.Count: > 0 })
        {
            // A weapon's first-person clips: the weapon, and a biped with arms. One that carries that weapon if there is one.
            string? weapon = uses.Find(use => IsA<WeaponTag>(library, use.Path))?.Path;
            List<string> carriers = weapon is null ? [] : [.. library.FindReferences(weapon).Select(use => use.Path)];
            string? armed = carriers.Find(path => HasHands(library, path))
                ?? library.ListFiles().Find(path => path.EndsWith(".biped", StringComparison.Ordinal) && HasHands(library, path));
            return (armed, weapon);
        }

        if (open.Tag is AnimationGraphTag or ModelTag { HasSkeleton: true })
        {
            // A character's, or failing that a machine's.
            return ((uses.Find(use => IsA<BipedTag>(library, use.Path)) ?? uses.Find(use => IsA<DeviceMachineTag>(library, use.Path)))?.Path, null);
        }

        // Something rigid may be a weapon's model. Whoever carries that weapon can show it in hand.
        string? first = null;
        foreach (TagUse use in uses.Where(use => IsA<WeaponTag>(library, use.Path)))
        {
            first ??= use.Path;
            if (library.FindReferences(use.Path).Find(carrier => IsA<BipedTag>(library, carrier.Path)) is TagUse carrier)
            {
                return (carrier.Path, use.Path);
            }
        }

        return (null, first);
    }

    /// <summary>Works out what to show for an open tag.</summary>
    /// <param name="holder">The biped to show it with, or null. Not used when the tag is itself a biped.</param>
    /// <param name="weapon">The weapon to put in hand, <see cref="NoWeapon"/> for none, or null for the biped's own.</param>
    /// <param name="stowed">The weapon to show stowed, <see cref="NoWeapon"/> for none, or null for the biped's second.</param>
    public static PreviewScene Make(TagLibrary library, TagSlot open, string? holder, string? weapon, string? stowed = null)
    {
        Tag tag = open.Tag;
        if ((tag as DeviceMachineTag ?? Get<DeviceMachineTag>(library, holder)) is DeviceMachineTag machine && tag is not BipedTag)
        {
            return MakeDevice(tag, machine);
        }

        BipedTag? biped = tag as BipedTag ?? Get<BipedTag>(library, holder);
        WeaponTag? armed = tag as WeaponTag ?? (weapon is null ? Get(biped?.Weapon) : Get<WeaponTag>(library, weapon));
        if (FindFirstPerson(tag, biped, armed) is PreviewScene arms)
        {
            return arms;
        }

        WeaponTag? spare = stowed is null ? Get(biped?.SecondWeapon) : Get<WeaponTag>(library, stowed);
        ModelTag? body = tag is ModelTag { HasSkeleton: true } own ? own : Get(biped?.Model);
        AnimationGraphTag? graph = tag as AnimationGraphTag ?? Get(biped?.AnimationGraph);
        ModelTag? held = Get(armed?.Model);
        ModelTag? onBody = Get(spare?.Model);
        string stowAt = spare?.StowMarker ?? "";
        string label = armed?.Label ?? "";
        if (tag is ModelTag { HasSkeleton: false } rigid)
        {
            // Shown in a hand if somebody can hold it, and otherwise by itself. If it is a
            // weapon's model, it is shown where that weapon stows as well.
            (held, onBody) = (rigid, rigid);
            stowAt = weapon is null ? "" : armed?.StowMarker ?? "";
            (string hand, _) = FindMarkers(graph, label);
            if (body is null || body.FindDataProblem() is not null || body.FindMarker(hand) < 0)
            {
                return rigid.FindDataProblem() is string damage
                    ? Nothing(damage)
                    : new PreviewScene(rigid, null, null, "", ModelTag.HandMarker, ModelTag.GripMarker, null, "", null);
            }
        }

        if (body is null)
        {
            return Nothing(tag is BipedTag ? "This biped has no model that can be shown." : "No biped uses this, so there is no model to show it on. Pick one above.");
        }

        if (body.FindDataProblem() is string problem)
        {
            return Nothing(problem);
        }

        string? warning = null;
        if (graph?.FindDataProblem() is string broken)
        {
            (graph, warning) = (null, broken);
        }

        if (held?.FindDataProblem() is not null)
        {
            held = null;
        }

        // A weapon that names no place to stow, or a place this character does not have, is not shown stowed.
        if (stowAt.Length == 0 || body.FindMarker(stowAt) < 0 || onBody?.FindDataProblem() is not null)
        {
            onBody = null;
        }

        (string handMarker, string gripMarker) = FindMarkers(graph, label);
        return new PreviewScene(body, graph, held, label, handMarker, gripMarker, onBody, stowAt, warning);
    }

    /// <summary>
    /// What to show if the open tag is part of first person: a weapon's first-person clips,
    /// a biped's arms, or a weapon that has such clips and is shown with a biped that has
    /// arms. Null for anything else, which is then shown from outside.
    /// </summary>
    private static PreviewScene? FindFirstPerson(Tag open, BipedTag? biped, WeaponTag? armed)
    {
        ModelTag? hands = Get(biped?.FirstPersonHands);
        AnimationGraphTag? clips = Get(armed?.FirstPersonAnimations);
        bool isClips = open is AnimationGraphTag { FirstPerson.Count: > 0 };
        bool isHands = open is ModelTag && ReferenceEquals(open, hands);
        if (!isClips && !isHands && !(open is WeaponTag && hands is not null && clips is not null))
        {
            return null;
        }

        hands = open as ModelTag ?? hands;
        AnimationGraphTag? graph = open as AnimationGraphTag ?? clips;
        if (hands is null)
        {
            return Nothing("No biped has arms to show these clips on. Give one a first_person_hands, or pick one above.");
        }

        if (hands.FindDataProblem() is string problem)
        {
            return Nothing(problem);
        }

        string? warning = graph?.FindDataProblem();
        if (warning is null && graph is not null && !hands.Nodes.Any(bone => graph.Nodes.Any(other => other.Name == bone.Name)))
        {
            warning = "These clips move none of these arms' bones, so they were made for other arms. In the game the weapon is then drawn by itself.";
        }

        ModelTag? held = Get(armed?.FirstPersonModel) ?? Get(armed?.Model);
        return new PreviewScene(
            hands, warning is null ? graph : null, held?.FindDataProblem() is null ? held : null, "", ModelTag.HandMarker, ModelTag.GripMarker,
            null, "", warning, IsFirstPerson: true);
    }

    /// <summary>What to show for a machine, or for a model or clips that a machine uses.</summary>
    private static PreviewScene MakeDevice(Tag open, DeviceMachineTag machine)
    {
        ModelTag? model = open as ModelTag ?? Get<ModelTag>(machine.Model);
        AnimationGraphTag? graph = open as AnimationGraphTag ?? Get<AnimationGraphTag>(machine.AnimationGraph);
        if (model is null)
        {
            return Nothing("This machine has no model. In a level it is drawn as its simple shape while it is shut.");
        }

        if (model.FindDataProblem() is string problem)
        {
            return Nothing(problem);
        }

        string? warning = graph?.FindDataProblem();
        return new PreviewScene(
            model, warning is null ? graph : null, null, "", ModelTag.HandMarker, ModelTag.GripMarker, null, "", warning, IsDevice: true);
    }

    /// <summary>Where the model's limbs reach to on the weapon it holds, as the game would have them. None if it holds nothing.</summary>
    public TagBlock<AnimationIkPoint> IkPoints =>
        Graph is null || Held is null ? TagBlock<AnimationIkPoint>.Empty
        : IsFirstPerson ? Graph.FirstPersonIkPoints
        : Graph.FindIkPoints(AnimationGraphTag.Standing, Label);

    /// <summary>The clip that aiming is looked up in, or -1.</summary>
    public int AimClip => IsFirstPerson ? -1 : Graph?.FindExactly(AnimationGraphTag.Standing, Label, AnimationAction.AimStill) ?? -1;

    /// <summary>The clip a character stands still in, which is the one to show first. -1 if it has none.</summary>
    public int IdleClip => IsFirstPerson
        ? Graph?.FindFirstPerson(FirstPersonAction.Idle) ?? -1
        : Graph?.Find(AnimationGraphTag.Standing, Label, AnimationAction.Idle) ?? -1;

    /// <summary>What the model is playing, as the game would have it.</summary>
    /// <param name="overlay">A clip laid over the first, or -1.</param>
    /// <param name="pitch">How far up it aims, in radians.</param>
    public Playing GetPlaying(int clip, float seconds, int overlay, float overlaySeconds, float pitch) =>
        Graph is null || Model is not { HasSkeleton: true } ? default
        : new Playing(Graph, clip, seconds, -1, 0, overlay, overlaySeconds, AimClip, pitch);

    /// <summary>What a machine's model is doing when it is this open, as the game would have it.</summary>
    /// <param name="position">From 0 for shut to 1 for open.</param>
    public Playing GetDevicePlaying(float position) =>
        Model is { HasSkeleton: true } ? Poser.FindDevicePlaying(Graph, position) : default;

    /// <summary>Every clip, by the slot it fills. One clip may fill several. Clips that fill none come last, by their own names.</summary>
    public List<PreviewClip> ListClips()
    {
        var clips = new List<PreviewClip>();
        if (Graph is null)
        {
            return clips;
        }

        foreach (FirstPersonSlot slot in Graph.FirstPerson)
        {
            if ((uint)slot.Animation < (uint)Graph.Animations.Count)
            {
                clips.Add(new PreviewClip(AnimationGraphTag.GetName(slot.Action), slot.Animation));
            }
        }

        foreach (AnimationUnit unit in Graph.Units)
        {
            foreach (AnimationWeapon weapon in unit.Weapons)
            {
                foreach (AnimationSlot slot in weapon.Animations)
                {
                    if ((uint)slot.Animation < (uint)Graph.Animations.Count)
                    {
                        clips.Add(new PreviewClip($"{unit.Label} {weapon.Label} {AnimationGraphTag.GetName(slot.Action)}", slot.Animation));
                    }
                }
            }
        }

        for (int i = 0; i < Graph.Animations.Count; i++)
        {
            if (!clips.Exists(clip => clip.Animation == i))
            {
                clips.Add(new PreviewClip(Graph.Animations[i].Name, i));
            }
        }

        return clips;
    }

    /// <summary>
    /// Turns where a handle has put a marker back into the numbers a marker stores:
    /// where it is and how it is turned, compared with its bone.
    /// </summary>
    /// <param name="world">Where the marker now is, compared with whatever its model is.</param>
    /// <param name="node">Where its bone is, compared with the same. The identity for a marker on no bone.</param>
    /// <returns>Null if the bone is squashed flat, so that nothing can be measured from it.</returns>
    public static (Vector3 Position, Vector3 Rotation)? ToMarker(Matrix4x4 world, Matrix4x4 node)
    {
        if (!Matrix4x4.Invert(node, out Matrix4x4 fromNode) || !Matrix4x4.Decompose(world * fromNode, out _, out Quaternion rotation, out Vector3 position))
        {
            return null;
        }

        // Rounded to a tenth of a millimeter and a hundredth of a degree, which keeps tag files readable.
        Vector3 angles = Angles.FromQuaternion(rotation);
        return (
            new Vector3(MathF.Round(position.X, 4), MathF.Round(position.Y, 4), MathF.Round(position.Z, 4)),
            new Vector3(MathF.Round(angles.X, 2), MathF.Round(angles.Y, 2), MathF.Round(angles.Z, 2)));
    }

    /// <summary>
    /// Where a carried model's grip or stow marker has to be, compared with that model,
    /// for the model to sit where a handle has put it.
    /// </summary>
    /// <param name="hand">Where the carrier's marker is: its hand, or where the weapon stows.</param>
    /// <param name="held">Where the carried model's origin has been put.</param>
    public static Matrix4x4? FindGrip(Matrix4x4 hand, Matrix4x4 held) =>
        Matrix4x4.Invert(held, out Matrix4x4 fromHeld) ? hand * fromHeld : null;

    /// <summary>Where a bone is compared with its model when nothing is moving the model. The identity for no bone.</summary>
    public static Matrix4x4 FindRestNode(ModelTag model, int node)
    {
        Matrix4x4 result = Matrix4x4.Identity;
        for (; (uint)node < (uint)model.Nodes.Count; node = model.Nodes[node].Parent)
        {
            result *= model.NodeData[node].Rest.ToMatrix();
        }

        return result;
    }

    /// <summary>A copy of a model with one marker moved. Editors only (Law 1).</summary>
    /// <param name="definition">The model tag's definition.</param>
    public static Tag MoveMarker(TagDefinition definition, ModelTag model, int marker, Vector3 position, Vector3 rotation)
    {
        TagField markers = definition.Struct.Fields.First(field => field.Name == "markers");
        TagStruct moved = TagEdits.Set(markers.Element!, model.Markers[marker], "position", position);
        moved = TagEdits.Set(markers.Element!, moved, "rotation", rotation);

        // It is now where somebody put it by hand, so importing the source again leaves it there.
        moved = TagEdits.Set(markers.Element!, moved, "from_source", false);
        return (Tag)definition.Struct.With(model, markers, TagEdits.Replace(model.Markers, marker, moved));
    }

    /// <summary>A copy of an animation graph with the frames on which one clip's feet come down changed. Editors only (Law 1).</summary>
    /// <param name="definition">The animation graph tag's definition.</param>
    /// <param name="left">The frame for the left foot, or -1 for none.</param>
    /// <param name="right">The frame for the right foot, or -1 for none.</param>
    public static Tag SetFootFrames(TagDefinition definition, AnimationGraphTag graph, int animation, int left, int right)
    {
        TagField clips = definition.Struct.Fields.First(field => field.Name == "animations");
        TagStruct changed = TagEdits.Set(clips.Element!, graph.Animations[animation], "left_foot_frame_index", left);
        changed = TagEdits.Set(clips.Element!, changed, "right_foot_frame_index", right);
        return (Tag)definition.Struct.With(graph, clips, TagEdits.Replace(graph.Animations, animation, changed));
    }

    private static (string Hand, string Grip) FindMarkers(AnimationGraphTag? graph, string label) =>
        graph?.FindMarkers(AnimationGraphTag.Standing, label) ?? (ModelTag.HandMarker, ModelTag.GripMarker);

    private static PreviewScene Nothing(string problem) =>
        new(null, null, null, "", ModelTag.HandMarker, ModelTag.GripMarker, null, "", problem);

    private static bool IsA<T>(TagLibrary library, string path) where T : Tag => library.Load(path)?.Tag is T;

    private static bool HasHands(TagLibrary library, string path) => Get<BipedTag>(library, path) is { FirstPersonHands.IsNone: false };

    /// <summary>The tag at a path, or null if there is none there that loaded.</summary>
    private static T? Get<T>(TagLibrary library, string? path) where T : Tag =>
        !string.IsNullOrEmpty(path) && library.Load(path) is { State: TagState.Loaded, Tag: T tag } ? tag : null;

    /// <summary>What a reference leads to, or null if it leads nowhere or to something that did not load.</summary>
    private static T? Get<T>(TagReference<T>? reference) where T : Tag =>
        reference?.Slot is { State: TagState.Loaded } ? reference.Value.Tag : null;
}
