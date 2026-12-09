// Clone identity and replay-state ring, drawn as a signed-distance stroke on one flat quad under the clone.
// Shape (circle / grid-aligned square that reads as a screen diamond), progress arc, dashes, breathing width
// and the blocked notch are all material parameters, so the ring never rebuilds a mesh. CloneStatusRing writes
// the per-slot material once per frame; every property lives in UnityPerMaterial for the SRP Batcher.
Shader "TimeClone/CloneStatusRing"
{
    Properties
    {
        _Color ("Rim Colour", Color) = (0.25, 0.95, 1, 1)
        _Intensity ("Intensity", Float) = 1.6
        _OutlineDarken ("Outline Darken", Range(0, 1)) = 0.6
        _OutlineWidth ("Outline Width", Float) = 0.018
        _Shape ("Shape (0 circle, 1 square)", Float) = 0
        _Radius ("Circle Radius", Float) = 0.42
        _HalfSide ("Square Half Side", Float) = 0.30
        _Corner ("Square Corner Radius", Float) = 0.04
        _Thickness ("Line Thickness", Float) = 0.04
        _WidthScale ("Width Scale", Float) = 1
        _TrackAlpha ("Track Alpha", Range(0, 1)) = 0.25
        _Progress ("Progress", Range(0, 1)) = 0
        _Alpha ("Alpha", Range(0, 1)) = 1
        _Dash ("Dashed", Range(0, 1)) = 0
        _Notch ("Notch Intensity", Range(0, 1)) = 0
        _NotchDir ("Notch Direction (xz)", Vector) = (1, 0, 0, 0)
        _TipLength ("Tip Length", Float) = 0.06
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+20" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Intensity;
                half _OutlineDarken;
                float _OutlineWidth;
                float _Shape;
                float _Radius;
                float _HalfSide;
                float _Corner;
                float _Thickness;
                float _WidthScale;
                half _TrackAlpha;
                float _Progress;
                half _Alpha;
                half _Dash;
                half _Notch;
                float4 _NotchDir;
                float _TipLength;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 local : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.local = input.positionOS.xz;
                return output;
            }

            static const float TwoPi = 6.28318530718;
            static const float InvSqrt2 = 0.70710678;

            half4 frag(Varyings input) : SV_Target
            {
                float2 p = input.local;
                // Screen-aligned ground axes for the fixed 45/-45 camera: x = screen right, y = screen up.
                float2 sp = float2(dot(p, float2(InvSqrt2, InvSqrt2)), dot(p, float2(-InvSqrt2, InvSqrt2)));

                float d;
                float param;
                float perimeter;
                if (_Shape < 0.5)
                {
                    d = length(p) - _Radius;
                    param = frac(atan2(sp.x, sp.y) / TwoPi + 1.0);
                    perimeter = TwoPi * _Radius;
                }
                else
                {
                    float inner = _HalfSide - _Corner;
                    float2 q = abs(p) - inner;
                    d = length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - _Corner;
                    // Perimeter parameter of the screen diamond, clockwise from its top corner.
                    float2 n = sp / max(abs(sp.x) + abs(sp.y), 1e-5);
                    if (n.x >= 0.0 && n.y >= 0.0) param = n.x * 0.25;
                    else if (n.x >= 0.0) param = 0.25 - n.y * 0.25;
                    else if (n.y < 0.0) param = 0.5 - n.x * 0.25;
                    else param = 0.75 + n.y * 0.25;
                    perimeter = 8.0 * _HalfSide;
                }

                // Bright tip marker at the head of the progress arc.
                float behindTip = (_Progress - param) * perimeter;
                float showTip = step(0.001, _Progress) * step(_Progress, 0.999);
                float tip = showTip * step(0.0, behindTip) * step(behindTip, _TipLength);

                // Blocked notch on the edge facing the skipped step.
                float2 dir = p / max(length(p), 1e-4);
                float facing = saturate((dot(dir, normalize(_NotchDir.xy + 1e-5)) - 0.9) / 0.1);
                float notch = _Notch * facing;

                float halfWidth = _Thickness * 0.5 * _WidthScale * (1.0 + 0.7 * tip + 0.9 * notch);
                float aa = max(fwidth(d), 1e-4);
                float ad = abs(d);
                float stroke = 1.0 - smoothstep(halfWidth - aa, halfWidth + aa, ad);
                float outer = 1.0 - smoothstep(halfWidth + _OutlineWidth - aa, halfWidth + _OutlineWidth + aa, ad);

                float paramAa = max(fwidth(param * perimeter), 1e-4) / perimeter;
                float filled = 1.0 - smoothstep(_Progress - paramAa, _Progress + paramAa, param);
                filled = max(filled, step(0.999, _Progress));
                half segmentAlpha = lerp(_TrackAlpha, 1.0, filled);

                float dashPhase = frac(param * 8.0);
                float dash = smoothstep(0.62, 0.6, dashPhase) + smoothstep(0.98, 1.0, dashPhase);
                dash = lerp(1.0, saturate(dash), _Dash);

                half3 rim = _Color.rgb * _Intensity;
                half3 dark = _Color.rgb * (1.0 - _OutlineDarken) * 0.5;
                half3 color = lerp(dark, rim, stroke);
                color = lerp(color, half3(1.0, 1.0, 1.0) * _Intensity, saturate(0.55 * tip + 0.8 * notch) * stroke);

                half coverage = max(stroke, outer * 0.85);
                half alpha = coverage * max(segmentAlpha, saturate(tip + notch)) * dash * _Alpha;
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
