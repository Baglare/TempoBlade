using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Ekran bozulmalarinin (glitch mercegi, T3 kirilma dalgasi) dokunamayacagi alanlar: kahramanin govdesi ve gorunen her
/// saldiri uyarisi. Uyari yayi zemin duzleminde birebir olculur; yaysiz uyarida dusmanin govdesi ve basustu isareti
/// korunur. Yalniz okur, cop uretmez; yalniz bir bozulma gecisi cizilirken calisir.
/// </summary>
public static class AstralScreenGuard
{
    private const int MaxWedges = 12;
    private const int MaxCapsules = 12;

    private static readonly int WedgeAId = Shader.PropertyToID("_GuardWedgeA");
    private static readonly int WedgeBId = Shader.PropertyToID("_GuardWedgeB");
    private static readonly int CapsuleId = Shader.PropertyToID("_GuardCapsule");
    private static readonly int CountId = Shader.PropertyToID("_GuardCount");
    private static readonly int CameraId = Shader.PropertyToID("_GuardCamera");
    private static readonly int Ray0Id = Shader.PropertyToID("_GuardRay0");
    private static readonly int RayXId = Shader.PropertyToID("_GuardRayX");
    private static readonly int RayYId = Shader.PropertyToID("_GuardRayY");

    private static readonly Vector4[] wedgeA = new Vector4[MaxWedges];
    private static readonly Vector4[] wedgeB = new Vector4[MaxWedges];
    private static readonly Vector4[] capsules = new Vector4[MaxCapsules];
    private static int capsuleCount;

    private static readonly int WarnAId = Shader.PropertyToID("_AstralWarnA");
    private static readonly int WarnBId = Shader.PropertyToID("_AstralWarnB");
    private static readonly int WarnCountId = Shader.PropertyToID("_AstralWarnCount");
    private static readonly Vector4[] warnA = new Vector4[MaxWedges];
    private static readonly Vector4[] warnB = new Vector4[MaxWedges];

    /// <summary>Biten uyarinin yerinde kanal isiginin geri gelme suresi (sn, oyun zamani).</summary>
    private const float ReturnSeconds = 0.8f;
    private static readonly EnemyAttackTelegraph[] liveNow = new EnemyAttackTelegraph[MaxWedges];
    private static readonly EnemyAttackTelegraph[] liveBefore = new EnemyAttackTelegraph[MaxWedges];
    private static readonly Vector4[] beforeA = new Vector4[MaxWedges];
    private static readonly Vector4[] beforeB = new Vector4[MaxWedges];
    private static readonly Vector4[] endedA = new Vector4[MaxWedges];
    private static readonly Vector4[] endedB = new Vector4[MaxWedges];
    private static readonly float[] endedAt = new float[MaxWedges];
    private static int liveBeforeCount, endedCount;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetReturn()
    {
        System.Array.Clear(liveNow, 0, MaxWedges);
        System.Array.Clear(liveBefore, 0, MaxWedges);
        liveBeforeCount = endedCount = 0;
    }

    /// <summary>Yalniz olcum: acikken kanal uyarinin altinda sonmez.</summary>
    public static bool ChannelShadeDisabled;
    /// <summary>Maskenin son kurulusunda kameranin en-boy orani (olcum icin).</summary>
    public static float LastAspect { get; private set; }

    /// <summary>
    /// Gorunen uyari yaylarini genel shader degiskenlerine yazar (Tempo Kanali altinda soner). Butun LateUpdate'lerden
    /// sonra, cizimden once bir kez cagrilir (AstralRenderScope).
    /// </summary>
    public static void PublishWarnings()
    {
        int count = 0;
        // Kanal isiginin uyari altinda sonmesi menzili zeminde gosterir: menzil gorunmuyorsa yayimlanmaz.
        if (!ChannelShadeDisabled && AttackRangeDisplay.Visible)
        {
            IReadOnlyList<EnemyBase> enemies = EnemyBase.ActiveEnemies;
            for (int i = 0; i < enemies.Count && count < MaxWedges; i++)
            {
                EnemyBase enemy = enemies[i];
                if (enemy == null || !enemy.TryGetComponent(out EnemyAttackTelegraph warning)) continue;
                if (!warning.TryGetWedge(out EnemyAttackTelegraph.WedgeState w)) continue;
                Vector3 p = enemy.transform.position;
                Vector2 dir = w.direction.sqrMagnitude > 1e-6f ? w.direction.normalized : Vector2.right;
                warnA[count] = new Vector4(p.x, p.y, w.inner, w.reach);
                warnB[count] = new Vector4(dir.x, dir.y, w.arcDegrees * 0.5f * Mathf.Deg2Rad, 1f);
                liveNow[count] = warning;
                count++;
            }
        }
        if (SliceState.softChannelReturn && !ChannelShadeDisabled) count = AddReturning(count);
        else if (liveBeforeCount + endedCount > 0) ResetReturn();
        Shader.SetGlobalVectorArray(WarnAId, warnA);
        Shader.SetGlobalVectorArray(WarnBId, warnB);
        Shader.SetGlobalVector(WarnCountId, new Vector4(count, 0f, 0f, 0f));
    }

    /// <summary>
    /// Gorunen uyari HEMEN ve tam sonduruyor (agirlik 1); yalniz BITEN uyarinin son yeri yavasca aciliyor. Bos yuva yoksa
    /// biten uyari atlanir: gorunen uyarilarin yeri asla alinmaz.
    /// </summary>
    private static int AddReturning(int live)
    {
        for (int i = 0; i < liveBeforeCount; i++)
        {
            bool still = false;
            for (int k = 0; k < live && !still; k++) still = ReferenceEquals(liveNow[k], liveBefore[i]);
            if (still) continue;
            if (endedCount == MaxWedges) RemoveEnded(0); // en eskisi
            endedA[endedCount] = beforeA[i];
            endedB[endedCount] = beforeB[i];
            endedAt[endedCount] = Time.time;
            endedCount++;
        }
        for (int i = 0; i < live; i++)
        {
            liveBefore[i] = liveNow[i];
            beforeA[i] = warnA[i];
            beforeB[i] = warnB[i];
        }
        for (int i = live; i < liveBeforeCount; i++) liveBefore[i] = null;
        liveBeforeCount = live;

        int count = live;
        for (int i = endedCount - 1; i >= 0; i--) // en yenisi once
        {
            float left = 1f - (Time.time - endedAt[i]) / ReturnSeconds;
            if (left <= 0f || left > 1f)
            {
                RemoveEnded(i);
                continue;
            }
            if (count >= MaxWedges) continue;
            warnA[count] = endedA[i];
            warnB[count] = new Vector4(endedB[i].x, endedB[i].y, endedB[i].z, Mathf.SmoothStep(0f, 1f, left));
            count++;
        }
        return count;
    }

    private static void RemoveEnded(int index)
    {
        for (int i = index; i < endedCount - 1; i++)
        {
            endedA[i] = endedA[i + 1];
            endedB[i] = endedB[i + 1];
            endedAt[i] = endedAt[i + 1];
        }
        endedCount--;
    }

    public static void ClearWarnings()
    {
        ResetReturn();
        Shader.SetGlobalVector(WarnCountId, Vector4.zero);
    }

    /// <summary>Son cizimde korunan yay ve govde sayisi; sigmayan uyari sayisi (0 olmali).</summary>
    public static int Wedges { get; private set; }
    public static int Capsules => capsuleCount;
    public static int Overflow { get; private set; }

    /// <summary>Yalniz olcum: acikken maske bos gonderilir (maskenin etkisini gostermek icin).</summary>
    public static bool Disabled;

    public static void Apply(Material m, Camera cam)
    {
        Wedges = 0;
        LastAspect = cam.aspect;
        capsuleCount = 0;
        Overflow = 0;
        if (!Disabled)
        {
            Transform hero = AstralTempoDriver.Instance != null ? AstralTempoDriver.Instance.Hero : null;
            if (hero != null) Capsule(cam, hero.position, 2.0f);

            IReadOnlyList<EnemyBase> enemies = EnemyBase.ActiveEnemies;
            for (int i = 0; i < enemies.Count; i++)
            {
                EnemyBase enemy = enemies[i];
                if (enemy == null || !enemy.TryGetComponent(out EnemyAttackTelegraph warning)) continue;
                Vector3 p = enemy.transform.position;
                if (warning.TryGetWedge(out EnemyAttackTelegraph.WedgeState w))
                {
                    if (Wedges >= MaxWedges) Overflow++;
                    else
                    {
                        wedgeA[Wedges] = new Vector4(p.x, p.y, w.inner, w.reach);
                        wedgeB[Wedges] = new Vector4(w.direction.x, w.direction.y, w.arcDegrees * 0.5f * Mathf.Deg2Rad, 0f);
                        Wedges++;
                    }
                }
                else if (warning.IsWarning) Capsule(cam, new Vector3(p.x, p.y, Iso3DSettings.DepthForY(p.y)), 3.3f);
            }
        }

        Vector3 origin = cam.transform.position;
        Vector3 ray0 = cam.ViewportToWorldPoint(new Vector3(0f, 0f, 1f)) - origin;
        Vector3 rayX = cam.ViewportToWorldPoint(new Vector3(1f, 0f, 1f)) - origin - ray0;
        Vector3 rayY = cam.ViewportToWorldPoint(new Vector3(0f, 1f, 1f)) - origin - ray0;
        m.SetVectorArray(WedgeAId, wedgeA);
        m.SetVectorArray(WedgeBId, wedgeB);
        m.SetVectorArray(CapsuleId, capsules);
        m.SetVector(CountId, new Vector4(Wedges, capsuleCount, 0f, 0f));
        m.SetVector(CameraId, origin);
        m.SetVector(Ray0Id, ray0);
        m.SetVector(RayXId, rayX);
        m.SetVector(RayYId, rayY);
    }

    private static void Capsule(Camera cam, Vector3 foot, float height)
    {
        if (capsuleCount >= MaxCapsules)
        {
            Overflow++;
            return;
        }
        Vector3 a = cam.WorldToViewportPoint(foot);
        Vector3 b = cam.WorldToViewportPoint(foot + Iso3DSettings.Tilt * Vector3.up * height);
        if (a.z <= 0f) return;
        capsules[capsuleCount++] = new Vector4(a.x, a.y, b.x, b.y);
    }
}
