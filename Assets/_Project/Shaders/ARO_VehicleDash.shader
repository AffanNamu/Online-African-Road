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
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST, _Needle; float _Speed, _Rpm, _Glow;
            CBUFFER_END
            struct Attributes { float4 pos : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings vert(Attributes v) { Varyings o; o.pos = TransformObjectToHClip(v.pos.xyz); o.uv = v.uv; return o; }
            float Needle(float2 p, float k)
            {   // p from the dial's centre in picture heights; the dial runs from 225 degrees (0) round to -45 degrees (1), as vehicle_kit/build.py draws it
                float a = radians(225.0 - 270.0 * saturate(k)); float2 d = float2(cos(a), sin(a)); float t = dot(p, d), s = abs(p.x * d.y - p.y * d.x), w = lerp(0.016, 0.005, saturate(t / 0.36));
                float px = max(fwidth(s), 0.002); return saturate((w - s) / px + 0.5) * step(-0.07, t) * step(t, 0.36) + saturate((0.045 - length(p)) / px + 0.5) * 0.35;
            }
            float4 frag(Varyings i) : SV_Target
            {
                float3 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb; float aspect = 512.0 / 192.0; float2 q = float2(i.uv.x * aspect, i.uv.y);
                float n = saturate(Needle(q - float2(0.27 * aspect, 0.47), _Speed) + Needle(q - float2(0.73 * aspect, 0.47), _Rpm));
                return float4(lerp(c, _Needle.rgb, n) * _Glow, 1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
