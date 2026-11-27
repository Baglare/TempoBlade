#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Boss profillerini kurar ve boss dusman verilerine baglar (Docs/design/boss-saldirilari.md).
/// Var olan profil asset'lerine ve elle atanmis bossProfile alanlarina dokunmaz (yalniz eksikleri olusturur/doldurur).
/// Rota boss verileri once "TempoBlade/Rota/Rota Bolumu Asset'lerini Olustur" ile kurulmus olmalidir.
/// Undo destekli; sahne kaydetmez.
/// </summary>
public static class BossProfileSetup
{
    private const string ProfileFolder = "Assets/_Project/ScriptableObjects/Bosses";
    private const string NormalEnemies = "Assets/_Project/ScriptableObjects/Enemies/Normal/";
    private const string RouteEnemies = "Assets/_Project/ScriptableObjects/Enemies/Route/";

    [MenuItem("TempoBlade/Rota/Boss Profillerini Olustur ve Bagla")]
    public static void CreateAndAssign()
    {
        if (!EditorUtility.DisplayDialog("Boss profilleri",
                "6 boss profili oluşturulacak ve boss verilerine bağlanacak (var olanlara dokunulmaz). " +
                "Büyük Şeytan da yeni hamleler kazanır. Devam edilsin mi?", "Oluştur", "Vazgeç"))
            return;

        Undo.SetCurrentGroupName("Boss profilleri");
        int group = Undo.GetCurrentGroup();
        EnsureFolder(ProfileFolder);

        EnemySO kamikaze = Enemy("Enemy_Kamikaze"), assassin = Enemy("Enemy_Assassin"), caster = Enemy("Enemy_Caster");
        EnemySO duelist = Enemy("Enemy_Duelist"), deadeye = Enemy("Enemy_Deadeye");

        Assign(NormalEnemies + "Enemy_Boss.asset", Profile("Boss_BuyukSeytan", p =>
        {
            p.displayName = "Büyük Şeytan";
            p.introLine = "Yarı kanlı... Ya seni ben yaparım ya da sen beni.";
            p.phase2Line = "Kanım kaynıyor! Gör bakalım ne olduğunu!";
            p.phase2KeepsDistance = true;
            p.phase1Moves = new List<BossMoveEntry>
            {
                M(BossMoveType.MeleeCombo, 3f, 0f, 2.5f),
                M(BossMoveType.SprintDash, 2f, 3f, 99f),
                Slam(1.5f, 3f, 0.9f, 6f),
                Summon(1f, kamikaze, 2, 14f),
            };
            p.phase2Moves = new List<BossMoveEntry>
            {
                M(BossMoveType.BulletRing, 3f),
                Fan(2f, 5, 0.55f),
                Leap(1.5f, 2.5f, 0.9f, 5f),
                Summon(1f, kamikaze, 2, 16f),
            };
        }));

        Assign(RouteEnemies + "Enemy_BossEcho.asset", Profile("Boss_Yanki", p =>
        {
            p.displayName = "Büyük Şeytanın Yankısı";
            p.introLine = "Bu bir anı. Bir kez daha öldür beni.";
            p.phase2Line = "Anılar da kanar.";
            p.phase2KeepsDistance = true;
            p.phase2CooldownMultiplier = 0.7f;
            p.phase1Moves = new List<BossMoveEntry>
            {
                M(BossMoveType.MeleeCombo, 3f, 0f, 2.5f),
                M(BossMoveType.SprintDash, 2f, 3f, 99f),
                Slam(1f, 2.8f, 0.85f, 6f),
            };
            p.phase2Moves = new List<BossMoveEntry> { M(BossMoveType.BulletRing, 3f), Fan(1.5f, 5, 0.5f) };
        }));

        Assign(RouteEnemies + "Enemy_DemonKing.asset", Profile("Boss_DemonKing", p =>
        {
            p.displayName = "Demon King";
            p.introLine = "Halkım için. Senin için bile.";
            p.phase2Line = "Annen haklıydı. Ama ben de haklıyım.";
            p.deathLine = "Özgürce... seç...";
            p.phase2HealthThreshold = 0.5f;
            p.phase1Moves = new List<BossMoveEntry>
            {
                Guard(2f, 1.4f, 5f),
                M(BossMoveType.MeleeCombo, 2f, 0f, 2.5f),
                Slam(1.5f, 3.2f, 0.9f, 6f),
                Summon(0.8f, assassin, 1, 16f),
                Summon(0.8f, caster, 1, 18f),
                Delayed(1f, 0.7f),
                M(BossMoveType.SprintDash, 1f, 4f, 99f),
            };
            p.phase2Moves = new List<BossMoveEntry>
            {
                Slam(2f, 3.4f, 0.85f, 4f),
                Leap(2f, 2.6f, 0.9f, 4f),
                Chain(1.5f, 4, 0.3f, true),
                Summon(1f, assassin, 2, 14f),
                Guard(1f, 1.2f, 5f),
            };
        }));

        Assign(RouteEnemies + "Enemy_Heroine.asset", Profile("Boss_Heroine", p =>
        {
            p.displayName = "Heroine";
            p.introLine = "Seni kimsenin silahı olma diye kaçırdım.";
            p.phase2Line = "Bak bana. Hâlâ seçebilirsin.";
            p.deathLine = "Yine de... birinin kılıcı oldun...";
            p.phase1Moves = new List<BossMoveEntry>
            {
                Chain(3f, 5, 0.26f, true),
                Guard(2f, 1.0f, 4f),
                Delayed(2f, 0.65f),
                M(BossMoveType.SprintDash, 1f, 3.5f, 99f),
            };
            p.phase2Moves = new List<BossMoveEntry>
            {
                Chain(3f, 6, 0.24f, true),
                Delayed(2f, 0.6f),
                Leap(1f, 2.2f, 0.8f, 6f),
                Summon(1f, duelist, 1, 16f),
                Summon(0.8f, deadeye, 1, 18f),
            };
        }));

        // Insan rotasinin sonu: oyuncu Insan, golge Iblis (reddedilen yari).
        Assign(RouteEnemies + "Enemy_ShadowDemon.asset", Profile("Boss_GolgeIblis", p =>
        {
            p.displayName = "Reddedilen Yarı: İblis";
            p.introLine = "Sen beni reddettin. Ben seni izledim.";
            p.phase2Line = "Kanımı sen döktün. Şimdi tadına bak.";
            p.isMirror = true;
            p.mirrorForm = TempoBladeForm.Demon;
            p.phase1Moves = new List<BossMoveEntry>
            {
                Chain(2f, 4, 0.28f, true),
                Dash(2f, 0.5f),
                Blood(1.5f, 1.3f, 6f),
                Leap(1f, 2.4f, 0.85f, 5f),
                Delayed(1f, 0.65f),
                Echo(1f),
            };
            p.phase2Moves = new List<BossMoveEntry>
            {
                Dash(2.5f, 0.45f),
                Chain(2f, 5, 0.25f, true),
                Echo(2f),
                Blood(1.5f, 1.2f, 5f),
                Slam(1f, 3f, 0.8f, 5f),
            };
        }));

        // Iblis rotasinin sonu: oyuncu Iblis, golge Insan.
        Assign(RouteEnemies + "Enemy_ShadowHuman.asset", Profile("Boss_GolgeInsan", p =>
        {
            p.displayName = "Reddedilen Yarı: İnsan";
            p.introLine = "Boynuzlarını kırabilirdin. Ben kırdım.";
            p.phase2Line = "Her darbene bir cevabım var.";
            p.isMirror = true;
            p.mirrorForm = TempoBladeForm.Human;
            p.mirrorSidestepChance = 0.35f;
            p.phase1Moves = new List<BossMoveEntry>
            {
                Guard(2f, 1.1f, 4f),
                Delayed(2f, 0.65f),
                Chain(2f, 3, 0.3f, false),
                M(BossMoveType.SprintDash, 1f, 3.5f, 99f),
                Echo(1f),
            };
            p.phase2Moves = new List<BossMoveEntry>
            {
                Guard(2f, 1.0f, 3.5f),
                Delayed(2f, 0.6f),
                Chain(2f, 4, 0.27f, true),
                Echo(2f),
                Fan(1f, 3, 0.55f),
            };
        }));

        Undo.CollapseUndoOperations(group);
        AssetDatabase.SaveAssets();
        Debug.Log("<color=green>[BossProfileSetup] Boss profilleri hazir ve baglandi.</color>");
    }

    // ── hamle kisayollari ──
    private static BossMoveEntry M(BossMoveType t, float w, float min = 0f, float max = 99f) => BossMoveEntry.Make(t, w, min, max);
    private static BossMoveEntry Slam(float w, float radius, float windup, float cd) =>
        new BossMoveEntry { type = BossMoveType.GroundSlam, weight = w, maxRange = radius + 0.5f, radius = radius, windup = windup, heavy = true, moveCooldown = cd, recovery = 0.8f, damageMultiplier = 1.3f };
    private static BossMoveEntry Leap(float w, float radius, float windup, float cd) =>
        new BossMoveEntry { type = BossMoveType.LeapSlam, weight = w, minRange = 2.5f, maxRange = 12f, radius = radius, windup = windup, heavy = true, moveCooldown = cd, recovery = 0.8f, damageMultiplier = 1.2f };
    private static BossMoveEntry Fan(float w, int count, float windup) =>
        new BossMoveEntry { type = BossMoveType.ProjectileFan, weight = w, minRange = 2f, count = count, windup = windup, recovery = 0.6f };
    private static BossMoveEntry Summon(float w, EnemySO who, int count, float cd) =>
        new BossMoveEntry { type = BossMoveType.Summon, weight = w, summon = who, count = count, windup = 0.6f, moveCooldown = cd, recovery = 0.5f };
    private static BossMoveEntry Guard(float w, float duration, float cd) =>
        new BossMoveEntry { type = BossMoveType.GuardStance, weight = w, maxRange = 4f, duration = duration, moveCooldown = cd, recovery = 0.4f };
    private static BossMoveEntry Delayed(float w, float windup) =>
        new BossMoveEntry { type = BossMoveType.DelayedStrike, weight = w, maxRange = 3f, windup = windup, recovery = 0.6f };
    private static BossMoveEntry Chain(float w, int count, float windup, bool heavyLast) =>
        new BossMoveEntry { type = BossMoveType.ChainStrike, weight = w, maxRange = 3.5f, count = count, windup = windup, heavy = heavyLast, recovery = 0.9f };
    private static BossMoveEntry Blood(float w, float duration, float cd) =>
        new BossMoveEntry { type = BossMoveType.BloodStance, weight = w, maxRange = 4f, duration = duration, moveCooldown = cd, recovery = 0.4f };
    private static BossMoveEntry Dash(float w, float windup) =>
        new BossMoveEntry { type = BossMoveType.ShadowDash, weight = w, minRange = 1.5f, maxRange = 9f, windup = windup, damageMultiplier = 1.1f, recovery = 0.6f };
    private static BossMoveEntry Echo(float w) =>
        new BossMoveEntry { type = BossMoveType.EchoCombo, weight = w, maxRange = 3.5f, count = 4, windup = 0.3f, moveCooldown = 8f, recovery = 1f };

    // ── asset yardimcilari ──
    private static BossProfileSO Profile(string assetName, System.Action<BossProfileSO> fill)
    {
        string path = $"{ProfileFolder}/{assetName}.asset";
        var existing = AssetDatabase.LoadAssetAtPath<BossProfileSO>(path);
        if (existing != null)
            return existing;

        var p = ScriptableObject.CreateInstance<BossProfileSO>();
        fill(p);
        AssetDatabase.CreateAsset(p, path);
        Undo.RegisterCreatedObjectUndo(p, "Boss profili");
        return p;
    }

    private static void Assign(string enemyPath, BossProfileSO profile)
    {
        var enemy = AssetDatabase.LoadAssetAtPath<EnemySO>(enemyPath);
        if (enemy == null)
        {
            Debug.LogWarning($"[BossProfileSetup] Boss verisi bulunamadi: {enemyPath} (rota asset'leri kuruldu mu?)");
            return;
        }
        if (enemy.bossProfile != null)
            return;
        Undo.RecordObject(enemy, "Boss profili bagla");
        enemy.bossProfile = profile;
        EditorUtility.SetDirty(enemy);
    }

    private static EnemySO Enemy(string name) => AssetDatabase.LoadAssetAtPath<EnemySO>(NormalEnemies + name + ".asset");

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path)?.Replace("\\", "/");
        if (!string.IsNullOrEmpty(parent)) EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
}
#endif
