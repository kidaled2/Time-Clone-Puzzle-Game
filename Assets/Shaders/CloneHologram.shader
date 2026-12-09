Shader "TimeClone/CloneHologram"
{
    // Translucent hologram for time clones: soft main-light shading, a fresnel rim in the clone colour and
    // thin scanlines that drift upward. A depth-only pass first keeps the clone's own parts from showing
    // through each other. _EmissionColor drives the step flash (CloneController).
    //
    // The clone is one merged mesh (ActorArtBuilder) so it costs two draws. TEXCOORD1.x picks how each part
    // is shaded: 0 hologram shell, 1 glow over the shell (eyes, antenna tip; _GlowColor), 2 solid lit
    // part (chest indicator; vertex colour is albedo, TEXCOORD2 is emission), 3 additive soft halo (vertex
    // colour is the tint, TEXCOORD1.y its strength). The colour pass blends premultiplied so the halo can
    // add light in the same draw.
    Properties
    {
        [MainColor] _BaseColor ("Colour (alpha = body opacity)", Color) = (0, 1, 1, 0.4)
        _RimIntensity ("Rim intensity", Range(0, 4)) = 1.8
        _RimPower ("Rim power", Range(0.5, 8)) = 2.2
        _ScanDensity ("Scanlines per unit", Float) = 28
        _ScanSpeed ("Scanline speed", Float) = 0.6
        _ScanStrength ("Scanline strength", Range(0, 1)) = 0.35
        [HDR] _EmissionColor ("Emission (step flash)", Color) = (0, 0, 0, 1)
        [HDR] _GlowColor ("Glow parts colour (eyes, antenna tip)", Color) = (0, 3.8, 3.8, 1)
        _GlowAlpha ("Glow parts opacity", Range(0, 1)) = 0.16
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
            half4 _GlowColor;
            half _GlowAlpha;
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

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 partData : TEXCOORD1;
            };
            struct Varyings { float4 positionCS : SV_POSITION; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                // The additive halo writes no depth: move its vertices outside the clip volume.
                if (input.partData.x > 2.5)
                {
                    output.positionCS = float4(2.0, 2.0, 2.0, 1.0);
                }
                return output;
            }

            half4 Frag(Varyings input) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "HologramColour"
            Tags { "LightMode"="UniversalForward" }
            Blend One OneMinusSrcAlpha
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
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                float2 partData : TEXCOORD1;
                float3 emission : TEXCOORD2;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half4 color : TEXCOORD2;
                float4 uvPart : TEXCOORD3;
                half3 emission : TEXCOORD4;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs positions = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = positions.positionCS;
                output.positionWS = positions.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.color = input.color;
                output.uvPart = float4(input.uv, input.partData);
                output.emission = input.emission;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half mode = input.uvPart.z;
                half3 normal = normalize(input.normalWS);
                Light mainLight = GetMainLight();

                if (mode > 2.5h)
                {
                    // Soft additive halo behind the chest indicator.
                    half radius = length(input.uvPart.xy * 2.0h - 1.0h);
                    half falloff = saturate(1.0h - radius);
                    return half4(input.color.rgb * (input.uvPart.w * falloff * falloff), 0.0h);
                }

                if (mode > 1.5h)
                {
                    // Opaque lit part.
                    half ndl = saturate(dot(normal, mainLight.direction));
                    half3 lit = input.color.rgb * (SampleSH(normal) + mainLight.color * ndl) + input.emission;
                    return half4(lit, 1.0h);
                }

                half3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half fresnel = pow(1.0h - saturate(dot(normal, view)), _RimPower);
                half diffuse = 0.55h + 0.45h * saturate(dot(normal, mainLight.direction));

                float scan = frac(input.positionWS.y * _ScanDensity - _Time.y * _ScanSpeed);
                half scanLine = smoothstep(0.0h, 0.15h, scan) * smoothstep(0.55h, 0.35h, scan);
                half scanMask = lerp(1.0h - _ScanStrength, 1.0h, scanLine);

                half3 colour = _BaseColor.rgb * diffuse * scanMask
                    + _BaseColor.rgb * fresnel * _RimIntensity
                    + _EmissionColor.rgb;
                half alpha = saturate(_BaseColor.a * scanMask + fresnel * 0.6h);
                half4 result = half4(colour * alpha, alpha);

                if (mode > 0.5h)
                {
                    // Glow parts sit on the shell: their transparent glow is laid over the hologram surface.
                    result.rgb = result.rgb * (1.0h - _GlowAlpha) + _GlowColor.rgb * _GlowAlpha;
                    result.a = result.a + _GlowAlpha * (1.0h - result.a);
                }

                return result;
            }
            ENDHLSL
        }
    }
    FallBack Off
}
