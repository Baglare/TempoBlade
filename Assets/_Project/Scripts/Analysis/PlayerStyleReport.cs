using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Savas Okuyucu raporu: run ve kalici profili karistirir, arketip puanlari, karsi taktik agirliklari,
/// tahminler ve okunma gostergesi uretir. Ayna boss (ve kucultulmus haliyle oyun geneli) bunu okur.
/// Tum degerler 0..1 araligindadir (aksi belirtilmedikce). Tasarim: Docs/design/savas-okuyucu.md
/// </summary>
public class PlayerStyleReport
{
    /// <summary>Run profiline tam guvenmek icin gereken tehdit sayisi olcegi (K): w = n / (n + K).</summary>
    public const float RunConfidenceScale = 20f;

    public PlayerStyleProfile blended;
    public float runWeight;

    // ── Arketipler ──
    public float parrier;     // Savunmaci: parry ile cevap verir
    public float dancer;      // Dansci: dash ile kacar
    public float berserker;   // Saldirgan: uzerine vurur, yakin durur
    public float spacer;      // Mesafeci: uzak durur
    public float clasher;     // Carpismaci: kilic carpistirir
    public float opportunist; // Firsatci: savunmadan hemen sonra cezalandirir
    public string dominantArchetype;

    // ── Karsi taktikler (ayna boss icin agirliklar) ──
    public float delayedStrike;   // gecikmeli vurus: erken parry/dash'e karsi
    public float feint;           // yaniltma: tahmin edilebilir savunmaya karsi
    public float chaseDodge;      // kacisi kovala: dash kacisina karsi
    public Vector2 dodgeSideBias; // oyuncunun tercih ettigi kacis yonu (x = tehditten uzak, y = sol+/sag-)
    public float areaDenial;      // alan saldirisi: yana kacana karsi
    public float gapCloser;       // atilma: uzak durana karsi
    public float antiRhythm;      // ritim kirici: duzenli vurana karsi, bosluklara vur
    public float armoredFollowUp; // zirhli devam / yem: firsatciya karsi
    public float unclashable;     // kizil agir vurus: carpismaciya karsi
    public float relentless;      // kesintisiz baski: yavas tepki verene karsi

    // ── Olcumler ──
    public float predictability;  // 0 rastgele, 1 tamamen tahmin edilebilir
    public float habitStrength;   // en sik tepkinin payi
    public float readMeter;       // "SENI OKUYOR": aliskanlik x tahmin edilebilirlik
    public float struggle;        // zorlanma (hasar orani): oyun geneli adaptif zorluk icin
    public float reactionSeconds;
    public float parryEarliness;  // + = erken parry (sn)
    public ThreatResponse likelyResponse;
    public float likelyResponseChance;
    public StyleAction likelyNextAction;
    public float likelyNextActionChance;
    public string taunt;
    public List<RecordedCombo> echoCombos;

    public static PlayerStyleReport Build(PlayerStyleProfile run, PlayerStyleProfile persistent, List<RecordedCombo> combos)
    {
        float w = run.threatsSeen / (run.threatsSeen + RunConfidenceScale);
        PlayerStyleProfile p = PlayerStyleProfile.Blend(persistent, run, w);
        var r = new PlayerStyleReport { blended = p, runWeight = w, echoCombos = combos };

        DecayHistogram resp = p.threatResponses;
        float parryShare = resp.Share((int)ThreatResponse.Parry) + resp.Share((int)ThreatResponse.PerfectParry) + resp.Share((int)ThreatResponse.Blocked);
        float dashShare = resp.Share((int)ThreatResponse.Dash);
        float attackShare = resp.Share((int)ThreatResponse.Attack);
        float clashShare = resp.Share((int)ThreatResponse.Clash);
        float bloodShare = resp.Share((int)ThreatResponse.BloodAccept);
        float passiveShare = resp.Share((int)ThreatResponse.Hit) + resp.Share((int)ThreatResponse.None) * 0.3f;
        float close = p.distance.Share(0) + p.distance.Share(1) * 0.5f;
        float far = p.distance.Share(3) + p.distance.Share(4);
        float punish = p.punishRate.samples > 0 ? p.punishRate.mean : 0f;

        // Arketipler
        r.parrier = Mathf.Clamp01(parryShare * 1.3f);
        r.dancer = Mathf.Clamp01(dashShare * 1.3f + p.actions.Share((int)StyleAction.Dash) * 0.5f);
        r.berserker = Mathf.Clamp01((attackShare + bloodShare) * 1.2f + close * 0.4f);
        r.spacer = Mathf.Clamp01(far * 1.4f);
        r.clasher = Mathf.Clamp01(clashShare * 2f);
        r.opportunist = Mathf.Clamp01(punish);
        r.dominantArchetype = Dominant(r);

        // Tepki ve zamanlama
        r.reactionSeconds = p.reactionLatency.samples > 0 ? p.reactionLatency.mean : 0.4f;
        r.parryEarliness = p.parryTiming.samples > 0 ? -p.parryTiming.mean : 0f;
        float dashEarliness = p.dashTiming.samples > 0 ? -p.dashTiming.mean : 0f;
        r.predictability = p.sequence.Predictability();
        r.habitStrength = resp.samples > 0 ? resp.Share(resp.ArgMax()) : 0f;
        r.readMeter = Mathf.Clamp01(r.habitStrength * 0.6f + r.predictability * 0.6f) * Mathf.Clamp01(p.threatsSeen / 10f);
        r.struggle = p.hitRate.samples > 0 ? Mathf.Clamp01(p.hitRate.mean * 1.5f) : 0f;

        // Kacis yonu egilimi
        DecayHistogram dodge = p.dodgeDirections;
        r.dodgeSideBias = new Vector2(dodge.Share((int)DodgeDirection.Away) - dodge.Share((int)DodgeDirection.Toward),
                                      dodge.Share((int)DodgeDirection.Left) - dodge.Share((int)DodgeDirection.Right));

        // Karsi taktikler
        r.delayedStrike = Mathf.Clamp01(parryShare * Mathf.Clamp01(r.parryEarliness / 0.12f) + dashShare * Mathf.Clamp01(dashEarliness / 0.15f));
        r.feint = Mathf.Clamp01((parryShare + dashShare) * r.predictability * 1.5f);
        r.chaseDodge = Mathf.Clamp01(dashShare * (0.6f + 0.4f * dodge.Share((int)DodgeDirection.Away)) * 1.4f);
        r.areaDenial = Mathf.Clamp01(dashShare * (dodge.Share((int)DodgeDirection.Left) + dodge.Share((int)DodgeDirection.Right)) * 1.6f);
        r.gapCloser = Mathf.Clamp01(far * 1.5f);
        float regularity = p.attackInterval.samples > 3 && p.attackInterval.mean > 0.01f
            ? Mathf.Clamp01(1f - p.attackInterval.StdDev / p.attackInterval.mean)
            : 0f;
        r.antiRhythm = Mathf.Clamp01(regularity * p.actions.Share((int)StyleAction.Attack) * 1.5f);
        r.armoredFollowUp = Mathf.Clamp01(punish * 1.2f);
        r.unclashable = Mathf.Clamp01(clashShare * 2.5f);
        r.relentless = Mathf.Clamp01((r.reactionSeconds - 0.25f) / 0.35f) * Mathf.Clamp01(passiveShare * 2f);

        // Tahminler
        int likely = resp.samples > 0 ? resp.ArgMax() : (int)ThreatResponse.None;
        r.likelyResponse = (ThreatResponse)likely;
        r.likelyResponseChance = resp.Share(likely);
        float[] next = p.sequence.PredictNext();
        int bestNext = 0;
        for (int i = 1; i < next.Length; i++) if (next[i] > next[bestNext]) bestNext = i;
        r.likelyNextAction = (StyleAction)bestNext;
        r.likelyNextActionChance = next[bestNext];

        r.taunt = BuildTaunt(r);
        return r;
    }

    /// <summary>En yuksek agirlikli karsi taktigin adi (Turkce).</summary>
    public string TopCounterName()
    {
        var list = new (string name, float value)[]
        {
            ("Gecikmeli vuruş", delayedStrike), ("Yanıltma", feint), ("Kaçışı kovala", chaseDodge),
            ("Alan saldırısı", areaDenial), ("Atılma", gapCloser), ("Ritim kırıcı", antiRhythm),
            ("Zırhlı devam", armoredFollowUp), ("Kızıl ağır vuruş", unclashable), ("Kesintisiz baskı", relentless)
        };
        int best = 0;
        for (int i = 1; i < list.Length; i++) if (list[i].value > list[best].value) best = i;
        return list[best].value > 0.05f ? list[best].name : "—";
    }

    private static string Dominant(PlayerStyleReport r)
    {
        var list = new (string name, float value)[]
        {
            ("Savunmacı", r.parrier), ("Dansçı", r.dancer), ("Saldırgan", r.berserker),
            ("Mesafeci", r.spacer), ("Çarpışmacı", r.clasher), ("Fırsatçı", r.opportunist)
        };
        int best = 0;
        for (int i = 1; i < list.Length; i++) if (list[i].value > list[best].value) best = i;
        return list[best].value > 0.1f ? list[best].name : "Belirsiz";
    }

    /// <summary>Ayna bossun dovus basi cumlesi (deneysel). Reddedilen yari oyuncuyu tanir.</summary>
    private static string BuildTaunt(PlayerStyleReport r)
    {
        switch (r.dominantArchetype)
        {
            case "Savunmacı":
                return r.parryEarliness > 0.06f
                    ? "Kılıcını hep bir nefes erken kaldırıyorsun. Bekleyeceğim."
                    : "Her darbeyi karşılıyorsun. Peki hiç gelmeyeni?";
            case "Dansçı":
                return r.dodgeSideBias.y > 0.15f ? "Hep sola kaçıyorsun. Ben de oradayım."
                    : r.dodgeSideBias.y < -0.15f ? "Hep sağa kaçıyorsun. Ben de oradayım."
                    : "Kaçmak bir cevap değil. Ben de kaçarak doğdum.";
            case "Saldırgan":
                return "Önce vuruyorsun, sonra düşünüyorsun. Ben senin düşünmediğin anım.";
            case "Mesafeci":
                return "Uzak duruyorsun. Kendinden bile.";
            case "Çarpışmacı":
                return "Kılıcıma kılıçla cevap veriyorsun. Bu sefer kılıç yok.";
            case "Fırsatçı":
                return "Savunduktan hemen sonra saldırıyorsun. O boşluğu ben açtım.";
            default:
                return "Sen beni reddettin. Ben seni izledim.";
        }
    }
}
