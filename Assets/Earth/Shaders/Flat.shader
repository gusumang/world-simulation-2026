// One flat colour lit like the globe (same fixed light direction and terms as Globe.shader), for the region slab walls
// and the placeholder props. The scene has no light object.
Shader "Earth/Flat"
{
    Properties
    {
        _Color ("Colour", Color) = (1, 1, 1, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Flat"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float4 _Color;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normal : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(input.normal);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float lambert = saturate(dot(normalize(input.normalWS), normalize(float3(0.4, 0.6, -0.7))));
                return half4(_Color.rgb * (0.55 + 0.55 * lambert), 1.0);
            }
            ENDHLSL
        }
    }
}
