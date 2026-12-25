using System.Numerics;
using Engine.Core.Rendering;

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
}
