// Adds the light of up to four lights to something that has already been drawn.
//
// The level and everything in it are first drawn without them. Then whatever a light
// reaches is drawn again with this, added on top: its own color times the light that
// falls on it. So with no lights about, nothing changes.
//
// A spot can be stopped by what is in its way. What it sees is first drawn into a square
// of an image, which keeps how far along the beam each thing is. A place further along
// than what the image holds is behind something, and gets none of that light.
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

#define MAX_LIGHTS 4
#define MAX_BONES 72

float4x4 World;
float4x4 ViewProjection;

// The surface's own color, which its image is tinted by.
float3 Albedo;

// 1 for something seen from both sides, such as a pane of glass: light on its far side shows as well.
float TwoSided;

// Where the camera is.
float3 Eye;

#include "Fog.fxh"

// For each light: where it is and one over how far it reaches, its color, which way a spot points,
// and the cosines of the angles where a spot's light ends and where it is full.
float4 LightPlace[MAX_LIGHTS];
float4 LightColor[MAX_LIGHTS];
float4 LightAim[MAX_LIGHTS];
float4 LightCone[MAX_LIGHTS];

// For a spot with a pattern in its beam: lines to its right and upward, each shortened so that the
// pattern's edge is where the spot's light ends. The fourth number is 1 if it has a pattern.
float4 LightSide[MAX_LIGHTS];
float4 LightRise[MAX_LIGHTS];

// For a light that is stopped by what is in its way: where its square is in the image of depths,
// as the middle and half the size. All nothing for a light that is not.
float4 LightShadow[MAX_LIGHTS];

// The image's width and height in pixels, and how much further along the beam than what the image
// holds a place must be to count as behind it.
float2 ShadowImageSize;
float ShadowBias;

Texture2D LightDepths;
sampler2D LightDepthSampler = sampler_state
{
    Texture = <LightDepths>;
    AddressU = Clamp;
    AddressV = Clamp;
    MinFilter = Point;
    MagFilter = Point;
    MipFilter = None;
};

float4x3 Bones[MAX_BONES];

Texture2D Texture;
sampler2D TextureSampler = sampler_state
{
    Texture = <Texture>;
};

// The pattern in each light's beam. One with none is given a white image.
#define GEL(name) \
    Texture2D name; \
    sampler2D name##Sampler = sampler_state \
    { \
        Texture = <name>; \
        AddressU = Clamp; \
        AddressV = Clamp; \
        MinFilter = Linear; \
        MagFilter = Linear; \
    };

GEL(Gel0)
GEL(Gel1)
GEL(Gel2)
GEL(Gel3)

struct StillVertex
{
    float4 Position : POSITION0;
    float3 Normal : NORMAL0;
    float2 Coordinate : TEXCOORD0;
};

struct PaintedVertex
{
    float4 Position : POSITION0;
    float3 Normal : NORMAL0;
    float4 Tint : COLOR0;
    float2 Coordinate : TEXCOORD0;
};

struct SkinnedVertex
{
    float4 Position : POSITION0;
    float3 Normal : NORMAL0;
    float2 Coordinate : TEXCOORD0;
    int4 Indices : BLENDINDICES0;
    float4 Weights : BLENDWEIGHT0;
};

struct Pixel
{
    float4 Position : SV_POSITION;
    float2 Coordinate : TEXCOORD0;
    float3 Place : TEXCOORD1;
    float3 Normal : TEXCOORD2;
    float3 Tint : TEXCOORD3;
};

Pixel Place(float4 position, float3 normal, float2 coordinate)
{
    Pixel output;
    output.Tint = 1;
    float4 place = mul(position, World);
    output.Position = mul(place, ViewProjection);
    output.Coordinate = coordinate;
    output.Place = place.xyz;
    output.Normal = mul(normal, (float3x3)World);
    return output;
}

Pixel StillVS(StillVertex input)
{
    return Place(input.Position, input.Normal, input.Coordinate);
}

// For what is painted on a surface, each corner with a tint of its own.
Pixel PaintedVS(PaintedVertex input)
{
    Pixel output = Place(input.Position, input.Normal, input.Coordinate);
    output.Tint = input.Tint.rgb;
    return output;
}

Pixel SkinnedVS(SkinnedVertex input)
{
    float4x3 skinning = 0;
    for (int i = 0; i < 4; i++)
    {
        skinning += Bones[input.Indices[i]] * input.Weights[i];
    }

    float4 position = float4(mul(input.Position, skinning), 1);
    return Place(position, mul(input.Normal, (float3x3)skinning), input.Coordinate);
}

// 1 if nothing the image holds at a pixel is nearer the light than a depth: the light gets that far.
float Arrives(float2 at, float depth)
{
    float2 kept = tex2Dlod(LightDepthSampler, float4(at, 0, 0)).rg;
    return step(depth, kept.r + kept.g / 255 + ShadowBias * (depth + 0.1));
}

// What one light adds at a place.
float3 Shine(int i, sampler2D gel, float3 place, float3 normal)
{
    float3 toLight = LightPlace[i].xyz - place;
    float far = length(toLight);
    float3 way = toLight / max(far, 0.0001);

    // Full at the light and none at its radius, falling away gently at first.
    float near = saturate(1 - far * LightPlace[i].w);

    // A spot is full inside one angle and gone outside another. A light that shines every way has both set wide.
    float along = dot(-way, LightAim[i].xyz);
    float cone = smoothstep(LightCone[i].x, LightCone[i].y, along);

    // Something seen from both sides is lit from either.
    float facing = dot(normal, way);
    facing = lerp(saturate(facing), abs(facing), TwoSided);

    // The pattern is spread across the beam, its middle where the spot points.
    float2 across = float2(dot(-way, LightSide[i].xyz), -dot(-way, LightRise[i].xyz)) / max(along, 0.0001);
    float3 pattern = lerp(float3(1, 1, 1), tex2D(gel, across * 0.5 + 0.5).rgb, LightSide[i].w);
    float much = near * near * facing * cone;

    // Only for a light that can be stopped, and only where it would otherwise fall, is the image looked at.
    if (LightShadow[i].z > 0 && much > 0)
    {
        // How far along the beam the place is, as a share of how far the light reaches.
        float depth = along * far * LightPlace[i].w;

        // The four pixels round the place, blended, so that a shadow's edge is soft.
        float2 pixel = (LightShadow[i].xy + across * LightShadow[i].zw) * ShadowImageSize - 0.5;
        float2 whole = floor(pixel);
        float2 share = pixel - whole;
        float2 first = (whole + 0.5) / ShadowImageSize;
        float2 next = 1 / ShadowImageSize;
        much *= lerp(
            lerp(Arrives(first, depth), Arrives(first + float2(next.x, 0), depth), share.x),
            lerp(Arrives(first + float2(0, next.y), depth), Arrives(first + next, depth), share.x),
            share.y);
    }

    return LightColor[i].rgb * pattern * much;
}

float4 LitPS(Pixel input) : COLOR
{
    float3 surface = tex2D(TextureSampler, input.Coordinate).rgb * Albedo * input.Tint;
    float3 normal = normalize(input.Normal);
    float3 sum = Shine(0, Gel0Sampler, input.Place, normal)
        + Shine(1, Gel1Sampler, input.Place, normal)
        + Shine(2, Gel2Sampler, input.Place, normal)
        + Shine(3, Gel3Sampler, input.Place, normal);

    // As much of the light shows as the fog leaves clear.
    return float4(surface * sum * Clear(input.Place), 1);
}

technique Still
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL StillVS();
        PixelShader = compile PS_SHADERMODEL LitPS();
    }
}

technique Painted
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL PaintedVS();
        PixelShader = compile PS_SHADERMODEL LitPS();
    }
}

technique Skinned
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL SkinnedVS();
        PixelShader = compile PS_SHADERMODEL LitPS();
    }
}
