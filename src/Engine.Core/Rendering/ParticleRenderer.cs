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

    /// <summary>The fog planes the picture is drawn through, which hide particles as they hide everything else. Null for none.</summary>
    internal FogPlanes? Planes { get; set; }

    /// <summary>How many effects were left out of the last picture for being out of view.</summary>
    public int Culled { get; private set; }

    /// <param name="fog">What hides them when they are far away. Each fades to its color by how far off it is.</param>
    /// <param name="inView">What the camera sees. An effect none of whose particles could be in it is left out. Null to draw them all.</param>
    public void Draw(WorldClock clock, Matrix view, Matrix projection, SkyFog fog = default, BoundingFrustum? inView = null)
    {
        Culled = 0;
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
                var tag = (EffectTag)world.Objects.GetDefinition(handle);
                if (inView is not null && !inView.Intersects(new BoundingSphere(data.Position, FindReach(tag))))
                {
                    Culled++;
                    continue;
                }

                float age = (world.Tick - effect.Start + clock.Blend) * EngineInfo.SecondsPerTick;
                AddEffect(tag, data, effect.Seed, age, camera);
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

    /// <summary>
    /// How far from where an effect appeared any of its particles can ever get: as far as the fastest flies before
    /// the air stops it, as far as the longest-lived falls or rises, and the biggest one's own size.
    /// </summary>
    internal static float FindReach(EffectTag tag)
    {
        float reach = 0;
        foreach (EffectBurst burst in tag.Bursts)
        {
            reach = MathF.Max(reach, burst.Speed / 3 + 0.5f * Gravity * MathF.Abs(burst.Gravity) * burst.Lifetime * burst.Lifetime + MathF.Max(burst.Size, burst.EndSize));
        }

        return reach;
    }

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
                // Its own color, then the fog under any plane, then the fog of the air: as for a surface.
                var hue = new System.Numerics.Vector3(
                    MathHelper.Lerp(burst.Color.Red, burst.EndColor.Red, done), MathHelper.Lerp(burst.Color.Green, burst.EndColor.Green, done),
                    MathHelper.Lerp(burst.Color.Blue, burst.EndColor.Blue, done));
                hue = Planes?.Hide(hue, camera.Translation.ToNumerics(), position.ToNumerics()) ?? hue;
                hue = System.Numerics.Vector3.Lerp(hue, _fog.Color, _fog.FindShare(Vector3.Distance(position, camera.Translation)));
                var color = new Color(hue.X, hue.Y, hue.Z, 1 - done * done);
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
