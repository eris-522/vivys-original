Shader "Custom/StylizedEnemyShield"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (0.14, 0.83, 1.0, 1.0)
        _RimColor ("Rim Glow Color", Color) = (0.55, 0.95, 1.0, 1.0)
        _HitColor ("Impact Flash Color", Color) = (0.88, 1.0, 1.0, 1.0)

        [Header(Fresnel and Center Clarity)]
        _FresnelPower ("Fresnel Power", Range(1.0, 6.0)) = 2.6
        _FresnelIntensity ("Fresnel Intensity", Range(0.2, 4.0)) = 1.65
        _CenterAlpha ("Center Alpha", Range(0.0, 0.35)) = 0.05

        [Header(Hex Grid and Scanlines)]
        _GridScale ("Hex Grid Scale", Range(2.0, 40.0)) = 14.0
        _GridLineWidth ("Grid Line Width", Range(0.01, 0.25)) = 0.08
        _GridIntensity ("Grid Intensity", Range(0.0, 2.0)) = 0.42
        _ScanSpeed ("Scanline Speed", Range(-5.0, 5.0)) = 1.4
        _ScanFrequency ("Scanline Frequency", Range(2.0, 50.0)) = 18.0
        _ScanIntensity ("Scanline Intensity", Range(0.0, 1.5)) = 0.22

        [Header(Impact Flash Runtime)]
        _HitPoint ("Hit World Position", Vector) = (0, 0, 0, 0)
        _HitRadius ("Hit Ripple Radius", Range(0.1, 2.0)) = 0.55
        _HitIntensity ("Hit Flash Intensity", Range(0.0, 2.0)) = 0.0
        _PulseIntensity ("Pulse Surge Intensity", Range(0.0, 2.0)) = 0.0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "StylizedEnergyShield"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float3 positionOS : TEXCOORD2;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _RimColor;
                half4 _HitColor;
                float _FresnelPower;
                float _FresnelIntensity;
                float _CenterAlpha;
                float _GridScale;
                float _GridLineWidth;
                float _GridIntensity;
                float _ScanSpeed;
                float _ScanFrequency;
                float _ScanIntensity;
                float4 _HitPoint;
                float _HitRadius;
                float _HitIntensity;
                float _PulseIntensity;
            CBUFFER_END

            // Evaluates distance to nearest hexagonal cell border in 2D.
            float HexEdgeMask(float2 uv, float lineWidth)
            {
                const float2 r = float2(1.0, 1.7320508);
                const float2 h = r * 0.5;
                float2 a = fmod(abs(uv), r) - h;
                float2 b = fmod(abs(uv - h), r) - h;
                float2 gv = dot(a, a) < dot(b, b) ? a : b;
                float edgeDist = 0.5 - max(abs(gv.x), dot(abs(gv), normalize(r)));
                return 1.0 - smoothstep(0.0, max(0.005, lineWidth), edgeDist);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS);

                OUT.positionCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS = normInputs.normalWS;
                OUT.positionOS = IN.positionOS.xyz;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 viewDirWS = normalize(GetWorldSpaceViewDir(IN.positionWS));
                float3 normalWS = normalize(IN.normalWS);

                // Fresnel edge falloff: clear silhouette inside, luminous energy rim on edges.
                float ndotv = saturate(dot(normalWS, viewDirWS));
                float fresnel = pow(1.0 - ndotv, _FresnelPower);

                // Cylindrical projection around shield Y-axis prevents capsule polar pinching.
                float angle = atan2(IN.positionOS.x, IN.positionOS.z) / (2.0 * PI) + 0.5;
                float2 hexUV = float2(angle * 2.0, IN.positionOS.y) * _GridScale;
                float gridMask = HexEdgeMask(hexUV, _GridLineWidth);

                // Scrolling upward energy scanlines.
                float scanWave = sin(IN.positionOS.y * _ScanFrequency - _Time.y * _ScanSpeed * 4.0) * 0.5 + 0.5;
                float scanLine = smoothstep(0.65, 1.0, scanWave) * _ScanIntensity;

                // Localized spherical ripple at the latest bullet impact point.
                float hitDist = distance(IN.positionWS, _HitPoint.xyz);
                float hitFalloff = saturate(1.0 - hitDist / max(0.05, _HitRadius));
                float hitFlash = (hitFalloff * hitFalloff) * _HitIntensity;
                float pulseSurge = _PulseIntensity * 0.45;

                // Keep center very transparent so the enemy armor & glowing visor stay crisp.
                float edgeVisibility = saturate(fresnel * _FresnelIntensity);
                float patternAlpha = (gridMask * 0.28 + scanLine * 0.35) * lerp(0.35, 1.0, fresnel);
                float finalAlpha = saturate(_CenterAlpha + edgeVisibility * 0.72 + patternAlpha + hitFlash * 0.75 + pulseSurge);

                half3 baseRgb = lerp(_BaseColor.rgb, _RimColor.rgb, saturate(fresnel * 1.15));
                half3 gridRgb = _RimColor.rgb * (gridMask * _GridIntensity + scanLine);
                half3 impactRgb = _HitColor.rgb * (hitFlash * 2.2 + pulseSurge * 1.3);
                half3 finalRgb = baseRgb * (0.65 + fresnel * 1.1) + gridRgb + impactRgb;

                return half4(finalRgb, finalAlpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
