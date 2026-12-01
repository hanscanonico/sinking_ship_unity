// The sea's excluder (HDRP's Hidden/HDRP/WaterExclusion) drawn a hair toward the eye: what it
// tags is the face it copies, at the face's own depth, and the depth test of HDRP's pass is
// LessEqual. Lifted off its face along the face's normal instead, two faces meeting at an
// outside corner — a door's jamb and its wall, the facets of a dado rail — had their copies
// part at the corner, and the sea showed in the crack as cyan slivers (#226). Offset pulls the
// copy toward the eye in the depth buffer without moving it on the screen.
Shader "Hidden/SinkingShip/SeaExcluder"
{
    Properties {}

    SubShader
    {
        Tags{ "RenderPipeline" = "HDRenderPipeline" }

        Pass
        {
            Name "StencilTag"
            Tags { "LightMode" = "StencilTag" }

            Cull Back
            ZTest  LEqual
            ZWrite Off
            Offset -1, -1

            Stencil
            {
                WriteMask [_StencilWriteMaskStencilTag]
                Ref [_StencilRefMaskStencilTag]
                Comp Always
                Pass Replace
            }

            HLSLPROGRAM
            #pragma target 4.5
            #pragma only_renderers d3d11 playstation xboxone xboxseries vulkan metal switch switch2
            #pragma multi_compile _ DOTS_INSTANCING_ON

            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
            #include "Packages/com.unity.render-pipelines.high-definition/Runtime/ShaderLibrary/ShaderVariables.hlsl"
            #include "Packages/com.unity.render-pipelines.high-definition/Runtime/Material/Material.hlsl"
            #include "Packages/com.unity.render-pipelines.high-definition/Runtime/RenderPipeline/RenderPass/CustomPass/CustomPassRenderers.hlsl"
            #include "Packages/com.unity.render-pipelines.high-definition/Runtime/RenderPipeline/ShaderPass/VertMesh.hlsl"

            PackedVaryingsType Vert(AttributesMesh inputMesh)
            {
                VaryingsType varyingsType;
                varyingsType.vmesh = VertMesh(inputMesh);
                return PackVaryingsType(varyingsType);
            }

            float Frag(PackedVaryingsToPS packedInput) : SV_Target
            {
                return 0.0;
            }

            ENDHLSL
        }
    }
    Fallback Off
}
