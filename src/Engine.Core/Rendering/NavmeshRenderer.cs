using Engine.Core.Navigation;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Engine.Core.Rendering;

/// <summary>Draws where characters can walk, as a see-through layer over the level. For editors.</summary>
public sealed class NavmeshRenderer(GraphicsDevice device) : IDisposable
{
    /// <summary>Drawn slightly above the ground, so that the two do not flicker through each other.</summary>
    private const float Lift = 0.04f;

    private readonly BasicEffect _effect = new(device);
    private Navmesh? _mesh;
    private VertexPosition[] _triangles = [];
    private VertexPosition[] _lines = [];

    /// <param name="isOutdated">True if the level has changed since the navmesh was made.</param>
    public void Draw(Navmesh mesh, bool isOutdated, Matrix view, Matrix projection)
    {
        if (mesh != _mesh)
        {
            _mesh = mesh;
            _triangles = [.. mesh.FindTriangles().Select(Place)];
            _lines = [.. mesh.FindBorders().SelectMany(line => new[] { Place(line.From), Place(line.To) })];
        }

        device.BlendState = BlendState.NonPremultiplied;
        device.DepthStencilState = DepthStencilState.DepthRead;
        device.RasterizerState = RasterizerState.CullNone;
        _effect.View = view;
        _effect.Projection = projection;
        _effect.DiffuseColor = isOutdated ? new Vector3(1, 0.55f, 0.1f) : new Vector3(0.1f, 0.6f, 1);
        Draw(PrimitiveType.TriangleList, _triangles, 3, 0.3f);
        Draw(PrimitiveType.LineList, _lines, 2, 0.9f);
    }

    public void Dispose() => _effect.Dispose();

    private static VertexPosition Place(System.Numerics.Vector3 point) => new(new Vector3(point.X, point.Y + Lift, point.Z));

    private void Draw(PrimitiveType type, VertexPosition[] vertices, int each, float alpha)
    {
        // In batches, because graphics cards limit how much one call can draw.
        const int Batch = 60_000;
        _effect.Alpha = alpha;
        _effect.CurrentTechnique.Passes[0].Apply();
        for (int first = 0; first < vertices.Length; first += Batch)
        {
            device.DrawUserPrimitives(type, vertices, first, Math.Min(Batch, vertices.Length - first) / each);
        }
    }
}
