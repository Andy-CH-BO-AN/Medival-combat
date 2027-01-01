// A glow along the edge of a body, drawn over it as a second material: friend from foe at a glance.
// Faint where he stands before one, or it hides what he wears and does; stronger where he is small, or it is lost.
// Only near by: it fades out between _FadeFrom and _FadeTo (m).
Shader "MedievalCombat/AllegianceLight"
{
    Properties
    {
        [HDR] _Color("Colour", Color) = (0.24, 0.61, 1, 1)
        _Power("Narrowness", Range(0.5, 8)) = 3.5
        _Strength("Strength near by", Range(0, 4)) = 0.8
        _FarStrength("Strength far off", Range(0, 4)) = 1.8
        _AtNight("Share of it at night", Range(0, 1)) = 0.45
        _Cover("Covers what is below", Range(0, 1)) = 0.6
        [HideInInspector] _Night("It is night", Float) = 0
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
                half _FarStrength;
                half _AtNight;
                half _Cover;
                half _Night;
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
                float off = length(toEye);
                half fade = (half)(1.0 - smoothstep(_FadeFrom, _FadeTo, off));
                // As far as he seems: 1.43 is the usual field of view (70 degrees), and a drawn bow brings him nearer.
                half far = (half)saturate((off * 1.43 / max(abs(UNITY_MATRIX_P._m11), 0.01) - 5.0) / 10.0);
                half strength = lerp(_Strength, _FarStrength, far) * lerp(1.0h, _AtNight, _Night);
                half away = 1.0h - saturate(dot(normalize(input.normalWS), (half3)normalize(toEye)));
                half rim = saturate(pow(away, _Power) * strength) * fade;
                return half4(_Color.rgb * rim, rim * _Cover); // covers as well as adds, or it is lost on snow and sand
            }
            ENDHLSL
        }
    }
}
