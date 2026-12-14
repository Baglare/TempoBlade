// TempoBlade/UI/Frame: UI-02 hibrit cercevenin iskeleti (UI-01 §3.3, UI-K13).
// Tek SDF sekil (kesik koseli dikdortgen) cizer: govde dolgusu, kenar cizgisi, ic ince hat, dis isima, kenar boyunca enerji
// akisi (damar), Astral Kirilma (Voronoi catlak), Displacement (catlak hucrelerinde kenar kaymasi + kromatik ayrisma).
// Ressamca sus ve dokular Astra'dan gelir: _DetailTex (gri tonlu doku, P2) dolguyu ve kenari grenler; kose/tepe susleri
// ayri sprite olarak cercevenin ustune iliştirilir. Doku yoksa prosedurel gren kullanilir.
// UI-02B: kenar metal dokusu (P2 metal) ve egik isik (bevel) ile malzeme gorunur; catlaklar Astra kirilma maskesinden
// (P2 fracture mask) ince ve dogal, kirilma arttikca dallar acilir. Maske yoksa Voronoi catlak yolu kalir.
// Zaman: _TempoUITime (UITween surucusu her kare yazar; olcekten bagimsiz, duraklatmada da akar, yakalamada sabitlenir).
// uGUI uyumu: stencil (Mask), RectMask2D kirpmasi, CanvasGroup alfasi (vertex rengi) UI/Default ile ayni yoldan.
Shader "TempoBlade/UI/Frame"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)

        _RectSize ("Rect boyutu px (xy), dis isima payi (z)", Vector) = (400, 200, 16, 0)
        _Shape ("Kose kesigi px (x), kenar px (y), ic hat icerisi px (z), ic hat kalinligi (w)", Vector) = (14, 2, 6, 1)

        _FillTop ("Dolgu ust", Color) = (0.07, 0.06, 0.09, 0.96)
        _FillBottom ("Dolgu alt", Color) = (0.03, 0.03, 0.04, 0.96)
        _BorderColor ("Kenar", Color) = (0.62, 0.58, 0.66, 1)
        _InnerColor ("Ic hat", Color) = (0.62, 0.58, 0.66, 0.35)
        _GlowColor ("Isima", Color) = (0.55, 0.36, 0.96, 0.6)
        _Glow ("Isima gucu (x), nabiz (y), hover isigi (z), odak cizgisi (w)", Vector) = (0.6, 0, 0, 0)

        _VeinColor ("Damar rengi", Color) = (0.62, 0.45, 1.0, 1)
        _Vein ("Damar gucu (x), hiz (y), uzunluk (z), dolgu damari (w)", Vector) = (0, 0.25, 0.18, 0)

        _Fracture ("Kirilma (x), displacement (y), kromatik (z), tohum (w)", Vector) = (0, 0, 0, 0)
        _CrackColor ("Catlak rengi", Color) = (0.70, 0.50, 1.0, 1)

        _DetailTex ("Doku (P2, gri ton)", 2D) = "gray" {}
        _Detail ("Doku gucu (x), olcek px (y), prosedurel gren (z), desat (w)", Vector) = (0, 256, 0.06, 0)
        _MetalTex ("Kenar metali (P2)", 2D) = "gray" {}
        _Metal ("Metal gucu (x), olcek px (y), egik isik (z)", Vector) = (0, 160, 0, 0)
        _CrackTex ("Kirilma maskesi (P2, dogrusal)", 2D) = "black" {}
        _Crack ("Maske var (x), olcek px (y)", Vector) = (0, 420, 0, 0)

        [HideInInspector] _StencilComp ("Stencil Comparison", Float) = 8
        [HideInInspector] _Stencil ("Stencil ID", Float) = 0
        [HideInInspector] _StencilOp ("Stencil Operation", Float) = 0
        [HideInInspector] _StencilWriteMask ("Stencil Write Mask", Float) = 255
        [HideInInspector] _StencilReadMask ("Stencil Read Mask", Float) = 255
        [HideInInspector] _ColorMask ("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            Name "Default"
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

            struct appdata_t
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 texcoord : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
                float4 worldPosition : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            fixed4 _Color;
            float4 _ClipRect;
            float4 _RectSize, _Shape, _Glow, _Vein, _Fracture, _Detail, _Metal, _Crack;
            float4 _FillTop, _FillBottom, _BorderColor, _InnerColor, _GlowColor, _VeinColor, _CrackColor;
            sampler2D _DetailTex, _MetalTex, _CrackTex;
            float _TempoUITime;

            v2f vert(appdata_t v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.worldPosition = v.vertex;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord;
                o.color = v.color * _Color;
                return o;
            }

            float2 hash2(float2 p)
            {
                p = float2(dot(p, float2(127.1, 311.7)), dot(p, float2(269.5, 183.3)));
                return frac(sin(p) * 43758.5453);
            }

            float hash1(float2 p) { return frac(sin(dot(p, float2(12.9898, 78.233))) * 43758.5453); }

            // Kesik koseli dikdortgenin isaretli uzakligi (px; icerisi negatif).
            float sdCutRect(float2 p, float2 b, float cut)
            {
                float2 q = abs(p) - b;
                float box = length(max(q, 0.0)) + min(max(q.x, q.y), 0.0);
                float diag = (abs(p.x) + abs(p.y) - (b.x + b.y - cut)) * 0.70710678;
                return max(box, diag);
            }

            // Voronoi: x = F1, y = F2 - F1 (catlak), zw = hucre kimligi.
            float4 voronoi(float2 p)
            {
                float2 n = floor(p);
                float2 f = frac(p);
                float f1 = 8.0, f2 = 8.0;
                float2 id = 0;
                for (int j = -1; j <= 1; j++)
                for (int i = -1; i <= 1; i++)
                {
                    float2 g = float2(i, j);
                    float2 o = hash2(n + g);
                    float2 r = g + o - f;
                    float d = dot(r, r);
                    if (d < f1) { f2 = f1; f1 = d; id = n + g; }
                    else if (d < f2) { f2 = d; }
                }
                return float4(sqrt(f1), sqrt(f2) - sqrt(f1), id);
            }

            float aa(float d) { return saturate(0.5 - d); } // 1 px kenar yumusatma

            fixed4 frag(v2f IN) : SV_Target
            {
                float2 size = max(_RectSize.xy, 1.0);
                float pad = _RectSize.z;
                float2 p = (IN.uv - 0.5) * size;              // merkezden px
                float2 b = size * 0.5 - pad;                   // sekil yarim boyutu
                float cut = _Shape.x;
                float border = max(_Shape.y, 0.5);
                float t = _TempoUITime;

                float frac01 = saturate(_Fracture.x);
                float seed = _Fracture.w;

                // --- Kirilma hucreleri (kenara yakin, kirilma arttikca daha cok hucre)
                float cell = 34.0;
                float4 vor = voronoi(p / cell + seed * 7.13);
                float cellRand = hash1(vor.zw + seed);
                float d0 = sdCutRect(p, b, cut);
                float edgeNear = 1.0 - saturate(-d0 / (12.0 + 38.0 * frac01));   // kenara yakinlik: en fazla ~50 px bant, icerige binmez
                float cornerNear = saturate(1.0 - min(abs(abs(p.x) - b.x), abs(abs(p.y) - b.y)) / 60.0);
                float cracked = step(cellRand, frac01 * (0.55 + 0.45 * cornerNear)) * edgeNear;

                // --- Displacement: catlak hucresinin kenar parcasi kayar
                float2 shift = (hash2(vor.zw + seed * 3.1) - 0.5) * (_Fracture.y * 10.0) * cracked;
                float2 pd = p + shift;
                float d = sdCutRect(pd, b, cut);

                // Kromatik ayrisma yalniz kenarda (metin ve icerige binmez)
                float chroma = _Fracture.z * cracked * 2.0;
                float dR = sdCutRect(pd + float2(chroma, 0), b, cut);
                float dB = sdCutRect(pd - float2(chroma, 0), b, cut);

                // --- Govde
                float inside = aa(d);
                float gy = saturate(IN.uv.y);
                float4 fill = lerp(_FillBottom, _FillTop, gy);

                // Doku: Astra P2 dokusu (varsa) + prosedurel gren
                float2 duv = p / max(_Detail.y, 1.0);
                float detail = tex2D(_DetailTex, duv).r - 0.5;
                float grain = hash1(floor(p * 0.5) + floor(t * 0.0)) - 0.5;
                fill.rgb *= 1.0 + detail * _Detail.x * 1.6 + grain * _Detail.z;

                // Dolgu damari: ic yuzeyde soluk enerji iplikleri
                if (_Vein.w > 0.0)
                {
                    float4 v2 = voronoi(p / 90.0 + float2(0, t * 0.05));
                    float thread = (1.0 - smoothstep(0.0, 0.05, v2.y)) * _Vein.w;
                    fill.rgb += _VeinColor.rgb * thread * 0.25;
                }

                // --- Kenar
                float ring = abs(d + border * 0.5) - border * 0.5;
                float edge = aa(ring);
                float ringR = aa(abs(dR + border * 0.5) - border * 0.5);
                float ringB = aa(abs(dB + border * 0.5) - border * 0.5);

                // Ic ince hat
                float inner = aa(abs(d + _Shape.z) - _Shape.w * 0.5) * step(0.01, _Shape.w);

                // Enerji akisi: cevre boyunca aci parametresi
                float ang = atan2(pd.y / max(b.y, 1.0), pd.x / max(b.x, 1.0)) / 6.2831853 + 0.5;
                float flowPos = frac(ang - t * _Vein.y);
                float flow = smoothstep(_Vein.z, 0.0, flowPos) + smoothstep(1.0 - _Vein.z * 0.35, 1.0, flowPos) * 0.6;
                float veinAmt = _Vein.x * flow;

                float3 edgeRgb = _BorderColor.rgb * (1.0 + _Glow.z * 0.6);
                // Metal: P2 metal dokusu kenari grenler; egik isik ust kenari aydinlatir, alt kenari karartir.
                float metal = tex2D(_MetalTex, p / max(_Metal.y, 1.0)).r;
                edgeRgb *= lerp(1.0, 0.5 + metal * 1.05, saturate(_Metal.x));
                edgeRgb *= 1.0 + _Metal.z * (gy - 0.45) * 0.9;
                edgeRgb += _VeinColor.rgb * veinAmt * 1.4;
                // Kromatik: kirmizi/camgobegi kenarda ayri cizgi
                float3 chromaRgb = float3(ringR, 0, 0) * 0.0 + (ringR - edge) * float3(0.55, 0.36, 0.96) + (ringB - edge) * float3(0.13, 0.83, 0.93);

                // Odak cizgisi (klavye odagi): kenarin 3 px disinda ikinci altin hat
                float focus = aa(abs(d - 3.0) - 0.75) * _Glow.w;

                // --- Dis isima
                float outside = saturate(d / max(pad, 1.0));
                float glowAmt = (1.0 - outside) * (1.0 - outside) * step(0.0, d) * (_Glow.x + _Glow.z * 0.8) * (1.0 + _Glow.y * sin(t * 6.0) * 0.35);

                // --- Catlaklar
                float crackLine, crackGlow;
                if (_Crack.x > 0.5)
                {
                    // Dogal catlak: maskenin parlak ana hatlari once, dallar kirilma arttikca. Yalniz kenar bandinda.
                    float m = tex2D(_CrackTex, (p + seed * 37.0) / max(_Crack.y, 1.0)).r;
                    float th = 1.0 - 0.8 * frac01;
                    float band = edgeNear * step(0.001, frac01) * step(d, 1.5);
                    crackLine = saturate((m - th) / 0.14) * band;
                    crackGlow = saturate((m - th + 0.12) / 0.3) * band * 0.12;
                }
                else
                {
                    crackLine = (1.0 - smoothstep(0.0, 0.03 + 0.015 * frac01, vor.y)) * cracked * step(d, 1.5);
                    crackGlow = (1.0 - smoothstep(0.0, 0.12, vor.y)) * cracked * step(d, 1.5) * 0.18;
                }

                // --- Birlestir (onden arkaya: kenar > ic hat > dolgu; isima sekil disinda)
                float4 col = float4(0, 0, 0, 0);
                col = lerp(col, float4(fill.rgb, fill.a), inside);
                col.rgb = lerp(col.rgb, _InnerColor.rgb, inner * _InnerColor.a * inside);
                col.rgb += _CrackColor.rgb * (crackLine * 1.2 + crackGlow) * frac01 * inside;
                col = lerp(col, float4(edgeRgb, _BorderColor.a), edge);
                col.rgb += chromaRgb * saturate(chroma);
                col.a = max(col.a, saturate(ringR + ringB) * saturate(chroma) * 0.8);
                col = lerp(col, float4(_GlowColor.rgb * 1.2, 1), focus * (1.0 - inside * 0.0));
                col.a = max(col.a, focus);
                float ga = glowAmt * _GlowColor.a;
                col.rgb = col.rgb * col.a + _GlowColor.rgb * ga * (1.0 - col.a);
                col.a = saturate(col.a + ga * (1.0 - col.a));
                col.rgb = col.a > 1e-4 ? col.rgb / col.a : col.rgb;

                // Desatürasyon (devre disi / kilitli)
                float lum = dot(col.rgb, float3(0.299, 0.587, 0.114));
                col.rgb = lerp(col.rgb, lum.xxx * 0.8, saturate(_Detail.w));

                col *= IN.color;

                #ifdef UNITY_UI_CLIP_RECT
                col.a *= UnityGet2DClipping(IN.worldPosition.xy, _ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                clip(col.a - 0.001);
                #endif
                return col;
            }
            ENDCG
        }
    }
}
