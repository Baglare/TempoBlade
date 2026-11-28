using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Nabiz halkasi ve Olcu kaliplari prototip duzenleyicisi. Yalniz Play Mode'da calisir;
/// sahneyi ya da varliklari degistirmez, yalniz calisan oyuncunun halkasini ve kaydi gunceller.
/// </summary>
public class PulseRingWindow : EditorWindow
{
    private int length = 4;
    private PulseHeart heart = PulseHeart.Demon;
    private readonly List<PulseTokenId> steps = new List<PulseTokenId>();
    private bool loaded;
    private Vector2 scroll;

    [MenuItem("TempoBlade/Nabiz/Halka Duzenleyici (prototip)")]
    private static void Open()
    {
        var w = GetWindow<PulseRingWindow>("Nabız Halkası");
        w.minSize = new Vector2(380f, 360f);
    }

    private void OnEnable() => EditorApplication.playModeStateChanged += OnPlayMode;
    private void OnDisable() => EditorApplication.playModeStateChanged -= OnPlayMode;

    private void OnPlayMode(PlayModeStateChange change)
    {
        loaded = false;
        Repaint();
    }

    private void OnInspectorUpdate()
    {
        if (Application.isPlaying) Repaint();
    }

    private void OnGUI()
    {
        if (!Application.isPlaying)
        {
            EditorGUILayout.HelpBox("Bu pencere yalnız Play Mode'da çalışır. Oyunu başlatıp bir odaya girin.", MessageType.Info);
            return;
        }

        var controller = Object.FindAnyObjectByType<PulseRingController>();
        if (controller == null)
        {
            EditorGUILayout.HelpBox("Sahnede PulseRingController yok (oyuncu henüz doğmadı).", MessageType.Warning);
            return;
        }

        if (!loaded)
        {
            steps.Clear();
            IReadOnlyList<PulseTokenId> live = controller.GetSteps(heart);
            for (int i = 0; i < live.Count; i++) steps.Add(live[i]);
            length = steps.Count;
            loaded = true;
        }

        scroll = EditorGUILayout.BeginScrollView(scroll);

        PulseHeart picked = (PulseHeart)GUILayout.Toolbar((int)heart, new[] { "İblis Kalbi", "İnsan Kalbi" });
        if (picked != heart) { heart = picked; loaded = false; GUIUtility.ExitGUI(); }

        EditorGUILayout.LabelField("Nabız halkası", EditorStyles.boldLabel);
        EditorGUILayout.LabelField("Durum", controller.GetStatus(heart).ToString());
        EditorGUILayout.LabelField("Sıradaki adım", controller.GetHead(heart).ToString());
        int newLength = EditorGUILayout.IntSlider("Uzunluk", length, PulseRing.MinSteps, PulseRing.MaxSteps);
        if (newLength != length)
        {
            length = newLength;
        }
        while (steps.Count < length) steps.Add(PulseTokenId.Es);
        while (steps.Count > length) steps.RemoveAt(steps.Count - 1);

        for (int i = 0; i < steps.Count; i++)
        {
            steps[i] = (PulseTokenId)EditorGUILayout.EnumPopup("Adım " + (i + 1), steps[i]);
            EditorGUILayout.LabelField(" ", PulseTokens.DisplayName(steps[i]) + ": " + PulseTokens.Description(steps[i]), EditorStyles.miniLabel);
        }

        EditorGUILayout.Space();
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Uygula ve Kaydet"))
                controller.ApplyStepsAndSave(heart, steps);
            if (GUILayout.Button("Çalışandan yükle"))
                loaded = false;
        }

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Ölçü kalıpları", EditorStyles.boldLabel);
        bool unlock = EditorGUILayout.Toggle("Prototip: tüm kalıplar açık", OlcuDefaults.UnlockAllForPrototype);
        if (unlock != OlcuDefaults.UnlockAllForPrototype)
            OlcuDefaults.UnlockAllForPrototype = unlock;

        var tracker = Object.FindAnyObjectByType<ComboPatternTracker>();
        if (tracker == null)
        {
            EditorGUILayout.HelpBox("ComboPatternTracker bulunamadı.", MessageType.Warning);
        }
        else
        {
            EditorGUILayout.LabelField("Silah seviyesi", tracker.WeaponLevel.ToString());
            IReadOnlyList<ComboPattern> patterns = tracker.Patterns;
            var sb = new StringBuilder();
            for (int i = 0; i < patterns.Count; i++)
            {
                ComboPattern p = patterns[i];
                if (p == null) continue;
                sb.Clear();
                for (int n = 0; p.notes != null && n < p.notes.Length; n++)
                {
                    if (n > 0) sb.Append(" - ");
                    sb.Append(NoteLetter(p.notes[n]));
                }
                string level = p.requiredWeaponLevel > 0 ? "  (silah sv " + p.requiredWeaponLevel + ")" : string.Empty;
                EditorGUILayout.LabelField(p.displayName + level, sb.ToString());
            }
        }

        EditorGUILayout.EndScrollView();
    }

    private static string NoteLetter(ComboNote n)
    {
        switch (n)
        {
            case ComboNote.Vurus: return "V";
            case ComboNote.Atilma: return "A";
            case ComboNote.Savusturma: return "S";
            case ComboNote.Carpisma: return "Ç";
            default: return "E";
        }
    }
}
