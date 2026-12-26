using Engine.Core.Objects;
using Engine.Core.Simulation;
using Engine.Core.Tags;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Engine.Core.Rendering;

/// <summary>
/// Draws a level's sky, and hides what is far away in its fog. Both come from the
/// level's sky tag, as in Halo, and neither is anything the game knows about: the
/// same level plays out the same in clear air.
/// </summary>
public sealed partial class LevelRenderer
{
    /// <summary>
    /// Going in under a roof or out from under one, the fog changes from one kind to the other over this much
    /// movement of the camera. Halo fades between skies over a distance too. This number is ours.
    /// </summary>
    private const float FogFadeDistance = 10;

    /// <summary>How far up a roof is looked for.</summary>
    private const float RoofReach = 200;

    /// <summary>How far outside the picture a light can be and still throw some of its flare across it, as a share of the picture.</summary>
    private const float FlareMargin = 0.25f;

    /// <summary>A flare takes about this many frames to come up or die away, so that a post crossing the sun does not make it blink.</summary>
    private const float FlareEase = 0.2f;

    /// <summary>How many beams a flare with the sun flag has, and how far the long ones reach, as a share of the picture's height.</summary>
    private const int SunBeams = 14;
    private const float SunBeamLength = 0.55f;

    private readonly float[] _flareShown = new float[SkyTag.MaxLights];

    // Where each light's flare is drawn: toward the light, or toward a marker on the sky's model. Null for one that is not drawn.
    private readonly System.Numerics.Vector3?[] _flareToward = new System.Numerics.Vector3?[SkyTag.MaxLights];
    private readonly System.Numerics.Matrix4x4[] _skyBones = new System.Numerics.Matrix4x4[ModelTag.MaxNodes];
    private readonly FlareSpot[] _flareSpots = new FlareSpot[LensFlareTag.MaxReflections];
    private VertexPositionColorTexture[] _flareVertices = new VertexPositionColorTexture[LensFlareTag.MaxReflections * 6];
    private BasicEffect? _flareEffect;
    private readonly VertexPositionColor[] _sheetVertices = new VertexPositionColor[SunBeams * 3];
    private readonly FogPlanes _fogPlanes = new();
    private BasicEffect? _sheetEffect;
    private SkyFog _fog;
    private Vector3 _fogColor;
    private float _indoorShare;
    private object? _fogOf;
    private System.Numerics.Vector3 _fogEye;

    /// <summary>The fog the level was last drawn with.</summary>
    internal SkyFog Fog => _fog;

    /// <summary>
    /// Draws the sky's model round the camera, before anything else and in front of nothing,
    /// so that everything else is drawn over it. It is as bright as it was made, wherever the sun is.
    /// </summary>
    /// <param name="seconds">How long the level has been running, which is what moves a sky that moves.</param>
    private void DrawSky(SkyTag? sky, System.Numerics.Vector3 eye, float seconds)
    {
        // A flare is where its light is, unless it names a marker.
        for (int i = 0; i < SkyTag.MaxLights; i++)
        {
            _flareToward[i] = sky is not null && i < sky.Lights.Count && sky.Lights[i].LensFlareMarkerName.Length == 0 ? sky.Lights[i].Direction : null;
        }

        if (sky?.Model is not { Slot.State: TagState.Loaded, Tag: ModelTag model } || GetModelMesh(model) is not Mesh { IsEmpty: false } mesh)
        {
            return;
        }

        if (model.HasSkeleton)
        {
            // As in Halo, the sky's clips go round by the level's own clock: stop the level, and the clouds stop.
            Playing playing = sky.FindPlaying(seconds) is var (graph, animation, at) && _poser.CanMove(model, graph)
                ? new Playing(graph, animation, at)
                : default;
            _poser.FindBones(model, playing, _bones);
        }

        for (int i = 0; i < Math.Min(sky.Lights.Count, SkyTag.MaxLights); i++)
        {
            // A flare on a marker goes where the model's first clip has taken that marker.
            if (sky.Lights[i].LensFlareMarkerName is { Length: > 0 } name && model.FindMarker(name) is >= 0 and int marker)
            {
                System.Numerics.Vector3 at = (model.HasSkeleton ? _poser.FindMarker(model, marker) : Poser.FindRestMarker(model, marker)).Translation;
                _flareToward[i] = at.LengthSquared() > 1e-6f ? System.Numerics.Vector3.Normalize(at) : null;
            }
        }

        // Each clip after the first takes over the bones it moves, and whatever hangs from them.
        Span<bool> moved = stackalloc bool[model.Nodes.Count];
        for (int which = 1; model.HasSkeleton && which < sky.Animations.Count; which++)
        {
            if (sky.FindPlaying(seconds, which) is not var (graph, animation, at) || !_poser.CanMove(model, graph))
            {
                continue;
            }

            _poser.FindBones(model, new Playing(graph, animation, at), _skyBones);
            for (int node = 0; node < model.Nodes.Count; node++)
            {
                int parent = model.Nodes[node].Parent;
                int inGraph = -1;
                for (int other = 0; other < graph.Nodes.Count && inGraph < 0; other++)
                {
                    inGraph = graph.Nodes[other].Name == model.Nodes[node].Name ? other : -1;
                }

                moved[node] = (inGraph >= 0 && graph.Moves(animation, inGraph)) || ((uint)parent < (uint)node && moved[parent]);
                if (moved[node])
                {
                    _bones[node] = _skyBones[node];
                }
            }
        }

        Brighten(_effect);
        Brighten(_skinned);
        _device.DepthStencilState = DepthStencilState.None;
        _device.RasterizerState = RasterizerState.CullNone;
        DrawPosed(model, mesh, _bones, Matrix.CreateTranslation(eye));
        _device.DepthStencilState = DepthStencilState.Default;
        _device.RasterizerState = RasterizerState.CullClockwise;
        SetLights(_effect, _sky);
        SetLights(_skinned, _sky);
    }

    /// <summary>Lights something evenly and in full, so that it is drawn in its own colors.</summary>
    private static void Brighten(SurfaceEffect effect)
    {
        effect.AmbientLightColor = Vector3.One;
        effect.ClearLight(0);
        effect.ClearLight(1);
        effect.ClearLight(2);
    }

    /// <summary>
    /// Draws the flare of each light in the sky that has one and is in view: over everything, as a lens would
    /// add it. How much of a flare shows goes by how much of a small patch round its light is clear, which is
    /// found with a few lines from the camera. Halo counts covered pixels in a square. Ours has no way to read those.
    /// </summary>
    /// <param name="seconds">How long the level has been running, which is what turns a sun's beams.</param>
    private void DrawFlares(World world, SkyTag? sky, System.Numerics.Vector3 eye, Matrix view, Matrix projection, float seconds)
    {
        if (sky is null)
        {
            return;
        }

        float aspect = _device.Viewport.AspectRatio;
        for (int i = 0; i < Math.Min(sky.Lights.Count, SkyTag.MaxLights); i++)
        {
            if (sky.Lights[i].LensFlare is not { Slot.State: TagState.Loaded, Tag: LensFlareTag flare } || _flareToward[i] is not System.Numerics.Vector3 toward)
            {
                _flareShown[i] = 0;
                continue;
            }

            Vector4 clip = Vector4.Transform(new Vector4(eye.X + toward.X * 100, eye.Y + toward.Y * 100, eye.Z + toward.Z * 100, 1), view * projection);
            bool testsNothing = (flare.Flags & LensFlareFlags.NoOcclusionTest) != 0;
            float clear = 0;
            var light = new System.Numerics.Vector2(clip.X, clip.Y) / Math.Max(clip.W, 1e-4f);
            if (clip.W > 0.01f)
            {
                // Less of it as the light leaves the picture, and none once it is well outside.
                float outside = Math.Max(MathF.Abs(light.X), MathF.Abs(light.Y)) - 1;
                float inView = testsNothing ? 1 : Math.Clamp(1 - outside / FlareMargin, 0, 1);
                clear = inView <= 0 ? 0 : testsNothing ? 1 : inView * FindClearShare(world, eye, toward, flare.OcclusionRadius);
            }

            _flareShown[i] += (clear - _flareShown[i]) * FlareEase;
            if (_flareShown[i] < 0.004f || clip.W <= 0.01f)
            {
                continue;
            }

            DrawFlare(flare, light, aspect, _flareShown[i], 1, seconds);
        }
    }

    /// <summary>Draws one flare's shapes over the picture.</summary>
    /// <param name="light">Where its light is in the picture, from -1 to 1 each way.</param>
    /// <param name="shown">How much of it shows, from 0 to 1.</param>
    /// <param name="size">How big its shapes are beside what the tag says, for a light that is far off.</param>
    private void DrawFlare(LensFlareTag flare, System.Numerics.Vector2 light, float aspect, float shown, float size, float seconds)
    {
        int count = flare.FindSpots(light, aspect, shown, _flareSpots);
        for (int spot = 0; spot < count; spot++)
        {
            FlareSpot at = _flareSpots[spot];
            var color = new Color(at.Color.X, at.Color.Y, at.Color.Z, 1f);
            for (int corner = 0; corner < 6; corner++)
            {
                (int x, int y) = corner switch { 0 => (-1, -1), 1 => (1, -1), 2 => (1, 1), 3 => (-1, -1), 4 => (1, 1), _ => (-1, 1) };
                _flareVertices[spot * 6 + corner] = new VertexPositionColorTexture(
                    new Vector3(at.Center.X + at.HalfSize.X * size * x, at.Center.Y + at.HalfSize.Y * size * y, 0), color, new Vector2(x * 0.5f + 0.5f, 0.5f - y * 0.5f));
            }
        }

        if (count == 0)
        {
            return;
        }

        BitmapTag? image = flare.Bitmap is { Slot.State: TagState.Loaded, Tag: BitmapTag { Width: > 0, Height: > 0 } found }
            && found.FindDataProblem() is null ? found : null;
        _flareEffect ??= new BasicEffect(_device) { TextureEnabled = true, VertexColorEnabled = true, LightingEnabled = false };
        (_flareEffect.World, _flareEffect.View, _flareEffect.Projection) = (Matrix.Identity, Matrix.Identity, Matrix.Identity);
        _flareEffect.Texture = image is null ? GetBlot() : GetDecalTexture(image);
        _device.BlendState = DecalAdd;
        _device.DepthStencilState = DepthStencilState.None;
        _device.RasterizerState = RasterizerState.CullNone;
        _device.SamplerStates[0] = SamplerState.LinearClamp;
        _device.Textures[0] = null;
        _flareEffect.CurrentTechnique.Passes[0].Apply();
        _device.DrawUserPrimitives(PrimitiveType.TriangleList, _flareVertices, 0, count * 2);
        _device.BlendState = BlendState.Opaque;
        _device.DepthStencilState = DepthStencilState.Default;
        _device.RasterizerState = RasterizerState.CullClockwise;
        _device.Textures[0] = null;
    }

    /// <summary>
    /// Draws the beams of each light in the sky whose flare has them. They are drawn as far away as anything
    /// can be, after the level and before the player's own arms, so that a hill or a wall in front of the sky
    /// hides the part of a beam that is behind it. A sun that is itself behind a ridge still sends beams up over it.
    /// </summary>
    private void DrawSunBeams(SkyTag? sky, System.Numerics.Vector3 eye, Matrix view, Matrix projection, float seconds)
    {
        if (sky is null)
        {
            return;
        }

        float aspect = _device.Viewport.AspectRatio;
        for (int i = 0; i < Math.Min(sky.Lights.Count, SkyTag.MaxLights); i++)
        {
            if (sky.Lights[i].LensFlare is not { Slot.State: TagState.Loaded, Tag: LensFlareTag flare } || (flare.Flags & LensFlareFlags.Sun) == 0
                || _flareToward[i] is not System.Numerics.Vector3 toward)
            {
                continue;
            }

            Vector4 clip = Vector4.Transform(new Vector4(eye.X + toward.X * 100, eye.Y + toward.Y * 100, eye.Z + toward.Z * 100, 1), view * projection);
            if (clip.W <= 0.01f)
            {
                continue;
            }

            // Less of them as the light leaves the picture, and none once it is well outside.
            var light = new System.Numerics.Vector2(clip.X, clip.Y) / clip.W;
            bool testsNothing = (flare.Flags & LensFlareFlags.NoOcclusionTest) != 0;
            float inView = testsNothing ? 1 : Math.Clamp(1 - (Math.Max(MathF.Abs(light.X), MathF.Abs(light.Y)) - 1) / FlareMargin, 0, 1);
            if (inView > 0.004f && flare.FindSpots(light, aspect, inView, _flareSpots) > 0)
            {
                DrawSunBeams(light, aspect, _flareSpots[0].Color, seconds, isBehindEverything: !testsNothing);
            }
        }
    }

    /// <summary>
    /// Draws beams spreading from a light, long and short by turns and slowly turning: thin wedges that are brightest
    /// at the light and fade to nothing at their tips. Halo's beams are the light itself smeared outward across the
    /// picture. Ours are a fixed shape, hidden where something stands in front of the sky.
    /// </summary>
    /// <param name="light">Where the light is: across and up, each from -1 to 1 inside the picture.</param>
    /// <param name="isBehindEverything">True to draw them as far away as anything can be, so that whatever was drawn before hides them.</param>
    private void DrawSunBeams(System.Numerics.Vector2 light, float aspect, System.Numerics.Vector3 tint, float seconds, bool isBehindEverything)
    {
        // As far as the picture goes, less a hair: nearer than the empty sky, and further than anything drawn.
        float far = isBehindEverything ? 0.99999f : 0;
        var bright = new Color(tint.X * 0.2f, tint.Y * 0.2f, tint.Z * 0.2f, 1f);
        var dark = new Color(0, 0, 0, 1f);
        for (int beam = 0; beam < SunBeams; beam++)
        {
            float angle = MathF.Tau * beam / SunBeams + seconds * 0.02f;
            float length = SunBeamLength * (beam % 2 == 0 ? 1 : 0.6f) * 2;
            float half = MathF.Tau / SunBeams * 0.16f;
            _sheetVertices[beam * 3] = new VertexPositionColor(new Vector3(light.X, light.Y, far), bright);
            _sheetVertices[beam * 3 + 1] = new VertexPositionColor(
                new Vector3(light.X + MathF.Cos(angle - half) * length / aspect, light.Y + MathF.Sin(angle - half) * length, far), dark);
            _sheetVertices[beam * 3 + 2] = new VertexPositionColor(
                new Vector3(light.X + MathF.Cos(angle + half) * length / aspect, light.Y + MathF.Sin(angle + half) * length, far), dark);
        }

        _sheetEffect ??= new BasicEffect(_device) { VertexColorEnabled = true, LightingEnabled = false };
        (_sheetEffect.World, _sheetEffect.View, _sheetEffect.Projection) = (Matrix.Identity, Matrix.Identity, Matrix.Identity);
        _device.BlendState = DecalAdd;
        _device.DepthStencilState = isBehindEverything ? DepthStencilState.DepthRead : DepthStencilState.None;
        _device.RasterizerState = RasterizerState.CullNone;
        _device.Textures[0] = null;
        _sheetEffect.CurrentTechnique.Passes[0].Apply();
        _device.DrawUserPrimitives(PrimitiveType.TriangleList, _sheetVertices, 0, SunBeams);
        _device.BlendState = BlendState.Opaque;
        _device.DepthStencilState = DepthStencilState.Default;
        _device.RasterizerState = RasterizerState.CullClockwise;
    }

    /// <summary>How much of a patch round a light in the sky can be seen from the camera, from 0 to 1: the light itself, and four places round it.</summary>
    /// <param name="radius">How far from the light the four are, in degrees.</param>
    private static float FindClearShare(World world, System.Numerics.Vector3 eye, System.Numerics.Vector3 toward, float radius, float reach = 1000)
    {
        System.Numerics.Vector3 side = System.Numerics.Vector3.Normalize(System.Numerics.Vector3.Cross(
            toward, MathF.Abs(toward.Y) < 0.99f ? System.Numerics.Vector3.UnitY : System.Numerics.Vector3.UnitX));
        System.Numerics.Vector3 rise = System.Numerics.Vector3.Cross(side, toward);
        float lean = MathF.Tan(radius * (MathF.PI / 180));
        int clear = 0;
        for (int i = 0; i < 5; i++)
        {
            System.Numerics.Vector3 line = i switch
            {
                0 => toward,
                1 => toward + side * lean,
                2 => toward - side * lean,
                3 => toward + rise * lean,
                _ => toward - rise * lean,
            };
            clear += RayCaster.Cast(world, eye, System.Numerics.Vector3.Normalize(line), reach, RayTarget.Sight) is null ? 1 : 0;
        }

        return clear / 5f;
    }

    /// <summary>
    /// The fog to draw with from where the camera is. Halo has one fog for clusters that see
    /// the sky and one for those that do not. A level here has no clusters, so it goes by
    /// whether there is anything solid over the camera's head, and eases from one to the other
    /// as the camera moves.
    /// </summary>
    private SkyFog FindFog(World world, SkyTag? sky, System.Numerics.Vector3 eye)
    {
        SkyFog outdoor = sky is null ? default : SkyFog.Outdoor(sky);
        SkyFog indoor = sky is null ? default : SkyFog.Indoor(sky);
        if (!outdoor.IsOn && !indoor.IsOn)
        {
            _fogOf = null;
            return default;
        }

        float target = RayCaster.Cast(world, eye, System.Numerics.Vector3.UnitY, RoofReach, RayTarget.Scenery) is null ? 0 : 1;
        float moved = System.Numerics.Vector3.Distance(eye, _fogEye) / FogFadeDistance;
        _indoorShare = !ReferenceEquals(_fogOf, world.Level.Scenario) || moved > 1
            ? target
            : _indoorShare + Math.Clamp(target - _indoorShare, -moved, moved);
        (_fogOf, _fogEye) = (world.Level.Scenario, eye);
        return SkyFog.Blend(outdoor, indoor, _indoorShare);
    }

    /// <summary>Turns fog on for everything drawn from here on, or off with no fog.</summary>
    private void UseFog(SkyFog fog)
    {
        (_fog, _fogColor) = (fog, new Vector3(fog.Color.X, fog.Color.Y, fog.Color.Z));
        _effect.SetFog(fog, _fogColor);
        _skinned.SetFog(fog, _fogColor);
        _lit.SetFog(fog, _fogColor);
    }

    /// <summary>
    /// Picks the fog planes nearest the camera, for everything drawn in this picture. Halo lets a place see
    /// one. The shaders have room for two.
    /// </summary>
    private void UseFogPlanes(ScenarioTag scenario, System.Numerics.Vector3 eye)
    {
        _fogPlanes.Find(scenario, eye, CullsOutOfView ? _frustum : null);
        _effect.SetFogPlanes(_fogPlanes);
        _skinned.SetFogPlanes(_fogPlanes);
        _lit.SetFogPlanes(_fogPlanes);
    }

    /// <summary>Tells one of the engine's own shaders about the fog: the air's, and what is under planes.</summary>
    private void SendFog(Effect shader)
    {
        shader.Parameters["Eye"]?.SetValue(new Vector3(_lightEye.X, _lightEye.Y, _lightEye.Z));
        shader.Parameters["Fog"]?.SetValue((Vector3)_fog.Line);
        _fogPlanes.Send(shader);
    }
}
