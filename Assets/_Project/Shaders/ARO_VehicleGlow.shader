// The light a lamp throws around itself: without it a lit brake lamp is only a red patch, and nobody notices it by day. One mesh per vehicle holds a small sheet for every lamp, turned to the camera here;
// the game says how strongly each kind burns (LampGlow). It is drawn over the picture, never darker, and only from the side the lamp shines to.
Shader "ARO/VehicleGlow"
{
    Properties
    {
        _Levels ("Brake and tail, left, right, reverse", Vector) = (0, 0, 0, 0)
        _Head ("Head lamps", Float) = 0
        _Many ("One mesh for all the traffic: every lamp brings its own strength and direction", Float) = 0
        _Out0 ("Broken lamps: middle, reach", Vector) = (0, 0, 0, 0)
        _Out1 ("Broken lamps: middle, reach", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+20" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off ZWrite Off Blend One One
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Levels, _Out0, _Out1; float _Head, _Many;
            CBUFFER_END
            struct Attributes { float4 pos : POSITION; float4 sheet : TEXCOORD0; float4 kind : TEXCOORD1; float2 way : TEXCOORD2; };      // sheet: corner (-1..1), half width and half height of the lamp; kind: which lamp, the way it shines (+1 ahead, -1 behind), 1 when it shines all round (a beacon on a roof), its own strength; way: where the vehicle looks (x, z)
            struct Varyings { float4 pos : SV_POSITION; float4 at : TEXCOORD0; float4 light : TEXCOORD1; };        // at: metres from the lamp's middle, its half size; light: colour, reach
            Varyings vert(Attributes v)
            {
                Varyings o; float k = v.kind.x, level = k < 0.5 ? _Levels.x : k < 1.5 ? _Levels.y : k < 2.5 ? _Levels.z : k < 3.5 ? _Levels.w : _Head;
                if (distance(v.pos.xyz, _Out0.xyz) < _Out0.w || distance(v.pos.xyz, _Out1.xyz) < _Out1.w) level = 0.0; if (_Many > 0.5) level = v.kind.w;
                float3 c = TransformObjectToWorld(v.pos.xyz), to = _WorldSpaceCameraPos - c; float far = max(length(to), 0.01); to /= far;
                float3 ahead = _Many > 0.5 ? float3(v.way.x, 0, v.way.y) * v.kind.y : normalize(TransformObjectToWorldDir(float3(0, 0, v.kind.y))), side = _Many > 0.5 ? float3(v.way.y, 0, -v.way.x) : normalize(TransformObjectToWorldDir(float3(1, 0, 0))); float seen = v.kind.z > 0.5 ? 1.0 : smoothstep(0.02, 0.35, dot(to, ahead));
                float3 colour = k < 0.5 ? float3(1.0, 0.045, 0.02) : k < 2.5 ? float3(1.0, 0.42, 0.03) : k < 3.5 ? float3(0.92, 0.96, 1.0) : float3(1.0, 0.93, 0.78);
                float reach = (0.06 + 0.16 * saturate(level)) * (1.0 + 0.02 * far) + 0.0035 * far * saturate(level); float3 right = UNITY_MATRIX_V[0].xyz, up = UNITY_MATRIX_V[1].xyz;
                float2 lamp = float2(v.sheet.z * max(abs(dot(right, side)), 0.12), v.sheet.w), spread = lamp + reach;      // seen from the side a lamp is as narrow as its lens
               
                o.at = float4(v.sheet.xy * spread, lamp); o.light = float4(colour * level * seen, reach);
                float3 p = c + right * o.at.x + up * o.at.y; o.pos = TransformWorldToHClip(p); float4 near = TransformWorldToHClip(p + to * min(0.45, far * 0.3)); o.pos.z = near.z / near.w * o.pos.w;      // drawn where the lamp is, but tested a little nearer, or the curve of the boot cuts the light in two
                if (level * seen < 0.004) o.pos = float4(0, 0, -2, 1); return o;
            }
            float4 frag(Varyings i) : SV_Target
            {
                float2 q = max(abs(i.at.xy) - i.at.zw * 0.25, 0.0) / max(i.at.zw * 0.75 + i.light.w, 1e-3); float g = saturate(1.0 - length(q)); g = g * g * (0.35 + 0.65 * g);      // brightest at the lamp's middle, no edge anywhere
                return float4(i.light.rgb * g * 0.85, 0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
