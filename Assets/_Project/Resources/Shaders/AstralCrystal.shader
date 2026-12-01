// TempoBlade/AstralCrystal: opak kristal (manifest: crystal). Opaque Texture istemez.
// Ic derinlik: kirilan gorus isini nesnenin icinde uc katman gezer, her katman keskin ic yuzeyler (hucre kenari) gosterir.
// UV0.v dip (0) -> uc (1), UV0.u yuzler boyunca (sozlesme bolum 3). Isima dipte parlaktir. UV'siz ag icin _UseUV = 0
// yapilirsa yukseklik zeminden olculur (_Height).
Shader "TempoBlade/AstralCrystal"
{
    Properties
    {
        [MainTexture] _BaseMap ("Taban Dokusu", 2D) = "white" {}
        [MainColor] _BaseColor ("Kabuk Rengi", Color) = (0.16, 0.08, 0.34, 1)
        [Normal] _BumpMap ("Normal (OpenGL +Y)", 2D) = "bump" {}
        _BumpScale ("Normal Gucu", Range(0, 3)) = 1
        _MRAMap ("MRA", 2D) = "white" {}
        _Metallic ("Metalik Carpani", Range(0, 1)) = 0
        _Smoothness ("Puruzsuzluk Carpani", Range(0, 1)) = 0.92
        _EmissionMap ("Isima Dokusu", 2D) = "white" {}
        [HDR] _EmissionColor ("Oz Rengi (MPB)", Color) = (0.55, 0.36, 0.96, 1)
        _EmissionStrength ("Oz Siddeti", Float) = 2
        _TierEmission ("Kademe Isimasi (T0-T3, toplamsal)", Vector) = (0, 0, 0, 0)
        _TempoResponse ("Tempo ile Parlama", Range(0, 2)) = 0.5
        _Flat ("Duz Isima (dokusuz isik agi)", Range(0, 1)) = 0
        _UseUV ("Yukseklik UV'den", Range(0, 1)) = 1
        _Height ("Yukseklik (UV yoksa, m)", Float) = 1.5
        _BaseGlow ("Dip Parlakligi", Range(0, 6)) = 2.4
        _TipGlow ("Uc Parlakligi", Range(0, 2)) = 0.25
        _InnerScale ("Ic Yuzey Sikligi (1/m)", Float) = 5
        _InnerDepth ("Ic Derinlik (m)", Range(0, 0.6)) = 0.12
        [HDR] _RimColor ("Kenar Isigi", Color) = (0.9, 0.75, 1.6, 1)
        _RimPower ("Kenar Ussu", Range(0.5, 12)) = 2.6
        _Tiling ("UV Dosemesi", Float) = 1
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
            float _Metallic;
            float _Smoothness;
            float _EmissionStrength;
            float _UseUV;
            float _Height;
            float _BaseGlow;
            float _TipGlow;
            float _InnerScale;
            float _InnerDepth;
            float _RimPower;
            float _Tiling;
            float _TempoResponse;
            float _Flat;
        CBUFFER_END
        TEXTURE2D(_BaseMap);     SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap);     SAMPLER(sampler_BumpMap);
        TEXTURE2D(_MRAMap);      SAMPLER(sampler_MRAMap);
        TEXTURE2D(_EmissionMap); SAMPLER(sampler_EmissionMap);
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
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float4 tangentWS  : TEXCOORD2;
                float2 uv         : TEXCOORD3;
                float3 local      : TEXCOORD4; // sahne ekseninde, koke gore metre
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
                OUT.uv = IN.uv;
                float3 pivot = TransformObjectToWorld(float3(0.0, 0.0, 0.0));
                OUT.local = AstralToStage(OUT.positionWS - pivot);
                return OUT;
            }

            // Uzamis hucre kenari: x komsu hucrelere uzaklik farki (0 = ic yuzey), y hucre parlakligi.
            float2 Facets(float2 p)
            {
                float2 cell = floor(p);
                float2 f = frac(p);
                float d1 = 8.0;
                float d2 = 8.0;
                float id = 0.0;
                for (int j = -1; j <= 1; j++)
                {
                    for (int i = -1; i <= 1; i++)
                    {
                        float2 g = float2(i, j);
                        float2 o = AstralHash2(cell + g);
                        float2 r = g + o - f;
                        float dist = abs(r.x) * 0.8 + abs(r.y) * 0.6;
                        if (dist < d1) { d2 = d1; d1 = dist; id = o.x; }
                        else if (dist < d2) { d2 = dist; }
                    }
                }
                return float2(d2 - d1, id);
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                float2 uv = (IN.uv * _BaseMap_ST.xy + _BaseMap_ST.zw) * _Tiling;
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv);
                half4 mra = SAMPLE_TEXTURE2D(_MRAMap, sampler_MRAMap, uv);
                half3 nTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uv), _BumpScale);
                float3 N = AstralNormalWS(nTS, IN.normalWS, IN.tangentWS);
                half3 V = GetWorldSpaceNormalizeViewDir(IN.positionWS);

                float h = lerp(saturate(IN.local.y / max(0.05, _Height)), saturate(IN.uv.y), _UseUV);

                // Ic yuzeyler: kirilan isin boyunca uc derinlikte ornek. Dikeyde uzatilir (kristal damari).
                float3 refr = AstralToStage(refract(-V, N, 0.66));
                half inner = 0.0;
                half amp = 1.0;
                for (int k = 1; k <= 3; k++)
                {
                    float3 q = IN.local + refr * (_InnerDepth * k);
                    float2 p = float2(q.x * 0.8 + q.z * 0.6, q.y * 0.38 + q.z * 0.25) * _InnerScale + k * 7.31;
                    float2 facet = Facets(p);
                    inner += (smoothstep(0.10, 0.0, facet.x) * 0.9 + facet.y * facet.y * 0.55) * amp;
                    amp *= 0.62;
                }
                inner *= 0.55;

                half breathe = 0.9 + 0.1 * sin(_AstralTempo.w * 1.1 + IN.local.x * 0.7);
                half gradient = lerp(_BaseGlow, _TipGlow, smoothstep(0.0, 0.85, h));
                half core = exp(-h * 5.5) * _BaseGlow;
                half tier = AstralTierWeight(_TierEmission);
                tier = tier / (1.0 + 0.22 * tier);
                half wave = AstralWaveRing(IN.positionWS, 1.2);

                half3 map = SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, uv).rgb;
                half3 energy = _EmissionColor.rgb * _EmissionStrength;
                half3 glow = map * energy * (inner * gradient * 0.7 + 0.10 * gradient);
                // Dip cekirdegi: kendi tonunda parlar, yalniz en dipte beyaza yaklasir (beyaza patlamaz).
                half3 hue = map * _EmissionColor.rgb / max(0.02, max(max(map.r * _EmissionColor.r, map.g * _EmissionColor.g), map.b * _EmissionColor.b));
                half3 coreColor = lerp(hue, half3(0.92, 0.86, 1.0), saturate(core * 0.16));
                glow += coreColor * (core * 0.22 * _EmissionStrength * 0.5);
                glow = lerp(glow, map * energy * 0.38, _Flat);
                glow *= breathe * (1.0 + _TempoResponse * saturate(_AstralTempo.y));
                // Toplamsal: emissionStrength 0 olan catlak agi yalniz kademe geldiginde isir.
                glow += map * _EmissionColor.rgb * tier * (0.8 + 0.2 * sin(_AstralTempo.w * 3.1 + IN.positionWS.x * 1.7));
                glow += _AstralWaveColor.rgb * wave * (0.4 + inner);

                half gate = AstralGlowGate();
                half eclipse = saturate(_AstralState.x);
                half3 albedo = tex.rgb * _BaseColor.rgb * (0.5 + 0.7 * inner);

                SurfaceData s = (SurfaceData)0;
                s.albedo = lerp(albedo, AstralLuma(albedo).xxx * 0.5, eclipse);
                s.metallic = mra.r * _Metallic;
                s.smoothness = AstralSpecularAA(mra.a * _Smoothness, N);
                s.occlusion = mra.g;
                half3 rim = AstralRim(N, V, _RimColor.rgb, _RimPower);
                s.emission = (glow + rim) * gate;
                s.alpha = 1.0;
                half3 color = AstralLit(AstralInputData(IN.positionCS, IN.positionWS, N), s, AstralDefaultStyle());
                return half4(AstralApplyFog(color, IN.positionWS), 1.0);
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
