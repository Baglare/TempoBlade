using System;

/// <summary>
/// V3 hareket durumu (tasarim 5): serbest (hizli WASD), kontrollu (Gard, saldiri hazirligi / takibi / toparlanmasi),
/// taahhutlu (saldirinin taahhut ve darbe evresi, Dash hareketi). El ve Hareket seritlerinin alt evresinden turetilir
/// (PlayerMotionRules.MoveState); ayri bir zamanlayici tutulmaz.
/// </summary>
public enum PlayerMoveState
{
    Free = 0,
    Controlled = 1,
    Committed = 2,
}

/// <summary>
/// Saldiri yurumesi (tasarim 5 "Saldiri yurumesi ayri hareket profilidir"): saldirinin kendi yer degistirmesi. Mesafe
/// saldiri yonunde (negatif = silaha ozgu kontrollu geri cekilme), sure sn, baslangic hazirligin orani (0 = saldiri basi,
/// 1 = darbe ani; taahhutten once baslamaz), yanal aci saldiri yonune gore derece (+ = saat yonunun tersi). Iskada da
/// tamamlanir, duvar ve govdede durur (PlayerController). Sayilar asistan varsayimidir (combat-v3-teknik-plan.md bolum 3).
/// </summary>
[Serializable]
public struct AttackStepProfile
{
    public float distance;
    public float duration;
    public float startAt01;
    public float lateralDegrees;

    public static AttackStepProfile Of(float distance, float duration, float startAt01 = 0.35f, float lateralDegrees = 0f)
    {
        return new AttackStepProfile { distance = distance, duration = duration, startAt01 = startAt01, lateralDegrees = lateralDegrees };
    }

    /// <summary>Gercek bir yer degistirme var mi (mesafe ve sure sifir degil).</summary>
    public bool HasMotion { get { return Math.Abs(distance) > 0.001f && duration > 0f; } }

    /// <summary>Yer degistirme yonu: saldiri yonu yanal aci kadar dondurulur (birim vektor).</summary>
    public void Direction(float aimX, float aimY, out float x, out float y)
    {
        if (!DefenseSector.Normalize(aimX, aimY, out float ax, out float ay)) { ax = 1f; ay = 0f; }
        double rad = lateralDegrees * Math.PI / 180.0;
        float c = (float)Math.Cos(rad), s = (float)Math.Sin(rad);
        x = ax * c - ay * s;
        y = ax * s + ay * c;
    }
}

/// <summary>
/// Silah hareket ve taahhut profili (tasarim 9 hareket sutunu): kombo adimi basina saldiri yurumesi, Dash+saldiri hucum
/// adimi ve hazirlikta donus hizinin carpani. Tur varsayilani WeaponMotionArchetypes'tadir (WeaponArchetypeDefaults esler);
/// bireysel silah WeaponSO.motionProfileV3 ile (overrideDefaultProfile) ezebilir, kombo adimi ComboStepData.motionV3 ile.
/// </summary>
[Serializable]
public class WeaponMotionProfile
{
    public bool overrideDefaultProfile = false;
    public string profileName = "";
    /// <summary>Kombo adimi sirasiyla; adim sayisi fazlaysa son eleman tekrar eder.</summary>
    public AttackStepProfile[] steps = new AttackStepProfile[0];
    /// <summary>Dash+saldiri (birlesik) hucum adimi: Dash'in kalan hareketi bu adima donusur.</summary>
    public AttackStepProfile dashAttack;
    /// <summary>Hazirlikta donus hizi carpani (ActionRules.attackTurnPrepDegreesPerSecond ile); 0 = 1.</summary>
    public float prepTurnMultiplier = 1f;

    /// <summary>Profil kullanilabilir mi (en az bir adim).</summary>
    public bool IsUsable { get { return steps != null && steps.Length > 0; } }

    /// <summary>Kombo adimi indeksinin saldiri yurumesi; indeks diziyi asarsa son eleman, dizi bossa hareketsiz.</summary>
    public AttackStepProfile StepAt(int index)
    {
        if (steps == null || steps.Length == 0) return default(AttackStepProfile);
        if (index < 0) index = 0;
        return steps[index < steps.Length ? index : steps.Length - 1];
    }

    /// <summary>Hazirlikta en buyuk donus hizi (derece/sn).</summary>
    public float PrepTurnDegreesPerSecond(ActionRules rules)
    {
        float baseRate = rules != null ? rules.attackTurnPrepDegreesPerSecond : 540f;
        float m = prepTurnMultiplier > 0f ? prepTurnMultiplier : 1f;
        return baseRate * m;
    }

    public static WeaponMotionProfile Of(string name, float prepTurnMultiplier, AttackStepProfile dashAttack, params AttackStepProfile[] steps)
    {
        return new WeaponMotionProfile { profileName = name, prepTurnMultiplier = prepTurnMultiplier, dashAttack = dashAttack, steps = steps };
    }
}

/// <summary>
/// Sekiz silah turunun (ve Iblis Eli) hareket profilleri (tasarim 9 tablosu, hareket sutunu). Kilic adimlari plan bolum 3
/// tablosundan (0.45 / 0.45 / 0.75 ileri); digerleri asistan varsayimidir, oynanarak ayarlanir. WeaponArchetypeDefaults
/// silah turunu bunlara esler; her cagri yeni kopya verir (paylasilan veri degistirilemez).
/// </summary>
public static class WeaponMotionArchetypes
{
    /// <summary>Kilic - denge: kisa ileri adim, bitiriste daha uzun.</summary>
    public static WeaponMotionProfile Sword()
    {
        return WeaponMotionProfile.Of("Kisa Ileri Adim", 1f, AttackStepProfile.Of(1.10f, 0.14f, 0f),
            AttackStepProfile.Of(0.45f, 0.10f, 0.35f),
            AttackStepProfile.Of(0.45f, 0.10f, 0.35f),
            AttackStepProfile.Of(0.75f, 0.14f, 0.40f));
    }

    /// <summary>Cift Hancer - firsat: cevik kisa yan adimlar ve ozel geri adim (kontrollu geri cekilme saldirisi).</summary>
    public static WeaponMotionProfile DualDaggers()
    {
        return WeaponMotionProfile.Of("Cevik Yan Adim", 1.15f, AttackStepProfile.Of(1.30f, 0.12f, 0f),
            AttackStepProfile.Of(0.30f, 0.08f, 0.35f, 25f),
            AttackStepProfile.Of(0.30f, 0.08f, 0.35f, -25f),
            AttackStepProfile.Of(-0.35f, 0.10f, 0.35f),
            AttackStepProfile.Of(0.50f, 0.10f, 0.35f));
    }

    /// <summary>Katana - hassasiyet: yonlu ilerleme (capraz), kin cekisi hucumu uzun.</summary>
    public static WeaponMotionProfile Katana()
    {
        return WeaponMotionProfile.Of("Yonlu Ilerleme", 0.9f, AttackStepProfile.Of(1.60f, 0.14f, 0f),
            AttackStepProfile.Of(0.50f, 0.10f, 0.35f, -12f),
            AttackStepProfile.Of(0.50f, 0.10f, 0.35f, 12f),
            AttackStepProfile.Of(0.90f, 0.13f, 0.40f));
    }

    /// <summary>Buyuk Kilic - hukumranlik: agir ileri adim, yavas donus.</summary>
    public static WeaponMotionProfile Greatsword()
    {
        return WeaponMotionProfile.Of("Agir Ileri Adim", 0.55f, AttackStepProfile.Of(1.00f, 0.18f, 0f),
            AttackStepProfile.Of(0.60f, 0.16f, 0.50f),
            AttackStepProfile.Of(0.95f, 0.20f, 0.55f));
    }

    /// <summary>Tirpan - alan: yanal kavis (sag/sol), daire savurusunda kisa adim.</summary>
    public static WeaponMotionProfile Scythe()
    {
        return WeaponMotionProfile.Of("Yanal Kavis", 0.8f, AttackStepProfile.Of(1.10f, 0.16f, 0f, 30f),
            AttackStepProfile.Of(0.45f, 0.14f, 0.40f, 40f),
            AttackStepProfile.Of(0.45f, 0.14f, 0.40f, -40f),
            AttackStepProfile.Of(0.30f, 0.16f, 0.45f));
    }

    /// <summary>Mizrak - mesafe: saplama hamlesi, dar donus, uzun hucum.</summary>
    public static WeaponMotionProfile Spear()
    {
        return WeaponMotionProfile.Of("Saplama Hamlesi", 0.65f, AttackStepProfile.Of(1.50f, 0.14f, 0f),
            AttackStepProfile.Of(0.55f, 0.09f, 0.40f),
            AttackStepProfile.Of(0.55f, 0.09f, 0.40f),
            AttackStepProfile.Of(0.85f, 0.12f, 0.45f));
    }

    /// <summary>Savas Cekici - yikim: kisa agir adim, en yavas donus.</summary>
    public static WeaponMotionProfile WarHammer()
    {
        return WeaponMotionProfile.Of("Agir Darbe Adimi", 0.5f, AttackStepProfile.Of(0.80f, 0.18f, 0f),
            AttackStepProfile.Of(0.40f, 0.16f, 0.55f),
            AttackStepProfile.Of(0.70f, 0.20f, 0.60f));
    }

    /// <summary>Cift Kilic - akis: cok yonlu kisa gecisler.</summary>
    public static WeaponMotionProfile DualSwords()
    {
        return WeaponMotionProfile.Of("Cok Yonlu Gecis", 1.1f, AttackStepProfile.Of(1.25f, 0.12f, 0f),
            AttackStepProfile.Of(0.35f, 0.08f, 0.35f, 20f),
            AttackStepProfile.Of(0.35f, 0.08f, 0.35f, -20f),
            AttackStepProfile.Of(0.40f, 0.09f, 0.35f),
            AttackStepProfile.Of(0.50f, 0.10f, 0.35f));
    }

    /// <summary>Iblis Eli (form silahi): kilica yakin, bitiriste ezici adim.</summary>
    public static WeaponMotionProfile DemonHand()
    {
        return WeaponMotionProfile.Of("Ham Baski Adimi", 0.9f, AttackStepProfile.Of(1.10f, 0.14f, 0f),
            AttackStepProfile.Of(0.45f, 0.10f, 0.40f),
            AttackStepProfile.Of(0.45f, 0.10f, 0.40f),
            AttackStepProfile.Of(0.70f, 0.14f, 0.45f));
    }
}

/// <summary>Saldiri hareketi ve Dash evreleri icin saf hesaplar (tasarim 5).</summary>
public static class AttackMotionMath
{
    /// <summary>Saldiri yurumesinin ilerlemesi (0..1): yavaslayan hamle (1 - (1 - t)^2).</summary>
    public static float EaseOut01(float elapsed, float duration)
    {
        if (duration <= 0f) return 1f;
        float t = elapsed / duration;
        if (t <= 0f) return 0f;
        if (t >= 1f) return 1f;
        float u = 1f - t;
        return 1f - u * u;
    }

    /// <summary>Dogrusal ilerleme (0..1): Dash sabit hizdadir.</summary>
    public static float Linear01(float elapsed, float duration)
    {
        if (duration <= 0f) return 1f;
        float t = elapsed / duration;
        return t < 0f ? 0f : (t > 1f ? 1f : t);
    }

    /// <summary>
    /// Girdinin saldiri yonunun tersine olma derecesi (0 = ileri/yanal, 1 = tam ters). Girdi ya da yon yoksa 0.
    /// </summary>
    public static float AgainstAim01(float moveX, float moveY, float aimX, float aimY)
    {
        if (!DefenseSector.Normalize(moveX, moveY, out float mx, out float my)) return 0f;
        if (!DefenseSector.Normalize(aimX, aimY, out float ax, out float ay)) return 0f;
        float d = -(mx * ax + my * ay);
        return d < 0f ? 0f : (d > 1f ? 1f : d);
    }

    /// <summary>
    /// Nisan miknatisi yalniz sinir icinde duzeltir (tasarim 5: otomatik uzun mesafe cekme yok). Ileri adimda hedef
    /// erisimin hemen disindaysa adim en cok rules.attackStepAssistExtend uzar, hedef cok yakinsa taban mesafenin
    /// attackStepAssistMinScale01'ine kadar kisalir; hedef sinirin cok otesindeyse (attackStepAssistSearchSlack) taban kalir.
    /// gap: hedefi yayin icine getirmek icin gereken ileri mesafe (negatif = zaten icinde). Geri adim duzeltilmez.
    /// </summary>
    public static float AssistedDistance(float baseDistance, bool hasTarget, float gap, ActionRules rules)
    {
        if (!hasTarget || baseDistance <= 0f || rules == null) return baseDistance;
        float lo = baseDistance * Clamp01(rules.attackStepAssistMinScale01);
        float hi = baseDistance + Math.Max(0f, rules.attackStepAssistExtend);
        if (gap > hi + Math.Max(0f, rules.attackStepAssistSearchSlack)) return baseDistance;
        return gap < lo ? lo : (gap > hi ? hi : gap);
    }

    /// <summary>
    /// Dash evreleri (tasarim 5; plan bolum 3): baslangic (dokunulmazlik yok), sinirli dokunulmazlik, cikis. Dokunulmazlik
    /// start + startup'ta baslar, invuln kadar surer ve hareketin sonundan exitMin once biter (butun hareket boyunca i-frame
    /// yok). from/until mutlak an; hareket startup'tan kisaysa pencere bostur.
    /// </summary>
    public static void DashInvulnerability(float start, float moveDuration, float startup, float invuln, float exitMin,
        out float from, out float until)
    {
        float move = Math.Max(0f, moveDuration);
        from = start + Math.Min(Math.Max(0f, startup), move);
        float cap = start + move - Math.Max(0f, exitMin);
        until = Math.Min(from + Math.Max(0f, invuln), cap);
        if (until < from) until = from;
    }

    /// <summary>
    /// Suren Dash'in dokunulmazligini uzatir (form / perk, sureler toplanmaz, en buyugu): yeni bitis from + seconds, ayni
    /// cikis siniri. Daha kisa istek pencereyi kisaltmaz.
    /// </summary>
    public static float ExtendDashInvulnerability(float from, float currentUntil, float moveEnd, float exitMin, float seconds)
    {
        float cap = moveEnd - Math.Max(0f, exitMin);
        float wanted = Math.Min(from + Math.Max(0f, seconds), cap);
        return Math.Max(currentUntil, Math.Max(from, wanted));
    }

    /// <summary>
    /// Dash hareketi erken bitti (duvar/govde engeli, cozucu kesti, dis hareket kilidi): dokunulmazlik hareketle biter
    /// (tasarim 5: "butun hareket boyunca i-frame yok"; Perfect Dash yalniz gercek Dash'in dokunulmazligi icinde). Yeni bitis
    /// min(until, now); pencere henuz baslamadiysa (baslangic evresi) bos kalir (until = from). Gecmis pencere degismez.
    /// </summary>
    public static float TruncateDashInvulnerability(float from, float until, float now)
    {
        if (now >= until) return until;
        return Math.Max(from, now);
    }

    private static float Clamp01(float v) { return v < 0f ? 0f : (v > 1f ? 1f : v); }
}

/// <summary>
/// Eylem saatine bagli yer degistirme (tasarim 13.1 / kod haritasi bosluk 14): Dash ve saldiri yurumesi ayri azalan
/// zamanlayiciyla degil, seridin saatiyle (CombatCore.Now) olculur. Her Advance hedef ilerlemeye kadar kalan mesafeyi
/// verir; toplam mesafe kare hizindan, fizik adimindan ve hitstop'tan bagimsizdir. Engelde kalan kisim tuketilir (yakalama
/// ya da isinlanma yok).
/// </summary>
public sealed class DisplacementTrack
{
    public int Serial { get; private set; }
    public float StartTime { get; private set; }
    public float Duration { get; private set; }
    public float Distance { get; private set; }
    public bool Linear { get; private set; }
    public bool Active { get; private set; }
    /// <summary>Simdiye kadar uygulanan ilerleme (0..1).</summary>
    public float Applied01 { get; private set; }

    public float EndTime { get { return StartTime + Duration; } }

    public void Begin(int serial, float startTime, float duration, float distance, bool linear)
    {
        Serial = serial;
        StartTime = startTime;
        Duration = Math.Max(0f, duration);
        Distance = distance;
        Linear = linear;
        Applied01 = 0f;
        Active = Math.Abs(distance) > 0.0001f;
    }

    public void Stop() { Active = false; }

    /// <summary>Bu ana kadar uygulanmasi gereken ilerleme (0..1).</summary>
    public float Target01(float now)
    {
        float e = now - StartTime;
        return Linear ? AttackMotionMath.Linear01(e, Duration) : AttackMotionMath.EaseOut01(e, Duration);
    }

    /// <summary>
    /// Bu cagrida uygulanacak mesafe (isaretli, birim). Baslangictan once 0; bitisten sonra kalan tamami verilir ve iz
    /// kapanir. Etkin degilse 0.
    /// </summary>
    public float Advance(float now)
    {
        if (!Active) return 0f;
        float target = Target01(now);
        float delta01 = target - Applied01;
        if (delta01 < 0f) delta01 = 0f;
        Applied01 = Math.Max(Applied01, target);
        if (target >= 1f) Active = false;
        return delta01 * Distance;
    }

    /// <summary>Kalan (uygulanmamis) mesafe.</summary>
    public float Remaining { get { return Active ? (1f - Applied01) * Distance : 0f; } }

    /// <summary>Iz hareket penceresinin icinde mi (baslamis, bitmemis).</summary>
    public bool IsMoving(float now) { return Active && now >= StartTime; }
}

/// <summary>Uc hareket durumunun turetilmesi (tasarim 5; plan P3): El ve Hareket seritlerinin alt evresinden.</summary>
public static class PlayerMotionRules
{
    /// <summary>
    /// Su anki hareket durumu ve serbest hareket carpani. Dash hareketi (Hareket seridi hazirlik/etkin) taahhutlu ve 0
    /// (hareketi Dash yapar). Saldiri: Hazirlik kontrollu (yonun tersine girdi ek carpanla), Taahhut/Darbe taahhutlu 0,
    /// Takip ve Toparlanma kontrollu (rampa). Gard etkin evrede kontrollu guardMoveScale. Gerisi serbest (1): saldiri
    /// disinda kosu bugunku kadar hizlidir. Zorunlu ceza hareket kilidi (ActionResolver.MoveScaleAt) ayrica carpilir.
    /// </summary>
    public static PlayerMoveState MoveState(ActionResolver actions, float now, float moveX, float moveY, float aimX, float aimY,
        out float scale)
    {
        scale = 1f;
        if (actions == null) return PlayerMoveState.Free;
        ActionRules r = actions.Rules;

        ActionTimeline move = actions.Move;
        if (move.Kind == ActionKind.Dash)
        {
            ActionPhase mp = move.PhaseAt(now);
            if (mp == ActionPhase.Windup || mp == ActionPhase.Active)
            {
                scale = 0f;
                return PlayerMoveState.Committed;
            }
        }

        ActionTimeline hand = actions.Hand;
        switch (hand.Kind)
        {
            case ActionKind.Attack:
            {
                ActionSubPhase sub = hand.SubPhaseAt(now, r);
                if (sub == ActionSubPhase.None) break;
                float against = AttackMotionMath.AgainstAim01(moveX, moveY, aimX, aimY);
                float s = r.AttackMoveScale(sub, hand.SubPhase01(now, r), against);
                scale = s < 0f ? 0f : (s > 1f ? 1f : s);
                return sub == ActionSubPhase.Commit || sub == ActionSubPhase.Impact
                    ? PlayerMoveState.Committed
                    : PlayerMoveState.Controlled;
            }
            case ActionKind.Guard:
                if (hand.PhaseAt(now) == ActionPhase.Active)
                {
                    float g = r.guardMoveScale;
                    scale = g < 0f ? 0f : (g > 1f ? 1f : g);
                    return PlayerMoveState.Controlled;
                }
                break;
        }
        return PlayerMoveState.Free;
    }

    /// <summary>Saldiri yonu su an fareye donebilir mi (yalniz Hazirlik); taahhutten sonra yon kilitlidir.</summary>
    public static bool CanSteerAttack(ActionResolver actions, float now)
    {
        return actions != null && actions.Hand.Kind == ActionKind.Attack
            && actions.Hand.SubPhaseAt(now, actions.Rules) == ActionSubPhase.Prep;
    }
}
