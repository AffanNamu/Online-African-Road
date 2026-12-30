// The map on the car's screen (docs/CAR_SCREEN.md), drawn straight into its own picture by Game/MapPainter: no camera, no lights, no fog of the world. Pass 0 roads, water and the way; pass 1 buildings.
// A road is a strip whose two edges are pushed apart here, so that a street keeps a readable width from every height: at least _MinPx screen pixels, its real width when that is more.
Shader "ARO/CarMap"
{
    Properties
    {
        _Flat ("Colour in place of the mesh's own, by its alpha", Color) = (0, 0, 0, 0)
        _MinPx ("Least half width in pixels: rank 1, 2, 3", Vector) = (1.6, 2.6, 4, 0)
        _Grow ("Added to each side, in pixels", Float) = 0
        _Cut ("The way: metres already driven", Float) = -1
        _Soft ("Soft edge (the glow of the way)", Float) = 0
    }
    SubShader
    {
        Cull Off
        Pass
        {
            Name "Strips"
            ZWrite Off ZTest Always Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            float4x4 _MapVP; float4 _MapEye, _MapFog, _MapBack;      // eye: xyz, metres a pixel covers at one metre; fog: start, one over length; back: the ground's colour
            float4 _Flat, _MinPx; float _Grow, _Cut, _Soft;
            struct A { float4 pos : POSITION; float4 col : COLOR; float4 side : TEXCOORD0; float2 way : TEXCOORD1; };      // side: across x, z, half width, -1 or 1; way: rank, metres along
            struct V { float4 pos : SV_POSITION; float4 col : COLOR; float4 d : TEXCOORD0; };
            V vert(A v)
            {
                V o; float3 p = v.pos.xyz - _MapEye.xyz; float depth = mul(_MapVP, float4(p, 1)).w, metres = max(depth, 4.0) * _MapEye.w;
                float least = v.way.x < 1.5 ? _MinPx.x : v.way.x < 2.5 ? _MinPx.y : _MinPx.z; float half_ = v.side.z > 0 ? max(v.side.z * 1.15, least * metres) + _Grow * metres : 0;
                p.xz += v.side.xy * (v.side.w * half_); o.pos = mul(_MapVP, float4(p, 1)); o.col = lerp(v.col, float4(_Flat.rgb, 1), _Flat.a); o.d = float4(depth, v.way.y, v.side.w, 0); return o;
            }
            float4 frag(V i) : SV_Target
            {
                clip(i.d.y - _Cut); float f = saturate((i.d.x - _MapFog.x) * _MapFog.y); float a = i.col.a; if (_Soft > 0) { float e = 1 - abs(i.d.z); a *= e * e * _Soft; }
                return float4(lerp(i.col.rgb, _MapBack.rgb, f), a * (_Soft > 0 ? 1 - f : 1));
            }
            ENDHLSL
        }
        Pass
        {
            Name "Blocks"
            ZWrite On ZTest LEqual
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            float4x4 _MapVP; float4 _MapEye, _MapFog, _MapBack;
            struct A { float4 pos : POSITION; float4 col : COLOR; };
            struct V { float4 pos : SV_POSITION; float4 col : COLOR; float d : TEXCOORD0; };
            V vert(A v) { V o; o.pos = mul(_MapVP, float4(v.pos.xyz - _MapEye.xyz, 1)); o.col = v.col; o.d = o.pos.w; return o; }
            float4 frag(V i) : SV_Target { float f = saturate((i.d - _MapFog.x * 0.8) * _MapFog.y * 1.4); clip(0.97 - f); return float4(lerp(i.col.rgb, _MapBack.rgb, f), 1); }
            ENDHLSL
        }
    }
    Fallback Off
}
