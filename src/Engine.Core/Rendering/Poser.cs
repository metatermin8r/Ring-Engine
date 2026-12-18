using System.Numerics;
using Engine.Core.Tags;

namespace Engine.Core.Rendering;

/// <summary>
/// Works out where a model's bones are from the clip it is playing. Only front-ends
/// use this. The simulation knows which clip and since when, and never a pose, so
/// nothing here can change how a level plays out (Law 3).
/// </summary>
public sealed class Poser
{
    /// <summary>How long one clip takes to give way to the next.</summary>
    public const float BlendSeconds = 0.18f;

    private readonly NodePose[] _pose = new NodePose[ModelTag.MaxNodes];
    private readonly NodePose[] _before = new NodePose[ModelTag.MaxNodes];
    private readonly Matrix4x4[] _world = new Matrix4x4[ModelTag.MaxNodes];
    private readonly Dictionary<(ModelTag Model, AnimationGraphTag Graph), int[]?> _maps = [];

    /// <summary>Where every bone of a clip is at some time, compared with its parent. A clip goes round for ever.</summary>
    /// <param name="pose">One for each of the graph's bones.</param>
    public static void Sample(AnimationGraphTag graph, int animation, float seconds, Span<NodePose> pose)
    {
        AnimationClip clip = graph.Animations[animation];
        ReadOnlySpan<NodePose> frames = graph.GetFrames(animation);
        int bones = graph.Nodes.Count;

        // The last frame is the first again, so one time round is one frame less than there are.
        int last = clip.FrameCount - 1;
        float at = last == 0 ? 0 : seconds * clip.FramesPerSecond;
        at = last == 0 ? 0 : at - MathF.Floor(at / last) * last;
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
    /// <param name="animation">The clip, or -1 for none.</param>
    /// <param name="seconds">How long that clip has been playing.</param>
    /// <param name="lastAnimation">The clip it was playing before, or -1. It eases from that one into this one.</param>
    /// <param name="lastSeconds">How long that one had been playing by now.</param>
    /// <param name="bones">One for each of the model's bones.</param>
    public void FindBones(
        ModelTag model, AnimationGraphTag? graph, int animation, float seconds, int lastAnimation, float lastSeconds, Span<Matrix4x4> bones)
    {
        int[]? map = graph is null ? null : FindMap(model, graph);
        bool isPlaying = map is not null && (uint)animation < (uint)graph!.Animations.Count;
        if (isPlaying)
        {
            Sample(graph!, animation, seconds, _pose);
            float share = Math.Clamp(seconds / BlendSeconds, 0, 1);
            if (share < 1 && (uint)lastAnimation < (uint)graph!.Animations.Count)
            {
                // Slow at both ends, which hides the join better than a straight slide.
                share = share * share * (3 - 2 * share);
                Sample(graph, lastAnimation, lastSeconds, _before);
                for (int i = 0; i < graph.Nodes.Count; i++)
                {
                    _pose[i] = NodePose.Blend(_before[i], _pose[i], share);
                }
            }
        }

        ReadOnlySpan<ModelNodeData> nodes = model.NodeData;
        for (int i = 0; i < nodes.Length; i++)
        {
            // A bone the clips say nothing about stays where the model has it.
            Matrix4x4 local = (isPlaying && map![i] >= 0 ? _pose[map[i]] : nodes[i].Rest).ToMatrix();
            int parent = model.Nodes[i].Parent;
            _world[i] = parent < 0 ? local : local * _world[parent];
            bones[i] = nodes[i].InverseBind * _world[i];
        }
    }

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
