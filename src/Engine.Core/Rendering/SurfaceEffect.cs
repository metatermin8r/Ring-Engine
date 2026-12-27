using Engine.Core.Tags;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Engine.Core.Rendering;

/// <summary>Which kind of surface a <see cref="SurfaceEffect"/> draws, which is which corners it is given.</summary>
internal enum SurfaceKind
{
    /// <summary>A surface with a facing at each corner, lit by lights.</summary>
    Still,

    /// <summary>The same, with corners moved by bones.</summary>
    Skinned,

    /// <summary>A level's surface with baked light: two images, and no lights.</summary>
    Lit,

    /// <summary>Something with a tint at each corner and no light on it: a decal.</summary>
    Painted,

    /// <summary>A decal on a level's own surface, in the baked light of each pixel it covers.</summary>
    PaintedLit,
}

/// <summary>
/// Draws surfaces with the engine's own shader, <c>Surface.fx</c>. It stands where three
/// of MonoGame's effects stood, and is set up the way they were: say what the surface
/// is like and where it goes, then call <see cref="Apply"/> before drawing. What it adds
/// is fog as Halo has it, worked out at every pixel.
/// </summary>
/// <remarks>Only what has changed since the last <see cref="Apply"/> is sent to the graphics card.</remarks>
internal sealed class SurfaceEffect : IDisposable
{
    /// <summary>How many lights fall on a surface. MonoGame's effects had the same.</summary>
    public const int Lights = 3;

    /// <summary>How many fog planes are drawn at once: the nearest to the camera. Halo lets a place see one.</summary>
    public const int Planes = 2;

    [Flags]
    private enum Changed
    {
        None = 0,
        Place = 1 << 0,
        View = 1 << 1,
        Look = 1 << 2,
        Lights = 1 << 3,
        Fog = 1 << 4,
        Planes = 1 << 5,
        Bones = 1 << 6,
        Images = 1 << 7,
        All = (1 << 8) - 1,
    }

    private readonly Effect _shader;
    private readonly EffectPass _pass;
    private readonly Vector3[] _lightToward = new Vector3[Lights];
    private readonly Vector3[] _lightColor = new Vector3[Lights];
    private readonly Vector4[] _planeColorSent = new Vector4[Planes];
    private FogPlanes? _planes;
    private readonly Texture2D _white;
    private Changed _changed = Changed.All;
    private Matrix _world = Matrix.Identity;
    private Matrix _view = Matrix.Identity;
    private Matrix _projection = Matrix.Identity;
    private Vector3 _diffuse = Vector3.One;
    private Vector3 _emissive;
    private Vector3 _ambient;
    private float _alpha = 1;
    private SkyFog _fog;
    private Vector3 _fogColor;
    private Vector3? _fadeTo;
    private Texture2D? _texture;
    private Texture2D? _light;
    private Matrix[]? _bones;

    /// <param name="bytes">The compiled shader. Each effect has a copy of its own, since each is set up differently.</param>
    /// <param name="white">An image that is white all over, for a surface with none.</param>
    public SurfaceEffect(GraphicsDevice device, byte[] bytes, SurfaceKind kind, Texture2D white)
    {
        _shader = new Effect(device, bytes);
        _shader.CurrentTechnique = _shader.Techniques[kind.ToString()];
        _pass = _shader.CurrentTechnique.Passes[0];
        _white = white;
        Kind = kind;
    }

    public SurfaceKind Kind { get; }

    /// <summary>Where the surface's own origin goes.</summary>
    public Matrix World
    {
        get => _world;
        set => (_world, _changed) = (value, _changed | Changed.Place);
    }

    public Matrix View
    {
        get => _view;
        set => (_view, _changed) = (value, _changed | Changed.View);
    }

    public Matrix Projection
    {
        get => _projection;
        set => (_projection, _changed) = (value, _changed | Changed.View);
    }

    /// <summary>The surface's own color, which its image is tinted by.</summary>
    public Vector3 DiffuseColor
    {
        get => _diffuse;
        set => (_diffuse, _changed) = (value, _changed | Changed.Look);
    }

    /// <summary>Light the surface gives off, whatever falls on it.</summary>
    public Vector3 EmissiveColor
    {
        get => _emissive;
        set => (_emissive, _changed) = (value, _changed | Changed.Look);
    }

    /// <summary>The light that falls on it from every side.</summary>
    public Vector3 AmbientLightColor
    {
        get => _ambient;
        set => (_ambient, _changed) = (value, _changed | Changed.Look);
    }

    /// <summary>How solid it is: 1 hides what is behind it.</summary>
    public float Alpha
    {
        get => _alpha;
        set => (_alpha, _changed) = (value, _changed | Changed.Look);
    }

    /// <summary>Its image, or null for none.</summary>
    public Texture2D? Texture
    {
        get => _texture;
        set => (_texture, _changed) = (value, _changed | Changed.Images);
    }

    /// <summary>For a level's surface: the image of its baked light.</summary>
    public Texture2D? LightTexture
    {
        get => _light;
        set => (_light, _changed) = (value, _changed | Changed.Images);
    }

    /// <summary>
    /// What fog fades this to, where that is not the fog's own color. Something added to the picture, as a
    /// glow is, fades to black, and something that only darkens what is under it fades to white: either way,
    /// to nothing. Null for the fog's own color.
    /// </summary>
    public Vector3? FadeTo
    {
        get => _fadeTo;
        set => (_fadeTo, _changed) = (value, _changed | Changed.Fog | Changed.Planes);
    }

    /// <summary>Sets one of the lights that fall on the surface.</summary>
    /// <param name="toward">A line toward the light.</param>
    public void SetLight(int index, Vector3 toward, Vector3 color)
    {
        (_lightToward[index], _lightColor[index]) = (toward, color);
        _changed |= Changed.Lights;
    }

    /// <summary>Turns one of the lights off.</summary>
    public void ClearLight(int index) => SetLight(index, Vector3.UnitY, Vector3.Zero);

    /// <summary>The fog of the air, for everything drawn from here on.</summary>
    /// <param name="color">What a thing fades to as the fog hides it: the fog's own color for most.</param>
    public void SetFog(in SkyFog fog, Vector3 color)
    {
        (_fog, _fogColor) = (fog, color);
        _changed |= Changed.Fog;
    }

    /// <summary>The fog planes that what is drawn is seen through. They are kept, not copied: call this again when they change.</summary>
    public void SetFogPlanes(FogPlanes planes)
    {
        _planes = planes;
        _changed |= Changed.Planes;
    }

    /// <summary>Where each bone has taken what it carries. The array is kept, not copied: call this again when it changes.</summary>
    public void SetBoneTransforms(Matrix[] bones)
    {
        _bones = bones;
        _changed |= Changed.Bones;
    }

    /// <summary>Sends what has changed to the graphics card, and makes this what the next thing is drawn with.</summary>
    public void Apply()
    {
        EffectParameterCollection set = _shader.Parameters;
        if ((_changed & Changed.Place) != 0)
        {
            set["World"]?.SetValue(_world);

            // A facing is turned as a corner is, but not stretched as one is.
            set["WorldFacing"]?.SetValue(Matrix.Transpose(Matrix.Invert(_world)));
        }

        if ((_changed & Changed.View) != 0)
        {
            set["ViewProjection"]?.SetValue(_view * _projection);
            set["Eye"]?.SetValue(Matrix.Invert(_view).Translation);
        }

        if ((_changed & Changed.Look) != 0)
        {
            // As MonoGame's effects had it: the color is scaled by how solid the surface is before it is blended.
            set["Diffuse"]?.SetValue(new Vector4(_diffuse * _alpha, _alpha));
            set["Emissive"]?.SetValue((_emissive + _ambient * _diffuse) * _alpha);
        }

        if ((_changed & Changed.Lights) != 0)
        {
            set["LightToward"]?.SetValue(_lightToward);
            set["LightColor"]?.SetValue(_lightColor);
        }

        if ((_changed & Changed.Fog) != 0)
        {
            set["Fog"]?.SetValue((Vector3)_fog.Line);
            set["FogColor"]?.SetValue(_fadeTo ?? _fogColor);
        }

        if ((_changed & Changed.Planes) != 0)
        {
            (_planes ?? FogPlanes.None).Send(_shader, _fadeTo, _planeColorSent);
        }

        if ((_changed & Changed.Bones) != 0 && _bones is not null)
        {
            set["Bones"]?.SetValue(_bones);
        }

        if ((_changed & Changed.Images) != 0)
        {
            set["Texture"]?.SetValue(_texture ?? _white);
            set["Light"]?.SetValue(_light ?? _white);
        }

        _changed = Changed.None;
        _pass.Apply();
    }

    public void Dispose() => _shader.Dispose();
}
