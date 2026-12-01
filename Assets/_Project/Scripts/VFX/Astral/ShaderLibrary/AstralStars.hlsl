#ifndef TEMPOBLADE_ASTRAL_STARS_INCLUDED
#define TEMPOBLADE_ASTRAL_STARS_INCLUDED
// Dokusuz yildiz alani. AstralCore.hlsl'den sonra dahil edilir. Boslugun kendisi isimaz; yalniz yildiz noktalari vardir.

half3 AstralStarLayer(float2 p, float threshold, float size, float twinkle)
{
    float2 cell = floor(p);
    float2 f = frac(p) - 0.5;
    float2 h = AstralHash2(cell);
    float present = step(threshold, h.x);
    float2 offset = (AstralHash2(cell + 31.7) - 0.5) * 0.7;
    float d = length(f - offset);
    float core = smoothstep(size, 0.0, d);
    float blink = 1.0 - twinkle * (0.5 + 0.5 * sin(_AstralTempo.w * (1.0 + h.y * 2.0) + h.y * 40.0));
    half3 tint = lerp(half3(0.80, 0.78, 1.0), half3(0.62, 0.90, 1.0), h.y);
    return tint * (core * core * present * blink * (0.4 + h.y));
}

half3 AstralStarfield(float2 p, float parallax)
{
    half3 c = AstralStarLayer(p * 2.2, 0.72, 0.10, 0.35) * 1.5;
    c += AstralStarLayer(p * 4.6 * parallax + 13.1, 0.66, 0.11, 0.25) * 0.8;
    c += AstralStarLayer(p * 9.5 * parallax + 47.3, 0.60, 0.14, 0.0) * 0.35;
    float dust = AstralFbm(p * 0.7 + 3.0);
    c += half3(0.030, 0.020, 0.070) * smoothstep(0.45, 0.85, dust);
    return c;
}
#endif
