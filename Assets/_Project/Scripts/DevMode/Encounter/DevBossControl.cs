#if UNITY_EDITOR || DEVELOPMENT_BUILD || TB_SMOKE
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>
/// Boss faz ve ozel mekanik kontrolleri, yalniz gercek boss API'leriyle:
/// - Gercek faz gecisi: can esigi tetikli faz icin can, EnemyBoss.TakeDamage ile esigin altina indirilir; boss kendi
///   BeginPhaseTransition yolunu calistirir (senaryolu ara, senaryo kancasi OnPhaseEntered: arena degisimi, saniye ani,
///   Dokuz Ay / Bes Yuk zinciri). Can disi tetikli faz bu yoldan zorlanamaz.
/// - Faz atlama: EnemyBoss.SkipToPhase (oteki ebeveynin faz 1'i atlamasiyla ayni API): gecis arasi ve senaryo kancasi
///   CALISMAZ; yalniz yeni fazin hamle listesi kurulur.
/// - Hamle kesme (CutMove), senaryo olumu (KillByScript: normal olum yolu, odul ve oda akisi gercek).
/// Hepsi ZORLANMIŞ olarak isaretlenir ve olay kaydina yazilir.
/// </summary>
public static class DevBossControl
{
    public static EnemyBoss LivingBoss()
    {
        foreach (EnemyBase e in EnemyBase.ActiveEnemies)
            if (e is EnemyBoss b && !b.IsDead && !b.IsDying) return b;
        return null;
    }

    public static List<BossPhaseSpec> Phases(EnemyBoss b)
    {
        return b != null && DevReflect.TryGet(b, "phases", out List<BossPhaseSpec> p) ? p : null;
    }

    public static string PhaseName(EnemyBoss b, int index)
    {
        BossProfileSO p = b != null ? b.Profile : null;
        if (p != null && p.HasV3Phases && index >= 0 && index < p.v3Phases.Count && p.v3Phases[index] != null)
            return p.v3Phases[index].name + (string.IsNullOrEmpty(p.v3Phases[index].arena) ? "" : " · arena " + p.v3Phases[index].arena);
        return (index + 1) + ". faz";
    }

    public static string TriggerLabel(BossPhaseSpec s)
    {
        string t = s.trigger.ToString();
        if (s.healthBelow > 0f) t += " · can < %" + (s.healthBelow * 100f).ToString("0");
        if (s.value != 0f) t += " · değer " + s.value.ToString("0.##");
        return t;
    }

    public static string ChainName(EnemyBoss b)
    {
        BossScript s = b != null ? b.Script : null;
        if (s is HeroineScript) return "Dokuz Ay (faz 3) → Pencere";
        if (s is DemonKingScript) return "Beş Yük (faz 3) → Pencere";
        if (b != null && b.Profile != null && b.Profile.isMirror) return "Reddedilen Yarı (ayna boss)";
        return null;
    }

    /// <summary>Hedef faza gercek gecis(ler): her ara faz icin can esigi yolu. Donus: baslatildi mi.</summary>
    public static bool ForcePhaseReal(EnemyBoss b, int target, out string reason)
    {
        if (!DevSession.Mutable(out reason)) return false;
        if (b == null || b.IsDead) { reason = "Canlı boss yok."; return false; }
        List<BossPhaseSpec> phases = Phases(b);
        if (phases == null) { reason = "Ölçülemedi: faz listesi okunamadı."; return false; }
        if (target <= b.PhaseIndex || target >= phases.Count) { reason = "Hedef faz geçersiz (şimdi " + (b.PhaseIndex + 1) + "/" + phases.Count + ")."; return false; }
        for (int i = b.PhaseIndex + 1; i <= target; i++)
            if (phases[i].healthBelow <= 0f)
            {
                reason = (i + 1) + ". fazın tetiği can değil (" + TriggerLabel(phases[i]) + "): gerçek geçiş bu kontrolle zorlanamaz. 'Fazı atla' geçiş arası ve senaryo kancası olmadan atlar.";
                return false;
            }
        DevForced.Mark(b, "faz geçişi zorlandı → " + (target + 1) + ". faz (can eşiği yolu, gerçek geçiş)", null, null);
        DevEncounter.Runner.Instance.StartCoroutine(DropRoutine(b, target));
        return true;
    }

    private static IEnumerator DropRoutine(EnemyBoss b, int target)
    {
        float until = Time.realtimeSinceStartup + 20f;
        while (b != null && !b.IsDead && b.PhaseIndex < target && Time.realtimeSinceStartup < until)
        {
            List<BossPhaseSpec> phases = Phases(b);
            if (phases == null || b.PhaseIndex + 1 >= phases.Count) break;
            float want = b.BossMaxHealth * phases[b.PhaseIndex + 1].healthBelow;
            // Giris/faz gecisi senaryolu arasinda hasar yok sayilir: ara bitince yeniden denenir.
            if (!b.IsInScriptedPause && b.BossHealth > want) b.TakeDamage(b.BossHealth - want + 0.5f);
            yield return new WaitForSeconds(0.25f);
        }
        string r = b == null ? "boss yok oldu" : b.PhaseIndex >= target ? "ulaşıldı: " + (b.PhaseIndex + 1) + ". faz" : "20 sn'de ulaşılamadı (şu an " + (b.PhaseIndex + 1) + ". faz; gard/senaryo can kilidi hasarı yuttu)";
        DevEventLog.Add(DevEventLog.Cat.AI, "Zorlanmış faz geçişi " + r);
    }

    public static bool SkipToPhase(EnemyBoss b, int target, out string reason)
    {
        if (!DevSession.Mutable(out reason)) return false;
        if (b == null || b.IsDead) { reason = "Canlı boss yok."; return false; }
        if (!b.SkipToPhase(target)) { reason = "SkipToPhase reddetti (hedef ileride ve geçerli olmalı)."; return false; }
        DevForced.Mark(b, "faz atlandı → " + (target + 1) + ". faz (SkipToPhase: geçiş arası ve senaryo kancası çalışmadı)", null, null);
        return true;
    }

    public static bool CutMove(EnemyBoss b, out string reason)
    {
        if (!DevSession.Mutable(out reason)) return false;
        if (b == null || b.IsDead) { reason = "Canlı boss yok."; return false; }
        string m = b.MoveNow != null ? b.MoveNow.id : "hamle yok";
        b.CutMove();
        DevEventLog.Add(DevEventLog.Cat.AI, "ZORLANMIŞ: " + DevEnemyProbe.Name(b) + " hamlesi kesildi (" + m + ", CutMove)");
        return true;
    }

    public static bool KillByScript(EnemyBoss b, out string reason)
    {
        if (!DevSession.Mutable(out reason)) return false;
        if (b == null || b.IsDead) { reason = "Canlı boss yok."; return false; }
        DevEventLog.Add(DevEventLog.Cat.AI, "ZORLANMIŞ: " + DevEnemyProbe.Name(b) + " senaryo ölümü (KillByScript; normal ölüm yolu)");
        b.KillByScript();
        return true;
    }

    /// <summary>Senaryoya ozgu canli durum (yalniz okunur).</summary>
    public static string ScriptState(EnemyBoss b)
    {
        BossScript s = b != null ? b.Script : null;
        if (s == null) return "senaryo yok (eski boss davranışı)";
        var sb = new StringBuilder();
        sb.Append(s.GetType().Name).Append(" · yoldaşı hedefler ").Append(s.TargetsCompanions ? "evet" : "hayır");
        if (s is ParentScript p)
        {
            sb.Append("\nEbeveyn: ").Append(p.FirstParent ? "ilk ebeveyn" : "öbür ebeveyn (faz 1 atlandı)")
              .Append(" · zincir ").Append(p.ChainRunning ? "SÜRÜYOR" : p.ChainDone ? "bitti" : "başlamadı")
              .Append(" · Pencere ").Append(p.Window.Phase).Append(p.Window.Open ? " (kalan " + Mathf.Max(0f, p.Window.WindowEnd - Time.time).ToString("0.0") + " sn, ağır darbe " + p.Window.HeavyHits + ")" : "")
              .Append(" · sonuç ").Append(p.Window.Outcome)
              .Append(" · saniye anı ").Append(p.MomentsPlayed);
            if (!string.IsNullOrEmpty(p.LastWeaponGranted)) sb.Append(" · silah ").Append(p.LastWeaponGranted);
        }
        if (s is HeroineScript h)
            sb.Append("\nDokuz Ay: ay ").Append(h.Months.Month).Append(h.Months.AtWindow ? " (Pencere ayı)" : "").Append(" · tekrar ").Append(h.Months.TotalRepeats)
              .Append(" · çapa ").Append(h.CurrentAnchor).Append(" (").Append(h.Anchors.Count).Append(") · vurulan form ").Append(h.FormsStruck)
              .Append(" · yankı ").Append(h.EchoStrikes).Append(" · bohça sekmesi ").Append(h.BundleDeflects).Append(" · geri çekilme ").Append(h.Retreats);
        if (s is DemonKingScript d)
            sb.Append("\nBeş Yük: düşen yük ").Append(d.BurdensDropped).Append("/").Append(BurdenRules.Burdens).Append(" · açık şerit ").Append(d.OpenBands.Count)
              .Append(" · halk ").Append(d.People.Count).Append(" · saklanma ").Append(d.Hides.Count).Append(" · itilen ").Append(d.PlayerPushedOut)
              .Append(d.FellIntoRift ? " · YARIĞA DÜŞTÜ" : "");
        if (s is KnightScript k)
            sb.Append("\nÇember: merkez ").Append(k.Center.ToString("F1")).Append(" · yarıçap ").Append(k.Radius.ToString("0.0"))
              .Append(" · menzilli ").Append(k.RangedMoves).Append(" · yakın ").Append(k.MeleeMoves).Append(" · tökezleme ").Append(k.Stumbles).Append(k.Stumbling ? " (ŞİMDİ)" : "");
        if (s is SecondKeeperScript sk)
            sb.Append("\nRitim: tik ").Append(sk.Ticks).Append(" · baş darbe ").Append(sk.LeadStrikes.Count).Append(" · donan alan ").Append(sk.FieldsPlayed)
              .Append(sk.FieldFrozen ? " (DONUK)" : "").Append(" · mermi ").Append(sk.FieldBolts);
        if (s is CommanderScript c)
            sb.Append("\nEmir: verilen ").Append(c.OrdersIssued).Append(" · uygulanan ").Append(c.OrdersExecuted).Append(" · bozulan ").Append(c.OrdersBroken)
              .Append(" · şaşıran asker ").Append(c.SoldiersConfused).Append(" · son ").Append(c.LastOrder.HasValue ? CommanderOrders.Word(c.LastOrder.Value) : "-")
              .Append(c.Ordering ? " (EMİR VERİYOR)" : "");
        return sb.ToString();
    }

    /// <summary>Ayna boss'un okudugu Savas Okuyucu raporu (PlayerStyleAnalyzer.BuildReport; boss 5 sn'de bir yeniler).</summary>
    public static string MirrorReport()
    {
        PlayerStyleAnalyzer a = PlayerStyleAnalyzer.Instance;
        if (a == null) return "Ölçülemedi: PlayerStyleAnalyzer yok.";
        PlayerStyleReport r = a.BuildReport();
        if (r == null) return "Ölçülemedi: rapor kurulamadı.";
        return "baskın " + r.dominantArchetype + " · okuma " + r.readMeter.ToString("0.00") + " · tahmin edilebilirlik " + r.predictability.ToString("0.00")
               + " · karşı: gecikmeli " + r.delayedStrike.ToString("0.00") + ", yanıltma " + r.feint.ToString("0.00") + ", kovala " + r.chaseDodge.ToString("0.00")
               + ", alan " + r.areaDenial.ToString("0.00") + ", ritim kırıcı " + r.antiRhythm.ToString("0.00") + ", çarpışmaz " + r.unclashable.ToString("0.00");
    }
}
#endif
