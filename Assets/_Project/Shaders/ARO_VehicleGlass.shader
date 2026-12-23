// The windows of a vehicle file. From outside: tinted, with the sky and the houses in them, more the flatter one looks. From inside (back faces) nothing is drawn, so the road ahead stays sharp.
Shader "ARO/VehicleGlass"
{
    Properties { _Tint ("Tint", Color) = (0.035, 0.045, 0.05, 0.52) }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back ZWrite Off Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "ARO_VehicleCommon.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Tint;
            CBUFFER_END
            struct Attributes { float4 pos : POSITION; float3 nrm : NORMAL; };
            struct Varyings { float4 pos : SV_POSITION; float3 world : TEXCOORD0; float3 nrm : TEXCOORD1; float fog : TEXCOORD2; };
            Varyings vert(Attributes v)
            {
                Varyings o; o.world = TransformObjectToWorld(v.pos.xyz); o.pos = TransformWorldToHClip(o.world); o.nrm = TransformObjectToWorldNormal(v.nrm); o.fog = ComputeFogFactor(o.pos.z); return o;
            }
            float4 frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.nrm), v = GetWorldSpaceNormalizeViewDir(i.world); float ndv = saturate(dot(n, v)), f = 0.06 + 0.88 * Fresnel(ndv);
                Light sun = GetMainLight();
                float3 r = Surroundings(reflect(-v, n), 0.0, i.world) * f + Lin(sun.color) * saturate(dot(n, sun.direction)) * 0.06 * Highlight(n, v, sun.direction, 0.07);
                float3 shown = MixFog(sqrt(r) + _Tint.rgb * _Tint.a, i.fog); float a = saturate(_Tint.a + f * 0.6);
                return float4(shown, a);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
