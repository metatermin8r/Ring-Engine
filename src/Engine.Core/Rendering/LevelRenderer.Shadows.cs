using Engine.Core.Objects;
using Engine.Core.Simulation;
using Engine.Core.Tags;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Engine.Core.Rendering;

// Shadows cast by things that move. As in Halo, each is the outline of the thing's own model, seen from where
// its light comes from, and that is the direction the baked light under it stored. The outlines are drawn into
// one image, a square each, before the level is drawn. Then each is laid over the surfaces behind its thing.
public sealed partial class LevelRenderer
{
    /// <summary>Pixels along each side of one thing's outline.</summary>
    private const int OutlineSize = 256;

    private const int OutlineColumns = 8;
    private const int OutlineRows = 4;

    /// <summary>Only the nearest this many things cast shadows.</summary>
    private const int MostShadows = OutlineColumns * OutlineRows;

    /// <summary>The square an outline is drawn in is this much wider than the thing, so that its edge is always clear.</summary>
    private const float OutlineMargin = 1.04f;

    /// <summary>How far from the eye a shadow starts to fade, and where it is gone.</summary>
    private const float ShadowFadeStart = 40;
    private const float ShadowFadeEnd = 60;

    /// <summary>A shadow fainter than this is not worth drawing.</summary>
    private const float LeastShadow = 0.04f;

    /// <summary>However much of the light comes from one side, a shadow is never darker than this.</summary>
    private const float MostShadow = 0.8f;

    /// <summary>Light is never taken to come from lower than about 17 degrees, or a shadow would run on for ever.</summary>
    private const float LeastRise = 0.3f;

    /// <summary>How dark a shadow is in a level with no sky and no baked light: what the plain light leaves of a floor when its sun is hidden.</summary>
    private const float PlainShadow = 0.55f;

    /// <summary>Scenery wider than this casts no shadow as things that move do. It is the ground, or as good as.</summary>
    private const float MostSceneryReach = 12;

    /// <summary>A line toward the plain light that a level with no sky is lit by.</summary>
    private static readonly System.Numerics.Vector3 PlainToward = System.Numerics.Vector3.Normalize(new System.Numerics.Vector3(0.5f, 1, 0.35f));

    /// <summary>Drawn a hair nearer than the surface it lies on, so that the two do not flicker.</summary>
    private static readonly RasterizerState OverSurface = new()
    {
        CullMode = CullMode.CullClockwiseFace,
        DepthBias = -0.00002f,
        SlopeScaleDepthBias = -1,
        MultiSampleAntiAlias = true,
    };

    /// <summary>Something that casts a shadow this frame.</summary>
    private struct Caster
    {
        public DatumHandle Handle;
        public System.Numerics.Vector3 Center;
        public float Radius;

        /// <summary>From the eye to its nearest side.</summary>
        public float Distance;
        public float Strength;
        public System.Numerics.Vector3 Toward;
        public System.Numerics.Vector3 Across;
        public System.Numerics.Vector3 Up;

        /// <summary>For scenery, its number among the surfaces that shadows fall on, so that it does not shade itself. Otherwise -1.</summary>
        public int Owner;
    }

    private readonly Caster[] _casters = new Caster[MostShadows];
    private int _casterCount;
    private RenderTarget2D? _shadows;
    private BasicEffect? _shadowEffect;
    private bool _isDrawingOutlines;

    // What shadows fall on. Made for one level, and made again when its scenery is not where it was.
    private ShadowCatcher? _catcher;
    private object? _catcherOf;
    private ModelTag? _catcherLevel;
    private int _catcherScenery;
    private readonly List<ShadowCorner> _shadowCorners = [];
    private VertexPositionColorTexture[] _shadowVertices = new VertexPositionColorTexture[3072];

    // The middle and reach of each model as it was made, by its geometry.
    private readonly Dictionary<object, (System.Numerics.Vector3 Center, float Radius)> _reaches = [];

    /// <summary>
    /// Gets the shadows of whatever moves ready for the next <see cref="Draw"/>. Call it first, before the
    /// screen is cleared: it draws to an image of its own, and the screen is wiped when it comes back.
    /// A frame drawn without it has no such shadows.
    /// </summary>
    /// <param name="player">Whoever's eyes this is seen through, or null for a free camera.</param>
    public void Prepare(WorldClock clock, Matrix view, PlayerView? player = null)
    {
        _casterCount = 0;
        World world = clock.World;
        UseLevel(world, out ModelTag? level, out LightmapTag? baked);
        System.Numerics.Vector3 eye = Matrix.Invert(view).Translation.ToNumerics();
        DatumHandle unseen = player?.ScriptedUnit ?? DatumHandle.None;

        // The nearest things first, and no more than there are squares for.
        var scenery = default(HashCode);
        foreach (DatumHandle handle in world.Objects)
        {
            ObjectData data = world.Objects.Get(handle);
            if (data.Type == ObjectType.Scenery)
            {
                scenery.Add(data.Position);
                scenery.Add(data.Rotation);
                scenery.Add(data.Definition);
            }

            if (handle == unseen || FindCaster(world, handle, hasBakedLight: baked is not null) is not var (tag, look))
            {
                continue;
            }

            (System.Numerics.Vector3 position, System.Numerics.Quaternion rotation) = clock.GetTransform(handle);
            FindReach(tag, look, position, rotation, out System.Numerics.Vector3 center, out float radius);
            float distance = System.Numerics.Vector3.Distance(center, eye) - radius;
            if (distance > ShadowFadeEnd || (_casterCount == MostShadows && distance >= _casters[MostShadows - 1].Distance)
                || (data.Type == ObjectType.Scenery && radius > MostSceneryReach))
            {
                continue;
            }

            int at = Math.Min(_casterCount, MostShadows - 1);
            for (; at > 0 && _casters[at - 1].Distance > distance; at--)
            {
                _casters[at] = _casters[at - 1];
            }

            _casters[at] = new Caster
            {
                Handle = handle,
                Center = center,
                Radius = radius,
                Distance = distance,
                Owner = data.Type == ObjectType.Scenery ? handle.Index : -1,
            };
            _casterCount = Math.Min(_casterCount + 1, MostShadows);
        }

        UseCatcher(clock, level, scenery.ToHashCode());
        if (_catcher is not { IsEmpty: false })
        {
            _casterCount = 0;
            return;
        }

        // Where each one's light comes from, and how much of its light that is.
        int kept = 0;
        for (int i = 0; i < _casterCount; i++)
        {
            Caster caster = _casters[i];
            FindShadowLight(caster.Center, out caster.Toward, out caster.Strength);
            float camo = world.Objects.Get(caster.Handle).Type == ObjectType.Biped ? world.Bipeds.Get(caster.Handle).Camo : 0;
            caster.Strength *= (1 - camo) * Math.Clamp((ShadowFadeEnd - caster.Distance) / (ShadowFadeEnd - ShadowFadeStart), 0, 1);
            if (caster.Strength < LeastShadow)
            {
                continue;
            }

            System.Numerics.Vector3 helper = MathF.Abs(caster.Toward.Y) < 0.99f ? System.Numerics.Vector3.UnitY : System.Numerics.Vector3.UnitX;
            caster.Across = System.Numerics.Vector3.Normalize(System.Numerics.Vector3.Cross(helper, caster.Toward));
            caster.Up = System.Numerics.Vector3.Cross(caster.Toward, caster.Across);
            _casters[kept++] = caster;
        }

        _casterCount = kept;
        if (kept > 0)
        {
            DrawOutlines(clock);
        }
    }

    /// <summary>What an object looks like, if it is one that casts a shadow as it moves.</summary>
    /// <param name="hasBakedLight">True if the level's light is baked, with the shadows of its scenery in it.</param>
    private static (Tag Tag, IAppearance Look)? FindCaster(World world, DatumHandle handle, bool hasBakedLight)
    {
        ObjectData data = world.Objects.Get(handle);
        if (world.Level.Definitions[data.Definition].Tag is not IAppearance look)
        {
            return null;
        }

        var tag = (Tag)look;
        return data.Type switch
        {
            ObjectType.Biped or ObjectType.Vehicle or ObjectType.Crate => (tag, look),

            // A machine with no model is drawn as the shape that blocks the way, so only while it does.
            ObjectType.DeviceMachine when tag is not DeviceMachineTag { Model.IsNone: true } || world.Devices.Get(handle).IsSolid != 0 => (tag, look),

            // One lying about. One in somebody's hands is left out of their outline.
            ObjectType.Weapon when world.State.Weapons.Get(data.Details).Owner.IsNone => (tag, look),

            // Scenery never moves, so its shadow belongs in the baked light. A level with none gets it this way.
            ObjectType.Scenery when !hasBakedLight && tag is SceneryTag scenery && (scenery.Flags & SceneryFlags.NoShadow) == 0 => (tag, look),
            _ => null,
        };
    }

    /// <summary>The middle of something and how far it reaches from there, with room to spare for however it is posed.</summary>
    private void FindReach(
        Tag tag, IAppearance look, System.Numerics.Vector3 position, System.Numerics.Quaternion rotation, out System.Numerics.Vector3 center, out float radius)
    {
        (center, radius) = (position, look.Size.Length() * 0.5f);
        if (look.Model is not { Slot.State: TagState.Loaded, Tag: ModelTag model } || model.FindDataProblem() is not null || model.VertexCount == 0)
        {
            return;
        }

        object key = model.Geometry.Bytes.IsEmpty ? model : model.Geometry;
        if (!_reaches.TryGetValue(key, out (System.Numerics.Vector3 Center, float Radius) made))
        {
            var low = new System.Numerics.Vector3(float.MaxValue);
            var high = new System.Numerics.Vector3(float.MinValue);
            foreach (ModelVertex vertex in model.Vertices)
            {
                (low, high) = (System.Numerics.Vector3.Min(low, vertex.Position), System.Numerics.Vector3.Max(high, vertex.Position));
            }

            made = ((low + high) * 0.5f, System.Numerics.Vector3.Distance(low, high) * 0.5f);
            _reaches.Add(key, made);
        }

        if (tag is BipedTag biped)
        {
            // A character is made standing on its origin, and a biped's place is its middle. Arms and legs go where clips put them.
            radius = MathF.Max(made.Radius, biped.Height * 0.5f) * 1.2f;
            return;
        }

        center = position + System.Numerics.Vector3.Transform(made.Center, rotation);
        radius = made.Radius * (model.HasSkeleton ? 1.25f : 1.05f);
    }

    /// <summary>Which way a shadow is cast from a place, and how dark it is: the share of the light there that comes from one side.</summary>
    private void FindShadowLight(System.Numerics.Vector3 center, out System.Numerics.Vector3 toward, out float strength)
    {
        if (_probe is not null && _probe.Find(center) is GroundLight ground)
        {
            float all = FindBrightness(ground.Ground);
            (toward, strength) = (ground.Toward, ToDarkness(all > 1e-4f ? 1 - FindBrightness(ground.Shade) / all : 0));
        }
        else if (_sky is not null)
        {
            // Over no ground with baked light: by the sky's first light, as it would fall on open ground.
            toward = FindSunDirection(_sky);
            float sun = _sky.Colors.Length > 0 ? FindBrightness(_sky.Colors[0]) * MathF.Max(toward.Y, 0) : 0;
            float shade = FindBrightness(_sky.Indoor + _sky.Outdoor);
            strength = ToDarkness(sun + shade > 1e-4f ? sun / (sun + shade) : 0);
        }
        else
        {
            (toward, strength) = (PlainToward, PlainShadow);
        }

        if (toward.Y < LeastRise)
        {
            var level = new System.Numerics.Vector3(toward.X, 0, toward.Z);
            toward = level.LengthSquared() < 1e-8f
                ? System.Numerics.Vector3.UnitY
                : System.Numerics.Vector3.Normalize(System.Numerics.Vector3.Normalize(level) * MathF.Sqrt(1 - LeastRise * LeastRise) + System.Numerics.Vector3.UnitY * LeastRise);
        }
    }

    /// <summary>
    /// How much darker a surface is drawn when a share of its light is taken away. A screen shows brightness
    /// on a curve, so taking most of the light leaves more than a little of what is seen.
    /// </summary>
    private static float ToDarkness(float share) => 1 - MathF.Pow(1 - Math.Clamp(share, 0, MostShadow), 1 / LightmapTag.Gamma);

    private static float FindBrightness(System.Numerics.Vector3 light) => light.X * 0.3f + light.Y * 0.6f + light.Z * 0.1f;

    /// <summary>Makes the surfaces that shadows fall on, if the level or its scenery is not what they were made from.</summary>
    private void UseCatcher(WorldClock clock, ModelTag? level, int sceneryHash)
    {
        World world = clock.World;
        if (_catcher is not null && ReferenceEquals(_catcherOf, world.Level.Scenario) && ReferenceEquals(_catcherLevel, level) && _catcherScenery == sceneryHash)
        {
            return;
        }

        var corners = new List<System.Numerics.Vector3>();
        var owners = new List<int>();
        if (level is not null && level.FindDataProblem() is null)
        {
            // Not its glass: a shadow lies on what is behind it.
            ReadOnlySpan<ModelVertex> vertices = level.Vertices;
            ReadOnlySpan<int> indices = level.Indices;
            foreach (ModelPart part in level.Parts)
            {
                if ((uint)part.Material < (uint)level.Materials.Count && level.Materials[part.Material] is { Breakable: true } or { SeeThrough: true })
                {
                    continue;
                }

                for (int i = part.FirstTriangle * 3; i < (part.FirstTriangle + part.TriangleCount) * 3; i++)
                {
                    corners.Add(vertices[indices[i]].Position);
                }
            }

            owners.AddRange(Enumerable.Repeat(-1, corners.Count / 3));
        }

        foreach (DatumHandle handle in world.Objects)
        {
            ObjectData data = world.Objects.Get(handle);
            if (data.Type != ObjectType.Scenery || world.Level.Definitions[data.Definition].Tag is not SceneryTag scenery)
            {
                continue;
            }

            System.Numerics.Matrix4x4 place = System.Numerics.Matrix4x4.CreateFromQuaternion(data.Rotation) * System.Numerics.Matrix4x4.CreateTranslation(data.Position);
            if (scenery.Model is { Slot.State: TagState.Loaded, Tag: ModelTag shape } && shape.FindDataProblem() is null && !shape.HasSkeleton)
            {
                ReadOnlySpan<ModelVertex> vertices = shape.Vertices;
                foreach (int index in shape.Indices)
                {
                    corners.Add(System.Numerics.Vector3.Transform(vertices[index].Position, place));
                }
            }
            else
            {
                (ModelVertex[] plain, int[] order) = ShapeGeometry.Create(scenery.Shape, scenery.Size);
                foreach (int index in order)
                {
                    corners.Add(System.Numerics.Vector3.Transform(plain[index].Position, place));
                }
            }

            owners.AddRange(Enumerable.Repeat((int)handle.Index, corners.Count / 3 - owners.Count));
        }

        (_catcher, _catcherOf, _catcherLevel, _catcherScenery) = (new ShadowCatcher(corners, owners), world.Level.Scenario, level, sceneryHash);
    }

    /// <summary>Draws each caster as a plain black shape, seen from its light, into its own square of one image.</summary>
    private void DrawOutlines(WorldClock clock)
    {
        _shadows ??= new RenderTarget2D(
            _device, OutlineSize * OutlineColumns, OutlineSize * OutlineRows, mipMap: false, SurfaceFormat.Color, DepthFormat.None);
        World world = clock.World;
        _device.SetRenderTarget(_shadows);
        _device.Clear(Color.Transparent);
        _device.BlendState = BlendState.Opaque;
        _device.DepthStencilState = DepthStencilState.None;
        _device.RasterizerState = RasterizerState.CullNone;
        _device.Textures[0] = null;

        // With no light on it, a shape is drawn black.
        Darken(_effect);
        Darken(_skinned);
        (_effect.Alpha, _skinned.Alpha) = (1, 1);
        _isDrawingOutlines = true;
        for (int i = 0; i < _casterCount; i++)
        {
            Caster caster = _casters[i];
            if (FindCaster(world, caster.Handle, hasBakedLight: false) is not var (tag, look))
            {
                continue;
            }

            _device.Viewport = new Viewport(i % OutlineColumns * OutlineSize, i / OutlineColumns * OutlineSize, OutlineSize, OutlineSize);
            float half = caster.Radius * OutlineMargin;
            var view = Matrix.CreateLookAt(caster.Center + caster.Toward * (caster.Radius + 1), caster.Center, caster.Up);
            var projection = Matrix.CreateOrthographic(half * 2, half * 2, 0.05f, caster.Radius * 2 + 2);
            (_effect.View, _effect.Projection, _skinned.View, _skinned.Projection) = (view, projection, view, projection);
            (System.Numerics.Vector3 position, System.Numerics.Quaternion rotation) = clock.GetTransform(caster.Handle);
            _effect.World = Matrix.CreateFromQuaternion(rotation) * Matrix.CreateTranslation(position);
            DrawShaded(clock, caster.Handle, tag, look, isMissing: false);
        }

        _isDrawingOutlines = false;
        _device.SetRenderTarget(null);
        SetLights(_effect, _sky);
        SetLights(_skinned, _sky);
    }

    private static void Darken(IEffectLights effect)
    {
        effect.AmbientLightColor = Vector3.Zero;
        effect.DirectionalLight0.Enabled = false;
        effect.DirectionalLight1.Enabled = false;
        effect.DirectionalLight2.Enabled = false;
    }

    /// <summary>Lays each outline over the surfaces behind its caster, darkening them.</summary>
    private void DrawShadows()
    {
        if (_casterCount == 0 || _catcher is null || _shadows is null)
        {
            return;
        }

        int count = 0;
        for (int i = 0; i < _casterCount; i++)
        {
            Caster caster = _casters[i];
            _shadowCorners.Clear();

            // From a little before its middle, at full strength to a body's length past it, and gone by two and a half.
            _catcher.Catch(
                caster.Center, caster.Across, caster.Up, caster.Toward, caster.Radius, near: -0.2f * caster.Radius, full: 2 * caster.Radius,
                far: 5 * caster.Radius, caster.Strength, caster.Owner, _shadowCorners);
            if (count + _shadowCorners.Count > _shadowVertices.Length)
            {
                Array.Resize(ref _shadowVertices, Math.Max(_shadowVertices.Length * 2, count + _shadowCorners.Count));
            }

            // Where each corner is on the image: in this caster's square, which is a little wider than the caster.
            (int column, int row) = (i % OutlineColumns, i / OutlineColumns);
            foreach (ShadowCorner corner in _shadowCorners)
            {
                var place = new Vector2(
                    (column + 0.5f + corner.Place.X * 0.5f / OutlineMargin) / OutlineColumns,
                    (row + 0.5f - corner.Place.Y * 0.5f / OutlineMargin) / OutlineRows);
                _shadowVertices[count++] = new VertexPositionColorTexture(corner.Position, new Color(0, 0, 0, corner.Strength), place);
            }
        }

        if (count == 0)
        {
            return;
        }

        _shadowEffect ??= new BasicEffect(_device) { TextureEnabled = true, VertexColorEnabled = true, LightingEnabled = false };
        (_shadowEffect.World, _shadowEffect.View, _shadowEffect.Projection, _shadowEffect.Texture) = (Matrix.Identity, _effect.View, _effect.Projection, _shadows);
        _device.BlendState = BlendState.AlphaBlend;
        _device.DepthStencilState = DepthStencilState.DepthRead;
        _device.RasterizerState = OverSurface;
        _device.SamplerStates[0] = SamplerState.LinearClamp;
        _device.Textures[0] = null;
        _shadowEffect.CurrentTechnique.Passes[0].Apply();
        _device.DrawUserPrimitives(PrimitiveType.TriangleList, _shadowVertices, 0, count / 3);
        _device.BlendState = BlendState.Opaque;
        _device.DepthStencilState = DepthStencilState.Default;
        _device.RasterizerState = RasterizerState.CullClockwise;
    }
}
