#ifndef TEMPOBLADE_ASTRAL_CORE_INCLUDED
#define TEMPOBLADE_ASTRAL_CORE_INCLUDED
// Astral Fracture ortak shader kutuphanesi. Malzeme CBUFFER'lari shader dosyalarindadir; buradaki her sey global.
// Globalleri AstralTempoDriver ve AstralRenderScope yazar. Yazilmamissa hepsi sifirdir ve etkileri kapalidir
// (dilim disindaki sahneler eski goruntusunu korur).

float4 _AstralTempo;      // x kademe 0-3 (yumusak), y yogunluk 0-1, z olay darbesi 0-1, w zaman (sn, olceksiz)
float4 _AstralState;      // x tutulma (T4) 0-1, y T4 kalan sure orani, z catlak yayilimi 0-1, w bos
float4 _AstralWave;       // xyz dalga merkezi (dunya), w yaricap (m; 0 ve alti kapali)
float4 _AstralWaveColor;  // rgb renk, a siddet
float4 _AstralEnergyA;    // ana enerji rengi (mor, T3'te beyaza yakin mor)
float4 _AstralEnergyB;    // ikinci enerji rengi (camgobegi)
float4 _AstralPlane;      // xyz zemin normali, w duzlem uzakligi (dot(n, p) = w). Sifirsa dunya yukarisi.
float4 _AstralCenter;     // xyz arena merkezi, w yarim genislik (m)
float4 _AstralHero;       // xyz kahramanin ayagi (dunya), w isik siddeti (0 = kapali)
float4 _AstralChannel;    // x isigin ulastigi mesafe (0-1), y siddet (0 = kapali), z hareket (+1 disa, -1 geri), w bos
float4 _AstralFogColor;   // rgb sis rengi, a en yuksek ortme (0 = sis kapali)
float4 _AstralFogParams;  // x baslangic (m, merkezden), y 1/aralik, z zeminin altinda baslama (m), w 1/aralik
float4 _AstralUnderColor; // rgb zeminin altindaki sisin rengi, a en yuksek ortme
float4 _AstralEnvParams;  // x yansima siddeti (0 = URP'nin kendi yansimasi), y en yuksek mip, z kenar isigi carpani (0 = 1)

TEXTURECUBE(_AstralEnvCube);
SAMPLER(sampler_AstralEnvCube);

float3 AstralUp()
{
    return dot(_AstralPlane.xyz, _AstralPlane.xyz) > 0.25 ? _AstralPlane.xyz : float3(0.0, 1.0, 0.0);
}

float AstralHeight(float3 positionWS)
{
    return dot(positionWS, AstralUp()) - _AstralPlane.w;
}

// Sahne uzayi (x sag, y yukari, z kameradan uzaga): egik zeminin kendi cercevesi.
float3 AstralToStage(float3 v)
{
    float3 up = AstralUp();
    float3 fwd = cross(float3(1.0, 0.0, 0.0), up);
    return float3(v.x, dot(v, up), dot(v, fwd));
}

float AstralLuma(float3 c)
{
    return dot(c, float3(0.2126, 0.7152, 0.0722));
}

float AstralHash(float2 p)
{
    float3 p3 = frac(float3(p.xyx) * 0.1031);
    p3 += dot(p3, p3.yzx + 33.33);
    return frac((p3.x + p3.y) * p3.z);
}

float2 AstralHash2(float2 p)
{
    float3 p3 = frac(float3(p.xyx) * float3(0.1031, 0.1030, 0.0973));
    p3 += dot(p3, p3.yzx + 33.33);
    return frac((p3.xx + p3.yz) * p3.zy);
}

float AstralNoise(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(AstralHash(i), AstralHash(i + float2(1.0, 0.0)), f.x),
                lerp(AstralHash(i + float2(0.0, 1.0)), AstralHash(i + float2(1.0, 1.0)), f.x), f.y);
}

float AstralFbm(float2 p)
{
    float a = AstralNoise(p) * 0.5;
    a += AstralNoise(p * 2.03 + 17.1) * 0.25;
    a += AstralNoise(p * 4.01 + 5.7) * 0.125;
    return a / 0.875;
}

// T4 (Sessiz Tutulma): cevrenin kendi isigi kesilir. Dilim disinda _AstralState sifirdir, carpan 1'dir.
float AstralGlowGate()
{
    return 1.0 - 0.95 * saturate(_AstralState.x);
}

// Malzemenin kademe isimasi: dort bilesen T0-T3 siddetidir, ara degerler yumusak gecer.
float AstralTierWeight(float4 tiers)
{
    float t = clamp(_AstralTempo.x, 0.0, 3.0);
    float a = lerp(tiers.x, tiers.y, saturate(t));
    a = lerp(a, tiers.z, saturate(t - 1.0));
    return lerp(a, tiers.w, saturate(t - 2.0));
}

#define ASTRAL_WARN_MAX 12
float4 _AstralWarnA[ASTRAL_WARN_MAX]; // oyun konumu xy, ic yaricap, erisim (AstralScreenGuard her kare yazar)
float4 _AstralWarnB[ASTRAL_WARN_MAX]; // yon xy, yarim aci (rad), w agirlik (1 gorunen uyari; biten uyarida 1'den 0'a iner)
float4 _AstralWarnCount;              // x sayi

// Zemindeki noktanin gorunen bir saldiri uyarisina uzakligi: 0 uyarinin icinde ve dibinde, 1 uzakta.
float AstralWarningShade(float3 positionWS)
{
    float shade = 1.0;
    for (int w = 0; w < (int)_AstralWarnCount.x; w++)
    {
        float2 rel = positionWS.xy - _AstralWarnA[w].xy;
        float len = length(rel);
        float off = acos(clamp(dot(rel / max(len, 1e-4), _AstralWarnB[w].xy), -1.0, 1.0)) - _AstralWarnB[w].z;
        float side = off <= 0.0 ? 0.0 : off > 1.5707963 ? len : len * sin(off);
        float outside = max(side, max(len - _AstralWarnA[w].w, _AstralWarnA[w].z - len));
        shade = min(shade, lerp(1.0, smoothstep(0.30, 0.90, outside), _AstralWarnB[w].w)); // pay: Bloom uyariya tasmasin
    }
    return shade;
}

// Tempo Kanali: mesafe 0 kristal, 1 en uzak kanal. Isik _AstralChannel.x'e kadar doludur. vein: cizginin ortasindaki ince
// damar (1 tam orta, 0 kenar): govde cok soluk kalir ki altin metal okunsun, akan isik yalniz damardadir.
// En parlak deger bilerek dusuktur ve uyarilarin altinda tamamen soner. Kirmizi kullanilmaz.
float3 AstralChannelLight(float dist, float arm, float vein, float3 positionWS)
{
    if (_AstralChannel.y < 0.001 || _AstralChannel.x < 0.001) return 0.0;
    float fill = 1.0 - smoothstep(_AstralChannel.x - 0.012, _AstralChannel.x, dist);
    float front = exp(-pow((dist - _AstralChannel.x) / 0.014, 2.0)) * abs(_AstralChannel.z);
    // Durgunken de sinir okunsun: dolu bolumun ucu hafif parlar.
    float tipGlow = fill * exp(-max(0.0, _AstralChannel.x - dist) * 45.0) * step(_AstralChannel.x, 0.999);
    if (fill + front < 0.002) return 0.0;
    float packet = pow(0.5 + 0.5 * sin(dist * 70.0 + arm * 6.2831853 - _AstralTempo.w * 3.0), 12.0);
    // #8B5CF6 (dogrusal 0.258, 0.107, 0.922); T3'te #D1B3FF yonune yalniz hafifce acilir.
    float3 tone = lerp(float3(0.258, 0.107, 0.922), float3(0.36, 0.20, 0.96), saturate(_AstralTempo.x - 2.0));
    float light = fill * (0.02 + vein * (0.62 + 0.75 * packet)) + (front * 0.55 + tipGlow * 0.35) * (0.2 + 0.8 * vein);
    return tone * (light * _AstralChannel.y * AstralGlowGate() * AstralWarningShade(positionWS));
}

float3 AstralEnergy()
{
    return dot(_AstralEnergyA.rgb, 1.0) > 0.001 ? _AstralEnergyA.rgb : float3(0.258, 0.107, 0.922);
}

// Kademe degisiminde ve Perfect Parry'de yerden yayilan dalga halkasi.
float AstralWaveRing(float3 positionWS, float width)
{
    if (_AstralWave.w <= 0.001) return 0.0;
    float d = distance(positionWS, _AstralWave.xyz) - _AstralWave.w;
    float front = exp(-d * d / (width * width));
    float tail = d < 0.0 ? exp(d * 0.9) * 0.35 : 0.0;
    return (front + tail) * _AstralWaveColor.a;
}

float3 AstralDrainFog(float3 fog)
{
    return lerp(fog, AstralLuma(fog).xxx * 0.42, saturate(_AstralState.x));
}

// Uzak kuleler lavanta griye erir, zeminin altinda bosluk sisi dolar. Oynanis alani sisin baslangicinin icindedir.
// x uzaklik sisi, y zeminin altindaki sis.
float2 AstralFogAmount(float3 positionWS)
{
    float3 rel = AstralToStage(positionWS - _AstralCenter.xyz);
    float depth = max(rel.z, abs(rel.x) * 0.72);
    float far = saturate((depth - _AstralFogParams.x) * _AstralFogParams.y);
    float under = saturate((-AstralHeight(positionWS) - _AstralFogParams.z) * _AstralFogParams.w);
    far = far * far * (3.0 - 2.0 * far);
    return float2(far * _AstralFogColor.a, under * _AstralUnderColor.a);
}

float3 AstralApplyFog(float3 color, float3 positionWS)
{
    if (_AstralFogColor.a + _AstralUnderColor.a <= 0.0001) return color;
    float2 f = AstralFogAmount(positionWS);
    color = lerp(color, AstralDrainFog(_AstralUnderColor.rgb), f.y);
    return lerp(color, AstralDrainFog(_AstralFogColor.rgb), f.x);
}
#endif
