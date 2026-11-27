#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

/// <summary>
/// Dusman EnemySO asset'lerine Insan/Seytan tarafini ve rota karsiligini atar (Docs/design/form-sistemi.md, bolum 7).
/// Taraf onerisi (prompt belgesi): insan = Melee, Duelist, Deadeye, Trapper, Warden, WardenLinker;
/// seytan = Caster, Kamikaze, Assassin, Dasher, Resonator, Boss. Karsiliklar ayni rol icindir.
/// Elle ayarlanmis asset'lere dokunmaz: yalniz tarafi Unassigned olanlara taraf, karsiligi bos olanlara karsilik yazar.
/// Undo destekli; sahne kaydetmez.
/// </summary>
public static class HeroFormEnemyFactionSetup
{
    private const string Folder = "Assets/_Project/ScriptableObjects/Enemies/Normal/";

    // (asset adi, taraf, karsilik asset adi veya null)
    private static readonly (string name, EnemyFaction faction, string counterpart)[] Map =
    {
        ("Enemy_Melee", EnemyFaction.Human, "Enemy_Assassin"),
        ("Enemy_Duelist", EnemyFaction.Human, "Enemy_Dasher"),
        ("Enemy_Deadeye", EnemyFaction.Human, "Enemy_Caster"),
        ("Enemy_Trapper", EnemyFaction.Human, "Enemy_Resonator"),
        ("Enemy_Warden", EnemyFaction.Human, null),
        ("Enemy_WardenLinker", EnemyFaction.Human, null),
        ("Enemy_Assassin", EnemyFaction.Demon, "Enemy_Melee"),
        ("Enemy_Dasher", EnemyFaction.Demon, "Enemy_Duelist"),
        ("Enemy_Caster", EnemyFaction.Demon, "Enemy_Deadeye"),
        ("Enemy_Resonator", EnemyFaction.Demon, "Enemy_Trapper"),
        ("Enemy_Kamikaze", EnemyFaction.Demon, "Enemy_Melee"),
        ("Enemy_Boss", EnemyFaction.Demon, null),
    };

    [MenuItem("TempoBlade/Form (Test)/Dusman Taraflarini Ata", false, 80)]
    public static void AssignFactions()
    {
        if (!EditorUtility.DisplayDialog("Düşman tarafları",
                "Normal düşman asset'lerine İnsan/Şeytan tarafı ve rota karşılığı atanacak " +
                "(yalnız boş olan alanlar doldurulur). Devam edilsin mi?", "Ata", "Vazgeç"))
            return;

        Undo.SetCurrentGroupName("Dusman taraflarini ata");
        int group = Undo.GetCurrentGroup();
        int changed = 0;

        foreach (var entry in Map)
        {
            EnemySO enemy = AssetDatabase.LoadAssetAtPath<EnemySO>(Folder + entry.name + ".asset");
            if (enemy == null)
            {
                Debug.LogWarning($"[HeroFormEnemyFactionSetup] Bulunamadi: {entry.name}");
                continue;
            }

            EnemySO counterpart = entry.counterpart != null
                ? AssetDatabase.LoadAssetAtPath<EnemySO>(Folder + entry.counterpart + ".asset")
                : null;

            bool setFaction = enemy.faction == EnemyFaction.Unassigned;
            bool setCounterpart = enemy.routeCounterpart == null && counterpart != null;
            if (!setFaction && !setCounterpart)
                continue;

            Undo.RecordObject(enemy, "Dusman tarafi");
            if (setFaction) enemy.faction = entry.faction;
            if (setCounterpart) enemy.routeCounterpart = counterpart;
            EditorUtility.SetDirty(enemy);
            changed++;
        }

        Undo.CollapseUndoOperations(group);
        AssetDatabase.SaveAssets();
        Debug.Log($"<color=green>[HeroFormEnemyFactionSetup] {changed} dusman asset'i guncellendi.</color>");
    }
}
#endif
