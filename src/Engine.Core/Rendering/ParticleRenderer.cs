using Engine.Core.Objects;
using Engine.Core.Simulation;
using Engine.Core.Tags;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Engine.Core.Rendering;

/// <summary>
/// Draws effects. Nothing about a particle is ever stored: where each one is
/// follows from the effect's seed and how long ago it started, so effects look the
/// same in a replay, or after going back to a checkpoint.
/// </summary>
internal sealed class ParticleRenderer(GraphicsDevice device) : IDisposable
{
    private const float Gravity = 9.81f;

    private readonly BasicEffect _effect = new(device) { VertexColorEnabled = true };
    private VertexPositionColor[] _vertices = new VertexPositionColor[6 * 1024];
    private int _count;
    private SkyFog _fog;

    /// <param name="fog">What hides them when they are far away. Each fades to its color by how far off it is.</param>
    public void Draw(WorldClock clock, Matrix view, Matrix projection, SkyFog fog = default)
    {
        // Squares that always face the camera.
        Matrix camera = Matrix.Invert(view);
        _fog = fog;
        _count = 0;
        World world = clock.World;
        foreach (DatumHandle handle in world.Objects)
        {
            ObjectData data = world.Objects.Get(handle);
            if (data.Type == ObjectType.EffectInstance)
            {
                EffectData effect = world.Effects.Get(handle);
                float age = (world.Tick - effect.Start + clock.Blend) * EngineInfo.SecondsPerTick;
                AddEffect((EffectTag)world.Objects.GetDefinition(handle), data, effect.Seed, age, camera);
            }
        }

        if (_count == 0)
        {
            return;
        }

        device.BlendState = BlendState.NonPremultiplied;
        device.DepthStencilState = DepthStencilState.DepthRead;
        device.RasterizerState = RasterizerState.CullNone;
        _effect.View = view;
        _effect.Projection = projection;
        _effect.CurrentTechnique.Passes[0].Apply();
        device.DrawUserPrimitives(PrimitiveType.TriangleList, _vertices, 0, _count / 3);
    }

    public void Dispose() => _effect.Dispose();

    private void AddEffect(EffectTag tag, in ObjectData data, uint seed, float age, Matrix camera)
    {
        var random = new SimulationRandom(seed);
        foreach (EffectBurst burst in tag.Bursts)
        {
            for (int i = 0; i < burst.Count; i++)
            {
                // Always draw the same number of random values, so that every particle keeps its own.
                float off = MathHelper.ToRadians(burst.Spread) * MathF.Sqrt(random.NextUnit());
                float around = MathHelper.TwoPi * random.NextUnit();
                float speed = burst.Speed * (0.25f + 0.75f * random.NextUnit());
                float lifetime = burst.Lifetime * (0.5f + 0.5f * random.NextUnit());
                float done = age / lifetime;
                if (done >= 1)
                {
                    continue;
                }

                var direction = new System.Numerics.Vector3(
                    MathF.Sin(off) * MathF.Cos(around), MathF.Cos(off), MathF.Sin(off) * MathF.Sin(around));
                Vector3 velocity = System.Numerics.Vector3.Transform(direction, data.Rotation) * speed;

                // Air slows them down, so they burst out and then hang.
                float travelled = (1 - MathF.Exp(-3 * age)) / 3;
                Vector3 position = data.Position + velocity * travelled
                    + new Vector3(0, -0.5f * Gravity * burst.Gravity * age * age, 0);
                float half = MathHelper.Lerp(burst.Size, burst.EndSize, done) / 2;
                float hidden = _fog.FindShare(Vector3.Dot(position - camera.Translation, camera.Forward));
                var color = new Color(
                    MathHelper.Lerp(MathHelper.Lerp(burst.Color.Red, burst.EndColor.Red, done), _fog.Color.X, hidden),
                    MathHelper.Lerp(MathHelper.Lerp(burst.Color.Green, burst.EndColor.Green, done), _fog.Color.Y, hidden),
                    MathHelper.Lerp(MathHelper.Lerp(burst.Color.Blue, burst.EndColor.Blue, done), _fog.Color.Z, hidden),
                    1 - done * done);
                AddSquare(position, camera.Right * half, camera.Up * half, color);
            }
        }
    }

    private void AddSquare(Vector3 position, Vector3 right, Vector3 up, Color color)
    {
        if (_count + 6 > _vertices.Length)
        {
            Array.Resize(ref _vertices, _vertices.Length * 2);
        }

        foreach ((int x, int y) in (ReadOnlySpan<(int, int)>)[(-1, -1), (1, -1), (1, 1), (-1, -1), (1, 1), (-1, 1)])
        {
            _vertices[_count++] = new VertexPositionColor(position + right * x + up * y, color);
        }
    }
}
