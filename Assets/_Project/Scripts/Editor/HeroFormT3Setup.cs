// EMEKLI (F5b): eski eksen skill tree kurulum menusu. Yeni skill tree (Progression/SkillTree) bu varliklari kullanmaz;
// menu devre disi. Eski agac varliklarini yeniden uretmek gerekirse TEMPOBLADE_ESKI_SKILLTREE tanimlanir (eski
// AxisProgressionManager API'si kaldirildigi icin derlenmeyebilir; yalniz arsiv amacli korunur).
#if TEMPOBLADE_ESKI_SKILLTREE
#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Forma bagli T3 skill dugumlerini kurar (Docs/design/form-sistemi.md, bolum 5):
/// - "hero_form" FormOverlaySO (pozitif = Insan, negatif = Iblis) ve 8 bolge kapisi,
/// - 4 eksenin her birine 3 Insan + 3 Iblis T3 dugumu (eksenin T2 odak dugumunden zincirlenir),
/// - dugumleri eksen listelerine, overlay'i MainDatabase'e ekler (mevcut girdileri korur).
/// Tekrar calistirilabilir: var olan asset'leri gunceller, kopya uretmez. Undo destekli; sahne kaydetmez.
/// </summary>
public static class HeroFormT3Setup
{
    private const string BasePath = "Assets/_Project/Data/SkillTree_Form";
    private const string OverlayPath = BasePath + "/HeroFormOverlay.asset";
    private const string DatabasePath = "Assets/_Project/MainDatabase.asset";

    private struct NodeDef
    {
        public string slug, name, description, key;
        public float value;
        public NodeDef(string slug, string name, string description, string key, float value)
        {
            this.slug = slug; this.name = name; this.description = description; this.key = key; this.value = value;
        }
    }

    private struct AxisDef
    {
        public string axis, axisPath, commitmentId;
        public NodeDef[] human, demon;
    }

    private static AxisDef[] Axes => new[]
    {
        new AxisDef
        {
            axis = "parry", axisPath = "Assets/_Project/Data/SkillTree_Parry/ParryAxis.asset", commitmentId = "parry_t2_commitment",
            human = new[]
            {
                new NodeDef("steel_guard", "Çelik Gard", "İnsan · Riposte hasarı %50 artar.", HeroFormEffectKeys.RiposteDamage, 0.5f),
                new NodeDef("patience", "Sabır", "İnsan · Parry penceresi %20 genişler.", HeroFormEffectKeys.ParryWindow, 0.2f),
                new NodeDef("flawless_answer", "Kusursuz Cevap", "İnsan · Riposte sersemletmesi %60 uzar.", HeroFormEffectKeys.RiposteStun, 0.6f),
            },
            demon = new[]
            {
                new NodeDef("blood_price", "Kan Bedeli", "İblis · Kanlı Kabul'de alınan hasar %30 azalır.", HeroFormEffectKeys.BloodTaken, -0.3f),
                new NodeDef("blood_greed", "Kanlı Hırs", "İblis · Kanlı Kabul'ün karşı saldırı bonusu %50 artar.", HeroFormEffectKeys.BloodCounter, 0.5f),
                new NodeDef("long_accept", "Uzun Kabul", "İblis · Kanlı Kabul penceresi %40 uzar.", HeroFormEffectKeys.BloodWindow, 0.4f),
            }
        },
        new AxisDef
        {
            axis = "dash", axisPath = "Assets/_Project/Data/SkillTree_Dash/DashAxis.asset", commitmentId = "dash_t2_commitment",
            human = new[]
            {
                new NodeDef("still_moment", "Durgun An", "İnsan · Son anda kaçışta zaman yavaşlaması %50 uzar.", HeroFormEffectKeys.NearMissSlow, 0.5f),
                new NodeDef("ghost_step", "Hayalet Adım", "İnsan · Adım'ın dokunulmazlığı %40 uzar.", HeroFormEffectKeys.DashInvulnerability, 0.4f),
                new NodeDef("cold_answer", "Soğuk Karşılık", "İnsan · Son anda kaçış sonrası karşı saldırı bonusu %60 artar.", HeroFormEffectKeys.NearMissCounter, 0.6f),
            },
            demon = new[]
            {
                new NodeDef("shadow_blade", "Gölge Kılıcı", "İblis · Gölge Atılması temas hasarı %80 artar.", HeroFormEffectKeys.DashContactDamage, 0.8f),
                new NodeDef("hungry_stride", "Aç Adım", "İblis · Dash bekleme süresi %20 kısalır.", HeroFormEffectKeys.DashCooldown, -0.2f),
                new NodeDef("wide_shadow", "Geniş Gölge", "İblis · Gölge Atılması temas alanı %40 büyür.", HeroFormEffectKeys.DashContactRadius, 0.4f),
            }
        },
        new AxisDef
        {
            axis = "overdrive", axisPath = "Assets/_Project/Data/SkillTree_Overdrive/OverdriveAxis.asset", commitmentId = "overdrive_t2_commitment",
            human = new[]
            {
                new NodeDef("steady_flame", "Sabit Alev", "İnsan · Tempo %25 daha yavaş düşer.", HeroFormEffectKeys.TempoDecay, -0.25f),
                new NodeDef("iron_will", "Demir İrade", "İnsan · Hasar alınca tempo cezası %30 azalır.", HeroFormEffectKeys.TempoPenalty, -0.3f),
                new NodeDef("peak", "Zirve Disiplini", "İnsan · T3 hasar çarpanı %15 artar.", HeroFormEffectKeys.T3Damage, 0.15f),
            },
            demon = new[]
            {
                new NodeDef("frenzy", "Kudurma", "İblis · T3 hasar çarpanı %20 artar.", HeroFormEffectKeys.T3Damage, 0.2f),
                new NodeDef("blood_thirst", "Kan Susuzluğu", "İblis · Can çalma %50 artar.", HeroFormEffectKeys.LifeSteal, 0.5f),
                new NodeDef("red_bloom", "Kızıl Açılım", "İblis · İnfazın kan patlaması alanı %40 büyür.", HeroFormEffectKeys.FinisherRadius, 0.4f),
            }
        },
        new AxisDef
        {
            axis = "cadence", axisPath = "Assets/_Project/Data/SkillTree_Cadence/CadenceAxis.asset", commitmentId = "cadence_t2_commitment",
            human = new[]
            {
                new NodeDef("true_beat", "Gerçek Vuruş", "İnsan · Ritim vuruşu hasarı %60 artar.", HeroFormEffectKeys.RhythmDamage, 0.6f),
                new NodeDef("wide_measure", "Geniş Ölçü", "İnsan · Ritim vuruşu penceresi %30 genişler.", HeroFormEffectKeys.RhythmWindow, 0.3f),
                new NodeDef("calm_breath", "Sakin Nefes", "İnsan · Tempo can yenilenmesi %50 artar.", HeroFormEffectKeys.HealthRegen, 0.5f),
            },
            demon = new[]
            {
                new NodeDef("rising_storm", "Yükselen Fırtına", "İblis · Her kombo turunun hız bonusu %50 artar.", HeroFormEffectKeys.LoopSpeed, 0.5f),
                new NodeDef("no_ceiling", "Tavansız", "İblis · Kombo hız bonusunun üst sınırı %50 artar.", HeroFormEffectKeys.LoopMax, 0.5f),
                new NodeDef("bone_crusher", "Kemik Kıran", "İblis · Çarpışmanın verdiği can hasarı %60 artar.", HeroFormEffectKeys.ClashDamage, 0.6f),
            }
        },
    };

    [MenuItem("TempoBlade/Skill Tree/Form T3 Asset'lerini Olustur")]
    public static void CreateFormT3Assets()
    {
        if (!EditorUtility.DisplayDialog("Form T3 düğümleri",
                "SkillTree_Form altında form kapısı ve 24 T3 düğümü oluşturulacak/güncellenecek; " +
                "eksen listelerine ve MainDatabase'e eklenecek. Devam edilsin mi?", "Oluştur", "Vazgeç"))
            return;

        Undo.SetCurrentGroupName("Form T3 asset'leri");
        int undoGroup = Undo.GetCurrentGroup();

        AxisDatabaseSO database = AssetDatabase.LoadAssetAtPath<AxisDatabaseSO>(DatabasePath);
        if (database == null)
        {
            Debug.LogError("[HeroFormT3Setup] MainDatabase.asset bulunamadi; islem yapilmadi.");
            return;
        }

        EnsureFolder(BasePath);
        var gates = new List<RegionGate>();

        foreach (AxisDef def in Axes)
        {
            ProgressionAxisSO axis = AssetDatabase.LoadAssetAtPath<ProgressionAxisSO>(def.axisPath);
            if (axis == null)
            {
                Debug.LogWarning($"[HeroFormT3Setup] Eksen bulunamadi: {def.axisPath}; atlandi.");
                continue;
            }

            SkillNodeSO commitment = FindNode(axis, def.commitmentId);
            if (commitment == null)
                Debug.LogWarning($"[HeroFormT3Setup] {def.commitmentId} bulunamadi; {def.axis} T3 zinciri odaksiz kurulacak.");

            string folder = $"{BasePath}/{Capitalize(def.axis)}";
            EnsureFolder(folder);

            string humanTag = $"form_human_{def.axis}";
            string demonTag = $"form_demon_{def.axis}";
            var created = new List<SkillNodeSO>();
            created.AddRange(BuildChain(folder, def.axis, "t3h", humanTag, def.human, commitment));
            created.AddRange(BuildChain(folder, def.axis, "t3d", demonTag, def.demon, commitment));

            Undo.RecordObject(axis, "Form T3 dugumlerini eksene ekle");
            var nodes = new List<SkillNodeSO>(axis.nodes ?? new SkillNodeSO[0]);
            foreach (SkillNodeSO node in created)
                if (!nodes.Contains(node))
                    nodes.Add(node);
            axis.nodes = nodes.ToArray();
            EditorUtility.SetDirty(axis);

            gates.Add(new RegionGate { regionTag = humanTag, direction = FormDirection.Positive, minimumAffinity = 1 });
            gates.Add(new RegionGate { regionTag = demonTag, direction = FormDirection.Negative, minimumAffinity = 1 });
        }

        FormOverlaySO overlay = AssetDatabase.LoadAssetAtPath<FormOverlaySO>(OverlayPath);
        if (overlay == null)
        {
            overlay = ScriptableObject.CreateInstance<FormOverlaySO>();
            AssetDatabase.CreateAsset(overlay, OverlayPath);
            Undo.RegisterCreatedObjectUndo(overlay, "Form overlay olustur");
        }
        else
        {
            Undo.RecordObject(overlay, "Form overlay guncelle");
        }
        overlay.formId = AxisProgressionManager.HeroFormOverlayId;
        overlay.positiveName = "İnsan";
        overlay.negativeName = "İblis";
        overlay.maxAffinity = 1;
        overlay.regionGates = gates.ToArray();
        EditorUtility.SetDirty(overlay);

        Undo.RecordObject(database, "Form overlay'i veritabanina ekle");
        var overlays = new List<FormOverlaySO>(database.formOverlays ?? new FormOverlaySO[0]);
        if (!overlays.Contains(overlay))
            overlays.Add(overlay);
        database.formOverlays = overlays.ToArray();
        EditorUtility.SetDirty(database);

        Undo.CollapseUndoOperations(undoGroup);
        AssetDatabase.SaveAssets();
        Debug.Log("<color=green>[HeroFormT3Setup] Form T3 dugumleri hazir: 4 eksen x (3 Insan + 3 Iblis).</color>");
    }

    private static IEnumerable<SkillNodeSO> BuildChain(string folder, string axis, string prefix, string regionTag, NodeDef[] defs, SkillNodeSO root)
    {
        SkillNodeSO previous = root;
        int index = 0;
        foreach (NodeDef def in defs)
        {
            string id = $"{axis}_{prefix}_{def.slug}";
            string path = $"{folder}/{id}.asset";
            SkillNodeSO node = AssetDatabase.LoadAssetAtPath<SkillNodeSO>(path);
            if (node == null)
            {
                node = ScriptableObject.CreateInstance<SkillNodeSO>();
                AssetDatabase.CreateAsset(node, path);
                Undo.RegisterCreatedObjectUndo(node, "Form T3 dugumu olustur");
            }
            else
            {
                Undo.RecordObject(node, "Form T3 dugumu guncelle");
            }

            node.nodeId = id;
            node.displayName = def.name;
            node.description = def.description;
            node.tier = 3;
            // Tier 3 varsayilan rutbesi (12) mevcut en yuksek rutbeyi (11) asiyor; zincir 9/10/11 ister.
            node.requiredTreeRank = 9 + index++;
            node.isCommitmentNode = false;
            node.regionTag = regionTag;
            node.prerequisites = previous != null ? new[] { previous } : new SkillNodeSO[0];
            node.visibility = NodeVisibility.AlwaysVisible;
            node.startsUnlocked = false;
            node.effects = new[]
            {
                new NodeEffect { type = EffectType.StatModifier, key = def.key, modifierOp = ModifierOp.Percent, numericValue = def.value }
            };
            EditorUtility.SetDirty(node);
            previous = node;
            yield return node;
        }
    }

    private static SkillNodeSO FindNode(ProgressionAxisSO axis, string nodeId)
    {
        if (axis.nodes == null) return null;
        foreach (SkillNodeSO node in axis.nodes)
            if (node != null && node.nodeId == nodeId)
                return node;
        return null;
    }

    private static string Capitalize(string s) => char.ToUpperInvariant(s[0]) + s.Substring(1);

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
#endif
