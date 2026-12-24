// A glow along the edge of a body, drawn over it as a second material: friend from foe at a glance.
// Only near by: it fades out between _FadeFrom and _FadeTo (m).
Shader "MedievalCombat/AllegianceLight"
{
    Properties
    {
        [HDR] _Color("Colour", Color) = (0.24, 0.61, 1, 1)
        _Power("Narrowness", Range(0.5, 8)) = 2.4
        _Strength("Strength", Range(0, 4)) = 1.6
        _FadeFrom("Fades from (m)", Float) = 26
        _FadeTo("Gone at (m)", Float) = 30
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-50" }

        Pass
        {
            Name "Rim"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Offset -1, -1

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Power;
                half _Strength;
                float _FadeFrom;
                float _FadeTo;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = (half3)TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                float3 toEye = GetCameraPositionWS() - input.positionWS;
                half fade = (half)(1.0 - smoothstep(_FadeFrom, _FadeTo, length(toEye)));
                half away = 1.0h - saturate(dot(normalize(input.normalWS), (half3)normalize(toEye)));
                half rim = saturate(pow(away, _Power) * _Strength) * fade;
                return half4(_Color.rgb * rim, rim * 0.75h); // covers as well as adds, or it is lost on snow and sand
            }
            ENDHLSL
        }
    }
}
