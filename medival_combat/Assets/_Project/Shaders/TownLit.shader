// Weathered surfaces of the medieval town (URP, Forward+): one texture set, aged where it stands.
// Splashed dirt climbs from the ground, rain leaves streaks under the eaves, moss takes what faces
// the sky, and a broad drift in tone keeps one tiling texture from looking the same on every wall.
// Vertex colour: rgb = tint / 2 (0.5 is neutral), a = how much of that ageing shows.
// The normal map needs no tangents: its frame comes from the screen-space derivatives of the UVs.
Shader "MedievalCombat/TownLit"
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
        _Saturation("Colour kept from the base map", Range(0, 1)) = 1
        _Splash("Dirt at the foot", Range(0, 1)) = 0.5
        _Streaks("Rain streaks", Range(0, 1)) = 0.3
        _Moss("Moss", Range(0, 1)) = 0.2
        _MossColor("Moss colour", Color) = (0.2, 0.23, 0.1, 1)
        _Drift("Drift in tone", Range(0, 1)) = 0.3
        _Through("Light shining through", Range(0, 1)) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 2
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Cull [_Cull]

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/PackNormalsTexture.hlsl"
        #include "TownSurface.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half4 _MossColor;
            half _BumpScale;
            half _Smoothness;
            half _Metallic;
            half _Saturation;
            half _Splash;
            half _Streaks;
            half _Moss;
            half _Drift;
            half _Through;
        CBUFFER_END

        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap);
        TEXTURE2D(_MetallicGlossMap);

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
            output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
            output.normalWS = (half3)TransformObjectToWorldNormal(input.normalOS);
            output.positionCS = TransformWorldToHClip(output.positionWS);
            output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
            output.color = half4(input.color.rgb * 2.0h, input.color.a);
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
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"

            half4 Fragment(Varyings input, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                half3 facet = normalize(input.normalWS);
                facet = IS_FRONT_VFACE(face, facet, -facet);
                half3 bump = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BaseMap, input.uv), _BumpScale);
                half3 n = Bend(facet, input.positionWS, input.uv, bump);

                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb;
                albedo = lerp(Luminance(albedo).xxx, albedo, _Saturation) * _BaseColor.rgb * input.color.rgb;
                half smoothness = _Smoothness * SAMPLE_TEXTURE2D(_MetallicGlossMap, sampler_BaseMap, input.uv).a;

                float3 p = input.positionWS;
                half age = input.color.a;
                half upright = saturate(1.0h - abs(facet.y) * 1.4h);
                float2 along = float2(p.x + p.z * 0.6, p.z - p.x * 0.6);
                half broad = (half)Settled(along * 0.23 + p.y * 0.31);
                half fine = (half)Settled(along * 2.1 + p.y * 1.7);

                albedo *= 1.0h + (broad - 0.5h) * _Drift * age * 1.1h;

                // Water runs down in narrow bands that fade before they reach the ground.
                half band = (half)Settled(float2((along.x + along.y) * 5.0, p.y * 0.35)) * (half)Settled(float2((along.x - along.y) * 1.3 + 40.0, p.y * 0.2));
                albedo *= 1.0h - smoothstep(0.24h, 0.6h, band) * _Streaks * upright * age * 0.75h;

                // Mud thrown up by rain and wheels.
                half splash = saturate(1.0h - (half)(p.y / (0.35 + 0.95 * broad)) + (fine - 0.5h) * 0.45h) * upright * _Splash * age;
                albedo = lerp(albedo, Luminance(albedo) * half3(0.62h, 0.49h, 0.35h), splash * 0.8h);

                half damp = saturate(facet.y * 1.3h + 0.15h) + splash * 0.35h;
                half moss = smoothstep(0.0h, 0.22h, damp * _Moss * age * 1.3h - broad * 0.55h - fine * 0.4h + 0.12h * _Moss) * step(0.001h, _Moss);
                albedo = lerp(albedo, _MossColor.rgb * (0.6h + 0.8h * fine), moss * 0.85h);
                smoothness = lerp(smoothness, 0.08h, max(moss, splash));

                InputData data = TownInput(input.positionCS, p, n);
                SurfaceData surface = (SurfaceData)0;
                surface.albedo = albedo;
                surface.metallic = _Metallic;
                surface.smoothness = smoothness;
                surface.occlusion = 1;
                surface.alpha = 1;
                half4 color = (half4)UniversalFragmentPBR(data, surface);
                if (_Through > 0)
                {
                    Light sun = GetMainLight(data.shadowCoord);
                    color.rgb += albedo * sun.color * (sun.shadowAttenuation * _Through * saturate(-dot(facet, sun.direction)));
                }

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
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_instancing

            float3 _LightDirection;
            float3 _LightPosition;

            float4 ShadowVertex(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 p = TransformObjectToWorld(input.positionOS.xyz);
            #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                float3 toLight = normalize(_LightPosition - p);
            #else
                float3 toLight = _LightDirection;
            #endif
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(p, TransformObjectToWorldNormal(input.normalOS), toLight)));
            }

            half4 ShadowFragment() : SV_Target { return 0; }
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
            #pragma multi_compile_instancing

            half DepthFragment(Varyings input) : SV_Target { return input.positionCS.z; }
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
            #pragma multi_compile_instancing

            half4 DepthNormalsFragment(Varyings input, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                half3 n = normalize(input.normalWS);
                return half4(PackNormalWSToTexture(IS_FRONT_VFACE(face, n, -n)), 0);
            }
            ENDHLSL
        }
    }
}
