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
        public SurfaceCatcher? On;
        public int Count;

        /// <summary>The level's baked light where it lies, which one that paints over a surface is tinted by.</summary>
        public System.Numerics.Vector3 Shade;

        /// <summary>How far the biggest decal here reaches from its middle, with room for where it bends.</summary>
        public float Reach;
    }

    /// <summary>The triangles of every decal that is drawn the same way, gathered so that they go to the graphics card together.</summary>
    private sealed class DecalBatch
    {
        public DecalVertex[] Vertices = new DecalVertex[384];
        public int Count;
    }

    /// <summary>A corner of a decal: where it is, which way the surface faces, its tint, and where it is on the decal's image and on the image of the level's baked light.</summary>
    private readonly record struct DecalVertex(Vector3 Position, Vector3 Normal, Color Tint, Vector2 Coordinate, Vector2 LightCoordinate) : IVertexType
    {
        private static readonly VertexDeclaration Layout = new(
            44,
            new VertexElement(0, VertexElementFormat.Vector3, VertexElementUsage.Position, 0),
            new VertexElement(12, VertexElementFormat.Vector3, VertexElementUsage.Normal, 0),
            new VertexElement(24, VertexElementFormat.Color, VertexElementUsage.Color, 0),
            new VertexElement(28, VertexElementFormat.Vector2, VertexElementUsage.TextureCoordinate, 0),
            new VertexElement(36, VertexElementFormat.Vector2, VertexElementUsage.TextureCoordinate, 1));

        readonly VertexDeclaration IVertexType.VertexDeclaration => Layout;
    }

    /// <summary>The most decals that are each given the lights nearest them and the shadows that fall on them.</summary>
    private const int MostLitDecals = 512;

    // The decals in this picture that paint over a surface, which lights and shadows change: where each one's corners are in its batch.
    private readonly List<(DecalBatch Batch, BitmapTag? Map, int Page, int First, int Count, System.Numerics.Vector3 Center, float Reach)> _litDecals = [];

    private readonly LaidDecal[] _laid = new LaidDecal[GameState.MaxDecals];
    private LightProbe? _laidLitBy;

    // For each decal of each chain: what it looks like, and the pieces of surface it lies on.
    private readonly DecalLook[] _decalLooks = new DecalLook[GameState.MaxDecals * DecalTag.MaxChain];
    private readonly SurfaceCorner[]?[] _decalPieces = new SurfaceCorner[GameState.MaxDecals * DecalTag.MaxChain][];
    private readonly int[] _decalPieceCounts = new int[GameState.MaxDecals * DecalTag.MaxChain];
    private readonly List<SurfaceCorner> _decalCorners = [];
    // By image, by how it is blended, and by which image of the level's baked light it lies in: -1 for none, which is tinted by one reading of that light.
    private readonly Dictionary<(BitmapTag? Map, DecalBlend Blend, int Page), DecalBatch> _decalBatches = [];

    // For each corner of each decal: where it is on the level's baked light. Across, down, and which image, or -1 for none.
    private readonly System.Numerics.Vector3[]?[] _decalLights = new System.Numerics.Vector3[GameState.MaxDecals * DecalTag.MaxChain][];
    private readonly List<System.Numerics.Vector3> _placedLights = [];
    private SurfaceEffect? _decalLitEffect;

    // The decals the level's maker placed: what each looks like and which pieces of surface are its own.
    // They are found again whenever the scenario, a decal tag it uses, or the surfaces are not what they were found for.
    private readonly List<(int Placement, DecalLook Look, int First, int Count, System.Numerics.Vector3 Center, System.Numerics.Vector3 Shade)> _placedDecals = [];
    private LightProbe? _placedLitBy;
    private readonly List<SurfaceCorner> _placedCorners = [];
    private readonly DecalLook[] _placedLooks = new DecalLook[DecalTag.MaxChain];
    private ScenarioTag? _placedOf;
    private SurfaceCatcher? _placedOn;
    private int _placedTags;

    // Images for decals are kept with their colors already scaled by how solid they are, which is what lets one fade.
    private readonly Dictionary<BitmapTag, Texture2D> _decalTextures = [];
    private Texture2D? _blot;
    private SurfaceEffect? _decalEffect;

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

        _litDecals.Clear();

        // Those placed by hand go first, so that what happens in play marks over them.
        LayPlaced(world.Level.Scenario, catcher);
        foreach ((int placement, DecalLook look, int first, int count, System.Numerics.Vector3 center, System.Numerics.Vector3 shade) in _placedDecals)
        {
            if (Hidden?.Decals.Contains(placement) == true || (CullsOutOfView && !_frustum.Intersects(new BoundingSphere(center, look.Radius * 1.5f))))
            {
                continue;
            }

            DecalsDrawn++;
            AddDecal(
                look, look.Intensity, System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_placedCorners).Slice(first, count),
                System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_placedLights).Slice(first, count), shade);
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
                || !ReferenceEquals(_laidLitBy, _probe) || !IsSameChain(i, tag))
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
                int slot = i * DecalTag.MaxChain + link;
                AddDecal(look, look.FindStrength(now), _decalPieces[slot].AsSpan(0, _decalPieceCounts[slot]), _decalLights[slot].AsSpan(0, _decalPieceCounts[slot]), laid.Shade);
            }
        }

        _laidLitBy = _probe;

        if (DecalsDrawn == 0)
        {
            return;
        }

        _decalEffect ??= new SurfaceEffect(_device, ReadShader("Surface"), SurfaceKind.Painted, _white);
        (_decalEffect.World, _decalEffect.View, _decalEffect.Projection) = (Matrix.Identity, _effect.View, _effect.Projection);
        _decalEffect.SetFog(_fog, _fogColor);
        _decalEffect.SetFogPlanes(_fogPlanes);
        _decalLitEffect ??= new SurfaceEffect(_device, ReadShader("Surface"), SurfaceKind.PaintedLit, _white);
        (_decalLitEffect.World, _decalLitEffect.View, _decalLitEffect.Projection) = (Matrix.Identity, _effect.View, _effect.Projection);
        _decalLitEffect.SetFog(_fog, _fogColor);
        _decalLitEffect.SetFogPlanes(_fogPlanes);
        _device.DepthStencilState = DepthStencilState.DepthRead;
        _device.RasterizerState = OverSurface;
        _device.SamplerStates[0] = SamplerState.LinearClamp;
        foreach (((BitmapTag? map, DecalBlend blend, int page), DecalBatch batch) in _decalBatches)
        {
            if (batch.Count == 0)
            {
                continue;
            }

            // One on the level's own surface is drawn in the baked light of every pixel it covers.
            Texture2D? light = FindLightPage(page);
            SurfaceEffect effect = light is null ? _decalEffect : _decalLitEffect;
            effect.LightTexture = light;

            _device.BlendState = blend switch
            {
                DecalBlend.Multiply => DecalMultiply,
                DecalBlend.Add => DecalAdd,
                _ => BlendState.AlphaBlend,
            };
            // One that darkens fades to white in fog and one that brightens to black, which is to nothing either way.
            effect.FadeTo = blend switch
            {
                DecalBlend.Multiply => Vector3.One,
                DecalBlend.Add => Vector3.Zero,
                _ => null,
            };
            effect.Texture = map is null ? GetBlot() : GetDecalTexture(map);
            _device.Textures[0] = null;
            effect.Apply();
            _device.DrawUserPrimitives(PrimitiveType.TriangleList, batch.Vertices, 0, batch.Count / 3);
        }

        DrawDecalShadows();
        DrawDecalLights();
        _device.BlendState = BlendState.Opaque;
        _device.DepthStencilState = DepthStencilState.Default;
        _device.RasterizerState = RasterizerState.CullClockwise;
        _device.Textures[0] = null;
    }

    /// <summary>
    /// Darkens the decals that paint over a surface where a moving thing's shadow falls on them. The surface
    /// under one was darkened before the decal was drawn over it, as bright as ever. So as much is taken
    /// away from the paint as the shadow took from the surface. One that darkens what is under it has
    /// darkened the shadow already, and one that brightens is a glow.
    /// </summary>
    private void DrawDecalShadows()
    {
        if (_litDecals.Count == 0 || _casterCount == 0 || _shadows is null)
        {
            return;
        }

        _device.BlendState = ShadowSubtract;
        foreach ((DecalBatch batch, BitmapTag? map, int page, int first, int count, System.Numerics.Vector3 center, float reach) in _litDecals)
        {
            if (FindCastersOnto(center, reach) > 0)
            {
                UseCasters(
                    _reaching.AsSpan(0, Math.Min(_reachingCount, CastersPerPass)), "TakePainted", Matrix.Identity, map is null ? GetBlot() : GetDecalTexture(map),
                    FindLightPage(page));
                _device.DrawUserPrimitives(PrimitiveType.TriangleList, batch.Vertices, first, count / 3);
                DoneWithShadows();
            }
        }

        _reachingCount = 0;
    }

    /// <summary>
    /// Adds the light of lights that move to the decals that paint over a surface, as it was added to the
    /// surface under them. One that darkens what is under it has darkened that light already, and one that
    /// brightens is a glow, which no light changes.
    /// </summary>
    private void DrawDecalLights()
    {
        if (_litDecals.Count == 0 || _viewLightCount == 0)
        {
            return;
        }

        _device.BlendState = LightBlend;
        _lightsAllowed = true;
        if (_viewLightCount <= LightsPerDraw)
        {
            // Few enough lights that every decal can have them all: each kind is drawn again whole.
            SelectLights(System.Numerics.Vector3.Zero, float.PositiveInfinity, DatumHandle.None);
            foreach (((BitmapTag? map, DecalBlend blend, int _), DecalBatch batch) in _decalBatches)
            {
                if (blend == DecalBlend.AlphaBlend && batch.Count > 0)
                {
                    UseLights("Painted", Matrix.Identity, Vector3.One, map is null ? GetBlot() : GetDecalTexture(map));
                    _device.DrawUserPrimitives(PrimitiveType.TriangleList, batch.Vertices, 0, batch.Count / 3);
                    DoneWithLights();
                }
            }
        }
        else
        {
            foreach ((DecalBatch batch, BitmapTag? map, int _, int first, int count, System.Numerics.Vector3 center, float reach) in _litDecals)
            {
                if (SelectLights(center, reach, DatumHandle.None) > 0)
                {
                    UseLights("Painted", Matrix.Identity, Vector3.One, map is null ? GetBlot() : GetDecalTexture(map));
                    _device.DrawUserPrimitives(PrimitiveType.TriangleList, batch.Vertices, first, count / 3);
                    DoneWithLights();
                }
            }
        }

        (_lightsAllowed, _drawLights) = (false, 0);
    }

    /// <summary>
    /// The level's baked light where a decal lies: on the level's own surface if it is on one, or else on
    /// the ground under it, as for scenery. White where there is neither, or the level has no baked light.
    /// </summary>
    private System.Numerics.Vector3 FindDecalShade(ReadOnlySpan<SurfaceCorner> pieces)
    {
        if (_probe is null || pieces.Length < 3)
        {
            return System.Numerics.Vector3.One;
        }

        System.Numerics.Vector3 middle = (pieces[0].Position + pieces[1].Position + pieces[2].Position) / 3;
        System.Numerics.Vector3 facing = FindFacing(pieces[0].Position, pieces[1].Position, pieces[2].Position);
        System.Numerics.Vector3? light = _probe.FindAt(middle, facing) ?? _probe.FindLightUnder(middle + facing * 0.05f);
        if (light is not System.Numerics.Vector3 found)
        {
            return System.Numerics.Vector3.One;
        }

        // As a screen shows it, which is how the surface under it was drawn. No brighter than its own colors.
        return new System.Numerics.Vector3(
            MathF.Min(MathF.Pow(MathF.Max(found.X, 0), 1 / LightmapTag.Gamma), 1),
            MathF.Min(MathF.Pow(MathF.Max(found.Y, 0), 1 / LightmapTag.Gamma), 1),
            MathF.Min(MathF.Pow(MathF.Max(found.Z, 0), 1 / LightmapTag.Gamma), 1));
    }

    /// <summary>One of the images of the level's baked light, or null if there is none by that number.</summary>
    private Texture2D? FindLightPage(int page) =>
        page >= 0 && _probeOf is not null && _lightmaps.TryGetValue(_probeOf, out LitImages? images) && page < images.Pages.Length ? images.Pages[page] : null;

    /// <summary>
    /// Finds where each corner of a decal is on the images of the level's baked light, so that it can be drawn
    /// in that light pixel by pixel. A corner that is not on the level's own surface, such as one on scenery, has none.
    /// </summary>
    /// <param name="lights">For each corner: across, down, and which image, or -1 for none.</param>
    private void FindDecalLights(ReadOnlySpan<SurfaceCorner> pieces, Span<System.Numerics.Vector3> lights)
    {
        for (int i = 0; i + 2 < pieces.Length; i += 3)
        {
            System.Numerics.Vector3 facing = FindFacing(pieces[i].Position, pieces[i + 1].Position, pieces[i + 2].Position);
            for (int corner = i; corner < i + 3; corner++)
            {
                lights[corner] = _probe is not null && _probe.TryFindPlace(pieces[corner].Position, facing, out System.Numerics.Vector2 at, out int page)
                    ? new System.Numerics.Vector3(at.X, at.Y, page)
                    : new System.Numerics.Vector3(0, 0, -1);
            }
        }
    }

    /// <summary>The way a triangle faces, by the order of its corners.</summary>
    private static System.Numerics.Vector3 FindFacing(System.Numerics.Vector3 first, System.Numerics.Vector3 second, System.Numerics.Vector3 third)
    {
        System.Numerics.Vector3 cross = System.Numerics.Vector3.Cross(second - first, third - first);
        return cross.LengthSquared() > 1e-16f ? System.Numerics.Vector3.Normalize(cross) : System.Numerics.Vector3.UnitY;
    }

    /// <summary>Adds one decal's pieces of surface to those that are drawn the way it is.</summary>
    /// <param name="strength">How strongly it shows now, from 0 to 1.</param>
    /// <param name="lights">Where each corner is on the level's baked light: see <see cref="FindDecalLights"/>.</param>
    /// <param name="shade">
    /// One reading of the baked light where it lies. One that paints over a surface is tinted by it, if it is
    /// not wholly on one image of that light, as one on scenery is not.
    /// </param>
    private void AddDecal(
        in DecalLook look, float strength, ReadOnlySpan<SurfaceCorner> pieces, ReadOnlySpan<System.Numerics.Vector3> lights, System.Numerics.Vector3 shade)
    {
        if (strength <= 0 || pieces.IsEmpty)
        {
            return;
        }

        // In the level's baked light pixel by pixel, if it paints over a surface and every corner of it is on the one image of that light.
        bool paintsOver = look.Tag.FramebufferBlendFunction == DecalBlend.AlphaBlend;
        int page = paintsOver && lights.Length == pieces.Length ? (int)lights[0].Z : -1;
        for (int i = 1; i < lights.Length && page >= 0; i++)
        {
            page = (int)lights[i].Z == page ? page : -1;
        }

        page = FindLightPage(page) is null ? -1 : page;
        BitmapTag? map = look.Tag.Map is { Slot.State: TagState.Loaded, Tag: BitmapTag { Width: > 0, Height: > 0 } image }
            && image.FindDataProblem() is null ? image : null;
        if (!_decalBatches.TryGetValue((map, look.Tag.FramebufferBlendFunction, page), out DecalBatch? batch))
        {
            _decalBatches.Add((map, look.Tag.FramebufferBlendFunction, page), batch = new DecalBatch());
        }

        if (batch.Count + pieces.Length > batch.Vertices.Length)
        {
            Array.Resize(ref batch.Vertices, Math.Max(batch.Vertices.Length * 2, batch.Count + pieces.Length));
        }

        // The image's colors are already scaled by how solid it is, so the tint is scaled by the strength to match.
        System.Numerics.Vector3 tint = (paintsOver && page < 0 ? look.Color * shade : look.Color) * strength;
        var color = new Color(tint.X, tint.Y, tint.Z, strength);
        int first = batch.Count;
        for (int i = 0; i + 2 < pieces.Length; i += 3)
        {
            System.Numerics.Vector3 facing = FindFacing(pieces[i].Position, pieces[i + 1].Position, pieces[i + 2].Position);
            for (int corner = i; corner < i + 3; corner++)
            {
                batch.Vertices[batch.Count++] = new DecalVertex(
                    pieces[corner].Position, facing, color, new Vector2(0.5f + pieces[corner].Place.X * 0.5f, 0.5f - pieces[corner].Place.Y * 0.5f),
                    page >= 0 ? new Vector2(lights[corner].X, lights[corner].Y) : Vector2.Zero);
            }
        }

        if (paintsOver && (_viewLightCount > 0 || _casterCount > 0) && _litDecals.Count < MostLitDecals)
        {
            _litDecals.Add((batch, map, page, first, batch.Count - first, pieces[0].Position, look.Radius * 1.5f));
        }
    }

    /// <summary>
    /// Finds the surfaces under each decal that was placed in the level by hand. One faces
    /// along its rotation and lies the way its roll turns it: nothing about where it goes
    /// is left to chance. Its size and tint are still picked from its tag's ranges, by its
    /// number in the level, so two of a kind differ and each is always the same.
    /// </summary>
    private void LayPlaced(ScenarioTag scenario, SurfaceCatcher catcher)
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
        if (ReferenceEquals(_placedOf, scenario) && ReferenceEquals(_placedOn, catcher) && _placedTags == key && ReferenceEquals(_placedLitBy, _probe))
        {
            return;
        }

        (_placedOf, _placedOn, _placedTags, _placedLitBy) = (scenario, catcher, key, _probe);
        _placedDecals.Clear();
        _placedCorners.Clear();
        _placedLights.Clear();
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
                _placedDecals.Add((i, look, before, _placedCorners.Count - before, placed.Position,
                    FindDecalShade(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_placedCorners)[before..])));
                System.Runtime.InteropServices.CollectionsMarshal.SetCount(_placedLights, _placedCorners.Count);
                FindDecalLights(
                    System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_placedCorners)[before..],
                    System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_placedLights)[before..]);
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
    private void Lay(int place, in DecalData decal, DecalTag tag, SurfaceCatcher catcher)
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
            ref SurfaceCorner[]? pieces = ref _decalPieces[place * DecalTag.MaxChain + link];
            if (pieces is null || pieces.Length < count)
            {
                pieces = new SurfaceCorner[Math.Max(count, 12)];
            }

            _decalCorners.CopyTo(0, pieces, 0, count);
            _decalPieceCounts[place * DecalTag.MaxChain + link] = count;
            ref System.Numerics.Vector3[]? lights = ref _decalLights[place * DecalTag.MaxChain + link];
            if (lights is null || lights.Length < count)
            {
                lights = new System.Numerics.Vector3[Math.Max(count, 12)];
            }

            FindDecalLights(pieces.AsSpan(0, count), lights.AsSpan(0, count));
            laid.Reach = MathF.Max(laid.Reach, look.Radius * 1.5f);
            if (link == 0)
            {
                laid.Shade = FindDecalShade(pieces.AsSpan(0, count));
            }
        }
    }

    /// <summary>Draws one decal flat on whatever is there, as big and as strong as its tag ever makes it. For an editor to show one.</summary>
    /// <param name="sprites">Not begun yet. It is ended again here.</param>
    public void DrawFlat(SpriteBatch sprites, DecalTag decal, Rectangle place)
    {
        BlendState blend = decal.FramebufferBlendFunction switch
        {
            DecalBlend.Multiply => DecalMultiply,
            DecalBlend.Add => DecalAdd,
            _ => BlendState.AlphaBlend,
        };
        BitmapTag? map = decal.Map is { Slot.State: TagState.Loaded, Tag: BitmapTag { Width: > 0, Height: > 0 } image }
            && image.FindDataProblem() is null ? image : null;
        float strength = decal.Intensity.Max;
        TagColor color = decal.ColorUpperBounds;
        sprites.Begin(blendState: blend, samplerState: SamplerState.LinearClamp);
        sprites.Draw(map is null ? GetBlot() : GetDecalTexture(map), place,
            new Color(color.Red * strength, color.Green * strength, color.Blue * strength, strength));
        sprites.End();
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
        _decalLitEffect?.Dispose();
    }
}
