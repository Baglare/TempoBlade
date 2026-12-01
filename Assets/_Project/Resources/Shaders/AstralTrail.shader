// TempoBlade/AstralTrail: bicak izi seridi (AstralBladeTrail uretir). On carpilmis karisim: hem isir hem koyultur.
// UV0.x = yas (0 bas, 1 kuyruk), UV0.y = bicak boyu (0 taban, 1 uc), UV1.x = yol uzunlugu (m), UV1.y = serit tohumu.
// Kose rengi A = serit geneli gorunurluk. _Shape: 0 firca, 1 tek cizgi (fay hatti), 2 teller (kirik akor),
// 3 blok (dikilitas), 4 kiymik (ikiz kiymik). Renk malzemede degil MPB'de verilir (havuzlanan serit).
Shader "TempoBlade/AstralTrail"
{
    Properties
    {
        _BrushMap ("Firca (R iplik, G kopma, B genis leke)", 2D) = "white" {}
        [HDR] _ColorA ("Govde", Color) = (0.55, 0.36, 0.96, 1)
        [HDR] _ColorB ("Ikinci", Color) = (0.13, 0.83, 0.93, 1)
        [HDR] _ColorHot ("Bas Kenar", Color) = (3.2, 2.8, 4.0, 1)
        _Shape ("Bicim", Float) = 0
        _Intensity ("Siddet", Float) = 1.6
        _Breakup ("Kuyruk Dagilmasi", Range(0, 1)) = 0.6
        _BrushLength ("Firca Boyu (1/m)", Float) = 0.32
        _Opacity ("Koyultma", Range(0, 1)) = 0.35
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+20" "IgnoreProjector" = "True" }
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
                float4 _BrushMap_ST;
                float4 _ColorA;
                float4 _ColorB;
                float4 _ColorHot;
                float _Shape;
                float _Intensity;
                float _Breakup;
                float _BrushLength;
                float _Opacity;
            CBUFFER_END
            TEXTURE2D(_BrushMap); SAMPLER(sampler_BrushMap);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 color      : COLOR;
                float4 uv         : TEXCOORD0;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 color      : TEXCOORD0;
                float4 uv         : TEXCOORD1;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.color = IN.color;
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float age = saturate(IN.uv.x);
                float v = saturate(IN.uv.y);
                float along = IN.uv.z;
                float seed = IN.uv.w;
                float shape = _Shape;

                half4 brush = SAMPLE_TEXTURE2D(_BrushMap, sampler_BrushMap, float2(along * _BrushLength + seed * 0.37, v * 0.92 + 0.04));
                half strand = brush.r;
                half gap = brush.g;

                float life = 1.0 - age;
                float body = smoothstep(0.0, 0.12, v) * (1.0 - smoothstep(0.985, 1.0, v));
                float weight = v * v;                 // ucta genis ve parlak, tabanda ince
                float edgeWidth = 0.040 + 0.018 * life;
                float keep = 1.0;

                if (shape < 0.5)                      // firca
                {
                    weight = lerp(0.40, 1.15, pow(v, 1.2)) * lerp(0.55, 1.25, strand);
                    keep = smoothstep(age * 1.15 - 0.22, age * 1.15 + 0.12, gap * 0.75 + v * 0.35);
                }
                else if (shape < 1.5)                 // tek cizgi: dar, temiz, kesin
                {
                    float centre = 0.82;
                    float w = lerp(0.22, 0.05, age);
                    weight = 0.55 * smoothstep(0.05, 0.75, v) + exp(-pow((v - centre) / w, 2.0)) * 0.9 + pow(v, 6.0) * 0.25; // dolgun hilal + tek cizgi
                    edgeWidth = 0.036;
                    keep = smoothstep(age - 0.1, age + 0.25, gap + 0.35);
                }
                else if (shape < 2.5)                 // teller: uc paralel tel, kopuk vuruslar
                {
                    float strings = abs(frac(v * 3.5 - 0.25 + sin(along * 5.0 + seed) * 0.03 * age) - 0.5);
                    weight = 0.22 * v + smoothstep(0.17, 0.02, strings) * lerp(0.6, 1.3, v);
                    float beat = step(0.22, frac(along * 1.35 + floor(v * 3.5) * 0.31));
                    keep = lerp(1.0, beat, smoothstep(0.1, 0.45, age)) * smoothstep(age - 0.15, age + 0.1, gap + 0.4);
                }
                else if (shape < 3.5)                 // blok: agir, duz, basamakli levha
                {
                    float stepV = floor(v * 5.0) / 5.0;
                    float block = AstralHash(float2(floor(along * 2.6), stepV * 17.0 + seed));
                    weight = lerp(0.45, 1.15, stepV) * lerp(0.6, 1.1, block);
                    keep = step(age * 1.1 - 0.05, block * 0.9 + v * 0.2);
                    edgeWidth = 0.020 + 0.026 * life * life; // ince, kuyruga dogru azalan kenar
                }
                else                                  // kiymik: testere disli ince serit
                {
                    float tooth = abs(frac(along * 4.2 + seed) - 0.5) * 2.0;
                    float cut = 0.35 + 0.5 * tooth * saturate(age * 2.2);
                    weight = smoothstep(cut - 0.08, cut + 0.05, v) * 1.15;
                    keep = smoothstep(age - 0.08, age + 0.18, gap * 0.6 + 0.45);
                    edgeWidth = 0.04;
                }
                keep = lerp(1.0, keep, _Breakup);

                float tip = smoothstep(1.0 - edgeWidth * 1.6, 1.0 - edgeWidth * 0.35, v) * (1.0 - smoothstep(0.992, 1.0, v));
                float head = exp(-age * 11.0);
                float tail = pow(life, 1.25);

                // Renk: ince bas beyaza yakin, govde mor, kuyrukta ikinci renk yalniz tel tel gorunur.
                half3 bodyColor = lerp(_ColorA.rgb, _ColorB.rgb, smoothstep(0.45, 1.0, age) * smoothstep(0.45, 0.9, strand) * _ColorB.a);
                // Govde yumusak doyar: siddet artsa da mor kalir, beyaza acilmaz. Siddet burada bir kez uygulanir.
                half3 c = bodyColor * (weight * body * tail * _Intensity);
                c /= 1.0 + 0.75 * max(c.r, max(c.g, c.b));
                // Beyaz yalniz ince on kenardadir ve govdeden cok once soner.
                half white = tip * life * life * life * life;
                c += _ColorHot.rgb * (white * 1.15 + head * tip * 0.6);
                // T3: dis kenarda camgobegi kirilma parcalari ve koyu bosluklar. Govde mor kalir.
                half broken = smoothstep(2.2, 2.9, _AstralTempo.x) * smoothstep(0.06, 0.22, age) * smoothstep(0.60, 0.80, v);
                // Egik ucgen kiriklar (kare dama degil): egilmis izgara, her hucre kosegenden ikiye bolunur.
                float2 skew = float2(along * 2.1 + v * 1.9, v * 3.6 - along * 0.8);
                float2 cell = floor(skew);
                float2 inCell = frac(skew);
                half shard = AstralHash(cell + seed + step(1.0, inCell.x + inCell.y) * 17.0);
                c += half3(0.10, 1.35, 1.60) * (broken * step(0.74, shard) * tail * 0.95);
                keep *= 1.0 - broken * step(shard, 0.16) * 0.85;
                c *= keep * IN.color.a;

                half cover = saturate(weight * body * tail * keep) * _Opacity * IN.color.a;

                // T4: isik kesilir, iz izsiz ve puruzsuz akan ince bir bosluk seridine doner.
                half eclipse = saturate(_AstralState.x);
                if (eclipse > 0.001)
                {
                    half smoothBody = body * tail * smoothstep(0.35, 1.0, v) * IN.color.a;
                    half4 calm = half4(half3(0.006, 0.005, 0.010) * smoothBody, smoothBody * 0.55);
                    half4 lit = half4(c, cover);
                    return lerp(lit, calm, eclipse);
                }
                return half4(c, cover);
            }
            ENDHLSL
        }
    }
}
