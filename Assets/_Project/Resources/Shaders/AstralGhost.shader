// TempoBlade/AstralGhost: Dash'in donmus kopyasi (AstralDashGhosts pozu bir kez pisirir). Once derinlik yazilir,
// boylece kopyanin ic yuzeyleri ust uste binmez; renk yalniz on yuzde, kenarda guclu. Parametreler MPB'den.
Shader "TempoBlade/AstralGhost"
{
    Properties
    {
        [HDR] _Color ("Renk", Color) = (0.10, 0.75, 0.90, 1)
        _Fade ("Gorunurluk", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+10" "IgnoreProjector" = "True" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Assets/_Project/Scripts/VFX/Astral/ShaderLibrary/AstralCore.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _Color;
            float _Fade;
        CBUFFER_END
        struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            float3 normalWS   : TEXCOORD1;
        };
        Varyings vert(Attributes IN)
        {
            Varyings OUT;
            OUT.positionWS = TransformObjectToWorld(IN.positionOS.xyz);
            OUT.positionCS = TransformWorldToHClip(OUT.positionWS);
            OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
            return OUT;
        }
        ENDHLSL

        Pass
        {
            Name "GhostDepth"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            ZWrite On
            ColorMask 0
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            half4 frag(Varyings IN) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "AstralForward"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            half4 frag(Varyings IN) : SV_Target
            {
                float3 N = NormalizeNormalPerPixel(IN.normalWS);
                half3 V = GetWorldSpaceNormalizeViewDir(IN.positionWS);
                half rim = pow(1.0 - saturate(dot(N, V)), 1.8);
                half row = step(0.30, frac(IN.positionCS.y * 0.25));
                half dropout = step(1.0 - _Fade, AstralHash(float2(floor(AstralHeight(IN.positionWS) * 14.0), floor(_Fade * 8.0))) + 0.25);
                half k = (0.16 + rim * 1.1) * _Fade * dropout * lerp(0.78, 1.0, row) * AstralGlowGate();
                return half4(_Color.rgb * k, saturate(k * 0.55));
            }
            ENDHLSL
        }
    }
}
