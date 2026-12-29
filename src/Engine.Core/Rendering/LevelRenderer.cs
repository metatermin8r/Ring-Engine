using System.Runtime.InteropServices;
using Engine.Core.Objects;
using Engine.Core.Simulation;
using Engine.Core.Tags;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Engine.Core.Rendering;

/// <summary>
/// Draws a running world, lit by one sun. It only ever reads, so it cannot affect
/// the simulation. It can also draw models by themselves, for an editor to show one.
/// </summary>
public sealed partial class LevelRenderer : IDisposable
{
    public static readonly Color SkyColor = new(120, 160, 200);

    private static readonly Color MissingColor = Color.Magenta;

    private static readonly VertexDeclaration VertexLayout = new(
        ModelVertex.SizeInBytes,
        new VertexElement(0, VertexElementFormat.Vector3, VertexElementUsage.Position, 0),
        new VertexElement(12, VertexElementFormat.Vector3, VertexElementUsage.Normal, 0),
        new VertexElement(24, VertexElementFormat.Vector2, VertexElementUsage.TextureCoordinate, 0));

    /// <summary>The same, with which bones move each vertex and how much.</summary>
    private static readonly VertexDeclaration SkinnedLayout = new(
        SkinnedVertex.SizeInBytes,
        new VertexElement(0, VertexElementFormat.Vector3, VertexElementUsage.Position, 0),
        new VertexElement(12, VertexElementFormat.Vector3, VertexElementUsage.Normal, 0),
        new VertexElement(24, VertexElementFormat.Vector2, VertexElementUsage.TextureCoordinate, 0),
        new VertexElement(32, VertexElementFormat.Byte4, VertexElementUsage.BlendIndices, 0),
        new VertexElement(36, VertexElementFormat.Vector4, VertexElementUsage.BlendWeight, 0));

    /// <summary>A corner of a level with baked light: where it is on its own image, and where on the image of the light.</summary>
    private static readonly VertexDeclaration LitLayout = new(
        LitVertex.SizeInBytes,
        new VertexElement(0, VertexElementFormat.Vector3, VertexElementUsage.Position, 0),
        new VertexElement(12, VertexElementFormat.Vector2, VertexElementUsage.TextureCoordinate, 0),
        new VertexElement(20, VertexElementFormat.Vector2, VertexElementUsage.TextureCoordinate, 1));

    private readonly GraphicsDevice _device;
    private readonly SurfaceEffect _effect;

    // For a surface with baked light: one image times another, times two.
    private readonly SurfaceEffect _lit;
    private readonly Dictionary<LightmapTag, LitImages> _lightmaps = [];

    // Which sky the lights were last set from, so that they are only worked out when it changes.
    private object? _skyOf;
    private SkySettings? _sky;

    // Reads the baked light under whatever moves. Made for one lightmap, and made again when that changes.
    private LightProbe? _probe;
    private LightmapTag? _probeOf;

    // MonoGame's own effect for models with bones. It always wants an image, so plain colors get a white one.
    private readonly SurfaceEffect _skinned;
    private readonly Texture2D _white;
    private readonly Poser _poser = new();
    private readonly System.Numerics.Matrix4x4[] _bones = new System.Numerics.Matrix4x4[ModelTag.MaxNodes];
    private readonly Matrix[] _boneMatrices = new Matrix[ModelTag.MaxNodes];
    private readonly ParticleRenderer _particles;
    private readonly Dictionary<object, Mesh> _meshes = [];
    private readonly Dictionary<BitmapTag, Texture2D> _textures = [];

    // What the camera sees, as six planes. Anything wholly outside them is left out.
    private readonly BoundingFrustum _frustum = new(Matrix.Identity);

    /// <summary>A ball round something is this much bigger than it measures, for a limb a clip has thrown out.</summary>
    private const float ViewMargin = 0.5f;

    /// <summary>
    /// False to draw everything, in view or not. The picture should be the same either way: this is for
    /// checking that it is, and for measuring what leaving things out saves.
    /// </summary>
    public bool CullsOutOfView { get; set; } = true;

    /// <summary>What to leave out because an editor has hidden it, or null for nothing.</summary>
    public HiddenSet? Hidden { get; set; }

    private bool IsHidden(DatumHandle handle) => Hidden?.Objects.Contains(handle) == true;

    /// <summary>How many objects were left out of the last picture for being out of view.</summary>
    public int ObjectsCulled { get; private set; }

    /// <summary>How many of the level's own triangles were drawn in the last picture. All of them with nothing left out.</summary>
    public int LevelTrianglesDrawn { get; private set; }
    private readonly HashSet<object> _used = [];

    public LevelRenderer(GraphicsDevice device)
    {
        _device = device;
        _white = new Texture2D(device, 1, 1);
        _white.SetData([Color.White]);

        // The engine's own shader for surfaces, once for each kind of corner it is given.
        byte[] surface = ReadShader("Surface");
        _effect = new SurfaceEffect(device, surface, SurfaceKind.Still, _white);
        _skinned = new SurfaceEffect(device, surface, SurfaceKind.Skinned, _white);
        _lit = new SurfaceEffect(device, surface, SurfaceKind.Lit, _white);
        SetLights(_effect, null);
        SetLights(_skinned, null);
        _particles = new ParticleRenderer(device);
    }

    /// <summary>Everything is lit the same way, whichever effect draws it.</summary>
    /// <param name="sky">The level's sky, or null for the plain light that a model is shown in by itself.</param>
    private static void SetLights(SurfaceEffect effect, SkySettings? sky)
    {
        if (sky is not null)
        {
            SetLights(effect, sky.Indoor + sky.Outdoor, sky.Colors.Length > 0 ? sky.Colors[0] : System.Numerics.Vector3.Zero, FindSunDirection(sky));
            return;
        }

        effect.AmbientLightColor = new Vector3(0.38f, 0.4f, 0.45f);
        effect.SetLight(0, -Vector3.Normalize(new Vector3(-0.5f, -1, -0.35f)), new Vector3(0.72f, 0.7f, 0.64f));

        // A little light from the far side, so that shaded faces keep their shape.
        effect.SetLight(1, -Vector3.Normalize(new Vector3(0.7f, -0.15f, 0.5f)), new Vector3(0.2f, 0.22f, 0.28f));
        effect.ClearLight(2);
    }

    private static System.Numerics.Vector3 FindSunDirection(SkySettings sky) =>
        sky.Directions.Length > 0 ? sky.Directions[0] : System.Numerics.Vector3.UnitY;

    /// <summary>
    /// Lights what moves to match the baked light on a level: as bright as the level where the sun falls
    /// squarely on it, and as bright as the level's shade on the side turned away.
    /// </summary>
    /// <param name="shade">The light that comes from every side.</param>
    /// <param name="sun">The light that comes from one.</param>
    /// <param name="toward">A line toward that light.</param>
    private static void SetLights(SurfaceEffect effect, System.Numerics.Vector3 shade, System.Numerics.Vector3 sun, System.Numerics.Vector3 toward)
    {
        Vector3 shaded = ForScreen(shade);
        effect.AmbientLightColor = shaded;
        effect.SetLight(0, toward, Vector3.Max(ForScreen(shade + sun) - shaded, Vector3.Zero));

        // A little of the same light from the far side, so that shaded faces keep their shape.
        effect.SetLight(1, -Vector3.Normalize(new Vector3(toward.X, -0.15f, toward.Z)), shaded * 0.3f);
        effect.ClearLight(2);
    }

    /// <summary>
    /// Lights the next thing drawn by the baked light on the ground under it, from the side that light came
    /// from: so someone standing in a shadow is in shadow, and someone under a lamp is lit from above.
    /// Over no ground at all, it is lit by the open sky.
    /// </summary>
    private void LightBy(System.Numerics.Vector3 position)
    {
        if (_probe is null || _sky is null)
        {
            return;
        }

        System.Numerics.Vector3 shade = _sky.Indoor + _sky.Outdoor;
        System.Numerics.Vector3 toward = FindSunDirection(_sky);
        System.Numerics.Vector3 sun = _sky.Colors.Length > 0 ? _sky.Colors[0] : System.Numerics.Vector3.Zero;
        if (_probe.Find(position) is GroundLight ground)
        {
            (shade, sun, toward) = (ground.Shade, ground.Lamp, ground.Toward);
        }

        SetLights(_effect, shade, sun, toward);
        SetLights(_skinned, shade, sun, toward);
    }

    /// <summary>An amount of light as a screen shows it.</summary>
    private static Vector3 ForScreen(System.Numerics.Vector3 light) => new(
        MathF.Pow(MathF.Max(light.X, 0), 1 / LightmapTag.Gamma), MathF.Pow(MathF.Max(light.Y, 0), 1 / LightmapTag.Gamma),
        MathF.Pow(MathF.Max(light.Z, 0), 1 / LightmapTag.Gamma));

    /// <summary>Lights whatever moves by a level's sky, or by the plain light if it has none.</summary>
    /// <param name="from">The sky's tag, or anything else that stays the same while the light does.</param>
    private void UseSky(object? from, Func<SkySettings?> find)
    {
        if (!ReferenceEquals(from, _skyOf))
        {
            _sky = find();
            SetLights(_effect, _sky);
            SetLights(_skinned, _sky);
            _skyOf = from;
        }
    }

    /// <summary>
    /// Gets ready to draw models one at a time with <see cref="DrawModel"/>. Finish with
    /// <see cref="End"/>. Drawing a level does both by itself.
    /// </summary>
    public void Begin(Matrix view, Matrix projection)
    {
        SetUp(view, projection);
        UseSky(null, () => null);
    }

    private void SetUp(Matrix view, Matrix projection)
    {
        _device.BlendState = BlendState.Opaque;
        _device.DepthStencilState = DepthStencilState.Default;
        // MonoGame names the side to hide. Front faces run counter-clockwise, as in glTF.
        _device.RasterizerState = RasterizerState.CullClockwise;

        // Creating a texture can quietly replace the one in this slot. See ImGuiRenderer.
        _device.Textures[0] = null;
        _effect.View = view;
        _effect.Projection = projection;
        _lit.View = view;
        _lit.Projection = projection;
        _skinned.View = view;
        _skinned.Projection = projection;
    }

    /// <summary>
    /// Draws one model, between <see cref="Begin"/> and <see cref="End"/>. Returns false
    /// if there is nothing to draw, because its data is damaged or it is empty.
    /// </summary>
    /// <param name="bones">From a <see cref="Poser"/>, one for each of the model's bones. Not used for a model with none.</param>
    /// <param name="world">Where the model's origin goes.</param>
    public bool DrawModel(ModelTag model, ReadOnlySpan<System.Numerics.Matrix4x4> bones, Matrix world)
    {
        if (GetModelMesh(model) is not Mesh { IsEmpty: false } mesh)
        {
            return false;
        }

        DrawPosed(model, mesh, bones, world);
        return true;
    }

    /// <summary>
    /// Draws the simple shape that something with no model is seen as, between <see cref="Begin"/> and
    /// <see cref="End"/>. Returns false if the tag is not for anything that can be seen.
    /// </summary>
    public bool DrawShape(Tag tag, Matrix world)
    {
        if (tag is not IAppearance look)
        {
            return false;
        }

        _effect.World = world;
        DrawShape(tag, look, new Color(look.Color.Red, look.Color.Green, look.Color.Blue));
        return true;
    }

    /// <summary>Frees graphics memory for whatever was not drawn since <see cref="Begin"/>.</summary>
    public void End() => ReleaseUnused();

    /// <param name="player">Whoever's eyes this is seen through, or null for a free camera.</param>
    public void Draw(WorldClock clock, Matrix view, Matrix projection, PlayerView? player = null)
    {
        SetUp(view, projection);
        World world = clock.World;

        // From a camera that a script has put somewhere, or from behind a vehicle, the player is seen like anyone else.
        DatumHandle unseen = player?.ScriptedUnit ?? DatumHandle.None;
        player = player is not null && player.FindScriptedView() is null && !player.IsSeenFromOutside ? player : null;
        DatumHandle self = player?.Biped ?? DatumHandle.None;
        BipedData? body = self.IsNone ? null : world.Bipeds.Get(self);
        UseLevel(world, out ModelTag? level, out LightmapTag? baked);
        _frustum.Matrix = view * projection;
        (ObjectsCulled, LevelTrianglesDrawn, LightPassesDrawn, ShadowPassesDrawn) = (0, 0, 0, 0);
        FindShadowsSeen(view * projection);
        FindLights(clock, view);

        // The sky goes down first and in clear air. The fog is over everything that follows, until the player's own arms.
        System.Numerics.Vector3 eye = Matrix.Invert(view).Translation.ToNumerics();
        SkyTag? seen = world.Level.Scenario.Sky is { Slot.State: TagState.Loaded, Tag: SkyTag found } ? found : null;
        // The fog planes first, since the sky is seen through them too.
        UseFogPlanes(world.Level.Scenario, eye);
        DrawSky(seen, eye, (world.Tick + clock.Blend) * EngineInfo.SecondsPerTick);

        UseFog(FindFog(world, seen, eye));
        if (level is not null)
        {
            // Its breakable pieces are left out here, and drawn after everything else, so that what is behind them shows through.
            _isDrawingLevel = true;
            if (baked is not null)
            {
                DrawLit(level, baked);
            }
            else
            {
                DrawModel(level, _bones, Matrix.Identity);
            }

            _isDrawingLevel = false;

            // Then whatever of it a shadow falls on, again, to darken it. And whatever a light reaches, with that light added.
            DrawLevelShadows(level);
            _lightsAllowed = true;
            DrawLevelLights(level);
        }

        (ModelTag Hands, Playing Playing)? arms = player?.FindFirstPerson();
        bool isZoomed = player?.IsZoomed == true;
        if (arms is var (ownHands, ownClips) && !_poser.CanMove(ownHands, ownClips.Graph!))
        {
            // The weapon's clips were made for somebody else's arms. They would hang at rest, out of sight, and the weapon with them.
            arms = null;
        }

        foreach (DatumHandle handle in world.Objects)
        {
            TagSlot definition = world.Level.Definitions[world.Objects.Get(handle).Definition];
            if (definition.Tag is not IAppearance look || handle == unseen
                || (body is not null && (handle == self || handle == body.Value.SpareWeapon)))
            {
                // Nobody sees their own head, or the weapon on their back.
                continue;
            }

            if (body is not null && handle == body.Value.Weapon && (arms is not null || isZoomed))
            {
                // In the player's own arms, which are drawn last and over everything. Or they are looking through
                // its zoom, and it would only be in the way, so as in Halo it is not drawn at all.
                continue;
            }

            if (definition.Tag is DeviceMachineTag { Model.IsNone: true } && world.Devices.Get(handle).IsSolid == 0)
            {
                // A machine with no model is drawn as the shape that blocks the way, so only while it does.
                continue;
            }

            // The weapon in the player's hands moves with their view, not a tick behind it.
            (System.Numerics.Vector3 position, System.Numerics.Quaternion rotation) = body is not null && handle == body.Value.Weapon
                ? player!.FindWeaponTransform()
                : clock.GetTransform(handle);
            if (definition.Tag is ProjectileTag projectile)
            {
                position += FindBarrelOffset(clock, handle, projectile, rotation);
            }

            if (definition.Tag is DeviceMachineTag { MachineType: MachineType.Door, AnimationGraph.IsNone: true } door && door.Travel != System.Numerics.Vector3.Zero)
            {
                // A door with no clip to open by is drawn slid aside, by as much of its travel as it is open. It blocks
                // the way or it does not, as any door: this is only where it is seen.
                DeviceData opening = world.Devices.Get(handle);
                float open = Math.Clamp(opening.Position - opening.Speed * EngineInfo.SecondsPerTick * (1 - clock.Blend), 0, 1);
                position += System.Numerics.Vector3.Transform(door.Travel * open, rotation);
            }

            _effect.World = Matrix.CreateFromQuaternion(rotation) * Matrix.CreateTranslation(position);
            if (definition.Tag is WeaponTag carried && (body is null || handle != body.Value.Weapon) && FindCarried(clock, handle, carried) is Matrix onBody)
            {
                _effect.World = onBody;
            }

            if (CullsOutOfView && !IsInView(definition.Tag, look, position, rotation, _effect.World.Translation))
            {
                // Nobody is looking at it. What it is drawn with is kept for when they do.
                KeepLoaded(definition.Tag, look);
                ObjectsCulled++;
                continue;
            }

            if (IsHidden(handle))
            {
                KeepLoaded(definition.Tag, look);
                continue;
            }

            LightBy(position);
            _lightsAllowed = true;
            if (_viewLightCount > 0 || _casterCount > 0)
            {
                FindReach(definition.Tag, look, position, rotation, out System.Numerics.Vector3 middle, out float reach);
                middle += _effect.World.Translation.ToNumerics() - position;
                SelectLights(middle, reach + ViewMargin, handle);
                FindCastersOnto(middle, reach + ViewMargin);
            }

            DrawObject(clock, handle, definition.Tag, look, isMissing: definition.State != TagState.Loaded);
            (_drawLights, _reachingCount) = (0, 0);
        }

        if (_probe is not null)
        {
            // Back to the light of the open sky, for whatever is not over any one spot.
            SetLights(_effect, _sky);
            SetLights(_skinned, _sky);
        }

        // Marks on the level lie under the shadows that cross them.
        (_lightsAllowed, _drawLights) = (false, 0);
        DrawDecals(clock);

        // The shadows were made ready by Prepare, and are used once.
        (_casterCount, _reachingCount, _shadowLightCount) = (0, 0, 0);
        if (level is not null && world.Level.Structure is StructureGrid grid)
        {
            DrawBreakables(world, grid, level);
        }

        _particles.Planes = _fogPlanes;
        _particles.Draw(clock, view, projection, _fog, CullsOutOfView ? _frustum : null);
        DrawWeather(world, eye, view, (world.Tick + clock.Blend) * EngineInfo.SecondsPerTick);
        DrawSunBeams(world, seen, eye, view, projection);
        UseFog(default);
        if (!isZoomed && arms is var (hands, playing))
        {
            // The player's own arms are in whatever light they are standing in, and in that of any light near them.
            LightBy(clock.GetTransform(self).Position);
            _lightsAllowed = true;
            SelectLights(eye, ArmsReach, self);
            DrawFirstPerson(clock, player!, body!.Value.Weapon, hands, playing, view, projection);
            (_lightsAllowed, _drawLights) = (false, 0);
        }

        DrawFlares(world, seen, eye, view, projection);
        DrawLightFlares(world, eye, view, projection);
        End();
    }

    /// <summary>Finds a level's walls and floors and their baked light, and sets the light for what moves in it.</summary>
    private void UseLevel(World world, out ModelTag? level, out LightmapTag? baked)
    {
        // The level's walls and floors never move, so they are drawn once, where they were made.
        level = world.Level.Scenario.Structure is { Slot.State: TagState.Loaded, Tag: StructureTag { Model: { Slot.State: TagState.Loaded, Tag: ModelTag walls } } }
            ? walls : null;
        baked = level is null ? null : ((StructureTag)world.Level.Scenario.Structure.Tag!).FindLightmap(level);

        // A level with a sky, or with baked light, lights what moves in it to match. Any other is lit as it always was.
        if (world.Level.Scenario.Sky is { Slot.State: TagState.Loaded, Tag: SkyTag sky })
        {
            UseSky(sky, () => SkySettings.From(sky));
        }
        else
        {
            LightmapTag? light = baked;
            UseSky(light is null ? null : SkySettings.Daylight, () => light is null ? null : SkySettings.Daylight);
        }

        if (!ReferenceEquals(baked, _probeOf))
        {
            (_probe, _probeOf) = (baked is null ? null : new LightProbe(level!, baked), baked);
        }
    }

    /// <summary>
    /// Draws the player's arms and the weapon in them. As in Halo, they are drawn apart
    /// from the world, with a near edge of their own: nothing in the level can hide them,
    /// and standing against a wall does not cut the weapon off.
    /// </summary>
    /// <param name="hands">The arms' model, which has the eye at its origin.</param>
    private void DrawFirstPerson(
        WorldClock clock, PlayerView player, DatumHandle weapon, ModelTag hands, in Playing playing, Matrix view, Matrix projection)
    {
        // The same view, seen from as near as a hand's breadth and no farther than the arms reach.
        const float Near = 0.01f;
        const float Far = 20;
        projection.M33 = Far / (Near - Far);
        projection.M43 = Near * Far / (Near - Far);
        _device.Clear(ClearOptions.DepthBuffer, Color.Transparent, 1, 0);
        SetUp(view, projection);

        // They move with the view, not a tick behind it.
        Matrix eye = Matrix.CreateFromQuaternion(player.Aim) * Matrix.CreateTranslation(player.FindEye());
        if (playing.Graph?.FindFirstPerson(FirstPersonAction.Melee) is not >= 0)
        {
            // With no clip for a melee, the arms and the weapon are thrown forward together.
            (System.Numerics.Vector3 shove, System.Numerics.Quaternion turn) = player.FindMeleeSwing();
            eye = Matrix.CreateFromQuaternion(turn) * Matrix.CreateTranslation(shove) * eye;
        }

        var tag = (WeaponTag)clock.World.Objects.GetDefinition(weapon);
        ModelTag? ownModel = tag.FirstPersonModel is { Slot.State: TagState.Loaded, Tag: ModelTag seen } && !GetModelMesh(seen).IsEmpty ? seen : null;
        ModelTag? held = ownModel ?? (tag.Model.Slot?.State == TagState.Loaded && tag.Model.Tag?.FindDataProblem() is null ? tag.Model.Tag : null);
        _poser.FindBones(hands, playing, _bones);
        System.Numerics.Matrix4x4? place = _poser.FindHeld(hands, ModelTag.HandMarker, held, ModelTag.GripMarker);
        if (place is not null && held is not null && playing.Graph is { FirstPersonIkPoints: { Count: > 0 } points })
        {
            // The other hand goes to the weapon, wherever the clip left it.
            _poser.ReachFor(hands, points, held, place.Value, _bones);
        }

        if (GetModelMesh(hands) is Mesh { IsEmpty: false } mesh)
        {
            DrawPosed(hands, mesh, _bones, eye);
        }

        if (place is null)
        {
            // Arms with nowhere to hold a weapon are drawn empty.
            return;
        }

        _effect.World = (Matrix)place.Value * eye;
        if (ownModel is not null)
        {
            _poser.FindBones(ownModel, default, _bones);
            DrawPosed(ownModel, GetModelMesh(ownModel), _bones, _effect.World);
        }
        else
        {
            DrawObject(clock, weapon, tag, tag, isMissing: false);
        }
    }

    public void Dispose()
    {
        foreach (IDisposable resource in _meshes.Values.Concat<IDisposable>(_textures.Values).Concat(_lightmaps.Values.SelectMany(images => images.Pages)))
        {
            resource.Dispose();
        }

        _effect.Dispose();
        _lit.Dispose();
        _shadowEffect?.Dispose();
        _shadows?.Dispose();
        _blocks?.Dispose();
        _lightDepths?.Dispose();
        _flareEffect?.Dispose();
        _lightEffect?.Dispose();
        _beamEffect?.Dispose();
        _sunMask?.Dispose();
        _weatherEffect?.Dispose();
        DisposeDecals();
        _skinned.Dispose();
        _white.Dispose();
        _particles.Dispose();
    }

    /// <summary>
    /// Projectiles really start at the eyes, so that they hit what is being aimed
    /// at. Drawing them from the barrel at first, then easing onto their true path,
    /// is what makes them visible to whoever fired them.
    /// </summary>
    private static System.Numerics.Vector3 FindBarrelOffset(
        WorldClock clock, DatumHandle handle, ProjectileTag tag, System.Numerics.Quaternion rotation)
    {
        const float TicksToEase = 8;
        World world = clock.World;
        ProjectileData data = world.State.Projectiles.Get(world.Objects.Get(handle).Details);
        float age = world.Tick + clock.Blend - (data.End - EngineInfo.ToTicks(tag.Lifetime));
        if (age >= TicksToEase || data.HasBounced != 0 || !world.Objects.Exists(data.Owner)
            || world.Bipeds.GetWeaponInUse(data.Owner) is not var (_, weapon, isMounted) || isMounted)
        {
            // A vehicle's weapon really does fire from its barrel.
            return System.Numerics.Vector3.Zero;
        }

        System.Numerics.Vector3 barrel = BipedSystem.FindBarrel(weapon) with { Z = 0 };
        return System.Numerics.Vector3.Transform(barrel, rotation) * (1 - Math.Max(age, 0) / TicksToEase);
    }

    /// <summary>How bright whatever is being drawn is. A wrecked vehicle is drawn burnt.</summary>
    private float _shade = 1;

    private void DrawObject(WorldClock clock, DatumHandle handle, Tag tag, IAppearance look, bool isMissing)
    {
        _shade = tag is VehicleTag && clock.World.Vehicles.IsWreck(handle) ? WreckShade : 1;

        // Someone camouflaged is drawn mostly see-through, and so is what they carry.
        World world = clock.World;
        DatumHandle wearer = tag is BipedTag ? handle
            : tag is WeaponTag && world.State.Weapons.Get(world.Objects.Get(handle).Details).Owner is { IsNone: false } owner
                && world.Objects.Exists(owner) && world.Objects.Get(owner).Type == ObjectType.Biped ? owner : DatumHandle.None;
        float camo = wearer.IsNone ? 0 : world.Bipeds.Get(wearer).Camo;
        if (camo > 0)
        {
            _device.BlendState = BlendState.NonPremultiplied;
            (_effect.Alpha, _skinned.Alpha) = (1 - camo * MostCamouflage, 1 - camo * MostCamouflage);
        }

        DrawShaded(clock, handle, tag, look, isMissing);
        if (camo > 0)
        {
            _device.BlendState = BlendState.Opaque;
            (_effect.Alpha, _skinned.Alpha) = (1, 1);
        }

        _shade = 1;
    }

    /// <summary>How much of someone fully camouflaged is hidden. A little always shows, or they could not be found at all.</summary>
    private const float MostCamouflage = 0.9f;

    private const float WreckShade = 0.25f;

    private void DrawShaded(WorldClock clock, DatumHandle handle, Tag tag, IAppearance look, bool isMissing)
    {
        if (!look.Model.IsNone)
        {
            ModelTag model = look.Model.Tag!;
            if (look.Model.Slot!.State == TagState.Loaded && GetModelMesh(model) is Mesh { IsEmpty: false } modelMesh)
            {
                DrawPosed(model, modelMesh, _bones, modelMesh.IsSkinned ? Pose(clock, handle, tag, model) : _effect.World);
                return;
            }

            isMissing = true;
        }

        // Anything that failed to load is drawn in a color nobody would choose.
        Color color = isMissing ? MissingColor : new Color(look.Color.Red * _shade, look.Color.Green * _shade, look.Color.Blue * _shade);
        DrawShape(tag, look, color);
    }

    private void DrawShape(Tag tag, IAppearance look, Color color)
    {
        Mesh mesh = GetMesh(tag, () =>
        {
            (ModelVertex[] vertices, int[] indices) = ShapeGeometry.Create(look.Shape, look.Size);
            return new Mesh(_device, vertices, indices);
        });
        DrawTriangles(mesh, 0, mesh.TriangleCount, color, null, glow: null);
        if (!_isDrawingOutlines && _effect.Alpha >= 1)
        {
            // Whatever shadows fall on it darken it, and then the lights picked for it are added over that.
            DrawShadowPass(mesh, 0, mesh.TriangleCount);
            DrawLightPass(mesh, 0, mesh.TriangleCount, color, null);
        }
    }

    /// <summary>
    /// Works out a model's bones: by the clips its biped is playing, or at rest for
    /// anything else. Returns where the model's origin goes.
    /// </summary>
    private Matrix Pose(WorldClock clock, DatumHandle handle, Tag tag, ModelTag model)
    {
        Matrix world = _effect.World;
        var playing = default(Playing);
        if (tag is BipedTag biped)
        {
            playing = FindPlaying(clock, handle, biped);

            // A character is made standing on its origin, and a biped's place is its middle.
            world = Matrix.CreateTranslation(0, -biped.Height / 2, 0) * world;
        }
        else if (tag is DeviceMachineTag machine)
        {
            // What is on screen is part of the way from the tick before last to the last one.
            DeviceData device = clock.World.Devices.Get(handle);
            float position = device.Position - device.Speed * EngineInfo.SecondsPerTick * (1 - clock.Blend);
            playing = Poser.FindDevicePlaying(machine.AnimationGraph.Tag, position, device.Track);
            if (DeviceSystem.FollowsClip(machine))
            {
                // The object has gone where the clip takes the model's first bone, and turned as it turns, and the
                // clip moves that bone too. So the model is drawn from where the machine was placed, as it was
                // turned then, or it would go twice as far and turn twice as much.
                System.Numerics.Vector3 home = device.Home - new System.Numerics.Vector3(0, DeviceSystem.FindSink(device, machine), 0);
                System.Numerics.Quaternion turn = device.HomeRotation;
                world = Matrix.CreateFromQuaternion(new Quaternion(turn.X, turn.Y, turn.Z, turn.W)) * Matrix.CreateTranslation(home.X, home.Y, home.Z);
            }

            float sunk = FindDrawnSink(clock, handle, device, machine, world);
            if (sunk > 0)
            {
                // One that has knelt keeps its feet on the ground: its legs fold, and do not sink in.
                _poser.FindBones(model, playing, _bones);
                Matrix upright = Matrix.Invert(world);
                Vector3 up = Vector3.TransformNormal(Vector3.Up * sunk, upright);
                _poser.PlantFeet(model, new System.Numerics.Vector3(up.X, up.Y, up.Z), _bones);
                return world;
            }
        }

        if (tag is VehicleTag flyer)
        {
            // Its legs and its hatch are wherever the state block says.
            VehicleData ship = clock.World.Vehicles.Get(handle);
            _poser.FindVehicleBones(model, flyer, ship.Landing, ship.Hatch, _bones);
            return world;
        }

        _poser.FindBones(model, playing, _bones);
        if (tag is BipedTag holder)
        {
            ReachForWeapon(clock.World, handle, holder, model);
        }

        return world;
    }

    /// <summary>
    /// How far down a machine that has buckled is drawn, in meters. One that follows a clip is drawn as far down as
    /// it is this tick. Any other is drawn part of the way from where it was a tick ago, so it is by that much less
    /// or more.
    /// </summary>
    private static float FindDrawnSink(WorldClock clock, DatumHandle handle, in DeviceData device, DeviceMachineTag machine, Matrix world)
    {
        float sunk = DeviceSystem.FindSink(device, machine);
        return sunk <= 0 || DeviceSystem.FollowsClip(machine)
            ? sunk
            : Math.Max(sunk + clock.World.Objects.Get(handle).Position.Y - world.Translation.Y, 0);
    }

    /// <summary>Has a biped's limbs reach the weapon in its hands, where its clips for that kind of weapon say they do. Its bones have just been worked out.</summary>
    private void ReachForWeapon(World world, DatumHandle handle, BipedTag biped, ModelTag body)
    {
        // Someone who has put their weapon away to drive or to work a vehicle's weapon is not reaching for it.
        BipedData carrier = world.Bipeds.Get(handle);
        if (carrier.IsSeated && world.Bipeds.FindWeaponInUse(carrier) != carrier.Weapon)
        {
            return;
        }

        if (biped.AnimationGraph.Tag is not AnimationGraphTag graph || !world.Objects.Exists(carrier.Weapon)
            || world.Objects.GetDefinition(carrier.Weapon) is not WeaponTag weapon
            || graph.FindIkPoints(AnimationGraphTag.Standing, weapon.Label) is not { Count: > 0 } points
            || weapon.Model is not { Slot.State: TagState.Loaded, Tag: ModelTag held } || held.FindDataProblem() is not null)
        {
            return;
        }

        (string hand, string grip) = graph.FindMarkers(AnimationGraphTag.Standing, weapon.Label);
        if (_poser.FindHeld(body, hand, held, grip) is System.Numerics.Matrix4x4 place)
        {
            _poser.ReachFor(body, points, held, place, _bones);
        }
    }

    /// <summary>Draws a model with its bones where they have been worked out to be. Every model is drawn through here.</summary>
    private void DrawPosed(ModelTag model, Mesh mesh, ReadOnlySpan<System.Numerics.Matrix4x4> bones, Matrix world)
    {
        if (mesh.IsSkinned)
        {
            for (int i = 0; i < model.Nodes.Count; i++)
            {
                _boneMatrices[i] = bones[i];
            }

            _skinned.World = world;
            _skinned.SetBoneTransforms(_boneMatrices);
        }
        else
        {
            _effect.World = world;
        }

        DrawParts(model, mesh);
    }

    /// <summary>Reads what a biped is playing from the state block, as times in seconds.</summary>
    private static Playing FindPlaying(WorldClock clock, DatumHandle handle, BipedTag biped)
    {
        if (biped.AnimationGraph.Tag is not AnimationGraphTag graph)
        {
            return default;
        }

        // What is on screen is part of the way from the tick before last to the last one.
        World world = clock.World;
        BipedData data = world.Bipeds.Get(handle);
        float now = world.Tick - 1 + clock.Blend;
        if (data.IsDead)
        {
            // A body plays the clip it died with once, and stays as that leaves it. Nothing is laid over it.
            return new Playing(
                graph, data.Animation - 1, (now - data.AnimationStart) / EngineInfo.TicksPerSecond,
                data.LastAnimation - 1, (now - data.LastAnimationStart) / EngineInfo.TicksPerSecond, Holds: true);
        }

        string label = world.Objects.Exists(data.Weapon) ? ((WeaponTag)world.Objects.GetDefinition(data.Weapon)).Label : "unarmed";
        var playing = new Playing(
            graph, data.Animation - 1, (now - data.AnimationStart) / EngineInfo.TicksPerSecond,
            data.LastAnimation - 1, (now - data.LastAnimationStart) / EngineInfo.TicksPerSecond,
            data.Overlay - 1, (now - data.OverlayStart) / EngineInfo.TicksPerSecond,
            graph.FindExactly(AnimationGraphTag.Standing, label, AnimationAction.AimStill), data.Pitch);
        bool loops = (data.CustomFlags & CustomAnimationFlags.Loops) != 0;
        return data.CustomGraph <= world.Level.ScriptGraphs.Length && FindCustomShare(data, now) is > 0 and float share
            ? playing with
            {
                CustomGraph = world.Level.ScriptGraphs[data.CustomGraph - 1],
                Custom = data.Custom - 1,
                CustomSeconds = ((loops ? now : Math.Min(now, data.CustomEnd)) - data.CustomStart) / EngineInfo.TicksPerSecond,
                CustomShare = share,
                CustomLoops = loops,
            }
            : playing;
    }

    /// <summary>
    /// How much of a biped's pose comes from the clip a script started on it, from 0
    /// to 1. It eases in if the script asked for that, and always eases out, holding
    /// its last frame while it does.
    /// </summary>
    /// <param name="now">The tick, which may be part way between two.</param>
    internal static float FindCustomShare(in BipedData data, float now)
    {
        if (data.Custom <= 0 || data.CustomGraph <= 0 || now < data.CustomStart)
        {
            return 0;
        }

        const float Ticks = Poser.BlendSeconds * EngineInfo.TicksPerSecond;
        bool loops = (data.CustomFlags & CustomAnimationFlags.Loops) != 0;
        float coming = (data.CustomFlags & CustomAnimationFlags.EasesIn) != 0 ? Math.Clamp((now - data.CustomStart) / Ticks, 0, 1) : 1;
        float going = loops ? 1 : Math.Clamp(1 - (now - data.CustomEnd) / Ticks, 0, 1);
        float share = Math.Min(coming, going);
        return share * share * (3 - 2 * share);
    }

    /// <summary>
    /// Where to draw a weapon so that it sits on whoever carries it, as in Halo. In hand,
    /// its grip marker goes on the owner's hand marker. Stowed, its stow marker goes on
    /// the marker of the owner's that the weapon names. Null if it is not carried that
    /// way, and it is then drawn where the simulation has it.
    /// </summary>
    private Matrix? FindCarried(WorldClock clock, DatumHandle weapon, WeaponTag tag)
    {
        World world = clock.World;
        DatumHandle owner = world.State.Weapons.Get(world.Objects.Get(weapon).Details).Owner;
        if (!world.Objects.Exists(owner) || world.Objects.GetDefinition(owner) is not BipedTag biped
            || biped.Model.Tag is not ModelTag { HasSkeleton: true } body || biped.Model.Slot!.State != TagState.Loaded)
        {
            return null;
        }

        string hand;
        string grip;
        // Someone whose hands are on a vehicle's wheel or its weapon has put their own away.
        BipedData carrier = world.Bipeds.Get(owner);
        bool isPutAway = carrier.Weapon == weapon && carrier.IsSeated && world.Bipeds.FindWeaponInUse(carrier) != weapon;
        if (carrier.Weapon == weapon && !isPutAway)
        {
            // The character's clips for this kind of weapon say which two markers meet.
            (hand, grip) = biped.AnimationGraph.Tag?.FindMarkers(AnimationGraphTag.Standing, tag.Label)
                ?? (ModelTag.HandMarker, ModelTag.GripMarker);
        }
        else if ((isPutAway || carrier.SpareWeapon == weapon) && tag.StowMarker.Length > 0)
        {
            (hand, grip) = (tag.StowMarker, ModelTag.StowMarker);
        }
        else
        {
            return null;
        }

        if (body.FindMarker(hand) < 0 || GetModelMesh(body).IsEmpty)
        {
            return null;
        }

        // The owner's bones have to be worked out here, because it may not have been drawn yet.
        ModelTag? held = tag.Model.Tag is ModelTag model && tag.Model.Slot!.State == TagState.Loaded && !GetModelMesh(model).IsEmpty ? model : null;
        _poser.FindBones(body, FindPlaying(clock, owner, biped), _bones);
        if (_poser.FindHeld(body, hand, held, grip) is not System.Numerics.Matrix4x4 place)
        {
            return null;
        }

        (System.Numerics.Vector3 position, System.Numerics.Quaternion rotation) = clock.GetTransform(owner);
        return (Matrix)place * Matrix.CreateTranslation(0, -biped.Height / 2, 0)
            * Matrix.CreateFromQuaternion(rotation) * Matrix.CreateTranslation(position);
    }

    // True while the level's own walls are being drawn, whose breakable pieces are drawn apart.
    private bool _isDrawingLevel;

    // The corners of each breakable piece of the level last drawn, ready to draw.
    private StructureGrid? _panesOf;
    private VertexPositionNormalTexture[][] _panes = [];

    /// <summary>
    /// Draws the pieces of the level that can break and have not, in their material's
    /// color and as solid as it says, over what is behind them. A piece that has
    /// broken is not drawn at all. They are drawn from the level's collision and not
    /// its model, since that is what knows which piece is which.
    /// </summary>
    private void DrawBreakables(World world, StructureGrid grid, ModelTag model)
    {
        if (grid.Surfaces.IsEmpty)
        {
            return;
        }

        if (_panesOf != grid)
        {
            _panes = new VertexPositionNormalTexture[grid.Surfaces.Length][];
            for (int i = 0; i < _panes.Length; i++)
            {
                var corners = new VertexPositionNormalTexture[grid.Surfaces[i].Triangles.Length * 3];
                for (int t = 0; t < grid.Surfaces[i].Triangles.Length; t++)
                {
                    (System.Numerics.Vector3 a, System.Numerics.Vector3 b, System.Numerics.Vector3 c) = grid.GetCorners(grid.Surfaces[i].Triangles[t]);
                    var normal = (Vector3)System.Numerics.Vector3.Normalize(System.Numerics.Vector3.Cross(b - a, c - a));
                    corners[t * 3] = new VertexPositionNormalTexture(a, normal, Vector2.Zero);
                    corners[t * 3 + 1] = new VertexPositionNormalTexture(b, normal, Vector2.Zero);
                    corners[t * 3 + 2] = new VertexPositionNormalTexture(c, normal, Vector2.Zero);
                }

                _panes[i] = corners;
            }

            _panesOf = grid;
        }

        // Both sides, blended over what is there, and hiding nothing that is drawn afterwards.
        RasterizerState before = _device.RasterizerState;
        _device.RasterizerState = RasterizerState.CullNone;
        _device.BlendState = BlendState.NonPremultiplied;
        _device.DepthStencilState = DepthStencilState.DepthRead;
        _effect.World = Matrix.Identity;
        _effect.Texture = null;
        for (int i = 0; i < _panes.Length; i++)
        {
            int material = grid.Surfaces[i].Material;
            if (world.Breakables.IsBroken(i) || _panes[i].Length == 0 || (uint)material >= (uint)model.Materials.Count)
            {
                continue;
            }

            TagColor color = model.Materials[material].Color;
            _effect.DiffuseColor = new Vector3(color.Red, color.Green, color.Blue);
            _effect.Alpha = Math.Clamp(model.Materials[material].Opacity, 0, 1);
            _effect.Apply();
            _device.DrawUserPrimitives(PrimitiveType.TriangleList, _panes[i], 0, _panes[i].Length / 3);
            if (_viewLightCount > 0)
            {
                // A light near it shows on it from either side, as faintly as the pane is see-through.
                System.Numerics.Vector3 low = _panes[i][0].Position.ToNumerics();
                System.Numerics.Vector3 high = low;
                foreach (VertexPositionNormalTexture corner in _panes[i])
                {
                    (low, high) = (System.Numerics.Vector3.Min(low, corner.Position.ToNumerics()), System.Numerics.Vector3.Max(high, corner.Position.ToNumerics()));
                }

                _lightsAllowed = true;
                SelectLights((low + high) / 2, System.Numerics.Vector3.Distance(low, high) / 2, DatumHandle.None);
                DrawLightPass(_panes[i], _effect.DiffuseColor * _effect.Alpha);
                (_lightsAllowed, _drawLights) = (false, 0);
                _device.BlendState = BlendState.NonPremultiplied;
            }
        }

        _effect.Alpha = 1;
        _device.RasterizerState = before;
        _device.BlendState = BlendState.Opaque;
        _device.DepthStencilState = DepthStencilState.Default;
    }

    /// <summary>
    /// Draws a level's walls and floors with their baked light: each surface's own image times the image of
    /// the light. Nothing else lights them, so they look the same from every side.
    /// </summary>
    private void DrawLit(ModelTag model, LightmapTag light)
    {
        Mesh mesh = GetMesh(light, () => MakeLit(model, light));
        if (mesh.IsEmpty)
        {
            return;
        }

        if (!_lightmaps.TryGetValue(light, out LitImages? images))
        {
            // Not made smaller for far away, as other images are: its patches would run into each other.
            var pages = new Texture2D[light.Pages];
            for (int page = 0; page < pages.Length; page++)
            {
                pages[page] = new Texture2D(_device, light.Width, light.Height, mipmap: false, SurfaceFormat.Color);
                pages[page].SetData(light.GetPixels(page).ToArray());
            }

            LitRange[] ranges = FindLitOrder(model, light, out _, out LevelChunk[][] pieces);
            images = new LitImages(pages, ranges, pieces);
            _lightmaps.Add(light, images);
        }

        _lit.World = Matrix.Identity;
        _lit.Alpha = 1;
        _device.SamplerStates[1] = SamplerState.LinearClamp;
        for (int number = 0; number < images.Ranges.Length; number++)
        {
            LitRange range = images.Ranges[number];
            ModelPart part = model.Parts[range.Part];
            ModelMaterial? material = part.Material >= 0 && part.Material < model.Materials.Count ? model.Materials[part.Material] : null;
            if (material is { Breakable: true })
            {
                continue;
            }

            _lit.LightTexture = images.Pages[range.Page];

            Color color = material is null ? Color.White : new Color(material.Color.Red, material.Color.Green, material.Color.Blue);
            BitmapTag? bitmap = material?.Bitmap.Tag;
            if (bitmap is not null && (material!.Bitmap.Slot!.State != TagState.Loaded || bitmap.FindDataProblem() is not null))
            {
                (color, bitmap) = (MissingColor, null);
            }

            bool hasImage = bitmap is { Width: > 0, Height: > 0 };
            _device.SamplerStates[0] = bitmap?.Filter == BitmapFilter.Pixelated ? SamplerState.PointWrap : SamplerState.AnisotropicWrap;
            _lit.DiffuseColor = color.ToVector3();
            _lit.Texture = hasImage ? GetTexture(bitmap!) : _white;

            // Creating a texture can quietly replace the one in either slot, so both are set afresh. See SetUp.
            (_device.Textures[0], _device.Textures[1]) = (null, null);
            _device.SetVertexBuffer(mesh.Vertices);
            _device.Indices = mesh.Indices;
            _lit.Apply();
            if (!CullsOutOfView)
            {
                _device.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, range.FirstTriangle * 3, range.TriangleCount);
                LevelTrianglesDrawn += range.TriangleCount;
                continue;
            }

            // Only the pieces of the level that are in view.
            int at = 0;
            while (FindNextInView(images.Chunks[number], ref at, out int first, out int count))
            {
                _device.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, first * 3, count);
            }
        }

        // What glows is added over the top, as on any model.
        Mesh plain = GetModelMesh(model);
        _effect.World = Matrix.Identity;
        foreach (ModelPart part in model.Parts)
        {
            if (part.Material >= 0 && part.Material < model.Materials.Count && model.Materials[part.Material] is { Glows: true, Breakable: false } glowing)
            {
                BitmapTag? glowImage = glowing.Emission.Tag;
                if (glowImage is null || (glowing.Emission.Slot!.State == TagState.Loaded && glowImage.FindDataProblem() is null))
                {
                    var glow = new Color(glowing.EmissionColor.Red, glowing.EmissionColor.Green, glowing.EmissionColor.Blue);
                    DrawTriangles(plain, part.FirstTriangle, part.TriangleCount, Color.Black, glowImage, glow);
                }
            }
        }
    }

    private Mesh MakeLit(ModelTag model, LightmapTag light)
    {
        ReadOnlySpan<ModelVertex> from = model.Vertices;
        ReadOnlySpan<LightmapVertex> corners = light.Vertices;
        var vertices = new LitVertex[corners.Length];
        for (int i = 0; i < vertices.Length; i++)
        {
            ModelVertex vertex = from[corners[i].Vertex];
            vertices[i] = new LitVertex(vertex.Position, vertex.TextureCoordinate, corners[i].Coordinate);
        }

        FindLitOrder(model, light, out int[] indices, out _);
        return new Mesh(_device, vertices, indices);
    }

    /// <summary>
    /// Puts a lit level's triangles in the order they are drawn in: a part at a time, and within a part, those
    /// on one image of the light and then those on the next, since only one such image can be used at a time.
    /// </summary>
    /// <param name="indices">Three corners for each triangle, in that order.</param>
    /// <param name="chunks">For each range, the pieces its triangles were sorted into, by where they are.</param>
    private static LitRange[] FindLitOrder(ModelTag model, LightmapTag light, out int[] indices, out LevelChunk[][] chunks)
    {
        ReadOnlySpan<LightmapVertex> corners = light.Vertices;
        ReadOnlySpan<int> from = light.Indices;
        ReadOnlySpan<ModelVertex> vertices = model.Vertices;
        var positions = new System.Numerics.Vector3[corners.Length];
        for (int i = 0; i < positions.Length; i++)
        {
            positions[i] = vertices[corners[i].Vertex].Position;
        }

        indices = new int[from.Length];
        var ranges = new List<LitRange>();
        var pieces = new List<LevelChunk[]>();
        var found = new List<LevelChunk>();
        int next = 0;
        for (int part = 0; part < model.Parts.Count; part++)
        {
            (int first, int count) = (model.Parts[part].FirstTriangle, model.Parts[part].TriangleCount);
            for (int page = 0; page < light.Pages; page++)
            {
                int start = next;
                for (int triangle = first; triangle < first + count; triangle++)
                {
                    if (corners[from[triangle * 3]].Page == page)
                    {
                        from.Slice(triangle * 3, 3).CopyTo(indices.AsSpan(next * 3));
                        next++;
                    }
                }

                if (next > start)
                {
                    ranges.Add(new LitRange(part, page, start, next - start));
                    found.Clear();
                    LevelChunks.Split(positions, indices, start, next - start, found);
                    pieces.Add([.. found]);
                }
            }
        }

        chunks = [.. pieces];
        return [.. ranges];
    }

    /// <summary>
    /// Steps through the pieces of a level that are in view, giving each unbroken run of them as one lot of
    /// triangles to draw. Pieces are in the order their triangles are in, so a run of pieces is a run of triangles.
    /// </summary>
    /// <param name="at">Where to carry on from. Start it at 0.</param>
    /// <returns>False when there are no more.</returns>
    private bool FindNextInView(ReadOnlySpan<LevelChunk> pieces, ref int at, out int first, out int count)
    {
        (first, count) = (0, 0);
        while (at < pieces.Length && !IsInView(pieces[at]))
        {
            at++;
        }

        if (at == pieces.Length)
        {
            return false;
        }

        first = pieces[at].FirstTriangle;
        while (at < pieces.Length && IsInView(pieces[at]))
        {
            count += pieces[at].TriangleCount;
            at++;
        }

        LevelTrianglesDrawn += count;
        return true;
    }

    private bool IsInView(in LevelChunk piece) => _frustum.Intersects(new BoundingBox(piece.Low, piece.High));

    /// <summary>
    /// True if something might be in the picture: a ball round it reaches into what the camera sees. It can say yes
    /// for something just out of view. It never says no for something in it.
    /// </summary>
    /// <param name="drawnAt">Where its model's origin is drawn, which for a weapon in someone's hands is not where the object is.</param>
    private bool IsInView(Tag tag, IAppearance look, System.Numerics.Vector3 position, System.Numerics.Quaternion rotation, Vector3 drawnAt)
    {
        FindReach(tag, look, position, rotation, out System.Numerics.Vector3 center, out float radius);
        center += drawnAt.ToNumerics() - position;
        return _frustum.Intersects(new BoundingSphere(center, radius + ViewMargin));
    }

    /// <summary>Counts as used the mesh and images of something that was left out, so that they are not thrown away and made again each time it comes back into view.</summary>
    private void KeepLoaded(Tag tag, IAppearance look)
    {
        _used.Add(tag);
        if (look.Model is { Slot.State: TagState.Loaded, Tag: ModelTag model })
        {
            _used.Add(model.Geometry.Bytes.IsEmpty ? model : model.Geometry);
            foreach (ModelMaterial material in model.Materials)
            {
                if (material.Bitmap.Tag is BitmapTag image)
                {
                    _used.Add(image);
                }

                if (material.Emission.Tag is BitmapTag glow)
                {
                    _used.Add(glow);
                }
            }
        }
    }

    private void DrawParts(ModelTag model, Mesh mesh)
    {
        if (_isDrawingOutlines)
        {
            // For a shadow only the shape matters, so it is drawn in one go.
            DrawCast(mesh, 0, mesh.TriangleCount);
            return;
        }

        // Every part as it is lit. Then the shadows that fall on it, over the whole of it at once. Then what glows,
        // which no shadow dims, and the light of lights that move, a part at a time. The level takes its own shadows
        // and lights, a piece at a time, and someone camouflaged, who is seen through, has neither.
        bool takesMore = !_isDrawingLevel && _effect.Alpha >= 1;
        for (int stage = 0; stage < 2; stage++)
        {
            for (int number = 0; number < model.Parts.Count; number++)
            {
                ModelPart part = model.Parts[number];
                Color color = Color.White;
                BitmapTag? bitmap = null;
                if (_isDrawingLevel && part.Material >= 0 && part.Material < model.Materials.Count && model.Materials[part.Material].Breakable)
                {
                    continue;
                }

                if (part.Material >= 0 && part.Material < model.Materials.Count)
                {
                    ModelMaterial material = model.Materials[part.Material];
                    color = new Color(material.Color.Red * _shade, material.Color.Green * _shade, material.Color.Blue * _shade);
                    bitmap = material.Bitmap.Tag;
                    if (bitmap is not null && (material.Bitmap.Slot!.State != TagState.Loaded || bitmap.FindDataProblem() is not null))
                    {
                        color = MissingColor;
                        bitmap = null;
                    }
                }

                if (stage == 0)
                {
                    if (_isDrawingLevel && CullsOutOfView && mesh.Chunks is { } pieces && number < pieces.Length)
                    {
                        // Only the pieces of the level that are in view.
                        int at = 0;
                        while (FindNextInView(pieces[number], ref at, out int first, out int count))
                        {
                            DrawTriangles(mesh, first, count, color, bitmap, glow: null);
                        }
                    }
                    else
                    {
                        DrawTriangles(mesh, part.FirstTriangle, part.TriangleCount, color, bitmap, glow: null);
                        LevelTrianglesDrawn += _isDrawingLevel ? part.TriangleCount : 0;
                    }

                    continue;
                }

                if (part.Material >= 0 && part.Material < model.Materials.Count && model.Materials[part.Material] is { Glows: true } glowing)
                {
                    // What glows is drawn again over the top, added to what is there, with no light on it. As Halo's model
                    // shaders light themselves by a map, so that lamps and screens show whatever the light is doing.
                    BitmapTag? image = glowing.Emission.Tag;
                    if (image is null || (glowing.Emission.Slot!.State == TagState.Loaded && image.FindDataProblem() is null))
                    {
                        var glow = new Color(glowing.EmissionColor.Red, glowing.EmissionColor.Green, glowing.EmissionColor.Blue);
                        DrawTriangles(mesh, part.FirstTriangle, part.TriangleCount, Color.Black, image, glow);
                    }
                }

                if (takesMore)
                {
                    DrawLightPass(mesh, part.FirstTriangle, part.TriangleCount, color, bitmap);
                }
            }

            if (stage == 0 && takesMore)
            {
                DrawShadowPass(mesh, 0, mesh.TriangleCount);
            }
        }
    }

    /// <param name="glow">Not null to add this color to what is already drawn, tinted by the image if there is one, and unlit.</param>
    private void DrawTriangles(Mesh mesh, int first, int count, Color color, BitmapTag? bitmap, Color? glow)
    {
        if (count == 0 || (_isDrawingOutlines && glow is not null))
        {
            // What is drawn for a shadow is the shape alone.
            return;
        }

        if (_isDrawingOutlines)
        {
            DrawCast(mesh, first, count);
            return;
        }

        if (glow is Color added)
        {
            // Black where the light would be, so that only the glow is left, and the same surface again so nothing new is covered.
            _device.BlendState = BlendState.Additive;
            _device.DepthStencilState = DepthStencilState.DepthRead;
            (_effect.EmissiveColor, _skinned.EmissiveColor) = (added.ToVector3(), added.ToVector3());

            // A glow is added to what is there, so in fog it fades to nothing and not to the fog's color.
            (_effect.FadeTo, _skinned.FadeTo) = (Vector3.Zero, Vector3.Zero);
        }

        bool hasImage = bitmap is { Width: > 0, Height: > 0 };
        _device.SamplerStates[0] = bitmap?.Filter == BitmapFilter.Pixelated
            ? SamplerState.PointWrap
            : SamplerState.AnisotropicWrap;
        _device.SetVertexBuffer(mesh.Vertices);
        _device.Indices = mesh.Indices;
        if (mesh.IsSkinned)
        {
            _skinned.DiffuseColor = color.ToVector3();
            _skinned.Texture = hasImage ? GetTexture(bitmap!) : null;
            _skinned.Apply();
        }
        else
        {
            _effect.DiffuseColor = color.ToVector3();
            _effect.Texture = hasImage ? GetTexture(bitmap!) : null;
            _effect.Apply();
        }

        _device.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, first * 3, count);
        if (glow is not null)
        {
            _device.BlendState = BlendState.Opaque;
            _device.DepthStencilState = DepthStencilState.Default;
            (_effect.EmissiveColor, _skinned.EmissiveColor) = (Vector3.Zero, Vector3.Zero);
            (_effect.FadeTo, _skinned.FadeTo) = (null, null);
        }
    }

    private Mesh MakeModel(ModelTag model)
    {
        if (model.FindDataProblem() is not null)
        {
            return new Mesh(_device, Array.Empty<ModelVertex>(), []);
        }

        if (model.HasSkeleton)
        {
            return new Mesh(_device, model.Vertices, model.Skin, model.Indices.ToArray());
        }

        // Each part's triangles are put in order of where they are, so that a level can leave out the pieces
        // nobody is looking at. A part is still the same triangles, whatever order they are in.
        ModelVertex[] vertices = model.Vertices.ToArray();
        int[] indices = model.Indices.ToArray();
        var positions = new System.Numerics.Vector3[vertices.Length];
        for (int i = 0; i < positions.Length; i++)
        {
            positions[i] = vertices[i].Position;
        }

        var chunks = new LevelChunk[model.Parts.Count][];
        var found = new List<LevelChunk>();
        for (int part = 0; part < chunks.Length; part++)
        {
            found.Clear();
            LevelChunks.Split(positions, indices, model.Parts[part].FirstTriangle, model.Parts[part].TriangleCount, found);
            chunks[part] = [.. found];
        }

        return new Mesh(_device, vertices, indices) { Chunks = chunks };
    }

    /// <summary>
    /// A model's mesh is kept by its geometry and not by its tag. An editor makes a new
    /// tag for every change, such as to a marker, and they all share the one geometry.
    /// </summary>
    private Mesh GetModelMesh(ModelTag model) => GetMesh(model.Geometry.Bytes.IsEmpty ? model : model.Geometry, () => MakeModel(model));

    /// <summary>Tags and their data never change, so either can identify what was made from it.</summary>
    private Mesh GetMesh(object from, Func<Mesh> make)
    {
        _used.Add(from);
        if (!_meshes.TryGetValue(from, out Mesh? mesh))
        {
            mesh = make();
            _meshes.Add(from, mesh);
        }

        return mesh;
    }

    private Texture2D GetTexture(BitmapTag bitmap)
    {
        _used.Add(bitmap);
        if (_textures.TryGetValue(bitmap, out Texture2D? texture))
        {
            return texture;
        }

        texture = new Texture2D(_device, bitmap.Width, bitmap.Height, mipmap: true, SurfaceFormat.Color);
        byte[] pixels = bitmap.Pixels.Bytes.ToArray();
        (int width, int height) = (bitmap.Width, bitmap.Height);
        for (int level = 0; level < texture.LevelCount; level++)
        {
            texture.SetData(level, null, pixels, 0, pixels.Length);
            pixels = Halve(pixels, ref width, ref height);
        }

        _textures.Add(bitmap, texture);
        return texture;
    }

    /// <summary>Makes a half-size copy of an image, used to draw it smoothly from far away.</summary>
    private static byte[] Halve(byte[] pixels, ref int width, ref int height)
    {
        int newWidth = Math.Max(width / 2, 1);
        int newHeight = Math.Max(height / 2, 1);
        var result = new byte[newWidth * newHeight * 4];
        for (int y = 0; y < newHeight; y++)
        {
            int y1 = Math.Min(y * 2 + 1, height - 1);
            for (int x = 0; x < newWidth; x++)
            {
                int x1 = Math.Min(x * 2 + 1, width - 1);
                for (int part = 0; part < 4; part++)
                {
                    int sum = pixels[(y * 2 * width + x * 2) * 4 + part] + pixels[(y * 2 * width + x1) * 4 + part]
                        + pixels[(y1 * width + x * 2) * 4 + part] + pixels[(y1 * width + x1) * 4 + part];
                    result[(y * newWidth + x) * 4 + part] = (byte)((sum + 2) / 4);
                }
            }
        }

        (width, height) = (newWidth, newHeight);
        return result;
    }

    /// <summary>Frees graphics memory for tags that were edited, reloaded or removed from the level.</summary>
    private void ReleaseUnused()
    {
        foreach (object from in _meshes.Keys.Where(from => !_used.Contains(from)).ToList())
        {
            _meshes.Remove(from, out Mesh? mesh);
            mesh!.Dispose();
        }

        foreach (object from in _reaches.Keys.Where(from => !_meshes.ContainsKey(from)).ToList())
        {
            _reaches.Remove(from);
        }

        foreach (BitmapTag tag in _textures.Keys.Where(tag => !_used.Contains(tag)).ToList())
        {
            _textures.Remove(tag, out Texture2D? texture);
            texture!.Dispose();
        }

        foreach (BitmapTag tag in _decalTextures.Keys.Where(tag => !_used.Contains(tag)).ToList())
        {
            _decalTextures.Remove(tag, out Texture2D? texture);
            texture!.Dispose();
        }

        foreach (LightmapTag tag in _lightmaps.Keys.Where(tag => !_used.Contains(tag)).ToList())
        {
            _lightmaps.Remove(tag, out LitImages? images);
            foreach (Texture2D page in images!.Pages)
            {
                page.Dispose();
            }
        }

        // What is used is counted from here to the next time, so that getting shadows ready counts too.
        _used.Clear();
    }

    /// <summary>A level's baked light as the graphics card holds it, and which triangles are drawn with which image of it.</summary>
    private sealed record LitImages(Texture2D[] Pages, LitRange[] Ranges, LevelChunk[][] Chunks);

    /// <summary>Triangles of one part of a lit level that share an image of the light. They are counted in the order of <see cref="FindLitOrder"/>.</summary>
    private readonly record struct LitRange(int Part, int Page, int FirstTriangle, int TriangleCount);

    private sealed class Mesh : IDisposable
    {
        /// <summary>For a model with no bones: the pieces each of its parts was sorted into, by where they are. See <see cref="LevelChunks"/>.</summary>
        public LevelChunk[][]? Chunks { get; init; }

        public Mesh(GraphicsDevice device, ModelVertex[] vertices, int[] indices)
        {
            TriangleCount = indices.Length / 3;
            if (IsEmpty)
            {
                return;
            }

            Vertices = new VertexBuffer(device, VertexLayout, vertices.Length, BufferUsage.WriteOnly);
            Vertices.SetData(vertices);
            Indices = new IndexBuffer(device, IndexElementSize.ThirtyTwoBits, indices.Length, BufferUsage.WriteOnly);
            Indices.SetData(indices);
        }

        /// <summary>A level with baked light.</summary>
        public Mesh(GraphicsDevice device, LitVertex[] vertices, int[] indices)
        {
            TriangleCount = indices.Length / 3;
            if (IsEmpty || vertices.Length == 0)
            {
                TriangleCount = 0;
                return;
            }

            Vertices = new VertexBuffer(device, LitLayout, vertices.Length, BufferUsage.WriteOnly);
            Vertices.SetData(vertices);
            Indices = new IndexBuffer(device, IndexElementSize.ThirtyTwoBits, indices.Length, BufferUsage.WriteOnly);
            Indices.SetData(indices);
        }

        /// <summary>A mesh whose vertices are moved by bones.</summary>
        public Mesh(GraphicsDevice device, ReadOnlySpan<ModelVertex> vertices, ReadOnlySpan<ModelSkin> skin, int[] indices)
        {
            TriangleCount = indices.Length / 3;
            if (IsEmpty)
            {
                return;
            }

            var joined = new SkinnedVertex[vertices.Length];
            for (int i = 0; i < joined.Length; i++)
            {
                ModelSkin moved = skin[i];
                joined[i] = new SkinnedVertex(
                    vertices[i], moved.Bone0, moved.Bone1, moved.Bone2, moved.Bone3,
                    new Vector4(moved.Weight0, moved.Weight1, moved.Weight2, moved.Weight3) / 255);
            }

            IsSkinned = true;
            Vertices = new VertexBuffer(device, SkinnedLayout, joined.Length, BufferUsage.WriteOnly);
            Vertices.SetData(joined);
            Indices = new IndexBuffer(device, IndexElementSize.ThirtyTwoBits, indices.Length, BufferUsage.WriteOnly);
            Indices.SetData(indices);
        }

        public bool IsSkinned { get; }

        public int TriangleCount { get; }

        public bool IsEmpty => TriangleCount == 0;

        public VertexBuffer? Vertices { get; }

        public IndexBuffer? Indices { get; }

        public void Dispose()
        {
            Vertices?.Dispose();
            Indices?.Dispose();
        }
    }

    /// <summary>One corner of a level with baked light, as it is sent to the graphics card.</summary>
    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private readonly record struct LitVertex(
        System.Numerics.Vector3 Position, System.Numerics.Vector2 TextureCoordinate, System.Numerics.Vector2 LightCoordinate)
    {
        public const int SizeInBytes = 28;
    }

    /// <summary>One corner of a model with bones, as it is sent to the graphics card.</summary>
    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private readonly record struct SkinnedVertex(ModelVertex Vertex, byte Bone0, byte Bone1, byte Bone2, byte Bone3, Vector4 Weights)
    {
        public const int SizeInBytes = ModelVertex.SizeInBytes + 4 + 16;
    }
}
