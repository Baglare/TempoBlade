using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>
/// Hat 3B (-tbDonanSaniye; Docs/design/donan-saniye.md): donan saniye oyunda. Hub'da an yok; kosunun ilk odasinda gercek bir
/// tehdit ilk uyarisini verince an kendiliginden baslar, oyun zamani durur (Time.time ilerlemez), kart ve halka ekranda.
/// K59 (2026-12-08): ilerleme varsayilan ELLE: an sure dolunca kapanmaz; yazi surerken ilk girdi yaziyi tamamlar, sonraki
/// ayri girdi kapatir; an acilirken basili duran girdi saymaz. Otomatik ilerleme (ayar) secilince sure dolunca kendiliginden
/// biter. Kapaninca zaman cozulerek doner, an deftere yazilir ve bir daha gelmez. Esc ani hemen kapatir (duraklatma menusunu
/// acmaz). Ayardan kapaliyken tehditler gelir ama an gelmez; acilinca yine gelir. K60: oldurme sayisi "ogrenildi" uretmez,
/// gercek tehdide karsi dogru karsilik uretir; uc bilgi ayri okunur. Hub'da defter sayfasinda kenar notu ve durum satiri
/// yazili, "Dene" acik; butun yeni alistirmalarin yankisi dogar. Goruntuler: anaoyun/donan_saniye_*.
/// </summary>
public static partial class AstralGameplayPlaytest
{
    private static readonly List<string> dsStarted = new List<string>();
    private static readonly List<(string id, bool skipped)> dsFinished = new List<(string, bool)>();
    private static readonly HashSet<string> dsOwners = new HashSet<string>();

    private static void DsOnStart(string id) => dsStarted.Add(id);
    private static readonly List<float> dsThaw = new List<float>();
    // An biterken (cozulme istegi verildikten hemen sonra) hiz okunur: yuklu makinede iki kare 0,6 sn'den uzun surebilir,
    // sonradan okunan hiz cozulmeyi kacirir (ds5 kosusu).
    private static void DsOnFinish(string id, bool skipped)
    {
        dsFinished.Add((id, skipped));
        dsThaw.Add(GamePause.IsPaused ? 0f : Time.timeScale);
    }

    private const string DsAutoKey = "TempoBlade.DonanSaniyeOtomatik";
    private static bool dsAutoHad, dsAutoWas;

    /// <summary>K59 ayarini senaryodan onceki haline dondurur (editorun PlayerPrefs'i oyuncununkiyle ortak olabilir).</summary>
    private static void DsRestoreAuto()
    {
        if (dsAutoHad) TempoSettings.DonanSaniyeOtomatik = dsAutoWas;
        else PlayerPrefs.DeleteKey(DsAutoKey);
    }

    /// <summary>En az bu kadar gercek saniye VE bu kadar kare bekler (yuklu makinede sanal tusun birakildigindan emin olmak icin).</summary>
    private static IEnumerator DsWait(double seconds, int frames)
    {
        double until = EditorApplication.timeSinceStartup + seconds;
        int frame = Time.frameCount + frames;
        while (EditorApplication.timeSinceStartup < until || Time.frameCount < frame) yield return null;
    }

    private static IEnumerator DonanSaniyeScenario()
    {
        report["schema"] = "tb.donan-saniye/1";
        report["generatedAt"] = System.DateTime.Now.ToString("s");
        yield return Until(() => Player() != null && SaveManager.Instance != null && RoomManager.Instance != null, 60);
        if (Player() == null || SaveManager.Instance == null)
        {
            Check("oyunAcildi", false);
            yield break;
        }
        Check("ds:batchBastirmasiYok", !DonanSaniye.SuppressedInBatch);
        report["ds:ayarOnceden"] = PlayerPrefs.HasKey("TempoBlade.DonanSaniye") ? (object)TempoSettings.DonanSaniye : "yok (varsayilan)";
        Check("ds:ayarVarsayilanAcik", PlayerPrefs.HasKey("TempoBlade.DonanSaniye") || TempoSettings.DonanSaniye);
        TempoSettings.DonanSaniye = true;
        // K59: ilerleme ayari hic yazilmamissa varsayilan ELLE'dir. Onceki deger sonda geri yuklenir.
        dsAutoHad = PlayerPrefs.HasKey(DsAutoKey);
        dsAutoWas = TempoSettings.DonanSaniyeOtomatik;
        report["ds:ilerlemeOnceden"] = dsAutoHad ? (dsAutoWas ? "otomatik" : "elle") : "yok (varsayilan)";
        PlayerPrefs.DeleteKey(DsAutoKey);
        Check("ds:ilerlemeVarsayilanElle", !TempoSettings.DonanSaniyeOtomatik);
        DonanSaniye.Started -= DsOnStart;
        DonanSaniye.Started += DsOnStart;
        DonanSaniye.Finished -= DsOnFinish;
        DonanSaniye.Finished += DsOnFinish;
        dsStarted.Clear();
        dsFinished.Clear();
        dsThaw.Clear();
        SaveData d = SaveManager.Instance.data;
        TempoPediaSaveState s = TempoPediaBook.State;
        DonanSaniyeRules.ResetShown(s, d.totalRunsPlayed); // ayni test kaydinda onceki kosudan kalan bayrak olmasin
        report["ds:kosuSayisi"] = d.totalRunsPlayed;

        // Hub: an yok (tehdit yok, kural da Hub'da calismaz).
        SceneManager.LoadScene("Hub");
        yield return Until(() => Object.FindAnyObjectByType<HubManager>() != null, 15);
        yield return Seconds(1.0);
        yield return F8();
        yield return Seconds(1.0);
        Check("ds:hubdaAnYok", DonanSaniye.PlayCount == 0 && !DonanSaniye.Active);
        Object.FindAnyObjectByType<HubManager>().StartRun();
        yield return Until(() => Look() != null && Look().Open && Player() != null && AstralRoom.Current != null, 20);
        keepAlive = true;
        report["ds:oda"] = AstralRoom.Current != null ? AstralRoom.Current.name : null;

        // 1) Dogal an: oyuncu durur, ilk odanin dusmanlari saldirir.
        var durumlar = new HashSet<string>();
        yield return DsWaitMoment(40f, durumlar);
        report["ds:durumlar"] = string.Join(" | ", durumlar);
        Check("ds:dogalTetik", DonanSaniye.Active, DonanSaniye.Active ? DonanSaniye.LastId
            : "dusman " + EnemyBase.ActiveEnemies.Count + ", tehdit " + OpenThreatCount() + ", durum " + DonanSaniye.Durum);
        if (!DonanSaniye.Active)
        {
            DsRestoreAuto();
            yield break;
        }
        Check("ds:elle:varsayilanIleAcildi", !DonanSaniye.AutoAdvance);
        string first = DonanSaniye.Current.id;
        report["ds:ilkAn"] = first;
        Check("ds:ilkAnIlkOdadan", new[] { DonanSaniyeRules.Er, DonanSaniyeRules.Atilgan, DonanSaniyeRules.Buyucu, DonanSaniyeRules.Kor,
            DonanSaniyeRules.Kizil }.Contains(first), first);
        float gameAt = Time.time;
        int frameAt = Time.frameCount;
        yield return Seconds(0.6);
        Check("ds:zamanDurdu", Time.timeScale == 0f && Mathf.Approximately(Time.time, gameAt) && GamePause.IsPaused,
            "timeScale " + Time.timeScale + ", oyunZamani " + (Time.time - gameAt).ToString("F3") + ", kare " + (Time.frameCount - frameAt));
        Check("ds:kartVeHalkaGorunur", DonanSaniye.ViewVisible);
        Check("ds:tehditAcik", OpenThreatCount() > 0, OpenThreatCount());
        yield return DsShot("donan_saniye_01_" + first);
        // K59 elle ilerleme: otomatik sure (2,8 sn) coktan dolsa da an kapanmaz, oyun durmus kalir; yazi tamamdir.
        yield return Seconds(DonanSaniye.Ayar.holdSeconds + 0.8);
        Check("ds:elle:sureDolsaDaKapanmaz", DonanSaniye.Active && dsFinished.Count == 0 && GamePause.IsPaused && DonanSaniye.ViewVisible);
        Check("ds:elle:yaziKendiSuresindeTamam", DonanSaniye.TextComplete);
        AstralSliceInputRig.Tap(Key.Space);
        yield return Until(() => !DonanSaniye.Active, 3);
        Check("ds:elle:yaziTamamkenTekGirdiKapatir", !DonanSaniye.Active && dsFinished.Count == 1 && dsFinished[0].skipped,
            DonanSaniye.LastRealSeconds.ToString("F2"));
        float thaw = dsThaw.Count > 0 ? dsThaw[0] : -1f;
        report["ds:cozulmeHizi"] = thaw;
        Check("ds:zamanCozulerekDoner", thaw > 0f && thaw < 1f, thaw);
        yield return Seconds(1.2);
        Check("ds:zamanTamDoner", Time.timeScale > 0.9f || (HitStopManager.Instance != null && HitStopManager.Instance.IsActive), Time.timeScale);
        DonanSaniyeAn a1 = DonanSaniyeRules.Get(first);
        PediaPage page1 = TempoPediaCatalog.Get(a1.pageId);
        PediaLine note1 = page1?.lines.FirstOrDefault(l => l.gate == PediaGate.Moment && l.counter == DonanSaniyeRules.LineKey(first));
        Check("ds:deftereYazildi", s.HasFlag(DonanSaniyeRules.ShownFlag(first)) && note1 != null
            && PediaRules.LineOpen(page1, note1, s, TempoPediaBook.Tuning), a1.pageId);
        Check("ds:tavanSayaci", s.Count(DonanSaniyeRules.ShownCount) == 1 && DonanSaniye.ShownThisRun == 1);

        // Aralik dolmadan ikinci an yok (25 sn); sonra aralik kisaltilir: ayni an tekrar gelmez.
        yield return Seconds(4.0);
        Check("ds:aralikIcindeAnYok", dsStarted.Count == 1, dsStarted.Count);
        DonanSaniye.Ayar.minGapSeconds = 0f;
        DonanSaniye.Ayar.perRunCap = 99;

        // 2) K59 iki adim: siradaki an (dogal; gelmezse elle). Yazi suresi uzatilir ki "yazi suruyor" durumu kare hizindan
        // bagimsiz olsun: ilk Bosluk yaziyi tamamlar (an surer), sonraki AYRI Bosluk kapatir.
        DonanSaniye.Ayar.typeSeconds = 600f;
        yield return DsWaitMoment(20f, null);
        if (!DonanSaniye.Active) ForceMoment(DonanSaniyeRules.Kizil);
        Check("ds:ikinciAnFarkli", DonanSaniye.Active && DonanSaniye.Current.id != first, DonanSaniye.Current?.id);
        report["ds:ikinciAn"] = DonanSaniye.Current?.id;
        yield return DsWait(0.8, 8);
        Check("ds:elle:yaziSuruyor", DonanSaniye.Active && !DonanSaniye.TextComplete);
        AstralSliceInputRig.Tap(Key.Space);
        yield return Until(() => DonanSaniye.TextComplete || !DonanSaniye.Active, 3);
        Check("ds:elle:ilkGirdiYaziyiTamamlar", DonanSaniye.Active && DonanSaniye.TextComplete);
        yield return DsWait(0.8, 8);
        Check("ds:elle:ilkGirdiKapatmaz", DonanSaniye.Active && GamePause.IsPaused);
        AstralSliceInputRig.Tap(Key.Space);
        yield return Until(() => !DonanSaniye.Active, 3);
        Check("ds:elle:ikinciAyriGirdiKapatir", !DonanSaniye.Active && DonanSaniye.LastSkipped, DonanSaniye.LastRealSeconds.ToString("F2"));
        Check("ds:atlayincaOyunSurer", !GamePause.IsPaused);

        // 2b) K59 basili girdi: saldiri tusu (sol fare) an ACILIRKEN basiliysa o basis ne tamamlar ne kapatir; birakilip
        // yeniden basilmasi gerekir. Araya dogal an girmesin diye ayar kapatilir (elle baslatma ayara bakmaz).
        TempoSettings.DonanSaniye = false;
        yield return DsWait(0.5, 8);
        if (DonanSaniye.Active) DonanSaniye.Skip();
        yield return DsWait(0.2, 4);
        AstralSliceInputRig.ClickLeft(1000000);
        yield return DsWait(0.3, 6); // basis kenari an acilmadan once gecsin
        ForceMoment(DonanSaniyeRules.Suikastci);
        bool heldAtOpen = DonanSaniye.Active;
        yield return DsWait(1.2, 10);
        Check("ds:elle:basiliGirdiTamamlamazKapatmaz", heldAtOpen && DonanSaniye.Active && !DonanSaniye.TextComplete);
        AstralSliceInputRig.ReleaseAll();
        yield return DsWait(0.4, 8);
        Check("ds:elle:birakmakIlerletmez", DonanSaniye.Active && !DonanSaniye.TextComplete);
        AstralSliceInputRig.ClickLeft();
        yield return Until(() => DonanSaniye.TextComplete || !DonanSaniye.Active, 3);
        Check("ds:elle:birakipBasincaTamamlar", DonanSaniye.Active && DonanSaniye.TextComplete);
        yield return DsWait(0.8, 8);
        AstralSliceInputRig.ClickLeft();
        yield return Until(() => !DonanSaniye.Active, 3);
        Check("ds:elle:yenidenBasincaKapatir", !DonanSaniye.Active && DonanSaniye.LastSkipped);
        AstralSliceInputRig.ReleaseAll();
        DonanSaniye.Ayar.typeSeconds = DonanSaniyeAyar.Default.typeSeconds;
        TempoSettings.DonanSaniye = true;

        // 3) Esc atlar, duraklatma menusu acilmaz.
        yield return Seconds(0.5);
        if (!DonanSaniye.Active) ForceMoment(DonanSaniyeRules.Nisanci);
        yield return Seconds(0.6);
        AstralSliceInputRig.Tap(Key.Escape);
        yield return Until(() => !DonanSaniye.Active, 2);
        yield return Seconds(0.3);
        Check("ds:EscIleAtlanir", !DonanSaniye.Active && DonanSaniye.LastSkipped);
        Check("ds:EscMenuyuAcmaz", PauseManager.Instance == null || !PauseManager.Instance.IsMenuOpen);
        if (PauseManager.Instance != null && PauseManager.Instance.IsMenuOpen) PauseManager.Instance.TogglePause();
        yield return Seconds(0.3);

        // 4) Ayardan kapali: tehditler gelir, an gelmez. Gosterilenler sifirlanir ki gelecek an kalsin.
        TempoSettings.DonanSaniye = false;
        DonanSaniyeRules.ResetShown(s, d.totalRunsPlayed);
        int playsOff = DonanSaniye.PlayCount;
        int threatsSeen = 0;
        double offUntil = EditorApplication.timeSinceStartup + 8.0;
        double nudgeAt = EditorApplication.timeSinceStartup + 2.0;
        while (EditorApplication.timeSinceStartup < offUntil)
        {
            threatsSeen = Mathf.Max(threatsSeen, OpenThreatCount());
            if (threatsSeen == 0 && EditorApplication.timeSinceStartup > nudgeAt) { DsNearEnemy(); nudgeAt += 3.0; }
            yield return null;
        }
        Check("ds:kapaliykenAnYok", DonanSaniye.PlayCount == playsOff && !DonanSaniye.Active, DonanSaniye.PlayCount - playsOff);
        Check("ds:kapaliykenTehditVardi", threatsSeen > 0, threatsSeen);
        TempoSettings.DonanSaniye = true;
        yield return DsWaitMoment(20f, null);
        Check("ds:acilincaYineGelir", DonanSaniye.Active, DonanSaniye.Current?.id);
        if (DonanSaniye.Active)
        {
            string id3 = DonanSaniye.Current.id;
            if (id3 != first) yield return DsShot("donan_saniye_02_" + id3);
            DonanSaniye.Skip();
        }
        yield return Seconds(0.3);

        // 4b) K59 otomatik ilerleme (istege bagli ayar): an okuma suresi dolunca kendiliginden biter; sure ayni (2,8 sn).
        TempoSettings.DonanSaniye = false; // elle baslatilan anlarin arasina dogal an girmesin (PlayForTest ayara bakmaz)
        yield return DsWait(0.4, 6);
        if (DonanSaniye.Active) DonanSaniye.Skip();
        yield return DsWait(0.2, 4);
        TempoSettings.DonanSaniyeOtomatik = true;
        int finishedBefore = dsFinished.Count;
        ForceMoment(DonanSaniyeRules.Kizil);
        Check("ds:otomatik:ayarlaAcildi", DonanSaniye.Active && DonanSaniye.AutoAdvance);
        yield return Until(() => !DonanSaniye.Active, 8);
        Check("ds:otomatik:kendiligindenBiter", !DonanSaniye.Active && dsFinished.Count == finishedBefore + 1
            && !dsFinished[dsFinished.Count - 1].skipped, DonanSaniye.LastRealSeconds.ToString("F2"));
        Check("ds:otomatik:sureYaklasikTutar", DonanSaniye.LastRealSeconds >= DonanSaniye.Ayar.holdSeconds - 0.1f
            && DonanSaniye.LastRealSeconds <= DonanSaniye.Ayar.holdSeconds + 2.0f, DonanSaniye.LastRealSeconds.ToString("F2"));
        yield return Seconds(0.8);

        // 4c) K60: oldurme ogretmez, gercek tehdide karsi dogru karsilik ogretir; uc bilgi ayri okunur.
        yield return DsOgrenme(s);

        // 5) Bir tehdit turu icin butun anlar elle: her biri gorunur, biter, deftere yazilir (gorunum her konumda kurulur).
        // Otomatik ilerleme acik kalir: on an da kendi suresinde kapanir.
        DonanSaniye.Ayar.holdSeconds = 0.8f;
        foreach (DonanSaniyeAn a in DonanSaniyeRules.Anlar)
        {
            ForceMoment(a.id);
            yield return Seconds(0.2);
            bool visible = DonanSaniye.ViewVisible;
            yield return Until(() => !DonanSaniye.Active, 3);
            Check("ds:elle:" + a.id, visible && !DonanSaniye.Active && s.Count(DonanSaniyeRules.LineKey(a.id)) >= 1);
        }
        DonanSaniye.Ayar = DonanSaniyeAyar.Default;
        TempoSettings.DonanSaniye = true;
        TempoSettings.DonanSaniyeOtomatik = false;
        keepAlive = false;

        // 6) Hub: defter sayfasi kenar notunu gosterir, "Dene" acik; yeni alistirmalarin yankisi dogar.
        SceneManager.LoadScene("Hub");
        yield return Until(() => Object.FindAnyObjectByType<HubManager>() != null && Player() != null, 15);
        yield return Seconds(1.5);
        Check("ds:hubaDonunceDurmaz", !DonanSaniye.Active);
        Check("ds:panelAcildi", TempoPediaPanel.Open(a1.pageId) && TempoPediaPanel.IsOpen, TempoPediaPanel.CurrentPageId);
        yield return Seconds(0.4);
        int openLines = page1.lines.Count(l => PediaRules.LineOpen(page1, l, s, TempoPediaBook.Tuning));
        Check("ds:panelNotuCizer", TempoPediaPanel.ShownLines == openLines && openLines >= 2, TempoPediaPanel.ShownLines + "/" + openLines);
        Check("ds:panelDeneVar", !string.IsNullOrEmpty(TempoPediaPanel.TrialButtonLabel), TempoPediaPanel.TrialButtonLabel);
        // K60: sayfa uc bilgiyi ayri yazar; bu an gosterildi (5. adimda), satir kurallarin urettigiyle ayni.
        Check("ds:k60:panelDurumSatiri", TempoPediaPanel.MomentStatus != null && TempoPediaPanel.MomentStatus == DonanSaniyeRules.StatusLine(a1, s)
            && TempoPediaPanel.MomentStatus.Contains("gösterildi"), TempoPediaPanel.MomentStatus);
        GameObject panelRoot = TempoPediaPanel.Root;
        yield return DsShotCanvas(panelRoot != null ? panelRoot.GetComponent<Canvas>() : null, "donan_saniye_03_defter_" + first);
        TempoPediaPanel.Close();
        yield return Seconds(0.4);

        foreach (PediaTrial t in TempoPediaCatalog.Trials.Where(x => x.track == TempoPediaCatalog.TrackMoment))
        {
            bool started = TempoPediaPanel.StartTrial(t);
            yield return Seconds(0.6);
            EnemyBase echo = TempoPediaTrials.CurrentEcho;
            string type = echo != null && echo.EnemyData != null ? echo.EnemyData.name : null;
            Check("ds:dene:" + t.id, started && TempoPediaTrials.Active && type == t.echoEnemy, type);
            if (t.id == TempoPediaCatalog.TrialRed && echo != null)
            {
                yield return Seconds(1.2);
                Shot("donan_saniye_04_dene_kizil");
            }
            TempoPediaTrials.Cancel();
            yield return Seconds(0.4);
        }
        Check("ds:hubdaHalaAnYok", !DonanSaniye.Active);
        report["ds:anlar"] = dsStarted.ToList();
        DonanSaniye.Started -= DsOnStart;
        DonanSaniye.Finished -= DsOnFinish;
        DsRestoreAuto();
        // Cozum durumu belgesindeki acik Play Mode grubu (AstralGameplayPlaytest.AcikGruplar.cs).
        yield return Acik8Pedia();
        Check("senaryoBitti", true);
    }

    /// <summary>
    /// K60: sahnedeki gercek bir Er uzerinde. Oldurme sayaci ne kadar yuksek olursa olsun an "ogrenildi" olmaz ve kapanmaz;
    /// Er'in (sentetik, hemen cozulen) Parry'lenir tehdidine Parry olgusu esik kadar gelince "ogrenildi" olur, "gosterildi"
    /// olmadan. Tehditsiz Parry olgusu sayilmaz. Defter durumu (sayac ve bayraklar) sonda aynen geri yuklenir.
    /// </summary>
    private static IEnumerator DsOgrenme(TempoPediaSaveState s)
    {
        DonanSaniyeAn er = DonanSaniyeRules.Get(DonanSaniyeRules.Er);
        EnemyBase owner = Living().FirstOrDefault(e => e.IsAlive && TempoPediaBook.KeyOf(e) == er.enemyKey);
        Check("ds:k60:erSahnede", owner != null, string.Join(",", Living().Select(e => TempoPediaBook.KeyOf(e) ?? "?")));
        if (owner == null) yield break;
        string snapshot = JsonUtility.ToJson(s);
        var tehdit = new DonanSaniyeTehdit { ownerKey = er.enemyKey, parryable = true, age = 1f, timeToHit = 1f };

        // Temiz zemin: bu anin bayraklari ve basari sayaci yok, "Yeniden goster" isareti yok; yalniz cok oldurme var.
        s.flags.RemoveAll(f => f == DonanSaniyeRules.ShownFlag(er.id) || f == DonanSaniyeRules.KnownFlag(er.id)
                               || f == DonanSaniyeRules.EncounterFlag(er.id) || f == DonanSaniyeRules.ReteachFlag);
        s.counts.RemoveAll(c => c != null && c.id == DonanSaniyeRules.SuccessKey(er.id));
        s.Raise(PediaRules.KillKey(er.enemyKey), 200);
        Check("ds:k60:oldurmeOgretmez", !DonanSaniyeRules.Learned(er, s) && DonanSaniyeRules.Encountered(er, s) && !DonanSaniyeRules.Shown(er, s),
            s.Count(PediaRules.KillKey(er.enemyKey)));
        Check("ds:k60:oldurmeAniKapatmaz", DonanSaniyeRules.Pick(DonanSaniyeRules.Anlar, tehdit, s, DonanSaniye.Ayar)?.id == er.id
            && DonanSaniyeRules.KnownMatch(DonanSaniyeRules.Anlar, tehdit, s, DonanSaniye.Ayar) == null);

        int ownerId = ThreatBridge.EntityId(owner);
        ThreatQuality quality = ThreatBridge.QualityOf(owner);
        CombatCore.Publish(CombatFactKind.Parry, CombatCore.Facts.NewRoot(), 0f, 0, ownerId, quality, owner);
        Check("ds:k60:tehditsizParrySayilmaz", DonanSaniyeRules.Successes(er, s) == 0, DonanSaniyeRules.Successes(er, s));

        int need = DonanSaniyeRules.LearnThreshold(er);
        report["ds:k60:erEsigi"] = need;
        for (int i = 0; i < need; i++)
        {
            float now = CombatCore.Now;
            int id = CombatCore.Threats.Issue(ThreatInfo.Melee(ownerId, ThreatWeight.Light, quality, "ds.k60"), now, now + 0.4f);
            CombatCore.Threats.Defend(id, ThreatOutcome.Parried, now);
            CombatCore.Publish(CombatFactKind.Parry, CombatCore.Facts.NewRoot(), 0f, id, ownerId, quality, owner);
            if (i == 0)
                Check("ds:k60:basariOlgusuSayilir", DonanSaniyeRules.Successes(er, s) == 1 && (need == 1 || !DonanSaniyeRules.Learned(er, s)),
                    DonanSaniyeRules.Successes(er, s));
            yield return null;
        }
        Check("ds:k60:mekanikBasariOgretir", need > 0 && DonanSaniyeRules.Learned(er, s), DonanSaniyeRules.Successes(er, s) + "/" + need);
        Check("ds:k60:ucDurumAyri", DonanSaniyeRules.Encountered(er, s) && !DonanSaniyeRules.Shown(er, s) && DonanSaniyeRules.Learned(er, s),
            DonanSaniyeRules.StatusLine(er, s));
        Check("ds:k60:ogrenilenAnSessizKapanir", DonanSaniyeRules.Pick(DonanSaniyeRules.Anlar, tehdit, s, DonanSaniye.Ayar) == null
            && DonanSaniyeRules.KnownMatch(DonanSaniyeRules.Anlar, tehdit, s, DonanSaniye.Ayar)?.id == er.id);

        JsonUtility.FromJsonOverwrite(snapshot, s);
        s.Ensure();
        TempoPediaBook.NotifyChanged();
        yield return Seconds(0.6); // sentetik Parry'nin darbe hissi (yavas akis) sonsun
    }

    private static int OpenThreatCount()
    {
        var list = new List<ThreatRecord>();
        CombatCore.Threats?.CollectOpen(list);
        return list.Count;
    }

    private static void ForceMoment(string id)
    {
        EnemyBase e = Living().FirstOrDefault();
        DonanSaniye.PlayForTest(id, e);
    }

    /// <summary>
    /// Donmus kare + donan saniye katmani tek goruntude: oyun kamerasi bir hedef dokuya cizer, katman o kameraya baglanir
    /// (batchmode'da ekran ustu tuval yakalanmaz). Konumlar hedefin boyunda hesaplansin diye birkac kare beklenir.
    /// </summary>
    /// <summary>Dogal an bekler. Uc saniye tehdit gelmezse oyuncuyu en yakin dusmanin yanina koyar (dusman onu
    /// fark etmeyebilir); ani yine dusmanin gercek saldirisi tetikler.</summary>
    private static IEnumerator DsWaitMoment(float seconds, HashSet<string> durumlar)
    {
        float start = Time.realtimeSinceStartup, quietSince = start;
        while (!DonanSaniye.Active && Time.realtimeSinceStartup - start < seconds)
        {
            if (durumlar != null && durumlar.Count < 40) durumlar.Add(DonanSaniye.Durum);
            if (OpenThreatCount() > 0) quietSince = Time.realtimeSinceStartup;
            else if (Time.realtimeSinceStartup - quietSince > 3f)
            {
                DsNearEnemy();
                quietSince = Time.realtimeSinceStartup;
            }
            yield return null;
        }
    }

    private static void DsNearEnemy()
    {
        if (Player() == null) return;
        Vector2 p = Player().transform.position;
        EnemyBase best = null;
        float bestD = float.MaxValue;
        foreach (EnemyBase e in EnemyBase.ActiveEnemies)
        {
            if (e == null || !e.IsAlive) continue;
            float dd = Vector2.Distance(p, e.transform.position);
            if (dd < bestD) { bestD = dd; best = e; }
        }
        if (best == null || bestD < 3f) return;
        Vector2 at = (Vector2)best.transform.position + (p - (Vector2)best.transform.position).normalized * 2.4f;
        PlacePlayer(at);
        report["ds:yaklastirma"] = (report.TryGetValue("ds:yaklastirma", out object n) ? (int)n : 0) + 1;
    }

    private static IEnumerator DsShot(string name)
    {
        Camera cam = IsoStage.ActiveCamera != null ? IsoStage.ActiveCamera : Camera.main;
        Canvas canvas = DonanSaniye.ViewCanvas;
        if (cam == null || canvas == null) { Check("goruntu:" + name, false, "kamera ya da tuval yok"); yield break; }
        const int W = 1600, H = 900;
        var rt = new RenderTexture(new RenderTextureDescriptor(W, H, GraphicsFormat.R8G8B8A8_SRGB, 24) { msaaSamples = 1, sRGB = true });
        var ui = new RenderTexture(new RenderTextureDescriptor(W, H, GraphicsFormat.R8G8B8A8_SRGB, 24) { msaaSamples = 1, sRGB = true });
        rt.Create();
        ui.Create();
        RenderTexture prevTarget = cam.targetTexture;
        RenderMode mode = canvas.renderMode;

        // Sahne kamerasi yalniz 3B katmanlarini cizer (maske ve cizici filtresi): an katmani ayri bir kamerayla
        // once siyah, sonra beyaz zeminde cizilir; ikisinin farki saydamligi verir, katman oyun karesine birebir bindirilir.
        // Oyun kamerasi ayni boyutta hedefe cizmeyi surdurur ki gorunum ekran konumlarini bu boyuta gore kursun.
        cam.targetTexture = rt;
        var uiCam = new GameObject("DsShotUiCamera").AddComponent<Camera>();
        uiCam.transform.position = new Vector3(0f, 5000f, 0f);
        uiCam.orthographic = true;
        uiCam.clearFlags = CameraClearFlags.SolidColor;
        uiCam.cullingMask = ~0;
        uiCam.targetTexture = ui;
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = uiCam;
        canvas.planeDistance = 5f;

        uiCam.backgroundColor = new Color(0f, 0f, 0f, 0f);
        for (int i = 0; i < 4; i++) yield return null;
        Canvas.ForceUpdateCanvases();
        Texture2D game = DsRead(rt, W, H);
        Texture2D black = DsRead(ui, W, H);
        uiCam.backgroundColor = new Color(1f, 1f, 1f, 0f);
        for (int i = 0; i < 2; i++) yield return null;
        Texture2D white = DsRead(ui, W, H);

        Color32[] g = game.GetPixels32(), k = black.GetPixels32(), w = white.GetPixels32();
        double cover = 0;
        for (int i = 0; i < g.Length; i++)
        {
            // Normal karistirmada: siyah = c*a, beyaz = c*a + (1-a)*255 -> 1-a = (beyaz-siyah)/255.
            float inv = Mathf.Clamp01(((w[i].r - k[i].r) + (w[i].g - k[i].g) + (w[i].b - k[i].b)) / (3f * 255f));
            g[i] = new Color32((byte)Mathf.Min(255f, k[i].r + inv * g[i].r), (byte)Mathf.Min(255f, k[i].g + inv * g[i].g),
                (byte)Mathf.Min(255f, k[i].b + inv * g[i].b), 255);
            cover += 1f - inv;
        }
        cover /= g.Length;
        game.SetPixels32(g);
        game.Apply(false, false);
        string path = AssetStudioCapture.WritePng(game, Shots + "/" + name + ".png");
        report["ds:katmanOrtuyor:" + name] = cover;
        Check("goruntu:" + name, cover > 0.05, path + " katman ortusu " + cover.ToString("F2"));
        Object.DestroyImmediate(game);
        Object.DestroyImmediate(black);
        Object.DestroyImmediate(white);
        canvas.renderMode = mode;
        canvas.worldCamera = null;
        cam.targetTexture = prevTarget;
        uiCam.targetTexture = null;
        Object.Destroy(uiCam.gameObject);
        rt.Release();
        ui.Release();
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(ui);
        yield return null;
    }

    private static Texture2D DsRead(RenderTexture rt, int w, int h)
    {
        RenderTexture prevActive = RenderTexture.active;
        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
        tex.Apply(false, false);
        RenderTexture.active = prevActive;
        return tex;
    }

    /// <summary>Ekran ustu tuvali gecici kameraya baglayip cizer (defter penceresi).</summary>
    private static IEnumerator DsShotCanvas(Canvas canvas, string name)
    {
        if (canvas == null) { Check("goruntu:" + name, false, "tuval yok"); yield break; }
        canvas = canvas.rootCanvas;
        RenderMode mode = canvas.renderMode;
        var camera = new GameObject("DsShotCamera").AddComponent<Camera>();
        camera.transform.position = new Vector3(0f, 5000f, 0f);
        camera.orthographic = true;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.10f, 0.09f, 0.13f);
        camera.targetTexture = new RenderTexture(1600, 900, 24);
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = camera;
        canvas.planeDistance = 5f;
        for (int i = 0; i < 3; i++) yield return null;
        Canvas.ForceUpdateCanvases();
        AssetStudioCapture.CaptureInfo info = AssetStudioCapture.CaptureCamera(camera, 1600, 900, Shots + "/" + name + ".png", 0);
        Check("goruntu:" + name, info.ok, info.error);
        canvas.renderMode = mode;
        canvas.worldCamera = null;
        RenderTexture target = camera.targetTexture;
        camera.targetTexture = null;
        Object.Destroy(camera.gameObject);
        Object.Destroy(target);
        for (int i = 0; i < 3; i++) yield return null;
    }
}
