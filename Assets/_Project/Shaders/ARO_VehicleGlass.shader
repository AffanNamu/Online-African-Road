// The windows of a vehicle file. From outside: tinted, with the sky and the houses in them, more the flatter one looks. From inside (back faces) nothing is drawn, so the road ahead stays sharp.
// After a hard crash a pane has cracked (VehicleDamageLook says where): a star of cracks, seen from both sides.
Shader "ARO/VehicleGlass"
{
    Properties
    {
        _Tint ("Tint", Color) = (0.03, 0.04, 0.045, 0.36)
        _Crack0 ("Crack 0: middle, reach", Vector) = (0, 0, 0, 0)
        _Crack1 ("Crack 1: middle, reach", Vector) = (0, 0, 0, 0)
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Sides (0 when cracked)", Float) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull] ZWrite Off Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "ARO_VehicleCommon.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Tint, _Crack0, _Crack1; float _Cull;
            CBUFFER_END
            struct Attributes { float4 pos : POSITION; float3 nrm : NORMAL; };
            struct Varyings { float4 pos : SV_POSITION; float3 world : TEXCOORD0; float3 nrm : TEXCOORD1; float fog : TEXCOORD2; float3 local : TEXCOORD3; float3 on : TEXCOORD4; };
            Varyings vert(Attributes v)
            {
                Varyings o; o.local = v.pos.xyz; o.on = v.nrm; o.world = TransformObjectToWorld(v.pos.xyz); o.pos = TransformWorldToHClip(o.world); o.nrm = TransformObjectToWorldNormal(v.nrm); o.fog = ComputeFogFactor(o.pos.z); return o;
            }
            float Cell(float k, float seed) { return frac(sin(k * 127.1 + seed * 311.7) * 43758.5453); }
            // One star of cracks: long ones that wander outwards, short ones between them that go round, and a white crushed spot in the middle. x: how much crack is here, y: how it catches the light, z: the crushed glass
            float3 Star(float4 at, float3 p, float3 n, float px)
            {
                if (at.w < 0.01) return 0.0; float3 d = p - at.xyz; if (dot(d, d) > at.w * at.w * 1.7) return 0.0;
                float3 u = normalize(cross(abs(n.y) > 0.9 ? float3(0, 0, 1) : float3(0, 1, 0), n)), w = cross(n, u); float2 q = float2(dot(d, u), dot(d, w)); float r = length(q), seed = floor(dot(at.xyz, float3(7.0, 13.0, 29.0)) * 10.0);
                float a = atan2(q.y, q.x) / 6.28318 * 13.0 + 13.0 + (Noise(q * 7.0 + seed) - 0.5) * 0.30 * saturate(r * 6.0), k = floor(a), l = frac(a); float best = 1.0, glint = 0.0;
                for (int s = -1; s <= 1; s++)
                {
                    float c = fmod(k + s + 26.0, 13.0), mid = 0.5 + (Cell(c, seed) - 0.5) * 0.7, len = at.w * (0.35 + 0.95 * Cell(c, seed + 3.0)); float away = abs(l - s - mid) / 13.0 * 6.28318 * r; away += max(r - len, 0.0) * 3.0;
                    if (away < best) { best = away; glint = Cell(c, seed + 5.0); }
                }
                float ring = log2(max(r, 0.004) * 26.0) * 1.7 + (Cell(k, seed + 7.0) - 0.5) * 1.1 + abs(l - 0.5) * 0.35, rk = floor(ring), rf = abs(frac(ring) - 0.5) / 1.7 * r * 0.69; if (Cell(k + rk * 17.0, seed + 9.0) > 0.42 && r < at.w * 0.62 && rf < best) { best = rf; glint = Cell(k + rk * 5.0, seed + 11.0); }
                float wide = 0.0006 + 0.0010 * saturate(1.0 - r / at.w); float line1 = saturate(1.0 - (best - wide) / max(px, 1e-4)) * saturate(wide * 2.4 / max(px, 1e-4) + 0.12);
                float crushed = saturate(1.25 - r / (0.018 + 0.05 * at.w)) * (0.55 + 0.45 * Noise(q * 420.0));
                return float3(max(line1, crushed), 0.35 + 0.65 * glint, crushed);
            }

            float4 frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                float3 crack = 0.0;
                if (_Crack0.w + _Crack1.w > 0.01) { float3 on = normalize(i.on); float px = length(fwidth(i.local)) * 0.75; crack = Star(_Crack0, i.local, on, px); float3 c1 = Star(_Crack1, i.local, on, px); if (c1.x > crack.x) crack = c1; }
                float3 dust = saturate(0.22 + 0.95 * sqrt(max(_AroSkyMid.rgb, 0.0))) * lerp(0.42, 0.92, crack.y);
                if (!front) { float ca = crack.x * 0.72; return float4(MixFog(dust, i.fog) * ca, ca); }
                float3 n = normalize(i.nrm), v = GetWorldSpaceNormalizeViewDir(i.world); float ndv = saturate(dot(n, v)), f = 0.06 + 0.88 * Fresnel(ndv);
                Light sun = GetMainLight();
                float3 r = Surroundings(reflect(-v, n), 0.0, i.world) * f + Lin(sun.color) * saturate(dot(n, sun.direction)) * 0.06 * Highlight(n, v, sun.direction, 0.07);
                float3 shown = MixFog(sqrt(r) + _Tint.rgb * _Tint.a, i.fog); float a = saturate(_Tint.a + f * 0.6);
                float cr = crack.x * 0.85; return float4(lerp(shown, MixFog(dust, i.fog), cr), lerp(a, 1.0, cr));
            }
            ENDHLSL
        }
    }
    Fallback Off
}
