Shader "TempoBlade/NeonComposite"
{
    Properties
    {
        _MainTex ("Character RT", 2D) = "white" {}
        _GlowStrength ("Glow Strength", Float) = 1.0
        _SplitStrength ("Split Strength", Float) = 1.0
        _GlitchStrength ("Glitch Strength", Float) = 1.0
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
            "PreviewType" = "Plane"
            "CanUseSpriteAtlas" = "True"
        }

        Cull Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend One OneMinusSrcAlpha

        Pass
        {
            Name "TempoNeonComposite"

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            // Global tempo neon parameters updated every frame by TempoNeonDirector
            float4 _TempoNeonParams;
            float4 _TempoNeonColor;
            float4 _TempoNeonColor2;
            float _TempoNeonTime;

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _MainTex_TexelSize;
                float _GlowStrength;
                float _SplitStrength;
                float _GlitchStrength;
            CBUFFER_END

            // 12-tap two-ring disc offsets for cheap neon bloom and silhouette halo
            static const float2 kDiscOffsets[12] =
            {
                float2( 0.3400,  0.3400),
                float2(-0.3400,  0.3400),
                float2(-0.3400, -0.3400),
                float2( 0.3400, -0.3400),
                float2( 0.9239,  0.3827),
                float2( 0.3827,  0.9239),
                float2(-0.3827,  0.9239),
                float2(-0.9239,  0.3827),
                float2(-0.9239, -0.3827),
                float2(-0.3827, -0.9239),
                float2( 0.3827, -0.9239),
                float2( 0.9239, -0.3827)
            };

            // Slightly stronger inner ring weights for smoother glow falloff (sum = 12.0)
            static const float kDiscWeights[12] =
            {
                1.2, 1.2, 1.2, 1.2,
                0.9, 0.9, 0.9, 0.9,
                0.9, 0.9, 0.9, 0.9
            };

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
                float4 color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float4 color      : COLOR;
            };

            // Precision-safe procedural hashes (no sin() banding on mobile/GLES3)
            float Hash11(float p)
            {
                p = frac(p * 0.1031);
                p *= p + 33.33;
                p *= p + p;
                return frac(p);
            }

            float Hash21(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = TRANSFORM_TEX(IN.uv, _MainTex);
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float I = saturate(_TempoNeonParams.x);
                float B = saturate(_TempoNeonParams.z);
                float G = saturate(_TempoNeonParams.w);
                float t = _TempoNeonTime;
                float2 uv = IN.uv;

                // Neutral premultiplied pass-through when all tempo params are zero
                if (I + B + G <= 0.0001)
                {
                    float4 passthrough = SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, uv, 0.0);
                    return half4(passthrough.rgb * IN.color.rgb, passthrough.a) * IN.color.a;
                }

                float2 texelSize = (_MainTex_TexelSize.x > 0.0)
                    ? _MainTex_TexelSize.xy
                    : float2(1.0 / 1920.0, 1.0 / 1080.0);
                float screenHeight = (_MainTex_TexelSize.w > 0.0) ? _MainTex_TexelSize.w : 1080.0;

                // 1) Glitch horizontal slice displacement (~20 Hz re-randomization, zero below I = 0.3)
                float tStep = floor(t * 20.0);
                float sliceEnable = smoothstep(0.35, 0.6, I);
                float glitchStr = max(_GlitchStrength, 0.0);

                // Layered fine and coarse bands for irregular slice heights
                float fineOffset = Hash11(tStep * 1.37) * 7.0;
                float fineBandId = floor(uv.y * 44.0 + fineOffset);
                float fineRand = Hash21(float2(fineBandId, tStep));
                float fineMask = step(lerp(0.97, 0.80, saturate(G)), fineRand);
                float fineDir = Hash21(float2(fineBandId + 19.3, tStep)) * 2.0 - 1.0;
                float fineShift = fineMask * fineDir * (0.010 * G);

                // Larger horizontal tear bands when glitch spike G > 0.5
                float tearEnable = smoothstep(0.5, 0.72, G);
                float coarseOffset = Hash11(tStep * 3.11) * 5.0;
                float coarseBandId = floor(uv.y * 13.0 + coarseOffset);
                float coarseRand = Hash21(float2(coarseBandId + 71.7, tStep));
                float tearMask = step(lerp(0.94, 0.78, G), coarseRand) * tearEnable;
                float tearDir = Hash21(float2(coarseBandId + 113.1, tStep)) * 2.0 - 1.0;
                float tearShift = tearMask * tearDir * (0.022 * G);

                float shiftX = (fineShift + tearShift) * sliceEnable * glitchStr;
                float2 displacedUV = float2(saturate(uv.x + shiftX), uv.y);

                // 2) Horizontal RGB chromatic split (strictly zero when I == 0)
                float splitGate = step(0.0001, I);
                float baseSplitRamp = smoothstep(0.0, 0.06, I);
                float splitOffset = (0.0015 * I * I + 0.006 * G + 0.002 * B)
                    * max(_SplitStrength, 0.0) * splitGate;

                float2 uvR = float2(saturate(displacedUV.x + splitOffset), displacedUV.y);
                float2 uvG = displacedUV;
                float2 uvB = float2(saturate(displacedUV.x - splitOffset), displacedUV.y);

                float4 sR = SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, uvR, 0.0);
                float4 sG = SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, uvG, 0.0);
                float4 sB = SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, uvB, 0.0);

                float3 charRGB = float3(sR.r, sG.g, sB.b);
                float charAlpha = max(sR.a, max(sG.a, sB.a));

                // 3) Subtle vertical data streak smear on occasional columns at I > 0.85
                float streakEnable = smoothstep(0.85, 0.96, I) * glitchStr;
                float3 streakAdd = float3(0.0, 0.0, 0.0);
                if (streakEnable > 0.001)
                {
                    float streakTime = floor(t * 14.0);
                    float colId = floor(displacedUV.x * 96.0);
                    float colRand = Hash21(float2(colId, streakTime + 5.7));
                    float colActive = step(0.91, colRand) * streakEnable;
                    float pullDist = (0.008 + 0.018 * Hash21(float2(colId + 3.1, streakTime))) * colActive;
                    float4 sPull = SAMPLE_TEXTURE2D_LOD(
                        _MainTex,
                        sampler_MainTex,
                        float2(displacedUV.x, saturate(displacedUV.y + pullDist)),
                        0.0
                    );
                    streakAdd = lerp(sPull.rgb, _TempoNeonColor2.rgb * sPull.a, 0.45) * colActive * 0.2;
                }

                // 4) Scanline shimmer on characters only
                float scan = 0.5 + 0.5 * sin(uv.y * screenHeight * 1.5707963);
                charRGB *= (1.0 - 0.04 * I * scan * charAlpha);

                // 5) Cheap 12-tap disc neon bloom and silhouette halo (rises from I = 0.1 to 1.0)
                float glowStr = max(_GlowStrength, 0.0);
                float glowRamp = smoothstep(0.05, 1.0, I);
                float3 bloomAdd = float3(0.0, 0.0, 0.0);
                float3 haloAdd = float3(0.0, 0.0, 0.0);
                float haloAlpha = 0.0;

                if ((glowRamp + B) * glowStr > 0.001)
                {
                    float blurRadiusPx = lerp(2.0, 8.0, I) + B * 2.0;
                    float2 radiusUV = texelSize * blurRadiusPx;
                    float bloomThreshold = lerp(0.55, 0.25, I);

                    float3 bloomAccum = float3(0.0, 0.0, 0.0);
                    float alphaAccum = 0.0;

                    [unroll]
                    for (int k = 0; k < 12; k++)
                    {
                        float2 tapUV = saturate(displacedUV + kDiscOffsets[k] * radiusUV);
                        float4 tap = SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, tapUV, 0.0);
                        float w = kDiscWeights[k];
                        bloomAccum += max(tap.rgb - bloomThreshold, 0.0) * w;
                        alphaAccum += tap.a * w;
                    }

                    float3 blurredBloom = bloomAccum * (1.0 / 12.0);
                    float blurredAlpha = alphaAccum * (1.0 / 12.0);

                    float halo = blurredAlpha * (1.0 - charAlpha);
                    float3 haloTint = lerp(_TempoNeonColor.rgb, _TempoNeonColor2.rgb, 0.22 * G);
                    haloAdd = haloTint * halo * (glowRamp * 0.85 + B * 0.25) * glowStr;

                    float3 bloomTint = lerp(float3(1.0, 1.0, 1.0), _TempoNeonColor.rgb, 0.45);
                    bloomAdd = blurredBloom * bloomTint * (glowRamp * 0.8 + B * 0.25) * glowStr;

                    // Keep halo mostly additive with slight alpha so glow stays vivid over bright arenas
                    haloAlpha = halo * (glowRamp * 0.12 + B * 0.06) * glowStr;
                }

                // 6) Brief tier-colored additive burst wash on characters
                float3 burstWash = _TempoNeonColor.rgb * charAlpha * B * 0.15;

                // Final premultiplied composite output
                float3 outRGB = (charRGB + bloomAdd + haloAdd + streakAdd + burstWash) * IN.color.rgb;
                float outAlpha = saturate(charAlpha + haloAlpha);
                return half4(outRGB, outAlpha) * IN.color.a;
            }
            ENDHLSL
        }
    }
}
