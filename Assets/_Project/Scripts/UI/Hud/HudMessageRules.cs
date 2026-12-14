using System.Collections.Generic;

/// <summary>Savas HUD'u ust bilgi sinifi; kucuk deger = yuksek oncelik (UI-03).</summary>
public enum HudMessageKind { Warning = 0, Reward = 1, Tutorial = 2 }

/// <summary>
/// Savas HUD'u mesaj onceligi (UI-03, saf C#). Ayni anda yalniz bir ust mesaj gorunur: Uyari &gt; Odul &gt; Ogretici.
/// Daha yuksek oncelik gosterilen mesaji keser; kesilen mesaj kalan suresiyle kuyruga doner (kaybolmaz). Esit ya da
/// dusuk oncelik kesmez, sirasini bekler (ayni sinifta once gelen once). Ayni kimlik yeniden gelirse kuyruktaki kaydi
/// </summary>
public sealed class HudMessageQueue
{
    public struct Message
    {
        public string id;
        public HudMessageKind kind;
        public string text;
        public float duration;
        public float postedAt;
        public float remaining;
    }


    private readonly List<Message> pending = new List<Message>();
    private Message current;
    private bool hasCurrent;
    private float shownAt;

    public bool HasCurrent => hasCurrent;
    public Message Current => current;
    public int PendingCount => pending.Count;

    public void Post(string id, HudMessageKind kind, string text, float duration, float now)
    {
        if (hasCurrent && current.id == id) { current.text = text; shownAt = now; current.remaining = duration; current.duration = duration; return; }
        for (int i = 0; i < pending.Count; i++)
            if (pending[i].id == id) { pending.RemoveAt(i); break; }
        pending.Add(new Message { id = id, kind = kind, text = text, duration = duration, postedAt = now, remaining = duration });
    }

    /// <summary>Zamani ilerletir; gorunmesi gereken mesaj degistiyse true.</summary>
    public bool Tick(float now)
    {
        bool changed = false;
        if (hasCurrent && now - shownAt >= current.remaining)
        {
            hasCurrent = false;
            changed = true;
        }

        int best = BestPending();
        if (best < 0) return changed;
        Message cand = pending[best];
        if (hasCurrent && (int)cand.kind >= (int)current.kind) return changed;

        if (hasCurrent)
        {
            // Kesilen mesaj kalan suresiyle geri doner.
            Message back = current;
            back.remaining = System.Math.Max(0.5f, current.remaining - (now - shownAt));
            pending.Add(back);
        }
        pending.Remove(cand);
        current = cand;
        hasCurrent = true;
        shownAt = now;
        return true;
    }

    private int BestPending()
    {
        int best = -1;
        for (int i = 0; i < pending.Count; i++)
        {
            if (best < 0) { best = i; continue; }
            Message a = pending[i], b = pending[best];
            if ((int)a.kind < (int)b.kind || a.kind == b.kind && a.postedAt < b.postedAt) best = i;
        }
        return best;
    }

    public void Clear() { pending.Clear(); hasCurrent = false; }
}
