using System;
using System.Collections.Generic;

// Skill tree arayuzunun saf mantigi (F5c): Kirik Muhur yerlesimi, rune tohumu, dugum durumu, arama katlamasi, davranis denetimi.
public static partial class Program
{
    private static void SealUiGroups()
    {
        Group("F5c-1 Muhur yerlesimi", SealLayoutChecks);
        Group("F5c-2 Rune tohumu", SealGlyphChecks);
        Group("F5c-3 Dugum durumu ve davranis denetimi", SealStateChecks);
        Group("F5c-4 Arama ve kalici liste", SealTextChecks);
    }

    private static void SealLayoutChecks()
    {
        foreach (string tree in SkillTreeIds.AllTrees)
        {
            List<SealNodePlacement> nodes = SealLayout.Build(tree);
            Eq(tree + ": 29 dugum yerlesti", 29, nodes.Count);

            bool sectorOk = true, finite = true, inside = true;
            HashSet<string> ids = new HashSet<string>();
            for (int i = 0; i < nodes.Count; i++)
            {
                PerkDef d = PerkCatalog.Get(nodes[i].perkId);
                ids.Add(nodes[i].perkId);
                int expect = d.spec == null ? -1 : SkillTreeIds.SpecIndex(d.spec);
                if (nodes[i].sector != expect) sectorOk = false;
                if (float.IsNaN(nodes[i].x) || float.IsNaN(nodes[i].y)) finite = false;
                float r = (float)Math.Sqrt(nodes[i].x * nodes[i].x + nodes[i].y * nodes[i].y) + nodes[i].size * 0.5f;
                if (r > SealLayout.Extent) inside = false;
                // sektor dugumu kendi sektorunun aci araligi icinde
                if (nodes[i].sector >= 0)
                {
                    double a = Math.Atan2(nodes[i].y, nodes[i].x) * 180.0 / Math.PI;
                    double diff = Math.Abs(((a - SealLayout.SectorCenterDeg(nodes[i].sector)) % 360.0 + 540.0) % 360.0 - 180.0);
                    if (diff > SealLayout.SectorHalfSpan) sectorOk = false;
                }
            }
            Check(tree + ": sektor atamasi uzmanlasmayla ayni ve aci araliginda", sectorOk);
            Check(tree + ": koordinatlar sonlu", finite);
            Check(tree + ": tum dugumler sigdirma siniri icinde", inside);
            Eq(tree + ": dugum kimlikleri benzersiz", 29, ids.Count);

            Check(tree + ": varsayilan yakinlastirmada dugumler cakismaz", MinGap(nodes, false) > 0f, "en dar bosluk " + MinGap(nodes, false));
            Check(tree + ": uc parca kopukken de cakisma yok", MinGap(nodes, true) > 0f, "en dar bosluk " + MinGap(nodes, true));

            // damarlar: Buyuk 2-4 ve Ustalik onceki halkaya bagli
            bool chainOk = true;
            foreach (SealNodePlacement n in nodes)
            {
                PerkDef d = PerkCatalog.Get(n.perkId);
                if (d.kind == PerkKind.Buyuk && d.order > 0)
                {
                    PerkDef p = PerkCatalog.Get(n.parentId);
                    if (p == null || p.kind != PerkKind.Buyuk || p.spec != d.spec || p.order != d.order - 1) chainOk = false;
                }
                if (d.kind == PerkKind.Ustalik)
                {
                    PerkDef p = PerkCatalog.Get(n.parentId);
                    if (p == null || p.kind != PerkKind.Buyuk || p.order != 3 || p.spec != d.spec) chainOk = false;
                }
                if ((d.kind == PerkKind.Temel || d.kind == PerkKind.Yan) && n.parentId != null) chainOk = false;
                if (n.veinDistance <= 0f) chainOk = false;
            }
            Check(tree + ": damar zinciri katalog sirasini izler", chainOk);
        }

        SealFragmentPose none = SealLayout.FragmentPose(0, false);
        Check("aktif sektorun pozu sifir", none.dx == 0f && none.dy == 0f && none.rotationDeg == 0f);
        SealFragmentPose top = SealLayout.FragmentPose(0, true);
        Check("kopmus ust parca disa (yukari) itilir", top.dy > 0.05f && Math.Abs(top.dx) < 1e-4f && top.rotationDeg != 0f);

        Eq("asama 0 (sv 5)", 0, SealLayout.Stage(5));
        Eq("asama 1 (sv 6)", 1, SealLayout.Stage(6));
        Eq("asama 2 (sv 13)", 2, SealLayout.Stage(13));
        Eq("asama 3 (sv 24)", 3, SealLayout.Stage(24));
        Eq("asama 4 (sv 25)", 4, SealLayout.Stage(25));

        Eq("Temel'in on kosul yolu bos", 0, SealLayout.PrerequisitePath("D01").Count);
        Eq("Yan'in on kosul yolu bos", 0, SealLayout.PrerequisitePath("D11").Count);
        List<string> b3 = SealLayout.PrerequisitePath("D08");
        Check("3. Buyuk yolu: 5 Temel + D06 + D07", b3.Count == 7 && b3.Contains("D06") && b3.Contains("D07") && !b3.Contains("D08"));
        List<string> u = SealLayout.PrerequisitePath("D10");
        Check("Ustalik yolu 4 Buyuk icerir", u.Contains("D06") && u.Contains("D09") && !u.Contains("D14"));
    }

    private static float MinGap(List<SealNodePlacement> nodes, bool broken)
    {
        float best = float.MaxValue;
        for (int i = 0; i < nodes.Count; i++)
            for (int j = i + 1; j < nodes.Count; j++)
            {
                float ax, ay, bx, by;
                Pose(nodes[i], broken, out ax, out ay);
                Pose(nodes[j], broken, out bx, out by);
                float d = (float)Math.Sqrt((ax - bx) * (ax - bx) + (ay - by) * (ay - by)) - (nodes[i].size + nodes[j].size) * 0.5f;
                if (d < best) best = d;
            }
        return best;
    }

    private static void Pose(SealNodePlacement n, bool broken, out float x, out float y)
    {
        if (n.sector < 0) { x = n.x; y = n.y; return; }
        SealLayout.ApplyPose(SealLayout.FragmentPose(n.sector, broken), n.x, n.y, out x, out y);
    }

    private static void SealGlyphChecks()
    {
        HashSet<string> sigs = new HashSet<string>();
        bool stable = true, bounds = true, sizes = true;
        foreach (PerkDef p in PerkCatalog.All)
        {
            string a = PerkGlyphSeed.Signature(p.id), b = PerkGlyphSeed.Signature(p.id);
            if (a != b) stable = false;
            sigs.Add(p.tree + "|" + a);
            List<PerkRuneStroke> s = PerkGlyphSeed.Strokes(p.id);
            if (s.Count < 3) sizes = false;
            foreach (PerkRuneStroke st in s)
            {
                if (st.ax < 0 || st.ay < 0 || st.bx < 0 || st.by < 0 || st.ax > 4 || st.ay > 4 || st.bx > 4 || st.by > 4) bounds = false;
                if (st.ax == st.bx && st.ay == st.by) bounds = false;
            }
            int notch = PerkGlyphSeed.Notches(p.id);
            if (notch < 5 || notch > 11) bounds = false;
        }
        Check("rune deseni kimlikten kararli", stable);
        Check("rune cizgileri kafes icinde ve sifir uzunluksuz", bounds);
        Check("her rune en az 3 cizgi", sizes);
        Eq("174 perk'in rune imzasi birbirinden farkli", 174, sigs.Count);

        bool mirrored = true;
        foreach (PerkDef p in PerkCatalog.ForTree(SkillTreeIds.Human))
        {
            List<PerkRuneStroke> s = PerkGlyphSeed.Strokes(p.id);
            foreach (PerkRuneStroke st in s)
            {
                bool found = false;
                foreach (PerkRuneStroke o in s)
                    if ((o.ax == 4 - st.ax && o.ay == st.ay && o.bx == 4 - st.bx && o.by == st.by) ||
                        (o.bx == 4 - st.ax && o.by == st.ay && o.ax == 4 - st.bx && o.ay == st.by)) found = true;
                if (!found) mirrored = false;
            }
        }
        Check("Insan runeleri yatay simetrik (duzenli onarim)", mirrored);
    }

    private static void SealStateChecks()
    {
        SkillTreeRules live = new SkillTreeRules { behaviourCheck = PerkRegistry.Has };
        SkillTreeSaveState s = SkState(25);

        Eq("davranis denetimi: kayitli Temel alinabilir", UnlockReason.Ok, live.CanUnlock(s, "D01", SkillFormKind.None, true));
        Eq("davranis denetimi: kaydi olmayan Yan reddedilir", UnlockReason.NotImplemented, live.CanUnlock(s, "D28", SkillFormKind.None, true));
        WithUnimplemented(new[] { "D06" }, () =>
            Eq("davranis denetimi: implemented=false Buyuk reddedilir", UnlockReason.NotImplemented, live.CanUnlock(s, "D06", SkillFormKind.None, true)));
        Check("IsLive: D01 evet, D28 hayir", live.IsLive(PerkCatalog.Get("D01")) && !live.IsLive(PerkCatalog.Get("D28")));
        SkillTreeRules legacy = new SkillTreeRules();
        Eq("denetim yokken Yan eskisi gibi alinabilir", UnlockReason.Ok, legacy.CanUnlock(s, "D28", SkillFormKind.None, true));
        SkillTreeRules loose = new SkillTreeRules { behaviourCheck = PerkRegistry.Has, ignoreImplementedFlag = true };
        Eq("ignoreImplementedFlag denetimi de atlar", UnlockReason.Ok, loose.CanUnlock(s, "D28", SkillFormKind.None, true));
        PlanResult plan = live.Simulate(s, new[] { "D01", "D28" }, SkillFormKind.None, false);
        Check("plan: etkin olmayan perk NotImplemented ile engellenir", !plan.ok && plan.blocked.Count == 1 && plan.blocked[0].perkId == "D28"
            && plan.blocked[0].reason == UnlockReason.NotImplemented);

        Eq("durum: alinabilir Temel", SealNodeState.Purchasable, SkillTreeUiText.Resolve(live, s, PerkCatalog.Get("D01"), SkillFormKind.None));
        Eq("durum: etkin olmayan Yan", SealNodeState.NotLive, SkillTreeUiText.Resolve(live, s, PerkCatalog.Get("D28"), SkillFormKind.None));
        Eq("durum: ihmal bayragiyla Buyuk on kosullu", SealNodeState.MissingPrerequisite, SkillTreeUiText.Resolve(loose, s, PerkCatalog.Get("D07"), SkillFormKind.None));
        Eq("durum: diger form pasif", SealNodeState.InactiveForm, SkillTreeUiText.Resolve(live, s, PerkCatalog.Get("I01"), SkillFormKind.Human));
        Eq("durum: form secilmediyse form agaci pasif", SealNodeState.InactiveForm, SkillTreeUiText.Resolve(live, s, PerkCatalog.Get("H01"), SkillFormKind.None));

        live.Unlock(s, "D01", SkillFormKind.None, true);
        Eq("durum: alinmis", SealNodeState.Owned, SkillTreeUiText.Resolve(live, s, PerkCatalog.Get("D01"), SkillFormKind.None));

        s.Book("dash").activeSpecId = SkillTreeIds.DashAkinci;
        Eq("durum: secilmemis dalin Buyuk'u kilitli dal", SealNodeState.LockedBranch, SkillTreeUiText.Resolve(live, s, PerkCatalog.Get("D06"), SkillFormKind.None));
        Eq("durum: secilmemis dalin Yan'i kilitli dal degil", SealNodeState.NotLive, SkillTreeUiText.Resolve(live, s, PerkCatalog.Get("D28"), SkillFormKind.None));

        SkillTreeSaveState poor = SkState(0);
        Eq("durum: puan yok", SealNodeState.NotEnoughPoints, SkillTreeUiText.Resolve(live, poor, PerkCatalog.Get("D02"), SkillFormKind.None));

        bool labels = true;
        foreach (SealNodeState st in Enum.GetValues(typeof(SealNodeState)))
            if (string.IsNullOrEmpty(SkillTreeUiText.StateLabel(st))) labels = false;
        Check("her durumun Turkce etiketi var", labels);
        Check("tetikleme ozeti: D04 olayla", SkillTreeUiText.TriggerLine("D04").Contains("Olayla"));
        Check("tetikleme ozeti: D01 surekli pasif", SkillTreeUiText.TriggerLine("D01").Contains("Sürekli"));
        Eq("tetikleme ozeti: kaydi olmayan bos", "", SkillTreeUiText.TriggerLine("D28"));
    }

    private static void SealTextChecks()
    {
        Eq("katlama: Duellocu", "duellocu", SkillTreeUiText.Fold("Düellocu"));
        Eq("katlama: noktali/noktasiz i", "iblis isik", SkillTreeUiText.Fold("İblis Işık"));
        string q = SkillTreeUiText.Fold("suret");
        int hits = 0;
        foreach (PerkDef p in PerkCatalog.ForTree("dash")) if (SkillTreeUiText.Matches(p, q)) hits++;
        Check("arama 'suret' Dash'te birden cok perk bulur", hits >= 3, "isabet " + hits);
        Check("arama uzmanlasma adiyla eslesir", SkillTreeUiText.Matches(PerkCatalog.Get("D06"), SkillTreeUiText.Fold("hayalet")));
        Check("bos arama her seyi eslestirir", SkillTreeUiText.Matches(PerkCatalog.Get("D06"), ""));
        Check("ilgisiz arama eslesmez", !SkillTreeUiText.Matches(PerkCatalog.Get("D01"), SkillTreeUiText.Fold("zzqx")));

        string enc = SkillTreeUiText.EncodeIds(new[] { "D01", "XX9", "D01", "P05" });
        Eq("kodlama bilinmeyeni ve yineleneni atar", "D01,P05", enc);
        List<string> dec = SkillTreeUiText.DecodeIds("D01, P05,,bozuk,D01");
        Check("cozme temiz liste verir", dec.Count == 2 && dec[0] == "D01" && dec[1] == "P05");
        Eq("bos metin bos liste", 0, SkillTreeUiText.DecodeIds(null).Count);
    }
}
