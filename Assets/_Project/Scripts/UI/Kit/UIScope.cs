using System;
using System.Collections.Generic;

/// <summary>
/// Abonelik kapsami (UI-01 §3.11): <see cref="Subscribe"/> abone olur ve birakma islemini kaydeder; <see cref="Dispose"/>
/// (panel kapanisi, OnDisable, OnDestroy) hepsini bir kez ve ters sirada birakir. Abone/birak sayisi esitsizligi
/// (HubNoticeUI turu sizinti) bu desende yapisal olarak olusmaz.
/// </summary>
public sealed class UIScope : IDisposable
{
    private readonly List<Action> releases = new List<Action>();

    public int Count => releases.Count;

    /// <summary>Ornek: scope.Subscribe(() =&gt; tm.OnTempoChanged += H, () =&gt; tm.OnTempoChanged -= H);</summary>
    public void Subscribe(Action subscribe, Action unsubscribe)
    {
        if (subscribe == null || unsubscribe == null) return;
        subscribe();
        releases.Add(unsubscribe);
    }

    /// <summary>Kapanista calisacak ek temizlik.</summary>
    public void OnDispose(Action release)
    {
        if (release != null) releases.Add(release);
    }

    public void Dispose()
    {
        for (int i = releases.Count - 1; i >= 0; i--)
        {
            try { releases[i](); }
            catch (Exception e) { UnityEngine.Debug.LogException(e); }
        }
        releases.Clear();
    }
}
