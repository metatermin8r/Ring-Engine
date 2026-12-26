using Engine.Core.Objects;
using Engine.Core.Simulation;
using Engine.Core.Tags;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Engine.Core.Rendering;

/// <summary>
/// Draws decals: the marks that effects leave on the level and its scenery. The state
/// block says where each one is and what left it. What it looks like follows from its
/// seed, and the surfaces it lies on are found here, once, and kept until its place
/// is used for another. None of that is ever read by the game. Decals that were put
/// in the level by hand are drawn the same way, straight from the scenario: they are
/// not in the state block at all.
/// </summary>
public sealed partial class LevelRenderer
{
    /// <summary>The most corners kept for one decal: 128 triangles. One that lies on more is cut short.</summary>
    private const int MostDecalCorners = 384;

    /// <summary>How many pixels across the mark made for a decal with no image is.</summary>
    private const int BlotSize = 64;

    /// <summary>Darkens what is under it, by as much as its image is solid.</summary>
    private static readonly BlendState DecalMultiply = new()
    {
        ColorSourceBlend = Blend.DestinationColor,
        ColorDestinationBlend = Blend.InverseSourceAlpha,
        AlphaSourceBlend = Blend.Zero,
        AlphaDestinationBlend = Blend.One,
    };

    /// <summary>Brightens what is under it.</summary>
    private static readonly BlendState DecalAdd = new()
    {
        ColorSourceBlend = Blend.One,
        ColorDestinationBlend = Blend.One,
        AlphaSourceBlend = Blend.Zero,
        AlphaDestinationBlend = Blend.One,
    };

    /// <summary>What was in a place in the state block's list when its surfaces were found, so that a change is noticed.</summary>
    private struct LaidDecal
    {
        public int Start;
        public uint Seed;
        public System.Numerics.Vector3 Position;
        public ShadowCatcher? On;
        public int Count;

        /// <summary>How far the biggest decal here reaches from its middle, with room for where it bends.</summary>
        public float Reach;
    }

    /// <summary>The triangles of every decal that is drawn the same way, gathered so that they go to the graphics card together.</summary>
    private sealed class DecalBatch
    {
        public VertexPositionColorTexture[] Vertices = new VertexPositionColorTexture[384];
        public int Count;
    }

    private readonly LaidDecal[] _laid = new LaidDecal[GameState.MaxDecals];

    // For each decal of each chain: what it looks like, and the pieces of surface it lies on.
    private readonly DecalLook[] _decalLooks = new DecalLook[GameState.MaxDecals * DecalTag.MaxChain];
    private readonly ShadowCorner[]?[] _decalPieces = new ShadowCorner[GameState.MaxDecals * DecalTag.MaxChain][];
    private readonly int[] _decalPieceCounts = new int[GameState.MaxDecals * DecalTag.MaxChain];
    private readonly List<ShadowCorner> _decalCorners = [];
    private readonly Dictionary<(BitmapTag? Map, DecalBlend Blend), DecalBatch> _decalBatches = [];

    // The decals the level's maker placed: what each looks like and which pieces of surface are its own.
    // They are found again whenever the scenario, a decal tag it uses, or the surfaces are not what they were found for.
    private readonly List<(DecalLook Look, int First, int Count, System.Numerics.Vector3 Center)> _placedDecals = [];
    private readonly List<ShadowCorner> _placedCorners = [];
    private readonly DecalLook[] _placedLooks = new DecalLook[DecalTag.MaxChain];
    private ScenarioTag? _placedOf;
    private ShadowCatcher? _placedOn;
    private int _placedTags;

    // Images for decals are kept with their colors already scaled by how solid they are, which is what lets one fade.
    private readonly Dictionary<BitmapTag, Texture2D> _decalTextures = [];
    private Texture2D? _blot;
    private BasicEffect? _decalEffect;

    /// <summary>How many decals were drawn last time, for tests and for anyone curious.</summary>
    internal int DecalsDrawn { get; private set; }

    /// <summary>Lays every decal over the surfaces it is on. Needs <see cref="Prepare"/> to have found those surfaces.</summary>
    private void DrawDecals(WorldClock clock)
    {
        World world = clock.World;
        DecalsDrawn = 0;
        if (_catcher is not { IsEmpty: false } catcher)
        {
            return;
        }

        foreach (DecalBatch batch in _decalBatches.Values)
        {
            batch.Count = 0;
        }

        // Those placed by hand go first, so that what happens in play marks over them.
        LayPlaced(world.Level.Scenario, catcher);
        foreach ((DecalLook look, int first, int count, System.Numerics.Vector3 center) in _placedDecals)
        {
            if (CullsOutOfView && !_frustum.Intersects(new BoundingSphere(center, look.Radius * 1.5f)))
            {
                continue;
            }

            DecalsDrawn++;
            AddDecal(look, look.Intensity, System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_placedCorners).Slice(first, count));
        }

        ReadOnlySpan<DecalData> decals = world.Decals.All;
        float now = world.Tick + clock.Blend;
        for (int i = 0; i < decals.Length; i++)
        {
            ref readonly DecalData decal = ref decals[i];
            if (decal.End <= world.Tick || world.Decals.FindTag(decal) is not DecalTag tag)
            {
                continue;
            }

            ref LaidDecal laid = ref _laid[i];
            if (laid.Start != decal.Start || laid.Seed != decal.Seed || laid.Position != decal.Position || !ReferenceEquals(laid.On, catcher)
                || !IsSameChain(i, tag))
            {
                Lay(i, decal, tag, catcher);
            }

            if (CullsOutOfView && !_frustum.Intersects(new BoundingSphere(decal.Position, laid.Reach)))
            {
                // Out of view. Its surfaces are kept for when it is not.
                continue;
            }

            DecalsDrawn++;
            for (int link = 0; link < laid.Count; link++)
            {
                DecalLook look = _decalLooks[i * DecalTag.MaxChain + link];
                AddDecal(look, look.FindStrength(now), _decalPieces[i * DecalTag.MaxChain + link].AsSpan(0, _decalPieceCounts[i * DecalTag.MaxChain + link]));
            }
        }

        if (DecalsDrawn == 0)
        {
            return;
        }

        _decalEffect ??= new BasicEffect(_device) { TextureEnabled = true, VertexColorEnabled = true, LightingEnabled = false };
        (_decalEffect.World, _decalEffect.View, _decalEffect.Projection) = (Matrix.Identity, _effect.View, _effect.Projection);
        _device.DepthStencilState = DepthStencilState.DepthRead;
        _device.RasterizerState = OverSurface;
        _device.SamplerStates[0] = SamplerState.LinearClamp;
        foreach (((BitmapTag? map, DecalBlend blend), DecalBatch batch) in _decalBatches)
        {
            if (batch.Count == 0)
            {
                continue;
            }

            _device.BlendState = blend switch
            {
                DecalBlend.Multiply => DecalMultiply,
                DecalBlend.Add => DecalAdd,
                _ => BlendState.AlphaBlend,
            };
            // One that darkens fades to white in fog and one that brightens to black, which is to nothing either way.
            SetFog(_decalEffect, _fog, blend switch
            {
                DecalBlend.Multiply => Vector3.One,
                DecalBlend.Add => Vector3.Zero,
                _ => _fogColor,
            });
            _decalEffect.Texture = map is null ? GetBlot() : GetDecalTexture(map);
            _device.Textures[0] = null;
            _decalEffect.CurrentTechnique.Passes[0].Apply();
            _device.DrawUserPrimitives(PrimitiveType.TriangleList, batch.Vertices, 0, batch.Count / 3);
        }

        _device.BlendState = BlendState.Opaque;
        _device.DepthStencilState = DepthStencilState.Default;
        _device.RasterizerState = RasterizerState.CullClockwise;
        _device.Textures[0] = null;
    }

    /// <summary>Adds one decal's pieces of surface to those that are drawn the way it is.</summary>
    /// <param name="strength">How strongly it shows now, from 0 to 1.</param>
    private void AddDecal(in DecalLook look, float strength, ReadOnlySpan<ShadowCorner> pieces)
    {
        if (strength <= 0 || pieces.IsEmpty)
        {
            return;
        }

        BitmapTag? map = look.Tag.Map is { Slot.State: TagState.Loaded, Tag: BitmapTag { Width: > 0, Height: > 0 } image }
            && image.FindDataProblem() is null ? image : null;
        if (!_decalBatches.TryGetValue((map, look.Tag.FramebufferBlendFunction), out DecalBatch? batch))
        {
            _decalBatches.Add((map, look.Tag.FramebufferBlendFunction), batch = new DecalBatch());
        }

        if (batch.Count + pieces.Length > batch.Vertices.Length)
        {
            Array.Resize(ref batch.Vertices, Math.Max(batch.Vertices.Length * 2, batch.Count + pieces.Length));
        }

        // The image's colors are already scaled by how solid it is, so the tint is scaled by the strength to match.
        var color = new Color(look.Color.X * strength, look.Color.Y * strength, look.Color.Z * strength, strength);
        foreach (ShadowCorner corner in pieces)
        {
            batch.Vertices[batch.Count++] = new VertexPositionColorTexture(
                corner.Position, color, new Vector2(0.5f + corner.Place.X * 0.5f, 0.5f - corner.Place.Y * 0.5f));
        }
    }

    /// <summary>
    /// Finds the surfaces under each decal that was placed in the level by hand. One faces
    /// along its rotation and lies the way its roll turns it: nothing about where it goes
    /// is left to chance. Its size and tint are still picked from its tag's ranges, by its
    /// number in the level, so two of a kind differ and each is always the same.
    /// </summary>
    private void LayPlaced(ScenarioTag scenario, ShadowCatcher catcher)
    {
        // A decal tag that was edited and loaded again is a new one, though the scenario that names it is the same.
        var tags = default(HashCode);
        foreach (DecalPaletteEntry entry in scenario.DecalPalette)
        {
            int links = 0;
            for (DecalTag? tag = entry.Decal.Tag; tag is not null && links < DecalTag.MaxChain; tag = tag.NextDecalInChain.Tag, links++)
            {
                tags.Add(System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(tag));
            }
        }

        int key = tags.ToHashCode();
        if (ReferenceEquals(_placedOf, scenario) && ReferenceEquals(_placedOn, catcher) && _placedTags == key)
        {
            return;
        }

        (_placedOf, _placedOn, _placedTags) = (scenario, catcher, key);
        _placedDecals.Clear();
        _placedCorners.Clear();
        for (int i = 0; i < scenario.Decals.Count; i++)
        {
            DecalPlacement placed = scenario.Decals[i];
            if ((uint)placed.Palette >= (uint)scenario.DecalPalette.Count || scenario.DecalPalette[placed.Palette].Decal.Tag is not DecalTag first)
            {
                continue;
            }

            System.Numerics.Quaternion turn = Angles.ToQuaternion(placed.Rotation);
            System.Numerics.Vector3 toward = System.Numerics.Vector3.Transform(-System.Numerics.Vector3.UnitZ, turn);
            System.Numerics.Vector3 side = System.Numerics.Vector3.Transform(System.Numerics.Vector3.UnitX, turn);
            System.Numerics.Vector3 rise = System.Numerics.Vector3.Transform(System.Numerics.Vector3.UnitY, turn);
            int count = DecalSystem.FindLooks(first, (uint)i * 2654435761u + 1, 0, _placedLooks);
            for (int link = 0; link < count; link++)
            {
                // It was put there by eye, so it reaches further for a surface than one left by a shot does.
                DecalLook look = _placedLooks[link];
                int before = _placedCorners.Count;
                // Seen from in front, its own right is on the left: so its image is laid from the other side, the right way round.
                catcher.Lay(placed.Position, -side, rise, toward, look.Radius, Math.Clamp(look.Radius, 0.1f, 0.5f), _placedCorners);
                _placedDecals.Add((look, before, _placedCorners.Count - before, placed.Position));
            }
        }
    }

    /// <summary>False if any decal tag of a chain is not the one its look was worked out from, as after one is edited and loaded again.</summary>
    private bool IsSameChain(int place, DecalTag first)
    {
        DecalTag? tag = first;
        for (int link = 0; link < _laid[place].Count; link++, tag = tag.NextDecalInChain.Tag)
        {
            if (tag is null || !ReferenceEquals(_decalLooks[place * DecalTag.MaxChain + link].Tag, tag))
            {
                return false;
            }
        }

        return _laid[place].Count > 0 && (_laid[place].Count == DecalTag.MaxChain || tag is null);
    }

    /// <summary>Works out what the decals in one place look like, and finds the surfaces each lies on.</summary>
    private void Lay(int place, in DecalData decal, DecalTag tag, ShadowCatcher catcher)
    {
        ref LaidDecal laid = ref _laid[place];
        Span<DecalLook> looks = _decalLooks.AsSpan(place * DecalTag.MaxChain, DecalTag.MaxChain);
        laid = new LaidDecal
        {
            Start = decal.Start,
            Seed = decal.Seed,
            Position = decal.Position,
            On = catcher,
            Count = DecalSystem.FindLooks(tag, decal.Seed, decal.Start, looks),
        };

        // Two lines along the surface, square to each other.
        System.Numerics.Vector3 toward = decal.Normal;
        System.Numerics.Vector3 side = System.Numerics.Vector3.Normalize(System.Numerics.Vector3.Cross(
            toward, MathF.Abs(toward.Y) < 0.99f ? System.Numerics.Vector3.UnitY : System.Numerics.Vector3.UnitX));
        System.Numerics.Vector3 rise = System.Numerics.Vector3.Cross(toward, side);
        for (int link = 0; link < laid.Count; link++)
        {
            DecalLook look = looks[link];
            (float sin, float cos) = MathF.SinCos(look.Turn);
            _decalCorners.Clear();

            // It bends over what is a little in front of where it was put or a little behind, and no more.
            float depth = Math.Clamp(look.Radius * 0.5f, 0.02f, 0.15f);
            catcher.Lay(decal.Position, side * cos + rise * sin, rise * cos - side * sin, toward, look.Radius, depth, _decalCorners);
            int count = Math.Min(_decalCorners.Count, MostDecalCorners);
            ref ShadowCorner[]? pieces = ref _decalPieces[place * DecalTag.MaxChain + link];
            if (pieces is null || pieces.Length < count)
            {
                pieces = new ShadowCorner[Math.Max(count, 12)];
            }

            _decalCorners.CopyTo(0, pieces, 0, count);
            _decalPieceCounts[place * DecalTag.MaxChain + link] = count;
            laid.Reach = MathF.Max(laid.Reach, look.Radius * 1.5f);
        }
    }

    /// <summary>A decal's image as the graphics card holds it: each color scaled by how solid that pixel is.</summary>
    private Texture2D GetDecalTexture(BitmapTag bitmap)
    {
        _used.Add(bitmap);
        if (_decalTextures.TryGetValue(bitmap, out Texture2D? texture))
        {
            return texture;
        }

        byte[] pixels = bitmap.Pixels.Bytes.ToArray();
        for (int i = 0; i < pixels.Length; i += 4)
        {
            int solid = pixels[i + 3];
            pixels[i] = (byte)(pixels[i] * solid / 255);
            pixels[i + 1] = (byte)(pixels[i + 1] * solid / 255);
            pixels[i + 2] = (byte)(pixels[i + 2] * solid / 255);
        }

        texture = new Texture2D(_device, bitmap.Width, bitmap.Height, mipmap: true, SurfaceFormat.Color);
        (int width, int height) = (bitmap.Width, bitmap.Height);
        for (int level = 0; level < texture.LevelCount; level++)
        {
            texture.SetData(level, null, pixels, 0, pixels.Length);
            pixels = Halve(pixels, ref width, ref height);
        }

        _decalTextures.Add(bitmap, texture);
        return texture;
    }

    /// <summary>The image for a decal that names none: a round white mark, solid in the middle and soft at the edge.</summary>
    private Texture2D GetBlot()
    {
        if (_blot is not null)
        {
            return _blot;
        }

        var pixels = new Color[BlotSize * BlotSize];
        for (int y = 0; y < BlotSize; y++)
        {
            for (int x = 0; x < BlotSize; x++)
            {
                float far = new Vector2(x + 0.5f - BlotSize / 2f, y + 0.5f - BlotSize / 2f).Length() / (BlotSize / 2f);
                float share = Math.Clamp((1 - far) / 0.6f, 0, 1);
                float solid = share * share * (3 - 2 * share);
                pixels[y * BlotSize + x] = new Color(solid, solid, solid, solid);
            }
        }

        _blot = new Texture2D(_device, BlotSize, BlotSize);
        _blot.SetData(pixels);
        return _blot;
    }

    private void DisposeDecals()
    {
        foreach (Texture2D texture in _decalTextures.Values)
        {
            texture.Dispose();
        }

        _decalTextures.Clear();
        _blot?.Dispose();
        _decalEffect?.Dispose();
    }
}
