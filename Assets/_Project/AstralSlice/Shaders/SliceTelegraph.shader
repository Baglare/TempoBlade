Shader "TempoBlade/SliceTelegraph"
{
    // Dilimde dusman saldiri konisi. Sinir analitiktir (doku ve segment yok): kenar her cozunurlukte yumusaktir.
    // uv, OYUN duzlemindeki yerel konumdur (metre/_Size); bu yuzden aci ve erisim mekanikle birebir aynidir.
    Properties
    {
        [HideInInspector] _Color ("Renk", Color) = (1, 1, 1, 1)
        [HideInInspector] _Shape ("Yon(rad), yari aci(rad), ic, erisim", Vector) = (0, 0.6, 0.25, 2)
        [HideInInspector] _State ("Dolum, saydamlik, vurus, agir", Vector) = (0, 1, 0, 0)
        [HideInInspector] _Size ("Dortgen yari boyu (m)", Float) = 2
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-15" "RenderType" = "Transparent" }

        Pass
        {
            Name "SliceTelegraphForward"
            Tags { "LightMode" = "UniversalForward" }

            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off
            Offset -2, -2

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float4 _Shape;
                float4 _State;
                float _Size;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 p : TEXCOORD0; };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.p = IN.uv * _Size;
                return OUT;
            }

            // Isaretli uzakliktan (m, iceride +) yumusak ortme; kenar bir pikselden dar olamaz.
            float Cover(float d, float w) { return saturate(d / max(w, 1e-5) + 0.5); }

            half4 frag(Varyings IN) : SV_Target
            {
                float r = length(IN.p);
                float w = max(fwidth(IN.p.x), fwidth(IN.p.y));
                float inner = _Shape.z, reach = _Shape.w;

                // Yan kenara metre cinsinden uzaklik; tam cemberde yan kenar yoktur.
                float angle = atan2(IN.p.y, IN.p.x) - _Shape.x;
                angle = abs(atan2(sin(angle), cos(angle)));
                float rest = _Shape.y - angle;
                float side = _Shape.y >= 3.1408 ? 1000.0 : r * sin(clamp(rest, -1.5707, 1.5707));

                float inside = min(min(reach - r, r - inner), side);
                float mask = Cover(inside, w);
                clip(mask - 0.002);

                float fill = _State.x, alpha = _State.y, strike = _State.z, heavy = _State.w;
                float front = lerp(inner, reach, fill);

                // Ic dolgu ince kalir (karakter ve zemin okunur); disa dogru hafif guclenir.
                float area = lerp(0.05, 0.10, heavy) * (0.55 + 0.45 * saturate(r / max(reach, 0.01)));
                float filled = Cover(front - r, w) * lerp(0.08, 0.13, heavy);
                float sweep = (1.0 - smoothstep(0.0, 0.10 + w, abs(front - r))) * 0.35 * (1.0 - strike); // dolan cephe
                float outer = 1.0 - smoothstep(lerp(0.035, 0.085, heavy), lerp(0.035, 0.085, heavy) + max(w, 0.02), reach - r);
                float edge = 1.0 - smoothstep(0.018, 0.018 + max(w, 0.02), side);

                float a = saturate(area + filled + sweep + outer * 0.92 + edge * 0.55 + strike * 0.08);
                half3 color = lerp(_Color.rgb, half3(1.0, 0.93, 0.93), strike * 0.25);
                a *= mask * alpha;
                return half4(color * a, a);
            }
            ENDHLSL
        }
    }
}
