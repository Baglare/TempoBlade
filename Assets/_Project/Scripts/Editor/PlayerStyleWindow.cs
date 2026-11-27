#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

/// <summary>
/// Savas Okuyucu izleme penceresi (TempoBlade/Savas Okuyucu). Play Mode'da oyuncunun karistirilmis profilini,
/// arketiplerini, karsi taktik agirliklarini, tahminleri ve son olaylari canli gosterir. Hicbir asset/sahne degistirmez.
/// </summary>
public class PlayerStyleWindow : EditorWindow
{
    private Vector2 scroll;

    [MenuItem("TempoBlade/Savas Okuyucu")]
    private static void Open() => GetWindow<PlayerStyleWindow>("Savaş Okuyucu");

    private void OnInspectorUpdate()
    {
        if (Application.isPlaying) Repaint();
    }

    private void OnGUI()
    {
        PlayerStyleAnalyzer analyzer = PlayerStyleAnalyzer.Instance;
        if (!Application.isPlaying || analyzer == null)
        {
            EditorGUILayout.HelpBox("Play Mode'da çalışır. Oyuncu savaştıkça profil dolar.", MessageType.Info);
            return;
        }

        PlayerStyleReport r = analyzer.BuildReport();
        PlayerStyleProfile p = r.blended;
        scroll = EditorGUILayout.BeginScrollView(scroll);

        Header($"Karışım: run %{r.runWeight * 100f:0} · kalıcı %{(1f - r.runWeight) * 100f:0}   (tehdit: run {analyzer.RunProfile.threatsSeen:0}, kalıcı {analyzer.PersistentProfile.threatsSeen:0})");
        EditorGUILayout.LabelField("Baskın tarz", r.dominantArchetype, EditorStyles.boldLabel);
        EditorGUILayout.LabelField("Ayna bossun cümlesi", r.taunt, EditorStyles.wordWrappedLabel);

        Header("Arketipler");
        Bar("Savunmacı", r.parrier); Bar("Dansçı", r.dancer); Bar("Saldırgan", r.berserker);
        Bar("Mesafeci", r.spacer); Bar("Çarpışmacı", r.clasher); Bar("Fırsatçı", r.opportunist);

        Header($"Karşı taktikler (en güçlü: {r.TopCounterName()})");
        Bar("Gecikmeli vuruş", r.delayedStrike); Bar("Yanıltma", r.feint); Bar("Kaçışı kovala", r.chaseDodge);
        Bar("Alan saldırısı", r.areaDenial); Bar("Atılma", r.gapCloser); Bar("Ritim kırıcı", r.antiRhythm);
        Bar("Zırhlı devam", r.armoredFollowUp); Bar("Kızıl ağır vuruş", r.unclashable); Bar("Kesintisiz baskı", r.relentless);
        EditorGUILayout.LabelField("Kaçış yönü eğilimi", $"uzak/yakın {r.dodgeSideBias.x:+0.00;-0.00}   sol/sağ {r.dodgeSideBias.y:+0.00;-0.00}");

        Header("Genel savaş kuralları");
        Bar("Oda baskısı", CombatRules.RoomPressure);
        Bar("Adaptif rahatlama", CombatRules.Relief);
        EditorGUILayout.LabelField("Etki", $"bekleme x{Mathf.LerpUnclamped(1f, CombatRules.Asset.cooldownAtFullPressure, CombatRules.RoomPressure):0.00}   hız x{Mathf.LerpUnclamped(1f, CombatRules.Asset.moveSpeedAtFullPressure, CombatRules.RoomPressure):0.00}   yakın sıra {EnemyAttackCoordinator.ActiveCount(EnemyAttackSlot.Melee)}/{EnemyAttackCoordinator.GetLimit(EnemyAttackSlot.Melee)}");

        Header("Okuma");
        Bar("SENİ OKUYOR", r.readMeter);
        Bar("Tahmin edilebilirlik", r.predictability);
        Bar("Alışkanlık gücü", r.habitStrength);
        Bar("Zorlanma", r.struggle);
        EditorGUILayout.LabelField("Tepki süresi", $"{r.reactionSeconds:0.00} sn   parry erkenliği {r.parryEarliness:+0.00;-0.00} sn");
        EditorGUILayout.LabelField("Sonraki uyarıya muhtemel cevap", $"{r.likelyResponse} (%{r.likelyResponseChance * 100f:0})");
        EditorGUILayout.LabelField("Muhtemel sonraki eylem", $"{r.likelyNextAction} (%{r.likelyNextActionChance * 100f:0})");

        Header("Tehdit cevapları");
        for (int i = 0; i < PlayerStyleProfile.ResponseCount; i++)
            Bar(((ThreatResponse)i).ToString(), p.threatResponses.Share(i));

        Header("Eylemler · mesafe · ritim");
        for (int i = 0; i < PlayerStyleProfile.ActionCount; i++)
            Bar(((StyleAction)i).ToString(), p.actions.Share(i));
        string[] dist = { "0–1.5", "1.5–3", "3–5", "5–8", "8+" };
        for (int i = 0; i < dist.Length; i++)
            Bar($"Mesafe {dist[i]}", p.distance.Share(i));
        EditorGUILayout.LabelField("Vuruş aralığı", $"{p.attackInterval.mean:0.00} ± {p.attackInterval.StdDev:0.00} sn   kombo {p.comboLength.mean:0.0}");
        EditorGUILayout.LabelField("Cezalandırma / hasar oranı", $"{p.punishRate.mean:0.00} / {p.hitRate.mean:0.00}   T3 payı {p.timeInT3.mean:0.00}");

        Header($"Yankı kombosu (bu run, {analyzer.BestCombos.Count})");
        foreach (RecordedCombo c in analyzer.BestCombos)
            EditorGUILayout.LabelField($"{c.steps.Length} adım · {c.duration:0.0} sn · {c.totalDamage:0} hasar");

        Header("Son olaylar");
        foreach (string line in analyzer.RecentLog)
            EditorGUILayout.LabelField(line, EditorStyles.miniLabel);

        EditorGUILayout.Space();
        if (GUILayout.Button("Kalıcı profili sıfırla"))
            analyzer.ResetPersistent();

        EditorGUILayout.EndScrollView();
    }

    private static void Header(string text)
    {
        EditorGUILayout.Space(6);
        EditorGUILayout.LabelField(text, EditorStyles.boldLabel);
    }

    private static void Bar(string label, float value)
    {
        Rect rect = EditorGUILayout.GetControlRect(false, 16);
        EditorGUI.ProgressBar(rect, Mathf.Clamp01(value), $"{label}  {value:0.00}");
    }
}
#endif
