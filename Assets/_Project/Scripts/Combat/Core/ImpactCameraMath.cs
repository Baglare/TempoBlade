using System;

/// <summary>Duraklamanin kimde uygulanacagi.</summary>
public enum StopTarget
{
    Local = 0,   // yalniz iki karakterin animasyonu (LocalFreeze)
    World = 1,   // butun dunya (zaman olcegi)
}

/// <summary>Zaman olcegi istegi: "scale" olcegi simdiden "seconds" gercek sn boyunca en fazla bu degere indirir.</summary>
public struct TimeStage
{
    public float scale;
    public float seconds;
}

/// <summary>Olgu turunden darbe girdisi (saf). ImpactDirector olgulari bununla ImpactInput'a cevirir.</summary>
public static class ImpactFacts
{
    /// <summary>Olgu bir darbe etkisi ile ilgili mi?</summary>
    public static bool Relevant(CombatFactKind k)
    {
        switch (k)
        {
            case CombatFactKind.HitLanded:
            case CombatFactKind.ProjectileReflectHit:
            case CombatFactKind.AccentLanded:
            case CombatFactKind.GuardBroken:
            case CombatFactKind.BalanceBroken:
            case CombatFactKind.Kill:
            case CombatFactKind.Execution:
            case CombatFactKind.Parry:
            case CombatFactKind.PerfectParry:
            case CombatFactKind.BloodAccept:
            case CombatFactKind.ClashOverwhelm:
            case CombatFactKind.ClashWon:
            case CombatFactKind.ClashEven:
            case CombatFactKind.ClashLost:
            case CombatFactKind.ClashCrushed:
            // P2: oyuncu savunmasinin odulsuz / olumsuz anlari ayri girdilerle (ImpactMath.DefenseFeedbackPlan).
            case CombatFactKind.Guarded:
            case CombatFactKind.ParryWrongDirection:
            case CombatFactKind.ParryWhiffed:
            case CombatFactKind.BloodAcceptFailed:
            // P4: dusmanin aktif savunmasi oyuncunun cezasi olarak ayri girdiyle (odul anlarindan ayirt edilir).
            case CombatFactKind.AttackBlocked:
            case CombatFactKind.AttackParriedByEnemy:
            case CombatFactKind.AttackPerfectParriedByEnemy:
            // P8: cifte kirilma (gard + denge birlikte) buyuk aciklik.
            case CombatFactKind.DoubleBreak:
                return true;
            // Bilincli olarak darbe girdisi degil: PlayerGuardBroken'in hissi oyuncu animasyon pozunda.
        }
        return false;
    }

    /// <summary>Olgunun bayragini girdiye isler. Ilgisiz olgu icin false.</summary>
    public static bool Merge(ref ImpactInput i, CombatFactKind k)
    {
        switch (k)
        {
            case CombatFactKind.HitLanded:
            case CombatFactKind.ProjectileReflectHit: return true;
            case CombatFactKind.AccentLanded: i.accent = true; return true;
            case CombatFactKind.GuardBroken: i.guardBreak = true; return true;
            case CombatFactKind.BalanceBroken: i.balanceBreak = true; return true;
            case CombatFactKind.DoubleBreak: i.guardBreak = true; i.balanceBreak = true; return true;
            case CombatFactKind.Kill: i.kill = true; return true;
            case CombatFactKind.Execution: i.execution = true; return true;
            case CombatFactKind.Parry:
            case CombatFactKind.BloodAccept: i.parry = true; return true;
            case CombatFactKind.PerfectParry: i.perfectParry = true; return true;
            case CombatFactKind.ClashOverwhelm: i.isClash = true; i.clash = ClashBand.Overwhelm; return true;
            case CombatFactKind.ClashWon: i.isClash = true; i.clash = ClashBand.Won; return true;
            case CombatFactKind.ClashEven: i.isClash = true; i.clash = ClashBand.Even; return true;
            case CombatFactKind.ClashLost: i.isClash = true; i.clash = ClashBand.Lost; return true;
            // V3 P5 ezici yenilgi: ayri bant (agir, oyuncuya dogru tek tarafli tepme).
            case CombatFactKind.ClashCrushed: i.isClash = true; i.clash = ClashBand.Crushed; return true;
            case CombatFactKind.Guarded: i.guarded = true; return true;
            case CombatFactKind.ParryWrongDirection:
            case CombatFactKind.BloodAcceptFailed: i.defenseMiss = true; return true;
            case CombatFactKind.ParryWhiffed: i.defenseWhiff = true; return true;
            case CombatFactKind.AttackBlocked: i.enemyBlocked = true; return true;
            case CombatFactKind.AttackParriedByEnemy: i.enemyParried = true; return true;
            case CombatFactKind.AttackPerfectParriedByEnemy: i.enemyPerfectParried = true; return true;
        }
        return false;
    }
}

/// <summary>Zaman ve kamera tarafinin saf hesabi (belge 9.1, 9.2, 9.4). Unity'ye dokunmaz.</summary>
public static class ImpactCameraMath
{
    /// <summary>Hafif/Normal yerel; Agir ve ustu dunya. Dunya duraklamalari arasi en az aralik (Infaz haric) korunur.</summary>
    public static StopTarget TargetFor(ImpactClass cls, float realNow, float lastWorldStop, float minInterval)
    {
        if (cls == ImpactClass.Execution) return StopTarget.World;
        if (cls < ImpactClass.Heavy) return StopTarget.Local;
        return realNow - lastWorldStop >= minInterval ? StopTarget.World : StopTarget.Local;
    }

    /// <summary>
    /// Zaman istekleri (en yavasi kazanir, carpilmaz): dunya duraklamasi, sonra yavas cekim merdiveni (temas -> yavas -> toparlanma).
    /// stopMult oyuncunun duraklama gucu, cinematic sinematik yogunluk (0..1). Yavas cekim yalniz plan istiyorsa ve ikisi de acikken.
    /// Donus: kac asama yazildi (en cok 3).
    /// </summary>
    public static int BuildTimeStages(ImpactRules r, ImpactPlan p, StopTarget target, float stopMult, float cinematic, TimeStage[] into)
    {
        int n = 0;
        float hs = target == StopTarget.World ? p.hitstopSeconds * stopMult : 0f;
        if (hs > 0.002f) into[n++] = new TimeStage { scale = Math.Max(0.01f, r.hitstopScale), seconds = hs };

        if (p.slowMotion && cinematic > 0.01f && stopMult > 0.01f)
        {
            float real = (p.cls == ImpactClass.Execution ? r.executionSlowSeconds : r.slowMotionRealSeconds) * stopMult;
            float slow = 1f - (1f - r.slowMotionScale) * Clamp01(cinematic);
            float mid = 1f - (1f - slow) * 0.45f;
            into[n++] = new TimeStage { scale = slow, seconds = hs + real * 0.6f };
            into[n++] = new TimeStage { scale = mid, seconds = hs + real };
        }
        return n;
    }

    /// <summary>Bir istegin gercek zaman ucundan en uzak bitis (toplam kesinti).</summary>
    public static float TotalSeconds(TimeStage[] s, int n)
    {
        float t = 0f;
        for (int i = 0; i < n; i++) if (s[i].seconds > t) t = s[i].seconds;
        return t;
    }

    public static float ShakeStrength(ImpactRules r, float shake01) { return r.shakeMax * Clamp01(shake01); }

    public static float ShakeSeconds(ImpactRules r, float shake01)
    {
        return r.shakeSecondsMin + (r.shakeSecondsMax - r.shakeSecondsMin) * Clamp01(shake01);
    }

    /// <summary>Istenen ortografik boyut carpani (1 = zoom yok). cinematic = oyuncu ayari.</summary>
    public static float ZoomFactor(ImpactRules r, float zoom01, float cinematic)
    {
        return 1f - r.zoomMaxIn * Clamp01(zoom01) * Clamp01(cinematic);
    }

    /// <summary>
    /// Tehdit sahipleri ve oyuncu kadraj icinde kalsin diye zoom'u kisitlar. Merkez (cx, cy), yari boyut (halfW, halfH),
    /// margin 0..1 (kadrajin bu orani icinde kalinmali). Biri zaten sinirin disindaysa zoom yapilmaz (1).
    /// </summary>
    public static float SafeZoomFactor(float wanted, float cx, float cy, float halfW, float halfH, float margin,
        float[] px, float[] py, int n)
    {
        if (wanted >= 0.999f) return 1f;
        float hw = Math.Max(0.0001f, halfW * margin);
        float hh = Math.Max(0.0001f, halfH * margin);
        float need = 0f;
        for (int i = 0; i < n; i++)
        {
            float dx = Math.Abs(px[i] - cx) / hw;
            float dy = Math.Abs(py[i] - cy) / hh;
            if (dx > need) need = dx;
            if (dy > need) need = dy;
        }
        if (need >= 1f) return 1f;
        float f = Math.Max(wanted, need);
        return f > 0.985f ? 1f : f;
    }

    /// <summary>
    /// Tutulan zoom'un ISTENEN carpani (inceleme 3, madde 11): tutma surerken yeni darbe daha derin zoom isterse o alinir;
    /// tutma bittiyse yeni istek tek basina gecerlidir. Kadraj guvenligi bu istege her karede ayrica uygulanir
    /// (SafeZoomFactor): guvenli carpan yukselince hedef hemen gevser, tutma suresi bunu engellemez.
    /// </summary>
    public static float MergeWantedZoom(float previousWanted, bool holdActive, float wanted)
    {
        return holdActive ? Math.Min(previousWanted, wanted) : wanted;
    }

    /// <summary>Zoom'u hedefe yaklastirir (ustel). Hedef daha kucukse (yaklasma) hizli, buyukse (birakma) yavas.</summary>
    public static float StepZoom(float current, float target, float dt, float inRate, float outRate)
    {
        float rate = target < current ? inRate : outRate;
        float k = 1f - (float)Math.Exp(-Math.Max(0f, rate) * Math.Max(0f, dt));
        return current + (target - current) * k;
    }

    /// <summary>Sonumlu yay icin, tepe kaymasi "peak" olsun diye gereken baslangic hizi (alti sonumlu: zeta &lt; 1).</summary>
    public static float KickVelocityForPeak(float peak, float stiffness, float damping)
    {
        double w = Math.Sqrt(stiffness);
        double zeta = damping / (2.0 * w);
        if (zeta >= 0.999) return (float)(peak * w * Math.E);
        double wd = w * Math.Sqrt(1.0 - zeta * zeta);
        double tp = Math.Atan2(wd, zeta * w) / wd;
        double gain = Math.Exp(-zeta * w * tp) * Math.Sin(wd * tp) / wd;
        return (float)(peak / Math.Max(1e-6, gain));
    }

    private static float Clamp01(float v) { return v < 0f ? 0f : (v > 1f ? 1f : v); }
}

/// <summary>Iki eksenli yay-sonum (kamera tepmesi). Olceksiz zamanla adimlanir.</summary>
public struct ImpactSpring
{
    public float x, y, vx, vy;

    public void Kick(float dirX, float dirY, float velocity)
    {
        float len = (float)Math.Sqrt(dirX * dirX + dirY * dirY);
        if (len < 1e-5f) return;
        vx += dirX / len * velocity;
        vy += dirY / len * velocity;
    }

    public void Step(float dt, float stiffness, float damping, float maxOffset)
    {
        float remaining = Math.Min(dt, 0.05f);
        while (remaining > 0f)
        {
            float h = Math.Min(remaining, 0.008f);
            remaining -= h;
            float nvx = vx + (-stiffness * x - damping * vx) * h;
            float nvy = vy + (-stiffness * y - damping * vy) * h;
            x += 0.5f * (vx + nvx) * h; vx = nvx;
            y += 0.5f * (vy + nvy) * h; vy = nvy;
        }
        float m2 = x * x + y * y;
        if (m2 > maxOffset * maxOffset)
        {
            float k = maxOffset / (float)Math.Sqrt(m2);
            x *= k; y *= k;
        }
    }

    public bool AtRest { get { return x * x + y * y < 1e-6f && vx * vx + vy * vy < 1e-5f; } }

    public void Clear() { x = y = vx = vy = 0f; }
}

/// <summary>
/// Zaman olcegi yurutucusunun (HitStopManager) karar kurali, saf. Kurallar:
///  - Oyun duraklatilmissa (0) dokunulmaz; ama kendi yazdigi yavaslatmanin sahipligi KORUNUR: duraklatma/modal eski
///    degeri (ornegin 0.12) geri yuklerse ve istek kalmadiysa hiz 1'e doner (eskiden sahiplik silinip hiz takili kalirdi).
///  - Istek varsa en yavas istek uygulanir.
///  - Istek kalmadiysa yalniz kendi yazdigi deger geri alinir; baskasinin degerine dokunulmaz.
///  - Yurutucu yok olurken (OnDestroy) ya da sahne yuklenirken istekler birakilir ve kendi yavaslatmasi 1'e doner.
/// </summary>
public static class TimeScaleRules
{
    public struct Decision
    {
        public bool write;
        public float scale;
        public bool owning;
        public float lastWritten;
    }

    public static Decision Decide(float current, bool owning, float lastWritten, bool hasRequests, float slowestRequest)
    {
        return Decide(current, owning, lastWritten, hasRequests, slowestRequest, 1f);
    }

    /// <summary>
    /// Taban hizli karar (Developer Mode zaman kontrolu: yavaslatma/hizlandirma). baseScale 1 iken eski kuralla birebir
    /// aynidir. Degilse istek yokken hiz baseScale olur (sahiplik alinir), istek varken en yavas istek baseScale ile carpilir.
    /// Duraklatma (0) yine dokunulmazdir; taban 1'e donunce yalniz kendi yazdigi deger 1'e doner.
    /// </summary>
    public static Decision Decide(float current, bool owning, float lastWritten, bool hasRequests, float slowestRequest, float baseScale)
    {
        Decision d = new Decision { write = false, scale = current, owning = owning, lastWritten = lastWritten };
        if (current == 0f) return d; // duraklatma: sahiplik ve son yazilan deger korunur
        float bs = Math.Max(0.01f, Math.Min(8f, baseScale));
        if (!hasRequests)
        {
            if (!Approximately(bs, 1f))
            {
                d.write = !Approximately(current, bs);
                d.scale = bs;
                d.owning = true;
                d.lastWritten = bs;
                return d;
            }
            if (owning && Approximately(current, lastWritten)) { d.write = !Approximately(current, 1f); d.scale = 1f; }
            d.owning = false;
            return d;
        }
        float target = Math.Max(0.01f, Math.Min(1f, slowestRequest)) * bs;
        d.write = !Approximately(current, target);
        d.scale = target;
        d.owning = true;
        d.lastWritten = target;
        return d;
    }

    /// <summary>Yurutucu kapanirken: kendi yazdigi yavaslatma 1'e doner (duraklatma ve baskasinin degeri korunur).</summary>
    public static float OnShutdown(float current, bool owning, float lastWritten)
    {
        if (current == 0f || !owning) return current;
        return Approximately(current, lastWritten) ? 1f : current;
    }

    private static bool Approximately(float a, float b) { return Math.Abs(a - b) < 1e-4f; }
}
