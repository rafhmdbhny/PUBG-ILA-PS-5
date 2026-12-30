Shader "Custom/URPDaytimeCloudsSky"
{
    Properties
    {
        _ZenithColor ("Sky Zenith Color", Color) = (0.14, 0.48, 0.88, 1)
        _HorizonColor ("Sky Horizon Color", Color) = (0.68, 0.88, 0.99, 1)
        _GroundColor ("Ground Bounce Color", Color) = (0.56, 0.62, 0.68, 1)
        _SunColor ("Sun Core Color", Color) = (1.0, 0.98, 0.88, 1)
        _SunHaloColor ("Sun Halo Color", Color) = (1.0, 0.88, 0.62, 1)
        _SunSize ("Sun Disc Size", Range(0.005, 0.12)) = 0.032
        _CloudColor ("Cloud Lit Color", Color) = (1.0, 1.0, 1.0, 1)
        _CloudShadowColor ("Cloud Shadow Color", Color) = (0.76, 0.84, 0.94, 1)
        _CloudCoverage ("Cloud Coverage", Range(0.1, 0.9)) = 0.48
        _CloudSoftness ("Cloud Softness", Range(0.02, 0.4)) = 0.18
        _CloudScale ("Cloud Scale", Range(0.5, 6.0)) = 2.1
        _CloudSpeed ("Cloud Drift Speed", Range(0.0, 0.15)) = 0.022
        _Exposure ("Exposure", Range(0.5, 2.0)) = 1.08
    }

    SubShader
    {
        Tags
        {
            "Queue"="Background"
            "RenderType"="Background"
            "PreviewType"="Skybox"
            "RenderPipeline"="UniversalPipeline"
        }

        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 dir         : TEXCOORD0;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _ZenithColor;
                half4 _HorizonColor;
                half4 _GroundColor;
                half4 _SunColor;
                half4 _SunHaloColor;
                float _SunSize;
                half4 _CloudColor;
                half4 _CloudShadowColor;
                float _CloudCoverage;
                float _CloudSoftness;
                float _CloudScale;
                float _CloudSpeed;
                float _Exposure;
            CBUFFER_END

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);

                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));

                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            float CloudFbm(float2 p)
            {
                float value = 0.0;
                float amp = 0.52;
                float2x2 rot = float2x2(0.80, -0.60, 0.60, 0.80);

                value += amp * ValueNoise(p); p = mul(rot, p * 2.03); amp *= 0.5;
                value += amp * ValueNoise(p); p = mul(rot, p * 2.05); amp *= 0.5;
                value += amp * ValueNoise(p); p = mul(rot, p * 2.01); amp *= 0.5;
                value += amp * ValueNoise(p);

                return value;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.dir = IN.positionOS.xyz;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 viewDir = normalize(IN.dir);

                // 1. Gradien langit siang hari cerah (biru langit -> biru muda horizon)
                float skyT = pow(saturate(viewDir.y), 0.55);
                half3 skyCol = lerp(_HorizonColor.rgb, _ZenithColor.rgb, skyT);

                // 2. Pantulan lembut untuk belahan bawah horizon
                float groundMask = smoothstep(0.04, -0.14, viewDir.y);
                skyCol = lerp(skyCol, _GroundColor.rgb, groundMask);

                // 3. Arah matahari mengikuti Directional Light utama (_MainLightPosition)
                float sunLen = length(_MainLightPosition.xyz);
                float3 sunDir = sunLen > 0.001 ? (_MainLightPosition.xyz / sunLen) : normalize(float3(0.32, 0.42, 0.85));
                float sunDot = saturate(dot(viewDir, sunDir));

                // Glow & halo lembut matahari
                float sunHaloWide = pow(sunDot, 12.0) * 0.28;
                float sunHaloTight = pow(sunDot, 120.0) * 0.65;
                float sunDisc = smoothstep(cos(_SunSize * 1.15), cos(_SunSize * 0.85), dot(viewDir, sunDir));

                skyCol += _SunHaloColor.rgb * (sunHaloWide + sunHaloTight) * (1.0 - groundMask);
                skyCol = lerp(skyCol, _SunColor.rgb * 1.35, sunDisc * (1.0 - groundMask));

                // 4. Awan putih fluffy stylized yang bergerak pelan
                if (viewDir.y > 0.01)
                {
                    float2 cloudUV = (viewDir.xz / (viewDir.y + 0.18)) * _CloudScale;
                    cloudUV += float2(_Time.y * _CloudSpeed, _Time.y * _CloudSpeed * 0.42);

                    float baseNoise = CloudFbm(cloudUV);
                    float litSample = CloudFbm(cloudUV + sunDir.xz * 0.09);

                    float threshold = 1.0 - _CloudCoverage;
                    float cloudMask = smoothstep(threshold, threshold + _CloudSoftness, baseNoise);

                    // Efek ketebalan awan + pinggiran hangat terkena sinar matahari
                    float lightDiff = saturate((baseNoise - litSample) * 2.8 + 0.58 + sunDot * 0.28);
                    half3 cloudCol = lerp(_CloudShadowColor.rgb, _CloudColor.rgb, lightDiff);
                    cloudCol += _SunHaloColor.rgb * (pow(sunDot, 10.0) * 0.22);

                    // Memudar halus di dekat garis horizon agar tidak terlihat terpotong
                    float horizonFade = smoothstep(0.01, 0.18, viewDir.y);
                    float finalCloudAlpha = cloudMask * horizonFade * 0.94;

                    // Matahari sedikit terlihat di balik awan tipis
                    float sunBreak = 1.0 - finalCloudAlpha * 0.82;
                    skyCol = lerp(skyCol, cloudCol, finalCloudAlpha);
                    skyCol += _SunColor.rgb * (sunDisc * 0.25 * (1.0 - sunBreak));
                }

                return half4(skyCol * _Exposure, 1.0);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
