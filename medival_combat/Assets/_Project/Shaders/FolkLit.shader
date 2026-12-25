// Townspeople (URP, Forward+): one body with everything worn on it, dyed by a mask, so that few models make many people.
// Mask: r = hair, g = the first cloth, b = the second; what is left of the sum is skin, leather and the like.
// Its alpha holds two things: nothing under 0.1 is there at all (between tufts of fur and strands of hair), and
// from 0.2 to 1 it is the smoothness.
// The normal map needs no tangents: its frame comes from the screen-space derivatives of the UVs.
Shader "MedievalCombat/FolkLit"
{
    Properties
    {
        [MainTexture] _BaseMap("Undyed", 2D) = "white" {}
        [MainColor] _BaseColor("Colour over all", Color) = (1, 1, 1, 1)
        [Normal] _BumpMap("Normal map", 2D) = "bump" {}
        _BumpScale("Normal strength", Range(0, 2)) = 1
        _MaskMap("Hair (R), cloth (G, B), smoothness and cover (A)", 2D) = "white" {}
        _Smoothness("Smoothness", Range(0, 1)) = 1
        [HDR] _Hair("Hair", Color) = (1, 1, 1, 1)
        [HDR] _Dye1("First cloth", Color) = (1, 1, 1, 1)
        [HDR] _Dye2("Second cloth", Color) = (1, 1, 1, 1)
        [HDR] _Skin("Skin and the rest", Color) = (1, 1, 1, 1)
        [Toggle(_FUR)] _Fur("Has fur or loose hair", Float) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/PackNormalsTexture.hlsl"
        #include "TownSurface.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half4 _Hair;
            half4 _Dye1;
            half4 _Dye2;
            half4 _Skin;
            half _BumpScale;
            half _Smoothness;
            half _Fur;
        CBUFFER_END

        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap);
        TEXTURE2D(_MaskMap); SAMPLER(sampler_MaskMap);

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float2 uv : TEXCOORD0;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float2 uv : TEXCOORD0;
            float3 positionWS : TEXCOORD1;
            half3 normalWS : TEXCOORD2;
            half fog : TEXCOORD3;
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
            output.fog = (half)ComputeFogFactor(output.positionCS.z);
            return output;
        }

        // Far off the strands run together, and a low threshold keeps the fur full there.
        // The mask brings its own sampler: Metal refuses one whose texture the pass never reads, and only ForwardLit reads _BaseMap.
        void Cut(float2 uv)
        {
        #if defined(_FUR)
            clip(SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, uv).a - 0.1h);
        #endif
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
            #pragma shader_feature_local_fragment _FUR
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
                half4 mask = SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, input.uv);
            #if defined(_FUR)
                clip(mask.a - 0.1h);
            #endif
                half3 facet = normalize(input.normalWS);
                facet = IS_FRONT_VFACE(face, facet, -facet);
                half3 bump = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BaseMap, input.uv), _BumpScale);
                half3 n = Bend(facet, input.positionWS, input.uv, bump);

                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb * _BaseColor.rgb;
                albedo *= lerp(half3(1, 1, 1), _Hair.rgb, mask.r) * lerp(half3(1, 1, 1), _Dye1.rgb, mask.g) * lerp(half3(1, 1, 1), _Dye2.rgb, mask.b);
                albedo *= lerp(_Skin.rgb, half3(1, 1, 1), saturate(mask.r + mask.g + mask.b));

                InputData data = TownInput(input.positionCS, input.positionWS, n);
                SurfaceData surface = (SurfaceData)0;
                surface.albedo = saturate(albedo);
                surface.smoothness = saturate((mask.a - 0.2h) / 0.8h) * _Smoothness;
                surface.occlusion = 1;
                surface.alpha = 1;
                half4 color = (half4)UniversalFragmentPBR(data, surface);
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
            #pragma shader_feature_local_fragment _FUR
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_instancing

            float3 _LightDirection;
            float3 _LightPosition;

            struct Shade
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Shade ShadowVertex(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Shade output;
                float3 p = TransformObjectToWorld(input.positionOS.xyz);
            #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                float3 toLight = normalize(_LightPosition - p);
            #else
                float3 toLight = _LightDirection;
            #endif
                output.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(p, TransformObjectToWorldNormal(input.normalOS), toLight)));
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return output;
            }

            half4 ShadowFragment(Shade input) : SV_Target
            {
                Cut(input.uv);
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
            #pragma shader_feature_local_fragment _FUR
            #pragma multi_compile_instancing

            half DepthFragment(Varyings input) : SV_Target
            {
                Cut(input.uv);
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
            #pragma shader_feature_local_fragment _FUR
            #pragma multi_compile_instancing

            half4 DepthNormalsFragment(Varyings input, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                Cut(input.uv);
                half3 n = normalize(input.normalWS);
                return half4(PackNormalWSToTexture(IS_FRONT_VFACE(face, n, -n)), 0);
            }
            ENDHLSL
        }
    }
}
