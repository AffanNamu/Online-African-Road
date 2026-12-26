// Smoke from under the bonnet of a hurt engine. One small mesh of sheets turned to the camera; every puff's birth, rise and end is worked out here from the time, so it costs the processor nothing and no particle
// system is needed. VehicleDamageLook says how thick it is, where it comes out, and how fast the vehicle leaves it behind.
Shader "ARO/VehicleSmoke"
{
    Properties
    {
        _Amount ("Thickness 0 to 1", Range(0, 1)) = 0
        _Drift ("What the air does to it (world, m/s)", Vector) = (0, 0, 0, 0)
        _Light ("Light of the hour", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+10" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "ARO_VehicleCommon.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Drift; float _Amount, _Light;
            CBUFFER_END
            struct Attributes { float4 pos : POSITION; float4 puff : TEXCOORD0; };      // pos: where on the bonnet it comes out; puff: corner (-1..1), its place in the row (0..1), a number of its own
            struct Varyings { float4 pos : SV_POSITION; float4 uv : TEXCOORD0; };       // uv: corner, number, strength
            Varyings vert(Attributes v)
            {
                Varyings o; float life = lerp(2.2, 3.4, frac(v.puff.w * 7.13)), age = frac(_Time.y / life + v.puff.z), t = age * life; float a = v.puff.w * 6.2832;
                float3 c = TransformObjectToWorld(v.pos.xyz) + float3(cos(a) * 0.10 * t, (0.75 + 0.35 * _Amount) * t - 0.07 * t * t, sin(a) * 0.10 * t) + _Drift.xyz * t * (0.35 + 0.65 * age) + float3(sin(t * 1.9 + a), 0, cos(t * 1.5 + a)) * 0.07 * t;
                float size = (0.11 + 0.42 * age + 0.05 * v.puff.w) * lerp(0.75, 1.35, _Amount); float s, k; sincos(a + t * (v.puff.w - 0.5), s, k); float2 q = float2(v.puff.x * k - v.puff.y * s, v.puff.x * s + v.puff.y * k) * size;
                o.pos = TransformWorldToHClip(c + UNITY_MATRIX_V[0].xyz * q.x + UNITY_MATRIX_V[1].xyz * q.y);
                float seen = step(v.puff.z * 0.85, 0.25 + 0.75 * _Amount);                                  // little smoke has few puffs
                o.uv = float4(v.puff.xy, v.puff.w * 17.0 + age * 0.8, seen * smoothstep(0.0, 0.10, age) * (1.0 - smoothstep(0.35, 1.0, age)) * lerp(0.30, 0.62, _Amount) * step(0.01, _Amount)); return o;
            }
            float4 frag(Varyings i) : SV_Target
            {
                float r = length(i.uv.xy); float w = Noise(i.uv.xy * 1.6 + i.uv.z) * 0.62 + Noise(i.uv.xy * 4.1 - i.uv.z) * 0.38; float a = saturate(1.0 - r) * smoothstep(0.10, 0.75, w + 0.55 * (1.0 - r)) * i.uv.w;
                float3 col = lerp(float3(0.80, 0.80, 0.80), float3(0.20, 0.195, 0.19), _Amount) * (0.82 + 0.28 * w + 0.10 * i.uv.y) * lerp(0.16, 1.0, _Light); return float4(col, a);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
