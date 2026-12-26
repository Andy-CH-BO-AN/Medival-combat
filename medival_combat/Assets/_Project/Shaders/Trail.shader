// Footprints that glow like embers and lead somewhere (Jobs/Trail). Every quad is one print with room round it
// for its light; how far along the way it lies comes with it. Only a stretch ahead of the player shows, and a
// brighter wave runs along it the way to go.
Shader "MedievalCombat/Trail"
{
    Properties
    {
        [NoScaleOffset] _Sole("Left sole (A)", 2D) = "white" {}
        [HDR] _Color("Print", Color) = (1.3, 0.5, 0.1, 1)
        [HDR] _Halo("Light round it", Color) = (0.9, 0.28, 0.05, 1)
        _Along("The player is so far along (m)", Float) = 0
        _Front("It has come so far (m)", Float) = 0
        _Reach("So much of it shows (m)", Float) = 26
        _Shown("Shown", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-60" }

        Pass
        {
            Name "Trail"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off
            Offset -2, -2

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_Sole);
            SAMPLER(sampler_Sole);

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _Halo;
                float _Along;
                float _Front;
                float _Reach;
                half _Shown;
            CBUFFER_END

            // uv: -1..1 over the whole quad; the sole fills the middle of it. s: how far along the way (m).
            struct Attributes { float4 positionOS : POSITION; float3 uvs : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half light : TEXCOORD1;
                half wave : TEXCOORD2;
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uvs.xy;
                float s = input.uvs.z, ahead = s - _Along;
                float begins = smoothstep(0.6, 2.0, ahead);
                float ends = 1.0 - smoothstep(_Reach * 0.6, _Reach, ahead);
                float come = saturate((_Front - s) * 0.5);
                float wave = frac((s - _Time.y * 6.0) / 11.0);
                output.light = (half)(begins * ends * come) * _Shown;
                output.wave = (half)(wave * wave * wave * wave);
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                float2 sole = input.uv * float2(1.0 / 0.46, 1.0 / 0.62) * 0.5 + 0.5; // the quad is 0.34 by 0.6 m (Jobs/Trail)
                half inside = all(sole == saturate(sole)) ? 1.0h : 0.0h;
                half foot = SAMPLE_TEXTURE2D(_Sole, sampler_Sole, sole).a * inside;
                half glow = saturate(1.0h - (half)length(input.uv));
                half halo = glow * glow * (0.3h + 0.45h * input.wave);
                half3 light = _Color.rgb * foot * (0.65h + 0.9h * input.wave) + _Halo.rgb * halo;
                // The ground is scorched round it: it covers as well as glows, or it is lost on snow and sand.
                return half4(light, saturate(foot * 0.95h + glow * 0.55h)) * input.light;
            }
            ENDHLSL
        }
    }
}
