Shader "TempoBlade/StageGround"
{
    // Derinlik kamerasi: 2D oyun katmaninin (uyarilar, yaylar, golgeler, mermi izleri) dokusunu egik zemin duzlemine serer.
    // Doku, seffaf temizlenmis bir RenderTexture'dir ve rengi alfa ile carpilmis (premultiplied) sayilir.
    Properties
    {
        _MainTex ("2D Layer", 2D) = "black" {}
        _Tint ("Tint", Color) = (1, 1, 1, 1)
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent-20"
            "RenderType" = "Transparent"
        }

        Pass
        {
            Name "TempoStageGroundForward"
            Tags { "LightMode" = "UniversalForward" }

            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off
            // Zemin karolariyla ayni duzlemde: titremesin diye kameraya dogru cok az one cekilir.
            Offset -1, -1

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _Tint;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half4 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uv);
                return c * _Tint;
            }
            ENDHLSL
        }
    }
}
