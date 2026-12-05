using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>
/// 2A kosu yapisi (-tbKosu; Docs/design/kosu-yapisi.md): ortak bolum veriden gelir ve RunLayout kalibina uyar; ortak
/// bolumun 11 odasi sirayla oynanir; form secimi yalniz Buyuk Seytan'dan sonra acilir (mini boss ve ilk buyuk boss
/// sonrasi acilmaz); secim rotayi ekler (kalip + ebeveyn); iki rotanin odalari oynanir; yer tutucu bosslar kendi ad ve
/// canlariyla, dogru odunc govdeyle dogar; elit odalarinda zorunlu elitler gelir; boss mermisi arena duvarinda soner,
/// yariktan gecer. Oda temizleme testten verilen hasarla yapilir (dovus dengesi olculmez).
/// </summary>
public static partial class AstralGameplayPlaytest
{
    private static readonly Dictionary<string, string> PlaceholderBodies = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["Enemy_YerTutucu_MiniBoss"] = "BossEcho",
        ["Enemy_YerTutucu_IlkBuyukBoss"] = "Boss",
        ["Enemy_YerTutucu_RotaKomutan"] = "DemonKing",
        ["Enemy_YerTutucu_RotaSovalye"] = "Heroine",
    };

    /// <summary>Oyun zamani teshisi: hiz, GamePause sahipleri, acik modal.</summary>
    private static string Clock()
    {
        var list = typeof(GamePause).GetField("holders", Hidden)?.GetValue(null) as System.Collections.IList;
        string holders = list == null ? "?" : string.Join(",", list.Cast<Object>().Select(o => o == null ? "null" : o.GetType().Name + ":" + o.name));
        return "ts " + Time.timeScale.ToString("F3") + ", durduran [" + holders + "]";
    }

    private static bool FormChoiceOpen() => FormChoiceUI.Instance != null && FormChoiceUI.Instance.IsShowing;

    private static IEnumerator KosuScenario()
    {
        report["schema"] = "tb.kosu-yapisi/1";
        yield return Until(() => Player() != null && SaveManager.Instance != null && RoomManager.Instance != null && RunManager.Instance != null, 60);
        RouteChapterSO chapter = RouteFlow.Chapter;
        if (Player() == null || RunManager.Instance == null || chapter == null)
        {
            Check("oyunAcildi", false, chapter == null ? "rota verisi yok" : "oyuncu/RunManager yok");
            yield break;
        }

        // 1) Ortak bolum veriden (sahne listesi degil) ve kaliba uyar.
        RunManager run = RunManager.Instance;
        // Makinenin editor test akisi aciksa (kullanici ayari; degistirilmez) o, sahne listesini ortak bolumden sonra ezer.
        // Ortak bolum kurali burada ayni yoldan (ApplyCommonSection) yeniden uygulanir ve ayrica raporlanir.
        bool testFlow = EditorPrefs.GetBool(EditorTestFlow.EnabledKey, false);
        report["editorTestAkisi"] = testFlow;
        if (testFlow) RouteFlow.ApplyCommonSection(run);
        List<RoomSO> common = chapter.commonRooms.Where(r => r != null).ToList();
        Check("kosuOrtakVeriden", run.roomSequence != null && run.roomSequence.SequenceEqual(common),
            string.Join(",", (run.roomSequence ?? new List<RoomSO>()).Select(r => r != null ? r.name : "-")) + (testFlow ? " (EditorTestFlow ACIK)" : ""));
        List<string> diff = RunLayout.Check(common.Select(r => RunLayout.KindOf((int)r.encounterType, r.isBossRoom)).ToList(), RunLayout.Common, "ortak");
        Check("kosuKalibi:ortak", diff.Count == 0, string.Join(" | ", diff));
        Check("formSecimiOdasiSonda", common.Count > 0 && common[common.Count - 1] == chapter.formChoiceBossRoom);
        Check("formSecilmemis", !HeroFormState.HasChosen, HeroFormState.Current);

        // 2) Hub'dan Astral gorunumle kosu.
        SceneManager.LoadScene("Hub");
        yield return Until(() => Object.FindAnyObjectByType<HubManager>() != null, 15);
        yield return Seconds(1.0);
        if (!AstralGameplayLook.Wanted) yield return F8();
        Object.FindAnyObjectByType<HubManager>().StartRun();
        yield return Until(() => Look() != null && Look().Open && Player() != null && AstralRoom.Current != null, 20);
        keepAlive = true;
        yield return Seconds(1.5);
        Check("kosuAstral", AstralRoom.Current != null && RunManager.Instance == run, AstralRoom.Current != null ? AstralRoom.Current.name : "yok");
        Check("ilkOdaOrtakBolumden", RoomManager.Instance.currentRoomData == common[0],
            RoomManager.Instance.currentRoomData != null ? RoomManager.Instance.currentRoomData.name : "yok");

        var catalog = AssetDatabase.LoadAssetAtPath<CharacterVisualCatalogSO>(AssetDatabase.GUIDToAssetPath(
            AssetDatabase.FindAssets("t:CharacterVisualCatalogSO").FirstOrDefault() ?? ""));
        var rows = new List<object>();
        report["odalar"] = rows;
        bool projectileTested = false, riftTested = false;
        kosuProjectile = null;

        // 3) Ortak bolumun odalari sirayla; boss odalarinda form secimi denetimi.
        for (int i = 0; i < common.Count; i++)
        {
            RoomSO room = common[i];
            yield return PlayKosuRoom(room, "ortak" + (i + 1), catalog, rows, !projectileTested);
            if (RunLayout.KindOf((int)room.encounterType, room.isBossRoom) >= RunRoomKind.MiniBoss) projectileTested = true;
            // Yarik ayri: mini boss arenasinda yarik yok; ilk yarikli odada (fay), oda temizlendikten sonra.
            if (!riftTested && kosuProjectile != null && AstralRoom.Current != null
                && AstralRoom.Current.GetComponentInChildren<ProjectilePassThrough>(true) != null)
            {
                riftTested = true;
                yield return RiftProjectile(room.name);
            }
            yield return Seconds(0.6);
            bool shouldOffer = room == chapter.formChoiceBossRoom;
            if (RunLayout.KindOf((int)room.encounterType, room.isBossRoom) >= RunRoomKind.MiniBoss || shouldOffer)
                Check("formSecimi:" + room.name, FormChoiceOpen() == shouldOffer, "acik " + FormChoiceOpen() + ", beklenen " + shouldOffer);
        }

        // 4) Form secimi (Insan): rota eklenir, kaliba uyar, sonunda ebeveyn bossu.
        if (FormChoiceOpen())
        {
            MethodInfo choose = typeof(FormChoiceUI).GetMethod("Choose", Hidden);
            choose.Invoke(FormChoiceUI.Instance, new object[] { TempoBladeForm.Human }); // ilk tik onay ister
            choose.Invoke(FormChoiceUI.Instance, new object[] { TempoBladeForm.Human });
            yield return Seconds(0.5);
        }
        Check("formSecildi", HeroFormState.IsHuman && !FormChoiceOpen() && run.routeStarted, HeroFormState.Current + ", rota " + run.routeStarted);
        RouteDefinition human = chapter.human;
        var appended = new List<RoomSO>();
        int cleared = run.roomsCleared;
        for (int k = common.Count; k < run.TotalRoomCount; k++)
        {
            run.roomsCleared = k;
            appended.Add(run.GetNextRoom());
        }
        run.roomsCleared = cleared;
        var expected = human.rooms.Where(r => r != null).Concat(new[] { human.parentBossRoom }).ToList();
        Check("rotaEklendi:human", appended.SequenceEqual(expected), string.Join(",", appended.Select(r => r != null ? r.name : "-")));
        List<string> routeDiff = RunLayout.Check(human.rooms.Select(r => RunLayout.KindOf((int)r.encounterType, r.isBossRoom)).ToList(), RunLayout.Route, "human");
        Check("kosuKalibi:human", routeDiff.Count == 0 && human.parentBossRoom != null && human.parentBossRoom.isBossRoom, string.Join(" | ", routeDiff));
        RouteDefinition demon = chapter.demon;
        List<string> demonDiff = RunLayout.Check(demon.rooms.Select(r => RunLayout.KindOf((int)r.encounterType, r.isBossRoom)).ToList(), RunLayout.Route, "demon");
        Check("kosuKalibi:demon", demonDiff.Count == 0 && demon.parentBossRoom != null && demon.parentBossRoom.isBossRoom, string.Join(" | ", demonDiff));
        Check("ikiRotaFarkliOdalar", !human.rooms.Intersect(demon.rooms).Any());

        // 5) Iki rotanin odalari (ebeveyn bosslari -tbRooms'ta denenir; burada ikinci secim panelini acmamak icin oynanmaz).
        // Oda sayaci rota sonunu asmasin (asarsa kosu biter, zafer ekrani acilir); iblis odalari iblis formuyla oynanir
        // (RouteEnemySubstitution forma gore dusman cevirir). Form kayda yazilmaz.
        foreach (RoomSO room in human.rooms.Concat(demon.rooms).Where(r => r != null))
        {
            run.roomsCleared = common.Count;
            TempoBladeForm form = demon.rooms.Contains(room) ? TempoBladeForm.Demon : TempoBladeForm.Human;
            if (HeroFormState.Current != form) HeroFormState.SetForm(form, false);
            yield return PlayKosuRoom(room, "rota", catalog, rows, false);
            yield return Seconds(0.4);
            Check("rotaOdasindaPanelYok:" + room.name, !FormChoiceOpen() && !(StoryPanelUI.Instance != null && StoryPanelUI.Instance.IsShowing));
        }

        HeroFormState.SetForm(TempoBladeForm.Human, false);

        // 6) Sure tahmini rapora (olcum degil; RunLayout sabitleri).
        RunLayout.Estimate(RunLayout.FullRun(false), false, out float vMin, out float vMax);
        RunLayout.Estimate(RunLayout.FullRun(true), true, out float nMin, out float nMax);
        report["sureTahmini"] = "usta (birak) " + vMin.ToString("F1") + "-" + vMax.ToString("F1") + " dk, ilk oynayis (oldur) " + nMin.ToString("F1") + "-" + nMax.ToString("F1") + " dk";
        keepAlive = false;
        Check("bossMermisi:yarikDenendi", riftTested);
        Check("senaryoBitti", true);
    }

    /// <summary>Odayi kurar, dusmanlari kaydederek temizler; boss/elit/yer tutucu denetimleri.</summary>
    private static IEnumerator PlayKosuRoom(RoomSO room, string where, CharacterVisualCatalogSO catalog, List<object> rows, bool testProjectile)
    {
        RunRoomKind kind = RunLayout.KindOf((int)room.encounterType, room.isBossRoom);
        string path = AssetDatabase.GetAssetPath(room);
        yield return StartRoom(path.Substring(Rooms.Length), null);
        Check("odaKuruldu:" + room.name, AstralRoom.Current != null && RoomManager.Instance.currentRoomData == room && Living().Count > 0,
            (AstralRoom.Current != null && AstralRoom.Current.Arena != null ? AstralRoom.Current.Arena.scene : "astral oda yok") + ", " + Clock());
        var elites = new HashSet<EnemyBase>();
        var types = new SortedSet<string>(StringComparer.Ordinal);
        EnemyBase boss = null;
        bool bossSeen = false;
        string bossInfo = "";
        double until = EditorApplication.timeSinceStartup + 50.0;
        while (!RoomClear() && EditorApplication.timeSinceStartup < until)
        {
            foreach (EnemyBase e in Living())
            {
                types.Add(e.GetType().Name + (e.CombatClass != EnemyCombatClass.Normal ? "/" + e.CombatClass : ""));
                if (e.CombatClass == EnemyCombatClass.Elite) elites.Add(e);
            }
            EnemyBase b = kind >= RunRoomKind.MiniBoss ? Living().FirstOrDefault(e => e is EnemyBoss) : null;
            if (b != null && boss == null)
            {
                boss = b;
                bossSeen = true;
                if (kosuProjectile == null) kosuProjectile = ((EnemyBoss)b).projectilePrefab;
                yield return Seconds(1.2); // govde ve faz kurulumu
                bossInfo = CheckKosuBoss(room, kind, boss, catalog) + ", " + Clock();
                if (testProjectile) yield return BossProjectileWall((EnemyBoss)boss);
            }
            foreach (EnemyBase e in Living())
                if (kind < RunRoomKind.MiniBoss || boss != null) e.TakeDamage(100000f);
                else if (!(e is EnemyBoss)) e.TakeDamage(100000f);
            yield return Seconds(0.2);
        }
        Check("odaTemizlendi:" + room.name, RoomClear(), "kalan " + Living().Count + " " + string.Join(",", Living().Select(e => e.name + (e.IsInScriptedPause ? "(ara)" : "") + " can " + e.CurrentHealth.ToString("F0"))) + ", " + Clock());
        if (kind >= RunRoomKind.MiniBoss) Check("bossGeldi:" + room.name, bossSeen);
        // Zorunlu elit (ForceElite) odasi: dalga basina bir elit, en az iki.
        bool forced = room.waves.Count(w => w.enemyGroups != null && w.enemyGroups.Any(g => g.eliteSpawnMode == EliteSpawnMode.ForceElite)) >= 2;
        if (kind == RunRoomKind.Elite || forced) Check("elitler:" + room.name, elites.Count >= 2, elites.Count + " elit: " + string.Join(",", elites.Select(e => e.EnemyData != null ? e.EnemyData.name : e.GetType().Name)));
        rows.Add(where + " " + room.name + " [" + kind + "] " + (AstralRoom.Current != null && AstralRoom.Current.Arena != null ? AstralRoom.Current.Arena.scene : "-")
            + " | " + string.Join(",", types) + " | elit " + elites.Count + (bossInfo.Length > 0 ? " | " + bossInfo : ""));
    }

    private static string CheckKosuBoss(RoomSO room, RunRoomKind kind, EnemyBase boss, CharacterVisualCatalogSO catalog)
    {
        EnemySO data = boss.EnemyData;
        string dataName = data != null ? data.name : "-";
        AstralCharacterVisual visual = boss.GetComponentInChildren<AstralCharacterVisual>(true);
        CharacterVisualCatalogSO.Entry entry = catalog != null ? catalog.EnemyFor(boss) : null;
        string body = entry != null ? entry.enemyType : "-";
        string info = dataName + " \"" + (data != null ? data.enemyName : "") + "\" can " + boss.MaxHealth.ToString("F0") + ", sinif " + boss.CombatClass + ", govde " + body;
        Check("bossGovdesi:" + room.name, visual != null && visual.Shown, info);
        // EnemyBoss govdesi calisma aninda her zaman Boss sinifidir (levha %6, sersemleme kurallari); mini boss'un
        // verideki sinifi (MiniBoss) ganimet rolunu secer (LootDefaults).
        Check("bossSinifi:" + room.name, boss.CombatClass == EnemyCombatClass.Boss
            && (kind != RunRoomKind.MiniBoss || (data != null && data.combatClass == EnemyCombatClass.MiniBoss)), info);
        if (data != null && PlaceholderBodies.TryGetValue(data.name, out string want))
        {
            // Hat 3F: senaryosu baglanan boss artik yer tutucu degil: gercek adini ve kendi govdesini (katalogda <tur>) tasir.
            bool scripted = boss is EnemyBoss sb && sb.Script != null;
            string own = data.name.StartsWith("Enemy_", StringComparison.Ordinal) ? data.name.Substring(6) : data.name;
            bool named = scripted ? !data.enemyName.Contains("yer tutucu") : data.enemyName.EndsWith("(yer tutucu)", StringComparison.Ordinal);
            string expected = scripted ? own : want;
            Check("yerTutucu:" + data.name, named && body == expected
                && Mathf.Abs(boss.MaxHealth - data.maxHealth) < 1f, info + ", beklenen govde " + expected);
            Shot("k_" + room.name);
        }
        return info;
    }

    /// <summary>
    /// BossProjectile duvar hatasi (Environment katmani yok): boss'un kendi mermisi arena duvarina atilir ve sonmeli;
    /// karsi ornek: bos alana atilan ayni mermi yasar; yarik varsa yariga atilan gecer.
    /// </summary>
    private static IEnumerator BossProjectileWall(EnemyBoss boss)
    {
        AstralRoom room = AstralRoom.Current;
        Transform wall = room != null ? room.GetComponentsInChildren<BoxCollider2D>(true).Select(c => c.transform).FirstOrDefault(t => t.name == "RightWall") : null;
        if (boss.projectilePrefab == null || wall == null)
        {
            Check("bossMermisi:kurulum", false, "prefab " + (boss.projectilePrefab != null) + ", duvar " + (wall != null));
            yield break;
        }
        Collider2D wallCol = wall.GetComponent<Collider2D>();
        Vector2 hit = wallCol.bounds.center;
        Vector2 from = new Vector2(wallCol.bounds.min.x - 3f, Mathf.Clamp(Player().transform.position.y + 3f, wallCol.bounds.min.y + 1f, wallCol.bounds.max.y - 1f));
        Check("bossMermisi:duvarKatmani", wall.gameObject.layer == LayerMask.NameToLayer("Environment") || LayerMask.NameToLayer("Environment") < 0,
            "katman " + LayerMask.LayerToName(wall.gameObject.layer) + " (Environment yok: " + (LayerMask.NameToLayer("Environment") < 0) + ")");

        BossProjectile Shoot(Vector2 at, Vector2 dir)
        {
            GameObject go = Object.Instantiate(boss.projectilePrefab, at, Quaternion.identity);
            BossProjectile p = go.GetComponent<BossProjectile>();
            p.Fire(dir, boss.gameObject);
            return p;
        }

        // Karsi ornek ayni mermide: duvara varmadan once yasar (ucuyor), vardiktan sonra (omur 5 sn) sonmus olmali.
        BossProjectile toWall = Shoot(from, Vector2.right);
        float reach = 3f / Mathf.Max(0.5f, toWall.speed);
        yield return Seconds(reach * 0.4);
        bool flying = toWall != null && toWall.isActiveAndEnabled;
        Vector2 mid = toWall != null ? (Vector2)toWall.transform.position : Vector2.zero;
        yield return Seconds(reach * 0.6 + 0.8);
        Check("bossMermisi:ucuyordu", flying && (mid - from).sqrMagnitude > 0.04f, mid.ToString("F1") + ", " + Clock());
        Check("bossMermisi:duvardaSondu", toWall == null, toWall != null ? "hala " + ((Vector2)toWall.transform.position).ToString("F1") + ", duvar x " + wallCol.bounds.min.x.ToString("F1") : "yok edildi");
        if (toWall != null) Object.Destroy(toWall.gameObject);

        report["bossMermisi"] = "duvar " + wall.name + " @ " + hit.ToString("F1");
    }

    private static GameObject kosuProjectile;

    /// <summary>Yarik (ProjectilePassThrough) mermiyi gecirir: boss mermisi yarigin bir kenarindan obur kenarina atilir.</summary>
    private static IEnumerator RiftProjectile(string where)
    {
        ProjectilePassThrough rift = AstralRoom.Current.GetComponentInChildren<ProjectilePassThrough>(true);
        Collider2D rc = rift.GetComponent<Collider2D>();
        Vector2 start = new Vector2(rc.bounds.min.x - 1.5f, rc.bounds.center.y);
        BossProjectile over = Object.Instantiate(kosuProjectile, start, Quaternion.identity).GetComponent<BossProjectile>();
        over.Fire(Vector2.right, null);
        float speed = Mathf.Max(0.5f, over.speed);
        yield return Seconds((rc.bounds.size.x * 0.5f + 1.5f) / speed); // yarigin ortasina varinca
        bool inside = over != null && over.transform.position.x > rc.bounds.min.x;
        Vector2 at = over != null ? (Vector2)over.transform.position : Vector2.zero;
        Check("bossMermisi:yariktanGecti:" + where, inside, (over != null ? "konum " + at.ToString("F1") : "sondu") + ", yarik x " + rc.bounds.min.x.ToString("F1") + "-" + rc.bounds.max.x.ToString("F1") + ", " + Clock());
        if (over != null) Object.Destroy(over.gameObject);
    }
}
