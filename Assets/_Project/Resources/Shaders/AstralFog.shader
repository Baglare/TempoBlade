// TempoBlade/AstralFog: yumusak derinlikli sis karti ve isik huzmesi (manifest: fog).
// Alfa BaseColor.a. params.blend: additive (_SrcBlend One, _DstBlend One) ya da alpha (One, OneMinusSrcAlpha).
// Her iki kip de on carpilmis renk yazar: alpha kipinde a = ortme, additive kipinde a kullanilmaz.
Shader "TempoBlade/AstralFog"
{
    Properties
    {
        [MainTexture] _BaseMap ("Sis Dokusu (A alfa)", 2D) = "white" {}
        [MainColor][HDR] _BaseColor ("Renk", Color) = (0.34, 0.30, 0.46, 1)
        _Density ("Yogunluk", Range(0, 2)) = 0.6
        _Softness ("Yumusak Derinlik (m)", Range(0.05, 8)) = 1.6
        _EdgeFade ("Kart Kenari Sonumu", Range(0, 0.5)) = 0.18
        _Scroll ("Akis (u, v birim/sn; zw ikinci katman)", Vector) = (0.008, 0.002, -0.005, 0.003)
        _Tiling ("UV Dosemesi", Float) = 1
        _Flicker ("Titreme (alev)", Range(0, 1)) = 0
        _Beam ("Isik Huzmesi (0 sis, 1 huzme)", Range(0, 1)) = 0
        _TierEmission ("Kademe Parlakligi (T0-T3)", Vector) = (0, 0.05, 0.12, 0.3)
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Kaynak", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Hedef", Float) = 10
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-50" "IgnoreProjector" = "True" }
        Pass
        {
            Name "AstralForward"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Assets/_Project/Scripts/VFX/Astral/ShaderLibrary/AstralCore.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _BaseColor;
                float4 _Scroll;
                float4 _TierEmission;
                float _Density;
                float _Softness;
                float _EdgeFade;
                float _Tiling;
                float _Flicker;
                float _Beam;
                float _SrcBlend;
                float _DstBlend;
            CBUFFER_END
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 color      : COLOR;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 uv         : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                OUT.positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionCS = TransformWorldToHClip(OUT.positionWS);
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                float2 uv = IN.uv * _BaseMap_ST.xy * _Tiling + _BaseMap_ST.zw;
                float t = _Time.y;
                half4 a = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv + _Scroll.xy * t * (1.0 - _Beam));
                half b = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv * 1.7 + 0.37 + _Scroll.zw * t * (1.0 - _Beam)).a;
                half mist = a.a * lerp(1.0, 0.45 + 1.1 * b, 0.6);

                float2 e = smoothstep(0.0, max(0.001, _EdgeFade), IN.uv) * smoothstep(0.0, max(0.001, _EdgeFade), 1.0 - IN.uv);
                half beam = (1.0 - abs(IN.uv.x * 2.0 - 1.0));
                beam = beam * beam * smoothstep(0.0, 0.8, IN.uv.y) * (0.75 + 0.25 * AstralNoise(float2(IN.uv.x * 9.0 + t * 0.12, 3.0)));
                half shape = lerp(mist * e.x * e.y, beam, _Beam);

                float2 screenUV = GetNormalizedScreenSpaceUV(IN.positionCS);
                float raw = SampleSceneDepth(screenUV);
                float scene = unity_OrthoParams.w > 0.5 ? 1000.0 : LinearEyeDepth(raw, _ZBufferParams);
                float self = -TransformWorldToView(IN.positionWS).z;
                half soft = saturate((scene - self) / _Softness);
                half nearFade = saturate((self - 4.0) / 8.0);

                half alpha = saturate(shape * _Density * _BaseColor.a * soft * nearFade);
                half3 c = a.rgb * _BaseColor.rgb;
                c *= 1.0 - _Flicker * AstralNoise(float2(t * 7.0 + IN.positionWS.x, 2.0));
                c += AstralEnergy() * AstralTierWeight(_TierEmission) * 0.5;
                half eclipse = saturate(_AstralState.x);
                c = lerp(c, AstralLuma(c).xxx * 0.4, eclipse);
                alpha *= lerp(1.0, 1.0 - 0.7 * eclipse, _Beam);
                return half4(c * alpha, alpha);
            }
            ENDHLSL
        }
    }
}
