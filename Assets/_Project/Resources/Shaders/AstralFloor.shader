// TempoBlade/AstralFloor: islak obsidyen zemin (manifest: floor).
// UV0: BaseColor/Normal/MRA (4 m doseme). UV1: oda basina makro harita (R islaklik, G kir ve genis AO, B ton).
// Makro yoksa (_HasMacro = 0) deger (0, 1, 0.5) sayilir. Yansima: AstralPlanarReflection'in ayna kamerasi
// (_AstralReflectionTex, yatay ters); kapaliysa yalniz cevre kupu kullanilir. Kakma MRA metaliginden bulunur.
Shader "TempoBlade/AstralFloor"
{
    Properties
    {
        [MainTexture] _BaseMap ("Taban Dokusu", 2D) = "white" {}
        [MainColor] _BaseColor ("Taban Rengi", Color) = (1, 1, 1, 1)
        [Normal] _BumpMap ("Normal (OpenGL +Y)", 2D) = "bump" {}
        _BumpScale ("Normal Gucu", Range(0, 3)) = 1
        _MRAMap ("MRA (R metal, G AO, B detay, A puruzsuz)", 2D) = "white" {}
        _MacroMap ("Makro (UV1: R islak, G kir, B ton)", 2D) = "black" {}
        _ChannelMap ("Kanal (UV1: R mesafe, B yakinlik, A kol)", 2D) = "black" {}
        _HasChannel ("Kanal Halesi", Range(0, 1)) = 0
        _HasMacro ("Makro Var", Range(0, 1)) = 0
        _Metallic ("Metalik Carpani", Range(0, 1)) = 0
        _Smoothness ("Puruzsuzluk Carpani", Range(0, 1)) = 0.6
        _OcclusionStrength ("AO Gucu", Range(0, 1)) = 1
        _Tiling ("UV Dosemesi", Float) = 1
        [Header(Isima)]
        _EmissionMap ("Isima Dokusu", 2D) = "black" {}
        [HDR] _EmissionColor ("Isima Rengi", Color) = (0, 0, 0, 1)
        _EmissionStrength ("Isima Siddeti", Float) = 1
        _TierEmission ("Kakma Isimasi (T0-T3; yalniz zemin dokusunda kakma varsa)", Vector) = (0, 0, 0, 0)
        _CrackMap ("Prosedurel Catlak (R uzaklik, G faz)", 2D) = "white" {}
        _CrackStrength ("Prosedurel Catlak Gucu", Range(0, 1)) = 0
        _CrackTiling ("Catlak Dosemesi (1/m)", Float) = 0.055
        [Header(Islaklik)]
        _WetSmoothness ("Birikinti Puruzsuzlugu", Range(0, 1)) = 0.95
        _WetDarken ("Islak Koyulasma", Range(0, 1)) = 0.55
        _Damp ("Genel Nem", Range(0, 1)) = 0.5
        _Reflection ("Duzlemsel Yansima", Range(0, 10)) = 5
        _ReflectionDistort ("Yansima Dalgalanmasi", Range(0, 0.2)) = 0.045
        _Streak ("Yansimanin Dikey Uzamasi", Range(0, 0.3)) = 0.10
        _Column ("Isik Sutunu Siddeti", Range(0, 8)) = 6
        _SunSpec ("Birikintide Yonlu Isik Parlamasi", Range(0, 1)) = 0.25
        _Neutral ("Dagilimda Notrluk", Range(0, 1)) = 0.6
        _F0 ("Islak F0 (manifest: wetF0)", Range(0, 0.3)) = 0.07
        [HDR] _RimColor ("Kenar Isigi", Color) = (0, 0, 0, 1)
        _Band ("Basamaklama", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" "UniversalMaterialType" = "Lit" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            float4 _BaseColor;
            float4 _EmissionColor;
            float4 _TierEmission;
            float4 _RimColor;
            float _BumpScale;
            float _HasMacro;
            float _HasChannel;
            float _Metallic;
            float _Smoothness;
            float _OcclusionStrength;
            float _Tiling;
            float _EmissionStrength;
            float _CrackStrength;
            float _CrackTiling;
            float _WetSmoothness;
            float _WetDarken;
            float _Damp;
            float _Reflection;
            float _ReflectionDistort;
            float _Streak;
            float _Column;
            float _SunSpec;
            float _Neutral;
            float _F0;
            float _Band;
        CBUFFER_END
        TEXTURE2D(_BaseMap);     SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap);     SAMPLER(sampler_BumpMap);
        TEXTURE2D(_MRAMap);      SAMPLER(sampler_MRAMap);
        TEXTURE2D(_MacroMap);    SAMPLER(sampler_MacroMap);
        TEXTURE2D(_ChannelMap);  SAMPLER(sampler_ChannelMap);
        TEXTURE2D(_EmissionMap); SAMPLER(sampler_EmissionMap);
        TEXTURE2D(_CrackMap);    SAMPLER(sampler_CrackMap);

        float3 AstralVertexOffset(float3 positionOS, float4 color, float2 uv) { return positionOS; }
        void AstralClip(float2 uv) { }
        ENDHLSL

        Pass
        {
            Name "AstralForward"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_instancing
            #include "Assets/_Project/Scripts/VFX/Astral/ShaderLibrary/AstralLighting.hlsl"

            TEXTURE2D(_AstralReflectionTex);
            SAMPLER(sampler_AstralReflectionTex);
            float4 _AstralReflectionParams; // x acik (0/1), y en yuksek mip, z siddet, w bos

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
                float2 uv1        : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float4 tangentWS  : TEXCOORD2;
                float4 uv         : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                OUT.positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionCS = TransformWorldToHClip(OUT.positionWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.tangentWS = float4(TransformObjectToWorldDir(IN.tangentOS.xyz, false), IN.tangentOS.w * GetOddNegativeScale());
                OUT.uv = float4(IN.uv, IN.uv1);
                return OUT;
            }

            // Ayna kamerasinin goruntusu yataydan terstir (ust simetri yerine donus kullanildigi icin). Puruzlu yerde
            // mip artar, ornekler ekranda dikey dizilir: islak tastaki uzun isik cizgileri.
            half3 SampleReflection(float2 screenUV, float3 nStage, half roughness)
            {
                float2 uv = float2(1.0 - screenUV.x, screenUV.y);
                uv += float2(-nStage.x, nStage.z) * _ReflectionDistort;
                float lod = min(1.3, saturate(roughness * 1.5) * _AstralReflectionParams.y);
                float stretch = _Streak * (0.35 + roughness);
                half3 c = SAMPLE_TEXTURE2D_LOD(_AstralReflectionTex, sampler_AstralReflectionTex, uv, lod).rgb * 0.30;
                // Uzun sutun: yalniz parlak kaynaklar kalir, boylece kristal ve pencere uzun iz birakir, siluet bulanmaz.
                half3 column = 0.0;
                for (int k = 1; k <= 4; k++)
                {
                    float2 o = float2(0.0, stretch * (0.8 + k * 0.75));
                    half3 up = SAMPLE_TEXTURE2D_LOD(_AstralReflectionTex, sampler_AstralReflectionTex, uv + o, lod + 1.2).rgb;
                    half3 down = SAMPLE_TEXTURE2D_LOD(_AstralReflectionTex, sampler_AstralReflectionTex, uv - o, lod + 1.2).rgb;
                    column += max(0.0, up - 0.30) / k + max(0.0, down - 0.30) / k;
                }
                c += column * 0.20;
                c += SAMPLE_TEXTURE2D_LOD(_AstralReflectionTex, sampler_AstralReflectionTex, uv + float2(0.0, stretch * 0.5), lod + 0.5).rgb * 0.2;
                c += SAMPLE_TEXTURE2D_LOD(_AstralReflectionTex, sampler_AstralReflectionTex, uv - float2(0.0, stretch * 0.5), lod + 0.5).rgb * 0.2;
                c += SAMPLE_TEXTURE2D_LOD(_AstralReflectionTex, sampler_AstralReflectionTex, uv + float2(0.0, stretch), lod + 1.0).rgb * 0.12;
                c += SAMPLE_TEXTURE2D_LOD(_AstralReflectionTex, sampler_AstralReflectionTex, uv - float2(0.0, stretch), lod + 1.0).rgb * 0.12;
                return c;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                float2 uv = (IN.uv.xy * _BaseMap_ST.xy + _BaseMap_ST.zw) * _Tiling;
                half4 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv) * _BaseColor;
                half4 mra = SAMPLE_TEXTURE2D(_MRAMap, sampler_MRAMap, uv);
                half3 macro = lerp(half3(0.0, 1.0, 0.5), SAMPLE_TEXTURE2D(_MacroMap, sampler_MacroMap, IN.uv.zw).rgb, _HasMacro);

                // Sozlesme bolum 3 formulu: makro islaklik MRA.b ile kirilir, derzler ve oyuklar once dolar.
                half wetEdge = macro.r + (mra.b - 0.5) * 0.28;
                half puddle = smoothstep(0.42, 0.72, wetEdge);
                float3 stage0 = AstralToStage(IN.positionWS);
                // Secici islak parilti: genis, duzensiz bolgeler. Kalan tas mat ve koyudur.
                half sheen = smoothstep(0.54, 0.74, AstralFbm(stage0.xz * float2(0.24, 0.36) + 2.7)) * (0.55 + 0.45 * mra.b);
                half deep = smoothstep(0.30, 0.66, AstralFbm(stage0.xz * 0.13 + 7.3));
                half wet = saturate(max(puddle, _Damp * (0.65 + 0.35 * mra.b)));

                half bump = _BumpScale * lerp(1.0, 0.15, puddle);
                half3 nTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uv), bump);
                float3 N = AstralNormalWS(nTS, IN.normalWS, IN.tangentWS);
                half3 V = GetWorldSpaceNormalizeViewDir(IN.positionWS);
                float3 nStage = AstralToStage(N);

                half3 base = albedo.rgb * lerp(1.0, _WetDarken, wet);
                base *= lerp(0.45, 1.0, macro.g) * (0.75 + 0.5 * macro.b);
                base *= lerp(0.38, 0.84, deep) * lerp(1.0, 0.78, sheen);
                half metal = mra.r * _Metallic;
                half smooth = lerp(mra.a * _Smoothness, _WetSmoothness, puddle);
                smooth = lerp(smooth, max(smooth, 0.78), wet * 0.8 * (0.35 + 0.65 * sheen));
                smooth = lerp(smooth, max(smooth, 0.88), sheen * 0.75);
                half eclipse = saturate(_AstralState.x);

                float2 screenUV = GetNormalizedScreenSpaceUV(IN.positionCS);
                half gate = AstralGlowGate();
                half3 emission = SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, uv).rgb * _EmissionColor.rgb * _EmissionStrength;

                // Altin kakma isigi icinden tasir: metal maske, akan faz, yerden gecen dalga.
                half inlay = smoothstep(0.35, 0.75, mra.r) * step(0.001, _Metallic);
                float3 stage = AstralToStage(IN.positionWS);
                half flow = 0.65 + 0.35 * sin(length(stage.xz) * 1.1 - _AstralTempo.w * 2.6);
                half tier = AstralTierWeight(_TierEmission);
                half wave = AstralWaveRing(IN.positionWS, 0.8);
                emission += inlay * (AstralEnergy() * tier * flow + _AstralWaveColor.rgb * wave * 1.5);
                emission += _AstralWaveColor.rgb * wave * 0.05;

                // Prosedurel catlak: kitin kendi catlak agi yoksa. Kiyidan merkeze dogru yayilir.
                if (_CrackStrength > 0.001 && _AstralState.z > 0.001)
                {
                    half4 crack = SAMPLE_TEXTURE2D(_CrackMap, sampler_CrackMap, stage.xz * _CrackTiling);
                    half vein = smoothstep(0.50, 0.68, AstralFbm(stage.xz * 0.17 + 4.3));
                    float half_ = max(_AstralCenter.w, 1.0);
                    float3 rel = AstralToStage(IN.positionWS - _AstralCenter.xyz);
                    half fromEdge = saturate(length(rel.xz) / half_);
                    half reach = smoothstep(1.42 - _AstralState.z, 1.80 - _AstralState.z, fromEdge + crack.g * 0.12) * vein;
                    half wide = 0.004 + 0.010 * vein;
                    half coreLine = 1.0 - smoothstep(wide * 0.5, wide * 1.5 + fwidth(crack.r), crack.r);
                    half halo = exp(-crack.r * 30.0);
                    half pulse = 0.7 + 0.3 * sin(crack.g * 6.28 + _AstralTempo.w * 3.2);
                    base *= 1.0 - 0.85 * coreLine * reach * _CrackStrength;
                    emission += (AstralEnergy() * (coreLine * 1.7 + halo * 0.10)) * (reach * pulse * _CrackStrength);
                }

                SurfaceData s = (SurfaceData)0;
                s.albedo = lerp(base, AstralLuma(base).xxx * 0.75, eclipse);
                s.metallic = metal;
                s.smoothness = AstralSpecularAA(smooth, N);
                s.occlusion = lerp(1.0, mra.g, _OcclusionStrength) * lerp(0.7, 1.0, macro.g);
                s.emission = emission * gate;
                s.alpha = 1.0;

                InputData d = AstralInputData(IN.positionCS, IN.positionWS, N);
                AstralStyle style = AstralDefaultStyle();
                style.band = _Band;
                style.neutralDiffuse = _Neutral * (1.0 - metal);
                style.sunSpec = (1.0 - _SunSpec) * puddle; // uzun izi yalniz sutun cizer (olculdu: beyaz leke yonlu isiktandi)
                style.pointSpec = 1.0; // gurultulu yansima lekesi yerine asagidaki sutun
                half3 color = AstralLit(d, s, style);

                color += AstralRiftLight(s.albedo * (1.0 - 0.6 * metal), N, IN.positionWS, 1.0) * s.occlusion;
                // Kahramani izleyen soguk isik havuzu: dokuyu aydinlatir, kendi rengini basmaz.
                if (_AstralHero.w > 0.001)
                {
                    float3 toHero = AstralToStage(IN.positionWS - _AstralHero.xyz);
                    half pool = exp(-dot(toHero.xz, toHero.xz) / 5.3);
                    color += s.albedo * half3(0.74, 0.87, 1.0) * (pool * 0.42 * _AstralHero.w * s.occlusion);
                }

                // Isik sutunlari: yalniz islak yerde guclu, kuru tasta cok soluk. Normal haritasi izi kirar.
            #if defined(_ADDITIONAL_LIGHTS)
                if (_Column > 0.001)
                {
                    half breakup = (nStage.x * 3.0 + (AstralNoise(stage.xz * float2(0.8, 1.5)) - 0.5) * 0.40);
                    half rows = AstralNoise(float2(stage.x * 0.7, stage.z * 1.9));
                    half cut = smoothstep(0.40, 0.54, rows + puddle * 0.16);
                    half3 columns = 0.0;
                    InputData inputData = d;
                    uint pixelLightCount = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(pixelLightCount)
                    #if USE_CLUSTER_LIGHT_LOOP
                        int index = lightIndex;
                    #else
                        int index = GetPerObjectLightIndex(lightIndex);
                    #endif
                    #if USE_STRUCTURED_BUFFER_FOR_LIGHT_DATA
                        float4 lp = _AdditionalLightsBuffer[index].position;
                        half3 lc = _AdditionalLightsBuffer[index].color.rgb;
                        half4 la = _AdditionalLightsBuffer[index].attenuation;
                    #else
                        float4 lp = _AdditionalLightsPosition[index];
                        half3 lc = _AdditionalLightsColor[index].rgb;
                        half4 la = _AdditionalLightsAttenuation[index];
                    #endif
                        if (lp.w > 0.5) columns += AstralLightColumn(IN.positionWS, lp.xyz, lc, la.x, breakup, cut);
                    LIGHT_LOOP_END
                    half wetColumn = lerp(0.05, 1.0, saturate(puddle + 0.65 * sheen));
                    // Ust uste binen izler beyaza doymasin: ton kalir, en parlak yer sinirlanir.
                    half3 wetLight = columns * (_Column * 0.16 * wetColumn * s.occlusion * gate);
                    wetLight *= 0.62 / (0.62 + max(wetLight.r, max(wetLight.g, wetLight.b)));
                    color += wetLight;
                }
            #endif

                // Kanaldan once degil, islak isik toplandiktan sonra sinirlanir (asagida).
                if (_HasChannel > 0.5 && _AstralChannel.y > 0.001)
                {
                    half4 channel = SAMPLE_TEXTURE2D(_ChannelMap, sampler_ChannelMap, IN.uv.zw);
                    half halo = channel.b * channel.b * (0.10 + 0.22 * max(puddle, sheen));
                    color += AstralChannelLight(channel.r, channel.a, 0.5, IN.positionWS) * halo;
                }

                if (_AstralReflectionParams.x > 0.5)
                {
                    half rough = 1.0 - smooth;
                    float2 ripple = (AstralNoise(stage.xz * 2.3 + _AstralTempo.w * 0.25) - 0.5).xx;
                    ripple.y = AstralNoise(stage.zx * 2.1 - _AstralTempo.w * 0.2) - 0.5;
                    nStage.xz += ripple * (0.22 * puddle);
                    half3 refl = SampleReflection(screenUV, nStage, rough);
                    half ndv = saturate(dot(N, V));
                    half f = _F0 + (1.0 - _F0) * pow(1.0 - ndv, 5.0);
                    half strength = f * lerp(0.06, 1.0, max(puddle, 0.7 * sheen)) * lerp(1.0, 1.45, max(puddle, 0.6 * sheen)) * (1.0 - 0.65 * rough) * s.occlusion;
                    strength *= lerp(1.0, 0.45, eclipse);
                    half3 tint = lerp(half3(1.0, 1.0, 1.0), albedo.rgb * 1.6, metal);
                    half3 mirrored = refl * tint * (strength * _Reflection * _AstralReflectionParams.z);
                    color += mirrored * (0.55 / (0.55 + max(mirrored.r, max(mirrored.g, mirrored.b))));
                }
                // Zeminde hicbir parilti beyaza patlamaz: ust tonlar 0,5'ten sonra yumusak doyar ve mora doner. Renk orani korunur.
                half peak = max(color.r, max(color.g, color.b));
                half over = max(0.0, peak - 0.42);
                half limited = min(peak, 0.42) + over / (1.0 + 2.4 * over);
                color *= limited / max(peak, 1e-4);
                half hotspot = saturate(over * 1.6);
                color = lerp(color, half3(0.66, 0.46, 1.0) * limited, hotspot * 0.6);
                return half4(AstralApplyFog(AstralTierColor(color, 1.0), IN.positionWS), 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ColorMask 0
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex AstralShadowVert
            #pragma fragment AstralShadowFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Assets/_Project/Scripts/VFX/Astral/ShaderLibrary/AstralPasses.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex AstralDepthVert
            #pragma fragment AstralDepthFrag
            #pragma multi_compile_instancing
            #include "Assets/_Project/Scripts/VFX/Astral/ShaderLibrary/AstralPasses.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex AstralDepthVert
            #pragma fragment AstralDepthNormalsFrag
            #pragma multi_compile_instancing
            #include "Assets/_Project/Scripts/VFX/Astral/ShaderLibrary/AstralPasses.hlsl"
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
