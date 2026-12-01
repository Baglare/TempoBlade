// TempoBlade/AstralFX: butun anlik efektler tek malzemede ve tek dinamik agda (AstralFxBatch).
// UV0 = (u, v, omur 0-1, tohum), UV1 = (tur, p1, p2, p3). Kose rengi = HDR renk (a = gorunurluk), UV2 = ikinci renk.
// Tur: 0 kiymik (yuzeyli), 1 yildiz parlamasi, 2 muhur halkasi (disaridan ice kapanir), 3 sok halkasi,
// 4 kirik cizgi (Clash), 5 ice cokme halkasi (Kanli Kabul), 6 vurgu cizgisi, 7 tutulma halesi (T4), 8 mekanik yay.
Shader "TempoBlade/AstralFX"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+30" "IgnoreProjector" = "True" }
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

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 color      : COLOR;
                float4 uv0        : TEXCOORD0;
                float4 uv1        : TEXCOORD1;
                float4 uv2        : TEXCOORD2;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 color      : TEXCOORD0;
                float4 uv0        : TEXCOORD1;
                float4 uv1        : TEXCOORD2;
                float4 color2     : TEXCOORD3;
                float3 normalWS   : TEXCOORD4;
                float3 positionWS : TEXCOORD5;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionCS = TransformWorldToHClip(OUT.positionWS);
                OUT.color = IN.color;
                OUT.uv0 = IN.uv0;
                OUT.uv1 = IN.uv1;
                OUT.color2 = IN.uv2;
                OUT.normalWS = IN.normalOS;
                return OUT;
            }

            float Line(float d, float w)
            {
                float aa = max(fwidth(d), 0.0005);
                return saturate((w - abs(d)) / aa + 0.5);
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 uv = IN.uv0.xy;
                float life = saturate(IN.uv0.z);
                float seed = IN.uv0.w;
                float kind = floor(IN.uv1.x + 0.5);
                float3 p = IN.uv1.yzw;
                half3 a = IN.color.rgb;
                half3 b = IN.color2.rgb;
                half vis = IN.color.a;
                float2 q = uv * 2.0 - 1.0;
                float r = length(q);
                float ang = atan2(q.y, q.x);
                half gate = AstralGlowGate();
                half3 c = 0.0;
                half alpha = 0.0;

                if (kind < 0.5)
                {
                    // Kiymik: duz yuzeyli iki koni. Bir yuzu parlar, obur yuzu koyu cam gibi kalir.
                    float3 V = GetWorldSpaceNormalizeViewDir(IN.positionWS);
                    float3 N = normalize(IN.normalWS);
                    float facing = saturate(dot(N, normalize(V + float3(-0.3, 0.8, -0.2))));
                    c = lerp(b * 0.35, a, facing * facing);
                    c += a * pow(1.0 - abs(dot(N, V)), 2.0) * 1.4;
                    alpha = 0.7;
                    c *= vis;
                    alpha *= vis;
                }
                else if (kind < 1.5)
                {
                    // Yildiz parlamasi: dort uzun kol, sert cekirdek.
                    float rot = seed * 6.28;
                    float2 s = float2(q.x * cos(rot) - q.y * sin(rot), q.x * sin(rot) + q.y * cos(rot));
                    float fade = 1.0 - life;
                    float arm = saturate(1.0 - abs(s.x)) * exp(-abs(s.y) * lerp(22.0, 60.0, life)) + saturate(1.0 - abs(s.y)) * exp(-abs(s.x) * lerp(30.0, 80.0, life)) * 0.7;
                    float core = exp(-r * r * 26.0) * 1.6 + exp(-r * 6.0) * 0.25;
                    float edge = smoothstep(1.0, 0.6, r);
                    c = (lerp(a, b, saturate(r * 1.6)) * (arm + core)) * (fade * fade * edge * vis);
                }
                else if (kind < 2.5)
                {
                    // Muhur halkasi: disaridan ice kapanir, yay parcalari omurle birlesir. p.x bosluk sayisi, p.y tamlik.
                    float close = 1.0 - pow(1.0 - saturate(life * 1.7), 3.0);
                    float radius = lerp(0.96, 0.46, close);
                    float n = max(1.0, p.x);
                    float seg = abs(frac((ang + life * 0.8 + seed) / 6.2831853 * n) - 0.5) * 2.0;
                    float open = lerp(0.30, 1.02, saturate(close * p.y));
                    float arc = saturate((open - seg) * 30.0);
                    float ring = Line(r - radius, 0.013) + exp(-abs(r - radius) * 34.0) * 0.35;
                    float innerR = radius * 0.62;
                    float inner = Line(r - innerR, 0.006) * step(0.45, frac(ang / 6.2831853 * 3.0 - life * 0.6));
                    float needle = exp(-abs(q.x) * 130.0) * smoothstep(radius * 1.55, radius * 1.02, abs(q.y)) * step(radius * 1.02, abs(q.y));
                    float fade = smoothstep(1.0, 0.55, life);
                    c = (a * (ring * arc) + b * (inner * 0.8 + needle)) * (fade * vis);
                }
                else if (kind < 3.5)
                {
                    // Sok halkasi: one dogru ince, arkasi hizla soner; kiyi kiriktir.
                    float radius = 1.0 - pow(1.0 - life, 2.6);
                    float turns = (ang / 6.2831853 + 0.5) * 19.0;
                    float k0 = fmod(floor(turns), 19.0);
                    float k1 = fmod(k0 + 1.0, 19.0);
                    float jag = (lerp(AstralHash(float2(k0, seed)), AstralHash(float2(k1, seed)), frac(turns)) - 0.5) * 0.02;
                    float d = r - radius * 0.93 + jag;
                    float skip = step(0.14, AstralHash(float2(k0, seed + 5.0)));
                    float front = exp(-abs(d) * 150.0) * skip + exp(-abs(d) * 34.0) * 0.14;
                    float wake = d < 0.0 ? exp(d * 16.0) * 0.06 : 0.0;
                    float fade = pow(1.0 - life, 1.5) * smoothstep(1.0, 0.93, r);
                    c = (a * front + b * wake) * (fade * vis);
                }
                else if (kind < 4.5)
                {
                    // Clash: iki rengin carpistigi dikey kirik cizgi. u en, v boy.
                    float y = q.y;
                    float k = floor(y * 5.0 + seed * 7.0);
                    float f = frac(y * 5.0 + seed * 7.0);
                    float x0 = (AstralHash(float2(k, seed)) - 0.5) * 0.85;
                    float x1 = (AstralHash(float2(k + 1.0, seed)) - 0.5) * 0.85;
                    float d = q.x - lerp(x0, x1, f);
                    float taper = saturate(1.0 - abs(y));
                    float grow = saturate(life * 9.0);
                    float fade = pow(1.0 - life, 1.4);
                    float core = saturate((lerp(0.085, 0.012, life) * taper - abs(d)) * 60.0) + exp(-abs(d) * lerp(16.0, 60.0, life)) * 0.22;
                    float split = 0.05 + 0.10 * life;
                    float left = saturate((0.035 * taper - abs(d + split)) * 60.0) + exp(-abs(d + split) * 18.0) * 0.25;
                    float right = saturate((0.035 * taper - abs(d - split)) * 60.0) + exp(-abs(d - split) * 18.0) * 0.25;
                    float reach = step(abs(y), grow);
                    c = (half3(1.15, 0.92, 1.75) * core + a * left * 0.8 + b * right * 0.8) * (taper * fade * reach * vis);
                }
                else if (kind < 5.5)
                {
                    // Ice cokme: ortasi gercekten kararir (alfa), kiyisi sarap rengi parcali halka.
                    float radius = lerp(0.95, 0.10, saturate(life * 1.2));
                    float segs = step(0.28, frac(ang / 6.2831853 * 9.0 + seed));
                    float ring = exp(-pow((r - radius) * 26.0, 2.0));
                    float dark = smoothstep(radius, radius * 0.4, r) * (1.0 - life);
                    float fade = smoothstep(1.0, 0.7, life);
                    float seal = ring * lerp(segs, 1.0, 0.15);
                    c = a * seal * (fade * vis);
                    alpha = saturate(dark * 0.78 + seal * 0.92) * fade * vis;
                }
                else if (kind < 6.5)
                {
                    // Vurgu: tek kalin cizgi. Once tam boy belirir, sonra ortadan incelir.
                    float w = lerp(0.40, 0.015, pow(life, 0.6));
                    float taper = pow(saturate(1.0 - abs(q.x + 0.18 * (1.0 - q.x * q.x))), 1.15);
                    float fray = AstralNoise(float2(q.x * 5.0 + seed * 7.0, q.y * 44.0)) * 0.55;
                    float d = abs(q.y) / max(0.001, w * taper);
                    float body = saturate((1.0 - d) * 3.0) * smoothstep(0.0, 0.35, 1.25 - d - fray * d);
                    float halo = exp(-d * 1.1) * 0.30 * taper;
                    float fade = 1.0 - smoothstep(0.55, 1.0, life);
                    c = (a * body + b * halo) * (fade * vis);
                    alpha = body * 0.5 * fade * vis;
                }
                else if (kind < 7.5)
                {
                    // T4 kirik halesi: ekrandaki tek parlak sey. p.x = kalan sure (1 -> 0): kalan azaldikca halka kapanir.
                    // Kapisi yoktur (gate uygulanmaz), cunku altinin isidigi tek yer burasidir.
                    float remain = saturate(p.x);
                    float coverage = lerp(1.0, 0.42, remain);
                    float turn = frac(0.25 - ang / 6.2831853);
                    float fromTop = min(turn, 1.0 - turn) * 2.0; // 0 tepe, 1 dip: bosluk dipten kapanir
                    float arc = saturate((coverage - fromTop) * 90.0);
                    float shard = step(0.12 * remain, frac(turn * 23.0 + 0.3));
                    float radius = 0.80;
                    float thick = 0.011 * (1.0 + p.y);
                    float ring = Line(r - radius, thick) * arc * lerp(1.0, shard, 0.8);
                    float second = Line(r - radius * 1.085, thick * 0.35) * arc * step(0.5, frac(turn * 7.0 + 0.1));
                    float halo = exp(-abs(r - radius) * 30.0) * 0.30 * arc;
                    c = (a * (ring + second * 0.6) + b * halo) * vis * smoothstep(1.0, 0.95, r);
                    alpha = saturate(ring) * vis * 0.6;
                    return half4(c, alpha);
                }
                else
                {
                    // Mekanik yay: u acisal (0-1), v yaricap (0 ic, 1 dis). Dis kenar erisimin kendisidir.
                    // p.x = savurusun basi (0-1), p.y = firca yogunlugu. T4'te de okunur kalir.
                    float rim = smoothstep(0.90, 0.975, uv.y) * (1.0 - smoothstep(0.992, 1.0, uv.y));
                    float sides = smoothstep(0.0, 0.012, uv.x) * smoothstep(0.0, 0.012, 1.0 - uv.x);
                    float behind = p.x - uv.x;
                    float swept = saturate(behind * 60.0 + 0.5);
                    float trail = exp(-max(0.0, behind) * 2.6);
                    float strands = AstralNoise(float2(uv.x * 2.0 + seed, uv.y * 34.0)) * 0.65 + AstralNoise(float2(uv.x * 5.0 + seed, uv.y * 90.0)) * 0.35;
                    float body = pow(uv.y, 2.4) * smoothstep(0.25, 0.75, strands + uv.y * 0.35) * trail * swept * p.y;
                    float hot = exp(-abs(behind) * 46.0) * pow(uv.y, 1.5) * swept;
                    float fade = 1.0 - smoothstep(0.45, 1.0, life);
                    c = (a * (body * 1.7 + rim * (0.35 + 1.1 * swept * trail)) + b * (hot * 0.55 + rim * hot)) * (sides * fade * vis);
                    c *= lerp(1.0, 0.30, saturate(_AstralState.x));
                    alpha = body * 0.22 * sides * fade * vis;
                    return half4(c, alpha);
                }
                return half4(c * gate, alpha);
            }
            ENDHLSL
        }
    }
}
