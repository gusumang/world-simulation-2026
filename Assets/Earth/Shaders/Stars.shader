// Dark navy sky with scattered stars, drawn on the inside of a big sphere around the globe.
Shader "Earth/Stars"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Background" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Stars"
            Tags { "LightMode" = "UniversalForward" }
            Cull Front
            ZWrite Off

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
                float3 directionOS : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.directionOS = input.positionOS.xyz;
                return output;
            }

            float Hash(float3 p)
            {
                return frac(sin(dot(p, float3(127.1, 311.7, 74.7))) * 43758.5453);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 d = normalize(input.directionOS);
                float3 sky = SRGBToLinear(lerp(float3(8, 12, 26), float3(16, 22, 44), saturate(d.y * 0.5 + 0.5)) / 255.0);

                // Stars: one possible star per small cell of directions, a few of them with a faint warm or blue tint.
                float3 p = d * 380.0;
                float3 cell = floor(p);
                float h = Hash(cell);
                float3 centre = cell + 0.3 + 0.4 * float3(Hash(cell + 1.7), Hash(cell + 5.3), Hash(cell + 9.1));
                float star = step(0.985, h) * smoothstep(0.4, 0.0, distance(p, centre)) * (0.4 + 0.6 * Hash(cell + 3.3));
                float3 tint = lerp(float3(0.8, 0.9, 1.0), float3(1.0, 0.9, 0.75), Hash(cell + 7.7));
                return half4(sky + tint * star, 1.0);
            }
            ENDHLSL
        }
    }
}
