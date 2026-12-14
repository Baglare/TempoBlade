using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// UI-03B ortak 3B onizleme: onizlenecek modelin kaynagi. Onizleme (UIModelPreview) kamerayi, isigi, RenderTexture'i ve
/// temizligi yonetir; NE cizilecegini yalniz kaynak bilir. Nihai modeller gelince yalniz kaynak degisir:
/// <see cref="UIPreviewSources.HeroModelOverride"/> ve <see cref="UIPreviewSources.WeaponModelOverride"/> kancalari ya da yeni
/// bir IUIPreviewSource uygulamasi yeter; ekran kodu degismez.
/// </summary>
public interface IUIPreviewSource
{
    /// <summary>Ayni anahtar yeniden istenirse model yeniden kurulmaz.</summary>
    string Key { get; }

    /// <summary>Modeli parent altinda kurar (parent pasif olabilir). Model yoksa null; reason kullaniciya yazilir.</summary>
    GameObject Build(Transform parent, out string reason);

    /// <summary>Kurulan modelin "yukari" duzeltmesi ve yavas donus ekseni icin model turu.</summary>
    bool IsWeapon { get; }
}

public static class UIPreviewSources
{
    /// <summary>Nihai kahraman modeli kancasi: dolu ise canli sahnedeki kahraman yerine bu prefab kullanilir.</summary>
    public static Func<GameObject> HeroModelOverride;

    /// <summary>Nihai silah modeli kancasi: dolu ve null olmayan prefab donerse katalog yerine o kullanilir.</summary>
    public static Func<WeaponSO, GameObject> WeaponModelOverride;

    /// <summary>Kahraman (Edge) ve elindeki silah. weapon yalniz onizlemede takilir: gercek kusanma degismez.</summary>
    public static IUIPreviewSource Hero(WeaponSO weapon) => new HeroSource(weapon);

    /// <summary>Tek basina silah (Demirci): katalog gorseli, yoksa kahramanin eski kilici.</summary>
    public static IUIPreviewSource Weapon(WeaponSO weapon) => new WeaponSource(weapon);

    // ---------------------------------------------------------------- ortak temizlik

    /// <summary>
    /// Klon gercek oyunla bag kurmasin: gorunum disindaki betikler, isiklar, parcaciklar ve izler kaldirilir. Klon pasif ebeveyn
    /// altinda kuruldugu icin hicbir betigin Awake/OnEnable'i calismaz. Silah soketi ve silah gorseli kalir.
    /// </summary>
    internal static void Strip(GameObject root)
    {
        var all = root.GetComponentsInChildren<Component>(true);
        for (int i = all.Length - 1; i >= 0; i--)
        {
            Component c = all[i];
            if (c == null || c is Transform || c is Renderer || c is MeshFilter || c is Animator) continue;
            if (c is HeroWeaponSocket || c is WeaponVisual) continue;
            Object.DestroyImmediate(c);
        }
        Iso3DLayer.ApplyRecursively(root);
    }

    internal static Animator LiveHeroAnimator()
    {
        var driver = Object.FindAnyObjectByType<HeroAnimatorDriver>();
        if (driver != null && driver.animator != null) return driver.animator;
        PlayerCombat p = Object.FindAnyObjectByType<PlayerCombat>();
        return p != null ? p.GetComponentInChildren<Animator>(true) : null;
    }

    private sealed class HeroSource : IUIPreviewSource
    {
        private readonly WeaponSO weapon;
        public HeroSource(WeaponSO w) { weapon = w; }
        public string Key => "hero:" + (weapon != null ? WeaponKeyResolver.KeyOf(weapon) : "-") + ":" + HeroFormState.Current;
        public bool IsWeapon => false;

        public GameObject Build(Transform parent, out string reason)
        {
            reason = null;
            GameObject prefab = HeroModelOverride?.Invoke();
            GameObject source = prefab;
            if (source == null)
            {
                Animator live = LiveHeroAnimator();
                source = live != null ? live.gameObject : null;
            }
            if (source == null) { reason = "Kahraman modeli sahnede yok."; return null; }

            GameObject clone = Object.Instantiate(source, parent, false);
            clone.name = "PreviewHero";
            clone.transform.localPosition = Vector3.zero;
            clone.transform.localRotation = Quaternion.identity;
            clone.transform.localScale = prefab != null ? Vector3.one : source.transform.lossyScale;

            // Klonlanan silah ornekleri soket altinda sahipsiz kalir: once onlar silinir, sonra soket adaya gore yeniden kurulur.
            foreach (string s in new[] { HeroWeaponSocket.RightSocketName, HeroWeaponSocket.LeftSocketName })
            {
                Transform socket = HeroWeaponSocket.FindDeep(clone.transform, s);
                if (socket == null) continue;
                for (int i = socket.childCount - 1; i >= 0; i--) Object.DestroyImmediate(socket.GetChild(i).gameObject);
            }
            Strip(clone);
            Animator anim = clone.GetComponentInChildren<Animator>(true);
            if (anim != null)
            {
                anim.applyRootMotion = false;
                anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                anim.updateMode = AnimatorUpdateMode.UnscaledTime; // duraklatilmis menude de nefes alsin
            }
            HeroWeaponSocket socketComp = clone.GetComponentInChildren<HeroWeaponSocket>(true);
            if (socketComp == null && anim != null) socketComp = HeroWeaponSocket.EnsureFor(anim);
            if (socketComp != null)
            {
                socketComp.combat = null; // canli oyuncunun silahini izlemesin: yalniz onizleme silahi
                socketComp.Refresh(weapon);
            }
            return clone;
        }
    }

    private sealed class WeaponSource : IUIPreviewSource
    {
        private readonly WeaponSO weapon;
        public WeaponSource(WeaponSO w) { weapon = w; }
        public string Key => "weapon:" + (weapon != null ? WeaponKeyResolver.KeyOf(weapon) : "-");
        public bool IsWeapon => true;

        public GameObject Build(Transform parent, out string reason)
        {
            reason = null;
            if (weapon == null) { reason = "Silah seçilmedi."; return null; }
            var root = new GameObject("PreviewWeapon");
            root.transform.SetParent(parent, false);

            GameObject main = WeaponModelOverride?.Invoke(weapon), off = null;
            WeaponVisualCatalogSO catalog = WeaponVisualCatalogSO.Instance;
            WeaponVisualCatalogSO.Entry entry = main == null && catalog != null ? catalog.Find(weapon) : null;
            if (main == null && entry != null) { main = entry.mainPrefab; off = entry.offPrefab; }

            var parts = new List<GameObject>();
            if (main != null) parts.Add(Object.Instantiate(main, root.transform, false));
            if (off != null)
            {
                GameObject o = Object.Instantiate(off, root.transform, false);
                o.transform.localPosition = new Vector3(0.18f, 0f, 0f); // cift silah yan yana
                parts.Add(o);
            }
            if (parts.Count == 0)
            {
                // Katalogda gorsel yok: oyunda da elde gorunen eski kilic (Hero_Sword).
                Animator live = LiveHeroAnimator();
                Transform legacy = live != null ? HeroWeaponSocket.FindDeep(live.transform, HeroWeaponSocket.LegacySwordName) : null;
                if (legacy == null) { Object.DestroyImmediate(root); reason = "Bu silahın 3B görseli yok."; return null; }
                GameObject copy = Object.Instantiate(legacy.gameObject, root.transform, false);
                copy.transform.localPosition = Vector3.zero;
                copy.transform.localRotation = Quaternion.identity;
                copy.transform.localScale = legacy.lossyScale;
                copy.SetActive(true);
                parts.Add(copy);
                reason = "Katalog görseli yok: oyundaki eski kılıç gösteriliyor.";
            }
            Strip(root);
            return root;
        }
    }
}
