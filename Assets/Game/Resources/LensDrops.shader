// The water on the lens after the eye surfaces (LensDrops; the Godot game's lens_drops.gdshader):
// a dozen drops, each its own from a hash of its number — where it starts, how big, how fast
// it slides — run down the view, leaving a short thinning streak over them. Inside a drop the
// view behind is bent and flipped a little, as a bead of water does, and its rim is dark; the
// whole fades with how wet the lens still is. A full-screen custom pass before the post
// effects, so the drops are exposed and tonemapped with what is behind them.
Shader "Hidden/SinkingShip/LensDrops"
{
    HLSLINCLUDE

    #pragma vertex Vert
    #pragma target 4.5
    #pragma only_renderers d3d11 vulkan metal

    #include "Packages/com.unity.render-pipelines.high-definition/Runtime/RenderPipeline/RenderPass/CustomPass/CustomPassCommon.hlsl"

    // How wet the lens is, 1 just surfaced to 0 dry, and the seconds since the eye came up.
    float _Wet;
    float _Since;

    #define DROPS 12
    // A drop's radius, as a share of the view's height, smallest to largest.
    static const float2 RADIUS = float2(0.018, 0.045);
    // How fast a drop starts sliding, in view heights a second, and how it speeds up.
    static const float2 SPEED = float2(0.05, 0.18);
    static const float GRAVITY = 0.12;
    // How long a streak trails over its drop, at most, in view heights, and how wide.
    static const float STREAK = 0.14;
    static const float STREAK_WIDTH = 0.35;
    // How far the view is bent inside a drop; how dark its rim; how bright the glint on its
    // upper side, as a share of what is behind it; how far a streak bends what is behind it.
    static const float BEND = 2.6;
    static const float RIM = 0.4;
    static const float GLINT = 0.6;
    static const float STREAK_BEND = 1.5;

    float4 Hash4(float n)
    {
        float4 p = frac(float4(n, n, n, n) * float4(0.1031, 0.1030, 0.0973, 0.1099) + 0.37);
        p += dot(p, p.wzxy + 33.33);
        return frac((p.xxyz + p.yzzw) * p.zywx);
    }

    float4 FullScreenPass(Varyings varyings) : SV_Target
    {
        UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(varyings);
        // Down the view as y grows, its top 0, as the Godot shader has it.
        float2 uv = varyings.positionCS.xy * _ScreenSize.zw;
        float aspect = _ScreenSize.x / _ScreenSize.y;
        float2 at = float2(uv.x * aspect, uv.y);
        float2 bend = float2(0.0, 0.0);
        float cover = 0.0;
        float rim = 0.0;
        float glint = 0.0;
        [unroll]
        for (int i = 0; i < DROPS; i++)
        {
            float4 h = Hash4(float(i) + 1.0);
            float radius = lerp(RADIUS.x, RADIUS.y, h.z * h.z);
            float speed = lerp(SPEED.x, SPEED.y, h.w);
            // Big drops slide quicker, as on glass.
            float slid = speed * _Since + 0.5 * GRAVITY * h.z * _Since * _Since;
            float2 centre = float2(h.x * aspect, lerp(-0.05, 0.75, h.y) + slid);
            float2 off = at - centre;
            // A bead a little taller than wide.
            float2 shaped = off / float2(radius, radius * 1.2);
            float r = length(shaped);
            float drop = 1.0 - smoothstep(0.85, 1.0, r);
            if (drop > cover)
            {
                cover = drop;
                bend = -off * BEND;
                rim = smoothstep(0.6, 0.95, r) * drop;
                glint = 1.0 - smoothstep(0.0, 0.22, length(shaped - float2(-0.3, -0.4)));
            }

            // The streak it leaves above it, as long as it has slid, thinning upward.
            float trail = clamp(slid, 0.0, STREAK);
            float up = saturate(-off.y / max(trail, 1e-4));
            float width = radius * STREAK_WIDTH * (1.0 - up);
            float across = off.x / max(width, 1e-5);
            float streak = 1.0 - smoothstep(0.6, 1.0, abs(across));
            streak *= step(off.y, 0.0) * step(-trail, off.y) * (1.0 - up);
            if (streak > cover)
            {
                cover = streak;
                bend = float2(-across * width * STREAK_BEND, 0.0);
                rim = 0.0;
                glint = 0.0;
            }
        }

        float2 look = saturate(uv + float2(bend.x / aspect, bend.y));
        float3 behind = CustomPassSampleCameraColor(look, 0).rgb;
        behind *= 1.0 - RIM * rim;
        behind *= 1.0 + GLINT * glint;
        return float4(behind, cover * _Wet);
    }

    ENDHLSL

    SubShader
    {
        Tags { "RenderPipeline" = "HDRenderPipeline" }
        Pass
        {
            Name "Custom Pass 0"
            ZWrite Off
            ZTest Always
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off

            HLSLPROGRAM
                #pragma fragment FullScreenPass
            ENDHLSL
        }
    }
    Fallback Off
}
