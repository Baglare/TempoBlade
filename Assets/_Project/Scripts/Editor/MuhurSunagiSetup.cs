#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Combat Overhaul F5c: acik Hub sahnesine "MuhurSunagi" HubInteractable'ini (OpenSealAltar) ekler. E ile skill tree paneli
/// duzenlenebilir acilir. Onay ister, tek Undo grubudur, tekrar calistirmak guvenlidir (nesne varsa bir sey yapmaz),
/// sahneyi KAYDETMEZ. Yeni model eklemez: istasyon, Hub arenasinin (Iso3DArena) sol arka kristal kumesinin onune konur;
/// ayarlar sahnedeki mevcut bir etkilesim nesnesinden (Demirci > Dukkan > herhangi biri) kopyalanir.
/// Menu calistirilmasa da Hub'da Tab paneli duzenlenebilir acar (SkillTreeManager).
/// </summary>
public static class MuhurSunagiSetup
{
    private const string MenuPath = "TempoBlade/Kurulum/Combat Overhaul/Muhur Sunagini Hub Sahnesine Ekle";
    private const string HubSceneName = "Hub";
    private const string ObjectName = "MuhurSunagi";
    private const string Title = "Mühür Sunağı";

    [MenuItem(MenuPath, false, 40)]
    public static void AddSealAltarToHub()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog(Title, "Play Mode açıkken sahneye nesne eklenmez. Önce Play Mode'dan çık.", "Tamam");
            return;
        }

        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || scene.name != HubSceneName)
        {
            EditorUtility.DisplayDialog(Title,
                "Etkin sahne Hub değil (şu an: \"" + scene.name + "\"). Hub sahnesini aç ve etkin yap, sonra menüyü yeniden çalıştır.", "Tamam");
            return;
        }

        foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (t.gameObject.scene == scene && t.name == ObjectName)
            {
                Selection.activeGameObject = t.gameObject;
                EditorUtility.DisplayDialog(Title, "\"" + ObjectName + "\" zaten sahnede var; bir şey yapılmadı (nesne seçildi).", "Tamam");
                return;
            }
        }

        HubInteractable template = FindTemplate(scene, out List<HubInteractable> existing);
        Vector2 pos = ResolvePosition(scene, out string how);

        if (!EditorUtility.DisplayDialog(Title,
                "Hub sahnesine \"" + ObjectName + "\" (HubInteractable, Mühür Sunağı: yetenek mühürlerini düzenle) eklenecek.\n\n" +
                "Konum: " + pos.x.ToString("0.00") + ", " + pos.y.ToString("0.00") + " (" + how + ")\n" +
                (template != null ? "Ayarlar \"" + template.name + "\" nesnesinden kopyalanır.\n" : "Sahnede şablon etkileşim nesnesi yok; varsayılan ayarlar kullanılır.\n") +
                "\nSahne KAYDEDİLMEZ; ekledikten sonra kendin kaydet. Devam edilsin mi?", "Ekle", "Vazgeç"))
            return;

        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Mühür Sunağı ekle");
        int group = Undo.GetCurrentGroup();

        var go = new GameObject(ObjectName);
        SceneManager.MoveGameObjectToScene(go, scene);
        Undo.RegisterCreatedObjectUndo(go, "Mühür Sunağı ekle");

        if (template != null)
        {
            go.layer = template.gameObject.layer;
            if (template.transform.parent != null)
                go.transform.SetParent(template.transform.parent, false);
        }

        var comp = Undo.AddComponent<HubInteractable>(go);
        if (template != null)
        {
            // Sablonun serilestirilmis varsayilanlari (yaricap vb.) birebir; tur ve yazi bize ait.
            var src = new SerializedObject(template);
            var dst = new SerializedObject(comp);
            SerializedProperty it = src.GetIterator();
            bool enter = true;
            while (it.NextVisible(enter))
            {
                enter = false;
                if (it.name == "m_Script" || it.name == "interactionType" || it.name == "promptText") continue;
                dst.CopyFromSerializedProperty(it);
            }
            dst.ApplyModifiedPropertiesWithoutUndo();

            foreach (Component c in template.GetComponents<Component>())
            {
                if (!(c is Collider2D) && !(c is Collider)) continue;
                if (ComponentUtility.CopyComponent(c)) ComponentUtility.PasteComponentAsNew(go);
            }
        }

        comp.interactionType = HubInteractable.InteractionType.OpenSealAltar;
        comp.promptText = "[E] - Mühür Sunağı";

        bool nudged = false;
        pos = ResolveOverlap(scene, pos, comp.interactionRadius, existing, ref nudged);
        go.transform.position = new Vector3(pos.x, pos.y, 0f);

        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = go;

        string msg = "\"" + ObjectName + "\" eklendi: " + pos.x.ToString("0.00") + ", " + pos.y.ToString("0.00") + " (" + how + ")." +
                     (nudged ? "\nBaşka bir etkileşim nesnesiyle çakıştığı için yana kaydırıldı." : string.Empty) +
                     "\n\nSahne KAYDEDİLMEDİ: Ctrl+S ile Hub sahnesini kaydet. Nesnede model yok; istasyon arenanın kristal kümesinin önündedir.";
        Debug.Log("[MuhurSunagiSetup] " + msg);
        EditorUtility.DisplayDialog(Title, msg, "Tamam");
    }

    private static HubInteractable FindTemplate(Scene scene, out List<HubInteractable> all)
    {
        all = new List<HubInteractable>();
        HubInteractable blacksmith = null, shop = null, any = null;
        foreach (HubInteractable h in Object.FindObjectsByType<HubInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (h.gameObject.scene != scene) continue;
            all.Add(h);
            if (any == null) any = h;
            if (h.interactionType == HubInteractable.InteractionType.OpenBlacksmith && blacksmith == null) blacksmith = h;
            if (h.interactionType == HubInteractable.InteractionType.OpenShop && shop == null) shop = h;
        }
        return blacksmith != null ? blacksmith : (shop != null ? shop : any);
    }

    /// <summary>
    /// Iso3DArena (Hub) sol arka kristal kumesini (x = -alan.x * 0.225, z = halfD - 1.2) kurar; istasyon onun 2 birim onune,
    /// z = halfD - 3.2'ye konur. z derinligi oyun y'sine sin(35) ile iner: y = merkez.y + alan.y/2 - 3.2 * sin.
    /// </summary>
    private static Vector2 ResolvePosition(Scene scene, out string how)
    {
        float sin = Mathf.Sin(Iso3DSettings.ElevationDeg * Mathf.Deg2Rad);

        Iso3DArena arena = null;
        foreach (Iso3DArena a in Object.FindObjectsByType<Iso3DArena>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (a.gameObject.scene == scene && a.style == Iso3DArena.Style.Hub) { arena = a; break; }
        if (arena != null && arena.size.x > 0f && arena.size.y > 0f)
        {
            Vector2 c = arena.transform.position;
            how = "Hub arenasının sol kristal kümesi önü, arena boyutundan";
            return new Vector2(c.x - arena.size.x * 0.225f, c.y + arena.size.y * 0.5f - 3.2f * sin);
        }

        HubPlayArea play = null;
        foreach (HubPlayArea p in Object.FindObjectsByType<HubPlayArea>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (p.gameObject.scene == scene) { play = p; break; }
        if (play != null && play.size.x > 0.01f && play.size.y > 0.01f)
        {
            const float wallMargin = 1.25f; // HubRuntimeWallBuilder.EnsureWalls varsayilan kenar payi
            float areaX = play.size.x + wallMargin * 2f, areaY = play.size.y + wallMargin * 2f;
            how = "Hub arenasının sol kristal kümesi önü, HubPlayArea + duvar payından";
            return new Vector2(play.center.x - areaX * 0.225f, play.center.y + areaY * 0.5f - 3.2f * sin);
        }

        how = "HubPlayArea yok; varsayılan nokta (-3, 0)";
        return new Vector2(-3f, 0f);
    }

    private static Vector2 ResolveOverlap(Scene scene, Vector2 pos, float radius, List<HubInteractable> others, ref bool nudged)
    {
        HubPlayArea play = null;
        foreach (HubPlayArea p in Object.FindObjectsByType<HubPlayArea>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (p.gameObject.scene == scene) { play = p; break; }
        float minX = play != null ? play.center.x - play.size.x * 0.5f + 0.5f : float.NegativeInfinity;

        // E iki nesneye birden gitmesin: sola (duvara dogru) kaydir.
        for (int guard = 0; guard < 200 && Overlaps(pos, radius, others); guard++)
        {
            if (pos.x - 0.1f < minX) break;
            pos.x -= 0.1f;
            nudged = true;
        }
        return pos;
    }

    private static bool Overlaps(Vector2 pos, float radius, List<HubInteractable> others)
    {
        foreach (HubInteractable o in others)
        {
            if (o == null) continue;
            if (Vector2.Distance(pos, o.transform.position) < radius + o.interactionRadius) return true;
        }
        return false;
    }
}
#endif
