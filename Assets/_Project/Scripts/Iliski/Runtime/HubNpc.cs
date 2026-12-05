using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Hub NPC'si (3C). Hub yuklenince IliskiService kurar: Ebe kursunun yaninda, Silahtar demircinin, Ozan dukkanin, Ayaz
/// Muhur Sunagi'nin, Elyra ile Lilith baslatma kapisinin yaninda durur (yeni gorunumde istasyonlar tasinir; NPC'ler istasyonu
/// izler). Etkilesim olagan HubInteractable yoludur (TalkNpc). Govde YER TUTUCU: ilkel 3D parcalar (MPFB modeli gelene dek).
/// Gorunur durum: bekleyen altin (altin elmas) / gumus (gumus elmas) isareti, Ebe'nin saci (gun 1-10 koyu, 11-30 kir, 31+
/// beyaz; ad yazilinca yaslanma durur), yarali yoldas yerde yatar, Silahtar'in eli pervazda (Pervaz kararina gore).
/// </summary>
public class HubNpc : MonoBehaviour
{
    public string npcId = "";

    private HubInteractable interactable;
    private Transform anchor;
    private Vector2 offset;
    private NpcModel body;
    private Transform marker;
    private Renderer markerRenderer;
    private string shownState = "";
    private float rebirthAt = -1f;
    private float nextAnchorTry;

    public static HubNpc Find(string id)
    {
        foreach (HubNpc n in FindObjectsByType<HubNpc>(FindObjectsSortMode.None))
            if (n.npcId == id) return n;
        return null;
    }

    public string PromptLabel
    {
        get
        {
            IliskiSaveState all = IliskiService.Data;
            string name = NpcIds.DisplayName(npcId);
            if (all == null) return name;
            NpcBondState s = all.Get(npcId);
            int day = IliskiService.DayIndex;
            if (CompanionRules.IsInjured(s, day)) return name + " (yaralı, " + CompanionRules.InjuredDaysLeft(s, day) + " gün)";
            if (s.Grudging) return name + " (kırgın)";
            string pending = IliskiRules.NextPending(s);
            if (s.tier == 0 && !s.seen.Contains("altin:tanidik")) pending = "altin:tanidik";
            return pending != null ? name + "  ·  !" : name;
        }
    }

    // ---------------------------------------------------------------- kurulum

    /// <summary>Hub sahnesine acik NPC'leri kurar (yoldaslar kilidi acildiysa, Ozan geldiyse).</summary>
    public static void SpawnAll(Scene scene)
    {
        IliskiSaveState all = IliskiService.Data;
        if (all == null) return;
        foreach (string id in NpcIds.All)
        {
            NpcBondState s = all.Get(id);
            bool visible = id == NpcIds.Ebe || id == NpcIds.Silahtar || id == NpcIds.Ayaz || s.unlocked;
            if (!visible || Find(id) != null) continue;
            var go = new GameObject("Npc_" + id);
            SceneManager.MoveGameObjectToScene(go, scene);
            HubNpc npc = go.AddComponent<HubNpc>();
            npc.npcId = id;
            npc.interactable = go.AddComponent<HubInteractable>();
            npc.interactable.interactionType = HubInteractable.InteractionType.TalkNpc;
            npc.interactable.interactionRadius = TalkRadius;
            npc.Place();
            npc.BuildBody();
        }
    }

    private void Place()
    {
        ResolveAnchor();
        UpdatePosition();
    }

    /// <summary>
    /// Capa istasyonu. Istasyonlar (ozellikle Ebe'nin kursusu) NPC'lerden sonra kurulabilir: bulunamazsa NPC gecici yerde
    /// durur ve capa saniyede bir yeniden aranir.
    /// </summary>
    private void ResolveAnchor()
    {
        switch (npcId)
        {
            case NpcIds.Ebe: anchor = TempoPediaStation.Current != null ? TempoPediaStation.Current.transform : null; offset = new Vector2(1.8f, 0.6f); break;
            case NpcIds.Silahtar: anchor = Station(HubInteractable.InteractionType.OpenBlacksmith); offset = new Vector2(1.8f, 0.6f); break;
            case NpcIds.Ozan: anchor = Station(HubInteractable.InteractionType.OpenShop); offset = new Vector2(-1.8f, -0.8f); break;
            case NpcIds.Ayaz: anchor = Station(HubInteractable.InteractionType.OpenSealAltar); offset = new Vector2(1.9f, -0.4f); break;
            case NpcIds.Elyra: anchor = Station(HubInteractable.InteractionType.StartRun); offset = new Vector2(1.9f, -1.0f); break;
            case NpcIds.Lilith: anchor = Station(HubInteractable.InteractionType.StartRun); offset = new Vector2(-2.0f, -1.0f); break;
        }
        if (anchor == null) offset = FallbackOffset();
        nextAnchorTry = Time.unscaledTime + 1f;
    }

    private Vector2 FallbackOffset()
    {
        int i = System.Array.IndexOf(NpcIds.All, npcId);
        return new Vector2(-5f + i * 2f, 2.5f);
    }

    internal static Transform Station(HubInteractable.InteractionType type)
    {
        foreach (HubInteractable h in FindObjectsByType<HubInteractable>(FindObjectsSortMode.None))
            if (h.interactionType == type && h.gameObject.scene == SceneManager.GetActiveScene()) return h.transform;
        return null;
    }

    public const float TalkRadius = 1.4f;
    /// <summary>NPC'nin konusma alani ile istasyon alanlari arasindaki bosluk: iki etkilesim ayni yerde ust uste binmez.</summary>
    public const float Clearance = 0.25f;

    private void UpdatePosition()
    {
        if (anchor == null && Time.unscaledTime >= nextAnchorTry) ResolveAnchor();
        Vector2 basePoint = anchor != null ? (Vector2)anchor.position : AreaCenter();
        Vector2 p = Separate(basePoint + offset, offset, TalkRadius, this);
        transform.position = new Vector3(p.x, p.y, 0f);
    }

    /// <summary>
    /// Noktayi istasyonlarin etkilesim alanlarindan ve diger NPC'lerden iter (istasyon yaricapi + kendi yaricapi + bosluk).
    /// Eski Hub'da yurunebilir alanin icinde tutar. Egitim halkasi da kullanir.
    /// </summary>
    internal static Vector2 Separate(Vector2 want, Vector2 preferred, float radius, Object self)
    {
        HubInteractable[] all = FindObjectsByType<HubInteractable>(FindObjectsSortMode.None);
        Vector2 dir0 = preferred.sqrMagnitude > 0.001f ? preferred.normalized : Vector2.right;
        for (int iter = 0; iter < 10; iter++)
        {
            bool moved = false;
            foreach (HubInteractable h in all)
            {
                if (h == null || h.gameObject == (self as Component)?.gameObject) continue;
                if (self is HubNpc && h.interactionType == HubInteractable.InteractionType.OpenTraining) continue; // halka NPC'den kacar
                bool npc = h.interactionType == HubInteractable.InteractionType.TalkNpc || h.interactionType == HubInteractable.InteractionType.OpenTraining;
                float need = npc ? radius + 0.6f : h.interactionRadius + radius + Clearance;
                if (npc && h.GetComponent<HubNpc>() is HubNpc other && self is HubNpc me
                    && System.Array.IndexOf(NpcIds.All, other.npcId) > System.Array.IndexOf(NpcIds.All, me.npcId)) continue; // sirayla yerlesir
                Vector2 hp = h.transform.position;
                Vector2 d = want - hp;
                if (d.sqrMagnitude >= need * need) continue;
                want = hp + (d.sqrMagnitude > 0.0001f ? d.normalized : dir0) * need;
                moved = true;
            }
            if (!moved) break;
        }
        HubPlayArea area = FindAnyObjectByType<HubPlayArea>();
#if UNITY_EDITOR
        bool modern = AstralHub.Current != null && AstralHub.Current.Modern;
#else
        bool modern = false;
#endif
        if (area != null && !modern)
        {
            Bounds b = area.Bounds;
            want.x = Mathf.Clamp(want.x, b.min.x + 0.8f, b.max.x - 0.8f);
            want.y = Mathf.Clamp(want.y, b.min.y + 0.8f, b.max.y - 0.8f);
        }
        return want;
    }

    private static Vector2 AreaCenter()
    {
        HubPlayArea area = FindAnyObjectByType<HubPlayArea>();
        return area != null ? (Vector2)area.Bounds.center : Vector2.zero;
    }

    // ---------------------------------------------------------------- govde (NpcBody -> NpcModel)

    private void BuildBody()
    {
        NpcBody.Parts p = NpcBody.Build(transform, npcId, true);
        body = p.model;
        marker = p.marker;
        markerRenderer = p.markerRenderer;
        Refresh(true);
    }

    /// <summary>Gorunen govde (test ve arac okur).</summary>
    public NpcModel Body => body;
    /// <summary>Sac tonu (Ebe: gune gore koyu, kir, beyaz).</summary>
    public Color HairTint => body != null ? body.HairTint : Color.clear;

    // ---------------------------------------------------------------- durum

    private void OnEnable() { IliskiService.Changed += OnChanged; }
    private void OnDisable() { IliskiService.Changed -= OnChanged; }
    private void OnChanged() { Refresh(false); }

    private void Start()
    {
        if (npcId == NpcIds.Ebe && !string.IsNullOrEmpty(IliskiService.RebirthLine)) rebirthAt = Time.unscaledTime + 0.9f;
    }

    /// <summary>Gorunur durumu kayittan yeniden kurar (isaret, sac, yarali yatis, pervaz).</summary>
    public void Refresh(bool force)
    {
        IliskiSaveState all = IliskiService.Data;
        if (all == null || body == null) return;
        NpcBondState s = all.Get(npcId);
        int day = IliskiService.DayIndex;
        string pending = IliskiRules.NextPending(s);
        if (s.tier == 0 && !s.seen.Contains("altin:tanidik")) pending = "altin:tanidik";
        bool injured = CompanionRules.IsInjured(s, day);
        int look = IliskiRules.EbeLook(day, all.nameWrittenDay);
        string key = pending + "|" + injured + "|" + look + "|" + all.doorframeChoice + "|" + s.grudge;
        if (!force && key == shownState) return;
        shownState = key;

        markerRenderer.gameObject.SetActive(pending != null && !injured);
        if (pending != null) NpcBody.Tint(markerRenderer, IliskiRules.IsGold(pending) ? new Color(1f, 0.78f, 0.2f) : new Color(0.82f, 0.86f, 0.92f));

        if (npcId == NpcIds.Ebe)
        {
            // Ebe kirilmaz, yorulur: sac koyu -> kir -> beyaz, 31. gunden sonra one egik.
            body.SetHairTint(NpcBody.EbeHair(look));
            body.stoopDeg = look >= 2 ? 14f : 0f;
        }
        // Yarali yoldas: dizlerinin ustune cokmus durur (kaldirma yok; iki gun, dorduncu seviyede bir gun), rengi solar.
        freeHand = npcId == NpcIds.Silahtar && all.doorframeChoice == 1;
        injuredNow = injured;
        body.SetTint(injured ? new Color(0.62f, 0.62f, 0.66f) : Color.white);
        body.SetBase(IdleState(false), force);
        // Silahtar: pervaz, eli cekilene kadar (secim 1) yerinde; eli cekilince serbest el durusu.
        body.SetPervaz(all.doorframeChoice != 1);
        if (interactable != null) interactable.RefreshPrompt();
    }

    private bool freeHand, injuredNow;

    /// <summary>Hub durusu: yarali coker, Silahtar eli cekilmisse serbest el; konusurken Talk (serbest elde Talk yok).</summary>
    private string IdleState(bool talking)
    {
        if (injuredNow) return "Down";
        if (freeHand) return "IdleFree";
        return talking ? "Talk" : "Idle";
    }

    private void Update()
    {
        UpdatePosition();
        if (body != null)
        {
            NpcConversation c = NpcDialoguePanel.IsOpen ? NpcDialoguePanel.Current : null;
            string want = IdleState(c != null && c.npc == npcId);
            if (want != body.BaseState) body.SetBase(want);
        }
        if (marker != null && marker.gameObject.activeSelf)
        {
            marker.localPosition = new Vector3(0f, 2.35f + Mathf.Sin(Time.unscaledTime * 2.4f) * 0.08f, 0f);
            marker.localRotation = Quaternion.Euler(45f, Time.unscaledTime * 90f, 45f);
        }
        if (rebirthAt > 0f && Time.unscaledTime >= rebirthAt)
        {
            rebirthAt = -1f;
            IliskiBubble.Show(transform, IliskiService.RebirthLine, 4.5f, new Color(0.8f, 0.7f, 1f));
            IliskiService.RebirthLine = "";
        }
    }

    // ---------------------------------------------------------------- konusma

    public void Talk()
    {
        // Yakindaki bir istasyon NPC'den daha yakinsa etkilesim onundur (ayni tus iki pencere acmasin).
        GameObject p = GameObject.FindGameObjectWithTag("Player");
        if (p != null)
        {
            float mine = Vector2.Distance(p.transform.position, transform.position);
            foreach (HubInteractable h in FindObjectsByType<HubInteractable>(FindObjectsSortMode.None))
            {
                if (h.interactionType == HubInteractable.InteractionType.TalkNpc || h.gameObject == gameObject) continue;
                float d = Vector2.Distance(p.transform.position, h.transform.position);
                if (d <= h.interactionRadius && d < mine) return;
            }
        }
        NpcDialoguePanel.Open(npcId);
    }
}
