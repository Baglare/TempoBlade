// TempoBlade/AstralSurface: tas, metal, kumas ve deri icin ortak yuzey (manifest: surface, cloth, skin).
// PBR + normal + MRA (R metalik, G AO, B kirilma maskesi, A puruzsuzluk) + emisyon + kenar isigi + hafif basamaklama.
// MPB _EmissionColor sozlesmesi (TempoEmissionDriver) korunur; ModelHitFlash malzemeyi degistirdigi icin etkilenmez.
Shader "TempoBlade/AstralSurface"
{
    Properties
    {
        [MainTexture] _BaseMap ("Taban Dokusu", 2D) = "white" {}
        [MainColor] _BaseColor ("Taban Rengi", Color) = (1, 1, 1, 1)
        [Normal] _BumpMap ("Normal (OpenGL +Y)", 2D) = "bump" {}
        _BumpScale ("Normal Gucu", Range(0, 3)) = 1
        _MRAMap ("MRA (R metal, G AO, B kirilma, A puruzsuz)", 2D) = "white" {}
        _Metallic ("Metalik Carpani", Range(0, 1)) = 0
        _Smoothness ("Puruzsuzluk Carpani", Range(0, 1)) = 0.5
        _OcclusionStrength ("AO Gucu", Range(0, 1)) = 1
        _Tiling ("UV Dosemesi", Float) = 1
        [Header(Isima)]
        _EmissionMap ("Isima Dokusu", 2D) = "white" {}
        [HDR] _EmissionColor ("Isima Rengi (MPB)", Color) = (0, 0, 0, 1)
        _EmissionStrength ("Isima Siddeti", Float) = 1
        _TierEmission ("Kademe Isimasi (T0-T3)", Vector) = (0, 0, 0, 0)
        _TierMaskB ("Kademe Maskesi: 0 isima dokusu, 1 MRA.B", Range(0, 1)) = 0
        _TempoChannel ("Tempo Kanali (1: UV2 mesafe ve kol, 2: UV3.x enine, UV3.y = 1 gecerli veri)", Range(0, 2)) = 0
        [Header(Bicem)]
        [HDR] _RimColor ("Kenar Isigi", Color) = (0.09, 0.07, 0.17, 1)
        _RimPower ("Kenar Ussu", Range(0.5, 12)) = 3.6
        _Band ("Basamaklama", Range(0, 1)) = 0.25
        _Wrap ("Isik Sarma (kumas, deri)", Range(0, 1)) = 0
        _Transmission ("Gecirgenlik Rengi", Color) = (0, 0, 0, 1)
        _EnvResponse ("Tutulma Tepkisi (1 cevre, 0 karakter)", Range(0, 1)) = 1
        _WindStrength ("Ruzgar (sancak, UV.v = 1 sabit; m)", Range(0, 0.5)) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Yuz Eleme", Float) = 2
        [Toggle(_ALPHATEST_ON)] _AlphaClip ("Alfa Kesme", Float) = 0
        _Cutoff ("Alfa Esigi", Range(0, 1)) = 0.5
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" "UniversalMaterialType" = "Lit" }
        Cull [_Cull]

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            float4 _BaseColor;
            float4 _EmissionColor;
            float4 _TierEmission;
            float4 _RimColor;
            float4 _Transmission;
            float _BumpScale;
            float _Metallic;
            float _Smoothness;
            float _OcclusionStrength;
            float _Tiling;
            float _EmissionStrength;
            float _TierMaskB;
            float _TempoChannel;
            float _RimPower;
            float _Band;
            float _Wrap;
            float _EnvResponse;
            float _Cull;
            float _AlphaClip;
            float _Cutoff;
            float _WindStrength;
        CBUFFER_END
        TEXTURE2D(_BaseMap);     SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap);     SAMPLER(sampler_BumpMap);
        TEXTURE2D(_MRAMap);      SAMPLER(sampler_MRAMap);
        TEXTURE2D(_EmissionMap); SAMPLER(sampler_EmissionMap);

        float2 AstralUV(float2 uv) { return (uv * _BaseMap_ST.xy + _BaseMap_ST.zw) * _Tiling; }
        float3 AstralVertexOffset(float3 positionOS, float4 color, float2 uv)
        {
            if (_WindStrength < 0.0001) return positionOS;
            float3 ws = TransformObjectToWorld(positionOS);
            float hang = saturate(1.0 - uv.y);
            float wave = sin(_Time.y * 1.3 + ws.x * 0.8 + hang * 3.6) + 0.4 * sin(_Time.y * 2.9 + hang * 7.0);
            return positionOS + TransformWorldToObjectDir(float3(0.35, 0.0, -1.0), false) * (wave * hang * hang * _WindStrength);
        }
        void AstralClip(float2 uv)
        {
        #if defined(_ALPHATEST_ON)
            clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, AstralUV(uv)).a * _BaseColor.a - _Cutoff);
        #endif
        }
        ENDHLSL

        Pass
        {
            Name "AstralForward"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_instancing
            #include "Assets/_Project/Scripts/VFX/Astral/ShaderLibrary/AstralLighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
                float2 channel    : TEXCOORD2;
                float2 across     : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float4 tangentWS  : TEXCOORD2;
                float2 uv         : TEXCOORD3;
                float4 channel    : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                OUT.positionWS = TransformObjectToWorld(AstralVertexOffset(IN.positionOS.xyz, float4(1, 1, 1, 1), IN.uv));
                OUT.positionCS = TransformWorldToHClip(OUT.positionWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.tangentWS = float4(TransformObjectToWorldDir(IN.tangentOS.xyz, false), IN.tangentOS.w * GetOddNegativeScale());
                OUT.uv = IN.uv;
                OUT.channel = float4(IN.channel, IN.across);
                return OUT;
            }

            half4 frag(Varyings IN, bool front : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                AstralClip(IN.uv);
                float2 uv = AstralUV(IN.uv);
                half4 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv) * _BaseColor;
                half4 mra = SAMPLE_TEXTURE2D(_MRAMap, sampler_MRAMap, uv);
                half3 nTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uv), _BumpScale);
                float3 N = AstralNormalWS(nTS, IN.normalWS * (front ? 1.0 : -1.0), IN.tangentWS);
                half3 V = GetWorldSpaceNormalizeViewDir(IN.positionWS);

                half eclipse = saturate(_AstralState.x) * _EnvResponse;
                half gate = lerp(1.0, AstralGlowGate(), _EnvResponse);
                half warmMetal = saturate((albedo.r - albedo.b) * 5.0) * mra.r * _Metallic;
                half3 map = SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, uv).rgb;
                half3 emission = map * _EmissionColor.rgb * _EmissionStrength;

                // Kademe isimasi (kakma, catlak, kiyi tasi): enerji rengi; icinde agir akan bir nabiz gezer.
                half mask = lerp(AstralLuma(map), mra.b, _TierMaskB);
                float3 stage = AstralToStage(IN.positionWS);
                // Altin kakma: dolgu degil, oyuktan sizan ince iz ve uzerinde akan kisa isik paketi.
                half etched = smoothstep(0.55, 0.90, mra.b);
                float travel = length(stage.xz) * 0.85 + atan2(stage.z, stage.x) * 2.0 - _AstralTempo.w * 1.7;
                half packet = pow(0.5 + 0.5 * sin(travel), 16.0);
                half runner = etched * 0.45 + packet * (0.10 + 0.90 * etched) * saturate(_AstralTempo.x * 0.6);
                mask = lerp(mask, runner, saturate(warmMetal));
                half flow = 0.72 + 0.28 * sin(dot(stage.xz, float2(0.9, 1.3)) - _AstralTempo.w * 2.1);
                half tier = AstralTierWeight(_TierEmission);
                tier = tier / (1.0 + 0.45 * tier); // T3'te duz beyaza patlamasin, ton kalsin
                half wave = AstralWaveRing(IN.positionWS, 0.9) * saturate(dot(_TierEmission, 1.0));
                // Kanal malzemesinde kademe isigi yalniz kanaldan gelir (iki kaynak toplanmaz). Kapi kapaliyken eski isima surer.
                half useChannel = step(0.5, _TempoChannel) * step(0.001, _AstralChannel.y);
                emission += mask * (AstralEnergy() * (tier * flow * (1.0 - useChannel)) + _AstralWaveColor.rgb * wave);
                if (useChannel > 0.5)
                {
                    // Mod 2: ag verinin gecerli oldugunu ACIKCA isaretler (UV3.y = 1). Isaretsiz yuzde (StepRing: UV2/UV3 yok)
                    // kanal kapalidir, yalniz altin gorunur; mesafe 0'dan tahmin edilmez. Mod 1: enine veri yok, soluk govde.
                    half mode2 = step(1.5, _TempoChannel);
                    half valid = lerp(1.0, step(0.5, IN.channel.w), mode2);
                    half vein = lerp(0.22, exp(-pow(IN.channel.z / 0.30, 2.0)), mode2);
                    if (valid > 0.5) emission += AstralChannelLight(IN.channel.x, IN.channel.y, vein, IN.positionWS);
                }

                // Damar yandiginda altin orada koyulur: mor isik altinin ustunde pembe-beje donmez, altin kenarda okunur.
                half veinLit = 0.0;
                if (_TempoChannel > 1.5 && _AstralChannel.y > 0.001 && IN.channel.w > 0.5)
                    veinLit = exp(-pow(IN.channel.z / 0.34, 2.0)) * (1.0 - smoothstep(_AstralChannel.x - 0.012, _AstralChannel.x, IN.channel.x))
                            * step(0.001, _AstralChannel.x) * AstralWarningShade(IN.positionWS);

                SurfaceData s = (SurfaceData)0;
                s.albedo = lerp(albedo.rgb, AstralLuma(albedo.rgb).xxx * 0.7, eclipse);
                s.albedo *= 1.0 - 0.85 * veinLit;
                s.metallic = mra.r * _Metallic * (1.0 - 0.85 * veinLit);
                half person = 1.0 - _EnvResponse;
                half smooth = mra.a * _Smoothness;
                smooth = lerp(smooth, min(smooth, lerp(0.46, 0.70, mra.r * _Metallic)), person); // plastik parlama yok
                s.smoothness = AstralSpecularAA(smooth, N);
                s.occlusion = lerp(1.0, mra.g, _OcclusionStrength);
                s.emission = emission * gate + AstralRim(N, V, _RimColor.rgb, _RimPower) * s.occlusion * (1.0 - 0.6 * eclipse);
                s.alpha = 1.0;

                AstralStyle style = AstralDefaultStyle();
                style.band = _Band;
                style.wrap = _Wrap;
                style.transmission = _Transmission.rgb;
                // Sicak metal (altin, pirinc) mor isikta pembelesmesin: yalniz taban rengi sicaksa.
                half warm = saturate((s.albedo.r - s.albedo.b) * 5.0);
                style.neutralSpec = s.metallic * warm * 0.72;
                style.neutralDiffuse = style.neutralSpec;
                half3 color = AstralLit(AstralInputData(IN.positionCS, IN.positionWS, N), s, style);
                // Zemine gomulu altin, kulenin onunde beyaz serit olusturmasin: yalniz ISIKLI pay yumusak doyar ve tepesi mora
                // kayar. Kanalin kendi isigi (emission) bu hesabin disindadir.
                if (_TempoChannel > 0.5)
                {
                    half3 lit = max(0.0, color - s.emission);
                    half over = max(0.0, max(lit.r, max(lit.g, lit.b)) - 0.32);
                    lit /= 1.0 + 2.2 * over;
                    lit = lerp(lit, AstralLuma(lit) * half3(0.92, 0.80, 1.60), saturate(over * 1.2) * 0.65);
                    color = lit + s.emission;
                }
                // Kemik beyazini yalniz kahraman tasir: dusmanin acik kumasi (Muhafiz pelerini) lavanta griye iner.
                // Dokular degismez. Karakter isigi yumusak doyar: Parry isigi govdeyi beyaza boyamaz.
                half foe = person * (1.0 - ((GetMeshRenderingLayer() & (1u << 21)) != 0 ? 1.0 : 0.0));
                half gilded = saturate((s.albedo.r - s.albedo.b) * 5.0 - 0.6); // altin ve pirinc kalir; hafif sicak kemik kumas kalmaz
                half pale = smoothstep(0.18, 0.44, AstralLuma(s.albedo)) * (1.0 - gilded) * foe;
                color *= lerp(half3(1.0, 1.0, 1.0), half3(0.28, 0.26, 0.35), pale);
                half bright = AstralLuma(color);
                color *= lerp(1.0, 1.0 / (1.0 + 1.2 * max(0.0, bright - 0.35)), person);
                // Karakter okunurlugu. Kahraman (HeroKeyLayer biti) soguk anahtar isik ve guclu arka kenar alir;
                // dusman yalniz zayif dolgu ve zayif arka kenar. Cevrede ikisi de yoktur (person = 0).
                half hero = person * _AstralHero.w * ((GetMeshRenderingLayer() & (1u << 21)) != 0 ? 1.0 : 0.0);
                hero *= 1.0 - 0.7 * saturate(_AstralTempo.z); // olay darbesinde (kademe, Parry) govde koyu kalir: olculdu
                float3 nStage = AstralToStage(N);
                half ndv = saturate(dot(N, V));
                color += s.albedo * (person * (1.0 - s.metallic * 0.7) * 0.22 * ndv * s.occlusion);
                half key = saturate(dot(nStage, normalize(float3(-0.45, 0.75, -0.50))) * 0.6 + 0.4);
                color += s.albedo * half3(0.76, 0.88, 1.0) * (hero * key * 0.08 * (1.0 - 0.4 * s.metallic) * s.occlusion);
                half backEdge = pow(1.0 - ndv, lerp(3.2, 6.0, hero)) * saturate(nStage.z * 0.6 + nStage.y * 0.5 + lerp(0.25, 0.45, hero));
                half calmed = 1.0 - 0.7 * saturate(_AstralState.x);
                color += lerp(half3(0.50, 0.42, 0.78) * 0.36, half3(0.62, 0.84, 1.0) * 2.6, saturate(hero)) * (person * backEdge * s.occlusion * calmed);
                // Yirtigin mor isigi sicak metali pembeye boyamaz (yalniz altin ve pirinc kisilir).
                color += AstralRiftLight(s.albedo, N, IN.positionWS, _EnvResponse) * (s.occlusion * (1.0 - 0.85 * saturate(warmMetal)));
                color += AstralDepthFill(s.albedo, N, IN.positionWS) * (_EnvResponse * s.occlusion);
                return half4(AstralApplyFog(AstralTierColor(color, _EnvResponse * (1.0 - warm)), IN.positionWS), 1.0);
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
            #pragma shader_feature_local_fragment _ALPHATEST_ON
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
            #pragma shader_feature_local_fragment _ALPHATEST_ON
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
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma multi_compile_instancing
            #include "Assets/_Project/Scripts/VFX/Astral/ShaderLibrary/AstralPasses.hlsl"
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
