// Draws every surface in a level: its walls and floors, and everything in it.
//
// It does what three of MonoGame's own effects did between them: a surface lit by up to
// three lights and the light from every side, a character whose corners are moved by
// bones, and a level's surface with baked light. What it adds is fog as Halo has it,
// worked out at every pixel: the fog of the air, which thickens with distance and stops
// at its maximum density, and fog under a plane, which thickens with how far the line
// of sight runs through it.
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

#define MAX_LIGHTS 3
#define MAX_BONES 72

float4x4 World;
float4x4 ViewProjection;

// Turns a surface's facing the way World turns its corners, whatever World does to its size.
float3x3 WorldFacing;

// Where the camera is.
float3 Eye;

// The surface's own color, already scaled by how solid it is, and how solid it is.
float4 Diffuse;

// The light it gives off, with the light that falls on it from every side.
float3 Emissive;

// For each light: a line toward it, and its color. One not in use is black.
float3 LightToward[MAX_LIGHTS];
float3 LightColor[MAX_LIGHTS];

#include "Fog.fxh"

float4x3 Bones[MAX_BONES];

Texture2D Texture;
sampler2D TextureSampler = sampler_state
{
    Texture = <Texture>;
};

// A level's baked light.
Texture2D Light;
sampler2D LightSampler = sampler_state
{
    Texture = <Light>;
    AddressU = Clamp;
    AddressV = Clamp;
    MinFilter = Linear;
    MagFilter = Linear;
};

struct StillVertex
{
    float4 Position : POSITION0;
    float3 Normal : NORMAL0;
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

struct LitVertex
{
    float4 Position : POSITION0;
    float2 Coordinate : TEXCOORD0;
    float2 LightCoordinate : TEXCOORD1;
};

struct PaintedVertex
{
    float4 Position : POSITION0;
    float4 Tint : COLOR0;
    float2 Coordinate : TEXCOORD0;
    float2 LightCoordinate : TEXCOORD1;
};

struct Pixel
{
    float4 Position : SV_POSITION;
    float2 Coordinate : TEXCOORD0;
    float3 Place : TEXCOORD1;
    float3 Normal : TEXCOORD2;
    float2 LightCoordinate : TEXCOORD3;
    float4 Tint : TEXCOORD4;
};

Pixel Place(float4 position, float3 normal, float2 coordinate)
{
    Pixel output;
    float4 place = mul(position, World);
    output.Position = mul(place, ViewProjection);
    output.Coordinate = coordinate;
    output.Place = place.xyz;
    output.Normal = mul(normal, WorldFacing);
    output.LightCoordinate = 0;
    output.Tint = 1;
    return output;
}

Pixel StillVS(StillVertex input)
{
    return Place(input.Position, input.Normal, input.Coordinate);
}

Pixel SkinnedVS(SkinnedVertex input)
{
    float4x3 skinning = 0;
    for (int i = 0; i < 4; i++)
    {
        skinning += Bones[input.Indices[i]] * input.Weights[i];
    }

    return Place(float4(mul(input.Position, skinning), 1), mul(input.Normal, (float3x3)skinning), input.Coordinate);
}

Pixel LitVS(LitVertex input)
{
    Pixel output = Place(input.Position, float3(0, 1, 0), input.Coordinate);
    output.LightCoordinate = input.LightCoordinate;
    return output;
}

Pixel PaintedVS(PaintedVertex input)
{
    Pixel output = Place(input.Position, float3(0, 1, 0), input.Coordinate);
    output.Tint = input.Tint;
    output.LightCoordinate = input.LightCoordinate;
    return output;
}

float4 ShadedPS(Pixel input) : COLOR
{
    float4 color = tex2D(TextureSampler, input.Coordinate);
    float3 normal = normalize(input.Normal);
    float3 light = 0;
    for (int i = 0; i < MAX_LIGHTS; i++)
    {
        light += saturate(dot(normal, LightToward[i])) * LightColor[i];
    }

    color.rgb *= light * Diffuse.rgb + Emissive;
    color.a *= Diffuse.a;
    return Hide(color, input.Place);
}

// One image times the other, times two, so that the baked light can brighten as well as darken.
float4 LitPS(Pixel input) : COLOR
{
    float4 color = tex2D(TextureSampler, input.Coordinate);
    color.rgb *= 2;
    color *= tex2D(LightSampler, input.LightCoordinate) * Diffuse;
    return Hide(color, input.Place);
}

// Something with no light on it and a tint at each corner: a decal.
float4 PaintedPS(Pixel input) : COLOR
{
    float4 color = tex2D(TextureSampler, input.Coordinate) * input.Tint * Diffuse;
    return Hide(color, input.Place);
}

// The same on a level's own surface: in the baked light of each pixel it covers, as the surface is.
float4 PaintedLitPS(Pixel input) : COLOR
{
    float4 color = tex2D(TextureSampler, input.Coordinate) * input.Tint * Diffuse;
    color.rgb *= 2 * tex2D(LightSampler, input.LightCoordinate).rgb;
    return Hide(color, input.Place);
}

technique Still
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL StillVS();
        PixelShader = compile PS_SHADERMODEL ShadedPS();
    }
}

technique Skinned
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL SkinnedVS();
        PixelShader = compile PS_SHADERMODEL ShadedPS();
    }
}

technique Lit
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL LitVS();
        PixelShader = compile PS_SHADERMODEL LitPS();
    }
}

technique Painted
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL PaintedVS();
        PixelShader = compile PS_SHADERMODEL PaintedPS();
    }
}

technique PaintedLit
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL PaintedVS();
        PixelShader = compile PS_SHADERMODEL PaintedLitPS();
    }
}
