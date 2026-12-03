// Blue glow around the globe: the inside of a slightly larger sphere, brightest next to the globe's edge.
Shader "Earth/Atmosphere"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Atmosphere"
            Tags { "LightMode" = "UniversalForward" }
            Cull Front
            ZWrite Off
            Blend One One

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldDir(input.positionOS.xyz);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 view = normalize(GetCameraPositionWS() - input.positionWS);
                float facing = saturate(-dot(normalize(input.normalWS), view));   // 0 at the halo's edge
                float glow = pow(smoothstep(0.0, 0.5, facing), 1.6);
                float3 colour = SRGBToLinear(float3(90, 170, 255) / 255.0) * glow * 0.55;
                return half4(colour, 1.0);
            }
            ENDHLSL
        }
    }
}
