// Hidden/TempoBlade/AstralGlitch: AstralScreenFeature'in tam ekran gecisleri (Render Graph, Blit.hlsl).
// Gecis 0: olay temelli glitch. Her boyda yalniz olay noktasinin cevresindeki kirik cam merceginde calisir; kahraman ve
// saldiri uyarilari korunur (AstralScreenGuard).
// Gecis 1: T4 tutulma derecesi. SAYDAMLARDAN ONCE calisir; 2D uyari katmani (IsoStage zemini) saydam oldugu icin
// sonra ve tam renkte cizilir. Opak dunyadaki kritik kizil da ton maskesiyle korunur.
Shader "Hidden/TempoBlade/AstralGlitch"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off
        ZTest Always
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
        #include "Assets/_Project/Scripts/VFX/Astral/ShaderLibrary/AstralCore.hlsl"

        float4 _GlitchCenter;  // xy merkez (uv), z mercek yaricapi (ekran yuksekligi orani), w parlama carpani
        float4 _GlitchParams;  // x siddet, y tohum, z kromatik, w ters renk (1 kare)
        float4 _BreakCenter;   // xy merkez (uv), z tohum
        float4 _BreakWave;     // x yaricap, y guc, z kontrast sikismasi
        float4 _EclipseParams; // x siddet, y tam renk merkezi u, z v, w bos

        // Korunan alanlar (AstralScreenGuard): kahraman ve uyarilar. 1 = dokunulmaz.
        #define GUARD_MAX 12
        float4 _GuardWedgeA[GUARD_MAX]; // oyun konumu xy, ic yaricap, erisim
        float4 _GuardWedgeB[GUARD_MAX]; // yon xy, yarim aci (rad)
        float4 _GuardCapsule[GUARD_MAX]; // ayak uv, bas uv
        float4 _GuardCount;
        float4 _GuardCamera;
        float4 _GuardRay0;
        float4 _GuardRayX;
        float4 _GuardRayY;

        float Guard(float2 uv)
        {
            float guard = 0.0;
            float aspect = _ScreenParams.x / max(1.0, _ScreenParams.y);
            for (int c = 0; c < (int)_GuardCount.y; c++)
            {
                float2 a = _GuardCapsule[c].xy * float2(aspect, 1.0);
                float2 b = _GuardCapsule[c].zw * float2(aspect, 1.0);
                float2 q = uv * float2(aspect, 1.0);
                float h = saturate(dot(q - a, b - a) / max(dot(b - a, b - a), 1e-6));
                guard = max(guard, 1.0 - smoothstep(0.048, 0.066, length(q - lerp(a, b, h))));
            }
            if (_GuardCount.x < 0.5) return guard;
            float3 ray = _GuardRay0.xyz + uv.x * _GuardRayX.xyz + uv.y * _GuardRayY.xyz;
            float3 n = AstralUp();
            float down = dot(n, ray);
            if (abs(down) < 1e-5) return guard;
            float t = (_AstralPlane.w - dot(n, _GuardCamera.xyz)) / down;
            if (t <= 0.0) return guard;
            float2 ground = (_GuardCamera.xyz + ray * t).xy; // zemindeki noktanin (x, y) bileseni oyun konumudur
            for (int w = 0; w < (int)_GuardCount.x; w++)
            {
                float2 rel = ground - _GuardWedgeA[w].xy;
                float len = length(rel);
                float off = acos(clamp(dot(rel / max(len, 1e-4), normalize(_GuardWedgeB[w].xy)), -1.0, 1.0)) - _GuardWedgeB[w].z;
                float side = off > 0.0 ? len * sin(min(off, 1.5707963)) : 0.0;
                if (off > 1.5707963) side = len;
                float outside = max(side, max(len - _GuardWedgeA[w].w, _GuardWedgeA[w].z - len));
                guard = max(guard, 1.0 - smoothstep(0.30, 0.50, outside));
            }
            return guard;
        }

        half3 Fetch(float2 uv)
        {
            return SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, saturate(uv), 0).rgb;
        }
        ENDHLSL

        Pass
        {
            Name "AstralGlitch"
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment frag

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);
                float2 uv = IN.texcoord;
                float aspect = _ScreenParams.x / max(1.0, _ScreenParams.y);
                float2 rel = (uv - _GlitchCenter.xy) * float2(aspect, 1.0);
                float r = length(rel) / max(0.01, _GlitchCenter.z);
                half3 source = Fetch(uv);
                if (r >= 1.0 || _GlitchParams.x < 0.002) return half4(source, 1.0);

                float guard = Guard(uv);
                if (guard > 0.995) return half4(source, 1.0);
                float power = _GlitchParams.x * (1.0 - smoothstep(0.55, 1.0, r)) * (1.0 - guard);

                // Kirik cam: acisal dilimler ve iki halka. Her parca goruntuyu kendi kadar, merkezden disari kaydirir.
                float seed = _GlitchParams.y;
                float turns = (atan2(rel.y, rel.x) / 6.2831853 + 0.5) * 11.0 + (AstralNoise(rel * 34.0 + seed) - 0.5) * 0.35;
                float ring = step(0.46 + 0.10 * AstralHash(float2(fmod(floor(turns), 11.0), seed)), r);
                float2 cell = float2(fmod(floor(turns), 11.0), ring);
                float h = AstralHash(cell + seed);
                float2 outward = rel / max(length(rel), 1e-4) / float2(aspect, 1.0);
                float2 shift = outward * ((h - 0.35) * 0.030 * power * _GlitchParams.z);
                // Korunan alandan ornek alinmaz: uyari ya da kahraman kenari baska yere kopyalanmaz.
                float2 suv = uv + shift;
                if (Guard(suv) > 0.01) suv = uv;
                half3 c = Fetch(suv);

                float2 split = outward * (0.0030 * power * _GlitchParams.z);
                half lumC = AstralLuma(c);
                half left = Guard(suv + split) > 0.01 ? 0.0 : max(0.0, AstralLuma(Fetch(suv + split)) - lumC);
                half right = Guard(suv - split) > 0.01 ? 0.0 : max(0.0, AstralLuma(Fetch(suv - split)) - lumC);
                left = left / (1.0 + left);
                right = right / (1.0 + right);
                c += half3(0.62, 0.22, 1.50) * (left * 1.3) + half3(0.04, 1.05, 1.25) * (right * 1.3);

                // Vurgu: yalniz bir kare ters ton, yalniz mercegin icinde. Tek renkten (mor) kurulur ve catlaklardan ONCE
                // uygulanir: kanal kanal ters cevirme mor isigi kirmizi ve yesile donduruyordu.
                half flip = saturate(_GlitchParams.w) * (1.0 - smoothstep(0.55, 1.0, r)) * _GlitchCenter.w;
                c = lerp(c, half3(0.50, 0.42, 0.78) * saturate(0.62 - AstralLuma(c) * 0.9), flip);

                // Guc genis alandan degil, ince kirik cizgilerin parlakligindan gelir (ekran parlamasi ayarina uyar).
                float edge = min(frac(turns), 1.0 - frac(turns)) * length(rel) * 0.57;
                half crack = exp(-edge * 900.0) * smoothstep(0.06, 0.20, r);
                crack = max(crack, exp(-abs(r - 0.5) * 70.0) * step(0.45, h) * 0.8);
                c += lerp(half3(0.95, 0.62, 1.75), half3(0.20, 1.10, 1.40), step(0.62, h)) * (crack * power * 1.5 * _GlitchCenter.w);

                return half4(lerp(c, source, guard), 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            // Gecis 1 T4'tur ve sirasi degismez; kirilma dalgasi sona (gecis 2) eklenir.
            Name "AstralEclipse"
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment frag

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);
                float2 uv = IN.texcoord;
                half3 c = Fetch(uv);
                half amount = saturate(_EclipseParams.x);

                // Kritik kizil maskesi: kirmizinin yesil ve maviye belirgin ustunlugu (mor ve sarap girmez).
                half other = max(c.g, c.b);
                half danger = smoothstep(0.10, 0.30, c.r - other) * smoothstep(1.7, 2.6, c.r / max(other, 0.02));

                half grey = AstralLuma(c);
                half3 cold = grey * half3(0.93, 0.95, 1.04);
                half3 calm = lerp(c, cold, 0.90);
                // Isik kesilir: parlaklar sikistirilir, koyu tonlar ayakta kalir (zemin okunur).
                calm = calm / (1.0 + calm * 2.2);
                calm *= 1.40; // dilim Volume'unun kontrasti ustune biner; zemin ~%10 acikta kalir

                // Arena kenari daha da karanlik; oynanis merkezi okunur kalir.
                float aspect = _ScreenParams.x / max(1.0, _ScreenParams.y);
                float d = length((uv - _EclipseParams.yz) * float2(aspect * 0.75, 1.0));
                calm *= lerp(1.0, 0.50, smoothstep(0.35, 0.95, d));

                c = lerp(c, calm, amount * (1.0 - danger));
                return half4(c, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "AstralBreakWave"
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment frag

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);
                float2 uv = IN.texcoord;
                float aspect = _ScreenParams.x / max(1.0, _ScreenParams.y);
                // Zemindeki daire ekranda yatik elipstir.
                float2 rel = (uv - _BreakCenter.xy) * float2(aspect, 1.0);
                float2 flat = rel * float2(1.0, 1.55);
                float r = length(flat);
                float turns = (atan2(flat.y, flat.x) / 6.2831853 + 0.5) * 34.0;
                float facet = fmod(floor(turns), 34.0);
                float h = AstralHash(float2(facet, _BreakCenter.z));
                float d = r - _BreakWave.x - (h - 0.5) * 0.026;

                // Kirik cam: her parca goruntuyu kendi kadar kaydirir, parca sinirlari keskindir.
                float band = exp(-d * d / (0.020 * 0.020)) * _BreakWave.y;
                float2 outward = rel / max(length(rel), 1e-4);
                float2 shift = outward * (band * (0.004 + 0.014 * h)) / float2(aspect, 1.0);
                float guard = Guard(uv);
                float2 suv = uv - shift * (1.0 - guard);
                if (guard > 0.01 || Guard(suv) > 0.01) suv = uv;
                half3 c = Fetch(suv);

                // Kontrast sikismasi yalniz karartir (carpan <= 1). En buyuk kanal olculur: doygun uyari rengi acik sayilir.
                half peak = max(c.r, max(c.g, c.b));
                half squeeze = lerp(0.62, 1.0, smoothstep(0.02, 0.22, peak));
                c *= lerp(1.0, squeeze, saturate(_BreakWave.z) * (1.0 - guard));

                half rim = exp(-abs(d) * 620.0) * step(0.22, AstralHash(float2(facet, _BreakCenter.z + 5.0)));
                c += half3(0.95, 0.74, 1.45) * (rim * 0.85 * _BreakWave.y * (1.0 - guard));
                return half4(c, 1.0);
            }
            ENDHLSL
        }
    }
}
