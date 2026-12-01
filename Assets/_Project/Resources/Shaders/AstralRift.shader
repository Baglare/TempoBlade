// TempoBlade/AstralRift: dikey gerceklik yirtigi karti. 30 derecelik oyun kamerasinda ufuk gorunmez; bu yuzden yirtik gokte
// degil, arenanin arka kiyisinda duran bir kart olarak cizilir. Ici isiksiz yildiz alani, kiyisi enerji. Kademeyle acilir
// (_OpenRange). T4'te acik kalir ama isimaz. Karti tamamen kapaliyken bos doner.
Shader "TempoBlade/AstralRift"
{
    Properties
    {
        _OpenRange ("Acilma (kademe baslangici, sonu)", Vector) = (2.3, 3.0, 0, 0)
        _Width ("En (kart orani)", Range(0.02, 0.6)) = 0.20
        _Lean ("Egim", Range(-0.6, 0.6)) = 0.16
        _Seed ("Tohum", Float) = 1
        _EdgeGain ("Kiyi Isimasi", Range(0, 6)) = 1.6
        _StarScale ("Yildiz Sikligi", Float) = 10
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-60" "IgnoreProjector" = "True" }
        Pass
        {
            Name "AstralForward"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/_Project/Scripts/VFX/Astral/ShaderLibrary/AstralCore.hlsl"
            #include "Assets/_Project/Scripts/VFX/Astral/ShaderLibrary/AstralStars.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _OpenRange;
                float _Width;
                float _Lean;
                float _Seed;
                float _EdgeGain;
                float _StarScale;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                return OUT;
            }

            // Kirik cizgi: parcali dogrusal, yuvarlak gurultu degil (cam catlagi gibi koseli).
            float Jag(float y, float freq, float seed)
            {
                float k = floor(y * freq);
                float f = frac(y * freq);
                return lerp(AstralHash(float2(k, seed)), AstralHash(float2(k + 1.0, seed)), f) - 0.5;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float open = smoothstep(_OpenRange.x, _OpenRange.y, _AstralTempo.x);
                if (open < 0.002) return 0;

                float2 q = IN.uv * 2.0 - 1.0;
                float along = saturate(1.0 - abs(q.y) / lerp(0.35, 0.96, open));
                float centre = q.y * _Lean + Jag(q.y, 5.0, _Seed) * 0.16;
                float body = _Width * open * pow(along, 0.75);
                float left = body * (0.55 + 0.9 * (Jag(q.y, 9.0, _Seed + 3.0) + 0.5));
                float right = body * (0.55 + 0.9 * (Jag(q.y, 8.0, _Seed + 7.0) + 0.5));
                float x = q.x - centre;
                float d = x < 0.0 ? -x - left : x - right;
                float aa = max(fwidth(d), 0.0008);
                half alive = step(0.001, along);
                half inside = saturate(0.5 - d / aa) * alive;

                // Ana yirtiktan ayrilan ince catlaklar.
                float veins = 0.0;
                for (int i = 0; i < 3; i++)
                {
                    float y0 = (i - 1.0) * 0.45 + Jag(i * 0.37, 3.0, _Seed) * 0.2;
                    float side = i == 1 ? -1.0 : 1.0;
                    float run = x * side - body * 0.5;
                    float line0 = abs(q.y - y0 - run * (0.5 * side) - Jag(run, 14.0, _Seed + i) * 0.10);
                    veins += exp(-line0 * 160.0) * smoothstep(0.0, 0.03, run) * smoothstep(0.62 * open, 0.05, run) * step(0.0, run);
                }

                float2 screen = GetNormalizedScreenSpaceUV(IN.positionCS);
                screen.x *= _ScreenParams.x / max(1.0, _ScreenParams.y);
                half3 stars = AstralStarfield(screen * _StarScale, 1.0) + half3(0.003, 0.002, 0.008);

                half frame = smoothstep(1.0, 0.8, abs(q.x)) * smoothstep(1.0, 0.85, abs(q.y));
                half gate = AstralGlowGate();
                half edge = exp(-abs(d) * 90.0) * alive;
                half glow = exp(-max(d, 0.0) * 9.0) * 0.16 * along;
                half3 light = AstralEnergy() * (edge * _EdgeGain + veins * 1.2 + glow) + _AstralEnergyB.rgb * edge * 0.35;
                half3 c = stars * inside + light * (open * gate);
                return half4(c * frame, inside * frame);
            }
            ENDHLSL
        }
    }
}
