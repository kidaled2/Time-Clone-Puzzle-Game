Shader "TimeClone/CloneHologram"
{
    // Translucent hologram for time clones: soft main-light shading, a fresnel rim in the clone colour and
    // thin scanlines that drift upward. A depth-only pass first keeps the clone's own parts from showing
    // through each other. _EmissionColor drives the step flash (CloneController).
    Properties
    {
        [MainColor] _BaseColor ("Colour (alpha = body opacity)", Color) = (0, 1, 1, 0.4)
        _RimIntensity ("Rim intensity", Range(0, 4)) = 1.8
        _RimPower ("Rim power", Range(0.5, 8)) = 2.2
        _ScanDensity ("Scanlines per unit", Float) = 28
        _ScanSpeed ("Scanline speed", Float) = 0.6
        _ScanStrength ("Scanline strength", Range(0, 1)) = 0.35
        [HDR] _EmissionColor ("Emission (step flash)", Color) = (0, 0, 0, 1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half _RimIntensity;
            half _RimPower;
            float _ScanDensity;
            float _ScanSpeed;
            half _ScanStrength;
            half4 _EmissionColor;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "HologramDepth"
            Tags { "LightMode"="SRPDefaultUnlit" }
            ZWrite On
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "HologramColour"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs positions = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = positions.positionCS;
                output.positionWS = positions.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 normal = normalize(input.normalWS);
                half3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half fresnel = pow(1.0h - saturate(dot(normal, view)), _RimPower);

                Light mainLight = GetMainLight();
                half diffuse = 0.55h + 0.45h * saturate(dot(normal, mainLight.direction));

                float scan = frac(input.positionWS.y * _ScanDensity - _Time.y * _ScanSpeed);
                half scanLine = smoothstep(0.0h, 0.15h, scan) * smoothstep(0.55h, 0.35h, scan);
                half scanMask = lerp(1.0h - _ScanStrength, 1.0h, scanLine);

                half3 colour = _BaseColor.rgb * diffuse * scanMask
                    + _BaseColor.rgb * fresnel * _RimIntensity
                    + _EmissionColor.rgb;
                half alpha = saturate(_BaseColor.a * scanMask + fresnel * 0.6h);
                return half4(colour, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
