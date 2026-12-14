using System.Collections.Generic;

/// <summary>
/// Hasarin sahibi (kaynak kod incelemesi K34, kullanici karari A, 2026-12-09). Hasarin KAYNAGI (instigator nesnesi) ile
/// SAHIBI ayridir: yariga dusen dusmanin hasar kaynagi arena nesnesidir, sahibi dususu baslatan oyuncudur.
/// </summary>
public enum DamageOwner
{
    /// <summary>Sahipsiz: dusmanin kendi hasari (kendini patlatma, bag kopmasi), kaynaksiz hasar, test.</summary>
    None = 0,
    /// <summary>Oyuncu: kendi saldirisi ve ona ait dolayli etkiler (armagan, Onsezi, Nabiz, silah kiti, perk).</summary>
    Player = 1,
    /// <summary>Cagrilmis yoldas.</summary>
    Companion = 2,
    /// <summary>
    /// Oyuncunun nedensel olarak tetikledigi cevre tehlikesi (yariga itme, dusurdugu levha, kirdigi kristal). Sahiplik
    /// olumu doguran olaydan gelir; oyuncunun dusmana gecmiste dokunmus olmasi buraya sayilmaz.
    /// </summary>
    PlayerEnvironment = 3,
}

/// <summary>Bir olumun kime yazildigi (oldurucu darbenin sahibinden ve yolundan turer).</summary>
public enum KillCreditKind
{
    /// <summary>Oyuncuya yazilmaz (dusmanin kendiliginden olumu).</summary>
    None = 0,
    /// <summary>
    /// Oyuncunun kendi birincil darbesi. Silah darbesi ve infaz kendi Kill olgusunu yayimlar; Kill olgusu olmayan
    /// birincil yol (yansitilan mermi, form darbesi, ana darbenin armagan buyutmesi) odulunu IndirectKill ile alir.
    /// </summary>
    Direct = 1,
    /// <summary>Oyuncuya ait dolayli (ikincil) hasar.</summary>
    Indirect = 2,
    /// <summary>Oyuncunun tetikledigi cevre tehlikesi.</summary>
    Environment = 3,
    /// <summary>Yoldasin darbesi: yoldas destekli oyuncu odulu.</summary>
    Companion = 4,
}

/// <summary>
/// Oldurme sahipligi, odulu ve tetigi UC AYRI politikadir (K08.2 C ve K34 A): biri digerinden turetilmez.
///  - Sahiplik (OwnerTouches): ganimet tablosunun "oyuncu bu dusmana dokundu" kosulu.
///  - Odul (PendsKillReward, IsKillReward): oyuncuya yazilan her olum TAM BIR oldurme odulu verir. Silahin kendi Kill
///    olgusu geldiyse odul odur; gelmediyse olum IndirectKill olgusunu uretir. Iki olgu da yalniz mevcut oldurme
///    odullerini (Savunma Butcesi ilerlemesi, oldurme XP'si, oldurme Tempo'su O04: GrantsKillTempo) verir; tutarlar ve
///    kademe sarti aynidir. Altin olumde (EnemyBase.Die), ganimet sahiplikte (OwnerTouches) verilir.
///  - Tetik (AuthorizesKillTriggers): Kill olgusunu dinleyen perk ve armaganlar (Son Soz, Ufuk...) yalniz Kill
///    olgusunda calisir. IndirectKill yeni saldiri, isabet, kombo, savunma basarisi ya da kirilma degildir; bilincli
///    zincirler (Son Soz 3. damar) kendi derinlik sinirlariyla surer, olgudan yeniden tetiklenmez.
/// </summary>
public static class KillCreditRules
{
    /// <summary>
    /// Hasarin sahibi. declared: cagiranin acikca bildirdigi sahip (cevre tehlikesi); yoksa kaynak nesnesinden okunur.
    /// playerSource: yukun kaynagi oyuncunun kendi saldirisi (saldiri, infaz, karsilik, atilis, saptirilan mermi).
    /// </summary>
    public static DamageOwner OwnerOf(DamageOwner declared, bool playerSource, bool instigatorIsPlayer, bool instigatorIsCompanion)
    {
        if (declared != DamageOwner.None) return declared;
        if (playerSource || instigatorIsPlayer) return DamageOwner.Player;
        if (instigatorIsCompanion) return DamageOwner.Companion;
        return DamageOwner.None;
    }

    /// <summary>Oldurucu darbenin sahibi ve yolu (ikincil mi) olumun kime yazildigini verir.</summary>
    public static KillCreditKind CreditOf(DamageOwner owner, bool secondaryBlow)
    {
        switch (owner)
        {
            case DamageOwner.Player: return secondaryBlow ? KillCreditKind.Indirect : KillCreditKind.Direct;
            case DamageOwner.PlayerEnvironment: return KillCreditKind.Environment;
            case DamageOwner.Companion: return KillCreditKind.Companion;
            default: return KillCreditKind.None;
        }
    }

    /// <summary>Sahiplik: bu hasar oyuncunun dusmana "dokunmasi" sayilir mi (ganimet).</summary>
    public static bool OwnerTouches(DamageOwner owner) { return owner != DamageOwner.None; }

    /// <summary>
    /// Odul: bu olum bir oldurme odulu bekletir mi. Oyuncuya yazilan her olum bekletir; ayni karede o dusmanin Kill
    /// olgusu gelirse bekleyen odul iptal olur (odul Kill'dedir), gelmezse IndirectKill yayimlanir (IndirectKillLedger).
    /// Sahipsiz olum odul vermez; olu oyuncuya odul yazilmaz (infaz kuraliyla ayni).
    /// </summary>
    public static bool PendsKillReward(KillCreditKind credit, bool playerAlive)
    {
        return playerAlive && credit != KillCreditKind.None;
    }

    /// <summary>Tetik: oldurme tetikleri (perk, armagan) yalniz Kill olgusunda yetkilidir; IndirectKill tetik yetkisi vermez.</summary>
    public static bool AuthorizesKillTriggers(CombatFactKind kind) { return kind == CombatFactKind.Kill; }

    /// <summary>
    /// Oldurme Tempo'su (M/K S08 ve S09, kullanici karari 2026-12-13): "yuksek Tempoda oldurme ek Tempo" (O04 Kalan Ates)
    /// bir oldurme ODULUDUR, oldurme tetigi degil. Silahin Kill olgusu ve oyuncuya yazilan her IndirectKill (oyuncunun
    /// dolayli hasari, Kill olgusu olmayan birincil yolu, tetikledigi cevre tehlikesi, cagrilmis yoldasin oldurmesi) onu
    /// verir; sahipsiz olum vermez. Tutar ve kademe sarti aynidir; ayni kok olayin oldurmeleri bir kez verir (PerkTriggerGate
    /// kok hafizasi: "oldurme bonusu ikincil efektle cogaltilmaz"). Olgu yalniz Tempo verir; hasar, olgu ya da tetik
    /// uretmez, bu yuzden oldurme -> Tempo -> oldurme dongusu kuramaz.
    /// </summary>
    public static bool GrantsKillTempo(CombatFactKind kind, KillCreditKind credit)
    {
        if (kind == CombatFactKind.Kill) return true;
        if (kind != CombatFactKind.IndirectKill) return false;
        switch (credit)
        {
            case KillCreditKind.Direct:
            case KillCreditKind.Indirect:
            case KillCreditKind.Environment:
            case KillCreditKind.Companion:
                return true;
            default:
                return false;
        }
    }

    /// <summary>Odul aboneleri (Tempo, XP) bu olguyu oldurme odulu olarak okur mu.</summary>
    public static bool IsKillReward(CombatFactKind kind)
    {
        return kind == CombatFactKind.Kill || kind == CombatFactKind.IndirectKill;
    }

    /// <summary>
    /// Kendi olgu koku olmayan (olgu iletimi disinda gelen) dolayli olumlerin kare ici olay anahtari: ayni kaynagin ayni
    /// turden olumleri tek olaydir (tek patlama uc dusmani oldururse oldurme XP'si bir kez; coklu oldurme savurusuyla ayni
    /// kural). Ayri kaynaklar (yoldas, arena nesnesi, oyuncunun etkisi) ayni karede olsa da ayri olaydir: birbirinin
    /// odulunu ezmez.
    /// </summary>
    public static long FrameEventKey(int sourceId, KillCreditKind credit)
    {
        return ((long)sourceId << 8) | (long)(byte)credit;
    }

    /// <summary>XP tablosunda bu olgunun satirlari hangi turun satirlaridir (dolayli oldurme: Kill; yeni tutar yok).</summary>
    public static CombatFactKind XpSourceKind(CombatFactKind kind)
    {
        return kind == CombatFactKind.IndirectKill ? CombatFactKind.Kill : kind;
    }
}

/// <summary>Karari bekleyen dolayli olum (IndirectKillLedger).</summary>
public struct PendingIndirectKill
{
    public int enemyId;
    public ThreatQuality quality;
    public KillCreditKind credit;
    /// <summary>Olumu doguran olgunun koku (olgu islenirken geldiyse); yoksa 0: kaynagin kare ici olay koku kullanilir.</summary>
    public long rootId;
    /// <summary>Oldurucu hasarin kaynak nesnesinin kimligi (yoksa 0): kare ici olay anahtari (KillCreditRules.FrameEventKey).</summary>
    public int sourceId;
    public float magnitude;
    public object subject;
}

/// <summary>
/// Dolayli olumlerin tekil cozumu (saf; IndirectKillCredit kullanir). Olum aninda karar verilmez: ayni dusman icin
/// oyuncunun kendi Kill olgusu ayni karede gelebilir (birincil darbenin dinleyicisinde ikincil hasar oldurduyse). O zaman
/// olum dogrudandir ve dolayli odul iptal olur. Kare sonunda kalanlar birer kez verilir. Her dusman kimligi en cok bir
/// kez odullenir (Kill ya da IndirectKill); karsilasma degisince hafiza silinir.
/// </summary>
public sealed class IndirectKillLedger
{
    private readonly List<PendingIndirectKill> pending = new List<PendingIndirectKill>();
    private readonly HashSet<int> settled = new HashSet<int>();

    public int PendingCount { get { return pending.Count; } }

    /// <summary>Dolayli olum kaydi. Kimliksiz, zaten odullenmis ya da zaten bekleyen dusman icin false.</summary>
    public bool Note(PendingIndirectKill kill)
    {
        if (kill.enemyId == 0 || settled.Contains(kill.enemyId)) return false;
        for (int i = 0; i < pending.Count; i++)
            if (pending[i].enemyId == kill.enemyId) return false;
        pending.Add(kill);
        return true;
    }

    /// <summary>Bu dusman icin oyuncunun Kill olgusu geldi: dolayli odul iptal, dusman odullenmis sayilir.</summary>
    public void NoteDirectKill(int enemyId)
    {
        if (enemyId == 0) return;
        settled.Add(enemyId);
        for (int i = pending.Count - 1; i >= 0; i--)
            if (pending[i].enemyId == enemyId) pending.RemoveAt(i);
    }

    /// <summary>Kare sonu: bekleyenleri sirayla verir ve odullenmis sayar.</summary>
    public void Drain(List<PendingIndirectKill> into)
    {
        for (int i = 0; i < pending.Count; i++)
        {
            if (!settled.Add(pending[i].enemyId)) continue;
            if (into != null) into.Add(pending[i]);
        }
        pending.Clear();
    }

    /// <summary>Yeni karsilasma / sahne: bekleyenler ve odul hafizasi silinir (dusman kimlikleri yeniden kullanilmaz).</summary>
    public void Reset()
    {
        pending.Clear();
        settled.Clear();
    }
}
