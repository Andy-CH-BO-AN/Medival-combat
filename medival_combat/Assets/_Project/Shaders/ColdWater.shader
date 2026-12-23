// The fjord: dark cold water that mirrors the sky at a low angle, with a broken rim of ice and
// foam along the shore. Vertex colour r = depth (0 at the shore, 1 from 5 m down).
Shader "MedievalCombat/ColdWater"
{
    Properties
    {
        _DeepColor("Deep", Color) = (0.055, 0.115, 0.125, 1)
        _ShallowColor("Shallow", Color) = (0.12, 0.2, 0.2, 1)
        _IceColor("Shore ice", Color) = (0.72, 0.8, 0.86, 1)
        _WaveScale("Wave strength", Range(0, 1)) = 0.22
        _Smoothness("Smoothness", Range(0, 1)) = 0.86
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry+10" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/PackNormalsTexture.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _DeepColor;
            half4 _ShallowColor;
            half4 _IceColor;
            half _WaveScale;
            half _Smoothness;
        CBUFFER_END

        struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; };
        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            half depth : TEXCOORD1;
            half fog : TEXCOORD2;
        };

        Varyings Vertex(Attributes input)
        {
            Varyings output;
            output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
            output.positionCS = TransformWorldToHClip(output.positionWS);
            output.depth = input.color.r;
            output.fog = (half)ComputeFogFactor(output.positionCS.z);
            return output;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"

            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            // Value noise with its slope: x = value, yz = gradient.
            float3 Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * f * (f * (f * 6 - 15) + 10), du = 30 * f * f * (f * (f - 2) + 1);
                float a = Hash(i), b = Hash(i + float2(1, 0)), c = Hash(i + float2(0, 1)), d = Hash(i + 1);
                return float3(a + (b - a) * u.x + (c - a) * u.y + (a - b - c + d) * u.x * u.y,
                    du * (float2(b - a, c - a) + (a - b - c + d) * u.yx));
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                float2 p = input.positionWS.xz;
                float t = _Time.y;
                float away = distance(input.positionWS, _WorldSpaceCameraPos);
                float2 slope = 0;
                // Octaves drop out with distance, before they turn to noise.
                float2 way = float2(0.5, 0.31);
                float size = 0.3, high = 0.8;
                for (int i = 0; i < 6; i++)
                {
                    float2x2 turn = float2x2(cos(i * 1.7), -sin(i * 1.7), sin(i * 1.7), cos(i * 1.7));
                    float2 q = mul(turn, p) * size + way * t * (0.5 + 0.28 * i) + i * 17.3;
                    float keep = saturate(1.6 - away * size * 0.011);
                    slope += mul(Noise(q).yz, turn) * high * keep;
                    size *= 2.07;
                    high *= 0.7;
                }

                half calm = lerp(0.35h, 1.0h, saturate(input.depth * 2.0h));
                half3 view = (half3)GetWorldSpaceNormalizeViewDir(input.positionWS);
                calm *= saturate(0.2h + view.y * 1.6h); // seen low, a steep wave would mirror the ground
                half3 n = normalize(half3(-slope.x * _WaveScale * calm, 1, -slope.y * _WaveScale * calm));
                half3 water = lerp(_ShallowColor.rgb, _DeepColor.rgb, smoothstep(0.02h, 0.7h, input.depth));

                float plates = Noise(p * 0.55).x * 0.6 + Noise(p * 1.7).x * 0.3 + Noise(p * 6.0).x * 0.1;
                half ice = (half)smoothstep(0.0, 0.06, plates - 0.28 - input.depth * 3.2);
                half lap = (half)(smoothstep(0.7, 0.9, Noise(p * 2.4 + t * 0.2).x + 0.25 * sin(input.depth * 70 - t * 1.3)) * saturate(1 - input.depth * 5));
                half3 albedo = lerp(water, _IceColor.rgb, saturate(ice + lap * 0.5h));
                n = normalize(lerp(n, half3(0, 1, 0), ice));

                InputData data = (InputData)0;
                data.positionWS = input.positionWS;
                data.positionCS = input.positionCS;
                data.normalWS = n;
                data.viewDirectionWS = view;
                data.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                data.bakedGI = SampleSH(half3(0, 1, 0));
                data.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                data.shadowMask = half4(1, 1, 1, 1);
                data.preExposureMultiplier = 1;
                SurfaceData surface = (SurfaceData)0;
                surface.albedo = albedo;
                surface.smoothness = lerp(_Smoothness - 0.12h * (half)saturate(away * 0.004), 0.35h, ice);
                surface.occlusion = 1;
                surface.alpha = 1;
                half4 color = (half4)UniversalFragmentPBR(data, surface);
                return half4(MixFog(color.rgb, input.fog), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment DepthFragment
            half DepthFragment(Varyings input) : SV_Target { return input.positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment DepthNormalsFragment
            half4 DepthNormalsFragment(Varyings input) : SV_Target { return half4(PackNormalWSToTexture(float3(0, 1, 0)), 0); }
            ENDHLSL
        }
    }
}
