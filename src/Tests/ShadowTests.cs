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
    public void TheShadowShader_IsBuiltIntoTheEngine()
    {
        using Stream? shader = typeof(LevelRenderer).Assembly.GetManifestResourceStream("Shaders.Shadows");
        Assert.NotNull(shader);
        string folder = Path.Combine(Repository.Root, "src", "Engine.Core", "Shaders");
        Assert.True(File.Exists(Path.Combine(folder, "Shadows.fx")));
        Assert.Equal(new FileInfo(Path.Combine(folder, "Shadows.mgfxo")).Length, shader.Length);
    }
}
