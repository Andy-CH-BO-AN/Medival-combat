// Lit surfaces of the winter town (URP, Forward+): one texture set, with snow lying on whatever
// faces up. Vertex colour: rgb = tint / 2 (0.5 is neutral), a = how much snow may lie here.
//  * _ALPHATEST_ON: cut-out branches, drawn from both sides, with a little light through them.
// The normal map needs no tangents: its frame comes from the screen-space derivatives of the UVs.
Shader "MedievalCombat/SnowLit"
{
    Properties
    {
        [MainTexture] _BaseMap("Base map", 2D) = "white" {}
        [MainColor] _BaseColor("Colour", Color) = (1, 1, 1, 1)
        [Normal] _BumpMap("Normal map", 2D) = "bump" {}
        _BumpScale("Normal strength", Range(0, 2)) = 1
        _MetallicGlossMap("Smoothness (A)", 2D) = "white" {}
        _Smoothness("Smoothness", Range(0, 1)) = 0.5
        _Metallic("Metallic", Range(0, 1)) = 0
        _SnowMap("Snow", 2D) = "white" {}
        _SnowColor("Snow colour", Color) = (1, 1, 1, 1)
        _SnowAmount("Snow", Range(0, 1)) = 0.7
        _SnowSlope("Snow from this steepness (normal y)", Range(0, 1)) = 0.35
        _Cutoff("Alpha cutoff", Range(0, 1)) = 0.4
        _Through("Light shining through", Range(0, 1)) = 0
        _Sway("Sway (m)", Range(0, 0.5)) = 0
        [Toggle(_ALPHATEST_ON)] _AlphaClip("Cut out", Float) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 2
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Cull [_Cull]

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/PackNormalsTexture.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            float4 _SnowMap_ST;
            half4 _SnowColor;
            half _BumpScale;
            half _Smoothness;
            half _Metallic;
            half _SnowAmount;
            half _SnowSlope;
            half _Cutoff;
            half _Through;
            half _Sway;
        CBUFFER_END

        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap);
        TEXTURE2D(_MetallicGlossMap);
        TEXTURE2D(_SnowMap); SAMPLER(sampler_SnowMap);

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float2 uv : TEXCOORD0;
            half4 color : COLOR;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float2 uv : TEXCOORD0;
            float3 positionWS : TEXCOORD1;
            half3 normalWS : TEXCOORD2;
            half4 color : TEXCOORD3;
            half fog : TEXCOORD4;
            UNITY_VERTEX_INPUT_INSTANCE_ID
            UNITY_VERTEX_OUTPUT_STEREO
        };

        Varyings Vertex(Attributes input)
        {
            Varyings output = (Varyings)0;
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_TRANSFER_INSTANCE_ID(input, output);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
            float3 p = TransformObjectToWorld(input.positionOS.xyz);
        #if defined(_ALPHATEST_ON)
            float t = _Time.y;
            p.xz += (half)(_Sway * input.color.a) * float2(sin(dot(p.xz, float2(0.21, 0.13)) + t * 0.8), cos(dot(p.xz, float2(0.17, -0.23)) + t * 0.9));
        #endif
            output.positionWS = p;
            output.normalWS = (half3)TransformObjectToWorldNormal(input.normalOS);
            output.positionCS = TransformWorldToHClip(p);
            output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
            output.color = half4(input.color.rgb * 2.0h, input.color.a);
            output.fog = (half)ComputeFogFactor(output.positionCS.z);
            return output;
        }

        half4 Base(Varyings input)
        {
            half4 base = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
        #if defined(_ALPHATEST_ON)
            clip(base.a - _Cutoff);
        #endif
            LODFadeCrossFade(input.positionCS);
            return base;
        }

        float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
        float Noise(float2 p)
        {
            float2 i = floor(p), f = frac(p);
            f = f * f * (3 - 2 * f);
            return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1), f.x), f.y);
        }

        // The normal map's bend, in a frame built from how the UVs run across the screen.
        half3 Bend(half3 n, float3 p, float2 uv, half3 normalTS)
        {
            float3 dpx = ddx(p), dpy = ddy(p);
            float2 dux = ddx(uv), duy = ddy(uv);
            float3 r1 = cross(dpy, n), r2 = cross(n, dpx);
            float3 t = r1 * dux.x + r2 * duy.x, b = r1 * dux.y + r2 * duy.y;
            float s = rsqrt(max(max(dot(t, t), dot(b, b)), 1e-20)) * (dot(cross(dpx, dpy), n) < 0 ? -1 : 1);
            return (half3)normalize(t * s * normalTS.x + b * s * normalTS.y + n * normalTS.z);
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
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma shader_feature_local_vertex _ALPHATEST_ON
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"

            half4 Fragment(Varyings input, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                half4 base = Base(input);
                half3 n = normalize(input.normalWS);
            #if !defined(_ALPHATEST_ON)
                n = IS_FRONT_VFACE(face, n, -n);
            #endif
                half3 up = n;
                half3 bump = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BaseMap, input.uv), _BumpScale);
                n = Bend(n, input.positionWS, input.uv, bump);

                half3 albedo = base.rgb * _BaseColor.rgb * input.color.rgb;
                half smoothness = _Smoothness * SAMPLE_TEXTURE2D(_MetallicGlossMap, sampler_BaseMap, input.uv).a;
                half snow = 0;
            #if !defined(_ALPHATEST_ON)
                half lying = saturate((up.y - _SnowSlope) / max(0.05h, 0.85h - _SnowSlope)) * input.color.a * _SnowAmount;
                float2 at = input.positionWS.xz + input.positionWS.y * 0.7;
                // Each octave settles to its average before it is finer than the pixels.
                float3 seen = saturate(1.4 - max(fwidth(at.x), fwidth(at.y)) * float3(1.3, 5.1, 17.0) * 1.6);
                half patch = (half)(0.6 * lerp(0.5, Noise(at * 1.3), seen.x) + 0.28 * lerp(0.5, Noise(at * 5.1), seen.y) + 0.12 * lerp(0.5, Noise(at * 17.0), seen.z));
                snow = smoothstep(0.0h, 0.16h, lying * 1.25h - patch - (1 - n.y) * 0.25h);
                half3 cover = SAMPLE_TEXTURE2D(_SnowMap, sampler_SnowMap, input.positionWS.xz * _SnowMap_ST.xy).rgb * _SnowColor.rgb;
                albedo = lerp(albedo, cover, snow);
                n = normalize(lerp(n, up, snow * 0.8h));
                smoothness = lerp(smoothness, 0.18h, snow);
            #endif

                InputData data = (InputData)0;
                data.positionWS = input.positionWS;
                data.positionCS = input.positionCS;
                data.normalWS = n;
                data.viewDirectionWS = (half3)GetWorldSpaceNormalizeViewDir(input.positionWS);
                data.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                data.bakedGI = SampleSH(n);
                data.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                data.shadowMask = half4(1, 1, 1, 1);
                data.preExposureMultiplier = 1;

                SurfaceData surface = (SurfaceData)0;
                surface.albedo = albedo;
                surface.metallic = _Metallic * (1 - snow);
                surface.smoothness = smoothness;
                surface.occlusion = 1;
                surface.alpha = 1;
                half4 color = (half4)UniversalFragmentPBR(data, surface);
            #if defined(_ALPHATEST_ON)
                Light sun = GetMainLight(data.shadowCoord);
                color.rgb += albedo * sun.color * (sun.shadowAttenuation * _Through * pow(saturate(dot(data.viewDirectionWS, -sun.direction)), 3.0h));
            #endif
                return half4(MixFog(color.rgb, input.fog), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ShadowVertex
            #pragma fragment ShadowFragment
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile_fragment _ LOD_FADE_CROSSFADE
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_instancing

            float3 _LightDirection;
            float3 _LightPosition;

            Varyings ShadowVertex(Attributes input)
            {
                Varyings output = Vertex(input);
            #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                float3 toLight = normalize(_LightPosition - output.positionWS);
            #else
                float3 toLight = _LightDirection;
            #endif
                output.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(output.positionWS, output.normalWS, toLight)));
                return output;
            }

            half4 ShadowFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Base(input);
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vertex
            #pragma fragment DepthFragment
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile_fragment _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing

            half DepthFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Base(input);
                return input.positionCS.z;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vertex
            #pragma fragment DepthNormalsFragment
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile_fragment _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing

            half4 DepthNormalsFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Base(input);
                return half4(PackNormalWSToTexture(normalize(input.normalWS)), 0);
            }
            ENDHLSL
        }
    }
}
