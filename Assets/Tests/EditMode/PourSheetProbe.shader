// For PourSheetTests only: Pour.hlsl's sheet drawn flat over a square of UV, its alpha in red
// and its whiteness (by colour) in green, so a test can read what a pour looks like back.
Shader "Hidden/SinkingShip/PourSheetProbe"
{
    SubShader
    {
        Pass
        {
            ZTest Always ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            float4 _Extent;
            float _Strength;
            float4 _Thrown;
            float _Kind;
            float _Burst;
            float4 _ToShip0;
            float4 _ToShip1;
            float4 _ToShip2;
            float4 _RoomLow;
            float4 _RoomHigh;
            float4 _WaterColour;
            float4 _FoamColour;
            float4 _TimeParameters;

            #include "Assets/Game/Shaders/Pour.hlsl"

            struct Attributes
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.position = float4(input.uv * 2.0 - 1.0, 0.5, 1.0);
                output.uv = input.uv;
                return output;
            }

            float4 Frag(Varyings input) : SV_Target
            {
                float3 colour;
                float alpha;
                float smoothness;
                float3 normal;
                PourSheet(float2(input.uv.x, 1.0 - input.uv.y), colour, alpha, smoothness, normal);
                return float4(alpha, colour.g, 0.0, 1.0);
            }
            ENDHLSL
        }
    }
}
