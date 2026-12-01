// TempoBlade/AstralFoliage: yaprak (manifest: foliage). Alfa BaseColor.a, cift yuz, normaller tac merkezinden disa.
// Arka yuzde normal CEVRILMEZ: kit normalleri tac hacmini tasir, cevirmek hacmi bozar. T2'den sonra ruzgar akintiya doner.
Shader "TempoBlade/AstralFoliage"
{
    Properties
    {
        [MainTexture] _BaseMap ("Taban (A alfa)", 2D) = "white" {}
        [MainColor] _BaseColor ("Renk", Color) = (1, 1, 1, 1)
        _MRAMap ("MRA", 2D) = "white" {}
        _Smoothness ("Puruzsuzluk Carpani", Range(0, 1)) = 0.25
        _Cutoff ("Alfa Esigi", Range(0, 1)) = 0.4
        _Transmission ("Gecirgenlik Rengi", Color) = (0.30, 0.03, 0.10, 1)
        _WindStrength ("Ruzgar (m)", Range(0, 0.3)) = 0.035
        _WindSpeed ("Ruzgar Hizi", Float) = 1.4
        [HDR] _RimColor ("Kenar Isigi", Color) = (0.06, 0.02, 0.05, 1)
        _RimPower ("Kenar Ussu", Range(0.5, 12)) = 3
        _Tiling ("UV Dosemesi", Float) = 1
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Assets/_Project/Scripts/VFX/Astral/ShaderLibrary/AstralCore.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            float4 _BaseColor;
            float4 _Transmission;
            float4 _RimColor;
            float _Smoothness;
            float _Cutoff;
            float _WindStrength;
            float _WindSpeed;
            float _RimPower;
            float _Tiling;
        CBUFFER_END
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_MRAMap);  SAMPLER(sampler_MRAMap);

        float2 AstralUV(float2 uv) { return (uv * _BaseMap_ST.xy + _BaseMap_ST.zw) * _Tiling; }

        float3 AstralVertexOffset(float3 positionOS, float4 color, float2 uv)
        {
            float3 ws = TransformObjectToWorld(positionOS);
            float t = _Time.y * _WindSpeed;
            float phase = dot(ws, float3(0.7, 0.4, 1.1));
            float drift = saturate(_AstralTempo.x - 1.2);
            float amount = _WindStrength * (1.0 + 1.6 * drift) * (1.0 - 0.8 * saturate(_AstralState.x));
            float3 sway = float3(sin(t + phase), 0.35 * sin(t * 1.7 + phase * 1.3), 0.6 * cos(t * 0.8 + phase));
            sway.x += drift * 0.8;
            return positionOS + TransformWorldToObjectDir(sway, false) * amount;
        }

        void AstralClip(float2 uv)
        {
            clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, AstralUV(uv)).a * _BaseColor.a - _Cutoff);
        }
        ENDHLSL

        Pass
        {
            Name "AstralForward"
            Tags { "LightMode" = "UniversalForward" }
            AlphaToMask On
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
                float4 color      : COLOR;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float2 uv         : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                OUT.positionWS = TransformObjectToWorld(AstralVertexOffset(IN.positionOS.xyz, IN.color, IN.uv));
                OUT.positionCS = TransformWorldToHClip(OUT.positionWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, AstralUV(IN.uv)) * _BaseColor;
                half width = max(fwidth(tex.a), 0.0001);
                half alpha = saturate((tex.a - _Cutoff) / width + 0.5);
                clip(alpha - 0.01);
                half4 mra = SAMPLE_TEXTURE2D(_MRAMap, sampler_MRAMap, AstralUV(IN.uv));
                float3 N = NormalizeNormalPerPixel(IN.normalWS);
                half3 V = GetWorldSpaceNormalizeViewDir(IN.positionWS);
                half eclipse = saturate(_AstralState.x);

                SurfaceData s = (SurfaceData)0;
                s.albedo = lerp(tex.rgb, AstralLuma(tex.rgb).xxx * 0.7, eclipse);
                s.smoothness = mra.a * _Smoothness;
                s.occlusion = mra.g;
                s.emission = AstralRim(N, V, _RimColor.rgb, _RimPower) * (1.0 - eclipse);
                s.alpha = 1.0;
                AstralStyle style = AstralDefaultStyle();
                style.wrap = 0.35;
                style.transmission = lerp(_Transmission.rgb, AstralLuma(_Transmission.rgb).xxx, eclipse);
                half3 color = AstralLit(AstralInputData(IN.positionCS, IN.positionWS, N), s, style);
                color += AstralRiftLight(s.albedo, N, IN.positionWS, 0.0);
                color += AstralDepthFill(s.albedo, N, IN.positionWS);
                return half4(AstralApplyFog(color, IN.positionWS), alpha);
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
