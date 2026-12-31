// The people of the street, all of them in one mesh with one texture (CrowdRenderer). They are lit as the vehicles are (ARO_VehicleCommon): cloth and skin let the light wrap round them a little, and a head
// lamp close by cannot burn them to a flat yellow patch. It costs a phone far less than the general surface shader they used before: one texture, no reflections, no normal map.
// Both sides are drawn: one looks into a sleeve or under a gown, and it is dark in there.
// The vertex colour is the person's own shade of cloth (white: as painted), so two people in the same dress need not look the same; its alpha is 0 on skin and 1 on cloth.
Shader "ARO/People"
{
    Properties { _BaseMap ("Atlas", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Cull Off
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "ARO_VehicleCommon.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
            CBUFFER_END
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            struct Attributes { float4 pos : POSITION; float3 nrm : NORMAL; float4 col : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 pos : SV_POSITION; float4 col : COLOR; float2 uv : TEXCOORD0; float3 world : TEXCOORD1; float3 nrm : TEXCOORD2; float4 lightFog : TEXCOORD3; };
            Varyings vert(Attributes v)
            {
                Varyings o; o.world = TransformObjectToWorld(v.pos.xyz); o.pos = TransformWorldToHClip(o.world); o.nrm = TransformObjectToWorldNormal(v.nrm); o.uv = v.uv; o.col = v.col; o.lightFog = float4(0, 0, 0, ComputeFogFactor(o.pos.z));
                #if defined(_ADDITIONAL_LIGHTS_VERTEX)
                    o.lightFog.rgb = VertexLighting(o.world, normalize(o.nrm));
                #endif
                return o;
            }
            float4 frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                float inside = front ? 1.0 : 0.35; float3 n = normalize(i.nrm) * (front ? 1.0 : -1.0), v = GetWorldSpaceNormalizeViewDir(i.world), col = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb; float cloth = i.col.a; col *= lerp(1.0, i.col.rgb, cloth); float3 lin = Lin(col);
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.world)); float wrap = lerp(0.18, 0.28, cloth), nl = saturate((dot(n, sun.direction) + wrap) / (1.0 + wrap)); float3 sunLight = Lin(sun.color) * sun.shadowAttenuation;
                float3 lit = lin * sunLight * nl + lin * Lin(max(SampleSH(n), 0.0));
                float rim = 1.0 - saturate(dot(n, v)); rim *= rim; lit += lin * rim * Lin(_AroSkyMid.rgb) * (0.30 + 0.35 * cloth) * saturate(n.y * 0.5 + 0.7);      // the fine hairs of cloth and skin catch the sky at the edge
                lit += (1.0 - cloth) * 0.035 * sunLight * saturate(dot(n, sun.direction)) * Highlight(n, v, sun.direction, 0.52);
                #if defined(_ADDITIONAL_LIGHTS)
                uint count = GetAdditionalLightsCount();
                for (uint k = 0u; k < count; k++) { Light l = GetAdditionalLight(k, i.world); float3 c = l.color * l.distanceAttenuation; c /= 1.0 + max(c.r, max(c.g, c.b)) * 0.55; lit += lin * Lin(c) * saturate((dot(n, l.direction) + 0.2) / 1.2); }
                #elif defined(_ADDITIONAL_LIGHTS_VERTEX)
                    float3 c = i.lightFog.rgb; c /= 1.0 + max(c.r, max(c.g, c.b)) * 0.55; lit += lin * Lin(c);
                #endif
                return float4(MixFog(Shown(lit * inside), i.lightFog.w), 1.0);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/CommonMaterial.hlsl"      // LerpWhiteTo, which Shadows.hlsl uses and does not bring itself: without it this pass did not compile, and nothing drawn with this shader threw a shadow
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
            CBUFFER_END
            float3 _LightDirection;
            float4 vert(float4 pos : POSITION, float3 nrm : NORMAL) : SV_POSITION
            {
                float4 c = TransformWorldToHClip(ApplyShadowBias(TransformObjectToWorld(pos.xyz), TransformObjectToWorldNormal(nrm), _LightDirection));
                #if UNITY_REVERSED_Z
                    c.z = min(c.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    c.z = max(c.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return c;
            }
            float4 frag() : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
            CBUFFER_END
            float4 vert(float4 pos : POSITION) : SV_POSITION { return TransformObjectToHClip(pos.xyz); }
            float4 frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
    Fallback Off
}
