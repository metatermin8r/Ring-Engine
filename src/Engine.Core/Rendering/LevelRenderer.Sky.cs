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
    private const float SunBeamLength = 0.55f;

    /// <summary>How bright the sun's beams are, beside the first shape of its flare.</summary>
    private const float SunBeamStrength = 0.9f;

    /// <summary>How many places each way round the sun are looked at to find how much of it shows.</summary>
    internal const int SunMaskSize = 10;

    /// <summary>How much of the way toward what was just found a place goes each time it is looked at, which is every other frame.</summary>
    private const float SunMaskEase = 0.5f;

    private readonly float[] _flareShown = new float[SkyTag.MaxLights];

    // Where each light's flare is drawn: toward the light, or toward a marker on the sky's model. Null for one that is not drawn.
    private readonly System.Numerics.Vector3?[] _flareToward = new System.Numerics.Vector3?[SkyTag.MaxLights];
    private readonly System.Numerics.Matrix4x4[] _skyBones = new System.Numerics.Matrix4x4[ModelTag.MaxNodes];
    private readonly FlareSpot[] _flareSpots = new FlareSpot[LensFlareTag.MaxReflections];
    private VertexPositionColorTexture[] _flareVertices = new VertexPositionColorTexture[LensFlareTag.MaxReflections * 6];
    private BasicEffect? _flareEffect;
    private readonly VertexPosition[] _beamVertices = new VertexPosition[6];

    // How much of each light in the sky shows at each place round it, kept from frame to frame so that it can be eased.
    private readonly float[]?[] _sunMasks = new float[SkyTag.MaxLights][];
    private readonly Color[] _sunMaskPixels = new Color[SunMaskSize * SunMaskSize];
    private Texture2D? _sunMask;
    private int _sunMaskTurn;
    private Effect? _beamEffect;
    private readonly FogPlanes _fogPlanes = new();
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
    private void DrawFlares(World world, SkyTag? sky, System.Numerics.Vector3 eye, Matrix view, Matrix projection)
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

            DrawFlare(flare, light, aspect, _flareShown[i], 1);
        }
    }

    /// <summary>Draws one flare's shapes over the picture.</summary>
    /// <param name="light">Where its light is in the picture, from -1 to 1 each way.</param>
    /// <param name="shown">How much of it shows, from 0 to 1.</param>
    /// <param name="size">How big its shapes are beside what the tag says, for a light that is far off.</param>
    private void DrawFlare(LensFlareTag flare, System.Numerics.Vector2 light, float aspect, float shown, float size)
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
    /// Draws the beams of each light in the sky whose flare has them: Halo's "ray of Buddha". They are the
    /// light of the sun itself, smeared outward across the picture, so only as much of the sun as can be seen
    /// sends any. A clear sun has an even glow. One with a tower or a branch across it sends shafts between
    /// them, and one that is hidden sends none. They are drawn as far away as anything can be, after the
    /// level and before the player's own arms, so that whatever stands in front of the sky hides them.
    /// </summary>
    private void DrawSunBeams(World world, SkyTag? sky, System.Numerics.Vector3 eye, Matrix view, Matrix projection)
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

            Matrix seen = view * projection;
            Vector4 clip = Vector4.Transform(new Vector4(eye.X + toward.X * 100, eye.Y + toward.Y * 100, eye.Z + toward.Z * 100, 1), seen);
            if (clip.W <= 0.01f)
            {
                continue;
            }

            // Less of them as the light leaves the picture, and none once it is well outside.
            var light = new System.Numerics.Vector2(clip.X, clip.Y) / clip.W;
            bool testsNothing = (flare.Flags & LensFlareFlags.NoOcclusionTest) != 0;
            float inView = testsNothing ? 1 : Math.Clamp(1 - (Math.Max(MathF.Abs(light.X), MathF.Abs(light.Y)) - 1) / FlareMargin, 0, 1);
            if (inView <= 0.004f || flare.FindSpots(light, aspect, inView, _flareSpots) == 0)
            {
                continue;
            }

            // How big the sun's light is in the picture, measured as up the picture is: the flare's occlusion radius
            // is its bright middle, as in Halo, with a glow three times as wide. The small image reaches past both.
            float middle = MathF.Tan(Math.Clamp(flare.OcclusionRadius, 0.25f, 20) * (MathF.PI / 180)) * projection.M22;
            var source = new Vector3(middle, middle * 3, middle * 7.5f);
            FindSunMask(world, eye, Matrix.Invert(seen), light, aspect, source.Z, i, testsNothing);
            DrawSunBeams(light, aspect, source, _flareSpots[0].Color, isBehindEverything: !testsNothing);
        }
    }

    /// <summary>
    /// Finds how much of the sun's light shows at each place round it, by casting a line from the camera
    /// through each: clear sky lets it through, and anything solid does not. What is found is eased toward,
    /// over a few frames, so that the beams do not flicker as something crosses the sun.
    /// </summary>
    /// <param name="back">What turns a place in the picture back into a place in the level.</param>
    /// <param name="light">Where the sun is in the picture.</param>
    /// <param name="reach">How far from the sun the places go, measured as up the picture is.</param>
    private void FindSunMask(
        World world, System.Numerics.Vector3 eye, Matrix back, System.Numerics.Vector2 light, float aspect, float reach, int which, bool testsNothing)
    {
        // Lines through the four corners of the square round the sun. Those between are blended from them.
        Span<System.Numerics.Vector3> corners = stackalloc System.Numerics.Vector3[4];
        for (int corner = 0; corner < 4; corner++)
        {
            var at = new Vector4(light.X + ((corner & 1) == 0 ? -reach : reach) / aspect, light.Y + ((corner & 2) == 0 ? -reach : reach), 1, 1);
            Vector4 far = Vector4.Transform(at, back);
            corners[corner] = System.Numerics.Vector3.Normalize(new System.Numerics.Vector3(far.X, far.Y, far.Z) / far.W - eye);
        }

        // Half the places are looked at each frame, every other one in turn, which halves the work and is not seen.
        float[] mask = _sunMasks[which] ??= new float[SunMaskSize * SunMaskSize];
        bool isChanged = _sunMask is null;
        _sunMaskTurn++;
        for (int row = 0; row < SunMaskSize; row++)
        {
            for (int column = 0; column < SunMaskSize; column++)
            {
                // The image's first row is its top, and the first line cast is the lowest.
                ref float kept = ref mask[(SunMaskSize - 1 - row) * SunMaskSize + column];
                if (((row + column + _sunMaskTurn) & 1) == 0)
                {
                    (float across, float up) = ((column + 0.5f) / SunMaskSize, (row + 0.5f) / SunMaskSize);
                    System.Numerics.Vector3 line = System.Numerics.Vector3.Normalize(System.Numerics.Vector3.Lerp(
                        System.Numerics.Vector3.Lerp(corners[0], corners[1], across), System.Numerics.Vector3.Lerp(corners[2], corners[3], across), up));
                    float clear = testsNothing || RayCaster.Cast(world, eye, line, 1000, RayTarget.Sight) is null ? 1 : 0;
                    kept += (clear - kept) * SunMaskEase;
                }

                var pixel = new Color(kept, kept, kept, 1f);
                ref Color sent = ref _sunMaskPixels[(SunMaskSize - 1 - row) * SunMaskSize + column];
                (isChanged, sent) = (isChanged || sent != pixel, pixel);
            }
        }

        if (!isChanged)
        {
            // Nothing has crossed the sun: the image the graphics card has is still right.
            return;
        }

        _sunMask ??= new Texture2D(_device, SunMaskSize, SunMaskSize, mipmap: false, SurfaceFormat.Color);
        _device.Textures[0] = null;
        _sunMask.SetData(_sunMaskPixels);
    }

    /// <summary>Draws the sun's light smeared outward from where it is in the picture, over a square that reaches as far as the beams do.</summary>
    /// <param name="light">Where the light is: across and up, each from -1 to 1 inside the picture.</param>
    /// <param name="source">How big its light is, measured as up the picture is: its middle, its glow, and how far the image of what shows of it reaches.</param>
    /// <param name="isBehindEverything">True to draw them as far away as anything can be, so that whatever was drawn before hides them.</param>
    private void DrawSunBeams(System.Numerics.Vector2 light, float aspect, Vector3 source, System.Numerics.Vector3 tint, bool isBehindEverything)
    {
        // As far as the picture goes, less a hair: nearer than the empty sky, and further than anything drawn.
        float far = isBehindEverything ? 0.99999f : 0;
        float reach = SunBeamLength * 2;
        for (int corner = 0; corner < 6; corner++)
        {
            (int x, int y) = corner switch { 0 => (-1, -1), 1 => (1, -1), 2 => (1, 1), 3 => (-1, -1), 4 => (1, 1), _ => (-1, 1) };
            _beamVertices[corner] = new VertexPosition(new Vector3(light.X + x * reach / aspect, light.Y + y * reach, far));
        }

        _beamEffect ??= LoadShader("Beams");
        _beamEffect.Parameters["Sun"]?.SetValue(new Vector2(light.X, light.Y));
        _beamEffect.Parameters["Aspect"]?.SetValue(aspect);
        _beamEffect.Parameters["Source"]?.SetValue(source);
        _beamEffect.Parameters["Reach"]?.SetValue(reach);
        _beamEffect.Parameters["Tint"]?.SetValue(new Vector3(tint.X, tint.Y, tint.Z) * SunBeamStrength);
        _beamEffect.Parameters["Mask"]?.SetValue(_sunMask);
        _device.BlendState = DecalAdd;
        _device.DepthStencilState = isBehindEverything ? DepthStencilState.DepthRead : DepthStencilState.None;
        _device.RasterizerState = RasterizerState.CullNone;
        SamplerState before = _device.SamplerStates[0];
        _beamEffect.CurrentTechnique.Passes[0].Apply();
        _device.DrawUserPrimitives(PrimitiveType.TriangleList, _beamVertices, 0, 2);
        _device.SamplerStates[0] = before;
        _device.Textures[0] = null;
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
        _fogPlanes.Find(scenario, eye, CullsOutOfView ? _frustum : null, Hidden?.FogPlanes);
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
