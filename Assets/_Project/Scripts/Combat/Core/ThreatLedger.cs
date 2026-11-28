using System;
using System.Collections.Generic;

public enum ThreatWeight
{
    Light = 0,
    Heavy = 1,
    Area = 2,
}

public enum ThreatOutcome
{
    Pending = 0,
    Parried = 1,
    PerfectParried = 2,
    Dodged = 3,
    LastMomentDodged = 4,
    Clashed = 5,
    BloodAccepted = 6,
    /// <summary>Savunma yok: oyuncu hasar aldi.</summary>
    Hit = 7,
    /// <summary>Kimseye degmeden bitti (menzil disi, saldiran oldu, iptal).</summary>
    Expired = 8,
}

/// <summary>Bir dusman saldirisinin (ya da merminin) savunma acisindan tasidigi veri.</summary>
[Serializable]
public struct ThreatInfo
{
    public int ownerId;
    public ThreatWeight weight;
    public ThreatQuality quality;
    public bool parryable;
    public bool clashable;
    public bool dodgeable;
    /// <summary>Carpisma gucu (belge 7.5); 1 = normal bir dusman vurusu.</summary>
    public float clashPower;
    /// <summary>Saldirinin oturum ici adi ("cleave", "stab"...); Duellocu perk'leri ve AI tekrar takibi icin.</summary>
    public string attackKey;
    public bool isProjectile;

    public static ThreatInfo Melee(int ownerId, ThreatWeight weight, ThreatQuality quality, string attackKey)
    {
        return new ThreatInfo
        {
            ownerId = ownerId, weight = weight, quality = quality, attackKey = attackKey,
            parryable = weight == ThreatWeight.Light, clashable = true, dodgeable = true,
            clashPower = weight == ThreatWeight.Light ? 1f : 1.5f
        };
    }
}

public sealed class ThreatRecord
{
    public int id;
    public ThreatInfo info;
    public float issuedAt;
    /// <summary>Darbenin inmesi beklenen an (uyari bitisi); bilinmiyorsa issuedAt.</summary>
    public float hitAt;
    public ThreatOutcome outcome;
    public float resolvedAt;
    /// <summary>Oyuncu bu tehdit yuzunden hasar aldi (Kanli Kabul'de de true olabilir).</summary>
    public bool damaged;
    /// <summary>Bu tehdidin olgu koku (CombatFactBus.NewRoot); savunma/hata olgulari bununla yayimlanir.</summary>
    public long rootId;
    /// <summary>Bilinen darbe hasari (0 = bilinmiyor; savurus baslayinca yazilir). Kaybedilen carpisma bunu uygular.</summary>
    public float damage;
    /// <summary>Oyuncunun bu tehditten gercekten kaybettigi can (takas carpismasi geri verir).</summary>
    public float damageTaken;
    /// <summary>Bu tehdidin hasariyla kaybedilen Tempo (takas carpismasi geri verir).</summary>
    public float tempoLost;

    public bool IsOpen { get { return outcome == ThreatOutcome.Pending; } }
    public bool Defended
    {
        get { return outcome != ThreatOutcome.Pending && outcome != ThreatOutcome.Hit && outcome != ThreatOutcome.Expired; }
    }
}

public struct ThreatResolution
{
    /// <summary>Bu cagri tehdidin ILK cozumu mu? Odul yalniz o zaman verilir.</summary>
    public bool first;
    /// <summary>Tehdit (simdi ya da daha once) savunuldu mu? Hasar uygulanmamali.</summary>
    public bool defended;
    public ThreatOutcome outcome;
    public ThreatRecord record;
}

/// <summary>
/// Tehdit defteri (belge 12.1 "Threat Resolver"). Dusman saldirisi uyari aninda kimlik alir; kimlik supurme ve
/// mermiyle tasinir. Her tehdit TEK savunma sonucu uretir: ilk gecerli savunma kazanir, sonraki denemeler
/// "zaten savunuldu" doner (hasar yine engellenir, ikinci odul verilmez). Birlesik Dash+Parry ayni saldiriyi
/// hem kacinilmis hem Parry'lenmis sayamaz; iki ayri gercek tehdit ise ayri ayri cozulur.
/// </summary>
public sealed class ThreatLedger
{
    /// <summary>Vurus islendikten sonra carpismanin hasari geri alabilecegi sure (ayni karede yaris durumu).</summary>
    public float tradeGraceSeconds = 0.2f;
    /// <summary>Cozulmus kayitlar bu kadar sn sonra silinir.</summary>
    public float keepResolvedSeconds = 6f;
    /// <summary>Hic cozulmeyen tehdit, darbe anindan bu kadar sn sonra Expired olur.</summary>
    public float expireAfterHitSeconds = 1.5f;

    private readonly Dictionary<int, ThreatRecord> records = new Dictionary<int, ThreatRecord>();
    private readonly List<int> scratch = new List<int>();
    private int nextId = 1;

    public int OpenCount
    {
        get
        {
            int n = 0;
            foreach (var kv in records) if (kv.Value.IsOpen) n++;
            return n;
        }
    }

    public int Issue(ThreatInfo info, float now, float hitAt)
    {
        int id = nextId++;
        records[id] = new ThreatRecord { id = id, info = info, issuedAt = now, hitAt = hitAt < now ? now : hitAt, outcome = ThreatOutcome.Pending };
        return id;
    }

    public ThreatRecord Get(int id)
    {
        ThreatRecord r;
        return records.TryGetValue(id, out r) ? r : null;
    }

    /// <summary>Uyari suresi degisirse (gecikmeli vurus) darbe ani guncellenir.</summary>
    public void SetHitTime(int id, float hitAt)
    {
        ThreatRecord r = Get(id);
        if (r != null && r.IsOpen) r.hitAt = hitAt;
    }

    /// <summary>Savunma turu bu tehdide uygulanabilir mi (uyumluluk)?</summary>
    public static bool Allows(ThreatInfo info, ThreatOutcome defense)
    {
        switch (defense)
        {
            case ThreatOutcome.Parried:
            case ThreatOutcome.PerfectParried: return info.parryable;
            case ThreatOutcome.Clashed: return info.clashable && !info.isProjectile;
            case ThreatOutcome.Dodged:
            case ThreatOutcome.LastMomentDodged: return info.dodgeable;
            case ThreatOutcome.BloodAccepted: return true;
            default: return true;
        }
    }

    /// <summary>
    /// Savunma sonucu yazar. Kimlik bilinmiyorsa (0) her cagri kendi basina ilk cozum sayilir: eski, kimliksiz
    /// yollar calismaya devam eder ama tek odul guvencesi vermez.
    /// </summary>
    public ThreatResolution Defend(int id, ThreatOutcome defense, float now)
    {
        ThreatResolution res = new ThreatResolution { outcome = defense };
        ThreatRecord r = Get(id);
        if (r == null) { res.first = true; res.defended = true; return res; }
        res.record = r;

        if (r.IsOpen)
        {
            if (!Allows(r.info, defense)) { res.outcome = ThreatOutcome.Pending; return res; }
            r.outcome = defense;
            r.resolvedAt = now;
            res.first = true;
            res.defended = true;
            return res;
        }

        if (r.outcome == ThreatOutcome.Hit)
        {
            // Yaris durumu: dusman vurusu bir iki kare once islendi, carpisma simdi geldi. Carpisma hasari geri alir.
            if (defense == ThreatOutcome.Clashed && now - r.resolvedAt <= tradeGraceSeconds && Allows(r.info, defense))
            {
                r.outcome = ThreatOutcome.Clashed;
                r.resolvedAt = now;
                res.first = true;
                res.defended = true;
                return res;
            }
            res.outcome = ThreatOutcome.Hit;
            return res;
        }

        res.outcome = r.outcome;
        res.defended = r.Defended;
        return res;
    }

    /// <summary>
    /// Tehdit oyuncuya degdi ve hicbir savunma tutmadi. Daha once savunulduysa false doner (hasar uygulanmamali).
    /// Kanli Kabul'de tehdit savunulmus sayilir ama oyuncu yine hasar alir: damaged bayragi ayri tutulur.
    /// </summary>
    public bool RegisterHit(int id, float now)
    {
        ThreatRecord r = Get(id);
        if (r == null) return true;
        if (r.outcome == ThreatOutcome.BloodAccepted)
        {
            // Kanli Kabul'de de tek tehdit tek hasar: suren temas (boss atilmasi) ikinci kez can dusuremez.
            if (r.damaged) return false;
            r.damaged = true;
            return true;
        }
        if (r.Defended) return false;
        if (r.outcome == ThreatOutcome.Hit) return false;   // tek tehdit tek hasar
        r.outcome = ThreatOutcome.Hit;
        r.resolvedAt = now;
        r.damaged = true;
        return true;
    }

    /// <summary>
    /// Kimlik hala ayni saldiriyi temsil ediyor mu: kayit var ve "suresi dolmus" degil. Dolmus (iptal, sersemleme)
    /// kimlik yeniden kullanilmaz: cagiran yeni bir tehdit acar, boylece gec gelen darbe savunulabilir ya da hasar verir.
    /// </summary>
    public bool IsLive(int id)
    {
        ThreatRecord r = Get(id);
        return r != null && r.outcome != ThreatOutcome.Expired;
    }

    /// <summary>
    /// Dokunulmazlikla karsilanan tehdidin sonucu: Dash darbe anindan en cok "window" sn once basladiysa son an kacinmasi.
    /// </summary>
    public static ThreatOutcome DodgeOutcome(float dashStartedAt, float hitAt, float window)
    {
        float lead = hitAt - dashStartedAt;
        return lead >= -0.05f && lead <= window ? ThreatOutcome.LastMomentDodged : ThreatOutcome.Dodged;
    }

    public void Expire(int id, float now)
    {
        ThreatRecord r = Get(id);
        if (r != null && r.IsOpen) { r.outcome = ThreatOutcome.Expired; r.resolvedAt = now; }
    }

    /// <summary>Darbesi "window" sn icinde inecek, acik ve kacinilabilir bir tehdit var mi (son an kacinmasi icin)?</summary>
    public ThreatRecord FindImminent(float now, float window, Predicate<ThreatRecord> filter = null)
    {
        ThreatRecord best = null;
        foreach (var kv in records)
        {
            ThreatRecord r = kv.Value;
            if (!r.IsOpen) continue;
            float dt = r.hitAt - now;
            if (dt < -0.05f || dt > window) continue;
            if (filter != null && !filter(r)) continue;
            if (best == null || r.hitAt < best.hitAt) best = r;
        }
        return best;
    }

    /// <summary>Darbesi "window" sn icinde inecek butun acik tehditleri "into" listesine ekler (liste temizlenmez).</summary>
    public void CollectImminent(float now, float window, List<ThreatRecord> into)
    {
        if (into == null) return;
        foreach (var kv in records)
        {
            ThreatRecord r = kv.Value;
            if (!r.IsOpen) continue;
            float dt = r.hitAt - now;
            if (dt < -0.05f || dt > window) continue;
            into.Add(r);
        }
    }

    /// <summary>Su an herhangi bir gercek tehdit hazirlaniyor mu (Tempo'nun "tehdit okuma" durumu icin)?</summary>
    public bool AnyOpen(float now, float horizon)
    {
        foreach (var kv in records)
            if (kv.Value.IsOpen && kv.Value.hitAt - now <= horizon) return true;
        return false;
    }

    /// <summary>Bir dusman oldugunde ya da sersemlediginde acik tehditleri kapanir.</summary>
    public void ExpireOwner(int ownerId, float now)
    {
        foreach (var kv in records)
            if (kv.Value.IsOpen && kv.Value.info.ownerId == ownerId) { kv.Value.outcome = ThreatOutcome.Expired; kv.Value.resolvedAt = now; }
    }

    public void Sweep(float now)
    {
        scratch.Clear();
        foreach (var kv in records)
        {
            ThreatRecord r = kv.Value;
            if (r.IsOpen)
            {
                if (now - r.hitAt > expireAfterHitSeconds) { r.outcome = ThreatOutcome.Expired; r.resolvedAt = now; }
            }
            else if (now - r.resolvedAt > keepResolvedSeconds) scratch.Add(kv.Key);
        }
        for (int i = 0; i < scratch.Count; i++) records.Remove(scratch[i]);
    }

    public void Clear() { records.Clear(); }
}
