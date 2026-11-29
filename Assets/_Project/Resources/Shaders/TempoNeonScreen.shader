Shader "TempoBlade/NeonScreen"
{
    Properties
    {
        // uGUI sozlesmesi: sprite'siz Image material.mainTexture okur ve CanvasRenderer dokuyu buraya yazar. Efekt
        // dokuyu orneklemez (tamamen prosedurel).
        [PerRendererData] _MainTex ("UI Texture", 2D) = "white" {}
        _Strength ("Strength", Float) = 1.0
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
            Name "TempoNeonScreen"

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            // Global tempo neon parameters updated every frame by TempoNeonDirector
            float4 _TempoNeonParams;
            float4 _TempoNeonColor;
            float4 _TempoNeonColor2;
            float _TempoNeonTime;

            CBUFFER_START(UnityPerMaterial)
                float _Strength;
            CBUFFER_END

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

            // Precision-safe procedural hashes and 2D value noise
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

            float ValueNoise2D(float2 p)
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

            // Analytic hexagonal grid outline mask (0 interior, 1 on hex border)
            float HexGridOutline(float2 p)
            {
                const float2 s = float2(1.0, 1.7320508);
                float2 centerA = (floor(p / s) + 0.5) * s;
                float2 centerB = (floor((p - s * 0.5) / s) + 1.0) * s;
                float2 deltaA = p - centerA;
                float2 deltaB = p - centerB;
                float2 hexLocal = (dot(deltaA, deltaA) < dot(deltaB, deltaB)) ? deltaA : deltaB;
                float2 a = abs(hexLocal);
                float edgeMetric = max(dot(a, float2(0.5, 0.8660254)), a.x);
                return smoothstep(0.455, 0.495, edgeMetric);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float I = saturate(_TempoNeonParams.x);
                float tier = _TempoNeonParams.y;
                float B = saturate(_TempoNeonParams.z);
                float G = saturate(_TempoNeonParams.w);
                float t = _TempoNeonTime;
                float strength = max(_Strength, 0.0);

                // Invisible when tempo params are zero or strength is zero
                if (I + B + G <= 0.0001 || strength <= 0.0001)
                {
                    return half4(0.0, 0.0, 0.0, 0.0);
                }

                float2 uv = IN.uv;
                float screenW = max(_ScreenParams.x, 1.0);
                float screenH = max(_ScreenParams.y, 1.0);
                float aspect = screenW / screenH;

                float2 centered = (uv - 0.5) * float2(aspect, 1.0);
                float cornerDist = length((uv - 0.5) * 2.0) * 0.70710678; // 0 center, 1 corners
                float t3 = smoothstep(2.4, 2.8, tier);

                // Premultiplied accumulation: addRGB glows additively, darkAlpha darkens background
                float3 addRGB = float3(0.0, 0.0, 0.0);
                float darkAlpha = 0.0;

                // 1) Neon frame hugging screen edges with beat pulse; T3 adds electric edge noise and corner flares
                float2 edgeDist2 = min(uv, 1.0 - uv) * float2(aspect, 1.0);
                float edgeDist = min(edgeDist2.x, edgeDist2.y);
                float frameWidth = lerp(0.02, 0.09, I);
                float frameMask = 1.0 - smoothstep(0.0, frameWidth, edgeDist);
                float frameProfile = pow(max(frameMask, 1e-4), 2.2) * 0.80 + pow(max(frameMask, 1e-4), 5.5) * 0.55;
                float beat = 0.92 + 0.08 * sin(t * lerp(1.5, 4.0, I));
                float framePower = smoothstep(0.05, 1.0, I) * beat;

                addRGB += _TempoNeonColor.rgb * frameProfile * framePower * 0.30;

                if (t3 > 0.001)
                {
                    // Animated electric noise along perimeter
                    float perimCoord = uv.x * aspect + uv.y;
                    float n1 = ValueNoise2D(float2(perimCoord * 18.0, t * 7.5));
                    float n2 = ValueNoise2D(float2((uv.x * aspect - uv.y) * 32.0, -t * 11.5));
                    float electricArc = smoothstep(0.56, 0.94, n1 * 0.62 + n2 * 0.55)
                        * pow(max(frameMask, 1e-4), 2.4);
                    addRGB += lerp(_TempoNeonColor.rgb, _TempoNeonColor2.rgb, 0.60) * electricArc * t3 * 0.35 * I;

                    // Corner flares in secondary accent color
                    float cornerProx = saturate(1.0 - length(edgeDist2) / 0.28);
                    float cornerPulse = 0.88 + 0.12 * sin(t * 3.0 + (uv.x + uv.y) * 4.5);
                    float cornerFlare = pow(max(cornerProx, 1e-4), 2.1) * cornerPulse;
                    addRGB += _TempoNeonColor2.rgb * cornerFlare * t3 * 0.35 * I;
                }

                // 2) Scanlines and fine grain (visible from I = 0.2, max alpha ~0.10, low in center)
                float scanVis = smoothstep(0.4, 1.0, I);
                if (scanVis > 0.001)
                {
                    float scanWave = 0.5 + 0.5 * sin(uv.y * screenH * 1.5707963);
                    float2 grainCell = floor(uv * float2(screenW, screenH) * 0.5);
                    float grain = Hash21(grainCell + floor(t * 24.0) * 17.31);

                    float centerAtten = lerp(0.65, 1.0, smoothstep(0.25, 0.85, cornerDist));
                    float scanDark = (scanWave * 0.03 + grain * 0.01) * scanVis * centerAtten;
                    darkAlpha += scanDark;

                    // Faint neon grain sparkle near outer edges
                    float edgeGlint = step(0.92, grain) * smoothstep(0.55, 1.0, cornerDist);
                    addRGB += _TempoNeonColor.rgb * edgeGlint * scanVis * 0.03;
                }

                // 3) Glitch blocks and horizontal bars (additive cyan/violet/crimson, 20 Hz, when G > 0.05)
                float glitchVis = smoothstep(0.05, 0.16, G);
                if (glitchVis > 0.001)
                {
                    float gStep = floor(t * 20.0);

                    // Wide thin horizontal glitch bars (bigger and more frequent with G)
                    float2 barGrid = float2(lerp(6.5, 3.0, G), lerp(38.0, 20.0, G));
                    float2 barCell = floor(uv * barGrid);
                    float barRand = Hash21(barCell + gStep * 13.73);
                    float barMask = step(lerp(0.996, 0.965, G), barRand);

                    // Chunkier rectangular glitch blocks
                    float2 rectGrid = float2(lerp(18.0, 8.5, G), lerp(15.0, 7.5, G));
                    float2 rectCell = floor(uv * rectGrid);
                    float rectRand = Hash21(rectCell + gStep * 29.31 + 41.1);
                    float rectMask = step(lerp(0.998, 0.982, G), rectRand);

                    float colorSeed = Hash21((barMask > 0.5 ? barCell : rectCell) + gStep * 7.19 + 3.7);
                    float3 cCyan    = float3(0.133, 0.827, 0.933); // #22D3EE
                    float3 cViolet  = float3(0.545, 0.361, 0.965); // #8B5CF6
                    float3 cCrimson = float3(0.937, 0.267, 0.267); // #EF4444
                    float3 blockCol = (colorSeed < 0.333) ? cCyan : ((colorSeed < 0.666) ? cViolet : cCrimson);

                    float centerCalm = smoothstep(0.35, 0.9, cornerDist);
                    addRGB += blockCol * (barMask * 0.26 + rectMask * 0.22) * glitchVis * centerCalm;
                }

                // 4) Expanding tier-colored burst shockline ring from center on B
                if (B > 0.001)
                {
                    float rad = length(centered);
                    float ringRadius = lerp(0.95, 0.05, B);
                    float ringWidth = 0.011 + 0.016 * B;
                    float dMain = (rad - ringRadius) / max(ringWidth, 1e-4);
                    float ringMain = exp(-dMain * dMain);

                    float dEcho = (rad - max(ringRadius - 0.045, 0.0)) / max(ringWidth * 1.65, 1e-4);
                    float ringEcho = exp(-dEcho * dEcho) * 0.32;

                    float burstFade = smoothstep(0.0, 0.12, B) * saturate(B * 1.35);
                    float3 ringCol = lerp(_TempoNeonColor.rgb, _TempoNeonColor2.rgb, 0.25);
                    addRGB += ringCol * (ringMain + ringEcho) * burstFade * 0.4;
                }

                // 5) T3 extras: slow diagonal digital rain near left/right edges + faint outer 20% hex shimmer
                if (t3 > 0.001)
                {
                    // Diagonal digital rain near left and right borders only
                    float sideDist = min(uv.x, 1.0 - uv.x);
                    float sideMask = 1.0 - smoothstep(0.0, 0.17, sideDist);
                    if (sideMask > 0.001)
                    {
                        float2 rainUV = float2(uv.x * aspect + uv.y * 0.22, uv.y);
                        float colIndex = floor(rainUV.x * 46.0);
                        float colSpeed = 0.32 + 0.42 * Hash11(colIndex * 7.13);
                        float colPhase = Hash11(colIndex * 19.71);
                        float yPos = frac(rainUV.y * 3.2 + t * colSpeed + colPhase);
                        float colLit = step(0.60, Hash11(colIndex * 31.3 + floor(t * 0.45)));
                        float colCore = 1.0 - abs(frac(rainUV.x * 46.0) * 2.0 - 1.0);
                        float streak = pow(max(1.0 - yPos, 1e-4), 5.0) * smoothstep(0.45, 0.90, colCore) * colLit;
                        float3 rainCol = lerp(_TempoNeonColor.rgb, _TempoNeonColor2.rgb, Hash11(colIndex + 3.0));
                        addRGB += rainCol * streak * sideMask * t3 * 0.25 * I;
                    }

                    // Faint hex grid shimmer restricted to the outer 20% of the screen
                    float minEdgeUV = min(min(uv.x, 1.0 - uv.x), min(uv.y, 1.0 - uv.y));
                    float outer20 = 1.0 - smoothstep(0.0, 0.20, minEdgeUV);
                    if (outer20 > 0.001)
                    {
                        float hexLine = HexGridOutline(centered * 16.0);
                        float shimmer = 0.45 + 0.55 * sin(centered.x * 7.0 - centered.y * 5.0 + t * 3.2);
                        float3 hexCol = lerp(_TempoNeonColor2.rgb, _TempoNeonColor.rgb, 0.35);
                        addRGB += hexCol * hexLine * shimmer * outer20 * t3 * 0.10 * I;
                    }
                }

                // 6) Slight vignette darkening scaled by I (max 0.35 at corners, 0 in center)
                float vigAlpha = smoothstep(0.42, 1.0, cornerDist) * 0.2 * I;
                darkAlpha += vigAlpha;

                // Enforce readability ceiling in screen center (center darkening max 0.08)
                float maxAllowedDark = lerp(0.08, 0.45, smoothstep(0.35, 0.95, cornerDist));
                darkAlpha = min(darkAlpha, maxAllowedDark);

                // Final premultiplied output scaled by _Strength and vertex color
                float3 outRGB = addRGB * strength * IN.color.rgb;
                float outAlpha = saturate(darkAlpha * strength);
                return half4(outRGB, outAlpha) * IN.color.a;
            }
            ENDHLSL
        }
    }
}
