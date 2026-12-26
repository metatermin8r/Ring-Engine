using System.Numerics;
using Engine.Core.Rendering;

namespace Tests;

/// <summary>
/// Shadows of things that move. Each caster is drawn from its light into a square of
/// an image, which keeps how far along the light's path each part of it is. Anything
/// further along is in its shadow. Drawing needs a graphics card, so what is tested
/// here is how a place is measured against a caster, which the shader then does for
/// every pixel.
/// </summary>
public sealed class ShadowTests
{
    /// <summary>Something 1 m in reach, 5 m up, lit from straight above.</summary>
    private static LevelRenderer.Caster Make(Vector3? toward = null)
    {
        Vector3 light = Vector3.Normalize(toward ?? Vector3.UnitY);
        Vector3 across = Vector3.Normalize(Vector3.Cross(MathF.Abs(light.Y) < 0.99f ? Vector3.UnitY : Vector3.UnitX, light));
        return new LevelRenderer.Caster
        {
            Center = new Vector3(0, 5, 0),
            Radius = 1,
            Strength = 0.5f,
            Toward = light,
            Across = across,
            Up = Vector3.Cross(light, across),
        };
    }

    private static float Measure(Microsoft.Xna.Framework.Vector4 line, Vector3 place) =>
        line.X * place.X + line.Y * place.Y + line.Z * place.Z + line.W;

    [Fact]
    public void HowFarAlongTheLightsPathAPlaceIs_RunsFromTheCastersNearSideToItsFar()
    {
        LevelRenderer.Caster caster = Make();
        Microsoft.Xna.Framework.Vector4 line = LevelRenderer.FindDepthLine(caster);

        // Its middle is halfway. All of it is between 0 and 1, with room to spare, since that is all the image can keep.
        Assert.Equal(0.5f, Measure(line, caster.Center), 5);
        Assert.InRange(Measure(line, caster.Center + Vector3.UnitY * caster.Radius), 0.01f, 0.2f);
        Assert.InRange(Measure(line, caster.Center - Vector3.UnitY * caster.Radius), 0.8f, 0.99f);

        // The ground under it is further along than any of it: that is what puts the ground in its shadow.
        Assert.True(Measure(line, new Vector3(0, 0, 0)) > 1);

        // Moving sideways changes nothing, and nor does where the caster is.
        Assert.Equal(Measure(line, new Vector3(0, 3, 0)), Measure(line, new Vector3(4, 3, -7)), 5);
        Assert.Equal(caster.Depth, caster.Radius * 1.1f + 0.05f, 5);
    }

    [Fact]
    public void WhereAPlaceIsAcrossACastersSquare_IsMeasuredFromItsMiddle()
    {
        LevelRenderer.Caster caster = Make();
        Microsoft.Xna.Framework.Vector4 side = LevelRenderer.FindSquareLine(caster, caster.Across);
        Microsoft.Xna.Framework.Vector4 rise = LevelRenderer.FindSquareLine(caster, caster.Up);
        Assert.Equal(0, Measure(side, caster.Center), 5);
        Assert.Equal(0, Measure(rise, caster.Center), 5);

        // As far out as the caster reaches is just inside the edge, so that the edge of its shape is always clear.
        Assert.InRange(Measure(side, caster.Center + caster.Across * caster.Radius), 0.9f, 0.99f);
        Assert.InRange(Measure(rise, caster.Center - caster.Up * caster.Radius), -0.99f, -0.9f);

        // How far along the light's path a place is makes no difference to where it is across the square.
        Assert.Equal(Measure(side, new Vector3(0.3f, 5, 0.2f)), Measure(side, new Vector3(0.3f, -40, 0.2f)), 5);
    }

    [Fact]
    public void ASlantedLight_MeasuresAlongItsOwnPath()
    {
        LevelRenderer.Caster caster = Make(new Vector3(1, 1, 0));
        Microsoft.Xna.Framework.Vector4 depth = LevelRenderer.FindDepthLine(caster);
        Microsoft.Xna.Framework.Vector4 side = LevelRenderer.FindSquareLine(caster, caster.Across);
        Microsoft.Xna.Framework.Vector4 rise = LevelRenderer.FindSquareLine(caster, caster.Up);

        // Where its shadow lands on the ground: down the light's path from its middle, not straight under it.
        Vector3 landed = caster.Center - caster.Toward * (5 * MathF.Sqrt(2));
        Assert.Equal(0, landed.Y, 4);
        Assert.Equal(-5, landed.X, 4);
        Assert.True(Measure(depth, landed) > 1);
        Assert.Equal(0, Measure(side, landed), 4);
        Assert.Equal(0, Measure(rise, landed), 4);

        // Straight under it is outside its square, so not in its shadow.
        float under = MathF.Max(MathF.Abs(Measure(side, new Vector3(0, 0, 0))), MathF.Abs(Measure(rise, new Vector3(0, 0, 0))));
        Assert.True(under > 1);
    }

    [Fact]
    public void AShadow_ReachesWhatIsBehindItsCaster_AndNotWhatIsInFrontOrFarOff()
    {
        LevelRenderer.Caster caster = Make();

        // Something small just under it, and the caster itself: a thing's shadow falls on its own far side.
        Assert.True(LevelRenderer.Reaches(caster, new Vector3(0, 3, 0), 0.5f));
        Assert.True(LevelRenderer.Reaches(caster, caster.Center, caster.Radius));

        // Above it, which is nearer the light. Far off to one side. And further below than a shadow carries.
        Assert.False(LevelRenderer.Reaches(caster, new Vector3(0, 9, 0), 0.5f));
        Assert.False(LevelRenderer.Reaches(caster, new Vector3(6, 3, 0), 0.5f));
        Assert.False(LevelRenderer.Reaches(caster, new Vector3(0, -6, 0), 0.5f));

        // Something big enough is reached from further off: the ground, which is one thing however far it runs.
        Assert.True(LevelRenderer.Reaches(caster, new Vector3(20, 0, 20), 40));
    }

    [Fact]
    public void EachCaster_HasASquareOfTheImageToItself_AndABigOneHasFourTimesTheRoom()
    {
        // Two big things among thirty small ones, the nearest first.
        var casters = new LevelRenderer.Caster[32];
        for (int i = 0; i < casters.Length; i++)
        {
            casters[i] = Make();
            casters[i].Radius = i is 3 or 9 ? 6 : 1;
            casters[i].Strength = i;
        }

        // A big one takes the room of four, so there is room for six fewer in all.
        int placed = LevelRenderer.PlaceCasters(casters, casters.Length);
        Assert.Equal(26, placed);
        Assert.Equal(Enumerable.Range(0, 26).Select(i => (float)i), casters.Take(placed).Select(caster => caster.Strength));
        Assert.Equal([3f, 9f], casters.Take(placed).Where(caster => caster.Squares == 2).Select(caster => caster.Strength));
        Assert.Equal(512, casters[3].Pixels);
        Assert.Equal(256, casters[0].Pixels);

        // No two share a small square, and all are inside the image: 8 across and 4 down.
        var taken = new HashSet<(int, int)>();
        foreach (LevelRenderer.Caster caster in casters.Take(placed))
        {
            for (int cell = 0; cell < caster.Squares * caster.Squares; cell++)
            {
                (int column, int row) = (caster.Column + cell % caster.Squares, caster.Row + cell / caster.Squares);
                Assert.InRange(column, 0, 7);
                Assert.InRange(row, 0, 3);
                Assert.True(taken.Add((column, row)), $"two casters share the square at {column}, {row}");
            }
        }

        // Where a square is in the image: its middle and half its size, each as a share of the image's.
        Microsoft.Xna.Framework.Vector4 square = LevelRenderer.FindSquare(casters[3]);
        Assert.Equal((casters[3].Column + 1) / 8f, square.X, 5);
        Assert.Equal((casters[3].Row + 1) / 4f, square.Y, 5);
        Assert.Equal((1 / 8f, 1 / 4f), (square.Z, square.W));
    }

    [Fact]
    public void OnlyAFewBigThings_GetABigSquare_AndTheRestGetASmallOne()
    {
        var casters = new LevelRenderer.Caster[10];
        for (int i = 0; i < casters.Length; i++)
        {
            casters[i] = Make();
            casters[i].Radius = 5;
        }

        Assert.Equal(10, LevelRenderer.PlaceCasters(casters, casters.Length));
        Assert.Equal(4, casters.Count(caster => caster.Squares == 2));
        Assert.All(casters.Take(4), caster => Assert.Equal(2, caster.Squares));
    }

    [Fact]
    public void TheSurfacesBehindACaster_AreFoundByTheBoxItsShadowIsCastThrough_LeavingOutItsOwn()
    {
        // A floor at height 0, which is the level's own, and a wall well away to one side, which is scenery number 7.
        List<Vector3> corners =
        [
            new(-10, 0, -10), new(-10, 0, 10), new(10, 0, 10), new(-10, 0, -10), new(10, 0, 10), new(10, 0, -10),
            new(30, 0, -1), new(30, 4, -1), new(30, 4, 1), new(30, 0, -1), new(30, 4, 1), new(30, 0, 1),
        ];
        var surfaces = new SurfaceCatcher(corners, [-1, -1, 7, 7]);
        var found = new List<Vector3>();
        surfaces.FindIn(new Vector3(-1, -1, -1), new Vector3(1, 3, 1), skip: -1, found);
        Assert.Equal(6, found.Count);
        Assert.All(found, corner => Assert.Equal(0, corner.Y));

        // A box that takes in both finds both. Scenery that casts a shadow leaves its own surfaces out, or it would stop its own shadow.
        found.Clear();
        surfaces.FindIn(new Vector3(-40, -1, -40), new Vector3(40, 5, 40), skip: -1, found);
        Assert.Equal(12, found.Count);
        found.Clear();
        surfaces.FindIn(new Vector3(-40, -1, -40), new Vector3(40, 5, 40), skip: 7, found);
        Assert.Equal(6, found.Count);
        Assert.All(found, corner => Assert.Equal(0, corner.Y));
    }

    [Fact]
    public void TheShadowShader_IsBuiltIntoTheEngine()
    {
        using Stream? shader = typeof(LevelRenderer).Assembly.GetManifestResourceStream("Shaders.Shadows");
        Assert.NotNull(shader);
        string folder = Path.Combine(Repository.Root, "src", "Engine.Core", "Shaders");
        Assert.True(File.Exists(Path.Combine(folder, "Shadows.fx")));
        Assert.Equal(new FileInfo(Path.Combine(folder, "Shadows.mgfxo")).Length, shader.Length);
    }
}
