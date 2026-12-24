// Up to six wounds, drawn over a body (or a shield) as one more material. Each is a place in the world
// that MedievalCombat.Feedback.Wounds carries along with the bone it is on: a cut with a torn edge, and
// blood running from it. The first pass tints what is already there, so it takes the light the body stands
// in; the second adds a little of its own colour, or it would be lost on black cloth and dark steel.
Shader "MedievalCombat/Wounds"
{
    Properties
    {
        [HDR] _Blood("Blood", Color) = (0.95, 0.07, 0.05, 1)
        [HDR] _Gash("Open cut", Color) = (0.3, 0.012, 0.01, 1)
        [HDR] _Scuff("Scuffed edge", Color) = (2.2, 2.0, 1.75, 1)
        [HDR] _Scratch("Scratch", Color) = (0.22, 0.19, 0.17, 1)
        _BloodAdds("Blood adds", Color) = (0.12, 0.004, 0.003, 1)
        _ScuffAdds("Scuff adds", Color) = (0.07, 0.065, 0.055, 1)
        _Through("Seen from both sides", Float) = 0
        [HideInInspector] _At0("", Vector) = (0, 0, 0, 0)
        [HideInInspector] _Out0("", Vector) = (0, 0, 1, 0)
        [HideInInspector] _Cut0("", Vector) = (1, 0, 0, 0.1)
        [HideInInspector] _Run0("", Vector) = (0, -1, 0, 0)
        [HideInInspector] _At1("", Vector) = (0, 0, 0, 0)
        [HideInInspector] _Out1("", Vector) = (0, 0, 1, 0)
        [HideInInspector] _Cut1("", Vector) = (1, 0, 0, 0.1)
        [HideInInspector] _Run1("", Vector) = (0, -1, 0, 0)
        [HideInInspector] _At2("", Vector) = (0, 0, 0, 0)
        [HideInInspector] _Out2("", Vector) = (0, 0, 1, 0)
        [HideInInspector] _Cut2("", Vector) = (1, 0, 0, 0.1)
        [HideInInspector] _Run2("", Vector) = (0, -1, 0, 0)
        [HideInInspector] _At3("", Vector) = (0, 0, 0, 0)
        [HideInInspector] _Out3("", Vector) = (0, 0, 1, 0)
        [HideInInspector] _Cut3("", Vector) = (1, 0, 0, 0.1)
        [HideInInspector] _Run3("", Vector) = (0, -1, 0, 0)
        [HideInInspector] _At4("", Vector) = (0, 0, 0, 0)
        [HideInInspector] _Out4("", Vector) = (0, 0, 1, 0)
        [HideInInspector] _Cut4("", Vector) = (1, 0, 0, 0.1)
        [HideInInspector] _Run4("", Vector) = (0, -1, 0, 0)
        [HideInInspector] _At5("", Vector) = (0, 0, 0, 0)
        [HideInInspector] _Out5("", Vector) = (0, 0, 1, 0)
        [HideInInspector] _Cut5("", Vector) = (1, 0, 0, 0.1)
        [HideInInspector] _Run5("", Vector) = (0, -1, 0, 0)
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-60" }

        HLSLINCLUDE
        #pragma target 3.5
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _Blood;
            half4 _Gash;
            half4 _Scuff;
            half4 _Scratch;
            half4 _BloodAdds;
            half4 _ScuffAdds;
            float _Through;
            float4 _At0; float4 _Out0; float4 _Cut0; float4 _Run0;
            float4 _At1; float4 _Out1; float4 _Cut1; float4 _Run1;
            float4 _At2; float4 _Out2; float4 _Cut2; float4 _Run2;
            float4 _At3; float4 _Out3; float4 _Cut3; float4 _Run3;
            float4 _At4; float4 _Out4; float4 _Cut4; float4 _Run4;
            float4 _At5; float4 _Out5; float4 _Cut5; float4 _Run5;
        CBUFFER_END

        struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            float3 normalWS : TEXCOORD1;
        };

        Varyings Vertex(Attributes input)
        {
            Varyings output;
            output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
            output.positionCS = TransformWorldToHClip(output.positionWS);
            output.normalWS = TransformObjectToWorldNormal(input.normalOS);
            return output;
        }

        float Hash(float2 p)
        {
            p = frac(p * float2(0.1031, 0.1030) + 0.5);
            p += dot(p, p.yx + 33.33);
            return frac((p.x + p.y) * p.x);
        }

        float Noise(float2 p)
        {
            float2 cell = floor(p), f = frac(p);
            f = f * f * (3.0 - 2.0 * f);
            return lerp(lerp(Hash(cell), Hash(cell + float2(1, 0)), f.x),
                lerp(Hash(cell + float2(0, 1)), Hash(cell + float2(1, 1)), f.x), f.y);
        }

        // at: where, and half its width; face: out of the body, and how deep it is looked for along that way (m),
        // below zero for a scuff, 10 more for one that goes all round a limb; along: the way of the cut, and half
        // its length; run: down, and how far it has run. bled, scuffed: all of it, its middle.
        void Mark(float4 at, float4 face, float4 along, float4 run, float3 position, float3 normal, float seed,
            inout float2 bled, inout float2 scuffed)
        {
            if (at.w <= 0.0)
            {
                return;
            }

            float3 from = position - at.xyz;
            float deep = abs(face.w), bleeds = step(0.0, face.w);
            float girdle = step(10.0, deep);
            deep -= 10.0 * girdle;
            // Only the skin that faces out here, not the far side nor an arm held in front of it.
            float here = (1.0 - smoothstep(deep * 0.65, deep, abs(dot(from, face.xyz))))
                * max(max(_Through, girdle), smoothstep(0.0, 0.3, dot(normal, face.xyz)));
            if (here <= 0.0)
            {
                return;
            }

            float2 on = float2(dot(from, along.xyz), dot(from, cross(face.xyz, along.xyz)));
            float torn = Noise(on * 60.0 + seed) * 0.65 + Noise(on * 170.0 + seed) * 0.35 - 0.5;
            float all = 1.0 - smoothstep(0.6, 1.0, length(on / float2(along.w, at.w)) + torn * 0.8);
            float middle = 1.0 - smoothstep(0.15, 0.4, length(on / float2(along.w, at.w * 0.55)) + torn * 0.4);

            float down = dot(from, run.xyz), aside = dot(from, cross(face.xyz, run.xyz));
            float lane = aside / max(at.w, 0.001) * 1.5 + 0.5;
            float which = floor(lane);
            float off = abs(lane - which - 0.5) / 1.5 * at.w + (Noise(float2(down * 40.0, which + seed)) - 0.5) * 0.004;
            float reach = run.w * (0.35 + 0.65 * Hash(float2(which, seed)));
            float runs = step(0.0, down) * step(abs(which), 1.0) * (1.0 - smoothstep(0.003, 0.006, off)) * (1.0 - smoothstep(0.9, 1.0, down / max(reach, 0.0001)));

            float2 mark = float2(max(all, runs * step(0.0001, run.w)), middle) * here;
            bled = max(bled, mark * bleeds);
            scuffed = max(scuffed, mark * (1.0 - bleeds));
        }

        // x: how much there is, y: of it, how much is its open middle; first the blood, then the scuffs.
        void Marks(Varyings input, out float2 bled, out float2 scuffed)
        {
            float3 normal = normalize(input.normalWS);
            bled = 0.0;
            scuffed = 0.0;
            Mark(_At0, _Out0, _Cut0, _Run0, input.positionWS, normal, 0 * 7.3, bled, scuffed);
            Mark(_At1, _Out1, _Cut1, _Run1, input.positionWS, normal, 1 * 7.3, bled, scuffed);
            Mark(_At2, _Out2, _Cut2, _Run2, input.positionWS, normal, 2 * 7.3, bled, scuffed);
            Mark(_At3, _Out3, _Cut3, _Run3, input.positionWS, normal, 3 * 7.3, bled, scuffed);
            Mark(_At4, _Out4, _Cut4, _Run4, input.positionWS, normal, 4 * 7.3, bled, scuffed);
            Mark(_At5, _Out5, _Cut5, _Run5, input.positionWS, normal, 5 * 7.3, bled, scuffed);
        }
        ENDHLSL

        Pass
        {
            Name "Tint"
            Tags { "LightMode" = "UniversalForward" }
            Blend DstColor OneMinusSrcAlpha // what is there, times the tint
            ZWrite Off
            ZTest LEqual
            Offset -1, -1

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment

            half4 Fragment(Varyings input) : SV_Target
            {
                float2 bled, scuffed;
                Marks(input, bled, scuffed);
                half3 blood = lerp(_Blood.rgb, _Gash.rgb, (half)bled.y);
                half3 scuff = lerp(_Scuff.rgb, _Scratch.rgb, (half)scuffed.y);
                half3 tint = lerp(scuff, blood, (half)step(scuffed.x, bled.x));
                half much = (half)saturate(max(bled.x, scuffed.x));
                return half4(tint * much, much);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Add"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Blend One One
            ZWrite Off
            ZTest LEqual
            Offset -1, -1

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment

            half4 Fragment(Varyings input) : SV_Target
            {
                float2 bled, scuffed;
                Marks(input, bled, scuffed);
                half3 own = lerp(_ScuffAdds.rgb * (half)(scuffed.x * (1.0 - scuffed.y)), _BloodAdds.rgb * (half)(bled.x * (1.0 - 0.7 * bled.y)), (half)step(scuffed.x, bled.x));
                half sun = saturate(dot(normalize(input.normalWS), _MainLightPosition.xyz)) * 0.7h + 0.3h;
                return half4(own * _MainLightColor.rgb * sun, 0.0h);
            }
            ENDHLSL
        }
    }
}
