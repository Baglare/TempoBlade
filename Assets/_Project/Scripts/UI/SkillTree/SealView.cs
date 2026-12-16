using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Durum filtresi (sol panel).</summary>
public enum SealStateFilter { All, Owned, Purchasable, Locked, NotLive, Planned, Favourite }

/// <summary>Muhur gorunumunun her yenilemede okudugu ortak durum (panel doldurur).</summary>
public sealed class SealContext
{
    public SkillTreeRules rules;
    public SkillTreeSaveState state;
    public SkillFormKind form;
    public bool editable;
    public HashSet<string> plan = new HashSet<string>();
    public HashSet<string> favourites = new HashSet<string>();
    public HashSet<string> seen = new HashSet<string>();
    /// <summary>Katlanmis arama metni (SkillTreeUiText.Fold).</summary>
    public string query = string.Empty;
    public SealStateFilter stateFilter = SealStateFilter.All;
    /// <summary>Tur filtresi; hepsi false ise tum turler.</summary>
    public readonly bool[] kinds = new bool[4];
    public string selectedId;
    public string hoverId;

    public bool AnyKindFilter { get { return kinds[0] || kinds[1] || kinds[2] || kinds[3]; } }
    public bool AnyFilter { get { return !string.IsNullOrEmpty(query) || stateFilter != SealStateFilter.All || AnyKindFilter; } }
    public string FocusId { get { return !string.IsNullOrEmpty(hoverId) ? hoverId : selectedId; } }
}

/// <summary>
/// Tek agacin tam ekran "Kirik Muhur"u. Dugum grafigi agac basina bir kez kurulur (SealLayout); OnChanged'de yalniz durumlar
/// yenilenir (Refresh). Katmanlar: arka hale, tamamlanmis muhur halkasi (seviye 25), cekirdek halkasi + Temel dugumleri,
/// uc sektor parcasi (her biri kendi damarlari, dugumleri ve dal adiyla birlikte hareket eder), cekirdek, form muhru damgasi.
/// Secilmemis sektor kopmus parcadir: disa itilir, doner, soluklasir; dal secilince yerine oturur (Tick'te yumusak gecis + parlama).
/// </summary>
public class SealView
{
    public const float R = SealLayout.ReferenceRadiusPx;

    public string TreeId { get; private set; }
    public RectTransform Root { get; private set; }
    public readonly List<PerkNodeView> Nodes = new List<PerkNodeView>(29);

    private readonly Dictionary<string, PerkNodeView> byId = new Dictionary<string, PerkNodeView>();
    private readonly Dictionary<string, SealNodePlacement> place = new Dictionary<string, SealNodePlacement>();
    private readonly Dictionary<string, SealNodeState> states = new Dictionary<string, SealNodeState>();
    private Color treeColor;

    // cekirdek
    private Image backHalo, coreDisc, xpRing, xpTrack, completionRing;
    private RawImage emblem;
    private TMP_Text levelText, levelCaption, pointsText, stageText;
    private SealVeinGraphic coreVeins;
    private readonly int[] trunkVein = new int[3];
    private readonly Dictionary<string, int> coreVeinOf = new Dictionary<string, int>();

    // sektorler
    private readonly RectTransform[] sector = new RectTransform[3];
    private readonly CanvasGroup[] sectorGroup = new CanvasGroup[3];
    private readonly RectTransform[] content = new RectTransform[3];
    private readonly CanvasGroup[] contentGroup = new CanvasGroup[3];
    private readonly SealArcGraphic[] sectorArc = new SealArcGraphic[3];
    private readonly SealVeinGraphic[] sectorVeins = new SealVeinGraphic[3];
    private readonly Image[] sectorStoneVein = new Image[3], sectorStone = new Image[3];
    private readonly Color[] stoneTarget = new Color[3];
    private Image orbitRing, engraving;
    private readonly TMP_Text[] specLabel = new TMP_Text[3];
    private readonly Dictionary<string, int> sectorVeinOf = new Dictionary<string, int>();
    private readonly SealFragmentPose[] poseNow = new SealFragmentPose[3];
    private readonly SealFragmentPose[] poseTarget = new SealFragmentPose[3];
    private readonly float[] alphaTarget = new float[3];
    private readonly bool[] lockedIn = new bool[3];
    private readonly float[] flash = new float[3];
    private bool posesInitialized;

    private int stage;
    private float zoom = 1f;

    public SealView(string treeId, Transform parent)
    {
        TreeId = treeId;
        treeColor = PerkGlyphFactory.TreeColor(treeId);
        Build(parent);
    }

    public PerkNodeView Node(string id)
    {
        PerkNodeView v;
        return id != null && byId.TryGetValue(id, out v) ? v : null;
    }

    public SealNodeState StateOf(string id)
    {
        SealNodeState s;
        return id != null && states.TryGetValue(id, out s) ? s : SealNodeState.NotLive;
    }

    /// <summary>Dugumun muhur merkezine gore guncel konumu (px, parca pozu dahil); klavye gezintisi icin.</summary>
    public Vector2 NodePosition(string id)
    {
        SealNodePlacement p;
        if (!place.TryGetValue(id, out p)) return Vector2.zero;
        if (p.sector < 0) return new Vector2(p.x, p.y) * R;
        float ox, oy;
        SealLayout.ApplyPose(poseNow[p.sector], p.x, p.y, out ox, out oy);
        return new Vector2(ox, oy) * R;
    }

    // ───────────────────────── kurulum ─────────────────────────

    private void Build(Transform parent)
    {
        Root = NewRect("Seal_" + TreeId, parent);
        Root.anchorMin = Root.anchorMax = new Vector2(0.5f, 0.5f);
        Root.pivot = new Vector2(0.5f, 0.5f);
        float ext = SealLayout.Extent * R * 2f;
        Root.sizeDelta = new Vector2(ext, ext);

        // UI-03C-R2: muhur ekranin anitidir: arkasinda agac renginde hale, onun ustunde agir donen altin halka ve oyma kaide.
        Image well = Img("Well", Root, TempoUITheme.SoftGlow, R * 3.1f);
        well.color = new Color(0.02f, 0.01f, 0.03f, 0.92f); // arka plan muhrun cevresinde geri cekilir
        backHalo = Img("BackHalo", Root, TempoUITheme.SoftGlow, R * 3.3f);
        engraving = UIScreenArt.Layer(Root, "p22_oath_engraving", Vector2.one * R * 2.02f, TempoUITheme.WithAlpha(treeColor, 0.22f), "Engraving");
        orbitRing = UIScreenArt.Layer(Root, "p22_awakening", Vector2.one * R * 2.46f, TempoUITheme.WithAlpha(TempoUITheme.Gold, 0.5f), "OrbitRing");
        completionRing = Img("CompletionRing", Root, PerkGlyphFactory.SealRing(29), R * 2.34f);
        completionRing.color = TempoUITheme.WithAlpha(treeColor, 0f);

        int treeIndex = SkillTreeIds.TreeIndex(TreeId);
        List<SealNodePlacement> layout = SealLayout.Build(TreeId);
        for (int i = 0; i < layout.Count; i++) place[layout[i].perkId] = layout[i];

        // UI-03C P21: merkez baglanti bilezigi (agac renginde) + seviye yuvasi; varsa prosedurel bant ve disk yerine.
        bool art = UIScreenArt.Has("p21_s0_stone");
        if (art)
        {
            UIScreenArt.Layer(Root, "p21_anchor", Vector2.one * 0.788f * R, TempoUITheme.WithAlpha(treeColor, 0.8f), "Anchor");
            UIScreenArt.Layer(Root, "p21_core", Vector2.one * 0.746f * R, Color.white, "CoreArt");
        }

        // cekirdek halkasi + Temel
        RectTransform core = NewRect("CoreRing", Root);
        var band = core.gameObject.AddComponent<SealArcGraphic>();
        band.enabled = !art;
        band.Configure(SealLayout.InnerBandInner * R, SealLayout.InnerBandOuter * R, 0f, 360f, treeIndex, 0f);
        band.fillColor = PerkGlyphFactory.SealFill(TreeId);
        band.rimColor = TempoUITheme.WithAlpha(PerkGlyphFactory.SealEdge(TreeId), 0.45f);
        band.rimWidth = 2f;

        coreVeins = NewRect("CoreVeins", Root).gameObject.AddComponent<SealVeinGraphic>();
        StyleVeins(coreVeins);
        for (int s = 0; s < 3; s++)
        {
            float ax, ay, bx, by;
            SealLayout.Polar(SealLayout.CoreRadius, SealLayout.SectorCenterDeg(s), out ax, out ay);
            SealLayout.Polar(SealLayout.InnerBandOuter, SealLayout.SectorCenterDeg(s), out bx, out by);
            trunkVein[s] = coreVeins.Add(new Vector2(ax, ay) * R, new Vector2(bx, by) * R, SealLayout.CoreRadius * R);
        }

        RectTransform coreNodes = NewRect("CoreNodes", Root);
        for (int i = 0; i < layout.Count; i++)
        {
            SealNodePlacement n = layout[i];
            if (n.sector >= 0) continue;
            coreVeinOf[n.perkId] = coreVeins.Add(new Vector2(n.rootX, n.rootY) * R, new Vector2(n.x, n.y) * R, SealLayout.CoreRadius * R);
            AddNode(coreNodes, n);
        }

        // uc sektor parcasi
        string[] specs = SkillTreeIds.SpecsOf(TreeId);
        for (int s = 0; s < 3; s++)
        {
            RectTransform sec = NewRect("Sector_" + specs[s], Root);
            sector[s] = sec;
            // UI-03E: tas ve damarlar altta, dugumler ve adlar ayri ust katmanda. Tek katmanda sonraki parcanin tasi, siniri asan adi kesiyordu.
            RectTransform top = NewRect("SectorNodes_" + specs[s], Root);
            content[s] = top;
            contentGroup[s] = top.gameObject.AddComponent<CanvasGroup>();
            sectorGroup[s] = sec.gameObject.AddComponent<CanvasGroup>();
            float c = SealLayout.SectorCenterDeg(s);

            // UI-03C P21: tas sektor + damar maskesi ayni merkezde, dondurulmeden (sayfa 1024, R 465 → R px).
            if (art)
            {
                float box = 1024f * R / 465f;
                // Kalinlik: ayni tas silueti asagi dogru koyulasarak tekrarlanir (yan yuz) ve altina yumusak golge duser.
                string stoneKey = "p21_s" + s + "_stone";
                Depth(sec, stoneKey, box * 1.015f, 30f, new Color(0f, 0f, 0f, 0.38f));
                Depth(sec, stoneKey, box * 1.005f, 22f, new Color(0f, 0f, 0f, 0.55f));
                for (int k = 5; k >= 1; k--)
                {
                    float shade = Mathf.Lerp(0.34f, 0.12f, k / 5f);
                    Depth(sec, stoneKey, box, k * 3f, new Color(shade, shade * 0.92f, shade * 1.15f, 1f));
                }
                sectorStone[s] = UIScreenArt.Layer(sec, stoneKey, Vector2.one * box, Color.white, "Stone");
                sectorStoneVein[s] = UIScreenArt.Layer(sec, "p21_s" + s + "_vein", Vector2.one * box, TempoUITheme.WithAlpha(treeColor, 0.35f), "StoneVein");
            }
            var arc = NewRect("Fragment", sec).gameObject.AddComponent<SealArcGraphic>();
            arc.enabled = !art;
            arc.Configure(SealLayout.SectorInner * R, SealLayout.SectorOuter * R, c - SealLayout.SectorHalfSpan, c + SealLayout.SectorHalfSpan,
                treeIndex * 10 + s + 3, 2.4f);
            arc.edgeWidth = 2f;
            if (TreeId == SkillTreeIds.Human)
            {
                arc.stitchColor = TempoUITheme.WithAlpha(PerkGlyphFactory.HumanColor, 0.8f);
                arc.stitchLen = 11f;
            }
            sectorArc[s] = arc;

            var veins = NewRect("Veins", sec).gameObject.AddComponent<SealVeinGraphic>();
            StyleVeins(veins);
            sectorVeins[s] = veins;

            for (int i = 0; i < layout.Count; i++)
            {
                SealNodePlacement n = layout[i];
                if (n.sector != s) continue;
                Vector2 to = new Vector2(n.x, n.y) * R;
                Vector2 from;
                float d0;
                if (n.parentId != null)
                {
                    SealNodePlacement p = place[n.parentId];
                    from = new Vector2(p.x, p.y) * R;
                    d0 = p.veinDistance * R;
                }
                else
                {
                    from = new Vector2(n.rootX, n.rootY) * R;
                    d0 = SealLayout.SectorInner * R;
                }
                sectorVeinOf[n.perkId] = veins.Add(from, to, d0);
            }
            for (int i = 0; i < layout.Count; i++)
                if (layout[i].sector == s) AddNode(top, layout[i]);

            TMP_Text lbl = Text(top, 24f, TempoUITheme.FontRole.Heading, treeColor);
            lbl.alignment = TextAlignmentOptions.Center;
            lbl.richText = true;
            float lx, ly;
            SealLayout.Polar(1.17f, c + 33f, out lx, out ly);
            lbl.rectTransform.sizeDelta = new Vector2(260f, 60f);
            lbl.rectTransform.anchoredPosition = new Vector2(lx, ly) * R;
            specLabel[s] = lbl;
            // P21 uzmanlasma amblemi (rig.P21.map: p21_spec_{tree}_{spec} = SkillTreeIds kimligi)
            Image specIcon = UIScreenArt.Layer(top, "p21_spec_" + specs[s], Vector2.one * 78f, Color.white, "SpecIcon");
            if (specIcon != null) specIcon.rectTransform.anchoredPosition = new Vector2(lx, ly) * R + new Vector2(0f, 62f);
        }

        for (int s = 0; s < 3; s++) content[s].SetAsLastSibling();
        coreNodes.SetAsLastSibling();
        PlaceLabels();

        // cekirdek ustu: disk, XP halkasi, amblem, seviye
        coreDisc = Img("CoreDisc", Root, PerkGlyphFactory.Disc, SealLayout.CoreRadius * 2f * R);
        coreDisc.color = Color.Lerp(TempoUITheme.Hex(0x0B0B0D), treeColor, 0.1f);
        coreDisc.enabled = !art;
        xpTrack = Img("XpTrack", Root, PerkGlyphFactory.RingSprite, SealLayout.CoreRadius * 2f * R + 18f);
        xpTrack.color = TempoUITheme.WithAlpha(TempoUITheme.Graphite, 0.9f);
        xpRing = Img("XpRing", Root, PerkGlyphFactory.RingSprite, SealLayout.CoreRadius * 2f * R + 18f);
        xpRing.type = Image.Type.Filled;
        xpRing.fillMethod = Image.FillMethod.Radial360;
        xpRing.fillOrigin = (int)Image.Origin360.Top;
        xpRing.fillClockwise = true;
        xpRing.color = treeColor;
        var emGo = NewRect("Emblem", Root);
        emGo.sizeDelta = new Vector2(104f, 104f);
        emblem = emGo.gameObject.AddComponent<RawImage>();
        emblem.texture = PerkGlyphFactory.Emblem(TreeId);
        emblem.raycastTarget = false;

        levelCaption = Text(Root, 14f, TempoUITheme.FontRole.Heading, TempoUITheme.Hex(0xC9C3D6));
        levelCaption.text = "SEVİYE";
        levelCaption.alignment = TextAlignmentOptions.Center;
        levelCaption.rectTransform.sizeDelta = new Vector2(120f, 18f);
        levelCaption.rectTransform.anchoredPosition = new Vector2(0f, 30f);
        levelText = Text(Root, 44f, TempoUITheme.FontRole.Display, TempoUITheme.TextBright);
        levelText.alignment = TextAlignmentOptions.Center;
        levelText.rectTransform.sizeDelta = new Vector2(120f, 50f);
        levelText.rectTransform.anchoredPosition = new Vector2(0f, 2f);
        pointsText = Text(Root, 15f, TempoUITheme.FontRole.Body, TempoUITheme.Text);
        pointsText.alignment = TextAlignmentOptions.Center;
        pointsText.rectTransform.sizeDelta = new Vector2(140f, 20f);
        pointsText.rectTransform.anchoredPosition = new Vector2(0f, -32f);
        stageText = Text(Root, 17f, TempoUITheme.FontRole.Heading, treeColor);
        stageText.alignment = TextAlignmentOptions.Center;
        stageText.rectTransform.sizeDelta = new Vector2(900f, 22f);
        stageText.rectTransform.anchoredPosition = new Vector2(0f, -(SealLayout.Extent * R) - 20f);
    }

    private void StyleVeins(SealVeinGraphic v)
    {
        v.ownedColor = treeColor;
        v.purchColor = TempoUITheme.WithAlpha(Color.Lerp(treeColor, Color.white, 0.2f), 0.9f);
        v.lockedColor = TempoUITheme.WithAlpha(TempoUITheme.Hex(0x8A8199), 0.85f);
        v.highlightColor = TempoUITheme.WithAlpha(Color.Lerp(treeColor, Color.white, 0.55f), 1f);
    }

    private static void Depth(Transform parent, string key, float box, float down, Color c)
    {
        Image d = UIScreenArt.Layer(parent, key, Vector2.one * box, c, "StoneDepth");
        if (d != null) d.rectTransform.anchoredPosition = new Vector2(0f, -down);
    }

    private static readonly Dictionary<string, SealLabelLayout.Plate[]> solvedLabels = new Dictionary<string, SealLabelLayout.Plate[]>();

    /// <summary>Ad plakalarini SealLabelLayout'a yerlestirir. Boyutlar degismedigi icin agac basina bir kez cozulur.</summary>
    private void PlaceLabels()
    {
        SealLabelLayout.Plate[] plates;
        if (!solvedLabels.TryGetValue(TreeId, out plates) || plates.Length != Nodes.Count)
        {
            plates = Plates();
            SealLabelLayout.Solve(Placements(), plates);
            solvedLabels[TreeId] = plates;
        }
        for (int i = 0; i < Nodes.Count; i++) Nodes[i].PlaceLabel(new Vector2(plates[i].dx, plates[i].dy));
    }

    private List<SealNodePlacement> Placements()
    {
        var list = new List<SealNodePlacement>(Nodes.Count);
        for (int i = 0; i < Nodes.Count; i++) list.Add(place[Nodes[i].PerkId]);
        return list;
    }

    private SealLabelLayout.Plate[] Plates()
    {
        var plates = new SealLabelLayout.Plate[Nodes.Count];
        for (int i = 0; i < plates.Length; i++)
            plates[i] = new SealLabelLayout.Plate { w = Nodes[i].LabelSize.x, h = Nodes[i].LabelSize.y, dx = Nodes[i].LabelOffset.x, dy = Nodes[i].LabelOffset.y };
        return plates;
    }

    /// <summary>Kabul: simdiki pozda cakisan ya da baska dugume ait sanilan adlar (bos = temiz).</summary>
    public string LabelConflicts() => SealLabelLayout.Conflicts(Placements(), Plates(), IsBroken, id => PerkCatalog.Get(id).name);

    /// <summary>
    /// Kabul: gercek cizim sirasinda kendinden sonra cizilen bir tas parcanin altinda kalan adlar (bos = temiz). Cakisma
    /// denetimi yalniz ad ve dugum dikdortgenlerini gorur; bir adi kesen tas onun disinda kalir.
    /// </summary>
    public string LabelsCovered()
    {
        var sb = new System.Text.StringBuilder();
        var drawn = new List<Graphic>(Root.GetComponentsInChildren<Graphic>(true)); // hiyerarsi sirasi = cizim sirasi
        SealLabelLayout.Plate[] plates = Plates();
        for (int i = 0; i < Nodes.Count; i++)
        {
            SealNodePlacement p = place[Nodes[i].PerkId];
            int at = drawn.IndexOf(Nodes[i].LabelPlate);
            for (int s = 0; s < 3; s++)
            {
                Graphic stone = sectorStone[s] != null ? (Graphic)sectorStone[s] : sectorArc[s];
                if (drawn.IndexOf(stone) < at) continue;
                float cover = SealLabelLayout.StoneCover(p, plates[i], IsBroken(p.sector), s, IsBroken(s));
                if (cover > 0.02f) sb.Append(Nodes[i].Def.name).Append(" %").Append(Mathf.RoundToInt(cover * 100f)).Append(" tas ").Append(s).Append(" altinda; ");
            }
        }
        return sb.ToString();
    }

    /// <summary>Kabul, denetimin duyarliligi: eski kusur (ad komsu tasa tasar, tas ustte) gecici kurulur ve olcum dondurulur.</summary>
    public string LabelsCoveredControl(string perkId)
    {
        PerkNodeView v = byId[perkId];
        Vector2 kept = v.LabelOffset;
        int sec = place[perkId].sector, sibling = content[sec].GetSiblingIndex();
        v.PlaceLabel(new Vector2(-(v.LabelSize.x + place[perkId].size * R) * 0.5f - 5f, 0f));
        content[sec].SetSiblingIndex(sector[2].GetSiblingIndex());
        string found = LabelsCovered();
        content[sec].SetSiblingIndex(sibling);
        v.PlaceLabel(kept);
        return found;
    }

    private bool IsBroken(int sectorIndex) => sectorIndex >= 0 && (poseTarget[sectorIndex].dx != 0f || poseTarget[sectorIndex].dy != 0f);

    private void AddNode(Transform parent, SealNodePlacement n)
    {
        PerkDef d = PerkCatalog.Get(n.perkId);
        PerkNodeView v = PerkNodeView.Create(parent, d, n.size * R, treeColor);
        v.Rect.anchoredPosition = new Vector2(n.x, n.y) * R;
        Nodes.Add(v);
        byId[n.perkId] = v;
    }

    // ───────────────────────── durum ─────────────────────────

    public void Refresh(SealContext ctx)
    {
        SkillTreeRules rules = ctx.rules;
        SkillTreeSaveState s = ctx.state;
        SkillPerkBook book = s.Book(TreeId);
        string activeSpec = book != null ? book.activeSpecId : string.Empty;
        bool formSealed = SkillTreeIds.IsFormTree(TreeId) && SkillTreeIds.FormOfTree(TreeId) != ctx.form;

        int level = rules.GetLevel(s, TreeId);
        int xp = rules.GetXp(s, TreeId);
        int points = rules.AvailablePoints(s, TreeId);
        stage = SealLayout.Stage(level);

        // dugum durumlari
        int ownedCount = 0;
        for (int i = 0; i < Nodes.Count; i++)
        {
            PerkNodeView v = Nodes[i];
            SealNodeState st = SkillTreeUiText.Resolve(rules, s, v.Def, ctx.form);
            states[v.PerkId] = st;
            if (st == SealNodeState.Owned) ownedCount++;
            bool isNew = st == SealNodeState.Purchasable && !ctx.seen.Contains(v.PerkId);
            v.Apply(st, treeColor, isNew, ctx.favourites.Contains(v.PerkId), ctx.plan.Contains(v.PerkId), !ctx.editable);
        }

        // arama / filtre / yol
        string focus = ctx.FocusId;
        List<string> path = focus != null && byId.ContainsKey(focus) ? SealLayout.PrerequisitePath(focus) : null;
        bool anyFilter = ctx.AnyFilter;
        for (int i = 0; i < Nodes.Count; i++)
        {
            PerkNodeView v = Nodes[i];
            bool match = Passes(ctx, v.Def, states[v.PerkId]);
            v.SetDim(anyFilter && !match ? 0.18f : 1f);
            v.SetSelected(v.PerkId == ctx.selectedId);
            if (v.PerkId == ctx.selectedId) v.SetHalo(Color.white, 0.55f);
            else if (v.PerkId == ctx.hoverId) v.SetHalo(Color.white, 0.35f);
            else if (path != null && path.Contains(v.PerkId)) v.SetHalo(treeColor, 0.6f);
            else if (anyFilter && match && !string.IsNullOrEmpty(ctx.query)) v.SetHalo(TempoUITheme.Cyan, 0.4f);
            else v.SetHalo(treeColor, 0f);
        }
        ApplyLabelAlpha(ctx);

        // damarlar
        foreach (var kv in coreVeinOf) coreVeins.SetMode(kv.Value, VeinFor(kv.Key, path, focus));
        foreach (var kv in sectorVeinOf)
        {
            SealNodePlacement p = place[kv.Key];
            sectorVeins[p.sector].SetMode(kv.Value, VeinFor(kv.Key, path, focus));
        }
        string[] specs = SkillTreeIds.SpecsOf(TreeId);
        for (int sec = 0; sec < 3; sec++)
        {
            VeinMode trunk = VeinMode.Locked;
            if (activeSpec == specs[sec]) trunk = VeinMode.Owned;
            else if (string.IsNullOrEmpty(activeSpec) && !formSealed) trunk = VeinMode.Purchasable;
            if (path != null && focus != null && place.ContainsKey(focus) && place[focus].sector == sec && path.Count > 0) trunk = VeinMode.Highlight;
            coreVeins.SetMode(trunkVein[sec], trunk);
        }
        float gain = stage / 4f;
        coreVeins.stageGain = gain;
        for (int sec = 0; sec < 3; sec++) sectorVeins[sec].stageGain = gain;

        // parcalar: secilen dal yerine oturur, digerleri kopuk
        for (int sec = 0; sec < 3; sec++)
        {
            bool chosen = !string.IsNullOrEmpty(activeSpec) && activeSpec == specs[sec];
            bool undecided = string.IsNullOrEmpty(activeSpec);
            poseTarget[sec] = SealLayout.FragmentPose(sec, !chosen);
            // UI-03C-R2: kopuk parca saydamlasmaz (tas hayalet gibi gorunuyor, adlar okunmuyordu); tasin kendisi kararir.
            alphaTarget[sec] = sectorStone[sec] != null ? 1f : chosen ? 1f : undecided ? 0.88f : 0.6f;
            stoneTarget[sec] = chosen ? Color.white : undecided ? new Color(0.86f, 0.84f, 0.90f, 1f) : new Color(0.58f, 0.55f, 0.65f, 1f);
            if (chosen && !lockedIn[sec] && posesInitialized) flash[sec] = 1f;
            lockedIn[sec] = chosen;
            if (sectorStoneVein[sec] != null)
                sectorStoneVein[sec].color = TempoUITheme.WithAlpha(treeColor, formSealed ? 0.12f : chosen ? 0.95f : undecided ? 0.55f : 0.28f);

            SealArcGraphic arc = sectorArc[sec];
            arc.fillColor = chosen ? Color.Lerp(PerkGlyphFactory.SealFill(TreeId), treeColor, 0.1f) : PerkGlyphFactory.SealFill(TreeId);
            arc.edgeColor = TempoUITheme.WithAlpha(PerkGlyphFactory.SealEdge(TreeId), chosen ? 0.9f : 0.5f);
            arc.rimColor = TempoUITheme.WithAlpha(treeColor, chosen ? 0.35f + 0.12f * stage : 0.2f);
            if (TreeId == SkillTreeIds.Demon)
                arc.SetLeak(TempoUITheme.WithAlpha(PerkGlyphFactory.DemonColor, 0.25f + 0.02f * ownedCount), 3f + ownedCount * 1.6f);
            arc.SetVerticesDirty();

            string name = SkillTreeUiText.TrUpper(SkillTreeIds.SpecDisplayName(specs[sec]));
            string sub = chosen ? "SEÇİLİ DAL" : undecided ? "DAL SEÇİLMEDİ" : "KOPUK PARÇA";
            specLabel[sec].text = name + "\n<size=14><color=#" + ColorUtility.ToHtmlStringRGB(chosen ? TempoUITheme.GoldBright : TempoUITheme.Hex(0xBDB6CC)) + ">" + sub + "</color></size>";
        }
        if (!posesInitialized)
        {
            for (int sec = 0; sec < 3; sec++) { poseNow[sec] = poseTarget[sec]; sectorGroup[sec].alpha = contentGroup[sec].alpha = alphaTarget[sec]; if (sectorStone[sec] != null) sectorStone[sec].color = stoneTarget[sec]; }
            posesInitialized = true;
            ApplyPoses();
        }

        // cekirdek
        int floor = SkillXpCurve.XpForLevel(level), next = SkillXpCurve.NextLevelXp(level);
        xpRing.fillAmount = level >= SkillXpCurve.MaxLevel ? 1f : Mathf.Clamp01(next > floor ? (xp - floor) / (float)(next - floor) : 0f);
        levelText.text = level.ToString();
        pointsText.text = points > 0 ? points + " puan boşta" : "puan yok";
        pointsText.color = points > 0 ? TempoUITheme.TextBright : TempoUITheme.TextDim;
        emblem.color = TempoUITheme.WithAlpha(treeColor, 0.16f + 0.1f * stage);
        backHalo.color = TempoUITheme.WithAlpha(treeColor, StageHalo(stage) * 0.62f);
        // UI-03E: etkin olmayan formun damgasi adlarin ustune serilmez; durum cekirdekte ve muhrun altinda yazar (dugumler zaten soluktur).
        levelCaption.text = formSealed ? "MÜHÜRLÜ" : "SEVİYE";
        levelCaption.color = formSealed ? Color.Lerp(treeColor, Color.white, 0.35f) : TempoUITheme.Hex(0xC9C3D6);
        stageText.text = (formSealed ? "Mühürlü: bu formun ağacı etkin değil, perk'leri pasiftir" : StageName(stage)) + (level < SkillXpCurve.MaxLevel ? "  ·  " + (xp - floor) + " / " + (next - floor) + " XP" : string.Empty);
    }

    private static float StageHalo(int st)
    {
        switch (st) { case 0: return 0.20f; case 1: return 0.26f; case 2: return 0.33f; case 3: return 0.40f; default: return 0.50f; }
    }

    public static string StageName(int st)
    {
        switch (st)
        {
            case 0: return "KARANLIK MÜHÜR";
            case 1: return "DAMARLAR CANLANIYOR";
            case 2: return "ENERJİ BELİRGİN";
            case 3: return "USTALIĞA YAKLAŞIYOR";
            default: return "TAMAMLANMIŞ MÜHÜR";
        }
    }

    private VeinMode VeinFor(string id, List<string> path, string focus)
    {
        SealNodeState st = StateOf(id);
        if (path != null && (id == focus || path.Contains(id))) return VeinMode.Highlight;
        if (st == SealNodeState.Owned) return VeinMode.Owned;
        if (st == SealNodeState.Purchasable) return VeinMode.Purchasable;
        return VeinMode.Locked;
    }

    public static bool Passes(SealContext ctx, PerkDef d, SealNodeState st)
    {
        if (!SkillTreeUiText.Matches(d, ctx.query)) return false;
        if (ctx.AnyKindFilter && !ctx.kinds[(int)d.kind]) return false;
        switch (ctx.stateFilter)
        {
            case SealStateFilter.Owned: return st == SealNodeState.Owned;
            case SealStateFilter.Purchasable: return st == SealNodeState.Purchasable;
            case SealStateFilter.Locked:
                return st == SealNodeState.LockedBranch || st == SealNodeState.MissingPrerequisite || st == SealNodeState.InactiveForm || st == SealNodeState.NotEnoughPoints;
            case SealStateFilter.NotLive: return st == SealNodeState.NotLive;
            case SealStateFilter.Planned: return ctx.plan.Contains(d.id);
            case SealStateFilter.Favourite: return ctx.favourites.Contains(d.id);
            default: return true;
        }
    }

    /// <summary>Yakinlastirma degisince ad yazilarinin gorunurlugu (Buyuk/Ustalik her zaman, Temel/Yan yakindan ya da odakta).</summary>
    public void SetZoom(float z, SealContext ctx)
    {
        zoom = z;
        ApplyLabelAlpha(ctx);
    }

    private void ApplyLabelAlpha(SealContext ctx)
    {
        float small = Mathf.Clamp01((zoom - 0.72f) / 0.16f); // sigdirilmis gorunumde (~1,0) butun adlar okunur
        float big = Mathf.Clamp01((zoom - 0.45f) / 0.2f);
        for (int i = 0; i < Nodes.Count; i++)
        {
            PerkNodeView v = Nodes[i];
            bool focus = v.PerkId == ctx.selectedId || v.PerkId == ctx.hoverId;
            bool large = v.Def.kind == PerkKind.Buyuk || v.Def.kind == PerkKind.Ustalik;
            v.SetLabelAlpha(focus ? 1f : large ? big : small);
        }
    }

    // ───────────────────────── animasyon ─────────────────────────

    /// <summary>Kare basi (olceksiz zaman). Bellek ayirmaz.</summary>
    public void Tick(float t, float dt)
    {
        // Azaltilmis hareket: parcalar dogrudan yerine oturur; halka donusu, damar akisi ve nefes durur.
        bool still = UIFractureDirector.ReducedMotion;
        if (still) t = 0f;
        float k = still ? 1f : 1f - Mathf.Exp(-dt * 7f);
        bool moved = false;
        for (int s = 0; s < 3; s++)
        {
            SealFragmentPose a = poseNow[s], b = poseTarget[s];
            if (Mathf.Abs(a.dx - b.dx) > 1e-5f || Mathf.Abs(a.dy - b.dy) > 1e-5f || Mathf.Abs(a.rotationDeg - b.rotationDeg) > 1e-3f)
            {
                a.dx += (b.dx - a.dx) * k; a.dy += (b.dy - a.dy) * k; a.rotationDeg += (b.rotationDeg - a.rotationDeg) * k;
                poseNow[s] = a;
                moved = true;
            }
            contentGroup[s].alpha = sectorGroup[s].alpha += (alphaTarget[s] - sectorGroup[s].alpha) * k;
            if (flash[s] > 0f)
            {
                flash[s] = Mathf.Max(0f, flash[s] - dt * 1.6f);
                float f = flash[s];
                sectorArc[s].color = new Color(1f + f * 0.8f, 1f + f * 0.8f, 1f + f * 0.8f, 1f);
            }
            if (sectorStone[s] != null) sectorStone[s].color = Color.Lerp(sectorStone[s].color, stoneTarget[s], k);
        }
        if (moved) ApplyPoses();

        float speed = 0.25f + 0.12f * stage;
        coreVeins.Tick(t, speed);
        for (int s = 0; s < 3; s++) sectorVeins[s].Tick(t, speed);
        for (int i = 0; i < Nodes.Count; i++) Nodes[i].Tick(t, dt);

        if (stage >= 4)
        {
            completionRing.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -t * 6f);
            completionRing.color = TempoUITheme.WithAlpha(treeColor, 0.35f + 0.2f * Mathf.Sin(t * 1.4f));
        }
        else if (completionRing.color.a > 0f) completionRing.color = TempoUITheme.WithAlpha(treeColor, 0f);

        if (orbitRing != null) orbitRing.rectTransform.localRotation = Quaternion.Euler(0f, 0f, t * 1.6f);
        if (engraving != null) engraving.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -t * 0.9f);
        float breathe = stage >= 2 ? 0.04f * Mathf.Sin(t * (0.8f + 0.3f * stage)) : 0f;
        backHalo.rectTransform.localScale = new Vector3(1f + breathe, 1f + breathe, 1f);
    }

    private void ApplyPoses()
    {
        for (int s = 0; s < 3; s++)
        {
            sector[s].anchoredPosition = content[s].anchoredPosition = new Vector2(poseNow[s].dx, poseNow[s].dy) * R;
            sector[s].localRotation = content[s].localRotation = Quaternion.Euler(0f, 0f, poseNow[s].rotationDeg);
        }
    }

    // ───────────────────────── yardimcilar ─────────────────────────

    private static RectTransform NewRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = Vector2.zero;
        return rt;
    }

    private static Image Img(string name, Transform parent, Sprite sprite, float px)
    {
        RectTransform rt = NewRect(name, parent);
        rt.sizeDelta = new Vector2(px, px);
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = sprite;
        img.raycastTarget = false;
        return img;
    }

    private static TMP_Text Text(Transform parent, float size, TempoUITheme.FontRole role, Color c)
    {
        RectTransform rt = NewRect("Text", parent);
        var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        TempoUITheme.StyleText(t, role, c);
        t.fontSize = size;
        t.raycastTarget = false;
        t.richText = false;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.overflowMode = TextOverflowModes.Overflow;
        return t;
    }
}
