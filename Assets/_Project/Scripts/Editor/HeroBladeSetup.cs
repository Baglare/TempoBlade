using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Kahramanin kilicina bicak noktalarini (BladeBase / BladeTip) ekler ve oyuncunun BladeSweep'ine baglar.
/// Kilic modelinin en uzun ekseni bulunur; el kemiginden uzak uc = bicak ucu, tabanin konumu uzunlugun
/// 'baseFraction' kadarinda (kabza + koruma) alinir. Tekrar calistirilinca noktalari gunceller. Onay ister.
/// </summary>
public static class HeroBladeSetup
{
    private const string PlayerPrefabPath = "Assets/_Project/Prefabs/Player.prefab";
    private const string SwordName = "Hero_Sword";
    private const float BaseFraction = 0.19f; // Blender'da kabza+koruma / toplam uzunluk (0.23 / 1.18)

    [MenuItem("TempoBlade/2.5D/5 - Kilic Noktalarini Ekle")]
    private static void Run()
    {
        if (!EditorUtility.DisplayDialog("Kilic noktalari",
                $"{PlayerPrefabPath} icinde '{SwordName}' nesnesine BladeBase ve BladeTip noktalari eklenecek,\n" +
                "oyuncunun BladeSweep bileseni (yoksa eklenir) bu noktalara baglanacak ve prefab kaydedilecek.\n\nDevam edilsin mi?",
                "Evet", "Vazgec"))
            return;

        var root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
        try
        {
            var sword = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == SwordName);
            if (sword == null)
            {
                EditorUtility.DisplayDialog("Kilic noktalari", $"'{SwordName}' bulunamadi. Once '3 - Kahraman Modelini Player'a Tak' menusunu calistir.", "Tamam");
                return;
            }

            Mesh mesh = null;
            if (sword.TryGetComponent<MeshFilter>(out var mf)) mesh = mf.sharedMesh;
            if (mesh == null && sword.TryGetComponent<SkinnedMeshRenderer>(out var smr)) mesh = smr.sharedMesh;
            if (mesh == null)
            {
                EditorUtility.DisplayDialog("Kilic noktalari", $"'{SwordName}' uzerinde mesh yok.", "Tamam");
                return;
            }

            Bounds b = mesh.bounds;
            int axis = b.size.x >= b.size.y && b.size.x >= b.size.z ? 0 : (b.size.y >= b.size.z ? 1 : 2);
            Vector3 endA = b.center, endB = b.center;
            endA[axis] = b.min[axis];
            endB[axis] = b.max[axis];

            // El kemigi (ust nesne) uzak olan uc = bicak ucu
            Vector3 hand = sword.parent != null ? sword.parent.position : sword.position;
            float dA = Vector3.Distance(sword.TransformPoint(endA), hand);
            float dB = Vector3.Distance(sword.TransformPoint(endB), hand);
            Vector3 tipLocal = dA > dB ? endA : endB;
            Vector3 gripLocal = dA > dB ? endB : endA;
            Vector3 baseLocal = Vector3.Lerp(gripLocal, tipLocal, BaseFraction);

            var baseT = GetOrCreate(sword, "BladeBase", baseLocal);
            var tipT = GetOrCreate(sword, "BladeTip", tipLocal);

            var combat = root.GetComponentInChildren<PlayerCombat>(true);
            var sweep = combat != null ? combat.GetComponent<BladeSweep>() : root.GetComponentInChildren<BladeSweep>(true);
            if (sweep == null && combat != null)
            {
                sweep = combat.gameObject.AddComponent<BladeSweep>();
                sweep.layers = combat.enemyLayers;
            }
            if (sweep == null)
            {
                EditorUtility.DisplayDialog("Kilic noktalari", "PlayerCombat bulunamadi.", "Tamam");
                return;
            }

            sweep.bladeBase = baseT;
            sweep.bladeTip = tipT;
            if (combat != null) combat.bladeSweep = sweep;

            PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
            float length = Vector3.Distance(sword.TransformPoint(baseLocal), sword.TransformPoint(tipLocal));
            Debug.Log($"HeroBladeSetup: Bicak noktalari eklendi (eksen {"XYZ"[axis]}, bicak uzunlugu ~{length:0.00} birim) ve BladeSweep'e baglandi.");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static Transform GetOrCreate(Transform parent, string name, Vector3 localPos)
    {
        var t = parent.Find(name);
        if (t == null)
        {
            t = new GameObject(name).transform;
            t.SetParent(parent, false);
        }
        t.localPosition = localPos;
        t.localRotation = Quaternion.identity;
        t.localScale = Vector3.one;
        t.gameObject.layer = parent.gameObject.layer;
        return t;
    }
}
