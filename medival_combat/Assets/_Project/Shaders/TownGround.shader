// The ground of the medieval town (URP, Forward+): grass, trodden earth, dug soil and wet mud on
// one mesh, blended by noise so no path has a ruler-straight edge.
// Vertex colour: r = bare earth, g = dug soil, b = wet mud, a = how dry the grass is.
Shader "MedievalCombat/TownGround"
{
    Properties
    {
        [MainColor] _BaseColor("Colour (weather)", Color) = (1, 1, 1, 1)
        _Smoothness("Wetness (weather)", Range(0, 1)) = 0
        _BaseMap("Grass", 2D) = "white" {}
        [Normal] _BumpMap("Grass normal", 2D) = "bump" {}
        _EarthMap("Earth", 2D) = "white" {}
        [Normal] _EarthBumpMap("Earth normal", 2D) = "bump" {}
        _GrassColor("Grass colour", Color) = (0.6, 0.9, 0.5, 1)
        _DryColor("Dry grass colour", Color) = (1, 1, 0.6, 1)
        _EarthColor("Earth colour", Color) = (0.7, 0.7, 0.7, 1)
        _SoilColor("Dug soil colour", Color) = (0.4, 0.35, 0.3, 1)
        _MudColor("Mud colour", Color) = (0.35, 0.32, 0.28, 1)
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/PackNormalsTexture.hlsl"
        #include "TownSurface.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            float4 _EarthMap_ST;
            half4 _BaseColor;
            half4 _GrassColor;
            half4 _DryColor;
            half4 _EarthColor;
            half4 _SoilColor;
            half4 _MudColor;
            half _Smoothness;
        CBUFFER_END

        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap);
        TEXTURE2D(_EarthMap);
        TEXTURE2D(_EarthBumpMap);

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            half4 color : COLOR;
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            half3 normalWS : TEXCOORD1;
            half4 color : TEXCOORD2;
            half fog : TEXCOORD3;
        };

        Varyings Vertex(Attributes input)
        {
            Varyings output = (Varyings)0;
            output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
            output.normalWS = (half3)TransformObjectToWorldNormal(input.normalOS);
            output.positionCS = TransformWorldToHClip(output.positionWS);
            output.color = input.color;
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
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"

            // Two turned copies at different scales, so the tile's repeat does not show.
            half3 Twice(TEXTURE2D_PARAM(map, smp), float2 uv, half mixed)
            {
                float2 turned = float2(uv.x * 0.79 - uv.y * 0.61, uv.x * 0.61 + uv.y * 0.79) * 0.37 + 0.31;
                return lerp(SAMPLE_TEXTURE2D(map, smp, uv).rgb, SAMPLE_TEXTURE2D(map, smp, turned).rgb, mixed);
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                float3 p = input.positionWS;
                half3 up = normalize(input.normalWS);
                half broad = (half)Settled(p.xz * 0.11);
                half middle = (half)Settled(p.xz * 0.62 + 13.0);
                half fine = (half)Settled(p.xz * 3.7 + 29.0);
                half torn = (middle - 0.5h) * 0.75h + (fine - 0.5h) * 0.55h;

                float2 grassAt = p.xz * _BaseMap_ST.xy, earthAt = p.xz * _EarthMap_ST.xy;
                half3 grass = Twice(TEXTURE2D_ARGS(_BaseMap, sampler_BaseMap), grassAt, 0.25h + 0.5h * middle);
                half dry = saturate(input.color.a + (broad - 0.5h) * 0.7h);
                grass *= lerp(_GrassColor.rgb, _DryColor.rgb, dry) * (0.78h + 0.44h * middle);
                half3 earth = Twice(TEXTURE2D_ARGS(_EarthMap, sampler_BaseMap), earthAt, 0.2h + 0.5h * broad);
                earth = lerp(Luminance(earth).xxx, earth, 0.62h); // the scanned soil is redder than this valley's
                half3 trodden = earth * _EarthColor.rgb * (0.72h + 0.36h * middle + 0.2h * broad);

                half bare = smoothstep(0.36h, 0.64h, input.color.r + torn * (1.0h - abs(input.color.r * 2.0h - 1.0h) * 0.75h));
                half soil = smoothstep(0.35h, 0.65h, input.color.g + torn * 0.5h);
                half mud = smoothstep(0.3h, 0.7h, input.color.b + torn * 0.7h);
                half3 albedo = lerp(grass, trodden, bare);
                albedo = lerp(albedo, earth * _SoilColor.rgb * (0.7h + 0.6h * fine), soil);
                albedo = lerp(albedo, earth * _MudColor.rgb, mud);

                float2 near = saturate(1.6 - fwidth(p.xz) * 12.0);
                half3 grassBump = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BaseMap, grassAt), 1.0h);
                half3 earthBump = UnpackNormalScale(SAMPLE_TEXTURE2D(_EarthBumpMap, sampler_BaseMap, earthAt), 1.25h);
                half3 bump = lerp(grassBump, earthBump, max(bare, max(soil, mud)));
                half3 n = normalize(up + half3(bump.x, 0, bump.y) * (half)min(near.x, near.y));

                // The weather's boost wets the low places first.
                half smoothness = lerp(0.06h, 0.12h, bare);
                smoothness = lerp(smoothness, 0.42h, mud * 0.8h);
                smoothness = saturate(smoothness + _Smoothness * (0.35h + 0.9h * smoothstep(0.45h, 0.3h, middle) * bare));

                InputData data = TownInput(input.positionCS, p, n);
                SurfaceData surface = (SurfaceData)0;
                surface.albedo = albedo * _BaseColor.rgb;
                surface.smoothness = smoothness;
                surface.occlusion = 1;
                surface.alpha = 1;
                return half4(MixFog(UniversalFragmentPBR(data, surface).rgb, input.fog), 1);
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
            half4 DepthNormalsFragment(Varyings input) : SV_Target { return half4(PackNormalWSToTexture(normalize(input.normalWS)), 0); }
            ENDHLSL
        }
    }
}
