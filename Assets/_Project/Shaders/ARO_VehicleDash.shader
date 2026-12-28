// The instrument face of a vehicle file: the drawn dials (a picture in the file) with the two needles laid over them. It gives its own light, so it can be read at night.
Shader "ARO/VehicleDash"
{
    Properties
    {
        [MainTexture] _BaseMap ("Dials", 2D) = "black" {}
        _Speed ("Speed needle, 0..1 of the dial", Range(0, 1)) = 0
        _Rpm ("Engine needle, 0..1 of the dial", Range(0, 1)) = 0
        _Needle ("Needle", Color) = (1, 0.24, 0.10, 1)
        _Glow ("Brightness", Float) = 0.95
        _Style ("0 two dials with needles, 1 the digital face of a 2050 cabin", Float) = 0
        _Kmh ("Speed as a number", Float) = 0
        _Gear ("0 park, 1 reverse, 2 neutral, 3 drive", Float) = 3
        _SignsA ("Lit: left, right, dipped, full", Vector) = (0, 0, 0, 0)
        _SignsB ("Lit: handbrake, low fuel, engine", Vector) = (0, 0, 0, 0)
        _Fuel ("Fuel, 0..1", Range(0, 1)) = 0.7
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "ARO_VehicleCommon.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST, _Needle, _SignsA, _SignsB; float _Speed, _Rpm, _Glow, _Style, _Kmh, _Gear, _Fuel;
            CBUFFER_END
            struct Attributes { float4 pos : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings vert(Attributes v) { Varyings o; o.pos = ClipFromEye(v.pos.xyz, 0.002); o.uv = v.uv; return o; }
            float Needle(float2 p, float k)
            {   // p from the dial's centre in picture heights; the dial runs from 225 degrees (0) round to -45 degrees (1), as vehicle_kit/build.py draws it
                float a = radians(225.0 - 270.0 * saturate(k)); float2 d = float2(cos(a), sin(a)); float t = dot(p, d), s = abs(p.x * d.y - p.y * d.x), w = lerp(0.016, 0.005, saturate(t / 0.36));
                float px = max(fwidth(s), 0.002); return saturate((w - s) / px + 0.5) * step(-0.07, t) * step(t, 0.36) + saturate((0.045 - length(p)) / px + 0.5) * 0.35;
            }
            float Digit(float2 p, float n)
            {   // one figure of the strip under the picture; p 0..1 inside its cell
                float2 uv = float2((floor(n + 0.5) + p.x) * 60.0 / 1024.0, p.y * 0.2); float a = SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, uv, 0).r; return a * step(0, p.x) * step(p.x, 1) * step(0, p.y) * step(p.y, 1);
            }
            float Sign(float2 uv, float2 at, float n, float flip)
            {   // one sign of the strip, drawn with its middle at `at`
                float2 p = (uv - at) / float2(0.0586, 0.25) * 1.12; p.x *= flip; p += 0.5; float a = SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, float2((600.0 + (n + p.x) * 60.0) / 1024.0, p.y * 0.2), 0).r; return a * step(0, p.x) * step(p.x, 1) * step(0, p.y) * step(p.y, 1);
            }
            float3 Lit(float3 c, float a, float on, float3 colour) { return lerp(c, lerp(float3(0.075, 0.085, 0.10), colour, on), a); }
            float3 Digital(float2 uv)
            {
                float3 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, float2(uv.x, 0.2 + 0.8 * uv.y)).rgb; const float A = 1024.0 / 384.0; float2 q = float2(uv.x * A, uv.y), p = q - float2(0.5 * A, 0.5); float r = length(p), px = max(fwidth(q.y), 0.0015);
                float along = (225.0 - degrees(atan2(p.y, p.x))); along = frac(along / 360.0) * 360.0 / 270.0;            // 0 at the start of the ring, 1 at its end
                float on = saturate((0.015 - abs(r - 0.415)) / px + 0.5) * step(along, _Speed) * step(along, 1.0), head = saturate(1.0 - abs(along - _Speed) * 14.0) * step(along, _Speed + 0.002);
                c = lerp(c, _Needle.rgb * (0.62 + 0.38 * saturate(along / max(_Speed, 0.05))) + head * 0.35, on); c += _Needle.rgb * 0.22 * exp(-abs(r - 0.415) * 26.0) * step(along, _Speed) * saturate(_Speed * 20.0);
                float n = floor(clamp(_Kmh, 0.0, 999.0) + 0.5), count = n > 99.5 ? 3.0 : n > 9.5 ? 2.0 : 1.0, w = 0.185, h = 0.296; float2 g = float2((p.x + count * w * 0.5) / w, (p.y + 0.5 * h - 0.015) / h); float slot = floor(g.x);
                if (slot >= 0.0 && slot < count) { float place = count - 1.0 - slot, ten = place > 1.5 ? 100.0 : place > 0.5 ? 10.0 : 1.0; c = lerp(c, float3(0.96, 0.98, 1.0), Digit(float2(g.x - slot, g.y), fmod(floor(n / ten), 10.0))); }
                float letter = (uv.x - 0.070) / 0.067 + 0.5; if (floor(letter) == floor(_Gear + 0.5) && abs(uv.y - 0.5) < 0.12) c += max(c.g - 0.05, 0.0) * 6.0 * lerp(_Needle.rgb, 1.0, 0.45);
                float bar = (uv.x - 0.700) / 0.258 * 16.0, k = floor(bar);                                                  // sixteen bars of power, the last ones hot
                if (k >= 0.0 && k < 16.0) { float inside = step(0.18, bar - k) * step(bar - k, 0.82) * step(0.30, uv.y) * step(uv.y, 0.37 + 0.027 * k * (0.35 + 0.04 * k)); c = lerp(c, (k + 0.5) / 16.0 < _Rpm ? (k > 13.5 ? float3(0.95, 0.22, 0.12) : _Needle.rgb) : float3(0.15, 0.18, 0.22), inside); }
                const float3 Green = float3(0.18, 0.92, 0.38), Blue = float3(0.25, 0.55, 1.0), Red = float3(1.0, 0.18, 0.13), Amber = float3(1.0, 0.66, 0.12);
                c = Lit(c, Sign(uv, float2(0.300, 0.84), 0, -1), _SignsA.x, Green); c = Lit(c, Sign(uv, float2(0.700, 0.84), 0, 1), _SignsA.y, Green);
                c = _SignsA.w > 0.5 ? Lit(c, Sign(uv, float2(0.075, 0.84), 2, 1), 1, Blue) : Lit(c, Sign(uv, float2(0.075, 0.84), 1, 1), _SignsA.z, Green);
                c = Lit(c, Sign(uv, float2(0.075, 0.16), 3, 1), _SignsB.x, Red); c = Lit(c, Sign(uv, float2(0.150, 0.16), 5, 1), _SignsB.z, Amber); c = lerp(c, _SignsB.y > 0.5 ? Amber : float3(0.42, 0.46, 0.52), Sign(uv, float2(0.715, 0.16), 4, 1));
                float2 tank = float2((uv.x - 0.752) / 0.206, (uv.y - 0.16) / 0.045); if (abs(tank.y) < 0.5 && tank.x > 0.0 && tank.x < 1.0) c = tank.x < _Fuel ? (_SignsB.y > 0.5 ? Amber : _Needle.rgb * 0.9) : float3(0.12, 0.14, 0.17);
                return c;
            }
            float4 frag(Varyings i) : SV_Target
            {
                if (_Style > 0.5) return float4(Digital(i.uv) * _Glow, 1);
                float3 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb; float aspect = 512.0 / 192.0; float2 q = float2(i.uv.x * aspect, i.uv.y);
                float n = saturate(Needle(q - float2(0.27 * aspect, 0.47), _Speed) + Needle(q - float2(0.73 * aspect, 0.47), _Rpm));
                return float4(lerp(c, _Needle.rgb, n) * _Glow, 1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
