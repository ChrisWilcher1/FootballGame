// Rain, splashes and snow. One mesh of loose quads; each quad finds its own place in a box that travels with the camera
// but stays put in the world, so drops fall straight past the players however the camera moves. No textures and no
// keywords, so nothing can be stripped from the phone build. Game/WeatherFx.cs moves it.
Shader "FootballGame/Precip"
{
    Properties
    {
        _Color ("Color", Color) = (0.8, 0.85, 0.9, 0.3)
        _Center ("Box center", Vector) = (0, 0, 0, 0)
        _Box ("Box size", Vector) = (30, 20, 30, 0)
        _Drift ("How far everything has fallen", Vector) = (0, 0, 0, 0)
        _Fall ("Direction of fall", Vector) = (0, -1, 0, 0)
        _Size ("Width, length, smallest width in pixels, sway", Vector) = (0.012, 0.5, 1, 0)
        _Mode ("0 rain, 1 snow, 2 splash", Float) = 0
        _Clock ("Seconds", Float) = 0
        _Keep ("Share drawn", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+50" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Precip"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color, _Center, _Box, _Drift, _Fall, _Size;
                float _Mode, _Clock, _Keep;
            CBUFFER_END

            struct Attributes { float4 place : POSITION; float4 corner : TEXCOORD0; };   // place 0..1 in the box; corner xy, seeds zw
            struct Varyings { float4 positionCS : SV_POSITION; float3 uv : TEXCOORD0; float mode : TEXCOORD1; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                float2 k = v.corner.xy;
                float seed = v.corner.z, seed2 = v.corner.w;
                float3 at = v.place.xyz;
                float life = 0.0;
                if (_Mode > 1.5)
                {
                    // a splash lives a sixth of a second, then the next one lands somewhere else
                    float t = _Clock * 6.0 + seed * 17.0;
                    life = frac(t);
                    at.xz = frac(at.xz + floor(t) * float2(0.618034, 0.414214));
                }
                float3 w = _Center.xyz + (frac(at + (_Drift.xyz - _Center.xyz) / _Box.xyz) - 0.5) * _Box.xyz;
                if (_Mode > 1.5) w.y = 0.015;
                bool gone = seed > _Keep || w.y < 0.0;   // decided for the whole drop: hiding one corner would stretch it into a line
                if (_Mode > 0.5 && _Mode < 1.5)
                    w += float3(sin(_Clock * (0.7 + seed) + seed2 * 40.0), 0.0, cos(_Clock * (0.6 + seed2) + seed * 40.0)) * _Size.w;

                float3 toCam = _WorldSpaceCameraPos - w;
                float dist = max(length(toCam), 0.01);
                // world size of one pixel here: thin things never get thinner than a pixel, they get fainter instead
                float px = 2.0 * dist / (_ScreenParams.y * abs(UNITY_MATRIX_P._m11));
                float size = lerp(0.7, 1.3, seed2);
                float width = _Size.x * size;
                float drawn = max(width, px * _Size.z);
                float fade = saturate(width / drawn * 1.6 + 0.25);

                float3 up = _Mode < 0.5 ? -normalize(_Fall.xyz) : _Mode > 1.5 ? float3(0, 1, 0) : UNITY_MATRIX_V[1].xyz;
                float3 side = _Mode > 0.5 && _Mode < 1.5 ? UNITY_MATRIX_V[0].xyz : normalize(cross(up, toCam) + float3(1e-5, 0, 0));
                float tall = _Mode < 0.5 ? _Size.y * size : drawn;
                if (_Mode > 1.5) { drawn *= 0.5 + life; tall = drawn * 1.1; fade *= 1.0 - life; w += up * tall * 0.5; }
                w += side * k.x * drawn * 0.5 + up * k.y * tall * 0.5;

                // gone at the walls of the box and right in front of the lens
                float3 e = abs(w - _Center.xyz) / (_Box.xyz * 0.5);
                fade *= saturate((1.0 - max(e.x, e.z)) * 5.0) * saturate((dist - 3.0) * 0.3);
                o.positionCS = gone ? float4(2, 2, 2, 1) : TransformWorldToHClip(w);
                o.uv = float3(k, fade);
                o.mode = _Mode;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float a;
                if (i.mode < 0.5) a = (1.0 - i.uv.x * i.uv.x) * smoothstep(1.0, 0.2, i.uv.y) * smoothstep(-1.0, -0.8, i.uv.y);   // a streak, brighter at its foot
                else if (i.mode < 1.5) a = smoothstep(1.0, 0.35, length(i.uv.xy));                                                // a soft flake
                else
                {
                    // a crown of drops thrown up from the ground
                    float2 c = float2(i.uv.x, i.uv.y * 0.5 + 0.5);
                    a = smoothstep(0.3, 0.0, abs(length(c) - 0.75)) * (0.55 + 0.45 * sin(atan2(c.y, c.x) * 7.0));
                }
                return half4(_Color.rgb, _Color.a * a * i.uv.z);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
