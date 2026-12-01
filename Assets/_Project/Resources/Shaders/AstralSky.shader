// TempoBlade/AstralSky: arka plan gok karti ya da kubbesi (manifest: skycard). Isiksiz.
// Dokusu varsa onu gosterir; _Procedural = 1 ise lavanta gri bulut denizi cizer. T3'te gokte yirtik acilir
// (_RiftCenter, UV uzayi): yirtigin icinde isiksiz yildiz alani, kiyisinda enerji. T4'te renk cekilir.
Shader "TempoBlade/AstralSky"
{
    Properties
    {
        [MainTexture] _BaseMap ("Doku (A alfa)", 2D) = "white" {}
        [MainColor] _BaseColor ("Renk", Color) = (1, 1, 1, 1)
        _Procedural ("Prosedurel Bulut", Range(0, 1)) = 0
        _TopColor ("Ust", Color) = (0.055, 0.045, 0.085, 1)
        _MidColor ("Orta", Color) = (0.20, 0.175, 0.29, 1)
        _HazeColor ("Ufuk Sisi", Color) = (0.42, 0.37, 0.56, 1)
        _CloudScale ("Bulut Olcegi", Float) = 4
        _Brightness ("Parlaklik", Range(0, 3)) = 1
        _RiftCenter ("Yirtik (uv merkez, boy, en)", Vector) = (0.68, 0.72, 0.34, 0.10)
        _RiftAmount ("Yirtik Gucu", Range(0, 1)) = 1
        _Cutoff ("Alfa Esigi", Range(0, 1)) = 0.02
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry+400" }
        Pass
        {
            Name "AstralForward"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite On
            Cull Off
            AlphaToMask On

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/_Project/Scripts/VFX/Astral/ShaderLibrary/AstralCore.hlsl"
            #include "Assets/_Project/Scripts/VFX/Astral/ShaderLibrary/AstralStars.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _BaseColor;
                float4 _TopColor;
                float4 _MidColor;
                float4 _HazeColor;
                float4 _RiftCenter;
                float _Procedural;
                float _CloudScale;
                float _Brightness;
                float _RiftAmount;
                float _Cutoff;
            CBUFFER_END
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 uv = IN.uv;
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv * _BaseMap_ST.xy + _BaseMap_ST.zw) * _BaseColor;

                float2 p = float2(uv.x * 2.2, uv.y * 3.4) * _CloudScale;
                float warp = AstralFbm(p * 0.6 + _Time.y * 0.012);
                float cloud = AstralFbm(p + float2(warp * 2.4 + _Time.y * 0.02, warp));
                half3 proc = lerp(_HazeColor.rgb, _MidColor.rgb, smoothstep(0.0, 0.45, uv.y));
                proc = lerp(proc, _TopColor.rgb, smoothstep(0.35, 1.0, uv.y));
                proc *= 0.62 + 0.85 * smoothstep(0.35, 0.8, cloud);
                half3 c = lerp(tex.rgb, proc, _Procedural) * _Brightness;
                half alpha = lerp(tex.a, 1.0, _Procedural);

                // T3 yirtigi: dikey, kirikli bir bicak bicimi; kademe ilerledikce acilir. T4'te de gorunur ama isimaz.
                float open = smoothstep(2.35, 3.0, _AstralTempo.x) * _RiftAmount;
                if (open > 0.001)
                {
                    float2 q = uv - _RiftCenter.xy;
                    float along = saturate(1.0 - abs(q.y) / max(0.01, _RiftCenter.z));
                    float jag = (AstralNoise(float2(q.y * 26.0, 1.0)) - 0.5) * 0.07 + (AstralNoise(float2(q.y * 9.0, 5.0)) - 0.5) * 0.10;
                    float width = _RiftCenter.w * open * pow(along, 0.8) * (0.75 + 0.5 * AstralNoise(float2(q.y * 15.0, 9.0)));
                    float d = abs(q.x - q.y * 0.22 + jag) - width;
                    float aa = max(fwidth(d), 0.0005);
                    half inside = saturate(0.5 - d / aa) * step(0.001, along);
                    half3 stars = AstralStarfield(uv * 9.0, 1.0) + half3(0.004, 0.003, 0.010);
                    half edge = exp(-abs(d) * 150.0) * step(0.001, along);
                    half glow = exp(-max(d, 0.0) * 22.0) * 0.35 * along;
                    c = lerp(c, stars, inside);
                    c += (AstralEnergy() * (edge * 3.4 + glow) + _AstralEnergyB.rgb * edge * 0.5) * open * AstralGlowGate();
                }

                half eclipse = saturate(_AstralState.x);
                half grey = AstralLuma(c);
                c = lerp(c, grey.xxx * 0.34, eclipse);
                half width2 = max(fwidth(alpha), 0.0001);
                alpha = saturate((alpha - _Cutoff) / width2 + 0.5);
                clip(alpha - 0.01);
                return half4(c, alpha);
            }
            ENDHLSL
        }
    }
}
