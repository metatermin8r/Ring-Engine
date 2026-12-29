using Hexa.NET.ImGui;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Engine.Core.Editor;

/// <summary>Draws ImGui's output with MonoGame.</summary>
internal sealed unsafe class ImGuiRenderer : IDisposable
{
    private static readonly VertexDeclaration VertexLayout = new(
        sizeof(ImDrawVert),
        new VertexElement(0, VertexElementFormat.Vector2, VertexElementUsage.Position, 0),
        new VertexElement(8, VertexElementFormat.Vector2, VertexElementUsage.TextureCoordinate, 0),
        new VertexElement(16, VertexElementFormat.Color, VertexElementUsage.Color, 0));

    private readonly GraphicsDevice _device;
    private readonly BasicEffect _effect;
    private readonly RasterizerState _rasterizer = new() { CullMode = CullMode.None, ScissorTestEnable = true };
    private readonly Dictionary<ulong, Texture2D> _textures = [];
    private ulong _nextTexture = 1;
    private ImDrawVert[] _vertices = new ImDrawVert[4096];
    private ushort[] _indices = new ushort[8192];
    private DynamicVertexBuffer? _vertexBuffer;
    private DynamicIndexBuffer? _indexBuffer;

    public ImGuiRenderer(GraphicsDevice device)
    {
        _device = device;
        _effect = new BasicEffect(device) { TextureEnabled = true, VertexColorEnabled = true };
        ImGui.GetIO().BackendFlags |= ImGuiBackendFlags.RendererHasTextures | ImGuiBackendFlags.RendererHasVtxOffset;
    }

    /// <summary>Gives an image a number that ImGui can draw it by. Whoever made the image still owns it.</summary>
    public ImTextureID Add(Texture2D texture)
    {
        _textures.Add(_nextTexture, texture);
        return new ImTextureID(_nextTexture++);
    }

    public void Draw(ImDrawDataPtr data)
    {
        for (int i = 0; i < data.Textures.Size; i++)
        {
            UpdateTexture(data.Textures[i]);
        }

        if (data.TotalVtxCount == 0 || data.DisplaySize.X <= 0 || data.DisplaySize.Y <= 0)
        {
            return;
        }

        UploadGeometry(data);
        _device.BlendState = BlendState.NonPremultiplied;
        _device.DepthStencilState = DepthStencilState.None;
        _device.RasterizerState = _rasterizer;
        _device.SamplerStates[0] = SamplerState.LinearClamp;
        // Creating any texture can quietly replace the one in this slot, and MonoGame
        // skips setting a texture it thinks is already there. Emptying it avoids that.
        _device.Textures[0] = null;
        _device.SetVertexBuffer(_vertexBuffer);
        _device.Indices = _indexBuffer;
        _effect.Projection = Matrix.CreateOrthographicOffCenter(0, data.DisplaySize.X, data.DisplaySize.Y, 0, -1, 1);

        int firstVertex = 0;
        int firstIndex = 0;
        for (int i = 0; i < data.CmdListsCount; i++)
        {
            ImDrawListPtr list = data.CmdLists[i];
            for (int j = 0; j < list.CmdBuffer.Size; j++)
            {
                ImDrawCmd command = list.CmdBuffer[j];
                var clip = new Rectangle(
                    (int)command.ClipRect.X,
                    (int)command.ClipRect.Y,
                    (int)(command.ClipRect.Z - command.ClipRect.X),
                    (int)(command.ClipRect.W - command.ClipRect.Y));
                clip = Rectangle.Intersect(clip, _device.Viewport.Bounds);
                if (command.ElemCount == 0 || clip.Width <= 0 || clip.Height <= 0
                    || !_textures.TryGetValue(command.GetTexID().Handle, out Texture2D? texture))
                {
                    continue;
                }

                _device.ScissorRectangle = clip;
                _effect.Texture = texture;
                _effect.CurrentTechnique.Passes[0].Apply();
                _device.DrawIndexedPrimitives(
                    PrimitiveType.TriangleList,
                    firstVertex + (int)command.VtxOffset,
                    firstIndex + (int)command.IdxOffset,
                    (int)command.ElemCount / 3);
            }

            firstVertex += list.VtxBuffer.Size;
            firstIndex += list.IdxBuffer.Size;
        }
    }

    public void Dispose()
    {
        ImVector<ImTextureDataPtr> textures = ImGui.GetPlatformIO().Textures;
        for (int i = 0; i < textures.Size; i++)
        {
            DestroyTexture(textures[i]);
        }

        _vertexBuffer?.Dispose();
        _indexBuffer?.Dispose();
        _rasterizer.Dispose();
        _effect.Dispose();
    }

    private void UploadGeometry(ImDrawDataPtr data)
    {
        if (_vertices.Length < data.TotalVtxCount)
        {
            _vertices = new ImDrawVert[data.TotalVtxCount * 2];
        }

        if (_indices.Length < data.TotalIdxCount)
        {
            _indices = new ushort[data.TotalIdxCount * 2];
        }

        int vertex = 0;
        int index = 0;
        for (int i = 0; i < data.CmdListsCount; i++)
        {
            ImDrawListPtr list = data.CmdLists[i];
            new ReadOnlySpan<ImDrawVert>(list.VtxBuffer.Data, list.VtxBuffer.Size).CopyTo(_vertices.AsSpan(vertex));
            new ReadOnlySpan<ushort>(list.IdxBuffer.Data, list.IdxBuffer.Size).CopyTo(_indices.AsSpan(index));
            vertex += list.VtxBuffer.Size;
            index += list.IdxBuffer.Size;
        }

        if (_vertexBuffer is null || _vertexBuffer.VertexCount < _vertices.Length)
        {
            _vertexBuffer?.Dispose();
            _vertexBuffer = new DynamicVertexBuffer(_device, VertexLayout, _vertices.Length, BufferUsage.WriteOnly);
        }

        if (_indexBuffer is null || _indexBuffer.IndexCount < _indices.Length)
        {
            _indexBuffer?.Dispose();
            _indexBuffer = new DynamicIndexBuffer(_device, IndexElementSize.SixteenBits, _indices.Length, BufferUsage.WriteOnly);
        }

        _vertexBuffer.SetData(_vertices, 0, vertex, SetDataOptions.Discard);
        _indexBuffer.SetData(_indices, 0, index, SetDataOptions.Discard);
    }

    /// <summary>ImGui adds letters to its font texture as they are first used, so textures change over time.</summary>
    private void UpdateTexture(ImTextureDataPtr data)
    {
        switch (data.Status)
        {
            case ImTextureStatus.WantCreate:
                var texture = new Texture2D(_device, data.Width, data.Height, false, SurfaceFormat.Color);
                Upload(texture, data, new Rectangle(0, 0, data.Width, data.Height));
                _textures.Add(_nextTexture, texture);
                data.SetTexID(new ImTextureID(_nextTexture++));
                data.SetStatus(ImTextureStatus.Ok);
                break;
            case ImTextureStatus.WantUpdates:
                ImTextureRect area = data.UpdateRect;
                Upload(_textures[data.GetTexID().Handle], data, new Rectangle(area.X, area.Y, area.W, area.H));
                data.SetStatus(ImTextureStatus.Ok);
                break;
            case ImTextureStatus.WantDestroy when data.UnusedFrames > 0:
                DestroyTexture(data);
                break;
        }
    }

    private static void Upload(Texture2D texture, ImTextureDataPtr data, Rectangle area)
    {
        int rowBytes = area.Width * 4;
        var pixels = new byte[rowBytes * area.Height];
        for (int y = 0; y < area.Height; y++)
        {
            new ReadOnlySpan<byte>(data.GetPixelsAt(area.X, area.Y + y), rowBytes).CopyTo(pixels.AsSpan(y * rowBytes));
        }

        texture.SetData(0, area, pixels, 0, pixels.Length);
    }

    private void DestroyTexture(ImTextureDataPtr data)
    {
        if (_textures.Remove(data.GetTexID().Handle, out Texture2D? texture))
        {
            texture.Dispose();
        }

        data.SetTexID(ImTextureID.Null);
        data.SetStatus(ImTextureStatus.Destroyed);
    }
}
