// Water pouring through an opening inside her, and the froth where it lands or where a cell
// blows its air out (InnerPours; the Godot game's spill.gdshader, froth.gdshader and
// pour_room.gdshaderinc). Pour.shadergraph's two custom functions: an HDRP lit, see-through,
// two-sided surface, lit by the lamps of the room it falls into and the sun where it is in the
// open, never glowing.
//
// A sheet (_Kind 0) hangs across its opening and falls along the world's down: it leaves the
// higher water and arcs out as it falls — out as the root of how far it has fallen, the way a
// jet thrown level falls —, white streaks of air racing down it, a trickle a few wandering
// strands down the middle of its opening, a flood a solid white-edged sheet filling it,
// breaking up into drops toward a foot of froth where it meets the water under it. What rides
// it rides the water: each streak moves at the speed the water has fallen to there and
// stretches out as it quickens (the Godot sheet scrolled at one speed its whole height).
//
// A patch of froth (_Kind 1) lies flat on the water: where a pour lands (_Burst below 0),
// white water boiling outward in a patch of lace as long as it pours; and where a cell's water
// reaches the top of an opening, the air it blows out of it breaking the surface in a burst of
// bubbles (_Burst its progress, 0…1) — rings that spread and pop and a froth that thins after.
//
// Each is drawn only inside the box of the cell it falls into (_RoomLow, _RoomHigh, ship
// space; _ToShip0…2 the rows taking its own space to hers): hung level with the world, a wide
// opening's sheet on a ship that leans would leave her and show through her deck.
//
// The properties are Pour.shadergraph's, declared in its material's constant buffer before
// this file is included.

#ifndef SINKINGSHIP_POUR_INCLUDED
#define SINKINGSHIP_POUR_INCLUDED

// A hash with no sine in it, so it holds its grain however large the time grows.
float PourHash(float2 p)
{
    float3 p3 = frac(float3(p.xyx) * 0.1031);
    p3 += dot(p3, p3.yzx + 33.33);
    return frac((p3.x + p3.y) * p3.z);
}

float PourNoise(float2 p)
{
    float2 cell = floor(p);
    float2 f = frac(p);
    float2 u = f * f * (3.0 - 2.0 * f);
    return lerp(
        lerp(PourHash(cell), PourHash(cell + float2(1.0, 0.0)), u.x),
        lerp(PourHash(cell + float2(0.0, 1.0)), PourHash(cell + float2(1.0, 1.0)), u.x),
        u.y);
}

// Two noises drifting across each other: white where they meet, as the sea's lace is.
float PourLace(float2 p, float t, float width)
{
    float a = PourNoise(p + float2(t * 0.3, t * 0.2));
    float b = PourNoise(p * 1.5 + float2(-t * 0.25, t * 0.3) + 11.0);
    return 1.0 - smoothstep(0.0, width, abs(a - b));
}

// Bubbles breaking the surface: rings on a jittered grid of [size] metres, each swelling and
// popping on its own clock, 0…1.
float PourBubbles(float2 p, float size, float t)
{
    float2 grid = p / size;
    float2 id = floor(grid);
    float2 inside = frac(grid) - 0.5 - (float2(PourHash(id), PourHash(id + 5.3)) - 0.5) * 0.5;
    float life = frac(t * (0.8 + PourHash(id + 2.1)) + PourHash(id + 9.4));
    float radius = lerp(0.08, 0.38, life);
    float ring = 1.0 - smoothstep(0.0, 0.06, abs(length(inside) - radius));
    return ring * (1.0 - life) * step(0.35, PourHash(id + 4.2));
}

// Its own space's point in her ship space, and whether that stands outside the room it is kept in.
bool PourOutOfRoom(float3 position)
{
    float4 at = float4(position, 1.0);
    float3 ship = float3(dot(_ToShip0, at), dot(_ToShip1, at), dot(_ToShip2, at));
    return any(ship < _RoomLow.xyz) || any(ship > _RoomHigh.xyz);
}

// How fast water leaves its opening, in m/s: a flood faster than a trickle.
float PourLip(float strength)
{
    return lerp(0.8, 1.6, strength);
}

// How far down a sheet the water riding it stands, in metres of its fall at the speed it left
// its lip, [fallen] metres under the lip: the seconds it took to fall there times that speed.
// Asked at a moment, less that speed times the moment, what rides the water moves with it.
float PourRide(float fallen, float lip)
{
    return (sqrt(lip * lip + 19.62 * max(fallen, 0.0)) - lip) / 9.81 * lip;
}

// The white water a sheet carries down: long narrow streaks racing with it.
float PourStreaks(float across, float ride, float clock)
{
    float streak = PourNoise(float2(across * 22.0, (ride - clock) * 3.0));
    return lerp(streak, PourNoise(float2(across * 47.0 + 3.0, (ride - clock * 1.15) * 6.0)), 0.4);
}

void PourVertex_float(float3 Position, float4 UV, out float3 Out)
{
    Out = Position;
    if (_Kind < 0.5)
    {
        // UV.y runs down it from where it leaves the higher water, out of its opening.
        Out += _Thrown.xyz * sqrt(saturate(UV.y));
    }
}

void PourVertex_half(half3 Position, half4 UV, out half3 Out)
{
    float3 made;
    PourVertex_float(Position, UV, made);
    Out = made;
}

void PourSheet(float2 uv, out float3 colour, out float alpha, out float smoothness, out float3 normal)
{
    float2 extent = max(_Extent.xy, 0.01);
    float2 at = uv * extent;
    float t = _TimeParameters.x;
    float strength = _Strength;
    float lip = PourLip(strength);
    float ride = PourRide(at.y, lip);
    float clock = t * lip;

    // A trickle falls down the middle of its opening, wandering from side to side; the harder
    // it pours, the more of the opening it fills, a flood all of it. Its sides ragged, in
    // metres in from them.
    float halfWidth = lerp(0.38, 0.5, strength);
    float wander = (PourNoise(float2((ride - clock * 0.9) * 2.5, 1.7)) - 0.5) * 0.12 * (1.0 - strength);
    float side = (halfWidth - abs(uv.x - 0.5 - wander)) * extent.x;
    float edge = smoothstep(0.0, 0.03 + 0.08 * PourNoise(float2((ride - clock) * 3.0, at.x)), side);

    // Weakly it falls as strands with gaps between, thinning as it falls; a flood is one
    // sheet. The strands waver slowly, the water in them racing down.
    // Fine strands, a few centimetres across and long down the fall, in two sizes over each
    // other, with soft sides: coarse ones (a tenth of a metre across, a metre and a half
    // long) with hard edges read as a stack of see-through stepped bands, not water (#227).
    float coarse = PourNoise(float2(at.x * 24.0, (ride - clock * 0.45) * 0.9));
    float fine = PourNoise(float2(at.x * 57.0 + 3.7, (ride - clock * 0.7) * 1.6));
    float strands = lerp(coarse, fine, 0.4);
    float gaps = lerp(0.36, -0.15, strength) + 0.1 * uv.y;
    float sheet = smoothstep(gaps - 0.12, gaps + 0.18, strands) * edge;

    // Toward its foot it breaks into drops falling with it, each its own size: drawn out
    // along the fall as falling water is, soft-edged, staggered so no row lines up.
    float2 grid = float2(at.x * 16.0, (ride - clock) * 2.2);
    grid.y += PourHash(float2(floor(grid.x), 1.3));
    float2 id = floor(grid);
    float2 inside = frac(grid) - 0.5 + (float2(PourHash(id), PourHash(id + 3.1)) - 0.5) * float2(0.35, 0.5);
    inside.y *= 0.35;
    float radius = 0.1 + 0.18 * PourHash(id + 7.7);
    float drop = (1.0 - smoothstep(radius * 0.3, radius, length(inside))) * step(0.3, PourHash(id + 1.9));
    float breaking = smoothstep(0.5, 0.95, uv.y) * (1.0 - 0.6 * strength) * 0.7;
    float body = lerp(sheet, max(sheet * 0.6, drop * edge), breaking) * smoothstep(0.0, 0.03, uv.y);

    // White streaks of air it carries down, racing down with it, over all of it; their slope
    // across it catches the lamps as glints running down.
    float streak = PourStreaks(at.x, ride, clock);
    float white = smoothstep(0.38, 0.7, streak) * lerp(0.85, 0.95, strength);
    body = max(body, white * edge * smoothstep(0.0, 0.03, uv.y) * lerp(0.6, 0.9, strength));
    float slope = PourStreaks(at.x + 0.01, ride, clock) - PourStreaks(at.x - 0.01, ride, clock);

    // A trickle is mostly air; a sheet white at its lip, where it leaves the sill, and down
    // its edges.
    white = max(white, 0.65 * (1.0 - strength));
    // (A narrower, broken lip than the Godot sheet's: lit by the sun through a doorway, its
    // tenth of the fall white across the whole width read as a bar of light, not water.)
    float sill = (1.0 - smoothstep(0.0, 0.06, uv.y)) * (0.35 + 0.35 * PourNoise(float2(at.x * 12.0, t * 4.0)));
    white = max(white, sill);
    white = max(white, (1.0 - smoothstep(0.0, 0.1, side)) * strength);

    // A foot of froth where it meets the water under it: billowing white, wider than the
    // fall, boiling up and down.
    float boil = PourNoise(float2(at.x * 7.0, t * 2.4)) - 0.5;
    float foot = smoothstep(0.72, 0.95, uv.y + boil * 0.18) * lerp(0.75, 1.0, strength);
    float frothSide = smoothstep(0.0, 0.05, side + 0.12 * strength + 0.04);
    float froth = foot * frothSide * (0.6 + 0.4 * PourNoise(at * float2(14.0, 9.0) - float2(0.0, t * 3.5)));
    white = max(white, foot);
    body = max(body, froth);

    colour = lerp(_WaterColour.rgb, _FoamColour.rgb, white);
    alpha = saturate(body * lerp(lerp(0.6, 0.85, strength), 0.97, white));
    smoothness = lerp(0.9, 0.4, white);
    normal = normalize(float3(-slope * 6.0, 0.0, 1.0));
}

void PourFroth(float2 uv, out float3 colour, out float alpha, out float smoothness, out float3 normal)
{
    float2 extent = max(_Extent.xy, 0.01);
    float2 at = uv * extent;
    float2 off = (uv - 0.5) * 2.0;
    float t = _TimeParameters.x;
    float fromMiddle = length(off) + (PourNoise(at * 2.5 + t * 0.3) - 0.5) * 0.5;
    float burst = _Burst;
    float cover = 0.0;
    if (burst < 0.0)
    {
        // Boiling out from where it lands, thinning toward a ragged rim.
        float boil = PourLace(at * 2.6 - off * t * 0.8, t * 2.0, 0.12);
        boil = max(boil, smoothstep(0.55, 0.8, PourNoise(at * 5.0 + float2(t * 1.3, -t))));
        cover = boil * (1.0 - smoothstep(0.35, 1.0, fromMiddle)) * lerp(0.5, 1.0, _Strength);
        cover = max(cover, PourBubbles(at, 0.18, t) * (1.0 - smoothstep(0.5, 1.0, fromMiddle)));
    }
    else
    {
        // A burst: rings spreading out of the middle, then froth left to thin away.
        float spread = lerp(0.25, 1.0, sqrt(burst));
        float ring = 1.0 - smoothstep(0.0, 0.12, abs(fromMiddle - spread));
        float popping = PourBubbles(at, 0.14, t * 1.6) * (1.0 - smoothstep(0.0, spread, fromMiddle));
        float left = PourLace(at * 3.0, t, 0.1) * (1.0 - smoothstep(spread * 0.6, spread, fromMiddle));
        cover = max(max(ring * (1.0 - burst), popping), left * 0.7) * (1.0 - burst * burst);
        cover *= _Strength;
    }

    colour = lerp(_WaterColour.rgb, _FoamColour.rgb, smoothstep(0.1, 0.5, cover));
    alpha = saturate(min(cover, 0.9));
    smoothness = lerp(0.85, 0.3, cover);
    normal = float3(0.0, 0.0, 1.0);
}

void PourSurface_float(float4 UV, float3 Position, out float3 BaseColor, out float Alpha, out float Smoothness, out float3 NormalTS)
{
    if (_Kind < 0.5)
    {
        PourSheet(UV.xy, BaseColor, Alpha, Smoothness, NormalTS);
    }
    else
    {
        PourFroth(UV.xy, BaseColor, Alpha, Smoothness, NormalTS);
    }

    // Only in the room it falls into.
    if (PourOutOfRoom(Position))
    {
        Alpha = 0.0;
    }
}

void PourSurface_half(half4 UV, half3 Position, out half3 BaseColor, out half Alpha, out half Smoothness, out half3 NormalTS)
{
    float3 colour;
    float alpha;
    float smoothness;
    float3 normal;
    PourSurface_float(UV, Position, colour, alpha, smoothness, normal);
    BaseColor = colour;
    Alpha = alpha;
    Smoothness = smoothness;
    NormalTS = normal;
}

#endif
