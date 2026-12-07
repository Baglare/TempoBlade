using System;
using System.Collections.Generic;

// Kaynak kod incelemesi 2026-12-07, Onsezi hatti (K01-K04): OnseziReadRules / OnseziSwingGate saf kurallari.
// OnseziSystem (MonoBehaviour) durumu tutar; "bu mermi / olgu / savurus gorulen saldiriya mi ait" karari buradaki
// kurallardadir. Sahne ici akis (hayalet, isaret, gedik, dalga) Unity'de oynanarak dogrulanir.
public static partial class Program
{
    // K01: onceden saptirma isareti atisin kimligine (atici + planlanan atis ani) ve iptal yasam dongusune bagli.
    private static void MimariOnseziShotMark()
    {
        const float shotAt = 100f;
        Check("ayni atis hazirlaniyor: isaret yasar", OnseziReadRules.ShotMarkAlive(shotAt, true, shotAt + 0.001f, 99.6f));
        Check("hazirlik planlanan andan once bitti (atis iptal): isaret duser",
            !OnseziReadRules.ShotMarkAlive(shotAt, false, 0f, 99.6f));
        Check("iptalden sonra BASKA atis hazirlaniyor: isaret ona tasinmaz",
            !OnseziReadRules.ShotMarkAlive(shotAt, true, 100.9f, 100.2f));
        Check("planlanan anda hazirlik bitti (mermi cikiyor): isaret pay boyunca yasar",
            OnseziReadRules.ShotMarkAlive(shotAt, false, 0f, 100.01f));
        Check("pay doldu, mermi cikmadi: isaret duser",
            !OnseziReadRules.ShotMarkAlive(shotAt, false, 0f, shotAt + OnseziReadRules.LaunchGraceSeconds + 0.01f));

        Check("planlanan anda cikan mermi isaretlenen atisin mermisi", OnseziReadRules.LaunchIsShot(shotAt, 100.016f));
        Check("kare takilmasiyla gec cikan mermi de ayni atis", OnseziReadRules.LaunchIsShot(shotAt, 100.3f));
        Check("eski siniri (1,5 sn) tutan sonraki atisin mermisi artik eslesmez", !OnseziReadRules.LaunchIsShot(shotAt, 101.2f));
        Check("planlanan andan once cikan mermi (baska hamle) eslesmez", !OnseziReadRules.LaunchIsShot(shotAt, 99.5f));
        Check("iki planli an 0,05 sn icindeyse ayni atis", OnseziReadRules.SameShot(100f, 100.03f) && !OnseziReadRules.SameShot(100f, 100.4f));

        // Senaryo: atis A isaretlendi, A hazirlikta kesildi, atici 0,6 sn sonra B'yi atti (eski kod B'yi geri dondururdu).
        float markedA = 50f;
        bool aliveAfterCancel = OnseziReadRules.ShotMarkAlive(markedA, false, 0f, 49.7f);
        bool bConsumesA = OnseziReadRules.LaunchIsShot(markedA, 50.6f);
        Check("iptal edilen atisin isareti ne yasar ne sonraki atisa tasinir", !aliveAfterCancel && !bConsumesA);
    }

    // K02: okuma odulu ve pencere eki tehdit kimligiyle eslesir; kimlik yoksa eski eslesme surer.
    private static void MimariOnseziThreatMatch()
    {
        ThreatLedger ledger = new ThreatLedger();
        int owner = 7;
        int seen = ledger.Issue(ThreatInfo.Melee(owner, ThreatWeight.Light, ThreatQuality.Normal, "slash"), 0f, 0.5f);
        int chainNext = ledger.Issue(ThreatInfo.Melee(owner, ThreatWeight.Light, ThreatQuality.Normal, "slash2"), 0.6f, 1.1f);
        int contact = ledger.Issue(ThreatInfo.Melee(owner, ThreatWeight.Light, ThreatQuality.Normal, "contact"), 0.4f, 0.4f);

        Check("gorulen saldirinin tehdidi okumadir", OnseziReadRules.MeleeFactIsSeenAttack(seen, seen, ledger.IsLive(seen)));
        Check("zincirin sonraki adimi gorulen saldiri degildir", !OnseziReadRules.MeleeFactIsSeenAttack(chainNext, seen, ledger.IsLive(seen)));
        Check("ayni dusmanin govde temasi gorulen saldiri degildir", !OnseziReadRules.MeleeFactIsSeenAttack(contact, seen, ledger.IsLive(seen)));
        // Savunulan tehdit de "canli"dir (yalniz Expired dolmus sayilir): cozulmus saldirinin yerine baskasi sayilmaz.
        ledger.Defend(seen, ThreatOutcome.Parried, 0.5f);
        Check("savunulmus gorulen saldiri canli kalir: baska tehdit sayilmaz",
            !OnseziReadRules.MeleeFactIsSeenAttack(contact, seen, ledger.IsLive(seen)));

        // Sersemleme kimligi doldurur; hamle surer ve temas tek yedek kimlikle gelir (EnemyBase.ThreatForAttack).
        int stunned = ledger.Issue(ThreatInfo.Melee(owner, ThreatWeight.Light, ThreatQuality.Normal, "slash"), 2f, 2.5f);
        ledger.ExpireOwner(owner, 2.2f);
        int replacement = ledger.Issue(ThreatInfo.Melee(owner, ThreatWeight.Light, ThreatQuality.Normal, "slash"), 2.5f, 2.5f);
        Check("gorulen kimlik dolduysa yedek kimlik eski eslesmeyle okunur",
            OnseziReadRules.MeleeFactIsSeenAttack(replacement, stunned, ledger.IsLive(stunned)));
        Check("kimliksiz olgu eski eslesmeyi korur", OnseziReadRules.MeleeFactIsSeenAttack(0, seen, true));
        Check("kimliksiz uyari eski eslesmeyi korur", OnseziReadRules.MeleeFactIsSeenAttack(contact, 0, false));

        // Mermi: gorulen atisin mermisi namludan cikarken baglanir.
        Check("baglanan mermi gorulen atistir", OnseziReadRules.ProjectileIsForeseenShot(true, true, 10f, 10.4f));
        Check("gorulen atisin mermisi belliyken baska mermi okuma degildir", !OnseziReadRules.ProjectileIsForeseenShot(false, true, 10f, 10.4f));
        Check("gorulen atis henuz cikmadiysa ucan mermi o atis olamaz", !OnseziReadRules.ProjectileIsForeseenShot(false, false, 10f, 9.6f));
        Check("kimlik baglanamadiysa eski sahip + zaman eslesmesi", OnseziReadRules.ProjectileIsForeseenShot(false, false, 10f, 10.4f));
    }

    // K03: okuma odulu kayitlari tehdit kapaninca / oda degisince birikmez.
    private static void MimariOnseziHistory()
    {
        ThreatLedger ledger = new ThreatLedger();
        HashSet<int> rewarded = new HashSet<int>();
        List<int> scratch = new List<int>();
        int open = ledger.Issue(ThreatInfo.Melee(1, ThreatWeight.Light, ThreatQuality.Normal, "a"), 0f, 0.5f);
        int parried = ledger.Issue(ThreatInfo.Melee(2, ThreatWeight.Light, ThreatQuality.Normal, "b"), 0f, 0.5f);
        rewarded.Add(open);
        rewarded.Add(parried);
        ledger.Defend(parried, ThreatOutcome.Parried, 0.5f);

        Eq("acik ve yeni cozulmus tehdidin kaydi durur", 0, OnseziReadRules.ForgetClosedThreats(rewarded, ledger, scratch));
        Eq("iki kayit duruyor", 2, rewarded.Count);

        // Cozulmus kayit keepResolvedSeconds sonra defterden silinir: o tehdit artik odul isteyemez.
        // Ayni supurme hic cozulmeyen acik tehdidi de doldurur (darbe anindan expireAfterHitSeconds sonra); kaydi henuz durur.
        float sweptAt = 0.5f + ledger.keepResolvedSeconds + 0.1f;
        ledger.Sweep(sweptAt);
        Eq("defterden silinen tehdidin kaydi atilir", 1, OnseziReadRules.ForgetClosedThreats(rewarded, ledger, scratch));
        Check("silinen kimlik kumede yok", !rewarded.Contains(parried));
        Check("dolmus ama henuz silinmemis kayit durur", !ledger.IsLive(open) && rewarded.Contains(open));
        ledger.Sweep(sweptAt + ledger.keepResolvedSeconds + 0.1f);
        Eq("dolup silinen tehdidin kaydi atilir", 1, OnseziReadRules.ForgetClosedThreats(rewarded, ledger, scratch));
        Eq("kume bosaldi", 0, rewarded.Count);

        // Uzun oturum: her tehdit kapandikca kume kuculur, birikmez.
        for (int i = 0; i < 500; i++)
        {
            float t = 100f + i;
            int id = ledger.Issue(ThreatInfo.Melee(3, ThreatWeight.Light, ThreatQuality.Normal, "c"), t, t + 0.5f);
            rewarded.Add(id);
            ledger.Defend(id, ThreatOutcome.Dodged, t + 0.5f);
            ledger.Sweep(t + 0.5f);
            OnseziReadRules.ForgetClosedThreats(rewarded, ledger, scratch);
        }
        Check("500 tehditlik oturumda kume yalniz son saniyelerin kayitlarini tutar", rewarded.Count <= 8, "kalan=" + rewarded.Count);

        // Oda degisimi: defter temizlenir (CombatCore.ResetEncounter); kalan butun kayitlar atilir.
        ledger.Clear();
        OnseziReadRules.ForgetClosedThreats(rewarded, ledger, scratch);
        Eq("oda degisince kayit kalmaz", 0, rewarded.Count);
        Eq("bos kume / bos defter guvenli", 0, OnseziReadRules.ForgetClosedThreats(rewarded, ledger, scratch));
        Eq("null girdi guvenli", 0, OnseziReadRules.ForgetClosedThreats(null, ledger, scratch));
    }

    // K04: savurusun mekanik sonucu hazirlikta degil taahhutte; iptalde hic uygulanmaz.
    private static void MimariOnseziSwingGate()
    {
        CombatFactBus bus = new CombatFactBus();
        OnseziSwingGate gate = default(OnseziSwingGate);
        int applied = 0;
        bus.OnFact += f =>
        {
            if (!f.IsPrimary) return;
            if (f.kind == CombatFactKind.AttackStarted && gate.TryCommit(f.rootId)) applied++;
            else if (f.kind == CombatFactKind.AttackCancelled) gate.Cancel(f.rootId);
        };

        Check("kurulmamis kapi taahhutle acilmaz", !gate.TryCommit(5));

        // Hazirlik -> taahhut: bir kez uygulanir.
        long a = bus.NewRoot();
        gate.Arm(a);
        Check("hazirlikta kapi kurulu, henuz uygulanmadi", gate.Armed && applied == 0);
        bus.Publish(bus.Primary(CombatFactKind.AttackStarted, a, 0f));
        Eq("taahhutte bir kez uygulanir", 1, applied);
        bus.Publish(bus.Primary(CombatFactKind.AttackStarted, a, 0f));
        Eq("ayni kok ikinci kez uygulamaz", 1, applied);

        // Hazirlik -> iptal (Dash/Parry ile vazgecme): hic uygulanmaz.
        long b = bus.NewRoot();
        gate.Arm(b);
        bus.Publish(bus.Primary(CombatFactKind.AttackCancelled, b, 0f));
        Check("iptal kapiyi etkisiz kapatir", !gate.Armed);
        bus.Publish(bus.Primary(CombatFactKind.AttackStarted, b, 0f));
        Eq("iptal edilen saldirinin etkisi uygulanmaz", 1, applied);

        // Baska saldirinin olgulari bu savurusu ne acar ne kapatir.
        long c = bus.NewRoot();
        gate.Arm(c);
        bus.Publish(bus.Primary(CombatFactKind.AttackCancelled, a, 0f));
        Check("baska kokun iptali kapiyi kapatmaz", gate.Armed);
        bus.Publish(bus.Primary(CombatFactKind.AttackStarted, b, 0f));
        Eq("baska kokun taahhudu uygulamaz", 1, applied);

        // Taahhut edilmeden yerini yenisine birakan savurus: eskisi hic uygulanmaz, yenisi kendi taahhudunde.
        long d = bus.NewRoot();
        gate.Arm(d);
        bus.Publish(bus.Primary(CombatFactKind.AttackStarted, c, 0f));
        Eq("yerini birakan savurusun taahhudu uygulamaz", 1, applied);
        bus.Publish(bus.Primary(CombatFactKind.AttackStarted, d, 0f));
        Eq("yeni savurus kendi taahhudunde uygulanir", 2, applied);

        // Ikincil (derinlik 1) olgu kapiyi acmaz.
        long e = bus.NewRoot();
        gate.Arm(e);
        bus.Publish(CombatFactBus.Child(bus.Primary(CombatFactKind.HitLanded, e, 0f), CombatFactKind.AttackStarted));
        Eq("ikincil olgu uygulamaz", 2, applied);

        gate.Arm(0);
        Check("koksuz kapi olguyla acilmaz (cagiran hemen uygular)", !gate.TryCommit(0) && !gate.Cancel(0));
        gate.Clear();
        Check("temizlenen kapi kurulu degil", !gate.Armed);
    }
}
