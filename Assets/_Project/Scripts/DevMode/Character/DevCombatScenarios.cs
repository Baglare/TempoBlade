#if UNITY_EDITOR || DEVELOPMENT_BUILD || TB_SMOKE
using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>
/// Savas inceleme senaryolari (K20, K49). Sorunu DUZELTMEZ: gercek silahi kusanir, kuklayi dogurur, gercek eylem kapisindan
/// (PlayerActionDriver.Request) saldirir ve olcer. Saldirilar nisan yonune dogurulan kuklaya yapilir: senaryo paneli kapatir
/// (panel ustundeki imlec oyuncu girdisini tutar), olcum bitene kadar fare oynatilmamalidir. Sonuc DevScenarios durum
/// satirinda ve olay kaydinda; ayrintili satirlar Savas > Zaman cizelgesi'nde.
/// </summary>
public static class DevCombatScenarios
{
    public const string FayHattiId = "K20-fay-hatti";
    public const string IgneIkizId = "K49-igne-ikiz";
    public const string BabaId = "K49-babanin-boynuzu";

    // ---- ortak otomatik saldiri durumu
    public static bool Running { get; private set; }
    public static string RunningId { get; private set; } = "";
    public static int Requested { get; private set; }
    public static int Accepted { get; private set; }
    public static int Rejected { get; private set; }
    public static string LastRejection { get; private set; } = "";
    private static Coroutine routine;

    // ---- K20 olcumleri
    private static FayHattiKit fayKit;
    private static int fayArtciBase;
    private static readonly HashSet<int> fayHeavy = new HashSet<int>();
    private static readonly HashSet<int> fayHeavyT2 = new HashSet<int>();
    private static readonly HashSet<int> fayHeavyT2Armed = new HashSet<int>();
    private static readonly Dictionary<int, bool> fayArmedAtStart = new Dictionary<int, bool>();
    private static PlayerCombat fayBound;
    private static EnemyBase fayDummy;
    private static string faySetup = "";

    // ---- K49 olcum araliklari (DevAttackRecorder.Rec.n > baslangic)
    private static readonly Dictionary<string, int> firstRecOf = new Dictionary<string, int>();
    private static readonly Dictionary<string, int> lastRecOf = new Dictionary<string, int>();
    private static string k49Setup = "", babaSetup = "";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Running = false; RunningId = ""; Requested = Accepted = Rejected = 0; LastRejection = ""; routine = null;
        fayKit = null; fayArtciBase = 0; fayHeavy.Clear(); fayHeavyT2.Clear(); fayHeavyT2Armed.Clear(); fayArmedAtStart.Clear();
        fayBound = null; fayDummy = null; faySetup = "";
        firstRecOf.Clear(); lastRecOf.Clear(); k49Setup = ""; babaSetup = "";
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Register()
    {
        DevScenarios.Register(new DevScenarios.Scenario
        {
            id = FayHattiId,
            title = "K20 · Fay Hattı artçısı (S12: T2+ her uygun ağır isabette)",
            what = "Fay Hattı'nı kuşanır (Destansı altıysa Destansı yapar: Ses katmanı), Tempo'yu T2'de tutar, nişan yönüne kukla doğurur ve " +
                   "16 gerçek saldırı yapar. Sayar: ağır isabetli saldırı, T2+ olanlar, saldırı başında 'Artçı hazır' olanlar ve kitin artçı " +
                   "sayacı (FayHattiKit.ArtciCount). Panel kapanır; ölçüm bitene kadar fareyi oynatma.",
            run = RunFayHatti,
            status = StatusFayHatti,
        });
        DevScenarios.Register(new DevScenarios.Scenario
        {
            id = IgneIkizId,
            title = "K49 · İğne ve İkiz Kıymık 3./4. adım temas zamanı",
            what = "Sırayla İğne ve İkiz Kıymık'ı kuşanır, T0'da kuklaya iki tam kombo saldırır. Her adım için görsel darbe (klip × " +
                   "darbe noktası / hız) ile ilk mekanik temas (OnAttackHit) arasındaki farkı ms olarak verir. Panel kapanır.",
            run = () => Start(IgneIkizId, IgneIkizRoutine()),
            status = StatusIgneIkiz,
        });
        DevScenarios.Register(new DevScenarios.Scenario
        {
            id = BabaId,
            title = "K49 · Babanın Boynuzu animasyon uyuşmazlığı",
            what = "Babanın Boynuzu (Alınan) kuşanılır, T0'da iki kombo saldırılır. Hangi klibin oynadığını (beklenen yedek: Hero_Slash1), " +
                   "oynatma hızını ve görsel darbe ile mekanik temas farkını raporlar. Panel kapanır.",
            run = () => Start(BabaId, BabaRoutine()),
            status = StatusBaba,
        });
    }

    // ───────────────────────── ortak ─────────────────────────

    private static string Start(string id, IEnumerator body)
    {
        if (DevModeRoot.Instance == null) return "Developer Mode kökü yok.";
        if (DevPlayer.Combat == null) return "Sahnede oyuncu yok (Hub ya da temizlenmiş oda gerekli).";
        Stop();
        Running = true;
        RunningId = id;
        Requested = Accepted = Rejected = 0;
        LastRejection = "";
        DevModeRoot.Instance.SetOpen(false); // panel ustundeki imlec girdiyi tutar (GameplayInputBlock)
        GUIUtility.keyboardControl = 0;
        routine = DevModeRoot.Instance.StartCoroutine(Wrap(body));
        return "başladı (panel kapandı; F12 ile aç, fareyi oynatma)";
    }

    /// <summary>Calisan senaryoyu durdurur (tutulan kademe birakilir).</summary>
    public static void Stop()
    {
        if (routine != null && DevModeRoot.Instance != null) DevModeRoot.Instance.StopCoroutine(routine);
        routine = null;
        if (Running) DevCharacterOps.SetHoldTier(-1, out _);
        Running = false;
    }

    private static IEnumerator Wrap(IEnumerator body)
    {
        while (true)
        {
            object cur;
            try
            {
                if (!DevSession.IsTest) { DevEventLog.Add(DevEventLog.Cat.Dev, "Senaryo durdu: test oturumu kapalı."); break; }
                // Donan saniye oyuncu girdisi bekleyerek oyunu durdurur; senaryo girdiyi kendisi surdugu icin ani Esc yoluyla kapatir.
                DevScenarioGuard.Handle(RunningId);
                if (!body.MoveNext()) break;
                cur = body.Current;
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                DevEventLog.Add(DevEventLog.Cat.Dev, "Senaryo hatası (" + RunningId + "): " + e.Message);
                break;
            }
            yield return cur;
        }
        DevCharacterOps.SetHoldTier(-1, out _);
        Running = false;
        routine = null;
        DevEventLog.Add(DevEventLog.Cat.Dev, "Senaryo bitti: " + RunningId + " · istek " + Requested + ", kabul " + Accepted + ", ret " + Rejected);
    }

    private static string GateWhy(PlayerCombat pc)
    {
        if (pc.IsDead) return "oyuncu ölü";
        if (ModalUIManager.HasOpenModal) return "açık pencere";
        if (GameplayInputBlock.Blocked) return "girdi tutuluyor (imleç panelde)";
        if (GameManager.Instance != null && GameManager.Instance.CurrentState != GameManager.GameState.Gameplay)
            return "oyun durumu " + GameManager.Instance.CurrentState;
        if (DevPlayer.Controller != null && DevPlayer.Controller.IsExternallyStaggered) return "sendeleme";
        return "çözücü reddetti";
    }

    /// <summary>
    /// Gercek eylem kapisindan art arda saldiri: her istek bir onceki saldirinin yasal aninda (NextAttackReadyTime) yapilir,
    /// nisan hedefe dogru. beforeEach her istekten once (or. Tempo kademesi) cagrilir.
    /// </summary>
    public static IEnumerator AutoAttack(EnemyBase target, int count, Action beforeEach = null)
    {
        for (int i = 0; i < count; i++)
        {
            PlayerCombat pc = DevPlayer.Combat;
            if (pc == null || target == null || !target.IsAlive) yield break;
            float guard = Time.time + 2.5f;
            while (pc != null && Time.time < guard && (Time.time < pc.NextAttackReadyTime || pc.IsSwinging)) yield return null;
            if (pc == null) yield break;
            beforeEach?.Invoke();
            Vector2 aim = (Vector2)target.transform.position - (Vector2)pc.transform.position;
            PlayerActionDriver d = DevPlayer.Driver;
            if (d == null) { LastRejection = "PlayerActionDriver yok"; yield break; }
            ActionDecision dec = d.Request(ActionKind.Attack, aim.sqrMagnitude > 0.0001f ? aim.normalized : DevPlayer.Aim);
            Requested++;
            if (dec.Accepted || dec.verdict == ActionVerdict.Buffered) Accepted++;
            else { Rejected++; LastRejection = GateWhy(pc); }
            // Baslayan saldirinin seridi gorulsun.
            yield return null;
            yield return null;
            DevDummy.KeepStunned();
        }
        // Son saldirinin temasi ve klip olcumu.
        float end = Time.time + 0.9f;
        while (Time.time < end) yield return null;
    }

    private static EnemyBase FreshDummy(out string why)
    {
        DevDummy.ClearSpawned();
        return DevDummy.SpawnInFront(1.3f, out why);
    }

    // ───────────────────────── K20 Fay Hatti ─────────────────────────

    private static string RunFayHatti()
    {
        PlayerCombat pc = DevPlayer.Combat;
        if (pc == null) return "Sahnede oyuncu yok.";
        WeaponSO w = DevWeaponCatalog.Find(WeaponIds.FayHatti);
        if (w == null) return "Fay Hattı silahı katalogda yok.";
        return Start(FayHattiId, FayRoutine(w));
    }

    private static IEnumerator FayRoutine(WeaponSO w)
    {
        yield return null; // panel kapansin, girdi tutma kalksin
        string why;
        if (WeaponProgressionService.GetWeaponRarity(w) < WeaponRarity.Destansi && !DevCharacterOps.SetRarity(w, WeaponRarity.Destansi, out why))
        { faySetup = "Kurulum hatası: " + why; yield break; }
        if (!DevCharacterOps.EquipWeapon(w, out why)) { faySetup = "Kurulum hatası: " + why; yield break; }
        DevCharacterOps.SetHoldTier(2, out _);
        DevCharacterOps.SetTier(2, out _);
        yield return null;
        EnemyBase dummy = FreshDummy(out why);
        if (dummy == null) { faySetup = "Kurulum hatası: " + why; yield break; }
        PlayerCombat pc = DevPlayer.Combat;
        BindFay(pc, dummy);
        faySetup = "nadirlik " + WeaponRarityRules.GetDisplayName(WeaponProgressionService.GetWeaponRarity(w)) + ", kukla " + DevDummy.LastSource
                   + (fayKit == null ? " · UYARI: etkin kit FayHattiKit değil" : "");
        yield return new WaitForSeconds(0.3f);
        yield return AutoAttack(dummy, 16, () => DevCharacterOps.Tick());
        DevEventLog.Add(DevEventLog.Cat.Dev, "K20: " + StatusFayHatti());
    }

    private static void BindFay(PlayerCombat pc, EnemyBase dummy)
    {
        if (fayBound != null) { fayBound.OnAttackStarted -= FayStarted; fayBound.OnAttackHit -= FayHit; }
        fayBound = pc;
        fayDummy = dummy;
        fayHeavy.Clear(); fayHeavyT2.Clear(); fayHeavyT2Armed.Clear(); fayArmedAtStart.Clear();
        WeaponKitController ctl = DevPlayer.Kit;
        fayKit = ctl != null ? ctl.ActiveKit as FayHattiKit : null;
        fayArtciBase = fayKit != null ? fayKit.ArtciCount : 0;
        if (pc != null) { pc.OnAttackStarted += FayStarted; pc.OnAttackHit += FayHit; }
    }

    private static void FayStarted(PlayerAttackFeedbackData d)
    {
        fayArmedAtStart[d.attackId] = fayKit != null && fayKit.HeavyArmed;
    }

    private static void FayHit(PlayerAttackHitFeedbackData d)
    {
        if (d.enemy == null || d.enemy != fayDummy || !d.isHeavyHit || d.healthDamage <= 0f) return;
        fayHeavy.Add(d.attackId);
        TempoManager tm = TempoManager.Instance;
        if (tm != null && (int)tm.CurrentTier >= 2)
        {
            fayHeavyT2.Add(d.attackId);
            if (fayArmedAtStart.TryGetValue(d.attackId, out bool armed) && armed) fayHeavyT2Armed.Add(d.attackId);
        }
    }

    public static string StatusFayHatti()
    {
        if (fayBound == null) return "Henüz çalıştırılmadı.";
        int artci = fayKit != null && !fayKit.Disposed ? fayKit.ArtciCount - fayArtciBase : -1;
        var sb = new StringBuilder();
        sb.Append(Running && RunningId == FayHattiId ? "[sürüyor] " : "");
        sb.Append("ağır isabetli saldırı ").Append(fayHeavy.Count).Append(" · T2+ ").Append(fayHeavyT2.Count)
          .Append(" (başında Artçı hazır ").Append(fayHeavyT2Armed.Count).Append(") · artçı ");
        sb.Append(artci >= 0 ? artci.ToString() : "Ölçülemedi (kit değişti)");
        if (artci >= 0) sb.Append(" · T2+ ağır isabette artçısız ").Append(Mathf.Max(0, fayHeavyT2.Count - artci));
        sb.Append(" · istek ").Append(Requested).Append("/kabul ").Append(Accepted);
        if (Rejected > 0) sb.Append("/ret ").Append(Rejected).Append(" (").Append(LastRejection).Append(")");
        if (faySetup.Length > 0) sb.Append("\n").Append(faySetup);
        return sb.ToString();
    }

    // ───────────────────────── K49 ─────────────────────────

    private static IEnumerator MeasureWeapon(string weaponId, Action<string> setup)
    {
        WeaponSO w = DevWeaponCatalog.Find(weaponId);
        if (w == null) { setup("silah yok: " + weaponId); yield break; }
        string why;
        // Onceki saldiri (ya da onceki senaryo) bitmeden kusanma reddedilir: en cok 3 sn bekle.
        float wait = Time.realtimeSinceStartup + 3f;
        while (!DevCharacterOps.EquipWeapon(w, out why) && Time.realtimeSinceStartup < wait) yield return null;
        if (DevPlayer.Combat == null || DevPlayer.Combat.currentWeapon != w) { setup("kuşanılamadı: " + why); yield break; }
        DevCharacterOps.SetHoldTier(0, out _);
        DevCharacterOps.SetTier(0, out _);
        yield return null;
        EnemyBase dummy = FreshDummy(out why);
        if (dummy == null) { setup("kukla yok: " + why); yield break; }
        setup("kukla " + DevDummy.LastSource);
        yield return new WaitForSeconds(0.3f);
        PlayerCombat pc = DevPlayer.Combat;
        int combo = pc != null ? Mathf.Max(1, pc.GetComboSteps().Length) : 4;
        firstRecOf[weaponId] = LastRecN();
        yield return AutoAttack(dummy, Mathf.Max(6, combo * 2), () => DevCharacterOps.Tick());
        lastRecOf[weaponId] = LastRecN();
    }

    private static int LastRecN()
    {
        IReadOnlyList<DevAttackRecorder.Rec> r = DevAttackRecorder.Records;
        return r.Count > 0 ? r[r.Count - 1].n : 0;
    }

    private static IEnumerator IgneIkizRoutine()
    {
        yield return null;
        k49Setup = "";
        firstRecOf.Remove(WeaponIds.Igne); firstRecOf.Remove(WeaponIds.IkizKiymik);
        yield return MeasureWeapon(WeaponIds.Igne, s => k49Setup = "İğne: " + s);
        string first = k49Setup;
        yield return MeasureWeapon(WeaponIds.IkizKiymik, s => k49Setup = first + " · İkiz Kıymık: " + s);
        DevEventLog.Add(DevEventLog.Cat.Dev, "K49 İğne/İkiz: " + StatusIgneIkiz().Replace('\n', ' '));
    }

    private static IEnumerator BabaRoutine()
    {
        yield return null;
        babaSetup = "";
        firstRecOf.Remove(WeaponIds.BabaninBoynuzuAlinan);
        yield return MeasureWeapon(WeaponIds.BabaninBoynuzuAlinan, s => babaSetup = s);
        DevEventLog.Add(DevEventLog.Cat.Dev, "K49 Babanın Boynuzu: " + StatusBaba().Replace('\n', ' '));
    }

    /// <summary>Senaryonun bu silahla kaydettigi saldirilar.</summary>
    public static List<DevAttackRecorder.Rec> RowsOf(string weaponId)
    {
        var list = new List<DevAttackRecorder.Rec>();
        if (!firstRecOf.TryGetValue(weaponId, out int from)) return list;
        int to = lastRecOf.TryGetValue(weaponId, out int t) && t > from ? t : int.MaxValue;
        foreach (DevAttackRecorder.Rec r in DevAttackRecorder.Records)
            if (r.n > from && r.n <= to && r.weaponKey == weaponId) list.Add(r);
        return list;
    }

    private static string Avg(List<float> v) => v.Count == 0 ? "—" : Mathf.RoundToInt(Sum(v) / v.Count * 1000f).ToString();
    private static float Sum(List<float> v) { float s = 0f; foreach (float x in v) s += x; return s; }

    /// <summary>Adim basina: ortalama gorsel darbe / ilk mekanik temas / fark (ms) ve ornek sayisi.</summary>
    private static string StepLine(List<DevAttackRecorder.Rec> rows, int step)
    {
        var vis = new List<float>(); var mech = new List<float>(); var dev = new List<float>();
        int n = 0, noHit = 0, noVis = 0;
        foreach (DevAttackRecorder.Rec r in rows)
        {
            if (r.comboStep != step) continue;
            n++;
            if (!float.IsNaN(r.visualImpact)) vis.Add(r.visualImpact); else noVis++;
            if (!float.IsNaN(r.firstHitAt)) mech.Add(r.firstHitAt); else noHit++;
            if (!float.IsNaN(r.Deviation)) dev.Add(r.Deviation);
        }
        if (n == 0) return "adım " + (step + 1) + ": örnek yok";
        return "adım " + (step + 1) + ": görsel " + Avg(vis) + " / mekanik " + Avg(mech) + " ms (Δ " + Avg(dev) + ") n=" + n
               + (noHit > 0 ? ", temassız " + noHit : "") + (noVis > 0 ? ", görsel Ölçülemedi " + noVis : "");
    }

    /// <summary>Satirlarin hedef turu (kukla / yedek-yakin; ayri seri: birbirine karistirilmaz).</summary>
    public static string TargetOf(List<DevAttackRecorder.Rec> rows) => rows.Count > 0 && !string.IsNullOrEmpty(rows[0].target) ? rows[0].target : "?";
    public static string SetOf(List<DevAttackRecorder.Rec> rows)
    {
        foreach (DevAttackRecorder.Rec r in rows) if (!string.IsNullOrEmpty(r.entrySet)) return r.entrySet;
        return "—";
    }

    private static string WeaponSummary(string label, string weaponId)
    {
        List<DevAttackRecorder.Rec> rows = RowsOf(weaponId);
        if (!firstRecOf.ContainsKey(weaponId)) return label + ": ölçülmedi";
        if (rows.Count == 0) return label + ": saldırı kaydı yok";
        return label + " [hedef " + TargetOf(rows) + "; klip seti " + SetOf(rows) + "] · " + StepLine(rows, 2) + " · " + StepLine(rows, 3);
    }

    public static string StatusIgneIkiz()
    {
        if (!firstRecOf.ContainsKey(WeaponIds.Igne) && !firstRecOf.ContainsKey(WeaponIds.IkizKiymik)) return k49Setup.Length > 0 ? "Kurulamadı: " + k49Setup : "Henüz çalıştırılmadı.";
        string head = Running && RunningId == IgneIkizId ? "[sürüyor] " : "";
        return head + WeaponSummary("İğne", WeaponIds.Igne) + "\n" + WeaponSummary("İkiz Kıymık", WeaponIds.IkizKiymik)
               + (Rejected > 0 && RunningId == IgneIkizId ? "\nret " + Rejected + " (" + LastRejection + ")" : "")
               + (k49Setup.Length > 0 ? "\n" + k49Setup : "");
    }

    public static string StatusBaba()
    {
        if (!firstRecOf.ContainsKey(WeaponIds.BabaninBoynuzuAlinan)) return babaSetup.Length > 0 ? "Kurulamadı: " + babaSetup : "Henüz çalıştırılmadı.";
        List<DevAttackRecorder.Rec> rows = RowsOf(WeaponIds.BabaninBoynuzuAlinan);
        var clips = new Dictionary<string, int>();
        var speeds = new List<float>();
        foreach (DevAttackRecorder.Rec r in rows)
        {
            string c = string.IsNullOrEmpty(r.clip) ? "(örneklenmedi)" : r.clip;
            clips[c] = clips.TryGetValue(c, out int k) ? k + 1 : 1;
            if (!float.IsNaN(r.clipSpeed)) speeds.Add(r.clipSpeed);
        }
        var sb = new StringBuilder();
        if (Running && RunningId == BabaId) sb.Append("[sürüyor] ");
        sb.Append("klipler: ");
        bool firstClip = true;
        foreach (KeyValuePair<string, int> kv in clips) { if (!firstClip) sb.Append(", "); sb.Append(kv.Key).Append(" ×").Append(kv.Value); firstClip = false; }
        if (clips.Count == 0) sb.Append("kayıt yok");
        bool slash1 = clips.ContainsKey("Hero_Slash1");
        sb.Append(" · Hero_Slash1 yedeği ").Append(slash1 ? "OYNADI" : "görülmedi");
        if (speeds.Count > 0)
        {
            float lo = float.MaxValue, hi = 0f;
            foreach (float s in speeds) { lo = Mathf.Min(lo, s); hi = Mathf.Max(hi, s); }
            sb.Append(" · hız ").Append(lo.ToString("0.00")).Append("–").Append(hi.ToString("0.00"));
        }
        for (int step = 0; step < 4; step++) sb.Append("\n").Append(StepLine(rows, step));
        if (Rejected > 0 && RunningId == BabaId) sb.Append("\nret ").Append(Rejected).Append(" (").Append(LastRejection).Append(")");
        if (babaSetup.Length > 0) sb.Append("\n").Append(babaSetup);
        return sb.ToString();
    }
}
#endif
