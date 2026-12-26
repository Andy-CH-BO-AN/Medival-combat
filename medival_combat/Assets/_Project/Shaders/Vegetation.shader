// Grass and leaves for the open field (URP, forward+).
//  * _FIELD_GRASS: blades stand on the ground read from the field map (height, how much grass,
//    how dry), so one chunk mesh fits any slope, and shrink into the ground at the far end.
//  * _ALPHATEST_ON: leaf sprays and distant tufts are cut out of a texture.
// Vertex colour: r = tint, g = light reaching it (0 deep in the crown or at the root), a = sway.
Shader "MedievalCombat/Vegetation"
{
    Properties
    {
        [MainTexture] _BaseMap("Base map (cut out)", 2D) = "white" {}
        [MainColor] _BaseColor("Colour", Color) = (0.4, 0.5, 0.2, 1)
        _DryColor("Colour where dry", Color) = (0.6, 0.55, 0.3, 1)
        _GroundColor("Colour of the ground, far away", Color) = (0.4, 0.46, 0.27, 1)
        _Cutoff("Alpha cutoff", Range(0, 1)) = 0.45
        _Through("Light shining through", Range(0, 2)) = 0.6
        _Sway("Sway (m)", Range(0, 1)) = 0.1
        _FadeStart("Blends into the ground from (m)", Float) = 90
        _FadeEnd("Gone at (m)", Float) = 125
        [Toggle(_FIELD_GRASS)] _FieldGrass("Stands on the field map", Float) = 0
        [Toggle(_ALPHATEST_ON)] _AlphaClip("Cut out", Float) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/PackNormalsTexture.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half4 _DryColor;
            half4 _GroundColor;
            half _Cutoff;
            half _Through;
            half _Sway;
            float _FadeStart;
            float _FadeEnd;
        CBUFFER_END

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);
        // r: height, g: grass (0-1), b: dryness. Set by the Grassland component.
        TEXTURE2D(_FieldMap);
        SAMPLER(sampler_FieldMap);
        float4 _FieldMapMiddle; // xy: world xz of its middle
        float4 _FieldMapScale; // xy: world xz to uv scale, z: uv offset, w: metres of height 1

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
            half4 tint : TEXCOORD3; // rgb, light reaching it
            half fog : TEXCOORD4;
            UNITY_VERTEX_INPUT_INSTANCE_ID
            UNITY_VERTEX_OUTPUT_STEREO
        };

        float3 Wind(float3 p, half weight)
        {
            float t = _Time.y;
            float gust = 0.55 + 0.45 * sin(dot(p.xz, float2(0.055, 0.035)) - t * 0.9);
            float2 flutter = float2(sin(dot(p.xz, float2(1.1, 0.7)) + t * 2.6), cos(dot(p.xz, float2(0.6, -1.3)) + t * 3.1));
            return float3(gust + 0.35 * flutter.x, 0, 0.45 * gust + 0.35 * flutter.y) * (_Sway * weight * weight);
        }

        // World position, normal and tint of a vertex, the same in every pass.
        void Grow(Attributes input, out float3 p, out half3 n, out half4 tint)
        {
            p = TransformObjectToWorld(input.positionOS.xyz);
            n = (half3)TransformObjectToWorldNormal(input.normalOS);
            half3 color = _BaseColor.rgb;
        #if defined(_FIELD_GRASS)
            float2 uv = (p.xz - _FieldMapMiddle.xy) * _FieldMapScale.xy + _FieldMapScale.z;
            float4 field = SAMPLE_TEXTURE2D_LOD(_FieldMap, sampler_FieldMap, uv, 0);
            float2 step = float2(_FieldMapScale.x, 0) * 1.6;
            float east = SAMPLE_TEXTURE2D_LOD(_FieldMap, sampler_FieldMap, uv + step.xy, 0).r;
            float north = SAMPLE_TEXTURE2D_LOD(_FieldMap, sampler_FieldMap, uv + step.yx, 0).r;
            float3 up = normalize(float3((field.r - east) * _FieldMapScale.w / 1.6, 1, (field.r - north) * _FieldMapScale.w / 1.6));
            float distant = distance(p.xz, _WorldSpaceCameraPos.xz);
            float fade = saturate((distant - _FadeStart) / max(1e-3, _FadeEnd - _FadeStart));
            float tall = input.positionOS.y * field.g * (1 - fade);
            // Sunk a little, so no root shows on a bump the map is too coarse for.
            // Where nothing grows (under water, on a road) it goes right down out of sight.
            p.y = field.r * _FieldMapScale.w + tall - 0.03 - 3 * (1 - smoothstep(0.0, 0.05, field.g));
            n = (half3)normalize(lerp(up, n, 0.25));
            color = lerp(color, _DryColor.rgb, saturate(field.b + (input.color.r - 0.5) * 0.5));
            half toGround = (half)saturate(smoothstep(_FadeStart * 0.15, _FadeEnd, distant));
            color = lerp(color, _GroundColor.rgb, toGround * 0.8h);
            half lit = lerp(lerp(0.45h, 1.0h, input.color.g), 0.95h, toGround);
        #else
            color = lerp(color, _DryColor.rgb, input.color.r * input.color.r * 0.6h);
            half lit = lerp(0.45h, 1.0h, input.color.g);
        #endif
            p += Wind(p, input.color.a);
            tint = half4(color * lerp(0.82h, 1.18h, input.color.r), lit);
        }

        void Cut(Varyings input)
        {
        #if defined(_ALPHATEST_ON)
            clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).a - _Cutoff);
        #endif
            LODFadeCrossFade(input.positionCS);
        }

        Varyings Vertex(Attributes input)
        {
            Varyings output = (Varyings)0;
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_TRANSFER_INSTANCE_ID(input, output);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
            Grow(input, output.positionWS, output.normalWS, output.tint);
            output.positionCS = TransformWorldToHClip(output.positionWS);
            output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
            output.fog = (half)ComputeFogFactor(output.positionCS.z);
            return output;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma shader_feature_local_vertex _FIELD_GRASS
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"

            half4 Fragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Cut(input);
                half3 albedo = input.tint.rgb;
            #if defined(_ALPHATEST_ON)
                albedo *= SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb * 2.0h;
            #endif
                half3 n = normalize(input.normalWS);
                half3 view = (half3)GetWorldSpaceNormalizeViewDir(input.positionWS);
                Light sun = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half shadow = sun.shadowAttenuation * sun.distanceAttenuation;
                half facing = dot(n, sun.direction);
                half direct = saturate(facing * 0.7h + 0.3h);
                half through = _Through * pow(saturate(dot(view, -sun.direction)), 4.0h) * saturate(0.6h - 0.4h * facing + 0.2h);
                half3 light = sun.color * (shadow * input.tint.a * (direct + through));
                half ambient = input.tint.a;
            #if defined(_SCREEN_SPACE_OCCLUSION)
                AmbientOcclusionFactor ao = GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(input.positionCS));
                ambient *= ao.indirectAmbientOcclusion;
                light *= ao.directAmbientOcclusion;
            #endif
                half3 color = albedo * (light + SampleSH(n) * ambient);
                return half4(MixFog(color, input.fog), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex ShadowVertex
            #pragma fragment ShadowFragment
            #pragma shader_feature_local_vertex _FIELD_GRASS
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma multi_compile _ LOD_FADE_CROSSFADE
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
                Cut(input);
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
            #pragma target 3.0
            #pragma vertex Vertex
            #pragma fragment DepthFragment
            #pragma shader_feature_local_vertex _FIELD_GRASS
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing

            half DepthFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Cut(input);
                return input.positionCS.z;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vertex
            #pragma fragment DepthNormalsFragment
            #pragma shader_feature_local_vertex _FIELD_GRASS
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing

            half4 DepthNormalsFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Cut(input);
                return half4(PackNormalWSToTexture(normalize(input.normalWS)), 0);
            }
            ENDHLSL
        }
    }
}
