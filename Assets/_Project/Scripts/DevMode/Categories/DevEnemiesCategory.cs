#if UNITY_EDITOR || DEVELOPMENT_BUILD || TB_SMOKE
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Developer Mode kategorisi: Dusmanlar. Gercek odada karsilasma (baslat / ayni yapilandirmayla yeniden baslat), gercek
/// veriden katalog ve dogurma (normal / elit / Muhurlu elit), canli dusman listesi, secili dusmanin incelemesi
/// (can, gard, denge, AI durumu, hareket hedefi, suren hamle, tehdit, butce, adalet, karsilasma rolu), gercek oldurme ile
/// odulsuz kaldirma ayrimi, zorlanmis durumlar ve dunya ustu cizim. Inceleme normal oyunda da (savas dahil) calisir;
/// degisiklikler yalniz test oturumunda.
/// </summary>
public sealed class DevEnemiesCategory : DevCategory
{
    public override string Title => "Düşmanlar";

    private int tab;
    // karsilasma
    private string roomFilter = "";
    private Vector2 roomScroll;
    private int roomSel = -1;
    private bool useSeed = true;
    private string seedText = "1";
    private string indexText = "0";
    // dogurma
    private string enemyFilter = "";
    private Vector2 enemyScroll;
    private int enemySel = -1;
    private DevSpawnVariant variant;
    private Sealkeeper keeper = Sealkeeper.Saat;
    private bool placing, picking;
    // inceleme
    private EnemyBase selected;
    private Vector2 liveScroll, inspScroll;
    private readonly List<KeyValuePair<string, string>> rows = new List<KeyValuePair<string, string>>();
    private bool drawAll = true, drawGoal = true, drawRange = true, drawLabels = true;
    private float stunSeconds = 2f;

    public override void Tick()
    {
        if (!placing && !picking) return;
        Mouse m = Mouse.current;
        if (m == null || !m.leftButton.wasPressedThisFrame || GameplayInputBlock.Blocked) return;
        Vector2 at = IsoView.ScreenToGameplay(m.position.ReadValue());
        if (placing)
        {
            placing = false;
            if (enemySel < 0 || enemySel >= DevCatalog.Enemies.Count) return;
            EnemyBase e = DevEncounter.Spawn(DevCatalog.Enemies[enemySel].so, at, variant, keeper, out string why);
            DevGui.Result(e != null, why);
            if (e != null) selected = e;
        }
        else
        {
            picking = false;
            float best = 1.5f;
            foreach (EnemyBase e in EnemyBase.ActiveEnemies)
            {
                if (e == null) continue;
                float d = Vector2.Distance(e.transform.position, at);
                if (d < best) { best = d; selected = e; }
            }
        }
    }

    public override void Draw()
    {
        DevGui.Title("Düşmanlar");
        tab = DevGui.Tabs(tab, "Karşılaşma", "Doğur", "Canlı düşmanlar", "Zorlamalar");
        switch (tab)
        {
            case 0: DrawEncounter(); break;
            case 1: DrawSpawn(); break;
            case 2: DrawLive(); break;
            default: DrawForced(); break;
        }
    }

    // ───────────────────────── karsilasma ─────────────────────────

    private void DrawEncounter()
    {
        DevGui.Sec("Gerçek oda başlat");
        DevGui.Note("Ayrı test arenası yok: seçilen gerçek oda Gameplay sahnesi yeniden yüklenerek kendi akışıyla kurulur (dalgalar, elit dönüşümü, yoğunluk planı, direktör). Oda, koşu sırasında seçilen yerin yerine geçer (RunManager.SetDetour); ödülü ve kapıları gerçektir.");
        IReadOnlyList<DevCatalog.RoomEntry> rooms = DevCatalog.Rooms;
        DevGui.Note("Kaynak: " + DevCatalog.Sources + " · " + rooms.Count + " oda");
        if (DevGui.Btn("Kataloğu yenile", 140)) DevCatalog.Refresh();
        roomSel = DevGui.Picker((IList<DevCatalog.RoomEntry>)rooms, r => r.Label, ref roomFilter, ref roomScroll, roomSel, 200f);
        GUILayout.BeginHorizontal();
        useSeed = DevGui.Check(useSeed, "Tohumu iğnele");
        GUILayout.Label("tohum", DevGui.Small, GUILayout.Width(44));
        seedText = GUILayout.TextField(seedText, DevGui.Field, GUILayout.Width(90));
        GUILayout.Label("oda sırası", DevGui.Small, GUILayout.Width(64));
        indexText = GUILayout.TextField(indexText, DevGui.Field, GUILayout.Width(40));
        GUILayout.EndHorizontal();
        DevGui.Note("İğneli tohum: yoğunluk planı (EncounterSeedPin) ve doğuş/elit/rota zarları (RunRng.ReplaySeed). Oda sırası: yoğunluk ve elit geçmişi bunu okur (0 = koşunun ilk odası).");
        GUILayout.BeginHorizontal();
        if (DevGui.MutBtn("Odayı başlat", 160))
        {
            if (roomSel < 0 || roomSel >= rooms.Count) DevGui.Refuse("Önce bir oda seç.");
            else
            {
                int? seed = null;
                if (useSeed)
                {
                    if (int.TryParse(seedText, NumberStyles.Integer, CultureInfo.InvariantCulture, out int s)) seed = s;
                    else { DevGui.Refuse("Tohum sayı değil."); seed = null; }
                }
                int.TryParse(indexText, NumberStyles.Integer, CultureInfo.InvariantCulture, out int idx);
                if (!useSeed || seed.HasValue) DevGui.Result(DevEncounter.StartRoom(rooms[roomSel].room, seed, idx, out string why), why);
            }
        }
        if (DevGui.MutBtn("Karşılaşmayı yeniden başlat", 220)) DevGui.Result(DevEncounter.Restart(out string why2), why2);
        GUILayout.EndHorizontal();
        DevGui.Note("Yeniden başlatma: aynı oda, aynı tohum, aynı oda sırası ve ilk başlatmadaki oyuncu canı / Tempo / hasar çarpanı (gerçek LoadPlayerState yolu). Koşu içi armağanlar, envanter ve altın geri alınmaz.");
        DevEncounter.Config c = DevEncounter.Current;
        DevGui.Row("Yapılandırma", c != null ? c.ToString() : "yok");
        DevGui.Row("Durum", DevEncounter.Busy ? "kuruluyor…" : string.IsNullOrEmpty(DevEncounter.LastResult) ? "—" : DevEncounter.LastResult);
        RoomManager rm = RoomManager.Instance;
        if (rm != null)
        {
            DevGui.Row("Şimdiki oda", (rm.currentRoomData != null ? rm.currentRoomData.name : "yok") + (rm.isRoomActive ? " · savaş sürüyor" : " · savaş yok") + " · dalga listesinde " + rm.activeEnemies.Count);
            RunManager run = RunManager.Instance;
            if (run != null) DevGui.Row("Koşu", "oda sırası " + run.roomsCleared + "/" + run.TotalRoomCount + " · karşılaşma tohumu " + run.EncounterSeed + " · iğne " + (RunManager.EncounterSeedPin.HasValue ? RunManager.EncounterSeedPin.Value.ToString() : "yok") + " · tekrar tohumu " + (RunRng.ReplaySeed.HasValue ? RunRng.ReplaySeed.Value.ToString() : "yok"));
        }
        else DevGui.Row("Şimdiki oda", "Gameplay sahnesinde değil");
    }

    // ───────────────────────── dogurma ─────────────────────────

    private void DrawSpawn()
    {
        DevGui.Sec("Gerçek veriden katalog");
        IReadOnlyList<DevCatalog.EnemyEntry> list = DevCatalog.Enemies;
        DevGui.Note(list.Count + " tür (odaların dalgaları, rota karşılıkları, gövde yedekleri" +
#if UNITY_EDITOR
                    ", editörde AssetDatabase" +
#endif
                    ")");
        enemySel = DevGui.Picker((IList<DevCatalog.EnemyEntry>)list, e => e.Label, ref enemyFilter, ref enemyScroll, enemySel, 200f);
        if (enemySel >= 0 && enemySel < list.Count)
        {
            DevCatalog.EnemyEntry e = list[enemySel];
            var names = new List<string>();
            foreach (RoomSO r in e.rooms) names.Add(r.name);
            DevGui.Row("Prefab", e.PrefabName);
            DevGui.Row("Odalar", names.Count > 0 ? string.Join(", ", names) : "hiçbir odanın dalgasında yok");
            EliteProfileSO p = DevCatalog.EliteProfileFor(e.so, out string why);
            DevGui.Row("Elit profili", p != null ? p.name + (e.roomProfile == p ? " (odadaki grup profili)" : " (arketip varsayılanı)") : "yok: " + why);
            if (e.kind == DevCatalog.Kind.Boss || e.kind == DevCatalog.Kind.MiniBoss)
            {
                RoomSO br = DevCatalog.FirstRoomOf(e.so);
                DevGui.Note("Boss'u boş odaya doğurmak arenasız ve senaryosuz kalabilir; gerçek davranış için kendi odasını başlat.");
                if (br != null && DevGui.MutBtn("Boss odasını başlat: " + br.name)) DevGui.Result(DevEncounter.StartRoom(br, null, 0, out string w), w);
            }
        }
        GUILayout.BeginHorizontal();
        GUILayout.Label("Biçim", DevGui.Small, GUILayout.Width(44));
        variant = (DevSpawnVariant)DevGui.Tabs((int)variant, "Normal", "Elit", "Mühürlü elit");
        GUILayout.EndHorizontal();
        if (variant == DevSpawnVariant.SealedElite)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label("Mühür", DevGui.Small, GUILayout.Width(44));
            keeper = (Sealkeeper)DevGui.Tabs((int)keeper, "Saat", "Örs", "Koro", "Kuyu");
            GUILayout.EndHorizontal();
        }
        GUILayout.BeginHorizontal();
        if (DevGui.MutBtn(placing ? "İmleç bekleniyor… (iptal)" : "İmleçte doğur", 200))
        {
            if (placing) placing = false;
            else if (enemySel < 0) DevGui.Refuse("Önce bir tür seç.");
            else if (!DevEncounter.InGameplayRoom) DevGui.Refuse("Gameplay odasında değil: önce bir oda başlat.");
            else { placing = true; picking = false; }
        }
        if (DevGui.MutBtn("Oyuncunun yanında doğur", 200))
        {
            if (enemySel < 0) DevGui.Refuse("Önce bir tür seç.");
            else if (!DevEncounter.NearPlayer(3f, out Vector2 at)) DevGui.Refuse("Oyuncu yok ya da yanında yürünebilir nokta yok.");
            else
            {
                EnemyBase eb = DevEncounter.Spawn(list[enemySel].so, at, variant, keeper, out string why);
                DevGui.Result(eb != null, why);
                if (eb != null) selected = eb;
            }
        }
        GUILayout.EndHorizontal();
        if (placing) DevGui.Note("Panelin dışında oyun alanına sol tıkla. Aynı tık oyuncuya saldırı olarak da gidebilir.");
        DevGui.Note("Doğurulan düşman oda dalgasına girmez (odanın temizlenmesini beklemez) ve yoğunluk çarpanı almaz; öldürülürse ödülü (altın, XP, ganimet) gerçektir. Elit dönüşümü ve mühür, oda katmanının kullandığı aynı API'lerle uygulanır.");
        DevGui.Row("Doğurulan", DevEncounter.Spawned.Count.ToString());
    }

    // ───────────────────────── canli ─────────────────────────

    private void DrawLive()
    {
        DevGui.Sec("Canlı düşmanlar (" + EnemyBase.ActiveEnemies.Count + ")");
        GUILayout.BeginHorizontal();
        if (DevGui.Btn(picking ? "Tık bekleniyor… (iptal)" : "Oyunda tıklayarak seç", 220)) { picking = !picking; placing = false; }
        GUILayout.EndHorizontal();
        GUILayout.BeginHorizontal();
        drawAll = DevGui.Check(drawAll, "Hepsini çiz");
        drawGoal = DevGui.Check(drawGoal, "Hedef çizgisi");
        drawRange = DevGui.Check(drawRange, "Saldırı menzili");
        drawLabels = DevGui.Check(drawLabels, "Etiket");
        GUILayout.EndHorizontal();
        liveScroll = GUILayout.BeginScrollView(liveScroll, GUILayout.Height(96));
        foreach (EnemyBase e in EnemyBase.ActiveEnemies)
        {
            if (e == null) continue;
            string st = e is EnemyBrain b ? DevEnemyProbe.StateLabel(b.BrainState) : "eski";
            string line = DevEnemyProbe.Name(e) + " · " + DevEnemyProbe.ClassLabel(e) + " · can " + e.CurrentHealth.ToString("0") + " · " + st
                          + (DevForced.IsForced(e, out _) ? " · ZORLANMIŞ" : "") + (DevEncounter.Spawned.Contains(e) ? " · doğuruldu" : "");
            if (GUILayout.Toggle(e == selected, line, DevGui.Button) && e != selected) selected = e;
        }
        GUILayout.EndScrollView();
        if (selected != null && !selected.enabled) DevGui.Note("Seçili düşman AI'sı donuk olduğu için listede yok.");
        if (selected == null) { DevGui.Note("Bir düşman seç."); return; }
        DrawInspector(selected);
    }

    private static void DrawMove(EnemyBase e)
    {
        AttackDefinition move = e is EnemyBrain brain ? brain.ActiveMove : null;
        bool active = move != null;
        if (!active)
        {
            var moves = DevEnemyProbe.Moves(e);
            if (moves != null && moves.Count > 0) move = moves[0];
        }
        if (move == null) { DevGui.Note("Hamle süresi · Ölçülemedi"); return; }
        float total = move.windup + move.active + move.recovery;
        if (!(total > 0f)) { DevGui.Note("Hamle süresi · Ölçülemedi"); return; }
        DevGui.Note((active ? "Etkin hamle tanımı   /   " : "Katalog örneği   /   ") + move.id
            + $"     Hazırlık {move.windup * 1000:0}   ·   Aktif {move.active * 1000:0}   ·   Toparlanma {move.recovery * 1000:0} ms");
        Rect bar = GUILayoutUtility.GetRect(1, 8, GUILayout.ExpandWidth(true));
        if (Event.current.type != EventType.Repaint) return;
        Color old = GUI.color;
        void Segment(float duration, Color tint)
        {
            GUI.color = tint;
            float width = bar.width * duration / total;
            GUI.DrawTexture(new Rect(bar.x, bar.y, width, bar.height), Texture2D.whiteTexture);
            bar.x += width;
        }
        Segment(move.windup, TempoUITheme.GoldBright);
        Segment(move.active, DevGui.Red);
        Segment(move.recovery, DevGui.Violet);
        GUI.color = old;
    }

    private void DrawInspector(EnemyBase e)
    {
        DevGui.Sec("İnceleme: " + DevEnemyProbe.Name(e));
        DrawMove(e);
        DevGui.Row("Güncel tehdit", DevEnemyProbe.ThreatLine(e.CurrentThreatId));
        DevEnemyProbe.Rows(e, rows);
        inspScroll = GUILayout.BeginScrollView(inspScroll, GUILayout.Height(300));
        foreach (KeyValuePair<string, string> kv in rows) DevGui.Row(kv.Key, kv.Value);
        DevGui.Note("Hamleler (menzil ✓ şimdiki mesafeye göre):");
        GUILayout.Label(DevEnemyProbe.MoveTable(e), DevGui.Mono);
        if (!DevEnemyProbe.ReflectionOk(out string missing)) DevGui.Note("Ölçülemedi: okunamayan iç alanlar: " + missing);
        GUILayout.EndScrollView();

        DevGui.Sec("Eylemler");
        GUILayout.BeginHorizontal();
        if (DevGui.MutBtn("Gerçek öldür", 150)) DevGui.Result(DevEncounter.Kill(e, out string a), a);
        if (DevGui.MutBtn("Kaldır (ödülsüz)", 150)) { bool ok = DevEncounter.Remove(e, out string b); DevGui.Result(ok, b); if (ok) selected = null; }
        GUILayout.EndHorizontal();
        DevGui.Note("Gerçek öldür: TakeDamage ile can sıfırlanır; ölüm yolu gerçektir (altın, ganimet/XP aboneleri, oda dalgası). Silah darbesi olmadığından Kill olgusu ve sahipli dolaylı öldürme ödülü oluşmaz. Kaldır: hiçbir ödül, olgu ya da ölüm etkisi yok; yalnız oda dalga sayacı ilerler.");
        if (e == null) return;
        stunSeconds = DevGui.MutSlider("Sersemletme süresi", stunSeconds, 0.2f, 6f);
        GUILayout.BeginHorizontal();
        if (DevGui.MutBtn("Sersemlet (gerçek Stun)", 200)) DevGui.Result(DevEncounter.Stun(e, stunSeconds, out string c), c);
        if (DevGui.MutBtn("AI dondur", 120)) DevGui.Result(DevEncounter.Freeze(e, out string d), d);
        if (DevGui.MutBtn("Doğal davranışa bırak", 180))
        {
            if (DevForced.IsForced(e, out _)) DevForced.Release(e);
            else DevGui.Refuse("Bu düşmanda zorlama yok.");
        }
        GUILayout.EndHorizontal();
        DevGui.Note("AI dondurma oyunda karşılığı olmayan bir Developer Mode aracıdır: bileşen kapanır, direktör kirası ve aktif listeden çıkar. Zorlanmış saldırı yok: hamle seçimi yalnız karar motoru içinden, bütçe ve StrikeFairness'tan geçerek başlar; dışarıdan başlatmak bu kuralları atlayacağı için sunulmadı.");
    }

    private void DrawForced()
    {
        DevGui.Sec("Zorlanmış durumlar");
        if (DevForced.All.Count == 0) DevGui.Note("Zorlama yok; bütün düşmanlar doğal davranıyor.");
        foreach (DevForced.Entry x in DevForced.All)
            DevGui.Row("ZORLANMIŞ", (x.target != null ? DevEnemyProbe.Name(x.target) : "(yok)") + " · " + x.what + " · " + (Time.time - x.since).ToString("0") + " sn");
        if (DevForced.All.Count > 0 && DevGui.MutBtn("Hepsini doğal davranışa bırak", 260)) DevForced.ReleaseAll("elle");
    }

    // ───────────────────────── dunya ustu ─────────────────────────

    public override void DrawWorld()
    {
        if (!DevModeRoot.Open || tab != 2 && selected == null) return;
        if (drawAll && tab == 2)
            foreach (EnemyBase e in EnemyBase.ActiveEnemies)
                if (e != null && e != selected) DrawEnemy(e, false);
        if (selected != null) DrawEnemy(selected, true);
    }

    private void DrawEnemy(EnemyBase e, bool sel)
    {
        Vector2 p = e.transform.position;
        Color dim = new Color(1f, 1f, 1f, sel ? 1f : 0.45f);
        if (sel) DevDraw.Circle(p, 0.55f, DevGui.Cyan);
        if (drawGoal && DevEnemyProbe.MoveGoal(e, out Vector2 g, out _))
        {
            DevDraw.Line(p, g, DevGui.Cyan * dim);
            DevDraw.Circle(g, 0.15f, DevGui.Cyan * dim, 12);
        }
        if (drawRange && e is EnemyBrain b)
        {
            AttackDefinition a = b.ActiveMove;
            if (a != null)
            {
                Color c = (b.BrainState == EnemyBrainState.Commit ? DevGui.Red : DevGui.Violet) * dim;
                DevDraw.Arc(p, b.AimDirection, a.arcDegrees, a.reach, c);
                if (sel) DevDraw.Circle(p, a.maxRange, c * new Color(1, 1, 1, 0.5f));
            }
        }
        if (drawLabels)
        {
            string st = e is EnemyBrain bb ? DevEnemyProbe.StateLabel(bb.BrainState) + (bb.ActiveMove != null ? " " + bb.ActiveMove.id : "") : "";
            string t = "#" + DevEnemyProbe.Id(e) + " " + st + (e.CurrentThreatId != 0 ? " tehdit#" + e.CurrentThreatId : "")
                       + (DevEnemyProbe.FairnessWaiting(e, out _) ? " ERTELENİYOR" : "") + (DevForced.IsForced(e, out _) ? " [ZORLANMIŞ]" : "");
            DevDraw.Label(p + new Vector2(0f, 0.9f), t, sel ? Color.white : DevGui.Dim);
        }
    }

    public override void OnSessionEnd()
    {
        placing = picking = false;
        DevForced.ReleaseAll(null);
    }
}
#endif
