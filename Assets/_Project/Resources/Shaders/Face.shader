// A player's face behind the mask: two photographs in one layout, faded from one expression into the next, tinted to his
// skin tone (alpha = skin; eyes, teeth and tongue keep their color). Lighting is URP's own. Loaded by Presentation/Players/PlayerFace.cs.
Shader "FootballGame/Face"
{
    Properties
    {
        [MainTexture] _BaseMap ("Expression now (a = skin)", 2D) = "gray" {}
        _NextMap ("Next expression", 2D) = "gray" {}
        _Mix ("How far to the next", Range(0, 1)) = 0
        _Tint ("Skin tone / picture's tone", Vector) = (1, 1, 1, 1)
        _Smoothness ("Smoothness", Range(0, 1)) = 0.38
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" "UniversalMaterialType" = "Lit" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST, _Tint;
            float _Mix, _Smoothness;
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
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_NextMap); SAMPLER(sampler_NextMap);

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half4 face = lerp(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv), SAMPLE_TEXTURE2D(_NextMap, sampler_NextMap, i.uv), _Mix);
                float3 normal = normalize(i.normalWS);
                // the helmet's own shade: under the brow pad and toward the ears
                float shade = (1.0 - 0.45 * smoothstep(0.66, 0.80, i.uv.y)) * (1.0 - 0.45 * smoothstep(0.30, 0.47, abs(i.uv.x - 0.5)));

                InputData d = (InputData)0;
                d.positionWS = i.positionWS;
                d.positionCS = i.positionCS;
                d.normalWS = normal;
                d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                d.shadowCoord = ComputeScreenPos(TransformWorldToHClip(i.positionWS));
                #else
                d.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                #endif
                d.bakedGI = SampleSH(normal) * 1.7 + 0.08;   // light off the jersey and the turf finds its way in behind the mask, so a face never goes black
                d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                d.shadowMask = half4(1, 1, 1, 1);

                SurfaceData s = (SurfaceData)0;
                s.albedo = saturate(face.rgb * lerp(float3(1, 1, 1), _Tint.rgb, face.a) * shade);
                // the helmet's cushions beside the face, and the inside of the collar (see FaceShape)
                if (i.uv.x > 1.5) { s.albedo = i.uv.x > 2.75 ? 0.012 : 0.03; shade = 1.0; }
                s.smoothness = _Smoothness;
                s.normalTS = half3(0, 0, 1);
                s.occlusion = shade;
                s.alpha = 1.0;
                return half4(UniversalFragmentPBR(d, s).rgb, 1.0);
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
            struct A { float4 p : POSITION; float3 n : NORMAL; };
            struct V { float4 p : SV_POSITION; float3 n : TEXCOORD0; };
            V Vert(A a) { V o; o.p = TransformObjectToHClip(a.p.xyz); o.n = TransformObjectToWorldNormal(a.n); return o; }
            half4 Frag(V i) : SV_Target { return half4(normalize(i.n), 0); }
            ENDHLSL
        }
    }
    Fallback Off
}
