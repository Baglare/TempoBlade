// TempoBlade/AstralVoid: Bosluk. Isiksiz yuzeyin icinde ekran uzayinda yildiz alani.
// Iki kullanim: (1) gerceklik yirtigi ve "void" aileli parcalar icin malzeme, (2) T4 Sessiz Tutulma'da kahramanin
// silueti (AstralScreenFeature kahraman renderer'larini bu shader'la bir kez daha cizer; malzeme degismez).
// _Coverage = 0 gorunmez, 1 tam bosluk. T4 gecisi varliga YAZMAZ: yalniz kendi cizimi boyunca _AstralVoidFade globalini
// (0 etkisiz, 1 gorunmez) kurar ve sifirlar; oteki bosluk malzemeleri etkilenmez. Siluet kenarinda cok ince, isimayan soluk bir cizgi vardir.
Shader "TempoBlade/AstralVoid"
{
    Properties
    {
        _VoidColor ("Bosluk Rengi", Color) = (0.005, 0.004, 0.010, 1)
        _Coverage ("Kaplama", Range(0, 1)) = 1
        _StarScale ("Yildiz Sikligi", Float) = 12
        _StarBrightness ("Yildiz Parlakligi", Range(0, 4)) = 1.2
        [HDR] _EdgeColor ("Kenar Rengi", Color) = (0.26, 0.21, 0.12, 1)
        _EdgePower ("Kenar Ussu", Range(0.5, 12)) = 4
        _VertexEdge ("Kose rengi R kenar isimasi", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry+450" }
        Pass
        {
            Name "AstralVoid"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Offset -1, -1
            Cull Back

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/_Project/Scripts/VFX/Astral/ShaderLibrary/AstralCore.hlsl"
            #include "Assets/_Project/Scripts/VFX/Astral/ShaderLibrary/AstralStars.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _VoidColor;
                float4 _EdgeColor;
                float _Coverage;
                float _StarScale;
                float _StarBrightness;
                float _EdgePower;
                float _VertexEdge;
            CBUFFER_END
            float _AstralVoidFade; // global (malzeme ozelligi degil)

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 color      : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float4 color      : TEXCOORD2;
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
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                // Yildizlar ekrana sabittir: hareket eden govde, arkasindaki gokyuzune acilan bir delik gibi okunur.
                float2 screen = GetNormalizedScreenSpaceUV(IN.positionCS);
                screen.x *= _ScreenParams.x / max(1.0, _ScreenParams.y);
                half3 stars = AstralStarfield(screen * _StarScale, 1.0) * _StarBrightness;

                float3 N = NormalizeNormalPerPixel(IN.normalWS);
                half3 V = GetWorldSpaceNormalizeViewDir(IN.positionWS);
                half edge = pow(1.0 - saturate(dot(N, V)), _EdgePower);
                half3 c = _VoidColor.rgb + stars + _EdgeColor.rgb * edge;
                c += (AstralEnergy() * 3.0 + _AstralEnergyB.rgb * 0.6) * (IN.color.r * _VertexEdge * AstralGlowGate());
                return half4(c, saturate(_Coverage) * (1.0 - saturate(_AstralVoidFade)));
            }
            ENDHLSL
        }
    }
}
