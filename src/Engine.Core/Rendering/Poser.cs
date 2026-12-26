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
/// clip laid over it on the bones that clip moves, then the turn that aiming adds,
/// and last a limb bent to reach the weapon it holds.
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
    private readonly Matrix4x4[] _local = new Matrix4x4[ModelTag.MaxNodes];

    // What the last call to FindBones laid over the pose, so that a limb can let go of the weapon while a clip moves it.
    private AnimationGraphTag? _overGraph;
    private int[]? _overMap;
    private int _over = -1;
    private float _overShare;
    private AnimationGraphTag? _customGraph;
    private int[]? _customMap;
    private int _customClip = -1;
    private float _customShare;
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
        (_overGraph, _overMap, _over, _overShare) = (graph, map, -1, 0);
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

        (_customGraph, _customMap, _customClip, _customShare) =
            (custom, customMap, playing.Custom, customMap is null ? 0 : Math.Min(playing.CustomShare, 1));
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
            _local[i] = local;
            _world[i] = parent < 0 ? local : local * _world[parent];
            bones[i] = nodes[i].InverseBind * _world[i];
        }
    }

    // ---- Vehicles ----

    /// <summary>
    /// Works out a vehicle's bones from its landing clip, which holds two things one
    /// after the other: its legs coming down, and then its hatch opening. Each is
    /// looked up by its own number and never played, as a machine's position is. The
    /// bones that the hatch's frames move are taken from where the hatch has got to,
    /// and every other bone from where the legs have got to. So the hatch can open in
    /// the air and the legs come down with it shut, though the clip shows neither.
    /// A vehicle with no such clip stands at rest.
    /// </summary>
    /// <param name="landing">How far its legs are down, from 0 to 1.</param>
    /// <param name="hatch">How far its hatch is open, from 0 to 1.</param>
    public void FindVehicleBones(ModelTag model, VehicleTag vehicle, float landing, float hatch, Span<Matrix4x4> bones)
    {
        AnimationGraphTag? graph = vehicle.AnimationGraph.Tag;
        int clip = graph is null ? -1 : FindLandingClip(graph);
        if (clip < 0)
        {
            FindBones(model, default, bones);
            return;
        }

        int[]? map = FindMap(model, graph!);
        float rate = graph!.Animations[clip].FramesPerSecond;
        TagBounds legs = vehicle.LandingFrames;
        TagBounds door = vehicle.HatchFrames;
        Sample(graph, clip, (legs.Min + (legs.Max - legs.Min) * Math.Clamp(landing, 0, 1)) / rate, _pose, loops: false);
        if (door.Max > door.Min)
        {
            // Whatever is in a different place at the two ends of the hatch's frames is part of the hatch.
            Sample(graph, clip, door.Min / rate, _other, loops: false);
            Sample(graph, clip, door.Max / rate, _custom, loops: false);
            for (int i = 0; i < graph.Nodes.Count; i++)
            {
                if (_other[i] != _custom[i])
                {
                    _pose[i] = NodePose.Blend(_other[i], _custom[i], Math.Clamp(hatch, 0, 1));
                }
            }
        }

        (_overGraph, _overMap, _over, _overShare) = (graph, map, -1, 0);
        (_customGraph, _customMap, _customClip, _customShare) = (null, null, -1, 0);
        ReadOnlySpan<ModelNodeData> nodes = model.NodeData;
        for (int i = 0; i < nodes.Length; i++)
        {
            Matrix4x4 local = (map is not null && map[i] >= 0 ? _pose[map[i]] : nodes[i].Rest).ToMatrix();
            int parent = model.Nodes[i].Parent;
            _local[i] = local;
            _world[i] = parent < 0 ? local : local * _world[parent];
            bones[i] = nodes[i].InverseBind * _world[i];
        }
    }

    /// <summary>Which of a graph's clips is the one a vehicle's legs and hatch are looked up in, or -1.</summary>
    public static int FindLandingClip(AnimationGraphTag graph) =>
        (uint)graph.VehicleLanding < (uint)graph.Animations.Count ? graph.VehicleLanding : -1;

    // ---- Reaching ----

    /// <summary>
    /// Bends a holder's limbs so that they reach the weapon it holds, as Halo's IK
    /// points do. Call after <see cref="FindBones(ModelTag, in Playing, Span{Matrix4x4})"/>
    /// for the holder. A point whose marker either model lacks is left as the clips have it.
    /// </summary>
    /// <param name="held">What is held. Its <see cref="ModelTag.FindDataProblem"/> must return null.</param>
    /// <param name="place">Where it is compared with the holder: what <see cref="FindHeld"/> gave.</param>
    /// <param name="bones">The holder's bones, which are worked out again for the ones that moved.</param>
    public void ReachFor(ModelTag holder, TagBlock<AnimationIkPoint> points, ModelTag held, Matrix4x4 place, Span<Matrix4x4> bones)
    {
        for (int i = 0; i < points.Count; i++)
        {
            if (holder.FindMarker(points[i].Marker) is >= 0 and int marker && held.FindMarker(points[i].AttachToMarker) is >= 0 and int to)
            {
                Reach(holder, marker, FindRestMarker(held, to) * place, bones);
            }
        }
    }

    /// <summary>
    /// Pulls one of a model's markers to a place by bending the two bones above the
    /// bone it is on, which can be worked out exactly. The joint between them stays
    /// on the side the clips had it. The bone with the marker is turned to match the
    /// place. If the place is out of reach, the limb goes straight towards it and
    /// stops. While a clip that is laid over the others is moving the limb, it lets
    /// go by as much as that clip has taken over.
    /// </summary>
    /// <param name="target">Where the marker should be and how turned, compared with the model.</param>
    /// <returns>False if nothing was moved: the marker is on no bone, or on one with fewer than two above it.</returns>
    public bool Reach(ModelTag model, int marker, Matrix4x4 target, Span<Matrix4x4> bones)
    {
        ModelMarker place = model.Markers[marker];
        int end = place.Node;
        int mid = (uint)end < (uint)model.Nodes.Count ? model.Nodes[end].Parent : -1;
        int root = mid < 0 ? -1 : model.Nodes[mid].Parent;
        float share = root < 0 ? 0 : FindReachShare(root, mid, end);
        Matrix4x4 local = Matrix4x4.CreateFromQuaternion(Angles.ToQuaternion(place.Rotation)) * Matrix4x4.CreateTranslation(place.Position);
        if (share <= 0
            || !Matrix4x4.Decompose(local * _world[end], out _, out Quaternion fromTurn, out Vector3 from)
            || !Matrix4x4.Decompose(target, out _, out Quaternion toTurn, out Vector3 to)
            || !Matrix4x4.Decompose(_world[root], out Vector3 rootScale, out Quaternion rootTurn, out Vector3 a)
            || !Matrix4x4.Decompose(_world[mid], out Vector3 midScale, out Quaternion midTurn, out Vector3 b)
            || !Matrix4x4.Decompose(_world[end], out Vector3 endScale, out _, out Vector3 c))
        {
            return false;
        }

        // Part of the way there, while a clip has the limb.
        Vector3 wanted = Vector3.Lerp(from, to, share);
        Quaternion wantedTurn = Quaternion.Normalize(Quaternion.Slerp(fromTurn, toTurn, share));

        // Where the bone itself has to be, and how turned, for its marker to be there.
        Quaternion endTurn = Quaternion.Normalize(Quaternion.Concatenate(Quaternion.Inverse(Angles.ToQuaternion(place.Rotation)), wantedTurn));
        Vector3 goal = wanted - Vector3.Transform(place.Position * endScale, endTurn);

        // A triangle with two sides known and the third from the first joint to the goal.
        float upper = Vector3.Distance(a, b);
        float lower = Vector3.Distance(b, c);
        Vector3 along = goal - a;
        float distance = along.Length();
        if (upper < 1e-5f || lower < 1e-5f || distance < 1e-5f)
        {
            return false;
        }

        along /= distance;
        float slack = (upper + lower) * 1e-4f;
        distance = Math.Clamp(distance, MathF.Abs(upper - lower) + slack, upper + lower - slack);
        goal = a + along * distance;

        // The middle joint bends the way it already does. A limb that is dead straight bends downwards.
        Vector3 bend = b - a - along * Vector3.Dot(b - a, along);
        if (bend.LengthSquared() < 1e-8f)
        {
            bend = -Vector3.UnitY - along * Vector3.Dot(-Vector3.UnitY, along);
            bend = bend.LengthSquared() < 1e-8f ? Vector3.UnitZ : bend;
        }

        float reach = (upper * upper - lower * lower + distance * distance) / (2 * distance);
        Vector3 joint = a + along * reach + Vector3.Normalize(bend) * MathF.Sqrt(Math.Max(upper * upper - reach * reach, 0));

        // Each of the two bones turns by what takes it from where it pointed to where it points now.
        _world[root] = Place(rootScale, Quaternion.Concatenate(rootTurn, FindTurn(b - a, joint - a)), a);
        Matrix4x4 middle = Place(midScale, Quaternion.Concatenate(midTurn, FindTurn(c - b, goal - joint)), joint);
        Matrix4x4 last = Place(endScale, endTurn, goal);
        ReadOnlySpan<ModelNodeData> nodes = model.NodeData;
        bones[root] = nodes[root].InverseBind * _world[root];
        Span<bool> hangs = stackalloc bool[nodes.Length];
        hangs[root] = true;
        for (int i = root + 1; i < nodes.Length; i++)
        {
            // Whatever hangs from them, such as fingers, goes along. Nothing else is touched, so that one limb
            // reaching does not undo another that reached before it.
            int parent = model.Nodes[i].Parent;
            hangs[i] = parent >= 0 && hangs[parent];
            if (hangs[i])
            {
                _world[i] = i == mid ? middle : i == end ? last : _local[i] * _world[parent];
                bones[i] = nodes[i].InverseBind * _world[i];
            }
        }

        return true;
    }

    /// <summary>
    /// Keeps a machine's feet where they are while the rest of it has sunk, as when a
    /// walking machine kneels: every marker whose name starts with
    /// <see cref="ModelTag.FootMarker"/> is put back up by as much as the model has
    /// gone down, and the two bones above its bone bend to let it. So the legs fold
    /// and the feet stay on the ground. Call after
    /// <see cref="FindBones(ModelTag, in Playing, Span{Matrix4x4})"/> for the model.
    /// </summary>
    /// <param name="lift">How far the model has sunk, as the way back up, measured in the model's own directions.</param>
    /// <returns>How many feet were planted.</returns>
    public int PlantFeet(ModelTag model, Vector3 lift, Span<Matrix4x4> bones)
    {
        int planted = 0;
        for (int i = 0; i < model.Markers.Count; i++)
        {
            if (model.Markers[i].Name.StartsWith(ModelTag.FootMarker, StringComparison.Ordinal)
                && Reach(model, i, FindMarker(model, i) * Matrix4x4.CreateTranslation(lift), bones))
            {
                planted++;
            }
        }

        return planted;
    }

    /// <summary>How much of a limb's reach is left to it, from 0 to 1, by what the last pose laid over its three bones.</summary>
    private float FindReachShare(int root, int mid, int end)
    {
        float share = 1;
        if (_over >= 0 && _overGraph is not null && _overMap is not null && (Moves(_overGraph, _overMap, _over, root)
            || Moves(_overGraph, _overMap, _over, mid) || Moves(_overGraph, _overMap, _over, end)))
        {
            share *= 1 - _overShare;
        }

        if (_customClip >= 0 && _customGraph is not null && _customMap is not null && (Moves(_customGraph, _customMap, _customClip, root)
            || Moves(_customGraph, _customMap, _customClip, mid) || Moves(_customGraph, _customMap, _customClip, end)))
        {
            share *= 1 - _customShare;
        }

        return share;

        static bool Moves(AnimationGraphTag graph, int[] map, int clip, int node) => map[node] >= 0 && graph.Moves(clip, map[node]);
    }

    private static Matrix4x4 Place(Vector3 scale, Quaternion turn, Vector3 position) =>
        Matrix4x4.CreateScale(scale) * Matrix4x4.CreateFromQuaternion(Quaternion.Normalize(turn)) * Matrix4x4.CreateTranslation(position);

    /// <summary>The smallest turn that takes one direction to another.</summary>
    private static Quaternion FindTurn(Vector3 from, Vector3 to)
    {
        Vector3 axis = Vector3.Cross(from, to);
        float length = axis.Length();
        return length < 1e-8f ? Quaternion.Identity : Quaternion.CreateFromAxisAngle(axis / length, MathF.Atan2(length, Vector3.Dot(from, to)));
    }

    /// <summary>
    /// What a machine's model is doing when it is this open: its position clip, looked up
    /// and not played, as Halo's devices are. Nothing if its graph has no such clip.
    /// </summary>
    /// <param name="position">From 0 for shut to 1 for open.</param>
    /// <param name="track">Which of its clips it is going by: 0 for the device position clip, or one more than the place of another track.</param>
    public static Playing FindDevicePlaying(AnimationGraphTag? graph, float position, int track = 0) =>
        graph is not null && graph.FindDeviceClip(track) is int clip && (uint)clip < (uint)graph.Animations.Count
            ? new Playing(graph, clip, Math.Clamp(position, 0, 1) * graph.GetDuration(clip), Holds: true)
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
        (_over, _overShare) = (playing.Overlay, share);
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
