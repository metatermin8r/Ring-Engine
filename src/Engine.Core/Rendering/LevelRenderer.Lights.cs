using Engine.Core.Objects;
using Engine.Core.Simulation;
using Engine.Core.Tags;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Engine.Core.Rendering;

/// <summary>
/// Draws the light of lights that move or come and go: flashlights, lamps, the flash
/// of a shot. Each frame the lights in view are gathered from the state block and the
/// tags. Then whatever one reaches is drawn a second time with a shader of our own,
/// which adds that light to what MonoGame's effects drew. Nothing here is anything the
/// game knows about, and with no lights about the picture is as it always was.
/// </summary>
public sealed partial class LevelRenderer
{
    /// <summary>The most lights kept for one picture: those nearest the camera. Halo 3 has a limit of the same kind.</summary>
    internal const int MaxViewLights = 24;

    /// <summary>The most lights that fall on one thing in one pass. The shader has room for this many.</summary>
    private const int LightsPerDraw = 4;

    /// <summary>A light whose reach ends further from the camera than this is not gathered.</summary>
    private const float FarthestLight = 150;

    /// <summary>How far from the eyes the player's own arms and weapon reach, for picking the lights that fall on them.</summary>
    private const float ArmsReach = 1.5f;

    /// <summary>Added to what is there, a hair nearer than the surface it was drawn on first, so that the two do not flicker.</summary>
    private static readonly BlendState LightBlend = new()
    {
        ColorSourceBlend = Blend.One,
        ColorDestinationBlend = Blend.One,
        AlphaSourceBlend = Blend.Zero,
        AlphaDestinationBlend = Blend.One,
    };

    /// <summary>One light as it is drawn with.</summary>
    internal struct ViewLight
    {
        public System.Numerics.Vector3 Position;
        public float Radius;

        /// <summary>Its color times how strong it is now.</summary>
        public System.Numerics.Vector3 Color;

        /// <summary>The way a spot points.</summary>
        public System.Numerics.Vector3 Aim;
        public float CosCutoff;
        public float CosFalloff;

        /// <summary>Lines to a spot's right and upward, square to the way it points. The pattern in its beam is laid by them.</summary>
        public System.Numerics.Vector3 Side;
        public System.Numerics.Vector3 Rise;

        /// <summary>The pattern in its beam and how wide the beam is, as the tangent of its angle. None for most.</summary>
        public BitmapTag? Gel;
        public float Spread;

        /// <summary>The glare round it, and how much of its light is left for one that fades.</summary>
        public LensFlareTag? Flare;
        public float Strength;

        /// <summary>The object it does not light, or none.</summary>
        public DatumHandle Skips;

        /// <summary>Which square of the image of depths is its own, if what is in its way stops it. Otherwise -1.</summary>
        public int Shadow;

        /// <summary>How far from the camera its reach begins. Less is kept before more.</summary>
        public float Rank;
    }

    /// <summary>A light that what is in its way stops, this frame.</summary>
    internal struct ShadowLight
    {
        /// <summary>The object it is on, and which of that object's lights it is.</summary>
        public DatumHandle Owner;
        public int Index;
        public System.Numerics.Vector3 Position;
        public float Radius;

        /// <summary>The way it points, and lines to its right and upward, square to that.</summary>
        public System.Numerics.Vector3 Aim;
        public System.Numerics.Vector3 Side;
        public System.Numerics.Vector3 Rise;

        /// <summary>How wide its beam is, as the tangent of the angle where its light ends.</summary>
        public float Spread;

        /// <summary>The object that does not stop it, as it does not light it, or none.</summary>
        public DatumHandle Skips;
        public float Rank;
    }

    /// <summary>The most lights that are stopped by what is in their way in one picture: the nearest the camera. Each has a quarter of an image.</summary>
    internal const int MaxShadowLights = 4;

    /// <summary>Pixels along each side of one light's square.</summary>
    private const int LightDepthSize = 512;

    /// <summary>
    /// How much further along the beam than what is in its way a place must be to get none of the light, as a
    /// share of how far along it is. More for what is further off, since a pixel of the image covers more there.
    /// </summary>
    private const float LightShadowBias = 0.006f;

    private readonly ShadowLight[] _shadowLights = new ShadowLight[MaxShadowLights];
    private int _shadowLightCount;
    private bool _isPreparingLights;
    private RenderTarget2D? _lightDepths;

    /// <summary>False for no light to be stopped by what is in its way. For checking and measuring.</summary>
    public bool DrawsLightShadows { get; set; } = true;

    /// <summary>How many lights were stopped by what is in their way in the last picture.</summary>
    public int ShadowLightsDrawn { get; private set; }

    private readonly ViewLight[] _viewLights = new ViewLight[MaxViewLights];
    private readonly Vector4[] _lightPlace = new Vector4[LightsPerDraw];
    private readonly Vector4[] _lightColor = new Vector4[LightsPerDraw];
    private readonly Vector4[] _lightAim = new Vector4[LightsPerDraw];
    private readonly Vector4[] _lightCone = new Vector4[LightsPerDraw];
    private readonly Vector4[] _lightSide = new Vector4[LightsPerDraw];
    private readonly Vector4[] _lightRise = new Vector4[LightsPerDraw];
    private readonly BitmapTag?[] _lightGel = new BitmapTag?[LightsPerDraw];
    private readonly SamplerState[] _samplersBefore = new SamplerState[LightsPerDraw + 2];
    private readonly Vector4[] _lightShadow = new Vector4[LightsPerDraw];
    private int _viewLightCount;
    private int _drawLights;
    private bool _lightsAllowed;
    private System.Numerics.Vector3 _lightEye;
    private System.Numerics.Vector3 _lightAhead;
    private Effect? _lightEffect;

    /// <summary>How many lights were gathered for the last picture.</summary>
    public int LightsInView => _viewLightCount;

    /// <summary>False to draw no lights, as the engine did before it had any. For checking and measuring.</summary>
    public bool DrawsLights { get; set; } = true;

    /// <summary>
    /// Gathers the lights that could show in this picture: what effects give off, flashlights that
    /// are on, and lights fixed to scenery, vehicles and machines. Each is where the state block
    /// and the tags put it, so a replay lights the same things.
    /// </summary>
    /// <param name="isPreparing">
    /// True to find only the lights that are stopped by what is in their way, before the picture is begun, so
    /// that what each sees can be drawn first. False to find all the lights the picture is drawn with.
    /// </param>
    private void FindLights(WorldClock clock, Matrix view, bool isPreparing = false)
    {
        Matrix camera = Matrix.Invert(view);
        (_lightEye, _lightAhead) = (camera.Translation.ToNumerics(), camera.Forward.ToNumerics());
        _isPreparingLights = isPreparing;
        if (isPreparing)
        {
            _shadowLightCount = 0;
        }
        else
        {
            _viewLightCount = 0;
        }

        if (!DrawsLights || (isPreparing && !DrawsLightShadows))
        {
            return;
        }

        World world = clock.World;
        foreach (DatumHandle handle in world.Objects)
        {
            if (IsHidden(handle))
            {
                // A light hanging in the air would be harder to make sense of than none.
                continue;
            }

            ObjectData data = world.Objects.Get(handle);
            Tag tag = world.Level.Definitions[data.Definition].Tag;
            if (tag is EffectTag { Light: { Slot.State: TagState.Loaded, Tag: LightTag flash } })
            {
                // What an effect gives off is brightest as it appears, and fades.
                float age = (world.Tick - world.Effects.Get(handle).Start + clock.Blend) * EngineInfo.SecondsPerTick;
                AddLight(flash, data.Position, System.Numerics.Vector3.Transform(System.Numerics.Vector3.UnitY, data.Rotation),
                    System.Numerics.Vector3.Transform(System.Numerics.Vector3.UnitZ, data.Rotation), flash.FindStrength(age), DatumHandle.None, handle, 0);
            }
            else if (tag is BipedTag { Flashlight: { Slot.State: TagState.Loaded, Tag: LightTag beam } } biped
                && world.Bipeds.Get(handle) is { IsLightOn: not 0, IsDead: false, IsSeated: false } holder)
            {
                // From its eyes, along the way it looks.
                (System.Numerics.Vector3 position, _) = clock.GetTransform(handle);
                System.Numerics.Vector3 eye = position + new System.Numerics.Vector3(0, BipedSystem.FindEyeOffset(holder, biped), 0);
                System.Numerics.Quaternion looking = BipedSystem.AimRotation(holder);
                AddLight(beam, eye, System.Numerics.Vector3.Transform(-System.Numerics.Vector3.UnitZ, looking),
                    System.Numerics.Vector3.Transform(System.Numerics.Vector3.UnitY, looking), 1,
                    (beam.Flags & LightFlags.DontLightOwnObject) != 0 ? handle : DatumHandle.None, handle, 0);
            }
            else if (FindAttachments(world, handle, tag) is { Count: > 0 } attachments)
            {
                (System.Numerics.Vector3 position, System.Numerics.Quaternion rotation) = clock.GetTransform(handle);
                ModelTag? model = tag is IAppearance { Model: { Slot.State: TagState.Loaded, Tag: ModelTag found } } && found.FindDataProblem() is null ? found : null;
                for (int which = 0; which < attachments.Count; which++)
                {
                    ObjectAttachment attachment = attachments[which];
                    if (attachment.Light is not { Slot.State: TagState.Loaded, Tag: LightTag lamp })
                    {
                        continue;
                    }

                    // At its marker, as the model was made, and pointing the way the marker's top does. Failing that, the object's middle.
                    System.Numerics.Matrix4x4 place = model is not null && model.FindMarker(attachment.Marker) is >= 0 and int marker
                        ? Poser.FindRestMarker(model, marker)
                        : System.Numerics.Matrix4x4.Identity;
                    place *= System.Numerics.Matrix4x4.CreateFromQuaternion(rotation) * System.Numerics.Matrix4x4.CreateTranslation(position);
                    AddLight(lamp, place.Translation, System.Numerics.Vector3.TransformNormal(System.Numerics.Vector3.UnitY, place),
                        System.Numerics.Vector3.TransformNormal(System.Numerics.Vector3.UnitZ, place), 1,
                        (lamp.Flags & LightFlags.DontLightOwnObject) != 0 ? handle : DatumHandle.None, handle, which);
                }
            }
        }
    }

    /// <summary>The lights fixed to an object that are lit now. A machine's are lit only while it has power.</summary>
    private static TagBlock<ObjectAttachment>? FindAttachments(World world, DatumHandle handle, Tag tag) => tag switch
    {
        SceneryTag scenery => scenery.Attachments,
        VehicleTag vehicle => vehicle.Attachments,
        DeviceMachineTag machine when world.Devices.Get(handle).Power > 0 => machine.Attachments,
        _ => null,
    };

    /// <summary>Keeps a light for this picture if any of it could show, in place of the furthest one kept if there is no room.</summary>
    /// <param name="aim">The way a spot points.</param>
    /// <param name="rise">Roughly upward for it, which is the top of the pattern in its beam.</param>
    /// <param name="owner">The object it is on, and <paramref name="index"/> which of that object's lights it is: together they tell it from every other.</param>
    private void AddLight(
        LightTag light, System.Numerics.Vector3 position, System.Numerics.Vector3 aim, System.Numerics.Vector3 rise, float strength, DatumHandle skips,
        DatumHandle owner, int index)
    {
        float rank = System.Numerics.Vector3.Distance(position, _lightEye) - light.Radius;
        if (_isPreparingLights)
        {
            // Only one that is stopped by what is in its way, and bright enough for that to show.
            if (light.CastsShadows && strength > 0.05f && light.Intensity > 0 && rank <= FarthestLight)
            {
                AddShadowLight(light, position, aim, rise, skips, owner, index, rank);
            }

            return;
        }

        if (strength <= 0.003f || light.Intensity <= 0 || rank > FarthestLight || !_frustum.Intersects(new BoundingSphere(position, light.Radius)))
        {
            return;
        }

        int at = _viewLightCount;
        if (at == MaxViewLights)
        {
            for (int i = 0; i < MaxViewLights; i++)
            {
                at = at == MaxViewLights || _viewLights[i].Rank > _viewLights[at].Rank ? i : at;
            }

            if (_viewLights[at].Rank <= rank)
            {
                return;
            }
        }
        else
        {
            _viewLightCount++;
        }

        FindLightLines(ref aim, ref rise, out System.Numerics.Vector3 side);
        (float cutoff, float falloff) = light.FindCone();
        _viewLights[at] = new ViewLight
        {
            Position = position,
            Radius = light.Radius,
            Color = new System.Numerics.Vector3(light.Color.Red, light.Color.Green, light.Color.Blue) * (light.Intensity * strength),
            Aim = aim,
            CosCutoff = cutoff,
            CosFalloff = falloff,
            Side = side,
            Rise = rise,
            Gel = light.FindGel(),
            Spread = MathF.Tan(Math.Min(light.CutoffAngle, LightTag.WidestGel) * (MathF.PI / 180)),
            Flare = light.LensFlare is { Slot.State: TagState.Loaded, Tag: LensFlareTag flare } ? flare : null,
            Strength = strength,
            Skips = skips,
            Shadow = FindShadowSquare(owner, index),
            Rank = rank,
        };
    }

    /// <summary>Makes three lines square to each other of the way a light points and roughly which way is up for it: the way it points, its right and its top.</summary>
    internal static void FindLightLines(ref System.Numerics.Vector3 aim, ref System.Numerics.Vector3 rise, out System.Numerics.Vector3 side)
    {
        aim = aim.LengthSquared() > 1e-8f ? System.Numerics.Vector3.Normalize(aim) : System.Numerics.Vector3.UnitY;
        side = System.Numerics.Vector3.Cross(aim, rise);
        side = side.LengthSquared() > 1e-8f
            ? System.Numerics.Vector3.Normalize(side)
            : System.Numerics.Vector3.Normalize(System.Numerics.Vector3.Cross(aim, MathF.Abs(aim.Y) < 0.99f ? System.Numerics.Vector3.UnitY : System.Numerics.Vector3.UnitX));
        rise = System.Numerics.Vector3.Cross(side, aim);
    }

    /// <summary>Keeps a light that is stopped by what is in its way, in place of the furthest kept if there is no room. They are kept nearest first.</summary>
    private void AddShadowLight(
        LightTag light, System.Numerics.Vector3 position, System.Numerics.Vector3 aim, System.Numerics.Vector3 rise, DatumHandle skips, DatumHandle owner,
        int index, float rank)
    {
        int at = Math.Min(_shadowLightCount, MaxShadowLights - 1);
        if (_shadowLightCount == MaxShadowLights && _shadowLights[at].Rank <= rank)
        {
            return;
        }

        for (; at > 0 && _shadowLights[at - 1].Rank > rank; at--)
        {
            _shadowLights[at] = _shadowLights[at - 1];
        }

        FindLightLines(ref aim, ref rise, out System.Numerics.Vector3 side);
        _shadowLights[at] = new ShadowLight
        {
            Owner = owner,
            Index = index,
            Position = position,
            Radius = light.Radius,
            Aim = aim,
            Side = side,
            Rise = rise,
            Spread = MathF.Tan(Math.Min(light.CutoffAngle, LightTag.WidestGel) * (MathF.PI / 180)),
            Skips = skips,
            Rank = rank,
        };
        _shadowLightCount = Math.Min(_shadowLightCount + 1, MaxShadowLights);
    }

    /// <summary>Which square of the image of depths belongs to a light, or -1 if what is in its way does not stop it.</summary>
    private int FindShadowSquare(DatumHandle owner, int index)
    {
        for (int i = 0; i < _shadowLightCount; i++)
        {
            if (_shadowLights[i].Owner == owner && _shadowLights[i].Index == index)
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>Where a light's square is in the image of depths: its middle, and half its width and height, each as a share of the image's.</summary>
    internal static Vector4 FindLightSquare(int square) => new((square % 2 + 0.5f) / 2, (square / 2 + 0.5f) / 2, 0.25f, 0.25f);

    /// <summary>
    /// Draws what each such light sees into its square of an image, which keeps how far along the beam each
    /// thing is: the level and its scenery, and whatever moves that casts a shadow. Not what the light is on,
    /// if it does not light that. Call it before the picture is begun, since it draws to an image of its own.
    /// </summary>
    private void DrawLightDepths(WorldClock clock)
    {
        _lightDepths ??= new RenderTarget2D(_device, LightDepthSize * 2, LightDepthSize * 2, mipMap: false, SurfaceFormat.Color, DepthFormat.Depth24);
        World world = clock.World;
        _device.SetRenderTarget(_lightDepths);

        // As far as can be kept: nothing is in the way.
        _device.Clear(new Color(255, 255, 0, 0));
        _device.BlendState = BlendState.Opaque;
        _device.DepthStencilState = DepthStencilState.Default;
        _device.RasterizerState = RasterizerState.CullNone;
        _device.Textures[0] = null;
        (_effect.Alpha, _skinned.Alpha) = (1, 1);
        Effect shader = _shadowEffect ??= LoadShader("Shadows");
        for (int i = 0; i < _shadowLightCount; i++)
        {
            ref readonly ShadowLight light = ref _shadowLights[i];
            _device.Viewport = new Viewport(i % 2 * LightDepthSize, i / 2 * LightDepthSize, LightDepthSize, LightDepthSize);
            var view = Matrix.CreateLookAt(light.Position, light.Position + light.Aim, light.Rise);
            var projection = Matrix.CreatePerspectiveFieldOfView(2 * MathF.Atan(light.Spread), 1, 0.05f, light.Radius);
            (_effect.View, _effect.Projection, _skinned.View, _skinned.Projection) = (view, projection, view, projection);

            // How far along the beam a place is, from nothing at the light to 1 where its light ends.
            System.Numerics.Vector3 along = light.Aim / light.Radius;
            _castDepth = new Vector4(along.X, along.Y, along.Z, -System.Numerics.Vector3.Dot(light.Position, along));

            // What never moves, from the box round the beam.
            if (_catcher is { IsEmpty: false } catcher)
            {
                System.Numerics.Vector3 low = light.Position;
                System.Numerics.Vector3 high = light.Position;
                for (int corner = 0; corner < 4; corner++)
                {
                    System.Numerics.Vector3 at = light.Position + (light.Aim
                        + light.Side * ((corner & 1) == 0 ? -light.Spread : light.Spread) + light.Rise * ((corner & 2) == 0 ? -light.Spread : light.Spread)) * light.Radius;
                    (low, high) = (System.Numerics.Vector3.Min(low, at), System.Numerics.Vector3.Max(high, at));
                }

                _blockCorners.Clear();
                bool isOnScenery = !light.Skips.IsNone && world.Objects.Exists(light.Skips) && world.Objects.Get(light.Skips).Type == ObjectType.Scenery;
                catcher.FindIn(low, high, isOnScenery ? light.Skips.Index : -1, _blockCorners);
                if (_blockCorners.Count > 0)
                {
                    if (_blockVertices.Length < _blockCorners.Count)
                    {
                        Array.Resize(ref _blockVertices, Math.Max(_blockVertices.Length * 2, _blockCorners.Count));
                    }

                    for (int corner = 0; corner < _blockCorners.Count; corner++)
                    {
                        _blockVertices[corner] = new VertexPosition(_blockCorners[corner]);
                    }

                    shader.CurrentTechnique = shader.Techniques["CastPlain"];
                    shader.Parameters["World"]?.SetValue(Matrix.Identity);
                    shader.Parameters["ViewProjection"]?.SetValue(view * projection);
                    shader.Parameters["CastDepth"]?.SetValue(_castDepth);
                    shader.CurrentTechnique.Passes[0].Apply();
                    _device.DrawUserPrimitives(PrimitiveType.TriangleList, _blockVertices, 0, _blockCorners.Count / 3);
                }
            }

            // And whatever moves that is in the beam. Scenery is among what never moves.
            _isDrawingOutlines = true;
            foreach (DatumHandle handle in world.Objects)
            {
                if (handle == light.Skips || FindCaster(world, handle, hasBakedLight: true) is not var (tag, look))
                {
                    continue;
                }

                (System.Numerics.Vector3 position, System.Numerics.Quaternion rotation) = clock.GetTransform(handle);
                FindReach(tag, look, position, rotation, out System.Numerics.Vector3 center, out float reach);
                System.Numerics.Vector3 away = center - light.Position;
                if (away.Length() > light.Radius + reach || System.Numerics.Vector3.Dot(away, light.Aim) < -reach)
                {
                    continue;
                }

                _effect.World = Matrix.CreateFromQuaternion(rotation) * Matrix.CreateTranslation(position);
                DrawShaded(clock, handle, tag, look, isMissing: false);
            }

            _isDrawingOutlines = false;
        }

        ShadowLightsDrawn = _shadowLightCount;
    }

    /// <summary>
    /// Picks the lights that fall on something, for whatever is drawn next: those that reach a ball
    /// round it, the nearest first, and no more than the shader has room for.
    /// </summary>
    /// <param name="drawing">The object, so that a light that does not light its own object is left out. None for the level.</param>
    /// <returns>How many were picked.</returns>
    private int SelectLights(System.Numerics.Vector3 center, float radius, DatumHandle drawing)
    {
        Span<float> nearest = stackalloc float[LightsPerDraw];
        _drawLights = 0;
        if (!_lightsAllowed)
        {
            return 0;
        }

        for (int i = 0; i < _viewLightCount; i++)
        {
            ref readonly ViewLight light = ref _viewLights[i];
            float distance = System.Numerics.Vector3.Distance(light.Position, center);
            if (distance > light.Radius + radius || (!drawing.IsNone && light.Skips == drawing))
            {
                continue;
            }

            // Kept in order of how near each is, as a share of how far it reaches.
            float share = distance / light.Radius;
            int place = _drawLights;
            while (place > 0 && nearest[place - 1] > share)
            {
                place--;
            }

            if (place == LightsPerDraw)
            {
                continue;
            }

            for (int move = Math.Min(_drawLights, LightsPerDraw - 1); move > place; move--)
            {
                (nearest[move], _lightPlace[move], _lightColor[move], _lightAim[move], _lightCone[move]) =
                    (nearest[move - 1], _lightPlace[move - 1], _lightColor[move - 1], _lightAim[move - 1], _lightCone[move - 1]);
                (_lightSide[move], _lightRise[move], _lightGel[move]) = (_lightSide[move - 1], _lightRise[move - 1], _lightGel[move - 1]);
                _lightShadow[move] = _lightShadow[move - 1];
            }

            nearest[place] = share;
            _lightPlace[place] = new Vector4(light.Position.X, light.Position.Y, light.Position.Z, 1 / light.Radius);
            _lightColor[place] = new Vector4(light.Color.X, light.Color.Y, light.Color.Z, 0);
            _lightAim[place] = new Vector4(light.Aim.X, light.Aim.Y, light.Aim.Z, 0);
            _lightCone[place] = new Vector4(light.CosCutoff, light.CosFalloff, 0, 0);

            // Shortened by how wide the beam is, so that the pattern's edge is the beam's.
            System.Numerics.Vector3 right = light.Side / light.Spread;
            System.Numerics.Vector3 top = light.Rise / light.Spread;
            _lightSide[place] = new Vector4(right.X, right.Y, right.Z, light.Gel is null ? 0 : 1);
            _lightRise[place] = new Vector4(top.X, top.Y, top.Z, 0);
            _lightGel[place] = light.Gel;
            _lightShadow[place] = light.Shadow >= 0 && _lightDepths is not null ? FindLightSquare(light.Shadow) : Vector4.Zero;
            _drawLights = Math.Min(_drawLights + 1, LightsPerDraw);
        }

        // The shader always adds four. The ones not in use add nothing.
        for (int i = _drawLights; i < LightsPerDraw; i++)
        {
            (_lightPlace[i], _lightColor[i], _lightAim[i], _lightCone[i]) = (new Vector4(0, 0, 0, 1), Vector4.Zero, Vector4.UnitY, new Vector4(-3, -2, 0, 0));
            (_lightSide[i], _lightRise[i], _lightGel[i], _lightShadow[i]) = (Vector4.Zero, Vector4.Zero, null, Vector4.Zero);
        }

        return _drawLights;
    }

    /// <summary>
    /// Draws triangles again with the picked lights' light added to what is there. The mesh and
    /// where it goes are as they were for the first drawing of it.
    /// </summary>
    private void DrawLightPass(Mesh mesh, int first, int count, Color color, BitmapTag? bitmap)
    {
        if (_drawLights == 0 || count == 0 || !_lightsAllowed || _isDrawingOutlines)
        {
            return;
        }

        bool hasImage = bitmap is { Width: > 0, Height: > 0 };
        BlendState before = _device.BlendState;
        _device.BlendState = LightBlend;
        _device.DepthStencilState = DepthStencilState.DepthRead;
        _device.RasterizerState = OverSurface;
        _device.SetVertexBuffer(mesh.Vertices);
        _device.Indices = mesh.Indices;
        UseLights(mesh.IsSkinned ? "Skinned" : "Still", mesh.IsSkinned ? _skinned.World : _effect.World, color.ToVector3(), hasImage ? GetTexture(bitmap!) : _white);
        _device.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, first * 3, count);
        DoneWithLights();
        _device.BlendState = before;
        _device.DepthStencilState = DepthStencilState.Default;
        _device.RasterizerState = RasterizerState.CullClockwise;
    }

    /// <summary>
    /// Readies the shader to add the picked lights to whatever is drawn next. The caller says how
    /// it is blended and culled, and calls <see cref="DoneWithLights"/> after drawing.
    /// </summary>
    /// <param name="technique">Which kind of corner is drawn: "Still", "Skinned", or "Painted" for corners with a tint each.</param>
    /// <param name="isTwoSided">True for something seen from both sides, which light on its far side shows through.</param>
    private void UseLights(string technique, Matrix world, Vector3 albedo, Texture2D image, bool isTwoSided = false)
    {
        _lightEffect ??= LoadShader("Lights");
        _lightEffect.CurrentTechnique = _lightEffect.Techniques[technique];
        _lightEffect.Parameters["World"]?.SetValue(world);
        _lightEffect.Parameters["ViewProjection"]?.SetValue(_effect.View * _effect.Projection);
        _lightEffect.Parameters["Albedo"]?.SetValue(albedo);
        _lightEffect.Parameters["TwoSided"]?.SetValue(isTwoSided ? 1f : 0f);
        SendFog(_lightEffect);
        _lightEffect.Parameters["LightPlace"]?.SetValue(_lightPlace);
        _lightEffect.Parameters["LightColor"]?.SetValue(_lightColor);
        _lightEffect.Parameters["LightAim"]?.SetValue(_lightAim);
        _lightEffect.Parameters["LightCone"]?.SetValue(_lightCone);
        _lightEffect.Parameters["LightSide"]?.SetValue(_lightSide);
        _lightEffect.Parameters["LightRise"]?.SetValue(_lightRise);
        _lightEffect.Parameters["Texture"]?.SetValue(image);
        _lightEffect.Parameters["Gel0"]?.SetValue(_lightGel[0] is null ? _white : GetTexture(_lightGel[0]!));
        _lightEffect.Parameters["Gel1"]?.SetValue(_lightGel[1] is null ? _white : GetTexture(_lightGel[1]!));
        _lightEffect.Parameters["Gel2"]?.SetValue(_lightGel[2] is null ? _white : GetTexture(_lightGel[2]!));
        _lightEffect.Parameters["Gel3"]?.SetValue(_lightGel[3] is null ? _white : GetTexture(_lightGel[3]!));
        _lightEffect.Parameters["LightShadow"]?.SetValue(_lightShadow);
        _lightEffect.Parameters["ShadowImageSize"]?.SetValue(new Vector2(LightDepthSize * 2, LightDepthSize * 2));
        _lightEffect.Parameters["ShadowBias"]?.SetValue(LightShadowBias);
        _lightEffect.Parameters["LightDepths"]?.SetValue((Texture2D?)_lightDepths ?? _white);
        if (technique == "Skinned")
        {
            _lightEffect.Parameters["Bones"]?.SetValue(_boneMatrices);
        }

        // The surface's image is read the way it was for the first drawing of it, whichever place the
        // shader keeps it in. The patterns say for themselves how they are read. All are put back after.
        for (int i = 0; i < _samplersBefore.Length; i++)
        {
            _samplersBefore[i] = _device.SamplerStates[i];
            _device.SamplerStates[i] = _samplersBefore[0];
        }

        _lightEffect.CurrentTechnique.Passes[0].Apply();
        LightPassesDrawn++;
    }

    /// <summary>Puts back what <see cref="UseLights"/> changed about how images are read.</summary>
    private void DoneWithLights()
    {
        for (int i = 0; i < _samplersBefore.Length; i++)
        {
            _device.SamplerStates[i] = _samplersBefore[i];
            _device.Textures[i] = null;
        }
    }

    /// <summary>Adds the picked lights to triangles that are handed over as they are, seen from both sides: a pane of glass.</summary>
    private void DrawLightPass(VertexPositionNormalTexture[] corners, Vector3 albedo)
    {
        if (_drawLights == 0 || corners.Length < 3)
        {
            return;
        }

        // Glass hides nothing behind it, so nothing here needs to be drawn nearer than it was.
        _device.BlendState = LightBlend;
        UseLights("Still", Matrix.Identity, albedo, _white, isTwoSided: true);
        _device.DrawUserPrimitives(PrimitiveType.TriangleList, corners, 0, corners.Length / 3);
        DoneWithLights();
    }

    /// <summary>
    /// Draws the glare round each light that has one, over everything. A spot's shows as much as its
    /// light reaches the camera, a fading light's fades with it, and one further off than it reaches
    /// is smaller by as much.
    /// </summary>
    private void DrawLightFlares(World world, System.Numerics.Vector3 eye, Matrix view, Matrix projection)
    {
        float aspect = _device.Viewport.AspectRatio;
        for (int i = 0; i < _viewLightCount; i++)
        {
            ref readonly ViewLight light = ref _viewLights[i];
            if (light.Flare is not LensFlareTag flare)
            {
                continue;
            }

            System.Numerics.Vector3 toward = light.Position - eye;
            float distance = toward.Length();
            Vector4 clip = Vector4.Transform(new Vector4(light.Position.X, light.Position.Y, light.Position.Z, 1), view * projection);
            if (clip.W <= 0.05f || distance < 0.05f)
            {
                continue;
            }

            toward /= distance;
            var at = new System.Numerics.Vector2(clip.X, clip.Y) / clip.W;
            bool testsNothing = (flare.Flags & LensFlareFlags.NoOcclusionTest) != 0;
            float inView = testsNothing ? 1 : Math.Clamp(1 - (Math.Max(MathF.Abs(at.X), MathF.Abs(at.Y)) - 1) / FlareMargin, 0, 1);
            float cone = FindConeShare(light, -toward);
            float shown = inView * cone * Math.Clamp(light.Strength, 0, 1);
            if (shown > 0.004f && !testsNothing)
            {
                // Short of the light itself, so that what it is fixed to does not hide it.
                shown *= FindClearShare(world, eye, toward, flare.OcclusionRadius, Math.Max(distance - 0.3f, 0));
            }

            if (shown > 0.004f)
            {
                DrawFlare(flare, at, aspect, shown, Math.Clamp(light.Radius / distance, 0, 1));
            }
        }
    }

    /// <summary>How much of a light's full strength goes a given way from it: all of it inside a spot's beam, none outside.</summary>
    internal static float FindConeShare(in ViewLight light, System.Numerics.Vector3 way)
    {
        float share = Math.Clamp((System.Numerics.Vector3.Dot(way, light.Aim) - light.CosCutoff) / (light.CosFalloff - light.CosCutoff), 0, 1);
        return share * share * (3 - 2 * share);
    }

    /// <summary>How many times something was drawn again for its lights in the last picture.</summary>
    public int LightPassesDrawn { get; private set; }

    /// <summary>
    /// Adds the lights' light to the level's own walls and floors, a piece at a time, so that each piece
    /// has the lights nearest it and a piece no light reaches is not drawn again.
    /// </summary>
    private void DrawLevelLights(ModelTag model)
    {
        if (_viewLightCount == 0 || GetModelMesh(model) is not Mesh { IsEmpty: false, Chunks: { } pieces } mesh)
        {
            return;
        }

        _effect.World = Matrix.Identity;
        for (int number = 0; number < Math.Min(model.Parts.Count, pieces.Length); number++)
        {
            ModelPart part = model.Parts[number];
            ModelMaterial? material = part.Material >= 0 && part.Material < model.Materials.Count ? model.Materials[part.Material] : null;
            if (material is { Breakable: true })
            {
                continue;
            }

            Color color = material is null ? Color.White : new Color(material.Color.Red, material.Color.Green, material.Color.Blue);
            BitmapTag? bitmap = material?.Bitmap.Tag;
            if (bitmap is not null && (material!.Bitmap.Slot!.State != TagState.Loaded || bitmap.FindDataProblem() is not null))
            {
                (color, bitmap) = (MissingColor, null);
            }

            foreach (LevelChunk piece in pieces[number])
            {
                System.Numerics.Vector3 middle = (piece.Low + piece.High) / 2;
                if ((!CullsOutOfView || IsInView(piece)) && SelectLights(middle, System.Numerics.Vector3.Distance(piece.Low, piece.High) / 2, DatumHandle.None) > 0)
                {
                    DrawLightPass(mesh, piece.FirstTriangle, piece.TriangleCount, color, bitmap);
                }
            }
        }

        _drawLights = 0;
    }
}
