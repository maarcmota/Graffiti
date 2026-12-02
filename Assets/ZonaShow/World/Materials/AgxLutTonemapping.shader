Shader "Hidden/Graffiti/AgxLutTonemapping"
{
    Properties
    {
        [NoScaleOffset] _AgxLut ("AgX 3D LUT", 3D) = "" {}
        _AgxLut_Params ("LUT Parameters", Vector) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            TEXTURE3D(_AgxLut);
            float4 _AgxLut_Params;

            float4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float4 color = SAMPLE_TEXTURE2D_X_LOD(
                    _BlitTexture,
                    sampler_LinearClamp,
                    input.texcoord,
                    0);
                float3 lutSpace = saturate(LinearToLogC(color.rgb));
                float3 lutColor = ApplyLut3D(
                    TEXTURE3D_ARGS(_AgxLut, sampler_LinearClamp),
                    lutSpace,
                    _AgxLut_Params.xy);

                color.rgb = lerp(color.rgb, lutColor, _AgxLut_Params.z);
                return color;
            }
            ENDHLSL
        }
    }
}
