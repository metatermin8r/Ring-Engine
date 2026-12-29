using Engine.Core.Tags;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Engine.Core.Rendering;

/// <summary>
/// The fog planes a picture is drawn through, as the engine's shaders are given them:
/// the nearest few to the camera. Every shader that draws something in the level is
/// sent the same ones, so that a surface, the light added to it and the shadow on it
/// are all hidden alike.
/// </summary>
internal sealed class FogPlanes
{
    /// <summary>No planes at all.</summary>
    public static readonly FogPlanes None = new();

    private readonly Vector4[] _side = new Vector4[SurfaceEffect.Planes];
    private readonly Vector4[] _rise = new Vector4[SurfaceEffect.Planes];
    private readonly Vector4[] _fog = new Vector4[SurfaceEffect.Planes];
    private readonly Vector4[] _color = new Vector4[SurfaceEffect.Planes];
    private readonly float[] _distance = new float[SurfaceEffect.Planes];
    private readonly Vector4[] _colorSent = new Vector4[SurfaceEffect.Planes];

    /// <summary>How many are in use.</summary>
    public int Count { get; private set; }

    /// <summary>How far under a plane its fog is taken to go, for telling whether any of it is in view.</summary>
    private const float Deep = 1000;

    /// <summary>Picks the planes of a level that are nearest the camera, as many as the shaders have room for.</summary>
    /// <param name="view">What the camera sees, to leave out a plane whose fog is nowhere in it. Null to leave none out.</param>
    /// <param name="hidden">The numbers of any that an editor has hidden, or null.</param>
    public void Find(ScenarioTag scenario, System.Numerics.Vector3 eye, BoundingFrustum? view = null, HashSet<int>? hidden = null)
    {
        Count = 0;
        Array.Clear(_color);
        for (int i = 0; i < scenario.FogPlanes.Count; i++)
        {
            FogPlane plane = scenario.FogPlanes[i];
            if (hidden?.Contains(i) == true || plane.Fog is not { Slot.State: TagState.Loaded, Tag: FogTag fog } || fog.MaximumDensity <= 0)
            {
                continue;
            }

            if (view is not null)
            {
                // A line of sight to anything in the picture stays inside what the camera sees. So fog that is
                // nowhere in that hides nothing in it.
                var low = new System.Numerics.Vector3(float.MaxValue);
                var high = new System.Numerics.Vector3(float.MinValue);
                for (int corner = 0; corner < 4; corner++)
                {
                    System.Numerics.Vector3 edge = plane.FindCorner(corner);
                    (low, high) = (System.Numerics.Vector3.Min(low, edge), System.Numerics.Vector3.Max(high, edge));
                }

                low.Y -= Deep;
                if (!view.Intersects(new BoundingBox(low, high)))
                {
                    continue;
                }
            }

            // Kept in order of how near each is, the furthest dropping off the end.
            float distance = plane.FindDistance(fog, eye);
            int at = Math.Min(Count, SurfaceEffect.Planes - 1);
            if (Count == SurfaceEffect.Planes && _distance[at] <= distance)
            {
                continue;
            }

            for (; at > 0 && _distance[at - 1] > distance; at--)
            {
                (_side[at], _rise[at], _fog[at], _color[at], _distance[at]) = (_side[at - 1], _rise[at - 1], _fog[at - 1], _color[at - 1], _distance[at - 1]);
            }

            (_side[at], _rise[at], _fog[at]) = FindLines(plane, fog);
            (_color[at], _distance[at]) = (new Vector4(fog.Color.Red, fog.Color.Green, fog.Color.Blue, 1), distance);
            Count = Math.Min(Count + 1, SurfaceEffect.Planes);
        }
    }

    /// <summary>
    /// How much of a place the fog under one of the planes hides, seen from the camera. This is what the shaders
    /// work out for every pixel, done here for things that are drawn one small piece at a time: particles and weather.
    /// </summary>
    /// <param name="index">Which plane, less than <see cref="Count"/>.</param>
    public float FindHidden(int index, System.Numerics.Vector3 eye, System.Numerics.Vector3 place)
    {
        // Where along the line of sight, from 0 at the camera to 1 at the place, it is inside the plane's edges.
        (float first, float last) = (0, 1);
        Narrow(Measure(_side[index], eye), Measure(_side[index], place), ref first, ref last);
        Narrow(Measure(_rise[index], eye), Measure(_rise[index], place), ref first, ref last);

        // And where it is under the plane.
        float eyeDepth = _fog[index].X - eye.Y;
        float step = Apart(_fog[index].X - place.Y - eyeDepth);
        float crosses = -eyeDepth / step;
        (first, last) = step > 0 ? (MathF.Max(first, crosses), last) : (first, MathF.Min(last, crosses));

        // The part in the fog: how far it runs along the level, in opaque distances, and how far down or up, in opaque depths.
        System.Numerics.Vector3 run = (place - eye) * MathF.Max(last - first, 0);
        float along = new System.Numerics.Vector2(run.X, run.Z).Length() * _fog[index].Z;
        float down = MathF.Abs(run.Y) * _fog[index].W;
        return _fog[index].Y * Math.Clamp(MathF.Sqrt(along * along + down * down), 0, 1);

        static float Measure(Vector4 line, System.Numerics.Vector3 at) => line.X * at.X + line.Y * at.Y + line.Z * at.Z + line.W;

        // Keeps the part of the line that is between -1 and 1, measured across the plane.
        static void Narrow(float from, float to, ref float first, ref float last)
        {
            float step = Apart(to - from);
            (float one, float other) = ((-1 - from) / step, (1 - from) / step);
            (first, last) = (MathF.Max(first, MathF.Min(one, other)), MathF.Min(last, MathF.Max(one, other)));
        }

        // A number that is never too near nothing to divide by, and keeps its sign.
        static float Apart(float value) => MathF.Abs(value) < 0.000001f ? 0.000001f : value;
    }

    /// <summary>
    /// Lays the fog under every plane over the color of something at a place: it fades to the fog's color, or
    /// to nothing if it is added to the picture as a glow is.
    /// </summary>
    public System.Numerics.Vector3 Hide(System.Numerics.Vector3 color, System.Numerics.Vector3 eye, System.Numerics.Vector3 place, bool adds = false)
    {
        for (int i = 0; i < Count; i++)
        {
            float hidden = FindHidden(i, eye, place);
            color = adds ? color * (1 - hidden) : System.Numerics.Vector3.Lerp(color, new System.Numerics.Vector3(_color[i].X, _color[i].Y, _color[i].Z), hidden);
        }

        return color;
    }

    /// <summary>Sends the planes to one of the engine's shaders.</summary>
    /// <param name="fadeTo">What the fog fades things to, where that is not its own color: see <see cref="SurfaceEffect.FadeTo"/>.</param>
    public void Send(Effect shader, Vector3? fadeTo = null) => Send(shader, fadeTo, _colorSent);

    /// <param name="colors">Room to work in, so that two effects sending at once do not share it.</param>
    public void Send(Effect shader, Vector3? fadeTo, Vector4[] colors)
    {
        for (int i = 0; i < SurfaceEffect.Planes; i++)
        {
            colors[i] = fadeTo is Vector3 to ? new Vector4(to, _color[i].W) : _color[i];
        }

        shader.Parameters["PlanesInUse"]?.SetValue((float)Count);
        shader.Parameters["PlaneSide"]?.SetValue(_side);
        shader.Parameters["PlaneRise"]?.SetValue(_rise);
        shader.Parameters["PlaneFog"]?.SetValue(_fog);
        shader.Parameters["PlaneColor"]?.SetValue(colors);
    }

    /// <summary>
    /// A fog plane as a shader is given it. A place times the first three numbers of the first, plus the
    /// fourth, is how far across the plane the place is, from -1 at one edge to 1 at the other. The second is
    /// the same along the plane. The third is its height, maximum density, and one over each of its opaque
    /// distance and depth.
    /// </summary>
    internal static (Vector4 Side, Vector4 Rise, Vector4 Fog) FindLines(FogPlane plane, FogTag fog)
    {
        (float sin, float cos) = MathF.SinCos(plane.Rotation.X * (MathF.PI / 180));
        var side = new System.Numerics.Vector3(cos, 0, -sin) / (plane.Width / 2);
        var rise = new System.Numerics.Vector3(sin, 0, cos) / (plane.Length / 2);
        return (
            new Vector4(side.X, side.Y, side.Z, -System.Numerics.Vector3.Dot(plane.Position, side)),
            new Vector4(rise.X, rise.Y, rise.Z, -System.Numerics.Vector3.Dot(plane.Position, rise)),
            new Vector4(plane.Position.Y, Math.Clamp(fog.MaximumDensity, 0, 1), 1 / MathF.Max(fog.OpaqueDistance, 0.01f), 1 / MathF.Max(fog.OpaqueDepth, 0.01f)));
    }
}
