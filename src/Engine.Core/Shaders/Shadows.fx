// Shadows cast by things that move, by comparing depths.
//
// Each thing that casts one is first drawn as seen from its light, into a square of its
// own in one image. What is kept there is not its color but how far each part of it is
// along the light's path. Then whatever its shadow might reach is drawn again with this:
// a place further along the light's path than what the image holds is behind the thing,
// and is darkened. So a shadow falls on whatever is behind its caster, characters and
// the caster itself included, and on nothing in front of it.
//
// A second image keeps, for each caster, the first surface behind it that never moves: a
// wall or a floor of the level, or scenery. A place further along than that is on the far
// side of the wall, and the shadow does not reach it.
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

#define MAX_CASTERS 8
#define MAX_BONES 72

// How far along the light's path the second image can keep a surface, counted in the depths the first image keeps.
// A shadow is gone well short of this.
#define BLOCK_RANGE 4.0

float4x4 World;
float4x4 ViewProjection;

// Where the camera is.
float3 Eye;

#include "Fog.fxh"

float4x3 Bones[MAX_BONES];

// For drawing a caster: a place times this, plus its fourth number, is how far along the
// light's path the place is, from 0 at the near side of the caster to 1 at its far side.
float4 CastDepth;

// For each caster whose shadow is taken. A place times the first three numbers, plus the fourth, gives:
// how far across its square the place is and how far up, each from -1 to 1, and how far along its light's path, as above.
float4 CasterSide[MAX_CASTERS];
float4 CasterRise[MAX_CASTERS];
float4 CasterAway[MAX_CASTERS];

// Where its square is in the image: its middle, and half its width and height.
float4 CasterSquare[MAX_CASTERS];

// How dark its shadow is, how far along the light's path it starts to fade, one over how far it takes to fade,
// and how big one pixel of its square is in the world.
float4 CasterShade[MAX_CASTERS];

// A line toward its light.
float4 CasterToward[MAX_CASTERS];

// The image's width and height in pixels, and how much further along than the caster a place must be to count as behind it.
float2 ImageSize;
float Bias;

// For drawing the surfaces behind a caster: where its square is in the image, as the middle and half the size.
float4 BlockSquare;

// How much further along than the first still surface behind its caster a place may be and still be on that
// surface: the surface is a little further along at one side of a pixel than at the other.
float BlockBias;

Texture2D Depths;
sampler2D DepthSampler = sampler_state
{
    Texture = <Depths>;
    AddressU = Clamp;
    AddressV = Clamp;
    MinFilter = Point;
    MagFilter = Point;
    MipFilter = None;
};

// The first surface behind each caster that never moves.
Texture2D Blocks;
sampler2D BlockSampler = sampler_state
{
    Texture = <Blocks>;
    AddressU = Clamp;
    AddressV = Clamp;
    MinFilter = Point;
    MagFilter = Point;
    MipFilter = None;
};

// For a decal: its image.
Texture2D Texture;
sampler2D TextureSampler = sampler_state
{
    Texture = <Texture>;
};

// For a decal on a level's own surface: the level's baked light, and 1 to say that the decal was drawn in it.
float PaintLit;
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

struct PaintedVertex
{
    float4 Position : POSITION0;
    float3 Normal : NORMAL0;
    float4 Tint : COLOR0;
    float2 Coordinate : TEXCOORD0;
    float2 LightCoordinate : TEXCOORD1;
};

struct SkinnedVertex
{
    float4 Position : POSITION0;
    float3 Normal : NORMAL0;
    float2 Coordinate : TEXCOORD0;
    int4 Indices : BLENDINDICES0;
    float4 Weights : BLENDWEIGHT0;
};

struct CastPixel
{
    float4 Position : SV_POSITION;
    float Depth : TEXCOORD0;
};

struct BlockPixel
{
    float4 Position : SV_POSITION;
    float Depth : TEXCOORD0;
    float2 Spot : TEXCOORD1;
};

struct Pixel
{
    float4 Position : SV_POSITION;
    float2 Coordinate : TEXCOORD0;
    float3 Place : TEXCOORD1;
    float3 Normal : TEXCOORD2;
    float3 Tint : TEXCOORD3;
    float2 LightCoordinate : TEXCOORD4;
};

float4x3 Skin(SkinnedVertex input)
{
    float4x3 skinning = 0;
    for (int i = 0; i < 4; i++)
    {
        skinning += Bones[input.Indices[i]] * input.Weights[i];
    }

    return skinning;
}

// ---- Drawing a caster's depth ----

CastPixel Cast(float4 position)
{
    CastPixel output;
    float4 place = mul(position, World);
    output.Position = mul(place, ViewProjection);
    output.Depth = dot(place.xyz, CastDepth.xyz) + CastDepth.w;
    return output;
}

CastPixel CastStillVS(StillVertex input)
{
    return Cast(input.Position);
}

// For corners that are nothing but a place: the level's own surfaces, gathered for a light.
CastPixel CastPlainVS(float4 position : POSITION0)
{
    return Cast(position);
}

CastPixel CastSkinnedVS(SkinnedVertex input)
{
    return Cast(float4(mul(input.Position, Skin(input)), 1));
}

// A depth from 0 to 1 is kept in two colors, coarse and fine, since one holds only 256 steps.
float4 Keep(float depth)
{
    depth = saturate(depth) * 255;
    float coarse = floor(depth);
    return float4(coarse / 255, depth - coarse, 0, 1);
}

// What was kept.
float Read(float2 kept)
{
    return kept.r + kept.g / 255;
}

float4 CastPS(CastPixel input) : COLOR
{
    return Keep(input.Depth);
}

// ---- Drawing the surfaces behind a caster ----

BlockPixel BlockVS(float4 position : POSITION0)
{
    BlockPixel output;
    output.Position = mul(position, ViewProjection);
    output.Depth = dot(position.xyz, CastDepth.xyz) + CastDepth.w;

    // Where this is in the image the caster was drawn into.
    output.Spot = BlockSquare.xy + output.Position.xy / output.Position.w * float2(1, -1) * BlockSquare.zw;
    return output;
}

// Only what is behind the caster is kept, and of that the nearest wins. Where there is no caster there is nothing to stop.
float4 BlockPS(BlockPixel input) : COLOR
{
    float held = Read(tex2D(DepthSampler, input.Spot).rg);
    clip(0.999 - held);
    clip(input.Depth - held - Bias);
    return Keep(input.Depth / BLOCK_RANGE);
}

// ---- Taking shadows ----

Pixel Place(float4 position, float3 normal, float2 coordinate)
{
    Pixel output;
    float4 place = mul(position, World);
    output.Position = mul(place, ViewProjection);
    output.Coordinate = coordinate;
    output.Place = place.xyz;
    output.Normal = mul(normal, (float3x3)World);
    output.Tint = 1;
    output.LightCoordinate = 0;
    return output;
}

Pixel TakeStillVS(StillVertex input)
{
    return Place(input.Position, input.Normal, input.Coordinate);
}

Pixel TakePaintedVS(PaintedVertex input)
{
    Pixel output = Place(input.Position, input.Normal, input.Coordinate);
    output.Tint = input.Tint.rgb;
    output.LightCoordinate = input.LightCoordinate;
    return output;
}

Pixel TakeSkinnedVS(SkinnedVertex input)
{
    float4x3 skinning = Skin(input);
    return Place(float4(mul(input.Position, skinning), 1), mul(input.Normal, (float3x3)skinning), input.Coordinate);
}

// 1 if what the image holds at a pixel is nearer the light than a depth, and so in its way.
float Hides(float2 at, float depth)
{
    float held = Read(tex2Dlod(DepthSampler, float4(at, 0, 0)).rg);
    return step(held + Bias, depth) * step(held, 0.999);
}

// 1 if no wall or floor that never moves is nearer the light than a depth, at a pixel: the shadow gets that far.
float Reaches(float2 at, float depth)
{
    float stops = Read(tex2Dlod(BlockSampler, float4(at, 0, 0)).rg) * BLOCK_RANGE;
    return step(depth, stops + BlockBias);
}

// How much one caster's shadow darkens a place, from 0 to 1.
float Shade(int i, float3 place, float3 normal)
{
    // Measured from a little off the surface, so that a surface is not taken to be behind itself.
    float3 at = place + normal * (CasterShade[i].w * 1.5);
    float2 across = float2(dot(at, CasterSide[i].xyz) + CasterSide[i].w, dot(at, CasterRise[i].xyz) + CasterRise[i].w);
    float depth = dot(at, CasterAway[i].xyz) + CasterAway[i].w;
    float fade = 1 - saturate((depth - CasterShade[i].y) * CasterShade[i].z);
    float facing = saturate(dot(normal, CasterToward[i].xyz));

    // Most places are nowhere near most casters, and for those nothing more is worked out.
    if (max(abs(across.x), abs(across.y)) > 0.97 || fade * facing * CasterShade[i].x <= 0)
    {
        return 0;
    }

    // The four pixels round the place, blended, so that the shadow's edge is soft and not stepped.
    float2 pixel = (CasterSquare[i].xy + across * float2(1, -1) * CasterSquare[i].zw) * ImageSize - 0.5;
    float2 whole = floor(pixel);
    float2 share = pixel - whole;
    float2 first = (whole + 0.5) / ImageSize;
    float2 next = 1 / ImageSize;
    float4 hides = float4(
        Hides(first, depth), Hides(first + float2(next.x, 0), depth), Hides(first + float2(0, next.y), depth), Hides(first + next, depth));

    // Most places inside a caster's square are not behind it. Only for one that is, is the wall behind it looked for.
    if (dot(hides, 1) <= 0)
    {
        return 0;
    }

    hides *= float4(
        Reaches(first, depth), Reaches(first + float2(next.x, 0), depth), Reaches(first + float2(0, next.y), depth), Reaches(first + next, depth));
    float hidden = lerp(lerp(hides.x, hides.y, share.x), lerp(hides.z, hides.w, share.x), share.y);

    float dark = CasterShade[i].x * hidden * fade;

    // The shadow takes away the light that came from one side. A surface turned from that side had
    // less of it to lose, and one turned right away had none: it is dark already, and gets no darker.
    return dark * facing / max(1 - dark + dark * facing, 0.0001);
}

// Where several shadows cross, the place is as dark as the darkest of them, not darker.
float Darkest(Pixel input)
{
    // Written out one by one, and not as a loop, so that each caster's numbers are read straight from their place.
    float3 normal = normalize(input.Normal);
    float dark = Shade(0, input.Place, normal);
    dark = max(dark, Shade(1, input.Place, normal));
    dark = max(dark, Shade(2, input.Place, normal));
    dark = max(dark, Shade(3, input.Place, normal));
    dark = max(dark, Shade(4, input.Place, normal));
    dark = max(dark, Shade(5, input.Place, normal));
    dark = max(dark, Shade(6, input.Place, normal));
    dark = max(dark, Shade(7, input.Place, normal));

    // As much of a shadow shows as the fog leaves clear. Most of what is drawn is in no shadow, and for that the fog is not worked out.
    if (dark > 0)
    {
        dark *= Clear(input.Place);
    }

    return dark;
}

// What is there is multiplied by this.
float4 TakePS(Pixel input) : COLOR
{
    float left = 1 - Darkest(input);
    return float4(left, left, left, 1);
}

// A decal that paints over a surface was drawn after the surface was darkened, as bright as ever.
// This much is taken away from what is there, to darken the paint as much as what is under it.
float4 TakePaintedPS(Pixel input) : COLOR
{
    float3 paint = tex2D(TextureSampler, input.Coordinate).rgb * input.Tint;
    paint *= lerp(float3(1, 1, 1), 2 * tex2D(LightSampler, input.LightCoordinate).rgb, PaintLit);
    return float4(paint * Darkest(input), 0);
}

technique CastStill
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL CastStillVS();
        PixelShader = compile PS_SHADERMODEL CastPS();
    }
}

technique Block
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL BlockVS();
        PixelShader = compile PS_SHADERMODEL BlockPS();
    }
}

technique CastPlain
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL CastPlainVS();
        PixelShader = compile PS_SHADERMODEL CastPS();
    }
}

technique CastSkinned
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL CastSkinnedVS();
        PixelShader = compile PS_SHADERMODEL CastPS();
    }
}

technique TakeStill
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL TakeStillVS();
        PixelShader = compile PS_SHADERMODEL TakePS();
    }
}

technique TakeSkinned
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL TakeSkinnedVS();
        PixelShader = compile PS_SHADERMODEL TakePS();
    }
}

technique TakePainted
{
    pass P0
    {
        VertexShader = compile VS_SHADERMODEL TakePaintedVS();
        PixelShader = compile PS_SHADERMODEL TakePaintedPS();
    }
}
