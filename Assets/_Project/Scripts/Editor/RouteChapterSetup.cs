#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Rota bolumu asset'lerini kurar (Docs/design/form-sistemi.md, bolum 7):
/// - Boss dusman verileri (Enemy_Boss kopyalari): yanki, Demon King, Heroine, iki golge form. Model/AI ayni boss'tur (yer tutucu).
/// - Odalar: buyuk seytanin yankisi, rota basina 3 oda (mevcut oda prefablari, karsi taraf dusmanlari), ebeveyn ve son boss odalari.
/// - Resources/RouteChapter.asset (taslak hikaye metinleriyle).
/// Var olan asset'lere dokunmaz (yalniz eksikleri olusturur, bolum asset'inde bos alanlari doldurur). Undo destekli; sahne kaydetmez.
/// </summary>
public static class RouteChapterSetup
{
    private const string EnemyFolder = "Assets/_Project/ScriptableObjects/Enemies/Normal/";
    private const string RouteEnemyFolder = "Assets/_Project/ScriptableObjects/Enemies/Route";
    private const string RoomFolder = "Assets/_Project/ScriptableObjects/Rooms/";
    private const string RouteRoomFolder = "Assets/_Project/ScriptableObjects/Rooms/Route";
    private const string ChapterPath = "Assets/_Project/Resources/" + RouteChapterSO.ResourcePath + ".asset";

    private static readonly string[] HumanEnemies = { "Enemy_Melee", "Enemy_Duelist", "Enemy_Deadeye", "Enemy_Trapper", "Enemy_Warden", "Enemy_WardenLinker" };
    private static readonly string[] DemonEnemies = { "Enemy_Assassin", "Enemy_Caster", "Enemy_Dasher", "Enemy_Kamikaze", "Enemy_Resonator" };

    [MenuItem("TempoBlade/Rota/Rota Bolumu Asset'lerini Olustur")]
    public static void CreateRouteChapterAssets()
    {
        if (!EditorUtility.DisplayDialog("Rota bölümü",
                "Rota bölümü için boss düşmanları, 11 oda ve Resources/RouteChapter.asset oluşturulacak " +
                "(var olanlara dokunulmaz). Devam edilsin mi?", "Oluştur", "Vazgeç"))
            return;

        EnemySO boss = Load<EnemySO>(EnemyFolder + "Enemy_Boss.asset");
        RoomSO bossRoom = Load<RoomSO>(RoomFolder + "Room_Boss.asset");
        RoomSO room01 = Load<RoomSO>(RoomFolder + "Room_01.asset");
        RoomSO room02 = Load<RoomSO>(RoomFolder + "Room_02.asset");
        if (boss == null || bossRoom == null || room01 == null || room02 == null)
        {
            Debug.LogError("[RouteChapterSetup] Enemy_Boss, Room_Boss, Room_01 veya Room_02 bulunamadi; islem yapilmadi.");
            return;
        }

        Undo.SetCurrentGroupName("Rota bolumu asset'leri");
        int group = Undo.GetCurrentGroup();
        EnsureFolder(RouteEnemyFolder);
        EnsureFolder(RouteRoomFolder);
        EnsureFolder("Assets/_Project/Resources");

        // Boss dusmanlari
        EnemySO echo = BossVariant(boss, "Enemy_BossEcho", "Büyük Şeytanın Yankısı", EnemyFaction.Demon, 0.5f, 1f, 1f, 0.5f);
        EnemySO demonKing = BossVariant(boss, "Enemy_DemonKing", "Demon King", EnemyFaction.Demon, 1.6f, 1.2f, 1f, 2f);
        EnemySO heroine = BossVariant(boss, "Enemy_Heroine", "Heroine", EnemyFaction.Human, 1.4f, 1.15f, 1.1f, 2f);
        EnemySO shadowDemon = BossVariant(boss, "Enemy_ShadowDemon", "Reddedilen Yarı: İblis", EnemyFaction.Demon, 2f, 1.3f, 1.15f, 3f);
        EnemySO shadowHuman = BossVariant(boss, "Enemy_ShadowHuman", "Reddedilen Yarı: İnsan", EnemyFaction.Human, 2f, 1.2f, 1.1f, 3f);

        // Odalar
        RoomSO echoRoom = BossRoom(bossRoom, "Room_BossEcho", "Büyük Şeytanın Yankısı", null, echo, 0.5f);
        RoomSO kingRoom = BossRoom(bossRoom, "Room_Boss_DemonKing", "Şeytan Kalesi: Taht Salonu", DemonEnemies, demonKing, 1.5f);
        RoomSO heroineRoom = BossRoom(bossRoom, "Room_Boss_Heroine", "İnsan Krallığı: Saray", HumanEnemies, heroine, 1.5f);
        RoomSO finalVsDemon = BossRoom(bossRoom, "Room_Final_ShadowDemon", "Durmuş Zaman", null, shadowDemon, 2f);
        RoomSO finalVsHuman = BossRoom(bossRoom, "Room_Final_ShadowHuman", "Durmuş Zaman", null, shadowHuman, 2f);

        var humanRouteRooms = new List<RoomSO>();
        var demonRouteRooms = new List<RoomSO>();
        string[] numerals = { "I", "II", "III" };
        for (int i = 0; i < 3; i++)
        {
            RoomSO template = i == 1 ? room01 : room02;
            humanRouteRooms.Add(RouteRoom(template, $"Route_Human_0{i + 1}", $"Şeytan Kalesi {numerals[i]}", DemonEnemies, i));
            demonRouteRooms.Add(RouteRoom(template, $"Route_Demon_0{i + 1}", $"İnsan Krallığı {numerals[i]}", HumanEnemies, i));
        }

        // Bolum asset'i
        RouteChapterSO chapter = Load<RouteChapterSO>(ChapterPath);
        if (chapter == null)
        {
            chapter = ScriptableObject.CreateInstance<RouteChapterSO>();
            AssetDatabase.CreateAsset(chapter, ChapterPath);
            Undo.RegisterCreatedObjectUndo(chapter, "Rota bolumu");
        }
        else
        {
            Undo.RecordObject(chapter, "Rota bolumu");
        }

        if (chapter.formChoiceBossRoom == null) chapter.formChoiceBossRoom = bossRoom;
        if (chapter.echoBossRoom == null) chapter.echoBossRoom = echoRoom;
        chapter.human ??= new RouteDefinition();
        chapter.demon ??= new RouteDefinition();
        FillRoute(chapter.human, humanRouteRooms, kingRoom, heroineRoom, finalVsDemon);
        FillRoute(chapter.demon, demonRouteRooms, heroineRoom, kingRoom, finalVsHuman);
        FillHumanTexts(chapter.human);
        FillDemonTexts(chapter.demon);
        EditorUtility.SetDirty(chapter);

        Undo.CollapseUndoOperations(group);
        AssetDatabase.SaveAssets();
        Selection.activeObject = chapter;
        Debug.Log("<color=green>[RouteChapterSetup] Rota bolumu hazir: yanki + 2 x (3 oda + ebeveyn) + 2 son boss.</color>");
    }

    private static void FillRoute(RouteDefinition route, List<RoomSO> rooms, RoomSO parent, RoomSO other, RoomSO final)
    {
        if (route.rooms == null || route.rooms.Count == 0) route.rooms = rooms;
        if (route.parentBossRoom == null) route.parentBossRoom = parent;
        if (route.otherParentBossRoom == null) route.otherParentBossRoom = other;
        if (route.finalBossRoom == null) route.finalBossRoom = final;
    }

    // Taslak metinler: kullanicinin hikayesine dayanir, asset'ten duzenlenebilir.
    private static void FillHumanTexts(RouteDefinition r)
    {
        Set(ref r.parentDefeatedTitle, "Demon King düştü");
        Set(ref r.parentLastWords,
            "\"Annen seni benden kaçırdı. Haklıydı. Kahraman partisi yalnız beni değil, halkımın çocuklarını da yakacaktı; o bunu görünce kılıcını onlara çevirdi. Ben seni bir silah olarak yetiştirmek istedim. O, seçebilmeni istedi.\"\n\nKrallık hâlâ onun yalanına inanıyor. Annen orada, sarayda.");
        Set(ref r.killOptionLabel, "ANNENİ DE ÖLDÜR");
        Set(ref r.spareOptionLabel, "BIRAK, GİT");
        Set(ref r.finalBossIntro,
            "Kılıcın havada kaldı. Rüzgâr durdu, alevler dondu. Karşında biri duruyor: boynuzları kırılmamış, gözleri kızıl. Reddettiğin yarın.");
        Set(ref r.endingKillTitle, "Kimsenin çocuğu");
        Set(ref r.endingKillText,
            "İki ebeveynini de kendi elinle gömdün. İnsanlar seni kahraman diye anıyor, ama bunu yüksek sesle söylemeye kimse cesaret edemiyor. Kırık boynuzlarının yerinde artık yalnız sessizlik var.");
        Set(ref r.endingSpareTitle, "Seçilmiş yol");
        Set(ref r.endingSpareText,
            "Annen saraydan çıkıp sana baktı; ne af diledi ne açıklama yaptı. Sen de sormadın. İnsan olmayı seçtin; bunun ne demek olduğunu artık sen belirleyeceksin.");
    }

    private static void FillDemonTexts(RouteDefinition r)
    {
        Set(ref r.parentDefeatedTitle, "Heroine düştü");
        Set(ref r.parentLastWords,
            "\"Seni ondan kaçırdım ki kimsenin silahı olma. Bak... yine de birinin kılıcı oldun.\"\n\nKral kadrosu yerde. Baban kalede seni bekliyor: varisini, silahını.");
        Set(ref r.killOptionLabel, "BABANI DA ÖLDÜR");
        Set(ref r.spareOptionLabel, "KALEYE DÖNME");
        Set(ref r.finalBossIntro,
            "Kan damlası yere düşmeden durdu. Zaman nefesini tuttu. Karşında biri duruyor: kırık boynuzlu, gümüş zırhlı, gözlerinde senin bir zamanki korkun. Reddettiğin yarın.");
        Set(ref r.endingKillTitle, "Kimsenin silahı");
        Set(ref r.endingKillText,
            "Babanın tahtı boş, annenin mezarı isimsiz. Artık seni kullanacak kimse kalmadı. Kanına teslim oldun; ama efendisi yine sensin.");
        Set(ref r.endingSpareTitle, "Varis");
        Set(ref r.endingSpareText,
            "Kaleye dönmedin, ama kalenin kapıları senin için hep açık kalacak. Babanın istediği silah olmadın; onun korktuğu şey oldun: kendi kararını veren bir iblis.");
    }

    private static void Set(ref string field, string value)
    {
        if (string.IsNullOrEmpty(field))
            field = value;
    }

    private static EnemySO BossVariant(EnemySO source, string assetName, string displayName, EnemyFaction faction,
        float healthMul, float damageMul, float speedMul, float goldMul)
    {
        string path = $"{RouteEnemyFolder}/{assetName}.asset";
        EnemySO existing = Load<EnemySO>(path);
        if (existing != null)
            return existing;

        EnemySO e = Object.Instantiate(source);
        e.enemyName = displayName;
        e.maxHealth = source.maxHealth * healthMul;
        e.damage = source.damage * damageMul;
        e.moveSpeed = source.moveSpeed * speedMul;
        e.goldDrop = Mathf.RoundToInt(source.goldDrop * goldMul);
        e.faction = faction;
        e.routeCounterpart = null;
        e.bossProfile = null; // profil BossProfileSetup ile ayrica baglanir (kopya Buyuk Seytan'inkini almasin)
        AssetDatabase.CreateAsset(e, path);
        Undo.RegisterCreatedObjectUndo(e, "Rota boss dusmani");
        return e;
    }

    private static RoomSO BossRoom(RoomSO template, string assetName, string displayName, string[] escorts, EnemySO boss, float goldMul)
    {
        string path = $"{RouteRoomFolder}/{assetName}.asset";
        RoomSO existing = Load<RoomSO>(path);
        if (existing != null)
            return existing;

        RoomSO room = Object.Instantiate(template);
        room.roomName = displayName;
        room.isBossRoom = true;
        room.goldReward = Mathf.RoundToInt(template.goldReward * goldMul);
        room.waves = new List<RoomWave>();
        if (escorts != null)
            room.waves.Add(Wave(escorts, 0, 3, 2));
        room.waves.Add(new RoomWave { waveDelay = 1f, enemyGroups = new List<EnemySpawn> { Spawn(boss, 1, 0f) } });
        AssetDatabase.CreateAsset(room, path);
        Undo.RegisterCreatedObjectUndo(room, "Rota boss odasi");
        return room;
    }

    private static RoomSO RouteRoom(RoomSO template, string assetName, string displayName, string[] pool, int index)
    {
        string path = $"{RouteRoomFolder}/{assetName}.asset";
        RoomSO existing = Load<RoomSO>(path);
        if (existing != null)
            return existing;

        RoomSO room = Object.Instantiate(template);
        room.roomName = displayName;
        room.isBossRoom = false;
        room.waves = new List<RoomWave>();
        int waveCount = 2 + index;
        for (int w = 0; w < waveCount; w++)
            room.waves.Add(Wave(pool, index * 2 + w, 3, 2 + index + (w == waveCount - 1 ? 1 : 0)));
        AssetDatabase.CreateAsset(room, path);
        Undo.RegisterCreatedObjectUndo(room, "Rota odasi");
        return room;
    }

    private static RoomWave Wave(string[] pool, int offset, int types, int countPerType)
    {
        var wave = new RoomWave { waveDelay = 1f, enemyGroups = new List<EnemySpawn>() };
        for (int t = 0; t < types; t++)
        {
            EnemySO enemy = Load<EnemySO>(EnemyFolder + pool[(offset + t) % pool.Length] + ".asset");
            if (enemy != null)
                wave.enemyGroups.Add(Spawn(enemy, countPerType, 0.4f));
        }
        return wave;
    }

    private static EnemySpawn Spawn(EnemySO enemy, int count, float delay)
    {
        return new EnemySpawn { enemyType = enemy, count = count, spawnDelay = delay };
    }

    private static T Load<T>(string path) where T : Object => AssetDatabase.LoadAssetAtPath<T>(path);

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path))
            return;
        string parent = Path.GetDirectoryName(path)?.Replace("\\", "/");
        if (!string.IsNullOrEmpty(parent))
            EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
}
#endif
