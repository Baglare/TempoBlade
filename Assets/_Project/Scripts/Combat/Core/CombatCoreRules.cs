using System;

/// <summary>
/// Dovus omurgasinin butun sayilari (Docs/design/skill-tree-ve-combat-overhaul-v1.1.md, bolum 7-9 ve 12).
/// Saf veri: UnityEngine'e bagli degil, konsol denemesinde dogrudan kurulur. Oyunda CombatCoreRulesSO sarar;
/// asset yoksa buradaki kod varsayilanlari gecerlidir. Belgedeki ornek sayilar baslangic degeridir, oynanarak ayarlanir.
/// </summary>
[Serializable]
public class ActionRules
{
    // --- Baglam (belge 7.3) ---
    /// <summary>Baglayici bir eylem (saldiri, Dash, sendeleme) bittikten bu kadar sn sonra karakter "Odaklanmis" sayilir.</summary>
    public float focusSettleSeconds = 0.45f;

    public float focusedStartMultiplier = 0.75f;
    public float focusedCooldownMultiplier = 0.8f;
    public float transitionStartMultiplier = 1.4f;
    public float transitionCooldownMultiplier = 1.2f;
    public float combinedStartMultiplier = 1.0f;
    public float combinedCooldownMultiplier = 1.6f;

    // --- Taban sureler (silah/eylem verisi yoksa) ---
    public float parryStartup = 0.10f;
    public float parryCooldown = 1.2f;
    public float dashCooldown = 0.45f;
    public float bloodAcceptStartup = 0.08f;
    public float bloodAcceptCooldown = 0.55f;
    /// <summary>Temel Dash'in dokunulmazlik penceresi (sn). Form/perk pencereleri bununla toplanmaz, en buyugu gecerlidir.</summary>
    public float dashInvulnerabilitySeconds = 0.12f;
    /// <summary>Dash hareketi bittikten sonraki kisa toparlanma (sn).</summary>
    public float dashRecovery = 0.06f;
    /// <summary>Parry penceresi kapandiktan sonraki toparlanma (sn).</summary>
    public float parryRecovery = 0.08f;
    /// <summary>Kanli Kabul penceresi kapandiktan sonraki toparlanma (sn).</summary>
    public float bloodAcceptRecovery = 0.08f;
    /// <summary>Birlesik (Dash sirasinda) saldirinin toparlanma carpani (belge 7.4: daha uzun recovery).</summary>
    public float combinedAttackRecoveryMultiplier = 1.35f;
    /// <summary>Saldiri toparlanmasinin turetilmis alt degeri (sn): ritim formulu bunun altina inmez.</summary>
    public float minAttackRecovery = 0.12f;

    // --- Girdi tamponu ---
    public float inputBufferSeconds = 0.18f;

    // --- Gecis pencereleri (0..1, evrenin orani) ---
    /// <summary>Hazirlik evresinin bu oranina kadar Dash/Parry ile saldiridan vazgecilebilir; sonrasi taahhut.</summary>
    public float windupCancelUntil01 = 0.35f;
    /// <summary>Toparlanmanin bu oranindan sonra Dash'e gecilebilir.</summary>
    public float recoveryToDashFrom01 = 0.45f;
    /// <summary>Toparlanmanin bu oranindan sonra Parry / Kanli Kabul'e gecilebilir.</summary>
    public float recoveryToDefenseFrom01 = 0.55f;
    /// <summary>Toparlanmanin bu oranindan sonra bir sonraki saldiriya (kombo) gecilebilir.</summary>
    public float recoveryToAttackFrom01 = 0.6f;

    // --- Alt sinirlar (belge 12: sinirsiz cooldown/recovery yok) ---
    /// <summary>Hicbir etki toparlanmayi taban suresinin bu oraninin altina indiremez.</summary>
    public float minRecovery01 = 0.35f;
    /// <summary>Hicbir etki hazirligi taban suresinin bu oraninin altina indiremez (okunabilirlik).</summary>
    public float minWindup01 = 0.6f;
    /// <summary>Bir bekleme suresi, indirim ve iadelerle baslangic suresinin bu oraninin altina inemez.</summary>
    public float minCooldown01 = 0.3f;
    /// <summary>Tek bir bekleme suresine en cok bu kadar iade/indirim uygulanir.</summary>
    public int maxRefundsPerCooldown = 2;

    public float StartMultiplier(ActionContext c)
    {
        switch (c)
        {
            case ActionContext.Focused: return focusedStartMultiplier;
            case ActionContext.Transition: return transitionStartMultiplier;
            case ActionContext.Combined: return combinedStartMultiplier;
            default: return 1f;
        }
    }

    public float CooldownMultiplier(ActionContext c)
    {
        switch (c)
        {
            case ActionContext.Focused: return focusedCooldownMultiplier;
            case ActionContext.Transition: return transitionCooldownMultiplier;
            case ActionContext.Combined: return combinedCooldownMultiplier;
            default: return 1f;
        }
    }
}

[Serializable]
public class TempoEconomyRules
{
    // --- Savunma Butcesi (belge 8.2) ---
    public float defenseBudget = 24f;
    /// <summary>Ardisik savunma odullerinin carpani: +12/+8/+4/+0 ornegi icin 1, 2/3, 1/3, 0.</summary>
    public float[] defenseStepFactors = { 1f, 0.6667f, 0.3333f, 0f };
    /// <summary>Ilerleme degeri (1 = normal bir dusmanin tum cani kadar is) basina yenilenen butce.</summary>
    public float refillPerProgress = 24f;
    /// <summary>Tek bir ilerleme olayinin yenileyebilecegi en buyuk butce.</summary>
    public float maxRefillPerEvent = 10f;
    /// <summary>Bu kadar butce yenilenince ardisik savunma basamagi bir geri gelir.</summary>
    public float refillPerStepBack = 8f;

    // Ilerleme agirliklari
    public float progressGuardBreak = 0.35f;
    public float progressBalanceBreak = 0.25f;
    public float progressKill = 0.3f;
    /// <summary>Ayni dusmanda tekrarlanan gard kirma: deger / (1 + tekrar * bu).</summary>
    public float repeatBreakFalloff = 1f;

    // --- Alacak (asistan onerisi; kapatilabilir) ---
    public bool alacakEnabled = true;
    /// <summary>Butce yuzunden verilemeyen savunma Tempo'sunun alacaga yazilan orani.</summary>
    public float alacakRate = 0.5f;
    public float alacakCap = 12f;
    /// <summary>Yenilenen her butce puani basina tahsil edilen alacak.</summary>
    public float alacakPayoutPerRefill = 1f;

    // --- Savunma taban kazanclari ---
    public float gainParry = 6f;
    public float gainPerfectParry = 12f;
    public float gainDodge = 5f;
    public float gainLastMomentDodge = 9f;
    public float gainClash = 10f;
    public float gainBloodAccept = 8f;

    // --- Karsilik Gucu (belge 8.4) ---
    public float counterCap = 1.5f;
    public float counterParry = 0.10f;
    public float counterPerfectParry = 0.20f;
    public float counterDodge = 0.15f;
    public float counterLastMomentDodge = 0.30f;
    public float counterClash = 0.40f;
    public float counterBloodAccept = 0.25f;
    /// <summary>Ayni savunma turu ust uste gelirse kazanc her tekrarda bununla carpilir.</summary>
    public float counterRepeatFalloff = 0.5f;
    public float counterDecayDelay = 4f;
    public float counterDecayPerSecond = 0.1f;
    public float counterLossOnLightHit = 0.1f;
    public float counterLossOnHeavyHit = 0.3f;

    // --- Baglamsal dusus (belge 8.3): TempoManager'in dusus hizina carpan ---
    public float decayActiveSuccess = 0f;
    public float decayReadingThreat = 0.35f;
    public float decayRecoveryOrRest = 0.1f;
    public float decayPassive = 1f;
    public float decayFleeing = 1.5f;
    public float activeSuccessHold = 1.5f;
    public float passiveAfterSeconds = 3f;
}

[Serializable]
public class ClashRules
{
    // Oran = oyuncu gucu / dusman gucu (belge 7.5)
    public float overwhelmAt = 1.5f;
    public float winAbove = 1.15f;
    public float evenFrom = 0.85f;
    /// <summary>Zamanlama kalitesi 0..1; guce carpan olarak 1 - x .. 1 + x araliginda etki eder.</summary>
    public float timingSwing = 0.2f;
    public float[] tempoTierPower = { 1f, 1.05f, 1.12f, 1.2f, 1.3f };
    public float accentPower = 1.25f;
    public float heavyAttackPower = 1.3f;
    public float lightAttackPower = 0.85f;
}

[Serializable]
public class ImpactRules
{
    // Siddet esikleri (0..1)
    public float normalFrom = 0.2f;
    public float heavyFrom = 0.5f;
    public float specialFrom = 0.78f;

    // Vurus duraklamasi araliklari, ms (belge 9.1)
    public float lightMinMs = 15f, lightMaxMs = 30f;
    public float normalMinMs = 30f, normalMaxMs = 50f;
    public float heavyMinMs = 50f, heavyMaxMs = 80f;
    public float specialMinMs = 70f, specialMaxMs = 120f;
    public float executionMinMs = 100f, executionMaxMs = 150f;

    /// <summary>Siradan guclu darbede toplam gercek zaman kesintisi ust siniri (ms).</summary>
    public float maxOrdinaryRealMs = 400f;
    /// <summary>Iki yavas cekim arasinda en az bu kadar gercek sn.</summary>
    public float slowMotionMinInterval = 1.2f;
    /// <summary>Tek saldirinin cok hedefli/cok isabetli duraklama sayisi siniri.</summary>
    public int maxHitstopsPerAttack = 2;
    public float slowMotionScale = 0.35f;
    public float slowMotionRealSeconds = 0.18f;

    // ----- F4: ImpactDirector (zaman, kamera). Eklemeli; kodda varsayilan, kural asset'inden duzenlenir -----
    /// <summary>Dunya duraklamasinda zaman olcegi (neredeyse donuk; 0 olmaz).</summary>
    public float hitstopScale = 0.04f;
    /// <summary>Iki dunya-geneli duraklama arasi en az gercek sn (Infaz haric); arkasindan gelen yerel donmaya duser.</summary>
    public float worldStopMinInterval = 0.09f;
    /// <summary>Infaz yavas cekimi gercek suresi (sn). Nadir olay: siradan tavana tabi degil.</summary>
    public float executionSlowSeconds = 0.35f;
    /// <summary>Sarsinti gucu (Cinemachine gurultu genligi) siddet 1'de.</summary>
    public float shakeMax = 6.5f;
    public float shakeSecondsMin = 0.12f, shakeSecondsMax = 0.3f;
    /// <summary>Darbe yonunde kamera tepmesinin tepe kaymasi (oyun birimi), siddet 1'de.</summary>
    public float impulsePeak = 0.3f;
    public float impulseStiffness = 220f, impulseDamping = 18f, impulseMaxOffset = 0.5f;
    /// <summary>Ortografik boyutun en cok kac oraninda kuculecegi (zoom), siddet 1'de.</summary>
    public float zoomMaxIn = 0.08f;
    /// <summary>Zoom darbe aninda tutulur (sn, gercek); girme ve cikma hizlari (1/sn).</summary>
    public float zoomHoldSeconds = 0.1f, zoomInRate = 30f, zoomOutRate = 7f;
    /// <summary>Zoom'da tehdit sahipleri ve oyuncu kadrajin bu orani icinde kalmali (0..1).</summary>
    public float visibleMargin = 0.72f;
    /// <summary>Derinlik kamerasinda gorunen zemin ana kameradan dar sayilir (guvenli tarafta kalmak icin).</summary>
    public float depthViewScale = 0.8f;
    /// <summary>Zoom hesabinda dikkate alinacak tehdit ufku (sn).</summary>
    public float threatHorizon = 2.5f;
}

/// <summary>Uc kural kumesi bir arada; oyunda CombatCore.Rules ile okunur.</summary>
[Serializable]
public class CombatCoreRules
{
    public ActionRules action = new ActionRules();
    public TempoEconomyRules tempo = new TempoEconomyRules();
    public ClashRules clash = new ClashRules();
    public ImpactRules impact = new ImpactRules();
}
