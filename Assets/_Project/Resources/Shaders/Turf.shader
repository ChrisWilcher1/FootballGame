// The playing surface: blades, mowing stripes that change with the camera's side, wear, painted lines that sit on the
// grass, and rain or snow on the ground. The look itself is in TurfLook.hlsl; lighting is URP's own. Loaded from
// Resources by Game/Art/FieldPainter.cs, which goes back to plain URP/Lit if this can't run.
Shader "FootballGame/Turf"
{
    Properties
    {
        _BaseMap ("Painted field (a = white paint)", 2D) = "black" {}
        _BladeMap ("Blades", 2D) = "gray" {}
        _NoiseMap ("Noise", 2D) = "gray" {}
        _FieldHalf ("Half width, hash, shade edge, venue seed", Vector) = (26.665, 3.08, 1000, 0)
        _Mow ("Mowing stripes, cross cut", Vector) = (0.16, 0.03, 0, 0)
        _Blade ("Blade contrast", Float) = 0.8
        _Patch ("Patchiness", Float) = 0.3
        _Wear ("Wear", Float) = 1
        _Bump ("Relief", Float) = 0.5
        _Wet ("Wet", Range(0, 1)) = 0
        _Snow ("Snow", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" "UniversalMaterialType" = "Lit" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4x4 _WorldToField;   // world to yards on the field
            float4 _BaseMap_ST, _BaseMap_TexelSize, _FieldHalf, _Mow;
            float _Blade, _Patch, _Wear, _Bump, _Wet, _Snow;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            // Forward+ hands reflection probes over in an atlas: without these the wet ground mirrors the default sky
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BladeMap); SAMPLER(sampler_BladeMap);
            TEXTURE2D(_NoiseMap); SAMPLER(sampler_NoiseMap);
            #define TURF_FIELD(uv) SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv)
            #define TURF_FIELD_LOD(uv, lod) SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, uv, lod)
            #define TURF_BLADE(uv) SAMPLE_TEXTURE2D(_BladeMap, sampler_BladeMap, uv)
            #define TURF_NOISE(uv) SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, uv)
            #include "TurfLook.hlsl"

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float2 yards : TEXCOORD2;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = v.uv;
                o.yards = mul(_WorldToField, float4(o.positionWS, 1.0)).xz;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 toCam = GetWorldSpaceNormalizeViewDir(i.positionWS);
                float2 dx = ddx(i.uv) * _BaseMap_TexelSize.zw, dy = ddy(i.uv) * _BaseMap_TexelSize.zw;
                float texel = sqrt(max(dot(dx, dx), dot(dy, dy)));
                float yardsPx = length(float2(ddx(i.yards.y), ddy(i.yards.y)));
                float3 albedo, normal; float smoothness;
                TurfLook(i.yards, i.uv, toCam, texel, yardsPx, albedo, normal, smoothness);

                InputData d = (InputData)0;
                d.positionWS = i.positionWS;
                d.positionCS = i.positionCS;
                d.normalWS = normal;
                d.viewDirectionWS = toCam;
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                d.shadowCoord = ComputeScreenPos(TransformWorldToHClip(i.positionWS));
                #else
                d.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                #endif
                d.bakedGI = SampleSH(normal);
                d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                d.shadowMask = half4(1, 1, 1, 1);

                SurfaceData s = (SurfaceData)0;
                s.albedo = albedo;
                s.smoothness = smoothness;
                s.normalTS = half3(0, 0, 1);
                s.occlusion = 1.0;
                s.alpha = 1.0;
                half4 c = UniversalFragmentPBR(d, s);
                float sky = dot(SampleSH(float3(0, 1, 0)), float3(0.333, 0.333, 0.333));
                c.rgb += TurfSheen(toCam, smoothness) * sky * float3(0.95, 1.0, 1.06);
                return half4(c.rgb, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            float4 Vert(float4 p : POSITION) : SV_POSITION { return TransformObjectToHClip(p.xyz); }
            half4 Frag(float4 p : SV_POSITION) : SV_Target { return p.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            float4 Vert(float4 p : POSITION) : SV_POSITION { return TransformObjectToHClip(p.xyz); }
            half4 Frag() : SV_Target { return half4(0, 1, 0, 0); }
            ENDHLSL
        }
    }
    Fallback Off
}
