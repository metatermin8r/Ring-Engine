using Engine.Core.Tags;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Engine.Core.Rendering;

/// <summary>
/// Draws a level straight from its tags, lit by one sun. It only reads tags, so
/// it can never affect the simulation.
/// </summary>
public sealed class LevelRenderer : IDisposable
{
    private static readonly Color MissingColor = Color.Magenta;

    private static readonly VertexDeclaration VertexLayout = new(
        ModelVertex.SizeInBytes,
        new VertexElement(0, VertexElementFormat.Vector3, VertexElementUsage.Position, 0),
        new VertexElement(12, VertexElementFormat.Vector3, VertexElementUsage.Normal, 0),
        new VertexElement(24, VertexElementFormat.Vector2, VertexElementUsage.TextureCoordinate, 0));

    private readonly GraphicsDevice _device;
    private readonly BasicEffect _effect;
    private readonly Dictionary<Tag, Mesh> _meshes = [];
    private readonly Dictionary<BitmapTag, Texture2D> _textures = [];
    private readonly HashSet<Tag> _used = [];

    public LevelRenderer(GraphicsDevice device)
    {
        _device = device;
        _effect = new BasicEffect(device)
        {
            LightingEnabled = true,
            PreferPerPixelLighting = true,
            AmbientLightColor = new Vector3(0.38f, 0.4f, 0.45f),
            SpecularColor = Vector3.Zero,
        };
        _effect.DirectionalLight0.Enabled = true;
        _effect.DirectionalLight0.Direction = Vector3.Normalize(new Vector3(-0.5f, -1, -0.35f));
        _effect.DirectionalLight0.DiffuseColor = new Vector3(0.72f, 0.7f, 0.64f);
        _effect.DirectionalLight0.SpecularColor = Vector3.Zero;
        _effect.DirectionalLight1.Enabled = false;
        _effect.DirectionalLight2.Enabled = false;
    }

    public void Draw(ScenarioTag level, Matrix view, Matrix projection)
    {
        _device.BlendState = BlendState.Opaque;
        _device.DepthStencilState = DepthStencilState.Default;
        // MonoGame names the side to hide. Front faces run counter-clockwise, as in glTF.
        _device.RasterizerState = RasterizerState.CullClockwise;

        // Creating a texture can quietly replace the one in this slot. See ImGuiRenderer.
        _device.Textures[0] = null;
        _effect.View = view;
        _effect.Projection = projection;
        _used.Clear();
        foreach (SceneryPlacement placement in level.Scenery)
        {
            if (placement.Palette < 0 || placement.Palette >= level.SceneryPalette.Count
                || level.SceneryPalette[placement.Palette].Scenery is not { IsNone: false } reference)
            {
                continue;
            }

            _effect.World = Matrix.CreateFromYawPitchRoll(
                MathHelper.ToRadians(placement.Rotation.X),
                MathHelper.ToRadians(placement.Rotation.Y),
                MathHelper.ToRadians(placement.Rotation.Z)) * Matrix.CreateTranslation(placement.Position);
            DrawScenery(reference.Tag!, isMissing: reference.Slot!.State != TagState.Loaded);
        }

        ReleaseUnused();
    }

    public void Dispose()
    {
        foreach (IDisposable resource in _meshes.Values.Concat<IDisposable>(_textures.Values))
        {
            resource.Dispose();
        }

        _effect.Dispose();
    }

    private void DrawScenery(SceneryTag scenery, bool isMissing)
    {
        if (!scenery.Model.IsNone)
        {
            ModelTag model = scenery.Model.Tag!;
            if (scenery.Model.Slot!.State == TagState.Loaded
                && GetMesh(model, () => MakeModel(model)) is Mesh { IsEmpty: false } modelMesh)
            {
                DrawModel(model, modelMesh);
                return;
            }

            isMissing = true;
        }

        // Anything that failed to load is drawn in a color nobody would choose.
        Color color = isMissing ? MissingColor : new Color(scenery.Color.Red, scenery.Color.Green, scenery.Color.Blue);
        Mesh mesh = GetMesh(scenery, () =>
        {
            (ModelVertex[] vertices, int[] indices) = ShapeGeometry.Create(scenery.Shape, scenery.Size);
            return new Mesh(_device, vertices, indices);
        });
        DrawTriangles(mesh, 0, mesh.TriangleCount, color, null);
    }

    private void DrawModel(ModelTag model, Mesh mesh)
    {
        foreach (ModelPart part in model.Parts)
        {
            Color color = Color.White;
            BitmapTag? bitmap = null;
            if (part.Material >= 0 && part.Material < model.Materials.Count)
            {
                ModelMaterial material = model.Materials[part.Material];
                color = new Color(material.Color.Red, material.Color.Green, material.Color.Blue);
                bitmap = material.Bitmap.Tag;
                if (bitmap is not null && (material.Bitmap.Slot!.State != TagState.Loaded || bitmap.FindDataProblem() is not null))
                {
                    color = MissingColor;
                    bitmap = null;
                }
            }

            DrawTriangles(mesh, part.FirstTriangle, part.TriangleCount, color, bitmap);
        }
    }

    private void DrawTriangles(Mesh mesh, int first, int count, Color color, BitmapTag? bitmap)
    {
        if (count == 0)
        {
            return;
        }

        bool hasImage = bitmap is { Width: > 0, Height: > 0 };
        _effect.DiffuseColor = color.ToVector3();
        _effect.TextureEnabled = hasImage;
        _effect.Texture = hasImage ? GetTexture(bitmap!) : null;
        _device.SamplerStates[0] = bitmap?.Filter == BitmapFilter.Pixelated
            ? SamplerState.PointWrap
            : SamplerState.AnisotropicWrap;
        _device.SetVertexBuffer(mesh.Vertices);
        _device.Indices = mesh.Indices;
        _effect.CurrentTechnique.Passes[0].Apply();
        _device.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, first * 3, count);
    }

    private Mesh MakeModel(ModelTag model) => model.FindDataProblem() is null
        ? new Mesh(_device, model.Vertices.ToArray(), model.Indices.ToArray())
        : new Mesh(_device, [], []);

    /// <summary>Tags never change, so the tag itself identifies what was made from it.</summary>
    private Mesh GetMesh(Tag tag, Func<Mesh> make)
    {
        _used.Add(tag);
        if (!_meshes.TryGetValue(tag, out Mesh? mesh))
        {
            mesh = make();
            _meshes.Add(tag, mesh);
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
        foreach (Tag tag in _meshes.Keys.Where(tag => !_used.Contains(tag)).ToList())
        {
            _meshes.Remove(tag, out Mesh? mesh);
            mesh!.Dispose();
        }

        foreach (BitmapTag tag in _textures.Keys.Where(tag => !_used.Contains(tag)).ToList())
        {
            _textures.Remove(tag, out Texture2D? texture);
            texture!.Dispose();
        }
    }

    private sealed class Mesh : IDisposable
    {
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
}
