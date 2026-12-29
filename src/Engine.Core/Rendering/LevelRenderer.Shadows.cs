using Engine.Core.Objects;
using Engine.Core.Simulation;
using Engine.Core.Tags;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Engine.Core.Rendering;

// Shadows cast by things that move. As in Halo, each thing has a small image of its own, drawn from where its
// light comes from, and that is the direction the baked light under it stored. Halo keeps the thing's outline
// there. This keeps how far along the light's path each part of it is. Then whatever a shadow might reach is
// drawn again with a shader of our own, which darkens what is further along that path than the thing: the
// level, scenery, characters, and the thing itself.
public sealed partial class LevelRenderer
{
    /// <summary>Pixels along each side of one thing's square.</summary>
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

    // A shadow is cast from a little before its caster's middle, at full strength to a body's length past it,
    // and is gone by two and a half. Each is so many times the caster's reach.
    private const float ShadowNear = -0.2f;
    private const float ShadowFull = 2;
    private const float ShadowFar = 5;

    /// <summary>How many casters' shadows are taken in one drawing of something. More than this are taken in a second drawing, and so on.</summary>
    private const int CastersPerPass = 8;

    /// <summary>
    /// Something more casters reach than one drawing takes, such as the ground, is drawn a part of the picture
    /// at a time: this many parts each way, each with only the casters whose shadows could show there. That is
    /// more drawings, each of which costs the graphics card far less.
    /// </summary>
    private const int ShadowTiles = 4;

    /// <summary>Something that reaches this far or further gets a square twice as wide, so that its shadow is as sharp as a small thing's.</summary>
    private const float BigCaster = 2;

    /// <summary>No more than this many things get a big square. Each takes the room of four small ones.</summary>
    private const int MostBigCasters = 4;

    /// <summary>
    /// How much further along the light's path than the first still surface behind its caster a place may be and
    /// still take the shadow, as a share of the depth that is kept. The surface itself must take it, and on a
    /// slant it is a little further along at one side of a pixel than at the other.
    /// </summary>
    private const float BlockBias = 0.02f;

    /// <summary>A caster's depths are kept for this much further each way than it reaches, so that none is cut off.</summary>
    private const float DepthMargin = 1.1f;

    /// <summary>How much further along the light's path than its caster a place must be to be in its shadow, as a share of the depth that is kept.</summary>
    private const float DepthBias = 0.004f;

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

    /// <summary>The same, and only the part of the picture that the shadows being taken could show in is drawn.</summary>
    private static readonly RasterizerState OverSurfaceCut = new()
    {
        CullMode = CullMode.CullClockwiseFace,
        DepthBias = -0.00002f,
        SlopeScaleDepthBias = -1,
        MultiSampleAntiAlias = true,
        ScissorTestEnable = true,
    };

    /// <summary>Something that casts a shadow this frame.</summary>
    internal struct Caster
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

        /// <summary>For scenery, its number among the surfaces that never move, so that it is not taken for a wall behind itself. Otherwise -1.</summary>
        public int Owner;

        /// <summary>Where its square is in the image, counted in small squares from the top left, and how many small squares wide it is: 1, or 2 for something big.</summary>
        public int Column;
        public int Row;
        public int Squares;

        /// <summary>How far each way from its middle its depths are kept.</summary>
        public readonly float Depth => Radius * DepthMargin + 0.05f;

        /// <summary>How many pixels its square is across.</summary>
        public readonly int Pixels => OutlineSize * Squares;
    }

    /// <summary>What is there is multiplied by what is drawn.</summary>
    private static readonly BlendState ShadowBlend = new()
    {
        ColorSourceBlend = Blend.DestinationColor,
        ColorDestinationBlend = Blend.Zero,
        AlphaSourceBlend = Blend.Zero,
        AlphaDestinationBlend = Blend.One,
    };

    /// <summary>What is drawn is taken away from what is there.</summary>
    private static readonly BlendState ShadowSubtract = new()
    {
        ColorBlendFunction = BlendFunction.ReverseSubtract,
        ColorSourceBlend = Blend.One,
        ColorDestinationBlend = Blend.One,
        AlphaSourceBlend = Blend.Zero,
        AlphaDestinationBlend = Blend.One,
    };

    private readonly Caster[] _casters = new Caster[MostShadows];
    private int _casterCount;

    // Which casters' shadows might fall on what is being drawn now.
    private readonly int[] _reaching = new int[MostShadows];
    private int _reachingCount;

    // The part of the picture each caster's shadow could show in.
    private readonly Rectangle[] _casterSeen = new Rectangle[MostShadows];

    // The casters from the left of the picture to the right. Taken eight at a time in this order, each eight's
    // shadows show in a small part of the picture, and shadows that cross are mostly taken together.
    private readonly int[] _bySeen = new int[MostShadows];
    private readonly int[] _tileCasters = new int[MostShadows];
    private readonly Vector4[] _casterSide = new Vector4[CastersPerPass];
    private readonly Vector4[] _casterRise = new Vector4[CastersPerPass];
    private readonly Vector4[] _casterAway = new Vector4[CastersPerPass];
    private readonly Vector4[] _casterSquare = new Vector4[CastersPerPass];
    private readonly Vector4[] _casterShade = new Vector4[CastersPerPass];
    private readonly Vector4[] _casterToward = new Vector4[CastersPerPass];
    private RenderTarget2D? _shadows;

    // The first surface behind each caster that never moves, in the same squares.
    private RenderTarget2D? _blocks;
    private readonly List<System.Numerics.Vector3> _blockCorners = [];
    private VertexPosition[] _blockVertices = new VertexPosition[768];
    private Effect? _shadowEffect;
    private Vector4 _castDepth;
    private bool _isDrawingOutlines;

    /// <summary>False to draw no shadows of things that move. For checking and measuring.</summary>
    public bool DrawsShadows { get; set; } = true;

    /// <summary>How many times something was drawn again for the shadows on it in the last picture.</summary>
    public int ShadowPassesDrawn { get; private set; }

    /// <summary>How many things cast a shadow in the last picture.</summary>
    public int ShadowsCast => _casterCount;

    // The surfaces that never move, which decals are laid on. Made for one level, and made again when its scenery is not where it was.
    private SurfaceCatcher? _catcher;
    private object? _catcherOf;
    private ModelTag? _catcherLevel;
    private int _catcherScenery;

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

        _casterCount = DrawsShadows ? PlaceCasters(_casters, kept) : 0;
        if (_casterCount > 0)
        {
            DrawCasterDepths(clock);
            DrawBlocks();
        }

        // And the lights that are stopped by what is in their way: what each of them sees.
        FindLights(clock, view, isPreparing: true);
        if (_shadowLightCount > 0)
        {
            DrawLightDepths(clock);
        }

        if (_casterCount > 0 || _shadowLightCount > 0)
        {
            _device.SetRenderTarget(null);
        }
    }

    /// <summary>
    /// Gives each caster a square of the image, the nearest first. The image is a grid of small squares. A big
    /// thing takes four of them, so that a pixel of its shadow is no bigger than a pixel of a small thing's:
    /// the first few big things do, along the top. A caster there is no room for casts no shadow.
    /// </summary>
    /// <returns>How many have a square. They are the first that many.</returns>
    internal static int PlaceCasters(Span<Caster> casters, int count)
    {
        int big = 0;
        for (int i = 0; i < count && big < MostBigCasters; i++)
        {
            big += casters[i].Radius >= BigCaster ? 1 : 0;
        }

        // The big ones side by side along the top two rows. The small ones in what is left of those rows, and then the rest.
        (int nextBig, int nextSmall, int placed) = (0, 0, 0);
        int smallRoom = OutlineColumns * OutlineRows - big * 4;
        for (int i = 0; i < count; i++)
        {
            Caster caster = casters[i];
            if (caster.Radius >= BigCaster && nextBig < big)
            {
                (caster.Column, caster.Row, caster.Squares) = (nextBig++ * 2, 0, 2);
            }
            else if (nextSmall < smallRoom)
            {
                // Counted along the top two rows past the big squares, and then along the rows under them.
                int inTop = (OutlineColumns - big * 2) * 2;
                (caster.Column, caster.Row) = nextSmall < inTop
                    ? (big * 2 + nextSmall % (OutlineColumns - big * 2), nextSmall / (OutlineColumns - big * 2))
                    : ((nextSmall - inTop) % OutlineColumns, 2 + (nextSmall - inTop) / OutlineColumns);
                caster.Squares = 1;
                nextSmall++;
            }
            else
            {
                continue;
            }

            casters[placed++] = caster;
        }

        return placed;
    }

    /// <summary>Where a caster's square is in the image: its middle, and half its width and height, each as a share of the image's.</summary>
    internal static Vector4 FindSquare(in Caster caster) => new(
        (caster.Column + caster.Squares * 0.5f) / OutlineColumns, (caster.Row + caster.Squares * 0.5f) / OutlineRows,
        caster.Squares * 0.5f / OutlineColumns, caster.Squares * 0.5f / OutlineRows);

    /// <summary>True if a caster's shadow might fall on something this big in this place: if it is near the line the shadow is cast along.</summary>
    internal static bool Reaches(in Caster caster, System.Numerics.Vector3 center, float radius)
    {
        System.Numerics.Vector3 start = caster.Center - caster.Toward * (ShadowNear * caster.Radius);
        float length = (ShadowFar - ShadowNear) * caster.Radius;
        float along = Math.Clamp(System.Numerics.Vector3.Dot(center - start, -caster.Toward), 0, length);
        float reach = radius + caster.Radius * 1.42f;
        return System.Numerics.Vector3.DistanceSquared(center, start - caster.Toward * along) <= reach * reach;
    }

    /// <summary>What an object looks like, if it is one that casts a shadow as it moves.</summary>
    /// <param name="hasBakedLight">True if the level's light is baked, with the shadows of its scenery in it.</param>
    private (Tag Tag, IAppearance Look)? FindCaster(World world, DatumHandle handle, bool hasBakedLight)
    {
        ObjectData data = world.Objects.Get(handle);
        if (IsHidden(handle) || world.Level.Definitions[data.Definition].Tag is not IAppearance look)
        {
            return null;
        }

        var tag = (Tag)look;
        if (tag is BipedTag { Flags: var biped } && (biped & BipedFlags.NoShadow) != 0
            || tag is VehicleTag { Flags: var vehicle } && (vehicle & VehicleFlags.NoShadow) != 0
            || tag is DeviceMachineTag { MachineFlags: var machine } && (machine & MachineFlags.NoShadow) != 0)
        {
            // Its tag says it casts none.
            return null;
        }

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

        (_catcher, _catcherOf, _catcherLevel, _catcherScenery) = (new SurfaceCatcher(corners, owners), world.Level.Scenario, level, sceneryHash);
    }

    /// <summary>
    /// Draws each caster as seen from its light, into its own square of one image. What is kept is how far
    /// along the light's path each part of it is, the nearest part winning.
    /// </summary>
    private void DrawCasterDepths(WorldClock clock)
    {
        _shadows ??= new RenderTarget2D(
            _device, OutlineSize * OutlineColumns, OutlineSize * OutlineRows, mipMap: false, SurfaceFormat.Color, DepthFormat.Depth24);
        World world = clock.World;
        _device.SetRenderTarget(_shadows);

        // As far as can be kept, which is taken to mean nothing is there.
        _device.Clear(new Color(255, 255, 0, 0));
        _device.BlendState = BlendState.Opaque;
        _device.DepthStencilState = DepthStencilState.Default;
        _device.RasterizerState = RasterizerState.CullNone;
        _device.Textures[0] = null;
        (_effect.Alpha, _skinned.Alpha) = (1, 1);
        _isDrawingOutlines = true;
        for (int i = 0; i < _casterCount; i++)
        {
            Caster caster = _casters[i];
            if (FindCaster(world, caster.Handle, hasBakedLight: false) is not var (tag, look))
            {
                continue;
            }

            _device.Viewport = new Viewport(caster.Column * OutlineSize, caster.Row * OutlineSize, caster.Pixels, caster.Pixels);
            float half = caster.Radius * OutlineMargin;
            var view = Matrix.CreateLookAt(caster.Center + caster.Toward * (caster.Depth + 1), caster.Center, caster.Up);
            var projection = Matrix.CreateOrthographic(half * 2, half * 2, 0.05f, caster.Depth * 2 + 2);
            (_effect.View, _effect.Projection, _skinned.View, _skinned.Projection) = (view, projection, view, projection);
            _castDepth = FindDepthLine(caster);
            (System.Numerics.Vector3 position, System.Numerics.Quaternion rotation) = clock.GetTransform(caster.Handle);
            _effect.World = Matrix.CreateFromQuaternion(rotation) * Matrix.CreateTranslation(position);
            DrawShaded(clock, caster.Handle, tag, look, isMissing: false);
        }

        _isDrawingOutlines = false;
    }

    /// <summary>
    /// Draws, into a second image, the first wall or floor behind each caster that never moves: the level's own
    /// and its scenery's. A shadow stops there. Without this it would go on through a wall and lie on the floor
    /// of the next room. Only what is behind the caster counts, so the shader looks the caster up as it draws.
    /// </summary>
    private void DrawBlocks()
    {
        _blocks ??= new RenderTarget2D(
            _device, OutlineSize * OutlineColumns, OutlineSize * OutlineRows, mipMap: false, SurfaceFormat.Color, DepthFormat.Depth24);
        _device.SetRenderTarget(_blocks);

        // As far as can be kept, which is further than any shadow goes: nothing stops it.
        _device.Clear(new Color(255, 255, 0, 0));
        if (_catcher is not { IsEmpty: false } catcher || _shadows is null)
        {
            return;
        }

        _device.BlendState = BlendState.Opaque;
        _device.DepthStencilState = DepthStencilState.Default;
        _device.RasterizerState = RasterizerState.CullNone;
        Effect shader = _shadowEffect ??= LoadShader("Shadows");
        shader.CurrentTechnique = shader.Techniques["Block"];
        shader.Parameters["Bias"]?.SetValue(DepthBias);
        shader.Parameters["Depths"]?.SetValue(_shadows);
        for (int i = 0; i < _casterCount; i++)
        {
            ref readonly Caster caster = ref _casters[i];

            // A box round the box its shadow is cast through, square to the level.
            float half = caster.Radius * OutlineMargin;
            float reach = ShadowFar * caster.Radius;
            var low = new System.Numerics.Vector3(float.MaxValue);
            var high = new System.Numerics.Vector3(float.MinValue);
            for (int corner = 0; corner < 8; corner++)
            {
                System.Numerics.Vector3 at = caster.Center + caster.Across * ((corner & 1) == 0 ? -half : half) + caster.Up * ((corner & 2) == 0 ? -half : half)
                    - caster.Toward * ((corner & 4) == 0 ? -caster.Depth : reach);
                (low, high) = (System.Numerics.Vector3.Min(low, at), System.Numerics.Vector3.Max(high, at));
            }

            _blockCorners.Clear();
            catcher.FindIn(low, high, caster.Owner, _blockCorners);
            if (_blockCorners.Count == 0)
            {
                continue;
            }

            if (_blockVertices.Length < _blockCorners.Count)
            {
                Array.Resize(ref _blockVertices, Math.Max(_blockVertices.Length * 2, _blockCorners.Count));
            }

            for (int corner = 0; corner < _blockCorners.Count; corner++)
            {
                _blockVertices[corner] = new VertexPosition(_blockCorners[corner]);
            }

            // Seen as the caster was, but as far as its shadow goes.
            _device.Viewport = new Viewport(caster.Column * OutlineSize, caster.Row * OutlineSize, caster.Pixels, caster.Pixels);
            var view = Matrix.CreateLookAt(caster.Center + caster.Toward * (caster.Depth + 1), caster.Center, caster.Up);
            var projection = Matrix.CreateOrthographic(half * 2, half * 2, 0.05f, caster.Depth + 1 + reach + 1);
            shader.Parameters["ViewProjection"]?.SetValue(view * projection);
            shader.Parameters["CastDepth"]?.SetValue(FindDepthLine(caster));
            shader.Parameters["BlockSquare"]?.SetValue(FindSquare(caster));
            shader.CurrentTechnique.Passes[0].Apply();
            _device.DrawUserPrimitives(PrimitiveType.TriangleList, _blockVertices, 0, _blockCorners.Count / 3);
        }

        _device.Textures[0] = null;
        _device.Textures[1] = null;
    }

    /// <summary>
    /// What turns a place into how far along a caster's light's path it is: the place times the first three
    /// numbers, plus the fourth. 0 is the near side of what is kept for the caster, 0.5 its middle and 1 the far side.
    /// </summary>
    internal static Vector4 FindDepthLine(in Caster caster)
    {
        System.Numerics.Vector3 along = -caster.Toward / (2 * caster.Depth);
        return new Vector4(along.X, along.Y, along.Z, 0.5f - System.Numerics.Vector3.Dot(caster.Center, along));
    }

    /// <summary>The same for how far across a caster's square a place is, or how far up it: from -1 at one edge to 1 at the other.</summary>
    internal static Vector4 FindSquareLine(in Caster caster, System.Numerics.Vector3 axis)
    {
        System.Numerics.Vector3 along = axis / (caster.Radius * OutlineMargin);
        return new Vector4(along.X, along.Y, along.Z, -System.Numerics.Vector3.Dot(caster.Center, along));
    }

    /// <summary>Draws triangles of a caster into its square.</summary>
    private void DrawCast(Mesh mesh, int first, int count)
    {
        Effect shader = _shadowEffect ??= LoadShader("Shadows");
        shader.CurrentTechnique = shader.Techniques[mesh.IsSkinned ? "CastSkinned" : "CastStill"];
        shader.Parameters["World"]?.SetValue(mesh.IsSkinned ? _skinned.World : _effect.World);
        shader.Parameters["ViewProjection"]?.SetValue(_effect.View * _effect.Projection);
        shader.Parameters["CastDepth"]?.SetValue(_castDepth);
        if (mesh.IsSkinned)
        {
            shader.Parameters["Bones"]?.SetValue(_boneMatrices);
        }

        _device.SetVertexBuffer(mesh.Vertices);
        _device.Indices = mesh.Indices;
        shader.CurrentTechnique.Passes[0].Apply();
        _device.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, first * 3, count);
    }

    /// <summary>One of the engine's own shaders, which are built into it.</summary>
    private Effect LoadShader(string name) => new(_device, ReadShader(name));

    /// <summary>The bytes of one of the engine's own shaders, as its compiler wrote them.</summary>
    internal static byte[] ReadShader(string name)
    {
        using Stream stream = typeof(LevelRenderer).Assembly.GetManifestResourceStream("Shaders." + name)
            ?? throw new InvalidOperationException($"The shader {name} is missing from the engine. Run scripts/make-shaders.ps1 and build again.");
        var bytes = new byte[stream.Length];
        stream.ReadExactly(bytes);
        return bytes;
    }

    /// <summary>
    /// Works out which part of the picture each caster's shadow could show in: a box round where the shadow
    /// runs, as the camera sees it. Whatever takes shadows is then drawn again only inside those parts.
    /// </summary>
    private void FindShadowsSeen(Matrix viewProjection)
    {
        Viewport all = _device.Viewport;
        for (int i = 0; i < _casterCount; i++)
        {
            ref readonly Caster caster = ref _casters[i];
            float half = caster.Radius * OutlineMargin;
            (Vector2 low, Vector2 high) = (new Vector2(float.MaxValue), new Vector2(float.MinValue));
            bool isBehind = false;
            for (int corner = 0; corner < 8; corner++)
            {
                System.Numerics.Vector3 at = caster.Center + caster.Across * ((corner & 1) == 0 ? -half : half) + caster.Up * ((corner & 2) == 0 ? -half : half)
                    - caster.Toward * ((corner & 4) == 0 ? -caster.Depth : ShadowFar * caster.Radius);
                Vector4 seen = Vector4.Transform(new Vector4(at.X, at.Y, at.Z, 1), viewProjection);
                if (seen.W < 0.01f)
                {
                    // Part of it is beside the camera or behind, so it could be anywhere in the picture.
                    isBehind = true;
                    break;
                }

                var place = new Vector2(seen.X / seen.W, seen.Y / seen.W);
                (low, high) = (Vector2.Min(low, place), Vector2.Max(high, place));
            }

            if (isBehind)
            {
                _casterSeen[i] = all.Bounds;
                continue;
            }

            // From the picture's own measure, -1 to 1 with up as more, to pixels with down as more. A pixel to spare each way.
            int left = (int)MathF.Floor(all.X + (Math.Clamp(low.X, -1, 1) * 0.5f + 0.5f) * all.Width) - 1;
            int right = (int)MathF.Ceiling(all.X + (Math.Clamp(high.X, -1, 1) * 0.5f + 0.5f) * all.Width) + 1;
            int top = (int)MathF.Floor(all.Y + (0.5f - Math.Clamp(high.Y, -1, 1) * 0.5f) * all.Height) - 1;
            int bottom = (int)MathF.Ceiling(all.Y + (0.5f - Math.Clamp(low.Y, -1, 1) * 0.5f) * all.Height) + 1;
            _casterSeen[i] = Rectangle.Intersect(new Rectangle(left, top, right - left, bottom - top), all.Bounds);
        }

        for (int i = 0; i < _casterCount; i++)
        {
            int at = i;
            for (; at > 0 && _casterSeen[_bySeen[at - 1]].X > _casterSeen[i].X; at--)
            {
                _bySeen[at] = _bySeen[at - 1];
            }

            _bySeen[at] = i;
        }
    }

    /// <summary>Finds the casters whose shadows might fall on something this big in this place, for whatever is drawn next.</summary>
    /// <returns>How many there are.</returns>
    private int FindCastersOnto(System.Numerics.Vector3 center, float radius)
    {
        _reachingCount = 0;
        for (int i = 0; i < _casterCount; i++)
        {
            if (Reaches(_casters[_bySeen[i]], center, radius))
            {
                _reaching[_reachingCount++] = _bySeen[i];
            }
        }

        return _reachingCount;
    }

    /// <summary>
    /// Readies the shader to darken whatever is drawn next by some of the casters found: up to
    /// <see cref="CastersPerPass"/> of them, from one place in the list. Call <see cref="DoneWithShadows"/> after drawing.
    /// </summary>
    /// <param name="casters">Their numbers. No more than <see cref="CastersPerPass"/> are used.</param>
    /// <param name="technique">Which kind of corner is drawn: "TakeStill", "TakeSkinned", or "TakePainted" for a decal.</param>
    /// <param name="image">For a decal, its image.</param>
    /// <param name="light">For a decal that was drawn in the level's baked light, the image of that light it lies in.</param>
    private void UseCasters(ReadOnlySpan<int> casters, string technique, Matrix world, Texture2D? image = null, Texture2D? light = null)
    {
        for (int slot = 0; slot < CastersPerPass; slot++)
        {
            if (slot >= casters.Length)
            {
                // Not in use: nothing is ever inside its square, and it is not dark at all.
                (_casterSide[slot], _casterRise[slot], _casterAway[slot]) = (new Vector4(0, 0, 0, 2), new Vector4(0, 0, 0, 2), Vector4.Zero);
                (_casterSquare[slot], _casterShade[slot], _casterToward[slot]) = (Vector4.Zero, Vector4.Zero, Vector4.UnitY);
                continue;
            }

            int number = casters[slot];
            ref readonly Caster caster = ref _casters[number];
            _casterSide[slot] = FindSquareLine(caster, caster.Across);
            _casterRise[slot] = FindSquareLine(caster, caster.Up);
            _casterAway[slot] = FindDepthLine(caster);
            _casterSquare[slot] = FindSquare(caster);

            // Full to a body's length past its middle, and gone by two and a half, as depths are kept.
            float span = 2 * caster.Depth;
            _casterShade[slot] = new Vector4(
                caster.Strength, 0.5f + ShadowFull * caster.Radius / span, span / ((ShadowFar - ShadowFull) * caster.Radius),
                caster.Radius * OutlineMargin * 2 / caster.Pixels);
            _casterToward[slot] = new Vector4(caster.Toward.X, caster.Toward.Y, caster.Toward.Z, 0);
        }

        Effect shader = _shadowEffect ??= LoadShader("Shadows");
        shader.CurrentTechnique = shader.Techniques[technique];
        shader.Parameters["World"]?.SetValue(world);
        shader.Parameters["ViewProjection"]?.SetValue(_effect.View * _effect.Projection);
        SendFog(shader);
        shader.Parameters["CasterSide"]?.SetValue(_casterSide);
        shader.Parameters["CasterRise"]?.SetValue(_casterRise);
        shader.Parameters["CasterAway"]?.SetValue(_casterAway);
        shader.Parameters["CasterSquare"]?.SetValue(_casterSquare);
        shader.Parameters["CasterShade"]?.SetValue(_casterShade);
        shader.Parameters["CasterToward"]?.SetValue(_casterToward);
        shader.Parameters["ImageSize"]?.SetValue(new Vector2(OutlineSize * OutlineColumns, OutlineSize * OutlineRows));
        shader.Parameters["Bias"]?.SetValue(DepthBias);
        shader.Parameters["BlockBias"]?.SetValue(BlockBias);
        shader.Parameters["Depths"]?.SetValue(_shadows);
        shader.Parameters["Blocks"]?.SetValue((Texture2D?)_blocks ?? _white);
        shader.Parameters["Texture"]?.SetValue(image ?? _white);
        shader.Parameters["Light"]?.SetValue(light ?? _white);
        shader.Parameters["PaintLit"]?.SetValue(light is null ? 0f : 1f);
        if (technique == "TakeSkinned")
        {
            shader.Parameters["Bones"]?.SetValue(_boneMatrices);
        }

        // The shader says for itself how the depths are read, which changes how whatever was in that place is read. It is put back after.
        for (int i = 0; i < 4; i++)
        {
            _samplersBefore[i] = _device.SamplerStates[i];
            _device.SamplerStates[i] = _samplersBefore[0];
        }

        shader.CurrentTechnique.Passes[0].Apply();
        ShadowPassesDrawn++;
    }

    /// <summary>Puts back what <see cref="UseCasters"/> changed about how images are read.</summary>
    private void DoneWithShadows()
    {
        for (int i = 0; i < 4; i++)
        {
            _device.SamplerStates[i] = _samplersBefore[i];
            _device.Textures[i] = null;
        }
    }

    /// <summary>
    /// Draws triangles again to darken them where the casters found shade them. The mesh and where it
    /// goes are as they were for the first drawing of it. Where several of those shadows cross it is as
    /// dark as the darkest, not darker, unless there are more casters than one drawing takes.
    /// </summary>
    private void DrawShadowPass(Mesh mesh, int first, int count)
    {
        if (_reachingCount == 0 || count == 0 || _isDrawingOutlines || _shadows is null)
        {
            return;
        }

        BlendState before = _device.BlendState;
        _device.BlendState = ShadowBlend;
        _device.DepthStencilState = DepthStencilState.DepthRead;
        _device.RasterizerState = OverSurfaceCut;
        _device.SetVertexBuffer(mesh.Vertices);
        _device.Indices = mesh.Indices;
        Rectangle all = _device.Viewport.Bounds;
        Matrix world = mesh.IsSkinned ? _skinned.World : _effect.World;
        for (int tile = 0; tile < ShadowTiles * ShadowTiles; tile++)
        {
            // All of the picture at once, unless there are more casters than one drawing takes.
            Rectangle part = all;
            int found = _reachingCount;
            ReadOnlySpan<int> casters = _reaching.AsSpan(0, found);
            if (_reachingCount > CastersPerPass)
            {
                (int column, int row) = (tile % ShadowTiles, tile / ShadowTiles);
                (int left, int top) = (all.X + all.Width * column / ShadowTiles, all.Y + all.Height * row / ShadowTiles);
                part = new Rectangle(left, top, all.X + all.Width * (column + 1) / ShadowTiles - left, all.Y + all.Height * (row + 1) / ShadowTiles - top);
                found = 0;
                for (int i = 0; i < _reachingCount; i++)
                {
                    if (_casterSeen[_reaching[i]].Intersects(part))
                    {
                        _tileCasters[found++] = _reaching[i];
                    }
                }

                casters = _tileCasters.AsSpan(0, found);
            }

            for (int start = 0; start < found; start += CastersPerPass)
            {
                if (UseCasterGroup(casters.Slice(start, Math.Min(CastersPerPass, found - start)), part, mesh.IsSkinned, world))
                {
                    _device.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, first * 3, count);
                    DoneWithShadows();
                }
            }

            if (_reachingCount <= CastersPerPass)
            {
                break;
            }
        }

        _device.BlendState = before;
        _device.DepthStencilState = DepthStencilState.Default;
        _device.RasterizerState = RasterizerState.CullClockwise;
    }

    /// <summary>
    /// Readies the shader for some casters' shadows, and keeps what is drawn to as much of the picture as those
    /// shadows could show in. False if that is none of it, and then there is nothing to draw.
    /// </summary>
    /// <param name="within">The part of the picture being drawn to.</param>
    private bool UseCasterGroup(ReadOnlySpan<int> casters, Rectangle within, bool isSkinned, Matrix world)
    {
        Rectangle seen = _casterSeen[casters[0]];
        for (int i = 1; i < casters.Length; i++)
        {
            seen = Rectangle.Union(seen, _casterSeen[casters[i]]);
        }

        seen = Rectangle.Intersect(seen, within);
        if (seen.Width <= 0 || seen.Height <= 0)
        {
            return false;
        }

        _device.ScissorRectangle = seen;
        UseCasters(casters, isSkinned ? "TakeSkinned" : "TakeStill", world);
        return true;
    }

    /// <summary>
    /// Darkens the level's own walls and floors where shadows fall on them, a piece at a time, so that a
    /// piece no shadow reaches is not drawn again.
    /// </summary>
    private void DrawLevelShadows(ModelTag model)
    {
        if (_casterCount == 0 || GetModelMesh(model) is not Mesh { IsEmpty: false, Chunks: { } pieces } mesh)
        {
            return;
        }

        // The casters eight at a time, and for each eight every piece that any of them reaches. The shader is
        // made ready once for the eight, which is most of the work, and not once for each piece.
        BlendState before = _device.BlendState;
        _device.BlendState = ShadowBlend;
        _device.DepthStencilState = DepthStencilState.DepthRead;
        _device.RasterizerState = OverSurfaceCut;
        _device.SetVertexBuffer(mesh.Vertices);
        _device.Indices = mesh.Indices;
        for (int start = 0; start < _casterCount; start += CastersPerPass)
        {
            _reachingCount = Math.Min(CastersPerPass, _casterCount - start);
            for (int i = 0; i < _reachingCount; i++)
            {
                _reaching[i] = _bySeen[start + i];
            }

            if (!UseCasterGroup(_reaching.AsSpan(0, _reachingCount), _device.Viewport.Bounds, isSkinned: false, Matrix.Identity))
            {
                continue;
            }

            for (int number = 0; number < Math.Min(model.Parts.Count, pieces.Length); number++)
            {
                ModelPart part = model.Parts[number];
                if ((uint)part.Material < (uint)model.Materials.Count && model.Materials[part.Material] is { Breakable: true } or { SeeThrough: true })
                {
                    // Not its glass: a shadow lies on what is behind it.
                    continue;
                }

                foreach (LevelChunk piece in pieces[number])
                {
                    if ((!CullsOutOfView || IsInView(piece)) && IsReached(piece))
                    {
                        _device.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, piece.FirstTriangle * 3, piece.TriangleCount);
                    }
                }
            }

            DoneWithShadows();
        }

        _device.BlendState = before;
        _device.DepthStencilState = DepthStencilState.Default;
        _device.RasterizerState = RasterizerState.CullClockwise;
        _reachingCount = 0;
    }

    /// <summary>True if the shadow of any of the casters being taken might fall on a piece of the level.</summary>
    private bool IsReached(in LevelChunk piece)
    {
        System.Numerics.Vector3 middle = (piece.Low + piece.High) / 2;
        float reach = System.Numerics.Vector3.Distance(piece.Low, piece.High) / 2;
        for (int i = 0; i < _reachingCount; i++)
        {
            if (Reaches(_casters[_reaching[i]], middle, reach))
            {
                return true;
            }
        }

        return false;
    }
}
