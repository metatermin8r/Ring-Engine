// Fog as Halo has it, for every shader that draws something in the level.
//
// There are two kinds. The fog of the air thickens with distance from the camera, from
// nothing at its start distance to its maximum density at its opaque distance, and is no
// thicker beyond. Fog under a plane hides a place by how far the line of sight to it runs
// through the fog. It takes the fog's opaque distance to hide all it can along the level,
// and only its opaque depth straight down, and something between the two on a slant.
//
// A file that includes this says where the camera is, as Eye, before it does.

#define MAX_PLANES 2

// The fog of the air: where it starts, one over how far it then takes to reach its maximum density, and that density.
float3 Fog;
float3 FogColor;

// How many fog planes are in use, the first ones. Each is checked for before it is worked out, so a
// picture with none in view pays nothing for them.
float PlanesInUse;

// For each fog plane. A place times the first three numbers, plus the fourth, is how far across the plane the
// place is, and how far along it: each from -1 at one edge to 1 at the other.
float4 PlaneSide[MAX_PLANES];
float4 PlaneRise[MAX_PLANES];

// Its height, its maximum density, one over its opaque distance and one over its opaque depth.
float4 PlaneFog[MAX_PLANES];

// Its color, and 1 if it is in use.
float4 PlaneColor[MAX_PLANES];

// A number that is never too near nothing to divide by, and keeps its sign.
float Apart(float value)
{
    return abs(value) < 0.000001 ? 0.000001 : value;
}

// How much of a place the fog under one plane hides, seen from the camera.
float FogUnder(int i, float3 place)
{
    // Where along the line of sight, from 0 at the camera to 1 at the place, it is inside the plane's edges.
    float side0 = dot(Eye, PlaneSide[i].xyz) + PlaneSide[i].w;
    float side1 = dot(place, PlaneSide[i].xyz) + PlaneSide[i].w;
    float rise0 = dot(Eye, PlaneRise[i].xyz) + PlaneRise[i].w;
    float rise1 = dot(place, PlaneRise[i].xyz) + PlaneRise[i].w;
    float sideStep = Apart(side1 - side0);
    float riseStep = Apart(rise1 - rise0);
    float2 sides = float2(-1 - side0, 1 - side0) / sideStep;
    float2 rises = float2(-1 - rise0, 1 - rise0) / riseStep;
    float first = max(0, max(min(sides.x, sides.y), min(rises.x, rises.y)));
    float last = min(1, min(max(sides.x, sides.y), max(rises.x, rises.y)));

    // And where it is under the plane.
    float deep0 = PlaneFog[i].x - Eye.y;
    float deep1 = PlaneFog[i].x - place.y;
    float deepStep = Apart(deep1 - deep0);
    float crosses = -deep0 / deepStep;
    first = deepStep > 0 ? max(first, crosses) : first;
    last = deepStep > 0 ? last : min(last, crosses);

    // The part of the line of sight that is in the fog: how far it runs along the level, measured in
    // opaque distances, and how far down or up, measured in opaque depths.
    float3 run = (place - Eye) * max(last - first, 0);
    float along = length(run.xz) * PlaneFog[i].z;
    float down = abs(run.y) * PlaneFog[i].w;
    return PlaneFog[i].y * saturate(sqrt(along * along + down * down)) * PlaneColor[i].w;
}

// How much of a place the fog of the air hides: none nearer than where it starts, its maximum
// density at its opaque distance, and no more beyond.
float FogOfAir(float3 place)
{
    return Fog.z * saturate((distance(place, Eye) - Fog.x) * Fog.y);
}

// Lays the fog over a color: first what is under planes, then the air's.
float4 Hide(float4 color, float3 place)
{
    if (PlanesInUse > 0.5)
    {
        color.rgb = lerp(color.rgb, PlaneColor[0].rgb * color.a, FogUnder(0, place));
    }

    if (PlanesInUse > 1.5)
    {
        color.rgb = lerp(color.rgb, PlaneColor[1].rgb * color.a, FogUnder(1, place));
    }

    color.rgb = lerp(color.rgb, FogColor * color.a, FogOfAir(place));
    return color;
}

// How much of something added to the picture, or taken from it, the fog leaves showing: from 1 for all of it to 0 for none.
float Clear(float3 place)
{
    float left = 1 - FogOfAir(place);
    if (PlanesInUse > 0.5)
    {
        left *= 1 - FogUnder(0, place);
    }

    if (PlanesInUse > 1.5)
    {
        left *= 1 - FogUnder(1, place);
    }

    return left;
}
