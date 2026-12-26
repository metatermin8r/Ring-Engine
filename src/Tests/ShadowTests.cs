using System.Numerics;
using Engine.Core.Rendering;
using Engine.Core.Tags;

namespace Tests;

/// <summary>
/// Where the shadow of something that moves is laid: on the surfaces behind it, seen
/// from its light, cut to the box the shadow is cast in. Drawing it needs a graphics
/// card, so only the cutting is tested here.
/// </summary>
public sealed class ShadowTests
{
    /// <summary>A floor 20 m square at height 0, facing up, and a wall 4 m high along its north edge, facing south.</summary>
    private static ShadowCatcher MakeRoom(int floorOwner = -1)
    {
        List<Vector3> corners =
        [
            new(-10, 0, -10), new(-10, 0, 10), new(10, 0, 10), new(-10, 0, -10), new(10, 0, 10), new(10, 0, -10),
            new(-10, 0, -10), new(10, 0, -10), new(10, 4, -10), new(-10, 0, -10), new(10, 4, -10), new(-10, 4, -10),
        ];
        return new ShadowCatcher(corners, [floorOwner, floorOwner, -1, -1]);
    }

    private static List<ShadowCorner> Catch(ShadowCatcher catcher, Vector3 center, Vector3 toward, float half = 1, int owner = -1)
    {
        Vector3 helper = MathF.Abs(toward.Y) < 0.99f ? Vector3.UnitY : Vector3.UnitX;
        Vector3 across = Vector3.Normalize(Vector3.Cross(helper, toward));
        var corners = new List<ShadowCorner>();
        catcher.Catch(center, across, Vector3.Cross(toward, across), toward, half, near: -0.2f * half, full: 2 * half, far: 5 * half, strength: 0.5f, owner, corners);
        return corners;
    }

    [Fact]
    public void AShadowCastStraightDown_LiesOnTheFloorUnderItsCaster_AndNowhereElse()
    {
        // Something a meter across, a meter above the middle of the floor, lit from straight above.
        List<ShadowCorner> corners = Catch(MakeRoom(), new Vector3(0, 1, 0), Vector3.UnitY);
        Assert.NotEmpty(corners);
        Assert.Equal(0, corners.Count % 3);
        Assert.All(corners, corner =>
        {
            Assert.Equal(0, corner.Position.Y, 4);
            Assert.True(MathF.Abs(corner.Position.X) <= 1.001f && MathF.Abs(corner.Position.Z) <= 1.001f, $"A corner is outside the caster's box, at {corner.Position}.");
            Assert.True(MathF.Abs(corner.Place.X) <= 1.001f && MathF.Abs(corner.Place.Y) <= 1.001f, $"A corner is off the outline, at {corner.Place}.");
            Assert.Equal(0.5f, corner.Strength, 4);
        });

        // The pieces cover the two-meter square under it exactly once.
        float area = 0;
        for (int i = 0; i < corners.Count; i += 3)
        {
            area += Vector3.Cross(corners[i + 1].Position - corners[i].Position, corners[i + 2].Position - corners[i].Position).Length() * 0.5f;
        }

        Assert.Equal(4, area, 3);
    }

    [Fact]
    public void AShadow_FadesWithDistanceFromItsCaster_AndIsGoneBeyondItsReach()
    {
        // Full strength to two widths past the middle, and nothing at five.
        ShadowCatcher room = MakeRoom();
        Assert.All(Catch(room, new Vector3(0, 1.9f, 0), Vector3.UnitY), corner => Assert.Equal(0.5f, corner.Strength, 4));
        Assert.All(Catch(room, new Vector3(0, 3.5f, 0), Vector3.UnitY), corner => Assert.Equal(0.25f, corner.Strength, 3));
        Assert.Empty(Catch(room, new Vector3(0, 5.5f, 0), Vector3.UnitY));

        // Nothing lands on a surface between the caster and its light: here the floor, lit from below.
        Assert.Empty(Catch(room, new Vector3(0, 1, 0), -Vector3.UnitY));
    }

    [Fact]
    public void AShadowCastSideways_ClimbsTheWallBehindItsCaster()
    {
        // Lit from the south and a little above, by the north wall: the shadow runs across the floor and up the wall.
        Vector3 toward = Vector3.Normalize(new Vector3(0, 0.5f, 1));
        List<ShadowCorner> corners = Catch(MakeRoom(), new Vector3(0, 1, -8.5f), toward);
        Assert.Contains(corners, corner => corner.Position.Y > 0.5f && MathF.Abs(corner.Position.Z + 10) < 0.001f);
        Assert.Contains(corners, corner => MathF.Abs(corner.Position.Y) < 0.001f && corner.Position.Z > -9.9f);

        // Where a corner is across the outline is where a line from it toward the light passes the caster's middle.
        Vector3 across = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, toward));
        Assert.All(corners, corner => Assert.Equal(Vector3.Dot(corner.Position - new Vector3(0, 1, -8.5f), across), corner.Place.X, 3));
    }

    [Fact]
    public void SceneryThatCastsAShadow_DoesNotShadeItself()
    {
        // The floor is scenery number 7. Its own shadow is not laid on it, and anything else's is.
        ShadowCatcher room = MakeRoom(floorOwner: 7);
        Assert.Empty(Catch(room, new Vector3(0, 1, 0), Vector3.UnitY, owner: 7));
        Assert.NotEmpty(Catch(room, new Vector3(0, 1, 0), Vector3.UnitY, owner: 3));
        Assert.NotEmpty(Catch(room, new Vector3(0, 1, 0), Vector3.UnitY));
    }

    private static List<ShadowCorner> CatchMoved(ShadowCatcher catcher, Matrix4x4 place, Vector3 center, Vector3 toward, float half = 1)
    {
        Vector3 helper = MathF.Abs(toward.Y) < 0.99f ? Vector3.UnitY : Vector3.UnitX;
        Vector3 across = Vector3.Normalize(Vector3.Cross(helper, toward));
        var corners = new List<ShadowCorner>();
        catcher.CatchMoved(place, center, across, Vector3.Cross(toward, across), toward, half, near: -0.2f * half, full: 2 * half, far: 5 * half, strength: 0.5f, corners);
        return corners;
    }

    private static float FindArea(List<ShadowCorner> corners)
    {
        float area = 0;
        for (int i = 0; i < corners.Count; i += 3)
        {
            area += Vector3.Cross(corners[i + 1].Position - corners[i].Position, corners[i + 2].Position - corners[i].Position).Length() * 0.5f;
        }

        return area;
    }

    [Fact]
    public void ASurfaceThatHasBeenCarriedSomewhere_TakesAShadowWhereItIsNow()
    {
        // The room's floor is a lift's deck, as its model was made. The lift has turned a quarter and stands 30 m east and 5 m up.
        Matrix4x4 place = Matrix4x4.CreateRotationY(MathF.PI / 2) * Matrix4x4.CreateTranslation(30, 5, 0);
        List<ShadowCorner> corners = CatchMoved(MakeRoom(), place, new Vector3(30, 6, 0), Vector3.UnitY);
        Assert.NotEmpty(corners);
        Assert.All(corners, corner =>
        {
            Assert.Equal(5, corner.Position.Y, 4);
            Assert.True(MathF.Abs(corner.Position.X - 30) <= 1.001f && MathF.Abs(corner.Position.Z) <= 1.001f, $"A corner is outside the caster's box, at {corner.Position}.");
            Assert.True(MathF.Abs(corner.Place.X) <= 1.001f && MathF.Abs(corner.Place.Y) <= 1.001f, $"A corner is off the outline, at {corner.Place}.");
        });
        Assert.Equal(4, FindArea(corners), 3);

        // Where the deck was made, there is nothing to take one.
        Assert.Empty(CatchMoved(MakeRoom(), place, new Vector3(0, 1, 0), Vector3.UnitY));

        // The same as if the surfaces had been made where the lift now is.
        Assert.Equal(FindArea(Catch(MakeRoom(), new Vector3(3, 1, -2), Vector3.Normalize(new Vector3(0.3f, 1, 0.2f)))),
            FindArea(CatchMoved(MakeRoom(), Matrix4x4.Identity, new Vector3(3, 1, -2), Vector3.Normalize(new Vector3(0.3f, 1, 0.2f)))), 4);
    }

    [Fact]
    public void ASurfaceTippedOnItsSide_TakesAShadowFromTheSideItNowFaces()
    {
        // The floor is tipped up to face east. Light from the east throws a shadow on it. Light from above does not: it is edge on.
        Matrix4x4 place = Matrix4x4.CreateRotationZ(-MathF.PI / 2);
        List<ShadowCorner> corners = CatchMoved(MakeRoom(), place, new Vector3(1, 0, 0), Vector3.UnitX);
        Assert.NotEmpty(corners);
        Assert.All(corners, corner => Assert.Equal(0, corner.Position.X, 4));
        Assert.DoesNotContain(CatchMoved(MakeRoom(), place, new Vector3(0.5f, 1, 0), Vector3.UnitY), corner => MathF.Abs(corner.Position.X) < 0.001f && corner.Position.Y < -0.01f);

        // A bone that mirrors what it carries still shows its lit side to the light.
        Assert.NotEmpty(CatchMoved(MakeRoom(), Matrix4x4.CreateScale(-1, 1, 1), new Vector3(0, 1, 0), Vector3.UnitY));
        Assert.Empty(CatchMoved(MakeRoom(), Matrix4x4.CreateScale(-1, 1, 1), new Vector3(0, -1, 0), -Vector3.UnitY));
    }

    [Fact]
    public void AMachineMadeOfParts_KeepsItsSurfacesByTheBoneThatCarriesThem()
    {
        var library = new TagLibrary(Path.Combine(Repository.Root, "tags"), TagTypes.Engine);
        var walker = (ModelTag)library.Load("objects/machines/walker/walker.model")!.Tag;
        ShadowCatcher?[] surfaces = ShadowCatcher.ForModel(walker);

        // A hull and four legs of three bones, each bone with surfaces of its own.
        Assert.Equal(walker.Nodes.Count, surfaces.Length);
        Assert.Equal(13, surfaces.Length);
        Assert.All(surfaces, one => Assert.False(one is null || one.IsEmpty));

        // Something a meter over the middle of its deck, lit from above, shades the hull and no leg. The deck has a rim a little higher than it.
        float top = float.MinValue;
        foreach (ModelVertex vertex in walker.Vertices)
        {
            top = MathF.Max(top, vertex.Position.Y);
        }

        var over = new Vector3(0, top + 1, 0);
        List<ShadowCorner> onHull = CatchMoved(surfaces[0]!, Matrix4x4.Identity, over, Vector3.UnitY, half: 0.5f);
        Assert.NotEmpty(onHull);
        // Its highest pieces lie on the deck. Any lower are on faces inside the hull, which the deck hides when it is drawn.
        float deck = onHull.Max(corner => corner.Position.Y);
        Assert.InRange(deck, top - 0.05f, top);
        for (int leg = 1; leg < surfaces.Length; leg++)
        {
            Assert.Empty(CatchMoved(surfaces[leg]!, Matrix4x4.Identity, over, Vector3.UnitY, half: 0.5f));
        }

        // The hull lifted two meters takes it two meters higher.
        List<ShadowCorner> lifted = CatchMoved(surfaces[0]!, Matrix4x4.CreateTranslation(0, 2, 0), over + new Vector3(0, 2, 0), Vector3.UnitY, half: 0.5f);
        Assert.Equal(deck + 2, lifted.Max(corner => corner.Position.Y), 3);
        Assert.Equal(onHull.Count, lifted.Count);

        // Something drawn as a plain box has one list, and its top takes a shadow.
        ShadowCatcher?[] box = ShadowCatcher.ForShape(ObjectShape.Box, new Vector3(2, 1, 2));
        Assert.Single(box);
        Assert.All(CatchMoved(box[0]!, Matrix4x4.Identity, new Vector3(0, 1.5f, 0), Vector3.UnitY, half: 0.4f), corner => Assert.Equal(0.5f, corner.Position.Y, 4));
        Assert.NotEmpty(CatchMoved(box[0]!, Matrix4x4.Identity, new Vector3(0, 1.5f, 0), Vector3.UnitY, half: 0.4f));
    }
}
