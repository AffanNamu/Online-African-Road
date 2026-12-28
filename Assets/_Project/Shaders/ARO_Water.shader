// The lagoon (Lagos, 2026-12-23): one flat sheet at the water level, opaque. Two scales of moving ripples bend the normal; the colour goes from the murky green-brown of the Lagos lagoon seen from above to the
// reflected sky seen flat (Fresnel), with the sun's glitter on top and the same squared-exponential haze as everything else (worked out per pixel: the sheet is one quad). _Horizon and _SkyUp follow the sky
// (WaterSheet.cs), the sun is URP's main light. ARO/Puddle is standing water on the road; this is open water.
Shader "ARO/Water"
{
    Properties
    {
        _Deep ("Water seen from above", Color) = (0.13, 0.19, 0.17, 1)
        _Horizon ("Sky at the horizon", Color) = (0.74, 0.84, 0.93, 1)
        _SkyUp ("Sky overhead", Color) = (0.30, 0.52, 0.86, 1)
        _Ripple ("Ripple strength", Float) = 0.055
        _Scale ("Ripple size: 1 = open lagoon, 3 = the short ripples of a river", Float) = 1
        _Swirl ("Patches of lighter and darker water, 0 = none", Float) = 0
        _Deep2 ("Second river seen from above", Color) = (0.27, 0.32, 0.25, 1)
        _Seam ("Seam between two rivers: x as a cubic of z / 1000", Vector) = (0, 0, 0, 0)
        _SeamSpan ("Lowest and highest z / 1000, on", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "Queue" = "Geometry+20" "RenderType" = "Opaque" "IgnoreProjector" = "True" }
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            float4 _Deep, _Deep2, _Seam, _SeamSpan, _Horizon, _SkyUp; float _Ripple, _Scale, _Swirl;
            float4 _MainLightPosition, _MainLightColor;      // set by the render pipeline

            struct v2f { float4 pos : SV_POSITION; float3 world : TEXCOORD0; };
            v2f vert(float4 vertex : POSITION) { v2f o; o.world = mul(unity_ObjectToWorld, vertex).xyz; o.pos = mul(UNITY_MATRIX_VP, float4(o.world, 1.0)); return o; }

            // the slope of a sum of travelling waves in many directions: smooth, no texture, no visible repeat at driving height
            float2 slope(float2 p, float t, float px)      // px: the size of a screen pixel on the water, in metres; a wave shorter than about four pixels is left out (it drew a moire net over the lagoon)
            {
                float2 s = 0.0; float2 d = float2(0.80, 0.60); float f = 0.35 * _Scale, a = 1.0;
                for (int i = 0; i < 6; i++)
                {
                    float ph = dot(p, d) * f + t * (0.9 + 0.35 * i) + 2.3 * sin(dot(p, float2(-d.y, d.x)) * f * 0.37 + i * 2.1);
                    s += d * cos(ph) * a * saturate(2.2 - px * f * 1.4); d = float2(d.x * 0.36 - d.y * 0.93, d.x * 0.93 + d.y * 0.36); f *= 1.83; a *= 0.80;
                }
                return s;
            }

            float4 frag(v2f i) : SV_Target
            {
                float3 v = _WorldSpaceCameraPos - i.world; float dist = length(v); v /= dist;
                float far = saturate(dist / 900.0), px = max(length(ddx(i.world.xz)), length(ddy(i.world.xz)));
                float2 s = slope(i.world.xz, _Time.y, px) * _Ripple * lerp(1.0, 0.22, far);         // far ripples are smaller than a pixel: flattened, or they would sparkle
                float3 n = normalize(float3(-s.x, 1.0, -s.y));
                float nv = saturate(dot(n, v)); float fr = 0.03 + 0.97 * pow(1.0 - nv, 5.0); fr = lerp(fr, min(fr, 0.75), 0.6);
                float3 r = reflect(-v, n); r.y = abs(r.y);
                float3 sky = lerp(_Horizon.rgb, _SkyUp.rgb, saturate(pow(r.y, 0.6)));
                float day = saturate(dot(_MainLightColor.rgb, float3(0.3, 0.6, 0.1)));
                float3 deep = _Deep.rgb;
                if (_SeamSpan.z > 0.5)
                {   // two rivers side by side: the seam wanders and slowly boils where the waters rub
                    float t = clamp(i.world.z * 0.001, _SeamSpan.x, _SeamSpan.y), at = _Seam.x + t * (_Seam.y + t * (_Seam.z + t * _Seam.w));
                    at += 9.0 * sin(i.world.z * 0.021 + _Time.y * 0.05) + 5.0 * sin(i.world.z * 0.057 - _Time.y * 0.09 + 2.0 * sin(i.world.x * 0.04)); deep = lerp(_Deep.rgb, _Deep2.rgb, smoothstep(-16.0, 16.0, i.world.x - at));
                }
                float2 q = i.world.xz; deep *= 1.0 + _Swirl * sin(q.x * 0.013 + 2.0 * sin(q.y * 0.006 + _Time.y * 0.02)) * sin(q.y * 0.021 + 1.6 * sin(q.x * 0.009));      // mud is carried in patches
                float3 col = lerp(deep * (0.12 + 1.1 * day), sky, fr);
                float3 h = normalize(_MainLightPosition.xyz + v); float g = pow(saturate(dot(n, h)), 220.0);
                col += _MainLightColor.rgb * g * 0.9 * step(0.0, _MainLightPosition.y);
                float fx = unity_FogParams.x * dist; float fog = saturate(exp2(-fx * fx));
                return float4(lerp(unity_FogColor.rgb, col, fog), 1.0);
            }
            ENDCG
        }
    }
    Fallback Off
}
