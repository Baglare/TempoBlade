using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Muhurdar arayuzu (OnGUI; yalniz gosterilecek bir sey varken cizer):
///  - Kapi yazisi: oda bittigindeki Tempo kademesi kadar (T0 tur, T1 Muhurdar, T2 armagan, T3 nadirlik ve elit).
///  - Kapiya yaklasinca (2,6 m) tam kart: ad, Muhurdar, nadirlik, acik damarlar ve odulun ne zaman kazanildigi (K26);
///    secim her zaman okunarak yapilir.
///  - Armagan alininca ustte kart (4 sn). Oyun durunca sagda sahip olunan armaganlar ve olgunluk.
/// </summary>
public class SealBoonView : MonoBehaviour
{
    private static SealBoonView instance;
    public const float NearDistance = 2.6f;

    /// <summary>Test: son cizilen kapi yazilari (uzak ve yakin).</summary>
    public static readonly Dictionary<RewardDoor, string> LastFar = new Dictionary<RewardDoor, string>();
    public static readonly Dictionary<RewardDoor, string> LastNear = new Dictionary<RewardDoor, string>();

    private GUIStyle small, title, body;

    public static void Ensure()
    {
        if (instance != null) return;
        var go = new GameObject("SealBoonView");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<SealBoonView>();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        instance = null;
        LastFar.Clear();
        LastNear.Clear();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot() => Ensure();

    /// <summary>Uzak kapi yazisi: gorus kademesine gore (metinler test icin de kullanilir).</summary>
    public static string FarText(SealBoonRun.DoorInfo d)
    {
        int v = d.vision;
        switch (d.offer)
        {
            case SealBoonRun.Offer.Seal:
            {
                BoonDef b = SealBoonCatalog.Get(d.boon);
                if (b == null) return "Mühür";
                string keeper = b.IsTwin ? SealBoonCatalog.KeeperNames[(int)b.keeper] + " + " + SealBoonCatalog.KeeperNames[(int)b.partner]
                                         : SealBoonCatalog.KeeperNames[(int)b.keeper];
                if (v <= 0) return "Mühür";
                if (v == 1) return "Mühür · " + keeper;
                if (v == 2) return b.name + " · " + keeper;
                return b.name + " · " + SealBoonCatalog.RarityLabel(b, d.rarity) + (d.nextElite ? " · elit olası" : "");
            }
            case SealBoonRun.Offer.Deepen:
            {
                BoonDef b = SealBoonCatalog.Get(d.boon);
                if (v < 2 || b == null) return "Derinleştirme";
                return "Derinleştirme: " + b.name + (v >= 3 ? " → " + SealBoonCatalog.RarityNames[(int)d.rarity] : "");
            }
            case SealBoonRun.Offer.Gold: return v >= 1 && d.reward != null ? "Altın · " + d.reward.GetDescription() : "Altın";
            case SealBoonRun.Offer.Breath: return v >= 1 && d.reward != null ? "Nefes · " + d.reward.GetDescription() : "Nefes";
            case SealBoonRun.Offer.PreTempo: return "Ön-Tempo";
        }
        return "";
    }

    /// <summary>Yakin kart: her zaman tam bilgi; son satir odulun ne zaman kazanildigi (K26, kullanici karari 2026-12-08).</summary>
    public static string NearText(SealBoonRun.DoorInfo d)
    {
        string card = NearCard(d);
        return card.Length == 0 ? card : card + "\n" + SealOfferRules.EarnLine(d.offer == SealBoonRun.Offer.PreTempo);
    }

    private static string NearCard(SealBoonRun.DoorInfo d)
    {
        switch (d.offer)
        {
            case SealBoonRun.Offer.Seal:
            {
                BoonDef b = SealBoonCatalog.Get(d.boon);
                if (b == null) return "";
                string keeper = b.IsTwin ? SealBoonCatalog.TwinLabel + ": " + SealBoonCatalog.KeeperNames[(int)b.keeper] + " + " + SealBoonCatalog.KeeperNames[(int)b.partner]
                                         : SealBoonCatalog.KeeperNames[(int)b.keeper];
                // Sahip olunan armagan Muhur kapisina cikmaz, yeniden verilince de yukselmez (K07): "sahipsin: guclenir" notu kalkti.
                return b.name + "\n" + keeper + (b.IsTwin ? "" : " · " + SealBoonCatalog.RarityNames[(int)d.rarity])
                       + "\n" + SealBoonCatalog.Describe(b, d.rarity);
            }
            case SealBoonRun.Offer.Deepen:
            {
                BoonDef b = SealBoonCatalog.Get(d.boon);
                if (b == null) return "Derinleştirme";
                string vein = (int)d.rarity - 1 < b.veins.Length ? b.veins[(int)d.rarity - 1] : "";
                return "Derinleştirme: " + b.name + "\n" + SealBoonCatalog.RarityNames[(int)d.rarity - 1] + " → " + SealBoonCatalog.RarityNames[(int)d.rarity]
                       + "\nYeni damar: " + vein;
            }
            case SealBoonRun.Offer.PreTempo:
                return "Ön-Tempo\n" + (d.reward != null ? d.reward.GetDescription() : "");
            default:
                return d.reward != null ? d.reward.rewardName + "\n" + d.reward.GetDescription() : "";
        }
    }

    private void EnsureStyles()
    {
        if (small != null) return;
        int h = Mathf.Max(12, Mathf.RoundToInt(Screen.height / 52f));
        small = new GUIStyle(GUI.skin.label) { fontSize = h, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false };
        title = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(h * 1.35f), fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperCenter, wordWrap = true };
        body = new GUIStyle(GUI.skin.label) { fontSize = h, alignment = TextAnchor.UpperLeft, wordWrap = true };
    }

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint) return;
        bool paused = Time.timeScale < 0.01f;
        bool card = Time.unscaledTime - SealBoonRun.LastGrantedAt < 4f;
        if (SealBoonRun.Doors.Count == 0 && !card && !(paused && SealBoonRun.Owned.Count > 0)) return;
        EnsureStyles();
        if (!paused) DrawDoors();
        if (card) DrawGrantCard();
        if (paused && SealBoonRun.Owned.Count > 0) DrawOwned();
    }

    private void DrawDoors()
    {
        LastFar.Clear();
        LastNear.Clear();
        PlayerCombat pc = Object.FindAnyObjectByType<PlayerCombat>();
        Vector2 p = pc != null ? (Vector2)pc.transform.position : new Vector2(9999f, 9999f);
        foreach (KeyValuePair<RewardDoor, SealBoonRun.DoorInfo> pair in SealBoonRun.Doors)
        {
            RewardDoor door = pair.Key;
            if (door == null || door.State != RewardDoor.DoorState.Unlocked) continue;
            Vector3 s = IsoView.GameplayToScreen(door.transform.position, 2.6f);
            if (s.z < 0f) continue;
            Color tint = Tint(pair.Value);
            string far = FarText(pair.Value);
            LastFar[door] = far;
            Shadowed(new Rect(s.x - 220f, Screen.height - s.y - 26f, 440f, 26f), far, small, tint);
            if (Vector2.Distance(p, door.transform.position) > NearDistance) continue;
            string near = NearText(pair.Value);
            LastNear[door] = near;
            Box(new Rect(s.x - 230f, Screen.height - s.y + 4f, 460f, CardHeight(near, 460f, 150f)), near, tint);
        }
    }

    private static Color Tint(SealBoonRun.DoorInfo d)
    {
        if (d.offer == SealBoonRun.Offer.Seal && d.vision >= 1)
        {
            BoonDef b = SealBoonCatalog.Get(d.boon);
            if (b != null) return SealBoonCatalog.KeeperColors[(int)b.keeper];
        }
        return d.reward != null ? Color.Lerp(d.reward.tintColor, Color.white, 0.3f) : Color.white;
    }

    private void DrawGrantCard()
    {
        string text;
        Color tint = Color.white;
        BoonDef b = SealBoonCatalog.Get(SealBoonRun.LastGranted);
        if (SealBoonRun.LastNotice == "Ön-Tempo") text = "Ön-Tempo\nOdaya T2'de girdin; Önsezi bir süre daha erken.";
        else if (b != null)
        {
            tint = SealBoonCatalog.KeeperColors[(int)b.keeper];
            string head = (SealBoonRun.LastNotice ?? (b.IsTwin ? SealBoonCatalog.TwinLabel : SealBoonCatalog.KeeperNames[(int)b.keeper] + " armağanı"))
                          + (b.IsTwin ? "" : " · " + SealBoonCatalog.RarityNames[(int)SealBoonRun.LastGrantedRarity]); // ikiz: sinif zaten yazili (K27)
            text = b.name + "\n" + head + "\n" + SealBoonCatalog.Describe(b, SealBoonRun.LastGrantedRarity);
        }
        else return;
        Box(new Rect(Screen.width * 0.5f - 260f, Screen.height * 0.08f, 520f, 170f), text, tint);
    }

    private void DrawOwned()
    {
        var sb = new System.Text.StringBuilder("Mühürdar armağanları\n");
        foreach (KeyValuePair<BoonId, BoonRarity> pair in SealBoonRun.Owned)
        {
            BoonDef b = SealBoonCatalog.Get(pair.Key);
            if (b == null) continue;
            sb.Append("• ").Append(b.name).Append(" · ").Append(SealBoonCatalog.RarityLabel(b, pair.Value)).Append(" (")
              .Append(SealBoonCatalog.KeeperNames[(int)b.keeper]).Append(")\n");
        }
        sb.Append("\nOlgunluk: ");
        for (int k = 0; k < 4; k++)
            sb.Append(SealBoonCatalog.KeeperNames[k]).Append(' ').Append(SealBoonRun.Maturity((Sealkeeper)k)).Append(k < 3 ? " · " : "");
        float h = 60f + 24f * SealBoonRun.Owned.Count + 40f;
        Box(new Rect(Screen.width - 470f, Screen.height * 0.18f, 450f, h), sb.ToString(), new Color(0.9f, 0.85f, 1f));
    }

    /// <summary>Kartin govdesi sigacak yukseklik (en az min): uzun kartta son satir (kazanim, K26) kirpilmasin. Olculer Box ile ayni.</summary>
    private float CardHeight(string text, float width, float min)
    {
        int nl = text.IndexOf('\n');
        if (nl < 0) return min;
        return Mathf.Max(min, 44f + body.CalcHeight(new GUIContent(text.Substring(nl + 1)), width - 28f) + 6f);
    }

    private void Box(Rect r, string text, Color tint)
    {
        Color keep = GUI.color;
        GUI.color = new Color(0.05f, 0.04f, 0.09f, 0.82f);
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = new Color(tint.r, tint.g, tint.b, 0.9f);
        GUI.DrawTexture(new Rect(r.x, r.y, r.width, 3f), Texture2D.whiteTexture);
        GUI.color = keep;
        int nl = text.IndexOf('\n');
        string head = nl >= 0 ? text.Substring(0, nl) : text;
        string rest = nl >= 0 ? text.Substring(nl + 1) : "";
        title.normal.textColor = tint;
        GUI.Label(new Rect(r.x + 12f, r.y + 8f, r.width - 24f, 30f), head, title);
        body.normal.textColor = new Color(0.92f, 0.92f, 0.95f);
        GUI.Label(new Rect(r.x + 14f, r.y + 40f, r.width - 28f, r.height - 44f), rest, body);
    }

    private static void Shadowed(Rect r, string text, GUIStyle st, Color c)
    {
        st.normal.textColor = new Color(0f, 0f, 0f, 0.75f);
        GUI.Label(new Rect(r.x + 1.5f, r.y + 1.5f, r.width, r.height), text, st);
        st.normal.textColor = c;
        GUI.Label(r, text, st);
    }
}
