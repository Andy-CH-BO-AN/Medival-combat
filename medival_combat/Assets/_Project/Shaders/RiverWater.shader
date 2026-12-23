// Natural flowing river water for Unity 6 URP (Forward / Forward+).
// Features:
//  * Dual-layer downstream-scrolling normal ripples + subtle vertex swell
//  * Exact eye-depth Beer-Lambert absorption (clear shallow banks -> rich deep river)
//  * Depth-checked screen-space refraction (SampleSceneColor) with zero foreground bleeding
//  * Schlick Fresnel reflection sampling the scene's ReflectionProbe / HDRI skybox
//  * Main-light sun specular glints + real bridge/tree shadows
//  * Organic animated shoreline & pier foam + soft depth-feathered bank edge
Shader "MedievalCombat/RiverWater"
{
    Properties
    {
        [Normal] _BumpMap("Ripple Normal Map", 2D) = "bump" {}
        _ShallowColor("Shallow Tint", Color) = (0.34, 0.44, 0.36, 1)
        _DeepColor("Deep Water Color", Color) = (0.06, 0.14, 0.16, 1)
        _FoamColor("Foam Color", Color) = (0.90, 0.93, 0.92, 1)
        _RippleScale("Ripple Scale (1/m)", Float) = 0.13
        _NormalStrength("Normal Strength", Range(0, 1.5)) = 0.42
        _FlowSpeed("Flow Speed (m/s)", Float) = 0.55
        _WaveHeight("Surface Swell (m)", Range(0, 0.15)) = 0.025
        _DepthMax("Full Absorption Depth (m)", Float) = 2.4
        _EdgeSoftness("Shore Edge Feather (m)", Float) = 0.28
        _Refraction("Refraction Strength", Range(0, 0.08)) = 0.022
        _FoamDepth("Shore Foam Depth (m)", Float) = 0.42
        _FoamStrength("Foam Intensity", Range(0, 1)) = 0.65
        _ReflectStrength("Reflection Intensity", Range(0, 2)) = 1.05
        _SpecIntensity("Sun Specular Glint", Range(0, 4)) = 1.6
        _SpecPower("Sun Specular Sharpness", Float) = 180
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "RiverWaterForward"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BumpMap_ST;
                half4 _ShallowColor;
                half4 _DeepColor;
                half4 _FoamColor;
                float _RippleScale;
                float _NormalStrength;
                float _FlowSpeed;
                float _WaveHeight;
                float _DepthMax;
                float _EdgeSoftness;
                float _Refraction;
                float _FoamDepth;
                float _FoamStrength;
                float _ReflectStrength;
                float _SpecIntensity;
                float _SpecPower;
            CBUFFER_END

            TEXTURE2D(_BumpMap);
            SAMPLER(sampler_BumpMap);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float4 screenPos  : TEXCOORD1;
                float2 uv         : TEXCOORD2;
                float3 normalWS   : TEXCOORD3;
                float3 tangentWS  : TEXCOORD4;
                float3 bitangentWS: TEXCOORD5;
                half   fogFactor  : TEXCOORD6;
            };

            // Simple smooth value noise for breaking up shoreline foam organically.
            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            Varyings Vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);

                // Subtle flowing surface swell along the river channel.
                float t = _Time.y;
                float swell = sin(posWS.z * 0.55 + t * 1.45 + posWS.x * 0.25) * 0.6
                            + cos(posWS.z * 0.95 + t * 1.9 - posWS.x * 0.45) * 0.4;
                posWS.y += swell * _WaveHeight;

                VertexNormalInputs nrm = GetVertexNormalInputs(input.normalOS, input.tangentOS);
                o.positionWS = posWS;
                o.positionCS = TransformWorldToHClip(posWS);
                o.screenPos = ComputeScreenPos(o.positionCS);
                o.uv = input.uv;
                o.normalWS = nrm.normalWS;
                o.tangentWS = nrm.tangentWS;
                o.bitangentWS = nrm.bitangentWS;
                o.fogFactor = (half)ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 screenUV = input.screenPos.xy / input.screenPos.w;

                // 1. Exact water column depth along the view ray.
                float rawSceneDepth = SampleSceneDepth(screenUV);
                float sceneEyeDepth = LinearEyeDepth(rawSceneDepth, _ZBufferParams);
                float surfaceEyeDepth = LinearEyeDepth(input.positionCS.z, _ZBufferParams);
                float waterDepth = max(0.0, sceneEyeDepth - surfaceEyeDepth);

                // 2. Three rotated, non-commensurate downstream-scrolling normal octaves (zero tiling/grid look!).
                float t = _Time.y;
                float2 baseUV = input.uv * _RippleScale;
                float2 uv1 = baseUV + float2(t * _FlowSpeed * 0.02, t * _FlowSpeed * 0.14);
                // Rotate second & third octaves by irrational angles so ripples look completely organic.
                float2 r2 = float2(baseUV.x * 0.80 - baseUV.y * 0.60, baseUV.x * 0.60 + baseUV.y * 0.80);
                float2 uv2 = r2 * 1.63 + float2(-t * _FlowSpeed * 0.05, t * _FlowSpeed * 0.21) + float2(0.37, 0.71);
                float2 r3 = float2(baseUV.x * 0.60 + baseUV.y * 0.80, -baseUV.x * 0.80 + baseUV.y * 0.60);
                float2 uv3 = r3 * 2.85 + float2(t * _FlowSpeed * 0.04, t * _FlowSpeed * 0.29) + float2(0.19, 0.53);

                float3 n1 = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uv1), _NormalStrength);
                float3 n2 = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uv2), _NormalStrength * 0.65);
                float3 n3 = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uv3), _NormalStrength * 0.35);
                float3 normalTS = normalize(float3(n1.xy + n2.xy + n3.xy, 1.0));

                float3x3 TBN = float3x3(normalize(input.tangentWS), normalize(input.bitangentWS), normalize(input.normalWS));
                float3 normalWS = normalize(mul(normalTS, TBN));
                float3 viewDirWS = GetWorldSpaceNormalizeViewDir(input.positionWS);

                // 3. Depth-checked screen-space refraction (prevents foreground piers/banks from bleeding in).
                float2 refractOffset = normalTS.xy * (_Refraction * saturate(waterDepth * 0.9));
                float2 refractUV = clamp(screenUV + refractOffset, 0.002, 0.998);
                float refractSceneDepth = LinearEyeDepth(SampleSceneDepth(refractUV), _ZBufferParams);
                float refractedDepth = refractSceneDepth - surfaceEyeDepth;
                if (refractedDepth < 0.0)
                {
                    refractUV = screenUV;
                    refractedDepth = waterDepth;
                }

                half3 underwater = SampleSceneColor(refractUV);

                // 4. Physical Beer-Lambert depth absorption: shallow edges stay clear & warm-green, deep channel turns dark river teal.
                float depthT = 1.0 - exp(-max(0.0, refractedDepth) / max(0.05, _DepthMax));
                half3 absorption = exp(-max(0.0, refractedDepth) * half3(1.15, 0.65, 0.52));
                half3 waterTint = lerp(_ShallowColor.rgb, _DeepColor.rgb, depthT);
                half3 bodyColor = lerp(underwater * lerp(half3(1, 1, 1), _ShallowColor.rgb * 1.6, 0.35) * absorption,
                                       waterTint, saturate(depthT * 0.88 + 0.08));

                // 5. Real shadows + diffuse water scatter from main directional sun.
                Light sun = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half shadow = sun.shadowAttenuation * sun.distanceAttenuation;
                half ndotl = saturate(dot(normalWS, sun.direction) * 0.5 + 0.5);
                half3 ambient = SampleSH(normalWS);
                half3 shadedWater = bodyColor * (ambient * 0.85 + sun.color * (ndotl * shadow * 0.45 + 0.35));

                // 6. Schlick Fresnel reflection of skybox & local RiverReflectionProbe.
                half ndotv = saturate(dot(normalWS, viewDirWS));
                half fresnel = 0.03 + 0.97 * pow(1.0 - ndotv, 4.2);
                float3 reflectDir = reflect(-viewDirWS, normalWS);
                reflectDir.y = max(0.02, reflectDir.y); // avoid dark underside reflection artifacts
                half3 envReflect = GlossyEnvironmentReflection(reflectDir, input.positionWS, 0.06, 1.0) * _ReflectStrength;
                // Silty water dulls the blue of the sky it mirrors.
                envReflect = lerp(Luminance(envReflect).xxx * half3(0.95, 1.0, 0.96), envReflect, 0.45);
                // Slightly dampen reflection in shadow so bridge shadows read crisply on the water.
                envReflect *= lerp(0.55, 1.0, shadow);

                // 7. Crisp sun specular glints dancing on the flowing ripples.
                float3 halfVec = normalize(sun.direction + viewDirWS);
                half spec = pow(saturate(dot(normalWS, halfVec)), _SpecPower) * _SpecIntensity * shadow;
                half3 sunGlint = sun.color * spec;

                half3 color = lerp(shadedWater, envReflect, saturate(fresnel * 0.88)) + sunGlint;

                // 8. Organic flowing foam strictly along shorelines, bridge piers & submerged boulders (no mid-stream grid).
                float foamNoise = ValueNoise(input.uv * 0.95 + float2(0.0, t * _FlowSpeed * 0.55)) * 0.6
                                + ValueNoise(input.uv * 2.3 + float2(t * 0.14, t * _FlowSpeed * 0.95)) * 0.4;
                float shoreMask = 1.0 - saturate(waterDepth / max(0.05, _FoamDepth));
                float waveLine = sin(waterDepth * 14.0 - t * 2.2 + foamNoise * 4.0) * 0.5 + 0.5;
                float foam = smoothstep(0.48, 0.82, shoreMask * (0.62 + 0.52 * foamNoise) + shoreMask * waveLine * 0.22);
                float totalFoam = saturate(foam * _FoamStrength);
                half3 litFoam = _FoamColor.rgb * (ambient * 0.65 + sun.color * (0.45 + 0.55 * shadow));
                color = lerp(color, litFoam, totalFoam);

                // 9. Soft feathered shoreline alpha + exponential distance fog.
                half edgeAlpha = saturate(waterDepth / max(0.02, _EdgeSoftness));
                half alpha = max(edgeAlpha, totalFoam * 0.9);
                color = MixFog(color, input.fogFactor);
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
}
