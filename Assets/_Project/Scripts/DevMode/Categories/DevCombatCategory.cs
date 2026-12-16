#if UNITY_EDITOR || DEVELOPMENT_BUILD || TB_SMOKE
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

/// <summary>
/// Developer Mode kategorisi: Savas. Gecici dengeleme (DevTuning defteri: ozgun / bekleyen / uygulanan), oyun alani
/// ustunde hitbox/hurtbox/bicak cizimi, saldiri zaman cizelgesi (planlanan evreler, gercek temas, gorsel darbe) ve
/// K20/K49 inceleme senaryolari. Olcum ve cizim normal oyunda da calisir; deger yazma yalniz test oturumunda.
/// </summary>
public sealed class DevCombatCategory : DevCategory
{
    public override string Title => "Savaş";

    private int tab;
    private int groupSel;
    private string tuneFilter = "";
    private Vector2 tuneScroll, timelineScroll;
    private readonly Dictionary<string, string> edits = new Dictionary<string, string>();
    private string lastExport = "";
    private bool registered;

    public override void AlwaysTick()
    {
        DevAttackRecorder.Tick();
        if (DevSession.IsTest) DevDummy.KeepStunned();
    }

    public override void DrawWorld()
    {
        DevHitboxView.Draw();
    }

    public override void OnSessionEnd()
    {
        DevCombatScenarios.Stop();
    }

    public override void Draw()
    {
        DevGui.Title("Savaş");
        tab = DevGui.Tabs(tab, "Denge", "Hitbox", "Zaman çizelgesi", "Senaryolar");
        switch (tab)
        {
            case 0: DrawTuning(); break;
            case 1: DrawHitbox(); break;
            case 2: DrawTimeline(); break;
            default: DrawScenarios(); break;
        }
    }

    // ───────────────────────── Denge ─────────────────────────

    private void DrawTuning()
    {
        if (!registered) { DevCombatTuning.RegisterAll(); registered = true; }
        PlayerCombat pc = DevPlayer.Combat;
        if (pc != null && pc.currentWeapon != null) DevCombatTuning.RegisterWeapon(pc.currentWeapon);

        DevGui.Note("Geçici: değerler bellekte yazılır, asset'e kaydedilmez. Test oturumu kapanınca ya da 'Hepsini geri al' ile özgün değerler geri yazılır.");
        GUILayout.BeginHorizontal();
        if (DevGui.Btn("Kaynakları yenile")) DevCombatTuning.RegisterAll();
        if (DevGui.Btn("Hepsini geri al")) { int n = DevTuning.RevertAll(); edits.Clear(); lastExport = n + " satır geri alındı."; }
        if (DevGui.Btn("Dışa aktar")) lastExport = DevTuning.Export();
        GUILayout.EndHorizontal();
        if (lastExport.Length > 0) DevGui.Note(lastExport);

        IReadOnlyList<DevCombatTuning.Group> groups = DevCombatTuning.Groups;
        if (groups.Count == 0) { DevGui.Note("Kayıtlı parametre yok."); return; }
        int modified = 0;
        foreach (DevTuningLedger.Row r in DevTuning.Ledger.Rows) if (r.IsModified) modified++;
        DevGui.Row("Değiştirilmiş", modified.ToString());

        GUILayout.BeginHorizontal();
        GUILayout.Label("Grup:", DevGui.Small, GUILayout.Width(40));
        if (DevGui.Btn("<", 26)) groupSel = (groupSel - 1 + groups.Count) % groups.Count;
        groupSel = Mathf.Clamp(groupSel, 0, groups.Count - 1);
        GUILayout.Label(groups[groupSel].title + "  (" + (groupSel + 1) + "/" + groups.Count + ")", DevGui.Body);
        if (DevGui.Btn(">", 26)) groupSel = (groupSel + 1) % groups.Count;
        GUILayout.EndHorizontal();
        GUILayout.BeginHorizontal();
        GUILayout.Label("Ara (tüm gruplar):", DevGui.Small, GUILayout.Width(120));
        tuneFilter = GUILayout.TextField(tuneFilter ?? "", DevGui.Field);
        GUILayout.EndHorizontal();

        GUILayout.BeginHorizontal();
        GUILayout.Label("PARAMETRE", DevGui.Section, GUILayout.Width(178));
        GUILayout.Label("Özgün · Uygulanan · Canlı", DevGui.Section, GUILayout.Width(204));
        GUILayout.Label("Bekleyen", DevGui.Section);
        GUILayout.EndHorizontal();
        tuneScroll = GUILayout.BeginScrollView(tuneScroll, GUILayout.Height(254));
        if (string.IsNullOrEmpty(tuneFilter))
            foreach (string key in groups[groupSel].keys) DrawRow(key);
        else
        {
            int shown = 0;
            foreach (DevCombatTuning.Group g in groups)
                foreach (string key in g.keys)
                    if (key.IndexOf(tuneFilter, System.StringComparison.OrdinalIgnoreCase) >= 0 && shown++ < 120) DrawRow(key);
        }
        GUILayout.EndScrollView();
        DevGui.Sec("Görsel doğrulama   /   Gerçek geometri");
        GUILayout.BeginHorizontal();
        DevHitboxView.Enabled = DevGui.Check(DevHitboxView.Enabled, "Çizimi aç");
        DevHitboxView.ShowPlayerColliders = DevGui.Check(DevHitboxView.ShowPlayerColliders, "Oyuncu");
        DevHitboxView.ShowEnemyColliders = DevGui.Check(DevHitboxView.ShowEnemyColliders, "Düşman");
        DevHitboxView.ShowAttackArea = DevGui.Check(DevHitboxView.ShowAttackArea, "Saldırı alanı");
        DevHitboxView.ShowAim = DevGui.Check(DevHitboxView.ShowAim, "Nişan");
        GUILayout.EndHorizontal();
        DevGui.Note("TempoManager kod parametreleri sahne yüklenince yeniden uygulanır.");
    }

    private void DrawRow(string key)
    {
        DevTuningLedger.Row r = DevTuning.Ledger.Get(key);
        if (r == null) return;
        float live = DevTuning.Read(key);
        GUILayout.BeginHorizontal();
        GUILayout.Label(r.label, r.IsModified ? DevGui.Warn : DevGui.Small, GUILayout.Width(178));
        GUILayout.Label(F(r.original) + " · " + F(r.applied) + " · " + DevGui.F(live, "0.####"), DevGui.Small, GUILayout.Width(204));
        bool can = DevSession.Mutable(out _);
        if (DevCombatTuning.IsBool(key))
        {
            bool on = DevGui.MutToggle(r.pending > 0.5f, "açık");
            if (on != (r.pending > 0.5f)) DevTuning.Ledger.SetPending(key, on ? 1f : 0f);
        }
        else
        {
            if (!edits.TryGetValue(key, out string text) || !can) text = F(r.pending);
            bool old = GUI.enabled;
            GUI.enabled = old && can;
            string next = GUILayout.TextField(text, DevGui.Field, GUILayout.Width(80));
            GUI.enabled = old;
            if (can)
            {
                edits[key] = next;
                if (float.TryParse(next, NumberStyles.Float, CultureInfo.InvariantCulture, out float v) && !DevTuningLedger.Same(v, r.pending))
                    DevTuning.Ledger.SetPending(key, v);
            }
        }
        if (DevGui.MutBtn(r.HasPending ? "Uygula*" : "Uygula", 70)) DevGui.Result(DevTuning.Apply(key, out string why), why);
        bool anyChange = r.IsModified || r.HasPending;
        bool oldE = GUI.enabled;
        GUI.enabled = oldE && anyChange;
        if (DevGui.Btn("Geri", 46)) { DevTuning.Revert(key); edits.Remove(key); }
        GUI.enabled = oldE;
        GUILayout.EndHorizontal();
    }

    private static string F(float v) => float.IsNaN(v) ? "—" : v.ToString("0.####", CultureInfo.InvariantCulture);

    // ───────────────────────── Hitbox ─────────────────────────

    private static void DrawHitbox()
    {
        DevGui.Note("Çizim yalnız görüntüdür (oynanışa dokunmaz); panel kapalıyken de sürer. Kaynak: gerçek Collider2D, PlayerCombat erişimi ve etkin BladeSweep'ler.");
        DevHitboxView.Enabled = DevGui.Check(DevHitboxView.Enabled, "Oyun alanına çiz");
        DevHitboxView.ShowPlayerColliders = DevGui.Check(DevHitboxView.ShowPlayerColliders, "Oyuncu collider'ları (camgöbeği)");
        DevHitboxView.ShowEnemyColliders = DevGui.Check(DevHitboxView.ShowEnemyColliders, "Düşman collider'ları (turuncu)");
        DevHitboxView.ShowAttackArea = DevGui.Check(DevHitboxView.ShowAttackArea, "Saldırı alanı: yay ve iç yarıçap (mor)");
        DevHitboxView.ShowActiveBlades = DevGui.Check(DevHitboxView.ShowActiveBlades, "Etkin bıçak süpürmeleri (oyuncu beyaz, düşman kırmızı)");
        DevHitboxView.ShowAim = DevGui.Check(DevHitboxView.ShowAim, "Nişan (yeşil) ve kilitli saldırı yönü (beyaz)");
        DevHitboxView.ShowLabels = DevGui.Check(DevHitboxView.ShowLabels, "Etiketler");

        PlayerCombat pc = DevPlayer.Combat;
        DevGui.Sec("Oyuncu saldırı alanı");
        if (pc != null && DevHitboxView.TryPlayerReach(pc, out float inner, out float outer, out float arc))
        {
            DevGui.Row("İç yarıçap", inner.ToString("0.00"));
            DevGui.Row("Dış erişim", outer.ToString("0.00") + " (attackOffset + range, çözülmüş)");
            DevGui.Row("Yay", arc.ToString("0") + "°");
            DevGui.Row("Süpürme süresi", pc.sweepDuration.ToString("0.000") + " sn");
            DevGui.Note("Ölçü Vurgusu ve perk erişim eki saldırı anında eklenir; bu ek burada Ölçülemedi (PlayerCombat'ta özel).");
        }
        else DevGui.Note("Sahnede oyuncu yok.");
        int sweeps = 0;
        foreach (BladeSweep s in BladeSweep.ActiveSweeps) if (s != null && s.IsActive) sweeps++;
        DevGui.Row("Etkin süpürme", sweeps.ToString());
        DevGui.Row("Canlı düşman", EnemyBase.ActiveEnemies.Count.ToString());
    }

    // ───────────────────────── Zaman cizelgesi ─────────────────────────

    private void DrawTimeline()
    {
        IReadOnlyList<DevAttackRecorder.Rec> recs = DevAttackRecorder.Records;
        GUILayout.BeginHorizontal();
        DevGui.Row("Kayıt", recs.Count + " / " + DevAttackRecorder.Capacity);
        if (DevGui.Btn("Temizle", 80)) DevAttackRecorder.Clear();
        GUILayout.EndHorizontal();
        DevGui.Note("ms, saldırı başlangıcına göre (oyun zamanı). Plan: El şeridi hazırlık/etkin/toparlanma. Gerçek: şeridin gözlenen etkin başı ve bitişi. " +
            "Taahhüt: AttackStarted olgusu. Temas: ilk OnAttackHit (HitLanded olgusu ayrıca). Görsel: klip uzunluğu × darbe noktası / hız (K49 yöntemi). Δ = görsel − temas.");

        if (recs.Count == 0) { DevGui.Note("Henüz saldırı yok."); return; }
        DevAttackRecorder.Rec last = recs[recs.Count - 1];
        DrawBar(last);

        timelineScroll = GUILayout.BeginScrollView(timelineScroll, GUILayout.Height(300));
        GUILayout.Label("  #  silah          adım  hareket     plan h/e/t        gerçek e/son  taahhüt temas  olgu   görsel   Δ     klip (hız)", DevGui.Mono);
        for (int i = recs.Count - 1; i >= 0; i--)
        {
            DevAttackRecorder.Rec r = recs[i];
            string line = string.Format(CultureInfo.InvariantCulture,
                "{0,3}  {1,-14} {2,1}/{3,-2} {4,-10} {5,4}/{6,4}/{7,4}   {8,5}/{9,5}{10} {11,6} {12,6} {13,6} {14,7} {15,6}  {16} ({17}){18}{19}{20}",
                r.n, Trunc(r.weaponName, 14), r.comboStep + 1, r.comboLength, Trunc(r.motion.ToString(), 10),
                DevAttackRecorder.Ms(r.windup), DevAttackRecorder.Ms(r.active), DevAttackRecorder.Ms(r.recovery),
                DevAttackRecorder.Ms(r.activeObs), DevAttackRecorder.Ms(r.endObs), r.interrupted ? "k" : " ",
                DevAttackRecorder.Ms(r.commitAt), DevAttackRecorder.Ms(r.firstHitAt), DevAttackRecorder.Ms(r.hitLandedAt),
                DevAttackRecorder.Ms(r.visualImpact), DevAttackRecorder.Ms(r.Deviation),
                string.IsNullOrEmpty(r.clip) ? "—" : r.clip, DevGui.F(r.clipSpeed, "0.00"),
                r.hits > 0 ? " isabet " + r.hits + (r.heavyHit ? " ağır" : "") : (r.whiffed ? " boşa" : ""),
                r.accent ? " Vurgu" : "", r.cancelled ? " iptal" : "");
            GUILayout.Label(line, DevGui.Mono);
            if (!string.IsNullOrEmpty(r.visualSource) && r.visualSource != "klip") GUILayout.Label("       görsel: " + r.visualSource, DevGui.Small);
        }
        GUILayout.EndScrollView();
        DevGui.Note("k = şerit planlanan bitişten önce bırakıldı (geçiş, Dash, sendeleme). Temas yoksa '—': hedef yoktu ya da ıskaladı.");
    }

    private static string Trunc(string s, int n) => string.IsNullOrEmpty(s) ? "—" : s.Length <= n ? s : s.Substring(0, n);

    /// <summary>Son saldirinin cubugu: plan evreleri renkli, temas ve gorsel darbe isaretli.</summary>
    private static void DrawBar(DevAttackRecorder.Rec r)
    {
        DevGui.Sec("Son saldırı #" + r.n + " · " + r.weaponName + " adım " + (r.comboStep + 1) + " · T" + r.tier);
        Rect area = GUILayoutUtility.GetRect(10f, 26f, GUILayout.ExpandWidth(true));
        if (Event.current.type != EventType.Repaint) return;
        float total = 0f;
        if (!float.IsNaN(r.windup)) total = r.windup + r.active + r.recovery;
        if (!float.IsNaN(r.endObs)) total = Mathf.Max(total, r.endObs);
        if (!float.IsNaN(r.visualImpact)) total = Mathf.Max(total, r.visualImpact);
        if (!float.IsNaN(r.firstHitAt)) total = Mathf.Max(total, r.firstHitAt);
        if (total <= 0.0001f) return;
        float k = area.width / total;
        Texture2D tex = Texture2D.whiteTexture;
        Color old = GUI.color;
        if (!float.IsNaN(r.windup))
        {
            float x = area.x;
            GUI.color = new Color(0.4f, 0.4f, 0.45f); GUI.DrawTexture(new Rect(x, area.y + 6, r.windup * k, 14), tex); x += r.windup * k;
            GUI.color = DevGui.Violet; GUI.DrawTexture(new Rect(x, area.y + 6, r.active * k, 14), tex); x += r.active * k;
            GUI.color = new Color(0.25f, 0.25f, 0.3f); GUI.DrawTexture(new Rect(x, area.y + 6, r.recovery * k, 14), tex);
        }
        if (!float.IsNaN(r.firstHitAt)) { GUI.color = DevGui.Cyan; GUI.DrawTexture(new Rect(area.x + r.firstHitAt * k - 1, area.y, 3, 26), tex); }
        if (!float.IsNaN(r.visualImpact)) { GUI.color = Color.white; GUI.DrawTexture(new Rect(area.x + r.visualImpact * k - 1, area.y, 3, 26), tex); }
        if (!float.IsNaN(r.endObs) && r.interrupted) { GUI.color = DevGui.Red; GUI.DrawTexture(new Rect(area.x + r.endObs * k - 1, area.y + 3, 2, 20), tex); }
        GUI.color = old;
    }

    // ───────────────────────── Senaryolar ─────────────────────────

    private static void DrawScenarios()
    {
        DevGui.Sec("Ölçüm kuklası");
        GUILayout.BeginHorizontal();
        if (DevGui.MutBtn("Nişan yönüne kukla")) { DevDummy.SpawnInFront(1.3f, out string why); DevGui.Result(why.Length == 0, why); }
        if (DevGui.MutBtn("Kuklaları kaldır")) DevDummy.ClearSpawned();
        GUILayout.EndHorizontal();
        DevGui.Row("Doğan kukla", DevDummy.Spawned.Count + (DevDummy.LastSource.Length > 0 ? " · kaynak " + DevDummy.LastSource : ""));
        DevGui.Note("Kukla ödül vermez ve sersem tutulur (karşı savuruşu ölçümü bozmasın).");

        DevGui.Sec("Senaryo durumu");
        DevGui.Row("Çalışan", DevCombatScenarios.Running ? DevCombatScenarios.RunningId + " · istek " + DevCombatScenarios.Requested
            + ", kabul " + DevCombatScenarios.Accepted + ", ret " + DevCombatScenarios.Rejected : "yok");
        if (DevCombatScenarios.Running && DevGui.Btn("Durdur")) DevCombatScenarios.Stop();
        DevGui.Note("Senaryo paneli kapatır (panel üstündeki imleç oyuncu girdisini tutar). Ölçüm bitene kadar fareyi oynatma; F12 ile geri aç.");
        foreach (string id in new[] { DevCombatScenarios.FayHattiId, DevCombatScenarios.IgneIkizId, DevCombatScenarios.BabaId })
        {
            DevScenarios.Scenario s = DevScenarios.Find(id);
            if (s == null) continue;
            DevGui.BeginBox();
            GUILayout.BeginHorizontal();
            GUILayout.Label(s.title, DevGui.Body);
            if (DevGui.MutBtn("Kur ve ölç", 96)) DevScenarios.Run(s.id);
            GUILayout.EndHorizontal();
            DevGui.Note(s.what);
            string st;
            try { st = s.status != null ? s.status() : ""; } catch (System.Exception e) { st = "ölçüm hatası: " + e.Message; }
            if (!string.IsNullOrEmpty(st)) GUILayout.Label(st, DevGui.Mono);
            DevGui.EndBox();
        }
        DevGui.Note("Satır ayrıntıları: Zaman çizelgesi sekmesi. Senaryolar Genel kategorisindeki listede de görünür.");
    }
}
#endif
