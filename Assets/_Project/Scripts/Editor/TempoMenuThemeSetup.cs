using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// TempoBlade/UI/Menu Temasini Bu Sahneye Uygula:
/// acik sahnedeki ekran tuvallerine TempoMenuStyler ekler (Undo destekli, sahne KAYDEDILMEZ, tekrar calistirmada cogaltmaz).
/// MainMenuManager olan sahnede en cok dugmeli tuval "MainMenu" kipine alinir (stil panosu ana menu duzeni).
/// Oyun ici HUD tuvalleri (TempoUI / TempoBladeMeterUI / PlayerHealthUI iceren) atlanir.
/// Tema calisma aninda uygulanir; sahnedeki nesnelerin kendisi degismez. Geri almak: bileseni silmek.
/// </summary>
public static class TempoMenuThemeSetup
{
    [MenuItem("TempoBlade/UI/Menu Temasini Bu Sahneye Uygula")]
    private static void Apply()
    {
        var canvases = new List<Canvas>();
        foreach (var c in Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (!c.isRootCanvas || c.renderMode == RenderMode.WorldSpace) continue;
            if (c.GetComponentInChildren<TempoUI>(true) != null || c.GetComponentInChildren<TempoBladeMeterUI>(true) != null ||
                c.GetComponentInChildren<PlayerHealthUI>(true) != null) continue;
            canvases.Add(c);
        }

        if (canvases.Count == 0)
        {
            EditorUtility.DisplayDialog("Menu temasi", "Bu sahnede temalanacak menu tuvali bulunamadi (HUD tuvalleri atlanir).", "Tamam");
            return;
        }

        Canvas mainMenuCanvas = null;
        if (Object.FindAnyObjectByType<MainMenuManager>() != null)
        {
            int best = -1;
            foreach (var c in canvases)
            {
                int n = c.GetComponentsInChildren<Button>(true).Length;
                if (n > best) { best = n; mainMenuCanvas = c; }
            }
        }

        string msg = "Su tuvallere TempoMenuStyler eklenecek (sahne kaydedilmez):\n\n";
        foreach (var c in canvases) msg += $"- {c.name}{(c == mainMenuCanvas ? "  (ana menu duzeni)" : "")}\n";
        msg += "\nDevam edilsin mi?";
        if (!EditorUtility.DisplayDialog("Menu temasi", msg, "Evet", "Vazgec")) return;

        foreach (var c in canvases)
        {
            var styler = c.GetComponent<TempoMenuStyler>();
            if (styler == null) styler = Undo.AddComponent<TempoMenuStyler>(c.gameObject);
            else Undo.RecordObject(styler, "Menu temasi");
            styler.mode = c == mainMenuCanvas ? TempoMenuStyler.Mode.MainMenu : TempoMenuStyler.Mode.Generic;
            EditorSceneManager.MarkSceneDirty(c.gameObject.scene);
        }

        Debug.Log($"TempoMenuThemeSetup: {canvases.Count} tuvale tema eklendi. Kaydetmek icin sahneyi kaydet (Ctrl+S).");
    }
}
