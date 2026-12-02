// A pane of hers seen from the open air with a room of hers behind it (Finish.Lamplit; LitPanes):
// LitPane.shadergraph's custom function. No hole is cut for a porthole or a window, so the pane
// shows the room behind it as light of its own, in depth (#275): a box of a room behind the glass
// — its deckhead, its walls with a darker dado, its floor, a lamp hanging in its middle — traced
// from the pane's own metres about its middle (its UV: Fittings lays a part out so) along the
// way from the eye through the pane, each face as bright as a lamp-lit room's is, against
// _Glow: the light of the room's walls, in nits, which LitPanes sets as the room is lit and the
// day goes. Seen at a slant the room shifts behind the glass and the glass takes more of the
// sky and less of the room, as glass does; lit as well: dark glass, smooth, mirroring what is
// before it.

#ifndef SINKINGSHIP_LIT_PANE_INCLUDED
#define SINKINGSHIP_LIT_PANE_INCLUDED

// The room behind a pane, about the pane's middle, in metres: how far its floor is under it and
// its deckhead over it, how far it reaches either side, and how deep it is.
#define LitPaneSill 1.25
#define LitPaneHead 1.3
#define LitPaneSide 1.8
#define LitPaneDepth 3.0

// How high its dado rail stands over its floor, and how dark the panelling under it is.
#define LitPaneDado 0.95
#define LitPaneDadoShade 0.55

// The lamp in its middle: how far under the deckhead its globe hangs, how wide the globe is,
// and how bright, against the walls.
#define LitPaneLampDrop 0.4
#define LitPaneLampRadius 0.07
#define LitPaneLampBright 14.0

// Each face's light and colour against the walls' (_Glow): the deckhead pale and brightest round
// the lamp, the walls darker toward the floor, the floor dark timber and carpet in a pool under
// the lamp.
#define LitPaneDeckhead 1.15
#define LitPaneDeckheadPool 1.6
#define LitPaneFloor 0.28
#define LitPaneFloorPool 0.35
#define LitPaneSideShade 0.8
#define LitPaneFloorColour float3(0.62, 0.44, 0.36)
#define LitPaneDeckheadColour float3(1.06, 1.08, 1.12)

// How far along a face from its edge its corner's shade reaches, in metres, and how dark the corner is.
#define LitPaneCorner 0.3
#define LitPaneCornerShade 0.6

// Where the roll-off of the walls' light starts, in exposed units, and how fast what is past it
// grows after, against its logarithm (Pane.hlsl's PaneRolled): the room's light as a whole is
// rolled off, its faces against it are not, so a lit pane at dusk keeps its room in it, not one
// flat orange (#275).
#define LitPaneKnee 0.5
#define LitPaneRoll 0.3

float3 LitPaneRolled(float3 light)
{
    float exposure = GetCurrentExposureMultiplier();
    float seen = dot(light, float3(0.2126, 0.7152, 0.0722)) * exposure;
    if (seen <= LitPaneKnee || exposure <= 0.0)
    {
        return light;
    }

    float rolled = LitPaneKnee * (1.0 + (LitPaneRoll * log(seen / LitPaneKnee)));
    return light * (rolled / seen);
}

// How bright the room is, against its walls, where a ray from a point of the pane along a way
// into the room (z < 0) first meets it, and in what colour.
float3 LitPaneRoom(float2 at, float3 way)
{
    float3 from = float3(at, 0.0);
    float3 safe = float3(abs(way.x) > 1e-5 ? way.x : 1e-5, abs(way.y) > 1e-5 ? way.y : 1e-5, min(way.z, -1e-5));
    float side = ((safe.x > 0.0 ? LitPaneSide : -LitPaneSide) - from.x) / safe.x;
    float level = ((safe.y > 0.0 ? LitPaneHead : -LitPaneSill) - from.y) / safe.y;
    float back = -LitPaneDepth / safe.z;
    float reach = min(back, min(side, level));
    float3 hit = from + (safe * reach);

    float3 lamp = float3(0.0, LitPaneHead - LitPaneLampDrop, -0.5 * LitPaneDepth);
    float height = hit.y + LitPaneSill;
    float3 light;
    float edge;
    if (reach == level && safe.y > 0.0)
    {
        float2 off = hit.xz - lamp.xz;
        light = LitPaneDeckheadColour * (LitPaneDeckhead + (LitPaneDeckheadPool * exp(-dot(off, off) / 0.6)));
        edge = min(LitPaneSide - abs(hit.x), min(hit.z + LitPaneDepth, 10.0));
    }
    else if (reach == level)
    {
        float2 off = hit.xz - lamp.xz;
        light = LitPaneFloorColour * (LitPaneFloor + (LitPaneFloorPool * exp(-dot(off, off) / 1.5)));
        edge = min(LitPaneSide - abs(hit.x), min(hit.z + LitPaneDepth, 10.0));
    }
    else
    {
        float wall = (0.55 + (0.45 * smoothstep(0.0, LitPaneSill + LitPaneHead, height))) * (reach == side ? LitPaneSideShade : 1.0);
        light = wall * (height < LitPaneDado ? LitPaneDadoShade : 1.0);
        light *= 1.0 - (0.5 * smoothstep(0.02, 0.0, abs(height - LitPaneDado)));
        edge = min(height, LitPaneSill + LitPaneHead - height);
        edge = min(edge, reach == side ? hit.z + LitPaneDepth : LitPaneSide - abs(hit.x));
    }

    light *= lerp(LitPaneCornerShade, 1.0, smoothstep(0.0, LitPaneCorner, edge));

    // The lamp's globe, where the ray passes it before what it meets.
    float along = dot(lamp - from, safe) / dot(safe, safe);
    if (along > 0.0 && along < reach)
    {
        float3 near = from + (safe * along) - lamp;
        light += LitPaneLampBright * smoothstep(LitPaneLampRadius, LitPaneLampRadius * 0.6, length(near));
    }

    return light;
}

void LitPaneSurface_float(float4 UV, float3 View, float3 Position, out float3 BaseColor, out float Smoothness, out float3 Emission)
{
    // View is from the pane back to the eye, along the pane (x across, y up, z out of it): the
    // way into the room is the other way.
    float3 back = dot(View, View) > 1e-8 ? normalize(View) : float3(0.0, 0.0, 1.0);
    float facing = saturate(back.z);
    float through = 1.0 - (0.04 + (0.96 * pow(1.0 - facing, 5.0)));
    Emission = LitPaneRolled(_Glow.rgb * through) * LitPaneRoom(UV.xy, -back);
    BaseColor = float3(0.012, 0.016, 0.02);
    Smoothness = 0.96;
}

void LitPaneSurface_half(half4 UV, half3 View, half3 Position, out half3 BaseColor, out half Smoothness, out half3 Emission)
{
    float3 colour;
    float smoothness;
    float3 emission;
    LitPaneSurface_float(UV, View, Position, colour, smoothness, emission);
    BaseColor = colour;
    Smoothness = smoothness;
    Emission = emission;
}

#endif
