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

    private readonly float[] _flareShown = new float[SkyTag.MaxLights];
    private readonly FlareSpot[] _flareSpots = new FlareSpot[LensFlareTag.MaxReflections];
    private VertexPositionColorTexture[] _flareVertices = new VertexPositionColorTexture[LensFlareTag.MaxReflections * 6];
    private BasicEffect? _flareEffect;
    private VertexPositionColor[] _sheetVertices = new VertexPositionColor[6 * FogTag.Layers];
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
        if (sky?.Model is not { Slot.State: TagState.Loaded, Tag: ModelTag model } || GetModelMesh(model) is not Mesh { IsEmpty: false } mesh)
        {
            return;
        }

        if (model.HasSkeleton)
        {
            // As in Halo, the sky's clip goes round by the level's own clock: stop the level, and the clouds stop.
            Playing playing = sky.FindPlaying(seconds) is var (graph, animation, at) && _poser.CanMove(model, graph)
                ? new Playing(graph, animation, at)
                : default;
            _poser.FindBones(model, playing, _bones);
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

    /// <summary>The fog of the plane the camera is under, if it is under one. The first such plane in the scenario wins.</summary>
    private static FogTag? FindFogAround(ScenarioTag scenario, System.Numerics.Vector3 eye)
    {
        foreach (FogPlane plane in scenario.FogPlanes)
        {
            if (plane.Fog is { Slot.State: TagState.Loaded, Tag: FogTag fog } && plane.IsOver(eye))
            {
                return fog;
            }
        }

        return null;
    }

    /// <summary>Covers the picture so far with a fog's color, as much as its maximum density. For the sky, seen from inside fog.</summary>
    private void DrawVeil(FogTag fog)
    {
        float solid = Math.Clamp(fog.MaximumDensity, 0, 1);
        var color = new Color(fog.Color.Red * solid, fog.Color.Green * solid, fog.Color.Blue * solid, solid);
        for (int corner = 0; corner < 6; corner++)
        {
            (int x, int y) = corner switch { 0 => (-1, -1), 1 => (1, -1), 2 => (1, 1), 3 => (-1, -1), 4 => (1, 1), _ => (-1, 1) };
            _sheetVertices[corner] = new VertexPositionColor(new Vector3(x, y, 0), color);
        }

        _sheetEffect ??= new BasicEffect(_device) { VertexColorEnabled = true, LightingEnabled = false };
        (_sheetEffect.World, _sheetEffect.View, _sheetEffect.Projection) = (Matrix.Identity, Matrix.Identity, Matrix.Identity);
        SetFog(_sheetEffect, default, Vector3.Zero);
        DrawSheets(2, DepthStencilState.None);
    }

    /// <summary>
    /// Draws the fog under each of the level's fog planes that the camera is not inside: a stack of thin sheets
    /// from the plane down to the fog's opaque depth, the furthest from the camera first.
    /// </summary>
    private void DrawFogPlanes(ScenarioTag scenario, System.Numerics.Vector3 eye)
    {
        foreach (FogPlane plane in scenario.FogPlanes)
        {
            if (plane.Fog is not { Slot.State: TagState.Loaded, Tag: FogTag fog } || plane.IsOver(eye) || fog.MaximumDensity <= 0)
            {
                continue;
            }

            // From above, the lowest sheet is the furthest. From below, the highest is.
            bool isAbove = eye.Y >= plane.Position.Y - fog.OpaqueDepth / 2;
            for (int i = 0; i < FogTag.Layers; i++)
            {
                int layer = isAbove ? FogTag.Layers - i : i + 1;
                float solid = fog.FindLayerAlpha(layer);
                float down = fog.OpaqueDepth * (layer - 0.5f) / FogTag.Layers;
                var color = new Color(fog.Color.Red * solid, fog.Color.Green * solid, fog.Color.Blue * solid, solid);
                for (int corner = 0; corner < 6; corner++)
                {
                    System.Numerics.Vector3 at = plane.FindCorner(corner switch { 0 => 0, 1 => 1, 2 => 2, 3 => 0, 4 => 2, _ => 3 });
                    _sheetVertices[i * 6 + corner] = new VertexPositionColor(new Vector3(at.X, at.Y - down, at.Z), color);
                }
            }

            _sheetEffect ??= new BasicEffect(_device) { VertexColorEnabled = true, LightingEnabled = false };
            (_sheetEffect.World, _sheetEffect.View, _sheetEffect.Projection) = (Matrix.Identity, _effect.View, _effect.Projection);
            SetFog(_sheetEffect, _fog, _fogColor);
            DrawSheets(FogTag.Layers * 2, DepthStencilState.DepthRead);
        }
    }

    private void DrawSheets(int triangles, DepthStencilState depth)
    {
        _device.BlendState = BlendState.AlphaBlend;
        _device.DepthStencilState = depth;
        _device.RasterizerState = RasterizerState.CullNone;
        _device.Textures[0] = null;
        _sheetEffect!.CurrentTechnique.Passes[0].Apply();
        _device.DrawUserPrimitives(PrimitiveType.TriangleList, _sheetVertices, 0, triangles);
        _device.BlendState = BlendState.Opaque;
        _device.DepthStencilState = DepthStencilState.Default;
        _device.RasterizerState = RasterizerState.CullClockwise;
    }

    /// <summary>Lights something evenly and in full, so that it is drawn in its own colors.</summary>
    private static void Brighten(IEffectLights effect)
    {
        effect.AmbientLightColor = Vector3.One;
        effect.DirectionalLight0.Enabled = false;
        effect.DirectionalLight1.Enabled = false;
        effect.DirectionalLight2.Enabled = false;
    }

    /// <summary>
    /// Draws the flare of each light in the sky that has one and is in view: over everything, as a lens would
    /// add it. How much of a flare shows goes by how much of a small patch round its light is clear, which is
    /// found with a few lines from the camera. Halo counts covered pixels in a square. Ours has no way to read those.
    /// </summary>
    private void DrawFlares(World world, SkyTag? sky, System.Numerics.Vector3 eye, Matrix view, Matrix projection)
    {
        if (sky is null)
        {
            return;
        }

        float aspect = _device.Viewport.AspectRatio;
        for (int i = 0; i < Math.Min(sky.Lights.Count, SkyTag.MaxLights); i++)
        {
            if (sky.Lights[i].LensFlare is not { Slot.State: TagState.Loaded, Tag: LensFlareTag flare })
            {
                _flareShown[i] = 0;
                continue;
            }

            System.Numerics.Vector3 toward = sky.Lights[i].Direction;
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

            int count = flare.FindSpots(light, aspect, _flareShown[i], _flareSpots);
            for (int spot = 0; spot < count; spot++)
            {
                FlareSpot at = _flareSpots[spot];
                var color = new Color(at.Color.X, at.Color.Y, at.Color.Z, 1f);
                for (int corner = 0; corner < 6; corner++)
                {
                    (int x, int y) = corner switch { 0 => (-1, -1), 1 => (1, -1), 2 => (1, 1), 3 => (-1, -1), 4 => (1, 1), _ => (-1, 1) };
                    _flareVertices[spot * 6 + corner] = new VertexPositionColorTexture(
                        new Vector3(at.Center.X + at.HalfSize.X * x, at.Center.Y + at.HalfSize.Y * y, 0), color, new Vector2(x * 0.5f + 0.5f, 0.5f - y * 0.5f));
                }
            }

            if (count == 0)
            {
                continue;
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
    }

    /// <summary>How much of a patch round a light in the sky can be seen from the camera, from 0 to 1: the light itself, and four places round it.</summary>
    /// <param name="radius">How far from the light the four are, in degrees.</param>
    private static float FindClearShare(World world, System.Numerics.Vector3 eye, System.Numerics.Vector3 toward, float radius)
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
            clear += RayCaster.Cast(world, eye, System.Numerics.Vector3.Normalize(line), 1000, RayTarget.Sight) is null ? 1 : 0;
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
        SetFog(_effect, fog, _fogColor);
        SetFog(_skinned, fog, _fogColor);
        SetFog(_lit, fog, _fogColor);
    }

    /// <param name="color">
    /// What a thing fades to as the fog hides it. For most that is the fog's own color. Something that only
    /// darkens what is under it fades to white, and something that only brightens it fades to black: either way, to nothing.
    /// </param>
    private static void SetFog(IEffectFog effect, in SkyFog fog, Vector3 color)
    {
        effect.FogEnabled = fog.IsOn;
        effect.FogStart = fog.Start;
        effect.FogEnd = fog.End;
        effect.FogColor = color;
    }
}
