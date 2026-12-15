using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

/// <summary>
/// UI-03E kabul ekleri (UI03BScenario icinden cagrilir): P26–P32 kimlik eslesmeleri, alti Perk Agaci'nin ad yerlesimi,
/// tuccarin katman ve hareket denetimi ile kisa kare dizisi, gercek satin alma ve kusanma, HUD yetenek yuvasi.
/// </summary>
public static partial class AstralGameplayPlaytest
{
    private static List<WeaponSO> AllWeapons()
    {
        var list = new List<WeaponSO>();
        WeaponDatabase db = UIAcceptanceKit.Weapons();
        if (db != null) list.AddRange(db.weapons);
        ParentWeaponSetSO parents = Resources.Load<ParentWeaponSetSO>("Bosses/ParentWeapons");
        if (parents != null) foreach (var e in parents.entries) { list.Add(e.given); list.Add(e.taken); }
        return list.Where(w => w != null).Distinct().ToList();
    }

    /// <summary>Her kimlik kendi sanatina mi bagli (dosya adi = kalici kimlik).</summary>
    private static void ArtMapping()
    {
        List<WeaponSO> weapons = AllWeapons();
        var bad = new StringBuilder();
        foreach (WeaponSO w in weapons)
        {
            Sprite thumb = UIModelPreview.WeaponThumbnail(w);
            if (w.icon == null || w.icon.name != w.weaponId || thumb != w.icon) bad.Append(w.weaponId).Append(" ikon; ");
            if (w.iconEmission == null || w.iconEmission.name != w.weaponId + "_emission") bad.Append(w.weaponId).Append(" emisyon; ");
        }
        int distinct = weapons.Select(w => w.weaponId).Distinct().Count(), icons = weapons.Select(w => w.icon).Distinct().Count();
        Check("ui:silahIkonu16", bad.Length == 0 && weapons.Count == 16 && distinct == 16 && icons == 16, weapons.Count + " silah, " + icons + " ayri ikon. " + bad);

        int art = 0, glyph = 0;
        bad.Clear();
        foreach (string tree in SkillTreeIds.AllTrees)
            foreach (PerkDef d in PerkCatalog.ForTree(tree))
            {
                bool has = PerkGlyphFactory.HasIllustration(d.id), want = d.kind == PerkKind.Temel || d.kind == PerkKind.Ustalik;
                if (has) art++; else glyph++;
                if (has != want || (has && PerkGlyphFactory.Rune(d.id).name != d.id)) bad.Append(d.id).Append("; ");
            }
        Check("ui:perkIkonu48", bad.Length == 0 && art == 48 && glyph == 126, art + " ikon, " + glyph + " glif. " + bad);

        bad.Clear();
        int specs = 0;
        foreach (string tree in SkillTreeIds.AllTrees)
            foreach (string s in SkillTreeIds.SpecsOf(tree))
                if (SpecializationArt.Has(s)) specs++; else bad.Append(s).Append("; ");
        Check("ui:uzmanlasma18", specs == 18, specs + " dal. " + bad);

        bad.Clear();
        int kits = 0;
        foreach (string k in WeaponKitCatalog.AllKitIds)
        {
            Sprite s = OlcuNabizHUD.WeaponAbilityIcon(k);
            if (s != null && s.name == k) kits++; else bad.Append(k).Append("; ");
        }
        int routed = weapons.Count(w => OlcuNabizHUD.WeaponAbilityIcon(WeaponKitCatalog.KitIdForWeapon(w.weaponId)) != null);
        Check("ui:yetenekIkonu14", kits == 14 && routed == 16, kits + " kit, " + routed + " silah bagli. " + bad);

        int layers = 0;
        foreach (string s in new[] { "seals", "tree", "forge", "shop" })
            foreach (string l in new[] { "_back", "_mid", "_mist" }) if (UIScreenArt.Has("p28_" + s + l)) layers++;
        Check("ui:atmosfer12", layers == 12 && Shader.Find(SpecializationArt.ShaderName) != null, layers + " katman");
    }

    private static IEnumerator SixTrees(Component panel)
    {
        for (int i = 0; i < SkillTreeIds.AllTrees.Length; i++)
        {
            string id = SkillTreeIds.AllTrees[i];
            SkillTreePanel.ShowSeal(i);
            yield return Seconds(0.5);
            SkillTreePanel t = SkillTreePanel.Current;
            if (t == null) { Check("ui:agac:" + id, false, "panel yok"); continue; }
            // Temel secili: sanat yok. Ustalik secili: kendi dalinin sanati.
            t.ProbeFocus(PerkCatalog.Select(id, PerkKind.Temel)[0].id);
            yield return null;
            bool hidden = t.ProbeCardArt == null;
            float plain = t.ProbeCardBodyHeight;
            PerkDef mastery = PerkCatalog.Select(id, PerkKind.Ustalik, SkillTreeIds.SpecsOf(id)[i % 3])[0];
            t.ProbeFocus(mastery.id);
            yield return null;
            Check("ui:dalSanati:" + id, hidden && t.ProbeCardArt == mastery.spec, "Temel: " + (hidden ? "yok" : "var") + ", " + mastery.id + ": " + t.ProbeCardArt
                + ", metin alani " + plain.ToString("F0") + " / " + t.ProbeCardBodyHeight.ToString("F0"));
            string clash = t.ProbeLabelConflicts();
            Check("ui:adlar:" + id, clash.Length == 0, clash);
            string cut = t.ProbeLabelsCovered();
            Check("ui:adKesilmez:" + id, cut.Length == 0, cut);
            if (id == SkillTreeIds.Demon)
            {
                // Denetim gercekten gorur mu: "Avin Hafizasi"ndaki eski kusur gecici kurulunca yakalanmali, sonra iz kalmamali.
                string seen = t.ProbeCoverControl("I20");
                Check("ui:adKesilmeDuyarli", seen.Contains("Avın Hafızası") && t.ProbeLabelsCovered().Length == 0, seen);
            }
            yield return UiPanel(panel, "05_" + (i + 1) + "_agac_" + id);
            if (i == 0)
            {
                t.ProbeCompare(true);
                yield return null;
                Check("ui:dalKarsilastirma", t.ProbeCompareArtCount() == 2, t.ProbeCompareArtCount() + " sanat");
                yield return UiPanel(panel, "05_7_dal_karsilastirma");
                t.ProbeCompare(false);
            }
        }
        // Dal secilince parca yerine oturur: adlar o pozda da temiz kalmali.
        bool set = DevCharacterOps.SetSpec(SkillTreeIds.Parry, SkillTreeIds.ParryAyna, out string why);
        SkillTreePanel.ShowSeal(1);
        yield return Seconds(1.2);
        SkillTreePanel p = SkillTreePanel.Current;
        string joined = p != null ? p.ProbeLabelConflicts() : "panel yok";
        Check("ui:adlar:secili", set && joined.Length == 0, why + " " + joined);
        string joinedCut = p != null ? p.ProbeLabelsCovered() : "panel yok";
        Check("ui:adKesilmez:secili", joinedCut.Length == 0, joinedCut);
        yield return UiPanel(panel, "05_8_agac_parry_dal_secili");
    }

    /// <summary>Tuccar: katmanlar ortak kadrajda mi, nefes ve goz kirpma gercekten oynuyor mu; hareket karelere yazilir.</summary>
    private static IEnumerator MerchantAlive(ShopUI shop)
    {
        AtelierMerchant m = shop != null ? shop.GetComponentInChildren<AtelierMerchant>(true) : null;
        Check("ui:tuccarKatmanlari", m != null && m.LayerCount == 6 && m.Forearm != null, m != null ? m.LayerCount + " katman" : "yok");
        if (m == null) yield break;
        float seam = m.SeamError(), scale = Mathf.Max(0.01f, m.transform.lossyScale.x);
        Check("ui:tuccarBirlesimi", seam / scale < 3f, "en buyuk kadraj farki " + (seam / scale).ToString("F2") + " birim");

        Canvas canvas = shop.GetComponentInParent<Canvas>(true).rootCanvas;
        RenderMode mode = canvas.renderMode;
        var cam = new GameObject("MerchantCamera").AddComponent<Camera>();
        cam.transform.position = new Vector3(0f, 5000f, 0f);
        cam.orthographic = true; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black;
        var rt = new RenderTexture(1600, 900, 24);
        cam.targetTexture = rt;
        canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = cam; canvas.planeDistance = 5f;
        yield return null;
        string dir = Path.Combine(AssetStudioCapture.ProjectRoot, uiShots + "/tuccar");
        Directory.CreateDirectory(dir);
        var tex = new Texture2D(660, 560, TextureFormat.RGB24, false);
        var times = new StringBuilder();
        float start = Time.unscaledTime, next = start, lo = 9f, hi = 0f, angLo = 9f, angHi = -9f;
        int blinks = m.Blinks, closedFrames = 0, n = 0;
        while (Time.unscaledTime - start < 7.5f)
        {
            lo = Mathf.Min(lo, m.Breath); hi = Mathf.Max(hi, m.Breath);
            angLo = Mathf.Min(angLo, m.HeadAngle); angHi = Mathf.Max(angHi, m.HeadAngle);
            if (Time.unscaledTime >= next)
            {
                next = Time.unscaledTime + 1f / 18f;
                RenderTexture prev = RenderTexture.active;
                cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(20f, 260f, 660f, 560f), 0, 0);
                RenderTexture.active = prev;
                if (m.EyesClosed) closedFrames++;
                File.WriteAllBytes(Path.Combine(dir, n.ToString("D3") + ".jpg"), tex.EncodeToJPG(92));
                times.Append((Time.unscaledTime - start).ToString("F3", System.Globalization.CultureInfo.InvariantCulture)).Append('\n');
                n++;
            }
            yield return null;
        }
        File.WriteAllText(Path.Combine(dir, "zaman.txt"), times.ToString());
        canvas.renderMode = mode; canvas.worldCamera = null;
        cam.targetTexture = null;
        Object.Destroy(cam.gameObject); Object.Destroy(rt); Object.Destroy(tex);
        yield return null;
        Check("ui:tuccarNefes", hi - lo > 0.003f && hi <= 1.0065f && angHi - angLo < 1.2f, "olcek " + lo.ToString("F4") + "–" + hi.ToString("F4") + ", bas " + angLo.ToString("F2") + "–" + angHi.ToString("F2") + " derece");
        Check("ui:tuccarGozKirpma", m.Blinks > blinks && closedFrames > 0, (m.Blinks - blinks) + " kirpma, " + closedFrames + "/" + n + " kare kapali");
        UIAtmosphereDrift drift = shop.GetComponentInChildren<UIAtmosphereDrift>(true);
        if (drift == null) drift = canvas.GetComponentInChildren<UIAtmosphereDrift>(true);
        Check("ui:sisHareketi", drift != null && Mathf.Abs(drift.MistOffset) <= 26.1f, drift != null ? drift.MistOffset.ToString("F1") : "yok");
    }

    /// <summary>Gercek Deal yolu: once bir malzeme, sonra bir silah; altin ve sahiplik servislerden okunur.</summary>
    private static IEnumerator ShopPurchases(ShopUI shop)
    {
        foreach (ShopOfferKind kind in new[] { ShopOfferKind.Item, ShopOfferKind.Weapon })
        {
            int gold = ProgressionResourceWalletService.GetPersistentAmount(ProgressionResourceType.Gold);
            ShopOffer o = ShopDayService.GetOffers().FirstOrDefault(x => x.kind == kind && !x.SoldOut && x.unitPrice <= gold);
            if (o == null) { Check("ui:satinAl:" + kind, false, "teklif yok"); continue; }
            int count = kind == ShopOfferKind.Item ? InventoryService.GetCount(o.itemId) : 0;
            WeaponSO w = kind == ShopOfferKind.Weapon ? ShopDayService.FindWeapon(o.weaponName) : null;
            shop.PickOffer(o.slotId);
            int price = o.unitPrice;
            shop.Deal();
            yield return null;
            int paid = gold - ProgressionResourceWalletService.GetPersistentAmount(ProgressionResourceType.Gold);
            bool got = kind == ShopOfferKind.Item ? InventoryService.GetCount(o.itemId) == count + 1 : SaveManager.Instance.data.OwnsWeapon(WeaponKeyResolver.KeyOf(w));
            Check("ui:satinAl:" + kind, got && paid == price, (w != null ? w.weaponId : o.itemId) + ", odenen " + paid + " / " + price);
        }
    }

    private static IEnumerator EquipAndBack(StatsPanel s, WeaponSO before)
    {
        WeaponSO candidate = s != null ? s.Ghost : null;
        if (candidate == null) { Check("ui:kusanma", false, "aday yok"); yield break; }
        s.EquipGhost();
        yield return null;
        bool worn = Player().currentWeapon == candidate;
        s.ShowGhost(before);
        s.EquipGhost();
        yield return null;
        Check("ui:kusanma", worn && Player().currentWeapon == before, candidate.weaponId + " ve geri " + (before != null ? before.weaponId : "-"));
    }

    /// <summary>Yetenek yuvasi: ikon etkin kitin mi; ad, yuva ve sure yazisi ust uste biniyor mu (ekran pikseli).</summary>
    private static void AbilitySlot(string at)
    {
        bool on = OlcuNabizHUD.ProbeAbility(out string kit, out string sprite, out Rect socket, out Rect name, out Rect time, out Rect icon);
        WeaponSO w = Player() != null ? Player().currentWeapon : null;
        string want = w != null ? WeaponKitCatalog.KitIdForWeapon(w.weaponId) : null;
        bool clear = name.yMin >= socket.yMax - 1f && time.yMax <= socket.yMin + 1f && !name.Overlaps(icon) && !time.Overlaps(icon);
        bool centred = Vector2.Distance(socket.center, icon.center) < 2f;
        Check("ui:yetenekYuvasi:" + at, on && kit == want && sprite == want && clear && centred,
            (w != null ? w.weaponId : "-") + " / " + kit + " / " + sprite + ", ayrik " + clear + ", merkez " + centred + ", yuva " + socket);
    }
}
