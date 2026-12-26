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

        /// <summary>How far from the camera its reach begins. Less is kept before more.</summary>
        public float Rank;
    }

    private readonly ViewLight[] _viewLights = new ViewLight[MaxViewLights];
    private readonly Vector4[] _lightPlace = new Vector4[LightsPerDraw];
    private readonly Vector4[] _lightColor = new Vector4[LightsPerDraw];
    private readonly Vector4[] _lightAim = new Vector4[LightsPerDraw];
    private readonly Vector4[] _lightCone = new Vector4[LightsPerDraw];
    private readonly Vector4[] _lightSide = new Vector4[LightsPerDraw];
    private readonly Vector4[] _lightRise = new Vector4[LightsPerDraw];
    private readonly BitmapTag?[] _lightGel = new BitmapTag?[LightsPerDraw];
    private readonly SamplerState[] _samplersBefore = new SamplerState[LightsPerDraw + 1];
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
    private void FindLights(WorldClock clock, Matrix view)
    {
        _viewLightCount = 0;
        Matrix camera = Matrix.Invert(view);
        (_lightEye, _lightAhead) = (camera.Translation.ToNumerics(), camera.Forward.ToNumerics());
        if (!DrawsLights)
        {
            return;
        }

        World world = clock.World;
        foreach (DatumHandle handle in world.Objects)
        {
            ObjectData data = world.Objects.Get(handle);
            Tag tag = world.Level.Definitions[data.Definition].Tag;
            if (tag is EffectTag { Light: { Slot.State: TagState.Loaded, Tag: LightTag flash } })
            {
                // What an effect gives off is brightest as it appears, and fades.
                float age = (world.Tick - world.Effects.Get(handle).Start + clock.Blend) * EngineInfo.SecondsPerTick;
                AddLight(flash, data.Position, System.Numerics.Vector3.Transform(System.Numerics.Vector3.UnitY, data.Rotation),
                    System.Numerics.Vector3.Transform(System.Numerics.Vector3.UnitZ, data.Rotation), flash.FindStrength(age), DatumHandle.None);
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
                    (beam.Flags & LightFlags.DontLightOwnObject) != 0 ? handle : DatumHandle.None);
            }
            else if (FindAttachments(world, handle, tag) is { Count: > 0 } attachments)
            {
                (System.Numerics.Vector3 position, System.Numerics.Quaternion rotation) = clock.GetTransform(handle);
                ModelTag? model = tag is IAppearance { Model: { Slot.State: TagState.Loaded, Tag: ModelTag found } } && found.FindDataProblem() is null ? found : null;
                foreach (ObjectAttachment attachment in attachments)
                {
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
                        (lamp.Flags & LightFlags.DontLightOwnObject) != 0 ? handle : DatumHandle.None);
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
    private void AddLight(
        LightTag light, System.Numerics.Vector3 position, System.Numerics.Vector3 aim, System.Numerics.Vector3 rise, float strength, DatumHandle skips)
    {
        float rank = System.Numerics.Vector3.Distance(position, _lightEye) - light.Radius;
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

        // Three lines square to each other: the way it points, its right and its top.
        aim = aim.LengthSquared() > 1e-8f ? System.Numerics.Vector3.Normalize(aim) : System.Numerics.Vector3.UnitY;
        System.Numerics.Vector3 side = System.Numerics.Vector3.Cross(aim, rise);
        side = side.LengthSquared() > 1e-8f
            ? System.Numerics.Vector3.Normalize(side)
            : System.Numerics.Vector3.Normalize(System.Numerics.Vector3.Cross(aim, MathF.Abs(aim.Y) < 0.99f ? System.Numerics.Vector3.UnitY : System.Numerics.Vector3.UnitX));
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
            Rise = System.Numerics.Vector3.Cross(side, aim),
            Gel = light.FindGel(),
            Spread = MathF.Tan(Math.Min(light.CutoffAngle, LightTag.WidestGel) * (MathF.PI / 180)),
            Flare = light.LensFlare is { Slot.State: TagState.Loaded, Tag: LensFlareTag flare } ? flare : null,
            Strength = strength,
            Skips = skips,
            Rank = rank,
        };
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
            _drawLights = Math.Min(_drawLights + 1, LightsPerDraw);
        }

        // The shader always adds four. The ones not in use add nothing.
        for (int i = _drawLights; i < LightsPerDraw; i++)
        {
            (_lightPlace[i], _lightColor[i], _lightAim[i], _lightCone[i]) = (new Vector4(0, 0, 0, 1), Vector4.Zero, Vector4.UnitY, new Vector4(-3, -2, 0, 0));
            (_lightSide[i], _lightRise[i], _lightGel[i]) = (Vector4.Zero, Vector4.Zero, null);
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
    private void DrawLightFlares(World world, System.Numerics.Vector3 eye, Matrix view, Matrix projection, float seconds)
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
                DrawFlare(flare, at, aspect, shown, Math.Clamp(light.Radius / distance, 0, 1), seconds);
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
