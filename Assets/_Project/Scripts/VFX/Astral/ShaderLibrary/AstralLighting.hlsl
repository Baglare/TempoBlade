#ifndef TEMPOBLADE_ASTRAL_LIGHTING_INCLUDED
#define TEMPOBLADE_ASTRAL_LIGHTING_INCLUDED
// URP isik dongusu + hafif basamaklama + kendi cevre kupu. Forward ve Forward+ (kume) ile calisir.
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "Assets/_Project/Scripts/VFX/Astral/ShaderLibrary/AstralCore.hlsl"

struct AstralStyle
{
    half band;          // 0 surekli, 1 iki basamakli dagilim
    half wrap;          // kumas/deri: isigi golge tarafina sarar
    half3 transmission; // yaprak/kumas: arkadan gelen isigin rengi
    half neutralDiffuse; // dagilimda isik renginin griye cekilmesi (zemin notr kalir, mor parlamada yasar)
    half neutralSpec;    // parlamada ve cevre yansimasinda (sicak metal mor isikta pembelesmez)
    half streak;         // islak zemin: parlamanin gorus yonunde uzamasi (egim, 0 kapali)
    half sunSpec;        // yonlu isik parlamasinin payi EKSILTMESI (birikinti boydan boya beyazlamasin)
    half pointSpec;      // nokta isik parlamasinin payi EKSILTMESI (0 tam, 1 yok; islak zeminde sutun yerini alir)
};

AstralStyle AstralDefaultStyle()
{
    AstralStyle s = (AstralStyle)0;
    return s;
}

// Dikey, kirik isik sutunu (05'teki islak iz). Isigin duzlemdeki ayna noktasi bulunur; iz oradan kameraya dogru
// uzanir, enine dar kalir. breakup parcaya gore yanal kayma (normal haritasi), cut ise yatay kopma verir.
half3 AstralLightColumn(float3 positionWS, float3 lightWS, half3 lightColor, half rangeInv, half breakup, half cut)
{
    float3 up = AstralUp();
    float lightH = AstralHeight(lightWS);
    float camH = AstralHeight(_WorldSpaceCameraPos);
    if (lightH < 0.05 || camH < 0.5) return 0.0;
    float3 foot = lightWS - up * lightH;
    float3 toCam = _WorldSpaceCameraPos - up * camH - foot;
    float flat = length(toCam);
    if (flat < 0.5) return 0.0;
    float3 axis = toCam / flat;
    float3 side = cross(up, axis);
    float3 rel = positionWS - up * AstralHeight(positionWS) - foot;
    float along = dot(rel, axis);
    float mirror = flat * lightH / (lightH + camH);       // ayna noktasinin isigin ayagina uzakligi
    float across = dot(rel, side) + breakup * (0.10 + 0.05 * abs(along));
    float width = 0.10 + 0.010 * max(0.0, along);
    // Izin icindeki ince teller: enine sik, boyuna cok seyrek gurultu. Iz yatay bant degil dikey, kirik cizgi olur.
    float strand = AstralNoise(float2(across * 9.0, along * 0.45) + foot.xz * 1.7);
    strand = smoothstep(0.42, 0.72, strand) + 0.9 * exp(-pow(across / (width * 0.22), 2.0));
    float core = exp(-pow(across / width, 2.0)) * strand;
    float halo = exp(-pow(across / (width * 2.4), 2.0)) * 0.05;
    float reach = max(1.1, mirror * 1.15);
    float shape = smoothstep(-0.15, 0.55, along) * exp(-pow(max(0.0, along - mirror * 0.75) / reach, 2.0));
    float fade = saturate(1.0 - dot(rel, rel) * rangeInv);
    half3 tone = lightColor / (1.0 + 0.16 * AstralLuma(lightColor));
    return tone * ((core * cut + halo) * shape * fade * fade);
}

half3 AstralEvalLight(BRDFData brdf, Light light, half3 N, half3 V, AstralStyle style)
{
    half ndl = dot(N, light.direction);
    half diff = saturate((ndl + style.wrap) / (1.0 + style.wrap));
    half stepped = smoothstep(0.03, 0.16, diff) * 0.42 + smoothstep(0.40, 0.58, diff) * 0.58;
    diff = lerp(diff, stepped * saturate(diff * 1.6 + 0.12), style.band);

    half3 radiance = light.color * (light.distanceAttenuation * light.shadowAttenuation);
    half lum = AstralLuma(radiance);
    half3 c = brdf.diffuse * lerp(radiance, lum.xxx, style.neutralDiffuse) * diff;

    // Uzun islak iz: normal, gorus duzleminde yarim vektore dogru sinirli egilir. Parlama ekranda dikey uzar,
    // enine genislemez (islak tastaki mikro dalgalanmanin ucuz karsiligi).
    half3 specN = N;
    half energy = 1.0;
    if (style.streak > 0.001)
    {
        float3 H = normalize(float3(light.direction) + float3(V));
        float3 T = V - N * dot(N, V);
        T = normalize(T + float3(1e-4, 0.0, 0.0));
        float tilt = dot(H, T) / max(0.05, dot(H, N));
        specN = normalize(N + T * clamp(tilt, -style.streak, style.streak));
        energy = 1.0 / (1.0 + style.streak * 3.0 + abs(tilt) * 2.5);
    }
    half3 specLight = lerp(radiance, lum.xxx, style.neutralSpec);
    half3 specular = brdf.specular * DirectBRDFSpecular(brdf, specN, light.direction, V) * specLight
                   * (saturate(dot(specN, light.direction)) * energy);
    // Islak iz yumusak doyar: tonu kalir, duz beyaza patlamaz.
    if (style.streak > 0.001) specular = specular / (1.0 + 0.55 * AstralLuma(specular));
    c += specular;

    half back = pow(saturate(dot(-V, normalize(light.direction + N * 0.35))), 3.0) + 0.25 * saturate(-ndl);
    c += style.transmission * radiance * back;
    return c;
}

half3 AstralEnvironmentSpecular(half3 R, half perceptualRoughness, float3 positionWS, float2 screenUV)
{
    if (_AstralEnvParams.x > 0.0001)
    {
        half mip = perceptualRoughness * (1.7 - 0.7 * perceptualRoughness) * _AstralEnvParams.y;
        half3 c = SAMPLE_TEXTURECUBE_LOD(_AstralEnvCube, sampler_AstralEnvCube, AstralToStage(R), mip).rgb * _AstralEnvParams.x;
        return lerp(c, AstralLuma(c).xxx * 0.45, saturate(_AstralState.x));
    }
    return GlossyEnvironmentReflection(R, positionWS, perceptualRoughness, 1.0h, screenUV);
}

half3 AstralLit(InputData inputData, SurfaceData surface, AstralStyle style)
{
    BRDFData brdf;
    InitializeBRDFData(surface, brdf);
    half4 shadowMask = half4(1, 1, 1, 1);
    AmbientOcclusionFactor ao = CreateAmbientOcclusionFactor(inputData, surface);
    half3 N = inputData.normalWS;
    half3 V = inputData.viewDirectionWS;

    half3 R = reflect(-V, N);
    half fresnel = Pow4(1.0 - saturate(dot(N, V)));
    half3 spec = AstralEnvironmentSpecular(R, brdf.perceptualRoughness, inputData.positionWS, inputData.normalizedScreenSpaceUV);
    spec = lerp(spec, AstralLuma(spec).xxx, style.neutralSpec);
    half3 color = EnvironmentBRDF(brdf, inputData.bakedGI, spec, fresnel) * ao.indirectAmbientOcclusion;

    BRDFData sunBrdf = brdf;
    sunBrdf.specular *= 1.0 - style.sunSpec;
    Light mainLight = GetMainLight(inputData, shadowMask, ao);
    color += AstralEvalLight(sunBrdf, mainLight, N, V, style);

#if defined(_ADDITIONAL_LIGHTS)
    uint pixelLightCount = GetAdditionalLightsCount();
    #if USE_CLUSTER_LIGHT_LOOP
    [loop] for (uint lightIndex = 0; lightIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); lightIndex++)
    {
        CLUSTER_LIGHT_LOOP_SUBTRACTIVE_LIGHT_CHECK
        Light directional = GetAdditionalLight(lightIndex, inputData, shadowMask, ao);
        color += AstralEvalLight(sunBrdf, directional, N, V, style);
    }
    #endif
    LIGHT_LOOP_BEGIN(pixelLightCount)
        Light light = GetAdditionalLight(lightIndex, inputData, shadowMask, ao);
        BRDFData pointBrdf = brdf;
        pointBrdf.specular *= 1.0 - style.pointSpec;
        color += AstralEvalLight(pointBrdf, light, N, V, style);
    LIGHT_LOOP_END
#endif
    return color + surface.emission;
}

// T3 yirtigi: gok kirik bir pencere gibi davranir. Arkadan beyaza yakin mor isik gelir ve zemine egik, keskin
// kenarli isik levhalari duser; karsidan zayif camgobegi vurgu yuzeyleri ayirir. T1 ve altinda, bir de T4'te kapalidir.
half3 AstralRiftLight(half3 albedo, float3 N, float3 positionWS, half pattern)
{
    half open = smoothstep(2.1, 2.95, _AstralTempo.x); // T2 ince yarik, T3 genis levha
    half strength = (0.45 * smoothstep(1.3, 1.95, _AstralTempo.x) * pattern * (1.0 - open) + open) * (1.0 - saturate(_AstralState.x));
    if (strength <= 0.001) return 0.0;
    float3 n = AstralToStage(N);
    float3 p = AstralToStage(positionWS - _AstralCenter.xyz);
    half back = saturate(dot(n, normalize(float3(-0.25, 0.70, 0.66))));
    half counter = saturate(dot(n, normalize(float3(0.80, 0.25, -0.55))));
    float u = p.x * 0.94 + p.z * 0.34;
    float v = p.z * 0.94 - p.x * 0.34;
    half pane = smoothstep(lerp(0.83, 0.71, open), lerp(0.85, 0.74, open), AstralNoise(float2(u * 0.62 + 3.1, v * 0.075 - _AstralTempo.w * 0.03)));
    half lit = lerp(0.50, 1.15 * pane, pattern); // zemin levha disinda karanlik kalir: karsitlik levhadan gelir
    return albedo * strength * (half3(0.74, 0.55, 1.0) * (back * lit) + half3(0.08, 0.62, 0.70) * (counter * lerp(0.75, 0.22, pattern)));
}

// T0 sessizdir: zemin ve cevre rengini yitirir, T1'de uyanir. Dilim disinda (_AstralCenter sifir) etkisizdir.
half3 AstralTierColor(half3 color, half amount)
{
    half quiet = _AstralCenter.w >= 1.0 ? (1.0 - saturate(_AstralTempo.x)) * 0.62 * amount : 0.0;
    return lerp(color, AstralLuma(color).xxx * half3(0.97, 0.99, 1.06), quiet);
}

// Oynanis alaninin disi ve yuksek mimari: sisin onunde okunan dolgu. Doygun renk (kizil yaprak, sancak) notr isik
// alir ve daha cok acilir, gri tas lavantaya doner. Oynanis zemini etkilenmez.
half3 AstralDepthFill(half3 albedo, float3 N, float3 positionWS)
{
    if (_AstralCenter.w < 1.0) return 0.0;
    float3 p = AstralToStage(positionWS - _AstralCenter.xyz);
    half edge = smoothstep(0.80, 1.10, max(abs(p.x), abs(p.z)) / _AstralCenter.w);
    half tall = 0.45 * smoothstep(0.25, 1.6, p.y);
    half mx = max(albedo.r, max(albedo.g, albedo.b));
    half mn = min(albedo.r, min(albedo.g, albedo.b));
    half vivid = smoothstep(0.35, 0.75, (mx - mn) / max(mx, 0.01));
    half3 tint = lerp(half3(0.66, 0.60, 0.84), half3(1.0, 0.95, 0.97), vivid);
    half facing = 0.55 + 0.45 * saturate(AstralToStage(N).y);
    return albedo * tint * (max(edge, tall) * facing * lerp(0.55, 1.25, vivid) * AstralGlowGate());
}

// Okunurluk cizgisi (Art Bible 2.2): siluet her kademede zeminden kenar isigiyla ayrilir.
half3 AstralRim(half3 N, half3 V, half3 rimColor, half power)
{
    half f = pow(1.0 - saturate(dot(N, V)), max(0.5, power));
    half top = saturate(dot(N, AstralUp()) * 0.55 + 0.55);
    half scale = _AstralEnvParams.z > 0.0 ? _AstralEnvParams.z * (1.0 + 0.55 * saturate(_AstralTempo.y)) : 1.0;
    return rimColor * (f * top * scale);
}

InputData AstralInputData(float4 positionCS, float3 positionWS, float3 normalWS)
{
    InputData d = (InputData)0;
    d.positionWS = positionWS;
    d.positionCS = positionCS;
    d.normalWS = normalWS;
    d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(positionWS);
    d.shadowCoord = TransformWorldToShadowCoord(positionWS);
    d.bakedGI = SampleSH(normalWS);
    d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(positionCS);
    d.shadowMask = half4(1, 1, 1, 1);
    return d;
}

// Teget uzayi normalinden dunya normali. Teget yoksa (sifir) kose normaline duser.
float3 AstralNormalWS(half3 normalTS, float3 normalWS, float4 tangentWS)
{
    float3 n = normalize(normalWS);
    if (dot(tangentWS.xyz, tangentWS.xyz) < 0.01) return n;
    float3 t = normalize(tangentWS.xyz);
    float3 b = cross(n, t) * tangentWS.w;
    return normalize(normalTS.x * t + normalTS.y * b + normalTS.z * n);
}

// Ekran turevleriyle pariltiyi bastirir: kucuk ekran boyutunda normal haritasi titremez.
half AstralSpecularAA(half smoothness, float3 normalWS)
{
    float3 dx = ddx(normalWS);
    float3 dy = ddy(normalWS);
    float variance = 0.35 * (dot(dx, dx) + dot(dy, dy));
    float perceptual = 1.0 - smoothness;
    float rough = perceptual * perceptual;
    return 1.0 - sqrt(sqrt(saturate(rough * rough + min(variance, 0.2))));
}
#endif
