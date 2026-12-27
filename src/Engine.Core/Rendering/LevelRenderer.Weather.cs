using Engine.Core.Objects;
using Engine.Core.Simulation;
using Engine.Core.Tags;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Engine.Core.Rendering;

/// <summary>
/// Draws a level's weather: rain, snow and the like, in a cube of air that goes
/// wherever the camera does. Where each particle is follows from the level's clock, so
/// none is stored, and none of it is anything the game knows about.
/// </summary>
public sealed partial class LevelRenderer
{
    /// <summary>
    /// Weather stops at whatever is under the open sky above it: a roof, or the ground. How high that is
    /// is found once for each square of this size, and kept. Halo masks weather with volumes drawn by hand.
    /// </summary>
    private const float CoverCell = 1;

    /// <summary>The most squares that are looked up in one frame. The rest wait for the next, and are open until then.</summary>
    private const int CoverLookups = 400;

    private readonly Dictionary<(int X, int Z), float> _cover = [];
    private object? _coverOf;
    private VertexPositionColorTexture[] _weatherVertices = new VertexPositionColorTexture[WeatherParticleSystemTag.MaxParticles * 6];
    private BasicEffect? _weatherEffect;

    /// <summary>How many weather particles were drawn in the last picture.</summary>
    public int WeatherDrawn { get; private set; }

    /// <param name="seconds">How long the level has been running.</param>
    private void DrawWeather(World world, System.Numerics.Vector3 eye, Matrix view, float seconds)
    {
        WeatherDrawn = 0;
        ScenarioTag scenario = world.Level.Scenario;
        if (scenario.Weather is not { Slot.State: TagState.Loaded, Tag: WeatherParticleSystemTag weather })
        {
            return;
        }

        // What is overhead can only change when the level or its scenery does, which is when shadows are found again too.
        object key = (object?)_catcher ?? scenario;
        if (!ReferenceEquals(_coverOf, key) || _cover.Count > 100_000)
        {
            _cover.Clear();
            _coverOf = key;
        }

        Matrix camera = Matrix.Invert(view);
        System.Numerics.Vector3 right = camera.Right.ToNumerics();
        System.Numerics.Vector3 up = camera.Up.ToNumerics();
        System.Numerics.Vector3 ahead = camera.Forward.ToNumerics();
        // How far the wind has carried everything, and how it blows now. A steady wind has carried it its speed times the time.
        (float sin, float cos) = MathF.SinCos(scenario.WindDirection * (MathF.PI / 180));
        System.Numerics.Vector3 wind = new System.Numerics.Vector3(-sin, 0, -cos) * scenario.WindMagnitude;
        System.Numerics.Vector3 carried = wind * seconds;
        float ownWay = 0;
        if (scenario.Wind is { Slot.State: TagState.Loaded, Tag: WindTag gusty })
        {
            float scale = scenario.WindMagnitude > 0 ? scenario.WindMagnitude : 1;
            (carried, wind) = gusty.Find(scenario.WindDirection, scale, seconds);
            ownWay = gusty.MeanSpeed * scale * gusty.LocalVariationWeight;
        }
        int used = 0;
        int lookups = CoverLookups;
        for (int type = 0; type < weather.ParticleTypes.Count; type++)
        {
            WeatherParticleType kind = weather.ParticleTypes[type];
            int count = weather.FindCount(type, used);
            used += count;
            float reach = kind.FadeOutEndDistance;
            bool adds = kind.FramebufferBlendFunction == DecalBlend.Add;
            bool streaks = kind.RenderMode == WeatherRenderMode.ParallelToDirection;
            int corners = 0;
            for (int i = 0; i < count; i++)
            {
                // Always the same numbers for the same particle, so that each keeps its own place, speed and look.
                var random = new SimulationRandom((ulong)(type * 100_003 + i));
                var start = new System.Numerics.Vector3(random.NextUnit(), random.NextUnit(), random.NextUnit()) * (reach * 2);
                float fall = float.Lerp(kind.FallSpeed.Min, kind.FallSpeed.Max, random.NextUnit());
                float radius = float.Lerp(kind.ParticleRadius.Min, kind.ParticleRadius.Max, random.NextUnit());
                float tint = random.NextUnit();
                float solid = float.Lerp(kind.Opacity.Min, kind.Opacity.Max, random.NextUnit());

                // No two fall quite the same way: each has a little drift of its own to one side, and more in a wind that says so.
                var drift = new System.Numerics.Vector3(random.NextUnit() - 0.5f, 0, random.NextUnit() - 0.5f) * (MathF.Abs(fall) * 0.15f + ownWay * 2);
                System.Numerics.Vector3 falling = drift + new System.Numerics.Vector3(0, -fall, 0);
                System.Numerics.Vector3 velocity = wind + falling;

                // One that flies on its own goes round a loop of its own as well.
                float push = float.Lerp(kind.AccelerationMagnitude.Min, kind.AccelerationMagnitude.Max, random.NextUnit());
                System.Numerics.Vector3 wander = kind.FindWander(push, random.NextUnit(), seconds);
                System.Numerics.Vector3 place = WeatherParticleSystemTag.FindPlace(start + carried + wander, falling, seconds, eye, reach);
                System.Numerics.Vector3 away = place - eye;
                float shown = kind.FindShown(away.Length(), place.Y) * solid;
                if (shown <= 0.004f || place.Y < FindCover(world, place, ref lookups))
                {
                    continue;
                }

                // In fog it fades to the fog's color, or to nothing if it only adds light: under any plane first, then the air's.
                float hidden = _fog.FindShare(away.Length());
                System.Numerics.Vector3 hue = System.Numerics.Vector3.Lerp(
                    new System.Numerics.Vector3(kind.ColorLowerBound.Red, kind.ColorLowerBound.Green, kind.ColorLowerBound.Blue),
                    new System.Numerics.Vector3(kind.ColorUpperBound.Red, kind.ColorUpperBound.Green, kind.ColorUpperBound.Blue), tint);
                hue = _fogPlanes.Hide(hue, eye, place, adds);
                hue = adds ? hue * (1 - hidden) : System.Numerics.Vector3.Lerp(hue, _fog.Color, hidden);
                var color = new Color(hue.X * shown, hue.Y * shown, hue.Z * shown, adds ? 0 : shown);

                // A flake is flat to the camera. A streak runs along its path, as long as it goes in one frame of film.
                System.Numerics.Vector3 across = right * radius;
                System.Numerics.Vector3 along = up * radius;
                float speed = velocity.Length();
                if (streaks && speed > 0.01f)
                {
                    System.Numerics.Vector3 path = velocity / speed;
                    System.Numerics.Vector3 side = System.Numerics.Vector3.Cross(path, away);
                    across = side.LengthSquared() > 1e-8f ? System.Numerics.Vector3.Normalize(side) * radius : right * radius;
                    along = path * MathF.Max(speed / 60, radius);
                }

                if (CullsOutOfView && !_frustum.Intersects(new BoundingSphere(place, MathF.Max(across.Length(), along.Length()) * 1.5f)))
                {
                    continue;
                }

                for (int corner = 0; corner < 6; corner++)
                {
                    (int x, int y) = corner switch { 0 => (-1, -1), 1 => (1, -1), 2 => (1, 1), 3 => (-1, -1), 4 => (1, 1), _ => (-1, 1) };
                    _weatherVertices[corners++] = new VertexPositionColorTexture(place + across * x + along * y, color, new Vector2(x * 0.5f + 0.5f, 0.5f - y * 0.5f));
                }
            }

            if (corners == 0)
            {
                continue;
            }

            WeatherDrawn += corners / 6;
            BitmapTag? image = kind.SpriteBitmap is { Slot.State: TagState.Loaded, Tag: BitmapTag { Width: > 0, Height: > 0 } found }
                && found.FindDataProblem() is null ? found : null;
            _weatherEffect ??= new BasicEffect(_device) { TextureEnabled = true, VertexColorEnabled = true, LightingEnabled = false };
            (_weatherEffect.World, _weatherEffect.View, _weatherEffect.Projection) = (Matrix.Identity, _effect.View, _effect.Projection);
            _weatherEffect.Texture = image is null ? GetBlot() : GetDecalTexture(image);
            _device.BlendState = adds ? DecalAdd : BlendState.AlphaBlend;
            _device.DepthStencilState = DepthStencilState.DepthRead;
            _device.RasterizerState = RasterizerState.CullNone;
            _device.SamplerStates[0] = SamplerState.LinearClamp;
            _device.Textures[0] = null;
            _weatherEffect.CurrentTechnique.Passes[0].Apply();
            _device.DrawUserPrimitives(PrimitiveType.TriangleList, _weatherVertices, 0, corners / 3);
        }

        _device.BlendState = BlendState.Opaque;
        _device.DepthStencilState = DepthStencilState.Default;
        _device.RasterizerState = RasterizerState.CullClockwise;
        _device.Textures[0] = null;
    }

    /// <summary>
    /// The height of whatever is under the open sky over a place: the top of a roof, or the ground. Weather is
    /// not drawn below it. Only the level and its solid scenery count, since nothing else stays where it is.
    /// </summary>
    /// <param name="lookups">How many squares may still be looked up this frame. One not yet looked up is open.</param>
    private float FindCover(World world, System.Numerics.Vector3 place, ref int lookups)
    {
        var cell = ((int)MathF.Floor(place.X / CoverCell), (int)MathF.Floor(place.Z / CoverCell));
        if (_cover.TryGetValue(cell, out float height))
        {
            return height;
        }

        if (lookups <= 0)
        {
            return float.MinValue;
        }

        lookups--;
        var above = new System.Numerics.Vector3((cell.Item1 + 0.5f) * CoverCell, 2000, (cell.Item2 + 0.5f) * CoverCell);
        height = RayCaster.Cast(world, above, -System.Numerics.Vector3.UnitY, 4000, RayTarget.Scenery) is RayHit hit ? hit.Point.Y : float.MinValue;
        _cover.Add(cell, height);
        return height;
    }
}
