// The tablet in a cabin: the picture somebody draws for it (VehicleScreen.Show), giving its own light, under a sheet of glass that catches a little of the sky.
Shader "ARO/VehicleScreen"
{
    Properties
    {
        [MainTexture] _BaseMap ("Picture", 2D) = "black" {}
        _Glow ("Brightness", Float) = 1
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
                float4 _BaseMap_ST; float _Glow;
            CBUFFER_END
            struct Attributes { float4 pos : POSITION; float3 nrm : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 world : TEXCOORD1; float3 nrm : TEXCOORD2; };
            // Far from the middle of a map a place is only known to a millimetre, and the glass behind came through in slivers: the picture is drawn 4 mm nearer to the eye than it lies.
            Varyings vert(Attributes v) { Varyings o; o.world = TransformObjectToWorld(v.pos.xyz); o.pos = TransformWorldToHClip(o.world + GetWorldSpaceNormalizeViewDir(o.world) * 0.004); o.nrm = TransformObjectToWorldNormal(v.nrm); o.uv = v.uv; return o; }
            float4 frag(Varyings i) : SV_Target
            {
                float3 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _Glow, n = normalize(i.nrm), v = GetWorldSpaceNormalizeViewDir(i.world); if (dot(n, v) < 0) n = -n;
                float f = 0.012 + 0.35 * Fresnel(saturate(dot(n, v))); return float4(Shown(Lin(c) + f * Surroundings(reflect(-v, n), 0.12, i.world) * 0.5), 1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
