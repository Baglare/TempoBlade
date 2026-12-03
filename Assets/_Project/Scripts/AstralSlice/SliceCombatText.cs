using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Dilimde dovus yazilarinin sunumu (yalniz AstralSlice.Active). Bilgi kaybolmaz:
/// - ayni yerde art arda gelen hasar sayilari tek sayida TOPLANIR,
/// - ayni yazi kisa arada tekrar ederse "x2", "x3" olur,
/// - farkli yazilar silinmez; karakterin ustunde bos bir yuvaya dizilir, ust uste binmez ve bedeni ortmez.
/// Oynanis degerlerine dokunmaz. Cagiran: DamagePopupManager.
/// </summary>
public static class SliceCombatText
{
    private const float MergeSeconds = 0.45f;
    private const float DamageMergeRadius = 0.45f;
    private const float TextMergeSeconds = 1.2f; // ayni yazi pes pese gelirse tek satirda "xN"
    private const float FontScale = 0.5f;
    private const float TextMergeRadius = 1.6f;
    private const float SlotSeconds = 0.8f;
    private const float HeadClearance = 1.9f;
    private const int MaxSlots = 18;

    private sealed class Entry
    {
        public DamagePopup popup;
        public Vector2 source;
        public Vector2 placed;
        public float at;
        public string text; // null: hasar sayisi
        public int damage;
        public int loss; // "-15" turu yazilarin toplami; degilse 0
        public bool critical;
        public int count;
        public Color color;
        public float size;
    }

    private static readonly List<Entry> entries = new List<Entry>(32);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => entries.Clear();

    /// <summary>Hasar var olan sayiya eklendiyse true (yeni popup gerekmez).</summary>
    public static bool TryMergeDamage(Vector3 position, int damage, bool critical)
    {
        Entry e = FindRecent(position, null, DamageMergeRadius, critical);
        if (e == null) return false;
        e.damage += damage;
        e.at = Time.time;
        e.popup.Setup(e.damage, e.critical);
        Shrink(e.popup);
        return true;
    }

    public static bool TryMergeText(Vector3 position, string text, Color color)
    {
        // "-15" ile "-24" ayni anda iki ayri yazi olmaz: ayni renkteki eksi sayilar tek toplamda birlesir.
        if (TryLoss(text, out int loss))
        {
            Prune();
            for (int i = entries.Count - 1; i >= 0; i--)
            {
                Entry l = entries[i];
                if (l.loss <= 0 || l.color != color || Time.time - l.at > MergeSeconds
                    || Vector2.Distance(l.source, position) > TextMergeRadius) continue;
                l.loss += loss;
                l.at = Time.time;
                l.popup.Setup("-" + l.loss, color, l.size);
                Shrink(l.popup);
                return true;
            }
            return false;
        }
        Entry e = FindRecent(position, text, TextMergeRadius, false);
        if (e == null) return false;
        e.count++;
        e.at = Time.time;
        e.popup.Relabel(text + " x" + e.count); // duyurunun gorunusu (font, boy) korunur
        return true;
    }

    private static bool TryLoss(string text, out int loss)
    {
        loss = 0;
        return text != null && text.Length > 1 && text[0] == '-' && int.TryParse(text.Substring(1), out loss) && loss > 0;
    }

    /// <summary>Setup'tan sonra cagrilir (Setup boyutu her seferinde sifirlar).</summary>
    public static void Shrink(DamagePopup popup)
    {
        var label = popup != null ? popup.GetComponent<TMPro.TextMeshPro>() : null;
        if (label != null) label.fontSize *= FontScale;
    }

    /// <summary>Karakterin ustunde, yakin zamanda kullanilmamis en yakin yuva.</summary>
    public static Vector3 Place(Vector3 source)
    {
        Prune();
        for (int slot = 0; slot < MaxSlots; slot++)
        {
            Vector2 candidate = Slot(source, slot);
            if (!Occupied(candidate) && !CoversBody(candidate)) return new Vector3(candidate.x, candidate.y, source.z);
        }
        for (int slot = 0; slot < MaxSlots; slot++)
        {
            Vector2 candidate = Slot(source, slot);
            if (!Occupied(candidate)) return new Vector3(candidate.x, candidate.y, source.z);
        }
        Vector2 last = Slot(source, MaxSlots - 1);
        return new Vector3(last.x, last.y, source.z);
    }

    // Uc sutun (orta, sol, sag), sonra bir satir yukari.
    private static Vector2 Slot(Vector3 source, int slot)
    {
        int column = slot % 3;
        float x = column == 0 ? 0f : column == 1 ? -1.5f : 1.5f;
        return new Vector2(source.x + x, source.y + HeadClearance + (slot / 3) * 0.55f);
    }

    // Yazi yaklasik 0,6 birim yukselir; o yol boyunca bir dusman govdesinin ustune binmesin.
    private static bool CoversBody(Vector2 candidate)
    {
        IReadOnlyList<EnemyBase> enemies = EnemyBase.ActiveEnemies;
        for (int i = 0; i < enemies.Count; i++)
        {
            if (enemies[i] == null) continue;
            Vector2 p = enemies[i].transform.position;
            if (Mathf.Abs(p.x - candidate.x) < 0.9f && candidate.y + 0.8f > p.y && candidate.y - 0.2f < p.y + 1.6f) return true;
        }
        return false;
    }

    private static bool Occupied(Vector2 candidate)
    {
        for (int i = 0; i < entries.Count; i++)
        {
            Entry e = entries[i];
            if (Time.time - e.at > SlotSeconds) continue;
            if (Mathf.Abs(e.placed.x - candidate.x) < 1.3f && Mathf.Abs(e.placed.y - candidate.y) < 0.5f) return true;
        }
        return false;
    }

    public static void TrackDamage(DamagePopup popup, Vector3 source, Vector3 placed, int damage, bool critical)
    {
        entries.Add(new Entry { popup = popup, source = source, placed = placed, at = Time.time, damage = damage, critical = critical, count = 1 });
    }

    public static void TrackText(DamagePopup popup, Vector3 source, Vector3 placed, string text, Color color, float size)
    {
        TryLoss(text, out int loss);
        entries.Add(new Entry { popup = popup, source = source, placed = placed, at = Time.time, text = text, loss = loss, color = color, size = size, count = 1 });
    }

    /// <summary>Popup havuza dondu: baska bir yazi icin kullanilacak, artik birlestirme hedefi olamaz.</summary>
    public static void Release(DamagePopup popup)
    {
        for (int i = entries.Count - 1; i >= 0; i--)
            if (entries[i].popup == popup) entries.RemoveAt(i);
    }

    private static Entry FindRecent(Vector3 position, string text, float radius, bool critical)
    {
        Prune();
        for (int i = entries.Count - 1; i >= 0; i--)
        {
            Entry e = entries[i];
            if (e.text != text || (text == null && e.critical != critical)) continue;
            if (Time.time - e.at > (text == null ? MergeSeconds : TextMergeSeconds)) continue;
            if (Vector2.Distance(e.source, position) <= radius) return e;
        }
        return null;
    }

    private static void Prune()
    {
        for (int i = entries.Count - 1; i >= 0; i--)
            if (entries[i].popup == null) entries.RemoveAt(i);
    }
}
