// Level backdrops (Lab, City, Rainforest). Light is baked into vertex colours, so a backdrop costs one cheap draw
// with no textures, lights or shadows. All motion happens in the vertex stage.
// uv0 = (emission, animation id, a, b), uv1 = (c, d). Ids match Tools/Blender/build_backdrops.py.
Shader "TimeClone/Backdrop"
{
    Properties
    {
        _Brightness ("Brightness", Range(0, 2)) = 1
        _Tint ("Tint", Color) = (1, 1, 1, 1)
        _DetailMap ("Detail (grey = neutral)", 2D) = "grey" {}
        _DetailScale ("Detail Scale", Float) = 0.3
        _DetailStrength ("Detail Strength", Range(0, 1)) = 0
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src Blend", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend", Float) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
        [Toggle] _ZWrite ("Z Write", Float) = 1
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        Pass
        {
            Name "Backdrop"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                float4 _DetailMap_ST;
                float _DetailScale;
                half _DetailStrength;
                half _Brightness;
                float _SrcBlend;
                float _DstBlend;
                float _Cull;
                float _ZWrite;
            CBUFFER_END

            TEXTURE2D(_DetailMap);
            SAMPLER(sampler_DetailMap);

            struct Attributes
            {
                float3 positionOS : POSITION;
                half4 color : COLOR;
                float4 anim : TEXCOORD0;
                float2 extra : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : TEXCOORD0;
                float3 detail : TEXCOORD2; // xy = texture position, z = strength
                float3 flow : TEXCOORD1; // xy = pattern position, z = 1 water, 2 waterfall
            };

            float Wrap(float value, float length)
            {
                return value - length * floor(value / length);
            }

            Varyings Vert(Attributes input)
            {
                float3 p = input.positionOS;
                float t = _Time.y;
                float id = input.anim.y;
                float a = input.anim.z;
                float b = input.anim.w;
                half glow = 1;
                float3 flow = 0;

                if (id < 0.5) { }
                else if (id < 1.5) // rotate around a vertical axis
                {
                    float s, c;
                    sincos(a * t, s, c);
                    float2 d = p.xz - input.extra;
                    p.xz = input.extra + float2(d.x * c - d.y * s, d.x * s + d.y * c);
                }
                else if (id < 2.5) // leaf sway
                {
                    float w = sin(t * 1.15 + b + p.x * 0.35);
                    p.xz += a * w * float2(0.8, 0.6);
                    p.y += a * 0.4 * sin(t * 1.7 + b);
                }
                else if (id < 3.5) // light that switches softly
                {
                    glow = 0.35 + 0.65 * smoothstep(-0.25, 0.25, sin(t * a + b));
                }
                else if (id < 4.5) // traffic lane: a = start, b = speed, extra = (length, axis)
                {
                    float move = Wrap(a + b * t, input.extra.x) - a;
                    if (input.extra.y < 0.5) p.x += move; else p.z += move;
                }
                else if (id < 5.5)
                {
                    flow = float3(p.x - p.z, p.x + p.z, 1);
                }
                else if (id < 6.5)
                {
                    flow = float3((p.x + p.z) * 3.0, p.y, 2);
                }
                else if (id < 7.5) // breathing light
                {
                    glow = 0.82 + 0.18 * sin(t * a + b);
                }
                else // rain: a = phase, b = speed, extra.x = fall height
                {
                    p.y += input.extra.x * 0.5 - Wrap(a + b * t, input.extra.x);
                }

                Varyings output;
                output.positionCS = TransformObjectToHClip(p);
                half3 baked = SRGBToLinear(input.color.rgb);
                half emission = input.anim.x > 0 ? input.anim.x * glow : 1;
                output.color = half4(baked * emission * _Tint.rgb * _Brightness, input.color.a);
                // Moving, glowing and watery parts stay smooth.
                bool plain = id < 0.5 && input.anim.x <= 0;
                output.detail = float3(float2(p.x + p.y * 0.6, p.z + p.y * 0.8) * _DetailScale, plain ? _DetailStrength : 0);
                output.flow = flow;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 color = input.color.rgb;
                if (input.flow.z > 0.5)
                {
                    float t = _Time.y;
                    float2 q = input.flow.xy;
                    if (input.flow.z < 1.5)
                    {
                        float ripple = sin(q.x * 2.1 - t * 1.6 + sin(q.y * 1.7 + t * 0.5) * 1.3) * sin(q.y * 2.6 + q.x * 0.7 + t * 0.6);
                        color *= 0.92 + 0.16 * ripple + 0.35 * smoothstep(0.86, 0.99, ripple);
                    }
                    else
                    {
                        float streak = sin(q.x * 4.0 + sin(q.y * 1.3 + t * 3.0) * 0.5) * sin(q.x * 9.0 + 1.0) + 0.6 * sin(q.y * 3.0 + t * 6.0 + q.x * 5.0);
                        color *= 0.72 + 0.28 * streak;
                    }
                }

                half grain = SAMPLE_TEXTURE2D(_DetailMap, sampler_DetailMap, input.detail.xy).r;
                color *= 1 + (grain * 2 - 1) * input.detail.z;
                return half4(color, 1);
            }
            ENDHLSL
        }

        // Scene depth, in case a renderer asks for a depth prepass. FX materials disable it.
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask 0
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                float4 _DetailMap_ST;
                float _DetailScale;
                half _DetailStrength;
                half _Brightness;
                float _SrcBlend;
                float _DstBlend;
                float _Cull;
                float _ZWrite;
            CBUFFER_END

            float4 Vert(float3 positionOS : POSITION) : SV_POSITION { return TransformObjectToHClip(positionOS); }
            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
