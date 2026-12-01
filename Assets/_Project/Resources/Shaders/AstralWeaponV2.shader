// TempoBlade/AstralWeaponV2 — "Kabuk ve Oz" silah shader'i (Asset Studio, Docs/AssetStudio/SOZLESMELER.md bolum 2).
// V2 (yalniz Astral Fracture dilimi): V1 TempoBlade/AstralWeapon oyunun geri kalanindadir ve DEGISMEZ
// (V2_SOZLESMESI.md bolum 4b). Kose sozlesmesi ve _Fracture/_GlitchAmount ozellik adlari V1 ile aynidir.
//
// Silahin gercek govdesi isiktan bir ozdur; obsidyen kabuk onu sarar ve fay hatlarindan ayrilir.
// Ayrilma miktari tek parametredir: _Fracture (0-1). Kopma yonu agin kose verisindedir:
//   UV1 (TEXCOORD1) = (kenar, yuz) ve UV2 (TEXCOORD2).x = boy  -> _Fracture = 1 iken parcanin gidecegi oteleme (metre,
//   silah cercevesi bilesenleri). _AxisEdge/_AxisFlat/_AxisAlong bu cerceve eksenlerinin AGIN NESNE UZAYINDAKI
//   karsiligidir (koprü AssetStudioBridge malzemeye yazar). UV2.y = faz (parca basina salinim fazi, 0-1).
//   Kose rengi: R = isima maskesi, G = boy boyunca 0-1 (glitch bantlari), B = parca kimligi.
// Oteleme butun pass'larda aynidir (golge, derinlik ve normal de kopan parcayi izler).
//
// Isima = R * (_CoreColor * _CoreGlow + _EmissionColor * _TempoTint). _EmissionColor'i TempoEmissionDriver
// MaterialPropertyBlock ile kademe rengine boyar (kahramanin parlayan yuvalariyla ayni sozlesme).
// _GlitchAmount > 0 iken (yalniz olay aninda; WeaponFractureDriver surer): bicak boyu bantlari yanal kayar ve
// isimada mor/camgobegi kromatik ayrisma olur. Bos durumda maliyeti tek bir dal kontroludur.
//
// Dokular (tb.weapon/2, istege bagli): _ASTRAL_MAPS anahtari acikken UV0'da BaseColor, Normal (OpenGL +Y) ve MRA
// (R metalik, G AO, B kirilma, A puruzsuzluk) okunur. Anahtar kapaliyken cikti eskisiyle aynidir.
//
// SRP Batcher: butun malzeme ozellikleri tek UnityPerMaterial CBUFFER'inda (HLSLINCLUDE, her pass ayni duzen).
// _TempoNeon* globalleri CBUFFER disindadir; yoksa sifir okunur (zorunlu degil).
Shader "TempoBlade/AstralWeaponV2"
{
    Properties
    {
        [Header(Yuzey)]
        _BaseColor ("Taban Rengi", Color) = (0.05, 0.03, 0.07, 1.0)
        _Metallic ("Metalik", Range(0.0, 1.0)) = 0.2
        _Smoothness ("Puruzsuzluk", Range(0.0, 1.0)) = 0.85

        [Toggle(_ASTRAL_MAPS)] _UseMaps ("Dokulari Kullan", Float) = 0
        _BaseMap ("Taban Dokusu", 2D) = "white" {}
        [Normal] _BumpMap ("Normal (OpenGL +Y)", 2D) = "bump" {}
        _BumpScale ("Normal Gucu", Range(0.0, 3.0)) = 1.0
        _MRAMap ("MRA (R metal, G AO, B kirilma, A puruzsuz)", 2D) = "white" {}
        _EmissionMap ("Isima Dokusu", 2D) = "black" {}
        _EmissionStrength ("Doku Isimasi", Float) = 0.0
        _VeinGlow ("Damar Isimasi (MRA.B, kademeyle)", Float) = 0.0

        [Header(Oz)]
        [HDR] _CoreColor ("Oz Rengi", Color) = (0.545, 0.361, 0.965, 1.0)
        _CoreGlow ("Oz Isimasi", Float) = 2.2
        [HDR] _EmissionColor ("Tempo Rengi (MPB)", Color) = (0.0, 0.0, 0.0, 1.0)
        _TempoTint ("Tempo Rengi Payi", Range(0.0, 1.0)) = 0.35

        [Header(Kenar Isigi)]
        [HDR] _RimColor ("Kenar Rengi", Color) = (0.30, 0.20, 0.55, 1.0)
        _RimPower ("Kenar Ussu", Range(0.5, 12.0)) = 4.0

        [Header(Kirilma)]
        _Fracture ("Kirilma", Range(0.0, 1.0)) = 0.0
        _FractureBob ("Kirilma Salinimi", Range(0.0, 1.0)) = 0.12
        _FractureBobSpeed ("Salinim Hizi", Float) = 2.4
        _AxisEdge ("Eksen: Kenar (nesne uzayi)", Vector) = (1, 0, 0, 0)
        _AxisFlat ("Eksen: Yuz (nesne uzayi)", Vector) = (0, 1, 0, 0)
        _AxisAlong ("Eksen: Boy (nesne uzayi)", Vector) = (0, 0, 1, 0)

        [Header(Glitch)]
        _GlitchAmount ("Glitch", Range(0.0, 1.0)) = 0.0
        _GlitchBands ("Glitch Bantlari", Float) = 9.0
        _GlitchShift ("Glitch Kaymasi (m)", Float) = 0.035
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
            "UniversalMaterialType" = "Lit"
        }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor;
            float _Metallic;
            float _Smoothness;
            float4 _CoreColor;
            float _CoreGlow;
            float4 _EmissionColor;
            float _TempoTint;
            float4 _RimColor;
            float _RimPower;
            float _Fracture;
            float _FractureBob;
            float _FractureBobSpeed;
            float4 _AxisEdge;
            float4 _AxisFlat;
            float4 _AxisAlong;
            float _GlitchAmount;
            float _GlitchBands;
            float _GlitchShift;
            float _UseMaps;
            float _BumpScale;
            float _EmissionStrength;
            float _VeinGlow;
        CBUFFER_END

        // Dilim globali; dilim disinda sifirdir (tutulma yok, kademe 0).
        float4 _AstralTempo;
        float4 _AstralState;

        // TempoNeonDirector her kare yazar (I, kademe, patlama, glitch). Yoksa sifir: shader yine calisir.
        float4 _TempoNeonParams;

        float AstralHash21(float2 p)
        {
            float3 p3 = frac(float3(p.xyx) * 0.1031);
            p3 += dot(p3, p3.yzx + 33.33);
            return frac((p3.x + p3.y) * p3.z);
        }

        // Bicak boyu bandi (kose rengi G) ve zaman adimina gore -1..1 arasi kayma; glitch kapaliyken 0.
        float AstralGlitchSlide(float lengthT)
        {
            float bands = max(1.0, _GlitchBands);
            float band = floor(saturate(lengthT) * bands);
            float stepT = floor(_Time.y * 24.0);
            float pick = AstralHash21(float2(band, stepT));
            float active = step(1.0 - 0.65 * saturate(_GlitchAmount), pick);
            float dir = AstralHash21(float2(band + 17.3, stepT)) * 2.0 - 1.0;
            return active * dir;
        }

        // Kabuk parcasinin oteleme (nesne uzayi). Butun pass'lar ayni fonksiyonu cagirir.
        float3 AstralDisplace(float3 positionOS, float2 uv1, float2 uv2, float4 color)
        {
            float bob = 1.0 + _FractureBob * sin(_Time.y * _FractureBobSpeed + uv2.y * 6.2831853);
            float3 drift = uv1.x * _AxisEdge.xyz + uv1.y * _AxisFlat.xyz + uv2.x * _AxisAlong.xyz;
            positionOS += drift * (_Fracture * bob);

            if (_GlitchAmount > 0.0001)
                positionOS += _AxisEdge.xyz * (AstralGlitchSlide(color.g) * _GlitchShift * _GlitchAmount);
            return positionOS;
        }
        ENDHLSL

        Pass
        {
            Name "AstralForward"
            Tags { "LightMode" = "UniversalForward" }

            ZWrite On
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag

            #pragma shader_feature_local _ASTRAL_MAPS
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        #if defined(_ASTRAL_MAPS)
            TEXTURE2D(_BaseMap);     SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap);     SAMPLER(sampler_BumpMap);
            TEXTURE2D(_MRAMap);      SAMPLER(sampler_MRAMap);
            TEXTURE2D(_EmissionMap); SAMPLER(sampler_EmissionMap);
        #endif

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            #if defined(_ASTRAL_MAPS)
                float4 tangentOS  : TANGENT;
                float2 uv0        : TEXCOORD0;
            #endif
                float2 uv1        : TEXCOORD1;
                float2 uv2        : TEXCOORD2;
                float4 color      : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS  : SV_POSITION;
                float3 positionWS  : TEXCOORD0;
                float3 normalWS    : TEXCOORD1;
                float4 color       : TEXCOORD2;
                float  fogFactor   : TEXCOORD3;
            #ifdef _ADDITIONAL_LIGHTS_VERTEX
                half3  vertexLight : TEXCOORD4;
            #endif
            #if defined(_ASTRAL_MAPS)
                float4 tangentWS   : TEXCOORD5;
                float2 uv0         : TEXCOORD6;
            #endif
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);

                float3 posOS = AstralDisplace(IN.positionOS.xyz, IN.uv1, IN.uv2, IN.color);
                float3 posWS = TransformObjectToWorld(posOS);
                float3 normalWS = TransformObjectToWorldNormal(IN.normalOS);

                OUT.positionWS = posWS;
                OUT.normalWS = normalWS;
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.color = IN.color;
                OUT.fogFactor = ComputeFogFactor(OUT.positionCS.z);
            #ifdef _ADDITIONAL_LIGHTS_VERTEX
                OUT.vertexLight = VertexLighting(posWS, normalWS);
            #endif
            #if defined(_ASTRAL_MAPS)
                OUT.tangentWS = float4(TransformObjectToWorldDir(IN.tangentOS.xyz, false), IN.tangentOS.w * GetOddNegativeScale());
                OUT.uv0 = IN.uv0;
            #endif
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);

                float3 normalWS = NormalizeNormalPerPixel(IN.normalWS);
                half3 viewDirWS = GetWorldSpaceNormalizeViewDir(IN.positionWS);
                half4 baseTex = half4(1.0, 1.0, 1.0, 1.0);
                half4 mra = half4(1.0, 1.0, 0.0, 1.0);
                half3 mapGlow = half3(0.0, 0.0, 0.0);
            #if defined(_ASTRAL_MAPS)
                baseTex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv0);
                mra = SAMPLE_TEXTURE2D(_MRAMap, sampler_MRAMap, IN.uv0);
                half3 nTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, IN.uv0), _BumpScale);
                if (dot(IN.tangentWS.xyz, IN.tangentWS.xyz) > 0.01)
                {
                    float3 t = normalize(IN.tangentWS.xyz);
                    float3 b = cross(normalWS, t) * IN.tangentWS.w;
                    normalWS = normalize(nTS.x * t + nTS.y * b + nTS.z * normalWS);
                }
                // Damar T1'de akmaya baslar (Art Bible 3.2): kirilma maskesi boy boyunca akan bir nabizla isir.
                half flow = 0.6 + 0.4 * sin(IN.color.g * 14.0 - _AstralTempo.w * 5.0);
                mapGlow = SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, IN.uv0).rgb * _CoreColor.rgb * _EmissionStrength;
                mapGlow += _CoreColor.rgb * (mra.b * _VeinGlow * saturate(_AstralTempo.x) * flow);
            #endif

                InputData inputData = (InputData)0;
                inputData.positionWS = IN.positionWS;
                inputData.positionCS = IN.positionCS;
                inputData.normalWS = normalWS;
                inputData.viewDirectionWS = viewDirWS;
                inputData.shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                inputData.fogCoord = IN.fogFactor;
            #ifdef _ADDITIONAL_LIGHTS_VERTEX
                inputData.vertexLighting = IN.vertexLight;
            #endif
                inputData.bakedGI = SampleSHPixel(half3(0.0, 0.0, 0.0), normalWS);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(IN.positionCS);
                inputData.shadowMask = half4(1.0, 1.0, 1.0, 1.0);

                // Obsidyen kenar isigi: fresnel. Tempo yogunlugu varsa kenar biraz guclenir.
                half ndv = saturate(dot(normalWS, viewDirWS));
                half fresnel = pow(1.0 - ndv, max(0.5, _RimPower));
                half3 rim = _RimColor.rgb * fresnel * (1.0 + saturate(_TempoNeonParams.x));

                half mask = saturate(IN.color.r);
                half3 glow = mask * (_CoreColor.rgb * _CoreGlow + _EmissionColor.rgb * _TempoTint);

                // Kromatik ayrisma (yalniz glitch aninda): bant paritesine ve gorus-sagina gore oz isigi
                // mor ve camgobegi yarilara ayrilir; siluetin bir kenari mor, obur kenari camgobegi yanar.
                if (_GlitchAmount > 0.0001)
                {
                    half g = saturate(_GlitchAmount);
                    half3 violet = half3(0.545, 0.361, 0.965);
                    half3 cyan = half3(0.133, 0.827, 0.933);
                    float bands = max(1.0, _GlitchBands);
                    half parity = fmod(floor(saturate(IN.color.g) * bands + floor(_Time.y * 24.0)), 2.0);
                    half glowLum = max(max(glow.r, glow.g), glow.b);
                    half3 split = lerp(violet, cyan, parity) * glowLum * 1.6;
                    glow = lerp(glow, split, g);

                    float3 camRightWS = normalize(UNITY_MATRIX_V[0].xyz);
                    half side = dot(normalWS, camRightWS);
                    rim += (side > 0.0 ? cyan : violet) * fresnel * (2.5 * g);
                }

                // T4 tutulmasi: silahin isigi da kesilir (dilim disinda _AstralState sifirdir).
                half gate = 1.0 - 0.92 * saturate(_AstralState.x);
                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = _BaseColor.rgb * baseTex.rgb;
                surfaceData.metallic = _Metallic * mra.r;
                surfaceData.specular = half3(0.0, 0.0, 0.0);
                surfaceData.smoothness = _Smoothness * mra.a;
                surfaceData.normalTS = half3(0.0, 0.0, 1.0);
                surfaceData.emission = (glow + mapGlow + rim) * gate;
                surfaceData.occlusion = mra.g;
                surfaceData.alpha = 1.0;

                half4 color = UniversalFragmentPBR(inputData, surfaceData);
                color.rgb = MixFog(color.rgb, inputData.fogCoord);
                color.a = 1.0;
                return color;
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }

            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex shadowVert
            #pragma fragment shadowFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv1        : TEXCOORD1;
                float2 uv2        : TEXCOORD2;
                float4 color      : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings shadowVert(Attributes IN)
            {
                Varyings OUT = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);

                float3 posWS = TransformObjectToWorld(AstralDisplace(IN.positionOS.xyz, IN.uv1, IN.uv2, IN.color));
                float3 normalWS = TransformObjectToWorldNormal(IN.normalOS);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDirectionWS = normalize(_LightPosition - posWS);
            #else
                float3 lightDirectionWS = _LightDirection;
            #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(posWS, normalWS, lightDirectionWS));
                OUT.positionCS = ApplyShadowClamping(positionCS);
                return OUT;
            }

            half4 shadowFrag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex depthVert
            #pragma fragment depthFrag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv1        : TEXCOORD1;
                float2 uv2        : TEXCOORD2;
                float4 color      : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings depthVert(Attributes IN)
            {
                Varyings OUT = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.positionCS = TransformObjectToHClip(AstralDisplace(IN.positionOS.xyz, IN.uv1, IN.uv2, IN.color));
                return OUT;
            }

            half depthFrag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);
                return IN.positionCS.z;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex depthNormalsVert
            #pragma fragment depthNormalsFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv1        : TEXCOORD1;
                float2 uv2        : TEXCOORD2;
                float4 color      : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS   : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings depthNormalsVert(Attributes IN)
            {
                Varyings OUT = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.positionCS = TransformObjectToHClip(AstralDisplace(IN.positionOS.xyz, IN.uv1, IN.uv2, IN.color));
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                return OUT;
            }

            void depthNormalsFrag(Varyings IN
                , out half4 outNormalWS : SV_Target0
            #ifdef _WRITE_RENDERING_LAYERS
                , out uint outRenderingLayers : SV_Target1
            #endif
            )
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);
            #if defined(_GBUFFER_NORMALS_OCT)
                float3 normalWS = normalize(IN.normalWS);
                float2 octNormalWS = PackNormalOctQuadEncode(normalWS);
                float2 remappedOctNormalWS = saturate(octNormalWS * 0.5 + 0.5);
                half3 packedNormalWS = PackFloat2To888(remappedOctNormalWS);
                outNormalWS = half4(packedNormalWS, 0.0);
            #else
                float3 normalWS = NormalizeNormalPerPixel(IN.normalWS);
                outNormalWS = half4(normalWS, 0.0);
            #endif
            #ifdef _WRITE_RENDERING_LAYERS
                outRenderingLayers = EncodeMeshRenderingLayer();
            #endif
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
