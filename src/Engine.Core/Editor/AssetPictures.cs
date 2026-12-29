using System.Diagnostics;
using System.Numerics;
using Engine.Core.Rendering;
using Engine.Core.Simulation;
using Engine.Core.Tags;
using Hexa.NET.ImGui;
using Microsoft.Xna.Framework.Graphics;
using Color = Microsoft.Xna.Framework.Color;
using Rectangle = Microsoft.Xna.Framework.Rectangle;

namespace Engine.Core.Editor;

/// <summary>
/// Small pictures of what can be placed in a level. Each is drawn once, soon after it is first asked for,
/// and again when tags are read again. They are only ever in memory, so there is nothing to keep up to date on disk.
/// </summary>
public sealed class AssetPictures(TagLibrary library) : IDisposable
{
    /// <summary>How long to spend on pictures in one frame, so that the editor does not stop while there are many to draw.</summary>
    private static readonly TimeSpan MostTime = TimeSpan.FromMilliseconds(8);

    /// <summary>How many pixels across the first, rough picture is, which is only for finding how much room something takes up.</summary>
    private const int RoughSize = 96;

    /// <summary>How much of a picture is left empty along each side.</summary>
    private const float Margin = 0.08f;

    private static readonly Color Backdrop = new(52, 55, 62);

    /// <summary>Behind a mark. Many darken what they are on, and would hardly show on the usual color.</summary>
    private static readonly Color PaleBackdrop = new(150, 152, 156);

    private readonly Dictionary<string, Picture> _pictures = [];
    private readonly Poser _poser = new();
    private readonly Poser _heldPoser = new();
    private readonly Matrix4x4[] _bones = new Matrix4x4[ModelTag.MaxNodes];
    private readonly Matrix4x4[] _heldBones = new Matrix4x4[ModelTag.MaxNodes];

    // Its own, because one that draws a level lets go of whatever was not in the last picture it drew.
    private LevelRenderer? _renderer;
    private RenderTarget2D? _rough;
    private SpriteBatch? _sprites;

    /// <summary>Finds the picture of a tag, or null if it has not been drawn yet or there is nothing to draw.</summary>
    /// <param name="width">How big it should be, in pixels.</param>
    public ImTextureID? Find(string path, int width, int height)
    {
        if (!_pictures.TryGetValue(path, out Picture? picture))
        {
            picture = new Picture();
            _pictures.Add(path, picture);
        }

        (picture.Width, picture.Height) = (width, height);
        picture.IsWanted = true;
        return picture.IsEmpty || picture.Target is null ? default(ImTextureID?) : picture.Id;
    }

    /// <summary>Has every picture drawn again when it is next looked at, because tags have changed. Until then the old one shows.</summary>
    public void DrawAgain()
    {
        foreach (Picture picture in _pictures.Values)
        {
            picture.IsDrawn = false;
        }
    }

    /// <summary>
    /// Draws some of the pictures that have been asked for. Call it before anything is drawn in the window,
    /// and wipe the window if it returns true, because drawing elsewhere spoils what was there.
    /// </summary>
    /// <param name="register">Gives an image a number that ImGui can draw it by.</param>
    public bool Draw(GraphicsDevice device, Func<Texture2D, ImTextureID> register)
    {
        long start = Stopwatch.GetTimestamp();
        bool hasDrawn = false;
        foreach ((string path, Picture picture) in _pictures)
        {
            bool isWanted = picture.IsWanted;
            picture.IsWanted = false;
            if (!isWanted || picture.IsDrawn || (hasDrawn && Stopwatch.GetElapsedTime(start) > MostTime))
            {
                continue;
            }

            if (picture.Target is null)
            {
                picture.Target = new RenderTarget2D(
                    device, picture.Width, picture.Height, false, SurfaceFormat.Color, DepthFormat.Depth24, 4, RenderTargetUsage.PreserveContents);
                picture.Id = register(picture.Target);
            }

            picture.IsEmpty = !DrawTag(device, library.Load(path), picture.Target);
            picture.IsDrawn = hasDrawn = true;
        }

        if (hasDrawn)
        {
            device.SetRenderTarget(null);
        }

        return hasDrawn;
    }

    public void Dispose()
    {
        foreach (Picture picture in _pictures.Values)
        {
            picture.Target?.Dispose();
        }

        _pictures.Clear();
        _rough?.Dispose();
        _sprites?.Dispose();
        _renderer?.Dispose();
    }

    /// <summary>Returns false if there is nothing to draw.</summary>
    private bool DrawTag(GraphicsDevice device, TagSlot? slot, RenderTarget2D target)
    {
        if (slot is not { State: TagState.Loaded })
        {
            return false;
        }

        if (slot.Tag is DecalTag decal)
        {
            return DrawDecal(device, decal, target);
        }

        // A character is its body, with the weapon it starts with.
        var actor = slot.Tag as ActorVariantTag;
        TagSlot? body = actor is null ? slot : actor.Unit.Slot;
        if (body is not { State: TagState.Loaded, Tag: IAppearance look })
        {
            return false;
        }

        PreviewScene? scene = body.Tag is BipedTag or DeviceMachineTag && !look.Model.IsNone
            ? PreviewScene.Make(library, body, body.Path, actor?.Weapon.Slot?.Path, PreviewScene.NoWeapon) : null;
        Matrix4x4? held = Pose(scene, look);

        // Everything faces negative Z. A weapon is told by its side, and anything else from in front and to one side.
        bool isWeapon = body.Tag is WeaponTag;
        (float yaw, float pitch) = isWeapon ? (MathF.PI / 2 + 0.3f, 0.15f) : (MathF.PI + 0.65f, body.Tag is BipedTag ? 0.12f : 0.35f);
        var toward = new Vector3(MathF.Sin(yaw) * MathF.Cos(pitch), MathF.Sin(pitch), MathF.Cos(yaw) * MathF.Cos(pitch));
        (Vector3 middle, float radius) = Measure(scene?.Model ?? look.Model.Tag, look.Size);
        Matrix4x4 view = Matrix4x4.CreateLookAt(middle + toward * radius * 4, middle, Vector3.UnitY);

        // Once roughly, to see where it comes out, and then again to fill the picture. A pose or a weapon in hand can
        // reach well past the model at rest, so there is no telling beforehand.
        _renderer ??= new LevelRenderer(device);
        _rough ??= new RenderTarget2D(device, RoughSize, RoughSize, false, SurfaceFormat.Color, DepthFormat.Depth24);
        float reach = radius * 1.6f;
        device.SetRenderTarget(_rough);
        device.Clear(Color.Transparent);
        bool isDrawn = DrawModels(Matrix4x4.CreateOrthographicOffCenter(-reach, reach, -reach, reach, radius * 0.01f, radius * 10));
        device.SetRenderTarget(null);
        if (!isDrawn || FindDrawn(_rough) is not Rectangle found)
        {
            return false;
        }

        float scale = reach * 2 / RoughSize;
        var center = new Vector2(found.Center.X * scale - reach, reach - found.Center.Y * scale);
        float shape = (float)target.Width / target.Height;
        float halfHeight = Math.Max(found.Height, found.Width / shape) * scale / 2 / (1 - Margin * 2);
        device.SetRenderTarget(target);
        device.Clear(Backdrop);
        DrawModels(Matrix4x4.CreateOrthographicOffCenter(
            center.X - halfHeight * shape, center.X + halfHeight * shape, center.Y - halfHeight, center.Y + halfHeight, radius * 0.01f, radius * 10));
        return true;

        bool DrawModels(Matrix4x4 projection)
        {
            _renderer!.Begin(view, projection);
            ModelTag? model = scene?.Model ?? (look.Model.Slot is { State: TagState.Loaded, Tag: ModelTag own } && own.FindDataProblem() is null ? own : null);
            bool isAny = model is not null
                ? _renderer.DrawModel(model, _bones, Matrix4x4.Identity)
                : look.Model.IsNone && _renderer.DrawShape((Tag)look, Matrix4x4.Identity);
            if (held is Matrix4x4 place)
            {
                _renderer.DrawModel(scene!.Held!, _heldBones, place);
            }

            _renderer.End();
            return isAny;
        }
    }

    /// <summary>Works out the bones of a character standing with its weapon, a shut machine, or anything else at rest. Returns where its weapon goes.</summary>
    private Matrix4x4? Pose(PreviewScene? scene, IAppearance look)
    {
        if (scene?.Model is not ModelTag model)
        {
            if (look.Model.Tag is ModelTag { HasSkeleton: true } still && still.FindDataProblem() is null)
            {
                _poser.FindBones(still, default, _bones);
            }

            return null;
        }

        if (model.HasSkeleton)
        {
            _poser.FindBones(model, scene.IsDevice ? scene.GetDevicePlaying(0) : scene.GetPlaying(scene.IdleClip, 0, -1, 0, 0), _bones);
        }

        if (scene.Held is not ModelTag held || _poser.FindHeld(model, scene.Hand, held, scene.Grip) is not Matrix4x4 place)
        {
            return null;
        }

        if (model.HasSkeleton && held.FindDataProblem() is null)
        {
            _poser.ReachFor(model, scene.IkPoints, held, place, _bones);
        }

        if (held.HasSkeleton)
        {
            _heldPoser.FindBones(held, default, _heldBones);
        }

        return place;
    }

    /// <summary>A mark is drawn flat, with any that go with it, as they are on a wall.</summary>
    private bool DrawDecal(GraphicsDevice device, DecalTag first, RenderTarget2D target)
    {
        var chain = new List<DecalTag>();
        for (DecalTag? link = first; link is not null && chain.Count < DecalTag.MaxChain; link = link.NextDecalInChain.Tag)
        {
            chain.Add(link);
        }

        float largest = Math.Max(chain.Max(link => link.Radius.Max), 0.001f);
        float room = Math.Min(target.Width, target.Height) * (1 - Margin * 2);
        _renderer ??= new LevelRenderer(device);
        _sprites ??= new SpriteBatch(device);
        device.SetRenderTarget(target);
        device.Clear(PaleBackdrop);

        // The first is the one named, and is on top.
        for (int i = chain.Count - 1; i >= 0; i--)
        {
            int size = Math.Max((int)(room * chain[i].Radius.Max / largest), 2);
            _renderer.DrawFlat(_sprites, chain[i], new Rectangle((target.Width - size) / 2, (target.Height - size) / 2, size, size));
        }

        return true;
    }

    /// <summary>Finds the middle of something, and how far it reaches from there. It need not be exact.</summary>
    private static (Vector3 Middle, float Radius) Measure(ModelTag? model, Vector3 size)
    {
        if (model is null || model.VertexCount == 0 || model.FindDataProblem() is not null)
        {
            return (Vector3.Zero, Math.Max(size.Length() / 2, 0.01f));
        }

        var low = new Vector3(float.MaxValue);
        var high = new Vector3(float.MinValue);
        foreach (ModelVertex vertex in model.Vertices)
        {
            low = Vector3.Min(low, vertex.Position);
            high = Vector3.Max(high, vertex.Position);
        }

        return ((low + high) / 2, Math.Max((high - low).Length() / 2, 0.01f));
    }

    /// <summary>The part of an image that anything was drawn on, or null if nothing was.</summary>
    private static Rectangle? FindDrawn(RenderTarget2D image)
    {
        var pixels = new Color[image.Width * image.Height];
        image.GetData(pixels);
        (int left, int top, int right, int bottom) = (image.Width, image.Height, -1, -1);
        for (int i = 0; i < pixels.Length; i++)
        {
            if (pixels[i].PackedValue != 0)
            {
                (int x, int y) = (i % image.Width, i / image.Width);
                (left, top, right, bottom) = (Math.Min(left, x), Math.Min(top, y), Math.Max(right, x), Math.Max(bottom, y));
            }
        }

        return right < 0 ? null : new Rectangle(left, top, right - left + 1, bottom - top + 1);
    }

    private sealed class Picture
    {
        public RenderTarget2D? Target;
        public ImTextureID Id;
        public int Width;
        public int Height;

        /// <summary>True if it has been looked at since pictures were last drawn.</summary>
        public bool IsWanted;

        /// <summary>True once it shows the tag as it is now.</summary>
        public bool IsDrawn;

        /// <summary>True if there turned out to be nothing to draw.</summary>
        public bool IsEmpty;
    }
}
