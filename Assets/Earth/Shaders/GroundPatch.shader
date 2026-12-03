// A flat ground patch under a village (dirt yard, wheat field, rice paddy): a picture times a colour, lit like Flat,
// faded by the vertex alpha (the yard's soft rim), drawn just above the region slab.
Shader "Earth/GroundPatch"
{
    Properties
    {
        _MainTex ("Picture", 2D) = "white" {}
        _Color ("Colour", Color) = (1, 1, 1, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "GroundPatch"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            Offset -1, -1

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            float4 _Color;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
                float4 colour : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float2 uv : TEXCOORD1;
                float alpha : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(input.normal);
                output.uv = input.uv;
                output.alpha = input.colour.a;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float lambert = abs(dot(normalize(input.normalWS), normalize(float3(0.4, 0.6, -0.7))));
                float3 colour = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv).rgb * _Color.rgb;
                return half4(colour * (0.55 + 0.55 * lambert), input.alpha);
            }
            ENDHLSL
        }
    }
}
