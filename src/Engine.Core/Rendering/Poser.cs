using System.Numerics;
using Engine.Core.Simulation;
using Engine.Core.Tags;

namespace Engine.Core.Rendering;

/// <summary>Everything about what a model is playing that decides where its bones are.</summary>
/// <param name="Animation">The clip underneath, or -1 for none.</param>
/// <param name="Seconds">How long that clip has been playing.</param>
/// <param name="LastAnimation">The clip it was playing before, or -1. It eases from that one into this one.</param>
/// <param name="LastSeconds">How long that one had been playing by now.</param>
/// <param name="Overlay">A clip laid over those, or -1. It plays once, on the bones it moves.</param>
/// <param name="Aim">A clip with a pose for each step from looking straight down to straight up, or -1.</param>
/// <param name="Pitch">How far up it is looking, in radians.</param>
/// <param name="Holds">
/// True for a clip that is looked up and not played, as a machine's is by how open it is. It
/// stops on its last frame and does not go round.
/// </param>
/// <param name="Mix">
/// How much of the clip underneath is <paramref name="Animation"/> and how much is the one
/// before it, from 0 for all of that one to 1 for all of this. Less than 0 to ease from
/// one into the other over time, which is how a character changes clip.
/// </param>
/// <param name="CustomGraph">The graph of a clip that a script is having it play in place of all of those, or null.</param>
/// <param name="Custom">That clip, or -1. It need not be in <paramref name="Graph"/>: its bones are found by name.</param>
/// <param name="CustomSeconds">How far into that clip it is.</param>
/// <param name="CustomShare">How much of the pose is that clip's, from 0 to 1, as it eases in and out.</param>
/// <param name="CustomLoops">True if that clip goes round, false if it stops on its last frame.</param>
public readonly record struct Playing(
    AnimationGraphTag? Graph, int Animation = -1, float Seconds = 0, int LastAnimation = -1, float LastSeconds = 0,
    int Overlay = -1, float OverlaySeconds = 0, int Aim = -1, float Pitch = 0, bool Holds = false, float Mix = -1,
    AnimationGraphTag? CustomGraph = null, int Custom = -1, float CustomSeconds = 0, float CustomShare = 0, bool CustomLoops = false);

/// <summary>What a player is doing with the weapon in hand, which is all that decides what their arms play.</summary>
/// <param name="Seconds">How long the level has been running, which keeps the clips underneath going round.</param>
/// <param name="Speed">How fast they are going on the ground, from 0 for standing to 1 for a full run.</param>
/// <param name="SinceShot">Seconds since the weapon last fired, or less than 0 if it has not.</param>
/// <param name="Reloaded">How far through reloading, from 0 to 1, or less than 0 when not reloading.</param>
/// <param name="SinceThrow">Seconds since a grenade was thrown, or less than 0.</param>
/// <param name="SinceReady">Seconds since this weapon came to hand, or less than 0.</param>
/// <param name="SinceMelee">Seconds since a melee began, or less than 0 once the hands are free.</param>
public readonly record struct FirstPersonState(
    float Seconds, float Speed = 0, float SinceShot = -1, float Reloaded = -1, float SinceThrow = -1, float SinceReady = -1,
    float SinceMelee = -1);

/// <summary>
/// Works out where a model's bones are from what it is playing. Only front-ends
/// use this. The simulation knows which clips and since when, and never a pose, so
/// nothing here can change how a level plays out (Law 3).
/// </summary>
/// <remarks>
/// The layers are fixed, as Law 9 asks: a clip underneath for the whole body, one
/// clip laid over it on the bones that clip moves, and then the turn that aiming adds.
/// </remarks>
public sealed class Poser
{
    /// <summary>How long one clip takes to give way to the next.</summary>
    public const float BlendSeconds = 0.18f;

    /// <summary>How long a clip that is laid over takes to come in, and to go again, unless it is too short for that.</summary>
    private const float OverlayIn = 0.06f;
    private const float OverlayOut = 0.14f;

    private readonly NodePose[] _pose = new NodePose[ModelTag.MaxNodes];
    private readonly NodePose[] _other = new NodePose[ModelTag.MaxNodes];
    private readonly NodePose[] _custom = new NodePose[ModelTag.MaxNodes];
    private readonly Matrix4x4[] _world = new Matrix4x4[ModelTag.MaxNodes];
    private readonly Dictionary<(ModelTag Model, AnimationGraphTag Graph), int[]?> _maps = [];

    /// <summary>Where every bone of a clip is at some time, compared with its parent.</summary>
    /// <param name="pose">One for each of the graph's bones.</param>
    /// <param name="loops">True for a clip that goes round for ever, false for one that stops on its last frame.</param>
    public static void Sample(AnimationGraphTag graph, int animation, float seconds, Span<NodePose> pose, bool loops = true)
    {
        AnimationClip clip = graph.Animations[animation];
        ReadOnlySpan<NodePose> frames = graph.GetFrames(animation);
        int bones = graph.Nodes.Count;

        // The last frame is the first again, so one time round is one frame less than there are.
        int last = clip.FrameCount - 1;
        float at = last == 0 ? 0 : seconds * clip.FramesPerSecond;
        at = last == 0 ? 0 : loops ? at - MathF.Floor(at / last) * last : Math.Clamp(at, 0, last);
        int first = Math.Clamp((int)at, 0, last);
        int next = Math.Min(first + 1, last);
        for (int i = 0; i < bones; i++)
        {
            pose[i] = NodePose.Blend(frames[first * bones + i], frames[next * bones + i], at - first);
        }
    }

    /// <summary>
    /// Works out, for each bone of a model, what takes a vertex from where the model
    /// was made to where that bone has carried it. With no clip, the model stands at rest.
    /// </summary>
    /// <param name="bones">One for each of the model's bones.</param>
    public void FindBones(ModelTag model, in Playing playing, Span<Matrix4x4> bones)
    {
        AnimationGraphTag? graph = playing.Graph;
        int[]? map = graph is null ? null : FindMap(model, graph);
        bool isPlaying = map is not null && (uint)playing.Animation < (uint)graph!.Animations.Count;
        if (isPlaying)
        {
            Sample(graph!, playing.Animation, playing.Seconds, _pose, loops: !playing.Holds);
            float share = playing.Mix >= 0 ? Math.Min(playing.Mix, 1) : Math.Clamp(playing.Seconds / BlendSeconds, 0, 1);
            if (share < 1 && (uint)playing.LastAnimation < (uint)graph!.Animations.Count)
            {
                // Slow at both ends, which hides the join better than a straight slide.
                share = playing.Mix >= 0 ? share : share * share * (3 - 2 * share);
                Sample(graph, playing.LastAnimation, playing.LastSeconds, _other);
                for (int i = 0; i < graph.Nodes.Count; i++)
                {
                    _pose[i] = NodePose.Blend(_other[i], _pose[i], share);
                }
            }

            LayOver(graph!, playing);
            Aim(graph!, playing);
        }

        // A clip that a script started takes the bones it moves from all of that. It may be from
        // another graph, with its bones in another order, so it is matched to the model's by name too.
        AnimationGraphTag? custom = playing.CustomGraph;
        int[]? customMap = custom is null || playing.CustomShare <= 0 ? null : FindMap(model, custom);
        if (customMap is not null && (uint)playing.Custom < (uint)custom!.Animations.Count)
        {
            Sample(custom, playing.Custom, playing.CustomSeconds, _custom, playing.CustomLoops);
        }
        else
        {
            customMap = null;
        }

        ReadOnlySpan<ModelNodeData> nodes = model.NodeData;
        for (int i = 0; i < nodes.Length; i++)
        {
            // A bone the clips say nothing about stays where the model has it.
            NodePose pose = isPlaying && map![i] >= 0 ? _pose[map[i]] : nodes[i].Rest;
            if (customMap is not null && customMap[i] >= 0 && custom!.Moves(playing.Custom, customMap[i]))
            {
                pose = NodePose.Blend(pose, _custom[customMap[i]], Math.Min(playing.CustomShare, 1));
            }

            Matrix4x4 local = pose.ToMatrix();
            int parent = model.Nodes[i].Parent;
            _world[i] = parent < 0 ? local : local * _world[parent];
            bones[i] = nodes[i].InverseBind * _world[i];
        }
    }

    /// <summary>
    /// What a machine's model is doing when it is this open: its position clip, looked up
    /// and not played, as Halo's devices are. Nothing if its graph has no such clip.
    /// </summary>
    /// <param name="position">From 0 for shut to 1 for open.</param>
    public static Playing FindDevicePlaying(AnimationGraphTag? graph, float position) =>
        graph is not null && (uint)graph.DevicePosition < (uint)graph.Animations.Count
            ? new Playing(graph, graph.DevicePosition, Math.Clamp(position, 0, 1) * graph.GetDuration(graph.DevicePosition), Holds: true)
            : default;

    /// <summary>
    /// What a player's arms are playing, from what the player is doing. The layers are the
    /// usual ones: idle underneath with moving mixed in by speed, and over them one of
    /// reloading, throwing, readying or firing. Reloading comes first, and of the others
    /// whichever started last. Nothing if the graph has no first-person idle.
    /// </summary>
    /// <param name="graph">The first-person clips of the weapon in hand.</param>
    public static Playing FindFirstPersonPlaying(AnimationGraphTag? graph, in FirstPersonState state)
    {
        if (graph is null || graph.FindFirstPerson(FirstPersonAction.Idle) is not (>= 0 and int idle))
        {
            return default;
        }

        int moving = graph.FindFirstPerson(FirstPersonAction.Moving);
        (int over, float overSeconds) = (-1, 0);
        if (state.Reloaded >= 0 && graph.FindFirstPerson(FirstPersonAction.ReloadFull) is >= 0 and int reload)
        {
            // Stretched to take as long as reloading does, however long the clip is.
            (over, overSeconds) = (reload, Math.Min(state.Reloaded, 1) * graph.GetDuration(reload));
        }
        else
        {
            Consider(graph, FirstPersonAction.Fire1, state.SinceShot, ref over, ref overSeconds);
            Consider(graph, FirstPersonAction.Ready, state.SinceReady, ref over, ref overSeconds);
            Consider(graph, FirstPersonAction.ThrowGrenade, state.SinceThrow, ref over, ref overSeconds);
            Consider(graph, FirstPersonAction.Melee, state.SinceMelee, ref over, ref overSeconds);
        }

        return moving >= 0
            ? new Playing(graph, moving, state.Seconds, idle, state.Seconds, over, overSeconds, Mix: Math.Clamp(state.Speed, 0, 1))
            : new Playing(graph, idle, state.Seconds, Overlay: over, OverlaySeconds: overSeconds, Mix: 1);
    }

    /// <summary>Takes a clip to lay over if it is still playing and started after the one already chosen.</summary>
    private static void Consider(AnimationGraphTag graph, FirstPersonAction action, float since, ref int over, ref float overSeconds)
    {
        if (since >= 0 && graph.FindFirstPerson(action) is >= 0 and int clip && since < graph.GetDuration(clip) && (over < 0 || since < overSeconds))
        {
            (over, overSeconds) = (clip, since);
        }
    }

    /// <summary>The same, for a model that is only playing one clip.</summary>
    public void FindBones(
        ModelTag model, AnimationGraphTag? graph, int animation, float seconds, int lastAnimation, float lastSeconds, Span<Matrix4x4> bones) =>
        FindBones(model, new Playing(graph, animation, seconds, lastAnimation, lastSeconds), bones);

    /// <summary>
    /// Where a marker is and how it is turned, compared with its model, as the bones
    /// were left by the last call to <see cref="FindBones(ModelTag, in Playing, Span{Matrix4x4})"/> for that model.
    /// </summary>
    public Matrix4x4 FindMarker(ModelTag model, int marker)
    {
        ModelMarker place = model.Markers[marker];
        Matrix4x4 local = Matrix4x4.CreateFromQuaternion(Angles.ToQuaternion(place.Rotation)) * Matrix4x4.CreateTranslation(place.Position);
        return (uint)place.Node < (uint)model.Nodes.Count ? local * _world[place.Node] : local;
    }

    /// <summary>
    /// Where a bone is compared with its model, as the bones were left by the last call to
    /// <see cref="FindBones(ModelTag, in Playing, Span{Matrix4x4})"/> for that model.
    /// </summary>
    public Matrix4x4 FindNode(int node) => _world[node];

    /// <summary>
    /// Where a marker is compared with its model when nothing is moving the model.
    /// Only valid when the model's <see cref="ModelTag.FindDataProblem"/> returns null.
    /// </summary>
    public static Matrix4x4 FindRestMarker(ModelTag model, int marker)
    {
        ModelMarker place = model.Markers[marker];
        Matrix4x4 result = Matrix4x4.CreateFromQuaternion(Angles.ToQuaternion(place.Rotation)) * Matrix4x4.CreateTranslation(place.Position);
        for (int node = place.Node; (uint)node < (uint)model.Nodes.Count; node = model.Nodes[node].Parent)
        {
            result *= model.NodeData[node].Rest.ToMatrix();
        }

        return result;
    }

    /// <summary>
    /// Where something held goes, compared with the model holding it: its grip marker on
    /// the holder's hand marker, as in Halo. With no grip marker, its own middle goes
    /// there. Null if the holder has no such hand marker. The holder's bones are as the
    /// last call to <see cref="FindBones(ModelTag, in Playing, Span{Matrix4x4})"/> left them.
    /// </summary>
    /// <param name="held">What is held, or null. Its <see cref="ModelTag.FindDataProblem"/> must return null.</param>
    public Matrix4x4? FindHeld(ModelTag holder, string handMarker, ModelTag? held, string gripMarker)
    {
        if (holder.FindMarker(handMarker) is not (>= 0 and int hand))
        {
            return null;
        }

        Matrix4x4 place = FindMarker(holder, hand);
        return held is not null && held.FindMarker(gripMarker) is >= 0 and int grip
            && Matrix4x4.Invert(FindRestMarker(held, grip), out Matrix4x4 toGrip)
            ? toGrip * place
            : place;
    }

    /// <summary>Lets the clip that is laid over take the bones it moves, easing in and out again.</summary>
    private void LayOver(AnimationGraphTag graph, in Playing playing)
    {
        if ((uint)playing.Overlay >= (uint)graph.Animations.Count)
        {
            return;
        }

        float length = graph.GetDuration(playing.Overlay);
        if (playing.OverlaySeconds < 0 || playing.OverlaySeconds >= length)
        {
            return;
        }

        // A clip as short as one shot has no time to ease for long.
        float share = Math.Min(
            playing.OverlaySeconds / Math.Min(OverlayIn, length / 3), (length - playing.OverlaySeconds) / Math.Min(OverlayOut, length / 3));
        share = Math.Clamp(share, 0, 1);
        Sample(graph, playing.Overlay, playing.OverlaySeconds, _other, loops: false);
        for (int i = 0; i < graph.Nodes.Count; i++)
        {
            if (graph.Moves(playing.Overlay, i))
            {
                _pose[i] = NodePose.Blend(_pose[i], _other[i], share);
            }
        }
    }

    /// <summary>
    /// Adds the turn that looking up or down takes. The aiming clip is not played: its
    /// frames run evenly from straight down to straight up, and the one for the pitch
    /// is looked up. What is added is how that frame differs from the level one in the middle.
    /// </summary>
    private void Aim(AnimationGraphTag graph, in Playing playing)
    {
        if ((uint)playing.Aim >= (uint)graph.Animations.Count || graph.Animations[playing.Aim].FrameCount < 3)
        {
            return;
        }

        ReadOnlySpan<NodePose> frames = graph.GetFrames(playing.Aim);
        int bones = graph.Nodes.Count;
        int last = graph.Animations[playing.Aim].FrameCount - 1;
        float at = Math.Clamp((playing.Pitch / MathF.PI + 0.5f) * last, 0, last);
        int first = Math.Min((int)at, last - 1);
        int level = last / 2;
        for (int i = 0; i < bones; i++)
        {
            if (graph.Moves(playing.Aim, i))
            {
                Quaternion looked = Quaternion.Slerp(frames[first * bones + i].Rotation, frames[(first + 1) * bones + i].Rotation, at - first);
                Quaternion added = Quaternion.Concatenate(Quaternion.Inverse(frames[level * bones + i].Rotation), looked);
                _pose[i] = _pose[i] with { Rotation = Quaternion.Normalize(Quaternion.Concatenate(_pose[i].Rotation, added)) };
            }
        }
    }

    /// <summary>
    /// True if a graph's clips move any of a model's bones, which they do by name. Clips
    /// made for another skeleton move none, and would leave the model standing at rest.
    /// </summary>
    public bool CanMove(ModelTag model, AnimationGraphTag graph) => FindMap(model, graph) is int[] map && Array.Exists(map, bone => bone >= 0);

    /// <summary>For each of a model's bones, the bone of the same name in a graph, or -1. Null if the graph cannot be used.</summary>
    private int[]? FindMap(ModelTag model, AnimationGraphTag graph)
    {
        if (_maps.TryGetValue((model, graph), out int[]? map))
        {
            return map;
        }

        if (_maps.Count >= 64)
        {
            // Reloading tags makes new ones. Start again and not keep the old for ever.
            _maps.Clear();
        }

        if (graph.FindDataProblem() is null)
        {
            map = new int[model.Nodes.Count];
            for (int i = 0; i < map.Length; i++)
            {
                map[i] = -1;
                for (int other = 0; other < graph.Nodes.Count; other++)
                {
                    if (graph.Nodes[other].Name == model.Nodes[i].Name)
                    {
                        map[i] = other;
                        break;
                    }
                }
            }
        }

        _maps.Add((model, graph), map);
        return map;
    }
}
