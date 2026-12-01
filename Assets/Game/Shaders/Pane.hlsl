// A pane of hers seen from inside with the open air behind it (Finish.Daylight; PortFittings):
// Pane.shadergraph's custom function. No hole is cut for a porthole or a window, so the pane
// shows what would be seen through it as light of its own: the sky as bright as HDRP's ambient
// probe has it the way the pane looks out — its sky and its sun as the frame has them, so it
// follows the time of day and auto exposure meters it as daylight —, and under the sea's face
// the sea's green, a few hundredths of the sky's light and darker the deeper the pane is. The
// sea's face is the world's mean plane, y 0 (MatchView.SeaAt), and the pane's height is where it
// is drawn, so a port her heel or her trim takes under goes green as it goes, half of it if
// the sea's face crosses it. Lit as well: dark glass, smooth, the room's lamps in it.

#ifndef SINKINGSHIP_PANE_INCLUDED
#define SINKINGSHIP_PANE_INCLUDED

// The colour of the sea seen level through a port under her waterline, and how much of the
// sky's light it has just under the face; it halves about every PaneSeaFade * 0.7 metres down.
#define PaneSeaColour float3(0.16, 0.52, 0.48)
#define PaneSeaShare 0.06
#define PaneSeaFade 6.0

// How far either side of the sea's face a pane goes from the day to the sea, in metres.
#define PaneSeaEdge 0.06

// The sky's light the way a pane looks out: HDRP's ambient probe for the frame, an L2
// harmonic convolved with the clamped cosine (AmbientProbe.hlsl's EvaluateAmbientProbe), which
// is the radiance of a white surface lit by the sky — the sky's mean radiance over the half of
// it the pane looks into, in nits.
float3 PaneSky(float3 direction)
{
    float4 n = float4(direction, 1.0);
    float3 light;
    light.r = dot(_AmbientProbeData[0], n);
    light.g = dot(_AmbientProbeData[1], n);
    light.b = dot(_AmbientProbeData[2], n);
    float4 b = n.xyzz * n.yzzx;
    light.r += dot(_AmbientProbeData[3], b);
    light.g += dot(_AmbientProbeData[4], b);
    light.b += dot(_AmbientProbeData[5], b);
    light += _AmbientProbeData[6].rgb * ((n.x * n.x) - (n.y * n.y));
    return max(light, 0.0);
}

void PaneSurface_float(float3 Position, float3 Normal, out float3 BaseColor, out float Smoothness, out float3 Emission)
{
    // The pane faces into her: it looks out the other way.
    float3 outward = -normalize(Normal);
    float3 sky = PaneSky(outward);
    float depth = -Position.y;
    float under = smoothstep(-PaneSeaEdge, PaneSeaEdge, depth);
    float bright = dot(sky, float3(0.2126, 0.7152, 0.0722));
    float3 sea = PaneSeaColour * bright * PaneSeaShare * exp(-max(depth, 0.0) / PaneSeaFade);
    Emission = lerp(sky, sea, under);
    BaseColor = float3(0.012, 0.016, 0.02);
    Smoothness = 0.96;
}

void PaneSurface_half(half3 Position, half3 Normal, out half3 BaseColor, out half Smoothness, out half3 Emission)
{
    float3 colour;
    float smoothness;
    float3 emission;
    PaneSurface_float(Position, Normal, colour, smoothness, emission);
    BaseColor = colour;
    Smoothness = smoothness;
    Emission = emission;
}

#endif
