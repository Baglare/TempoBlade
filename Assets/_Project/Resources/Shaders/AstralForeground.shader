// TempoBlade/AstralForeground (manifest: foreground): kadraj kosesindeki koyu on plan silueti. Isik dongusu, golge ve sis
// yoktur; ustten zayif soguk isik ve dar mor kenar cizilir. Solma titrek kesmedir (saydam siralama gerekmez).
Shader "TempoBlade/AstralForeground"
{
    Properties
    {
        [MainTexture] _BaseMap ("Taban Dokusu (A kesme)", 2D) = "white" {}
        [MainColor] _BaseColor ("Taban Rengi", Color) = (1, 1, 1, 1)
        _EmissionMap ("Isima Dokusu", 2D) = "black" {}
        [HDR] _EmissionColor ("Isima Rengi", Color) = (1, 1, 1, 1)
        _EmissionStrength ("Isima Siddeti", Float) = 0
        _Darken ("Koyultma", Range(0, 1)) = 0.34
        [HDR] _RimColor ("Kenar", Color) = (0.20, 0.13, 0.42, 1)
        _RimPower ("Kenar Ussu", Range(0.5, 12)) = 4
        _Cutoff ("Alfa Esigi", Range(0, 1)) = 0.35
        _AlphaClip ("Alfa Kesme", Range(0, 1)) = 0
        _Fade ("Gorunurluk (MPB)", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "TransparentCutout" "Queue" = "AlphaTest+40" }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            float4 _BaseColor;
            float4 _EmissionColor;
            float4 _RimColor;
            float _EmissionStrength;
            float _Darken;
            float _RimPower;
            float _Cutoff;
            float _AlphaClip;
            float _Fade;
        CBUFFER_END
        TEXTURE2D(_BaseMap);     SAMPLER(sampler_BaseMap);
        TEXTURE2D(_EmissionMap); SAMPLER(sampler_EmissionMap);

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS   : NORMAL;
            float2 uv         : TEXCOORD0;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 normalWS   : TEXCOORD0;
            float2 uv         : TEXCOORD1;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        Varyings vert(Attributes IN)
        {
            Varyings OUT = (Varyings)0;
            UNITY_SETUP_INSTANCE_ID(IN);
            UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
            OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
            OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
            OUT.uv = IN.uv * _BaseMap_ST.xy + _BaseMap_ST.zw;
            return OUT;
        }

        half4 FadeClip(Varyings IN)
        {
            half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv) * _BaseColor;
            if (_AlphaClip > 0.5) clip(tex.a - _Cutoff);
            // Interleaved gradient noise: ekranda sabit, kumesiz.
            float dither = frac(52.9829189 * frac(dot(IN.positionCS.xy, float2(0.06711056, 0.00583715))));
            clip(_Fade - dither * 0.999 - 0.0005);
            return tex;
        }
        ENDHLSL

        Pass
        {
            Name "AstralForeground"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Assets/_Project/Scripts/VFX/Astral/ShaderLibrary/AstralCore.hlsl"

            half4 frag(Varyings IN, bool front : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                half4 tex = FadeClip(IN);
                float3 N = normalize(IN.normalWS) * (front ? 1.0 : -1.0);
                float3 V = -GetViewForwardDir();
                half top = saturate(dot(N, AstralUp()) * 0.5 + 0.5);
                half3 color = tex.rgb * (_Darken * lerp(0.55, 1.0, top));
                color += _RimColor.rgb * (0.30 * pow(1.0 - saturate(dot(N, V)), _RimPower) * top);
                half3 glow = SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, IN.uv).rgb;
                color += glow * _EmissionColor.rgb * (_EmissionStrength * AstralGlowGate());
                color = lerp(color, AstralLuma(color).xxx * 0.6, saturate(_AstralState.x));
                return half4(color, 1.0);
            }
            ENDHLSL
        }

        // Derinlik gecisleri ayni titrek kesmeyi kullanir: solan parca SSAO ve derinlik dokusunda iz birakmaz.
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            half frag(Varyings IN) : SV_Target
            {
                FadeClip(IN);
                return IN.positionCS.z;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            half4 frag(Varyings IN, bool front : SV_IsFrontFace) : SV_Target
            {
                FadeClip(IN);
                return half4(normalize(IN.normalWS) * (front ? 1.0 : -1.0), 0.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
