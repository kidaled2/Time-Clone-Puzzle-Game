// Level ground with its slabs and blocks (Tools/Blender/build_backdrops.py). Light and ambient occlusion are baked into
// vertex colours; vertex alpha is the sun's share of that light, which real-time shadows of walls, crates and actors
// take away. One texture sample for grain, one shadow sample, no other per-pixel lighting.
Shader "TimeClone/BakedGround"
{
    Properties
    {
        _Brightness ("Brightness", Range(0, 2)) = 1
        _DetailMap ("Detail (grey = neutral)", 2D) = "grey" {}
        _DetailScale ("Detail Scale", Float) = 0.3
        _DetailStrength ("Detail Strength", Range(0, 1)) = 0.35
        _PointLight ("Exit Light Strength", Range(0, 2)) = 0.6
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _DetailMap_ST;
            float _DetailScale;
            half _DetailStrength;
            half _Brightness;
            half _PointLight;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "Ground"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_DetailMap);
            SAMPLER(sampler_DetailMap);

            struct Attributes
            {
                float3 positionOS : POSITION;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float2 detail : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                half3 baked = SRGBToLinear(input.color.rgb) * _Brightness;

                // The exit portal's point light tints the floor around it.
                half3 glow = 0;
                #if defined(_ADDITIONAL_LIGHTS) || defined(_ADDITIONAL_LIGHTS_VERTEX)
                uint count = GetAdditionalLightsCount();
                for (uint i = 0u; i < count; ++i)
                {
                    int index = GetPerObjectLightIndex(i);
                    if (_AdditionalLightsPosition[index].w > 0.5)
                    {
                        Light light = GetAdditionalPerObjectLight(index, output.positionWS);
                        glow += light.color * min(light.distanceAttenuation, 2.0);
                    }
                }
                #endif

                output.color = half4(baked * (1 + glow * _PointLight), input.color.a);
                float3 p = input.positionOS;
                output.detail = float2(p.x + p.y * 0.6, p.z + p.y * 0.8) * _DetailScale;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                // Sampled slightly toward the sun: the shadow casters are the level's own wall and tile meshes,
                // which share these surfaces.
                float3 lifted = input.positionWS + _MainLightPosition.xyz * 0.1;
                half shadow = MainLightRealtimeShadow(TransformWorldToShadowCoord(lifted));
                half grain = SAMPLE_TEXTURE2D(_DetailMap, sampler_DetailMap, input.detail).r;
                half3 color = input.color.rgb * (1 - input.color.a * (1 - shadow));
                color *= 1 + (grain * 2 - 1) * _DetailStrength;
                return half4(color, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            float4 Vert(float3 positionOS : POSITION) : SV_POSITION { return TransformObjectToHClip(positionOS); }
            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
