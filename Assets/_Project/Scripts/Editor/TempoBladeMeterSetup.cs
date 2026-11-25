using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Acik sahnedeki eski TempoUI cubugunun yanina kilic tempo sayacini (TempoBladeMeterUI) ekler.
/// Tekrarlanabilir: sahnede zaten bir sayac varsa yenisini eklemez, onu secer.
/// Undo destekli; eski cubugu silmez, yalnizca gizler. Sahneyi kaydetmez, yalnizca kirli isaretler.
/// </summary>
public static class TempoBladeMeterSetup
{
    private const string MenuAdd = "TempoBlade/HUD/Kilic Tempo Sayacini Ekle";

    [MenuItem(MenuAdd)]
    private static void AddMeter()
    {
        var existing = Object.FindAnyObjectByType<TempoBladeMeterUI>(FindObjectsInactive.Include);
        if (existing != null)
        {
            Selection.activeGameObject = existing.gameObject;
            Debug.Log("TempoBladeMeterSetup: Sahnede zaten bir kilic tempo sayaci var; yenisi eklenmedi.", existing);
            return;
        }

        var tempoUI = Object.FindAnyObjectByType<TempoUI>(FindObjectsInactive.Include);
        Transform parent = null;
        if (tempoUI != null && tempoUI.tempoSlider != null)
            parent = tempoUI.tempoSlider.transform.parent;
        if (parent == null)
        {
            var canvas = tempoUI != null ? tempoUI.GetComponentInParent<Canvas>(true) : Object.FindAnyObjectByType<Canvas>();
            if (canvas == null)
            {
                EditorUtility.DisplayDialog("Kilic tempo sayaci",
                    "Acik sahnede TempoUI veya Canvas bulunamadi. Gameplay sahnesini acip tekrar dene.", "Tamam");
                return;
            }
            parent = canvas.transform;
        }

        Undo.SetCurrentGroupName("Kilic tempo sayaci ekle");
        int group = Undo.GetCurrentGroup();

        var go = new GameObject("TempoBladeMeter", typeof(RectTransform));
        Undo.RegisterCreatedObjectUndo(go, "Kilic tempo sayaci ekle");
        go.layer = parent.gameObject.layer;
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(24f, -24f);
        Undo.AddComponent<TempoBladeMeterUI>(go);

        if (tempoUI != null && tempoUI.tempoSlider != null && tempoUI.tempoSlider.gameObject.activeSelf)
        {
            Undo.RecordObject(tempoUI.tempoSlider.gameObject, "Eski tempo cubugunu gizle");
            tempoUI.tempoSlider.gameObject.SetActive(false);
        }

        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(go.scene);
        Selection.activeGameObject = go;
        Debug.Log("TempoBladeMeterSetup: Kilic tempo sayaci eklendi, eski tempo cubugu gizlendi. " +
                  "Sahneyi kaydetmeyi unutma; geri almak icin Ctrl+Z.", go);
    }
}
