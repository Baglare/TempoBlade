#if UNITY_EDITOR || DEVELOPMENT_BUILD || TB_SMOKE
using UnityEngine;

/// <summary>
/// Klibin gorsel darbe karesi ile mekanik temas aninin karsilastirmasi (K49 yontemiyle ayni bagintilar, oynamadan hesap).
///
/// Kahraman (PlayerCombat + HeroAnimatorDriver):
///   hazirlik      = max(0, adim.windupTime * stats.windupMultiplier) + (DashStrike ? adim.dashDuration : stats.impactLead)
///   mekanik temas = hazirlik + max(0,02, sweepDuration) / 2            (PlayerCombat.BeginActionFacing currentImpactTime)
///   hedef         = clamp(mekanik, 0,04, durus katmani ? 0,7 : 0,4)
///   oynatma hizi  = clamp(klip * impactNormalized / hedef * max(0,1, giris.speed), 0,75, 8)
///   gorsel darbe  = klip * impactNormalized / oynatma hizi
/// Dusman (EnemyAnimatorDriver): darbe uyari bitisine hizalanir; uyari suresi (until) verilir:
///   oynatma hizi  = clamp(klip * (impactNormalized - start) / until * max(0,1, giris.speed), 0,35, 4)
///   gorsel darbe  = klip * (impactNormalized - start) / oynatma hizi,  mekanik temas = until
/// Sapma = gorsel - mekanik (+: gorsel gec). Gercek oyunda ActionResolver tamponu ve hiz sinirlari disinda bir sey
/// eklemez; olculmus deger icin K49 senaryosu (-tbTemas) kullanilir.
/// </summary>
public static class DevContactTiming
{
    public struct Result
    {
        public bool ok;
        public string why;
        public float clipLength, impactNormalized, startNormalized, entrySpeed;
        public float prep, mechanical, target, playbackSpeed, visual, deviation;
        public bool clampLow, clampHigh;
        public int visualFrame;       // klipteki darbe karesi
        public int mechanicalFrame;   // mekanik temas aninda klipte oynayan kare (oyun hiziyla)
        public float mechanicalNormalized;
    }

    public const float DefaultSweep = 0.14f; // PlayerCombat.sweepDuration alan varsayilani

    public static Result Hero(AttackAnimationEntry e, WeaponSO weapon, int comboStep, float sweepDuration, bool stanceLayer)
    {
        var r = new Result();
        if (e == null || e.clip == null) { r.why = "Saldırı girdisi yok."; return r; }
        if (weapon == null) { r.why = "Silah verisi seç."; return r; }
        WeaponResolvedStats stats = WeaponUpgradeResolver.Resolve(weapon, 0, null);
        ComboStepData[] steps = weapon.comboSteps;
        if (steps == null || steps.Length == 0) steps = WeaponComboDefaults.For(stats.weaponType); // cogu silah varsayilan diziyi kullanir
        ComboStepData step = steps != null && steps.Length > 0 ? steps[Mathf.Clamp(comboStep, 0, steps.Length - 1)] : null;
        bool dash = step != null && step.type == ComboStepType.DashStrike;
        float windup = step != null ? Mathf.Max(0f, step.windupTime * stats.windupMultiplier) : 0f;
        r.prep = windup + (dash ? Mathf.Max(0f, step.dashDuration) : stats.impactLead);
        // Oyunun bildirdigi temas ani (PlayerCombat ile ayni formul; K49 2026-12-14)
        r.mechanical = WeaponContactTiming.ExpectedContact(r.prep, Mathf.Max(0.02f, sweepDuration), Mathf.Max(10f, stats.arcDegrees), dash);
        Fill(ref r, e);
        float impactAtNormal = r.clipLength * r.impactNormalized;
        r.target = Mathf.Clamp(r.mechanical, 0.04f, stanceLayer ? 0.7f : 0.4f);
        float raw = impactAtNormal / r.target * Mathf.Max(0.1f, r.entrySpeed);
        r.playbackSpeed = Mathf.Clamp(raw, 0.75f, 8f);
        r.clampLow = raw < 0.75f;
        r.clampHigh = raw > 8f;
        r.visual = impactAtNormal / r.playbackSpeed;
        Finish(ref r, 0f);
        return r;
    }

    public static Result Enemy(AttackAnimationEntry e, float telegraphSeconds)
    {
        var r = new Result();
        if (e == null || e.clip == null) { r.why = "Saldırı girdisi yok."; return r; }
        if (telegraphSeconds <= 0.01f) { r.why = "Uyarı süresi gir."; return r; }
        Fill(ref r, e);
        float start = Mathf.Clamp(r.startNormalized, 0f, r.impactNormalized * 0.9f);
        r.startNormalized = start;
        r.prep = telegraphSeconds;
        r.mechanical = telegraphSeconds;
        r.target = telegraphSeconds;
        float span = r.clipLength * (r.impactNormalized - start);
        float raw = span / telegraphSeconds * Mathf.Max(0.1f, r.entrySpeed);
        r.playbackSpeed = Mathf.Clamp(raw, 0.35f, 4f);
        r.clampLow = raw < 0.35f;
        r.clampHigh = raw > 4f;
        r.visual = span / r.playbackSpeed;
        Finish(ref r, start);
        return r;
    }

    private static void Fill(ref Result r, AttackAnimationEntry e)
    {
        r.clipLength = e.clip.length;
        r.impactNormalized = e.impactNormalized;
        r.startNormalized = e.startNormalized;
        r.entrySpeed = e.speed;
    }

    private static void Finish(ref Result r, float startNormalized)
    {
        r.deviation = r.visual - r.mechanical;
        r.ok = true;
        r.why = "";
        r.mechanicalNormalized = startNormalized + r.mechanical * r.playbackSpeed / Mathf.Max(0.0001f, r.clipLength);
    }

    /// <summary>Kare numaralari klibin kare hizina gore (oynatici bunu bilir).</summary>
    public static void Frames(ref Result r, float frameRate)
    {
        float fr = frameRate > 0f ? frameRate : 30f;
        r.visualFrame = Mathf.RoundToInt(r.impactNormalized * r.clipLength * fr);
        r.mechanicalFrame = Mathf.RoundToInt(r.mechanicalNormalized * r.clipLength * fr);
    }
}
#endif
