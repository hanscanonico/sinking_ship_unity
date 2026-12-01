// A pane of hers seen from inside with the open air behind it (Finish.Daylight; PortFittings):
// Pane.shadergraph's custom function. No hole is cut for a porthole or a window, so the pane
// shows what would be seen through it as light of its own: the sky as bright as HDRP's ambient
// probe has it the way the pane looks out â€” its sky and its sun as the frame has them, so it
// follows the time of day and auto exposure meters it as daylight â€”, and under the sea's face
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

// How much of the day the glass lets through: old thick glass, a little salted.
#define PaneGlass 0.8

// The sky at the zenith and at the horizon against the probe's light the way each looks, how far
// over the horizon the horizon's light is looked for (so the sea under it is not taken in), and
// how soft the horizon is, as a slope.
#define PaneZenith 0.85
#define PaneHorizon 1.35
#define PaneHorizonLift 0.35
#define PaneHorizonBlur 0.004

// The sine of the slope of the sea's waves: however low the eye looks over the sea, its faces
// are tipped this much toward it, so the sea mirrors no more than a quarter of the sky at the
// horizon and the horizon shows as a line.
#define PaneWaveSlope 0.26

// The sea's own green under its mirrored sky, against the sky's light.
#define PaneSeaGlow 0.03

// Where the roll-off starts, in exposed units — about a lamp-lit wall's white —, and how fast
// what is past it grows after, against its logarithm.
#define PaneKnee 0.8
#define PaneRoll 0.35

// The sky's light the way a pane looks out: HDRP's ambient probe for the frame, an L2
// harmonic convolved with the clamped cosine (AmbientProbe.hlsl's EvaluateAmbientProbe), which
// is the radiance of a white surface lit by the sky â€” the sky's mean radiance over the half of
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

// What the eye sees of the day along a way out through a pane: over the horizon the sky, from
// the ambient probe's light the way it looks — bluer and darker up toward the zenith, paler and
// brighter down at the horizon, as the day's sky is —, under it the sea's face, which mirrors the
// sky by Fresnel's law (two hundredths looking straight down, more toward grazing, as much as its
// waves' slope lets) over the sea's own dark green. The horizon is the world's, y 0 level, so a pane her list tips sees it tip.
float3 PaneDay(float3 way, float bright)
{
    float3 zenith = PaneSky(float3(0.0, 1.0, 0.0)) * PaneZenith;
    float3 level = normalize(float3(way.x, 0.0, way.z) + float3(0.0, 0.001, 0.0));
    float3 horizon = PaneSky(normalize(level + float3(0.0, PaneHorizonLift, 0.0))) * PaneHorizon;
    float up = abs(way.y);
    float3 sky = lerp(horizon, zenith, sqrt(saturate(up)));
    float down = max(saturate(-way.y), PaneWaveSlope);
    float fresnel = 0.02 + (0.98 * pow(1.0 - down, 5.0));
    float3 sea = (sky * fresnel) + (PaneSeaColour * bright * PaneSeaGlow);
    return lerp(sky, sea, smoothstep(-PaneHorizonBlur, PaneHorizonBlur, -way.y));
}

// Light the eye takes as more than a lamp-lit room's exposure can hold is drawn rolled off, not
// clipped: past PaneKnee in exposed units, its luminance goes on growing
// only as its logarithm, PaneRoll of it, so the sky through a cabin's port is bright but keeps its gradient and
// its horizon however low the room's lamps hold the exposure (#167). Below the knee it is the
// day's own light, metered as the eye meters it.
float3 PaneRolled(float3 light)
{
    float exposure = GetCurrentExposureMultiplier();
    float seen = dot(light, float3(0.2126, 0.7152, 0.0722)) * exposure;
    if (seen <= PaneKnee || exposure <= 0.0)
    {
        return light;
    }

    float rolled = PaneKnee * (1.0 + (PaneRoll * log(seen / PaneKnee)));
    return light * (rolled / seen);
}

void PaneSurface_float(float3 Position, float3 Normal, float3 View, out float3 BaseColor, out float Smoothness, out float3 Emission)
{
    // The pane faces into her: it looks out the other way, and the eye looks out through it,
    // the other way from the way back to the eye (View).
    float3 outward = -normalize(Normal);
    float3 way = dot(View, View) > 1e-8 ? -normalize(View) : outward;
    float bright = dot(PaneSky(outward), float3(0.2126, 0.7152, 0.0722));
    float depth = -Position.y;
    float under = smoothstep(-PaneSeaEdge, PaneSeaEdge, depth);
    float3 sea = PaneSeaColour * bright * PaneSeaShare * exp(-max(depth, 0.0) / PaneSeaFade);
    Emission = PaneRolled(lerp(PaneDay(way, bright), sea, under) * PaneGlass);
    BaseColor = float3(0.012, 0.016, 0.02);
    Smoothness = 0.96;
}

void PaneSurface_half(half3 Position, half3 Normal, half3 View, out half3 BaseColor, out half Smoothness, out half3 Emission)
{
    float3 colour;
    float smoothness;
    float3 emission;
    PaneSurface_float(Position, Normal, View, colour, smoothness, emission);
    BaseColor = colour;
    Smoothness = smoothness;
    Emission = emission;
}

#endif
