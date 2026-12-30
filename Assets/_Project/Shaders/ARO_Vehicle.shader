// Bodywork, wheels, cabin and driver of a vehicle file (docs/VEHICLE_KIT.md). One material for all of it: what a surface is travels in its vertices.
//   COLOR     rgb = own colour (display-referred), a = baked occlusion
//   TEXCOORD0 x = metal, y = smoothness, z = paint mask (0 own colour, 1/3 first paint, 2/3 second paint, 1 cabin accent), w = kind (0 plain, 0.25 leather, 0.5 cloth, 0.75 rubber, 1 clear-coated paint)
Shader "ARO/Vehicle"
{
    Properties
    {
        [MainColor] _BaseColor ("First paint", Color) = (0.55, 0.03, 0.03, 1)
        _Paint2 ("Second paint", Color) = (0.07, 0.07, 0.075, 1)
        _Accent ("Cabin accent", Color) = (0.45, 0.04, 0.03, 1)
        _EmissionColor ("Lamp light", Color) = (0, 0, 0, 1)
        _Metallic ("Paint metal", Range(0, 1)) = 0.35
        _Smoothness ("Paint smoothness", Range(0, 1)) = 0.6
        _Lamp ("Is a lamp", Float) = 0
        [NoScaleOffset] _Skin ("Picture of a model that brought its looks as pictures", 2D) = "white" {}
        _SkinOn ("Has such a picture (TEXCOORD1; below 0 the corner keeps its own colour)", Float) = 0
        _CabinAt ("Cabin light: where the dials are (world), w reach in metres", Vector) = (0, 0, 0, 1)
        _CabinFwd ("Cabin light: which way the vehicle points", Vector) = (0, 0, 1, 0)
        _CabinTint ("Cabin light: colour, linear light; black outside the inside views", Vector) = (0, 0, 0, 0)
        _DentCount ("Dents of a crash (ARO_VehicleDents.hlsl)", Float) = 0
        _DentAt0 ("Dent 0: middle, reach", Vector) = (0, 0, 0, 1)
        _DentPush0 ("Dent 0: direction, depth", Vector) = (0, 0, 1, 0)
        _DentAt1 ("Dent 1: middle, reach", Vector) = (0, 0, 0, 1)
        _DentPush1 ("Dent 1: direction, depth", Vector) = (0, 0, 1, 0)
        _DentAt2 ("Dent 2: middle, reach", Vector) = (0, 0, 0, 1)
        _DentPush2 ("Dent 2: direction, depth", Vector) = (0, 0, 1, 0)
        _DentAt3 ("Dent 3: middle, reach", Vector) = (0, 0, 0, 1)
        _DentPush3 ("Dent 3: direction, depth", Vector) = (0, 0, 1, 0)
        _DentAt4 ("Dent 4: middle, reach", Vector) = (0, 0, 0, 1)
        _DentPush4 ("Dent 4: direction, depth", Vector) = (0, 0, 1, 0)
        _DentAt5 ("Dent 5: middle, reach", Vector) = (0, 0, 0, 1)
        _DentPush5 ("Dent 5: direction, depth", Vector) = (0, 0, 1, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor, _Paint2, _Accent, _EmissionColor;
            float4 _CabinAt, _CabinFwd, _CabinTint;
            float4 _DentAt0, _DentAt1, _DentAt2, _DentAt3, _DentAt4, _DentAt5, _DentPush0, _DentPush1, _DentPush2, _DentPush3, _DentPush4, _DentPush5;
            float _Metallic, _Smoothness, _Lamp, _SkinOn, _DentCount;
        CBUFFER_END
        #include "ARO_VehicleDents.hlsl"
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "ARO_VehicleCommon.hlsl"

            TEXTURE2D(_Skin); SAMPLER(sampler_Skin);
            struct Attributes { float4 pos : POSITION; float3 nrm : NORMAL; float4 col : COLOR; float4 par : TEXCOORD0; float2 skin : TEXCOORD1; };
            struct Varyings
            {
                float4 pos : SV_POSITION; float4 col : COLOR; float4 par : TEXCOORD0; float3 world : TEXCOORD1; float3 nrm : TEXCOORD2; float3 local : TEXCOORD3; float4 lightFog : TEXCOORD4; float2 skin : TEXCOORD5; float scar : TEXCOORD6;
            };

            Varyings vert(Attributes v)
            {
                Varyings o; float3 at = v.pos.xyz, nrm = v.nrm; float scar = 0.0; ARO_DENTS(at, nrm, scar)
                o.scar = scar; o.world = TransformObjectToWorld(at); o.pos = ClipFromEye(at, 0.0); o.nrm = TransformObjectToWorldNormal(nrm);
                o.col = v.col; o.par = v.par; o.skin = v.skin; o.local = v.pos.xyz; o.lightFog = float4(0, 0, 0, ComputeFogFactor(o.pos.z));
                #if defined(_ADDITIONAL_LIGHTS_VERTEX)
                    o.lightFog.rgb = VertexLighting(o.world, normalize(o.nrm));
                #endif
                return o;
            }

            // Fine relief of leather and cloth, laid on from the side the surface faces, faded out before it can shimmer
            float3 Relief(float3 n, float3 on, float3 p, float scale, float amount)
            {
                float3 a = abs(on); float2 q = (a.y > a.x && a.y > a.z ? p.xz : a.x > a.z ? p.zy : p.xy) * scale;
                float h = Noise(q), hx = Noise(q + float2(0.6, 0)), hy = Noise(q + float2(0, 0.6)); float2 g = float2(h - hx, h - hy) * amount;
                return normalize(n + TransformObjectToWorldDir(a.y > a.x && a.y > a.z ? float3(g.x, 0, g.y) : a.x > a.z ? float3(0, g.y, g.x) : float3(g.x, g.y, 0), false));
            }

            float4 frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                float3 n = normalize(i.nrm); n = front ? n : -n;
                float3 v = GetWorldSpaceNormalizeViewDir(i.world);
                float dist = length(_WorldSpaceCameraPos - i.world);
                float metal = i.par.x, smooth = i.par.y, mask = i.par.z * 3.0, kind = i.par.w * 4.0, ao = i.col.a;
                float3 col = i.col.rgb; float3 pic = SAMPLE_TEXTURE2D(_Skin, sampler_Skin, i.skin).rgb; if (_SkinOn > 0.5 && i.skin.x > -0.5) col = pic;
                col *= lerp(lerp(lerp(float3(1, 1, 1), _BaseColor.rgb, saturate(mask)), _Paint2.rgb, saturate(mask - 1.0)), _Accent.rgb, saturate(mask - 2.0));
                float isCoat = saturate(kind - 3.0) * step(3.5, kind), isRubber = step(2.5, kind) * step(kind, 3.5), isCloth = step(1.5, kind) * step(kind, 2.5), isLeather = step(0.5, kind) * step(kind, 1.5);
                if (i.scar > 0.01 && mask > 0.5 && mask < 2.5)
                {   // where the sheet was hit the paint is rubbed off in streaks, down to the grey primer and here and there the bare metal
                    float streak = Noise(float2(i.local.x * 9.0 + i.local.z * 7.0, i.local.y * 70.0)) * 0.6 + Noise(i.local.zy * float2(26.0, 31.0) + i.local.x * 13.0) * 0.4; float off = smoothstep(0.62, 0.50, streak + (1.0 - i.scar) * 0.42);
                    float bare = smoothstep(0.40, 0.30, streak + (1.0 - i.scar) * 0.45); col = lerp(col, lerp(float3(0.30, 0.30, 0.31), float3(0.56, 0.56, 0.58), bare), off * 0.92); metal = lerp(metal, bare * 0.8, off); smooth = lerp(smooth, 0.28 + 0.3 * bare, off); isCoat *= 1.0 - off; col *= 1.0 - 0.22 * i.scar;
                }
                float close = saturate(1.0 - dist / 4.0);
                if (close > 0.0 && isLeather + isCloth > 0.5) n = Relief(n, TransformWorldToObjectDir(n), i.local, isCloth > 0.5 ? 1100.0 : 520.0, (isCloth > 0.5 ? 0.5 : 0.42) * close);
                if (isRubber > 0.5) { float w = Noise(i.local.yz * 60.0); smooth *= 0.7 + 0.5 * w; col *= 0.92 + 0.16 * w; }

                if (_Lamp > 0.5)
                {   // a lamp glass is moulded in rows of small lenses with a darker rim round each: near to, that is what tells a lamp from a coloured block
                    float3 on = abs(TransformWorldToObjectDir(n)); float2 q = (on.x > on.z ? i.local.zy : i.local.xy) * float2(46.0, 62.0); float2 in1 = frac(q) - 0.5; float r2 = dot(in1, in1);
                    float near1 = saturate(1.4 - dist / 9.0); col *= lerp(0.86, 1.12 - 1.7 * r2, near1); n = normalize(n + TransformObjectToWorldDir(on.x > on.z ? float3(0, in1.y, in1.x) : float3(in1, 0), false) * 0.55 * near1);
                }

                float whole = 1.0; if (_Lamp > 0.5 && i.scar > 0.3)
                {   // a lamp in the middle of the blow is broken: the glass is gone in jagged pieces, dark behind it, and it does not burn
                    float2 h = i.local.xy * 21.0 + i.local.z * 15.0; float shard = Noise(h) * 0.6 + Noise(h * 2.7) * 0.4; whole = step(i.scar, 0.42 + (shard - 0.5) * 0.45); col = lerp(col * 0.10 + 0.012, col, whole); smooth = lerp(0.25, smooth, whole);
                }
                float ndv = saturate(dot(n, v)); if (ndv < 0.02) ndv = 0.02;
                float3 lin = Lin(col), f0 = lerp(float3(0.04, 0.04, 0.04), lin, metal), diffuse = lin * (1.0 - metal * 0.92);
                float rough = 1.0 - smooth;

                Light sun = GetMainLight(TransformWorldToShadowCoord(i.world));
                float shade = min(sun.shadowAttenuation, smoothstep(0.06, 0.42, ao));                 // deep inside the cabin the sun does not reach, also where shadows are switched off
                float3 sunLight = Lin(sun.color) * shade; float ndl = saturate(dot(n, sun.direction));
                float skin = isCloth; float wrap = saturate((dot(n, sun.direction) + 0.25) / 1.25);
                float3 lit = diffuse * sunLight * lerp(ndl, wrap, skin * 0.6);
                float3 spec = f0 * sunLight * ndl * Highlight(n, v, sun.direction, rough) * (1.0 - isCoat * 0.5);

                float3 amb = Lin(max(SampleSH(n), 0.0)) * ao;                                          // the sky's light, held back where the shape hides from it
                lit += diffuse * amb;
                float hide = saturate(ao * ao * 1.4);
                float fr = Fresnel(ndv);
                spec += (f0 + (max(smooth.xxx, f0) - f0) * fr) * Surroundings(reflect(-v, n), rough, i.world) * hide * lerp(0.35, 1.0, smooth) * (1.0 - isCoat * 0.7);

                #if defined(_ADDITIONAL_LIGHTS)
                uint count = GetAdditionalLightsCount();
                for (uint k = 0u; k < count; k++)
                {
                    Light l = GetAdditionalLight(k, i.world); float3 c = l.color * l.distanceAttenuation; c = Lin(min(c, 1.6)) * smoothstep(0.05, 0.35, ao); float nl = saturate(dot(n, l.direction));
                    lit += diffuse * c * nl; spec += f0 * c * nl * min(Highlight(n, v, l.direction, max(rough, 0.2)), 8.0);
                    spec += isCoat * 0.04 * c * nl * min(Highlight(n, v, l.direction, 0.12), 20.0);
                }
                #elif defined(_ADDITIONAL_LIGHTS_VERTEX)
                    lit += diffuse * Lin(min(i.lightFog.rgb, 1.6));
                #endif

                if (_CabinTint.r > 0.0)
                {   // seen from the driver's seat: the light that wanders about a cabin (daylight off the seats, or the glow of the dials at night). It ends at the windscreen, so the bonnet does not catch it
                    float3 to = _CabinAt.xyz - i.world; float d = length(to); float reach = saturate(1.0 - d / _CabinAt.w); float inside = 1.0 - smoothstep(0.15, 0.45, -dot(to, _CabinFwd.xyz));
                    lit += diffuse * _CabinTint.rgb * reach * inside * (0.45 + 0.55 * saturate(dot(n, to) / max(d, 0.05) * 0.6 + 0.4));
                }

                float3 c0 = lit + spec;
                if (isCoat > 0.0)
                {   // the clear lacquer over the paint: a thin mirror of its own
                    float f = 0.075 + 0.88 * fr; c0 = c0 * (1.0 - f * isCoat) + isCoat * f * White(Surroundings(reflect(-v, n), 0.02, i.world)) * hide * 1.35;
                    c0 += isCoat * 0.045 * sunLight * ndl * Highlight(n, v, sun.direction, 0.09) * 2.0;
                }
                float lightLine = step(0.98, i.par.x) * step(i.par.y, 0.02); c0 = lerp(c0, lin * 1.7, lightLine);                          // metal without any smoothness does not exist: it marks a line of light in a cabin
                c0 += whole * lin * _Lamp * lerp(0.03, 0.45, smoothstep(0.10, 0.40, dot(_AroSkyMid.rgb, 0.3333)));      // a lamp glass catches light from all sides, so it reads as a lamp by day too; after dark an unlit one is dark
                c0 += Lin(_EmissionColor.rgb) * (0.35 + 0.65 * lin) * _Lamp * whole;
                float3 shown = Shown(c0);
                return float4(MixFog(shown, i.lightFog.w), 1.0);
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
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/CommonMaterial.hlsl"      // LerpWhiteTo, which Shadows.hlsl uses and does not bring itself: without it this pass did not compile, and nothing drawn with this shader threw a shadow
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            struct Attributes { float4 pos : POSITION; float3 nrm : NORMAL; };
            float4 vert(Attributes v) : SV_POSITION
            {
                float3 at = v.pos.xyz, nrm = v.nrm; float scar = 0.0; ARO_DENTS(at, nrm, scar)
                float4 c = TransformWorldToHClip(ApplyShadowBias(TransformObjectToWorld(at), TransformObjectToWorldNormal(nrm), _LightDirection));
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
            float4 vert(float4 pos : POSITION, float3 nrm : NORMAL) : SV_POSITION { float3 at = pos.xyz; float scar = 0.0; ARO_DENTS(at, nrm, scar) return TransformObjectToHClip(at); }
            float4 frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
    Fallback Off
}
