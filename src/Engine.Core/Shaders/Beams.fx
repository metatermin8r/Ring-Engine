// The beams of the sun, as Halo has them: the light of the sun itself, smeared outward
// across the picture from where the sun is.
//
// What is smeared is only as much of the sun as can be seen. A small image says how much
// that is at each place round it: the engine finds it by casting lines from the camera.
// So with a clear sky the smear is an even glow. Where a tower or a branch stands across
// the sun, the glow is broken into shafts, and with the sun wholly hidden there is none.
//
// After changing this file, run scripts/make-shaders.ps1 and commit what it writes.

#if OPENGL
#define SV_POSITION POSITION
#define VS_SHADERMODEL vs_3_0
#define PS_SHADERMODEL ps_3_0
#else
#define VS_SHADERMODEL vs_4_0_level_9_1
#define PS_SHADERMODEL ps_4_0_level_9_1
#endif

// How many places along the way to the sun are looked at for each pixel.
#define STEPS 24

// Where the sun is in the picture: across and up, each from -1 to 1 inside it.
float2 Sun;

// The picture's width over its height.
float Aspect;

// How big the sun's own light is, measured as up the picture is: its bright middle, the
// glow round it, and how far from its middle the small image reaches.
float3 Source;

// How far from the sun the beams reach, measured the same way.
float Reach;

float3 Tint;

// How much of the sun's light shows at each place round it: white for all, black for none.
Texture2D Mask;
sampler2D MaskSampler = sampler_state
{
    Texture = <Mask>;
    AddressU = Clamp;
    AddressV = Clamp;
    MinFilter = Linear;
    MagFilter = Linear;
};

struct Pixel
{
    float4 Position : SV_POSITION;
    float2 Spot : TEXCOORD0;
};

// The corners are given where they go in the picture, and nothing moves them.
Pixel BeamVS(float4 position : POSITION0)
{
    Pixel output;
    output.Position = position;
    output.Spot = position.xy;
    return output;
}

float4 BeamPS(Pixel input) : COLOR
{
    // From this pixel to the sun, measured so that a step across is as long as a step up.
    float2 toSun = (Sun - input.Spot) * float2(Aspect, 1);
    float far = length(toSun);

    // Only the end of that line near the sun has any of its light on it, so only that end is looked at.
    float end = min(1, Source.z / max(far, 0.0001));
    float sum = 0;
    for (int i = 0; i < STEPS; i++)
    {
        // How far short of the sun this place is, and which way from it.
        float2 from = -toSun * (end * (i + 0.5) / STEPS);
        float away = dot(from, from);
        float light = exp(-away / (Source.x * Source.x)) + 0.3 * exp(-away / (Source.y * Source.y));
        sum += light * tex2D(MaskSampler, from / Source.z * float2(0.5, -0.5) + 0.5).r;
    }

    // Less of it the further from the sun, and none past its reach.
    float fade = saturate(1 - far / Reach);
    return float4(Tint * (sum / STEPS * end * fade * fade), 1);
}

technique Beams
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL BeamVS();
        PixelShader = compile PS_SHADERMODEL BeamPS();
    }
}
