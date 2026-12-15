using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Muhurdar kapilarinin ve armagan kazaniminin savas ici yazilari (UI-04, R07–R08; calisma aninda kurulan uGUI, tiklama almaz):
///  - Kapi yazisi: oda bittigindeki Tempo kademesi kadar (T0 tur, T1 Muhurdar, T2 armagan, T3 nadirlik ve elit).
///  - Kapiya yaklasinca (2,6 m) tam kart: armagan sanati, ad, Muhurdar, nadirlik, etki ve odulun ne zaman kazanildigi (K26).
///  - Armagan verilince ustte tek kart (4 sn; LastGrantedAt'ten okunur, yeniden odul uretmez).
/// Kapinin kemeri ve akisi 3B sahnededir (AstralSeal). Sahip olunanlar ve Olgunluk NEFES AL ekranindadir (TempoPausePanel).
/// </summary>
public class SealBoonView : MonoBehaviour
{
    private static SealBoonView instance;
    public const float NearDistance = 2.6f;

    /// <summary>Test: son cizilen kapi yazilari (uzak ve yakin).</summary>
    public static readonly Dictionary<RewardDoor, string> LastFar = new Dictionary<RewardDoor, string>();
    public static readonly Dictionary<RewardDoor, string> LastNear = new Dictionary<RewardDoor, string>();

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

    // ------------------------------------------------------------ gorunum

    private const float GrantSeconds = 4f;

    private sealed class Label
    {
        public RectTransform rt;
        public Image crest;
        public TextMeshProUGUI head, sub;
        public string shown;
    }

    private Canvas canvas;
    private readonly Dictionary<RewardDoor, Label> labels = new Dictionary<RewardDoor, Label>();
    private readonly List<RewardDoor> gone = new List<RewardDoor>();
    private RectTransform nearCard, grantCard;
    private Image grantLine;
    private RewardDoor nearDoor;
    private string nearShown;
    private float grantShown = -100f;
    private PlayerCombat player;

    /// <summary>Kabul denetimi: su an ekranda duran kartlar.</summary>
    private static bool Showing => instance != null && instance.canvas != null && instance.canvas.enabled;
    public static bool GrantVisible => Showing && instance.grantCard != null && instance.grantCard.gameObject.activeInHierarchy;
    public static bool NearVisible => Showing && instance.nearCard != null && instance.nearCard.gameObject.activeInHierarchy;

    private void LateUpdate()
    {
        bool grant = Time.unscaledTime - SealBoonRun.LastGrantedAt < GrantSeconds;
        bool hidden = GamePause.IsPaused || (SealBoonRun.Doors.Count == 0 && !grant);
        if (canvas == null)
        {
            if (hidden) return;
            canvas = TempoCanvasFactory.Create("SealBoonCanvas", UILayers.HudBoss + 1, transform);
            var group = canvas.gameObject.AddComponent<CanvasGroup>(); // savasta tiklama yutmaz
            group.blocksRaycasts = group.interactable = false;
        }
        if (canvas.enabled == hidden) canvas.enabled = !hidden;
        if (hidden) return;
        DrawDoors();
        DrawGrant(grant);
    }

    private void DrawDoors()
    {
        LastFar.Clear();
        LastNear.Clear();
        if (player == null) player = FindAnyObjectByType<PlayerCombat>();
        Vector2 p = player != null ? (Vector2)player.transform.position : new Vector2(9999f, 9999f);

        gone.Clear();
        foreach (KeyValuePair<RewardDoor, Label> pair in labels)
            if (pair.Key == null || !SealBoonRun.Doors.ContainsKey(pair.Key)) gone.Add(pair.Key);
        foreach (RewardDoor d in gone)
        {
            if (labels[d].rt != null) Destroy(labels[d].rt.gameObject);
            labels.Remove(d);
        }

        RewardDoor near = null;
        float best = NearDistance;
        foreach (KeyValuePair<RewardDoor, SealBoonRun.DoorInfo> pair in SealBoonRun.Doors)
        {
            RewardDoor door = pair.Key;
            if (door == null || door.State != RewardDoor.DoorState.Unlocked) continue;
            float d = Vector2.Distance(p, door.transform.position);
            if (d > best) continue;
            best = d;
            near = door;
        }

        foreach (KeyValuePair<RewardDoor, SealBoonRun.DoorInfo> pair in SealBoonRun.Doors)
        {
            RewardDoor door = pair.Key;
            if (door == null) continue;
            Vector3 s = IsoView.GameplayToScreen(door.transform.position, 2.6f);
            bool on = door.State == RewardDoor.DoorState.Unlocked && s.z >= 0f;
            labels.TryGetValue(door, out Label label);
            if (!on)
            {
                if (label != null) label.rt.gameObject.SetActive(false);
                continue;
            }
            string far = FarText(pair.Value);
            LastFar[door] = far;
            if (label == null) labels[door] = label = NewLabel();
            Fill(label, far, pair.Value, !AstralSeal.Has(door));
            label.rt.gameObject.SetActive(door != near);
            Put(label.rt, s, new Vector2(0f, 14f), new Vector2(0.5f, 0f));
            if (door != near) continue;
            string text = NearText(pair.Value);
            LastNear[door] = text;
            if (nearDoor != near || nearShown != text)
            {
                nearDoor = near;
                nearShown = text;
                if (nearCard != null) Destroy(nearCard.gameObject);
                nearCard = BuildDoorCard(pair.Value, text);
            }
            nearCard.gameObject.SetActive(true);
            Put(nearCard, s, Vector2.zero, new Vector2(0.5f, 1f));
        }
        if (near == null && nearCard != null) nearCard.gameObject.SetActive(false);
    }

    private Label NewLabel()
    {
        var l = new Label { rt = TempoCanvasFactory.Rect("Door", canvas.transform) };
        l.rt.sizeDelta = new Vector2(460f, 72f);
        l.crest = KosuKit.Pic(l.rt, null, 198f, -70f, 64f, 64f);
        l.head = KosuKit.Name(l.rt, "", 0f, 0f, 460f, 30f, TempoUITheme.Ivory, TextAlignmentOptions.Center);
        l.sub = KosuKit.Text(l.rt, "", 0f, 42f, 460f, 28f, 20f, Color.white, TextAlignmentOptions.Top);
        foreach (TextMeshProUGUI t in new[] { l.head, l.sub })
        {
            var sh = t.gameObject.AddComponent<Shadow>(); // acik zeminde okunur kalsin
            sh.effectColor = new Color(0f, 0f, 0f, 0.85f);
            sh.effectDistance = new Vector2(1.5f, -1.5f);
        }
        return l;
    }

    private static void Fill(Label l, string far, SealBoonRun.DoorInfo info, bool crest)
    {
        string key = far + info.vision;
        if (l.shown == key) return;
        l.shown = key;
        int cut = far.IndexOf(" · ", System.StringComparison.Ordinal);
        l.head.text = cut < 0 ? far : far.Substring(0, cut);
        l.sub.text = cut < 0 ? "" : far.Substring(cut + 3);
        l.sub.color = Tint(info);
        BoonDef b = crest && info.vision >= 1 && info.offer == SealBoonRun.Offer.Seal ? SealBoonCatalog.Get(info.boon) : null;
        l.crest.sprite = b != null ? KosuKit.Crest((int)b.keeper) : null;
        l.crest.enabled = l.crest.sprite != null;
    }

    /// <summary>Ekran noktasina yerlestirir ve tuvalin icinde tutar (kenardaki kapinin karti kesilmez).</summary>
    private void Put(RectTransform rt, Vector3 screen, Vector2 offset, Vector2 pivot)
    {
        float k = Mathf.Max(0.01f, canvas.scaleFactor);
        Vector2 size = rt.sizeDelta, full = ((RectTransform)canvas.transform).rect.size, at = new Vector2(screen.x / k, screen.y / k) + offset;
        rt.anchorMin = rt.anchorMax = Vector2.zero;
        rt.pivot = pivot;
        at.x = Mathf.Clamp(at.x, size.x * pivot.x + 24f, Mathf.Max(size.x * pivot.x + 24f, full.x - size.x * (1f - pivot.x) - 24f));
        at.y = Mathf.Clamp(at.y, size.y * pivot.y + 24f, Mathf.Max(size.y * pivot.y + 24f, full.y - size.y * (1f - pivot.y) - 24f));
        // Yoldas cagri karti (sol orta) ayni anda durabilir: kapi yazisi altinda kalmaz, sagina gecer.
        if (CompanionField.CardVisible)
        {
            float bottom = at.y - size.y * pivot.y, mid = full.y * 0.5f + 60f, edge = 604f + size.x * pivot.x;
            if (bottom < mid + 64f && bottom + size.y > mid - 64f && at.x < edge) at.x = edge;
        }
        rt.anchoredPosition = at;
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

    private RectTransform BuildDoorCard(SealBoonRun.DoorInfo info, string text)
    {
        string[] lines = text.Split(new[] { '\n' }, 2);
        string rest = lines.Length > 1 ? lines[1] : "";
        int last = rest.LastIndexOf('\n');
        string earn = last >= 0 ? rest.Substring(last + 1) : rest;
        string body = last >= 0 ? rest.Substring(0, last) : "";
        bool seal = info.offer == SealBoonRun.Offer.Seal || info.offer == SealBoonRun.Offer.Deepen;
        string sub = "";
        int nl = body.IndexOf('\n');
        if (seal && nl >= 0) { sub = body.Substring(0, nl); body = body.Substring(nl + 1); }
        Sprite art = seal ? KosuKit.BoonArt(info.boon) : info.reward != null ? info.reward.icon : null;
        BoonDef b = seal ? SealBoonCatalog.Get(info.boon) : null;
        Color tint = b != null ? SealBoonCatalog.KeeperColors[(int)b.keeper] : Tint(info);
        RectTransform card = BuildCard("NearCard", 560f, null, lines[0], sub, body, art, tint, out float y);
        KosuKit.Text(card, earn, 34f, y, 492f, 28f, 19f, TempoUITheme.Gold, TextAlignmentOptions.Left);
        card.sizeDelta = new Vector2(560f, y + 54f);
        return card;
    }

    private void DrawGrant(bool on)
    {
        if (!on)
        {
            if (grantCard != null) grantCard.gameObject.SetActive(false);
            return;
        }
        if (!Mathf.Approximately(grantShown, SealBoonRun.LastGrantedAt) || grantCard == null)
        {
            grantShown = SealBoonRun.LastGrantedAt;
            if (grantCard != null) Destroy(grantCard.gameObject);
            grantCard = BuildGrantCard();
        }
        if (grantCard == null) return;
        grantCard.gameObject.SetActive(true);
        float left = 1f - Mathf.Clamp01((Time.unscaledTime - SealBoonRun.LastGrantedAt) / GrantSeconds);
        grantLine.rectTransform.anchorMax = new Vector2(left, 1f);
    }

    private RectTransform BuildGrantCard()
    {
        RectTransform card;
        Color tint;
        float y;
        BoonDef b = SealBoonCatalog.Get(SealBoonRun.LastGranted);
        if (SealBoonRun.LastNotice == "Ön-Tempo")
        {
            tint = TempoUITheme.VioletSoft;
            card = BuildCard("GrantCard", 700f, "Ön-Tempo", "Ön-Tempo", "", "Odaya T2'de girdin; Önsezi bir süre daha erken.", SealSigils.PreTempo(), tint, out y);
        }
        else if (b != null)
        {
            tint = SealBoonCatalog.KeeperColors[(int)b.keeper];
            string who = b.IsTwin ? SealBoonCatalog.KeeperNames[(int)b.keeper] + " + " + SealBoonCatalog.KeeperNames[(int)b.partner]
                                  : SealBoonCatalog.KeeperNames[(int)b.keeper];
            card = BuildCard("GrantCard", 700f, SealBoonRun.LastNotice ?? "Armağan kazanıldı", b.name,
                who + " · " + SealBoonCatalog.RarityLabel(b, SealBoonRun.LastGrantedRarity),
                SealBoonCatalog.Describe(b, SealBoonRun.LastGrantedRarity), KosuKit.BoonArt(b.id), tint, out y);
        }
        else return null;
        Image track = TempoCanvasFactory.Image(card, "Track", null, new Color(1f, 1f, 1f, 0.1f));
        TempoCanvasFactory.Place(track.rectTransform, 50f, y + 2f, 600f, 5f);
        grantLine = TempoCanvasFactory.Image(track.transform, "Left", null, tint);
        TempoCanvasFactory.Stretch(grantLine.rectTransform);
        card.sizeDelta = new Vector2(700f, y + 32f);
        card.anchorMin = card.anchorMax = card.pivot = new Vector2(0.5f, 1f);
        card.anchoredPosition = new Vector2(0f, -58f);
        return card;
    }

    /// <summary>Sanat solda, yazi sagda; metin uzadikca kart uzar. Altta kalan ilk bos satirin y'si doner.</summary>
    private RectTransform BuildCard(string name, float w, string eyebrow, string head, string sub, string body, Sprite art, Color tint, out float y)
    {
        RectTransform card = KosuKit.Plate(canvas.transform, name, 0f, 0f, w, 240f, tint);
        float x = art != null ? 178f : 34f, tw = w - x - 30f;
        y = 26f;
        if (eyebrow != null)
        {
            KosuKit.Section(card, eyebrow, 30f, y, w - 60f, 20f);
            y += 34f;
        }
        if (art != null) KosuKit.Pic(card, art, 26f, y - 4f, 140f, 140f);
        float artEnd = y + 140f;
        KosuKit.Name(card, head, x, y, tw, 32f, TempoUITheme.Ivory);
        y += 44f;
        if (sub.Length > 0)
        {
            KosuKit.Text(card, sub, x, y, tw, 28f, 20f, tint);
            y += 34f;
        }
        TextMeshProUGUI t = KosuKit.Text(card, body, x, y, tw, 30f, 20f, TempoUITheme.Ivory);
        float h = t.GetPreferredValues(body, tw, 0f).y;
        t.rectTransform.sizeDelta = new Vector2(tw, h + 4f);
        y = Mathf.Max(y + h + 14f, art != null ? artEnd : 0f);
        return card;
    }
}
