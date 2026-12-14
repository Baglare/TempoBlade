using UnityEngine;

public static class EnemyLineOfSightUtility
{
    private static Collider2D[] overlapBuffer = new Collider2D[32];

    public static bool HasLineOfSight(Vector2 origin, Transform target, LayerMask obstacleMask, Transform ignoreRoot = null)
    {
        if (target == null)
            return false;
        return HasLineOfSight(origin, target.position, target.root, ignoreRoot);
    }

    public static bool HasLineOfSight(Vector2 origin, Vector2 targetPoint, Transform targetRoot = null, Transform ignoreRoot = null)
    {
        Vector2 direction = targetPoint - origin;
        float distance = direction.magnitude;
        if (distance <= 0.001f)
            return true;

        Vector2 start = origin + direction.normalized * 0.05f;
        RaycastHit2D[] hits = Physics2D.RaycastAll(start, direction.normalized, distance);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        for (int i = 0; i < hits.Length; i++)
        {
            Collider2D col = hits[i].collider;
            if (!IsRelevantSolid(col) || ProjectilePassThrough.Lets(col))
                continue;

            Transform hitTransform = col.transform;
            if (ignoreRoot != null && hitTransform.root == ignoreRoot.root)
                continue;
            if (targetRoot != null && hitTransform.root == targetRoot.root)
                return true;

            return false;
        }

        return true;
    }

    /// <summary>
    /// Yalniz sabit engeller (duvar, dekor) keser; dusman govdeleri ve itilebilen govdeler kesmez. Sabit engel tanimi
    /// EnemyLocomotion.IsOpen ile ayni. Yakin dovus karari icin; mermi ve nisan HasLineOfSight kullanir.
    /// </summary>
    public static bool HasSolidLineOfSight(Vector2 origin, Vector2 targetPoint, Transform targetRoot = null, Transform ignoreRoot = null)
    {
        Vector2 direction = targetPoint - origin;
        float distance = direction.magnitude;
        if (distance <= 0.001f)
            return true;

        Vector2 dir = direction / distance;
        RaycastHit2D[] hits = Physics2D.RaycastAll(origin + dir * 0.05f, dir, distance);
        for (int i = 0; i < hits.Length; i++)
        {
            Collider2D col = hits[i].collider;
            if (!IsFixedObstacle(col, ignoreRoot))
                continue;
            if (targetRoot != null && col.transform.root == targetRoot.root)
                continue;

            // Oyuncudan sonraki duvar isinin ucuna (0.05 pay) takilmasin.
            if (hits[i].distance + 0.05f >= distance)
                continue;
            return false;
        }

        return true;
    }

    /// <summary>Bu daire hicbir sabit engele (duvar, dekor) degmiyor mu. Dusman ve itilebilen govdeler engel sayilmaz.</summary>
    public static bool IsClearOfFixedObstacles(Vector2 point, float radius, Transform ignoreRoot = null)
    {
        int n = CombatPhysicsQueryUtility.OverlapCircleAllLayers(point, radius, ref overlapBuffer, 32);
        for (int i = 0; i < n; i++)
            if (IsFixedObstacle(overlapBuffer[i], ignoreRoot)) return false;
        return true;
    }

    /// <summary>
    /// M/K (K13): govde genisligindeki yol (radius) sabit engellerden acik mi. Ince isin (HasSolidLineOfSight) genis bir
    /// govdenin engelin kenarina surtunerek takilacagi yolu acik sayiyordu. Yol boyunca orneklenen daireler; baslangic
    /// noktasinin cevresi (startSkip) sayilmaz (engele dayanmis govde uzaklasan yolu kapali saymasin). Yarik (kati engel)
    /// burada da kapali sayilir.
    /// </summary>
    public static bool HasClearBodyPath(Vector2 origin, Vector2 target, float radius, Transform ignoreRoot = null, float startSkip = 0.3f)
    {
        Vector2 d = target - origin;
        float len = d.magnitude;
        if (len <= 0.001f) return IsClearOfFixedObstacles(target, radius, ignoreRoot);
        Vector2 dir = d / len;
        float step = Mathf.Max(0.12f, radius * 0.75f);
        for (float t = Mathf.Min(len, Mathf.Max(0f, startSkip)); ; t += step)
        {
            if (t > len) t = len;
            if (!IsClearOfFixedObstacles(origin + dir * t, radius, ignoreRoot)) return false;
            if (t >= len) return true;
        }
    }

    private static bool IsFixedObstacle(Collider2D col, Transform ignoreRoot)
    {
        if (!IsRelevantSolid(col)) return false;
        if (ignoreRoot != null && col.transform.root == ignoreRoot.root) return false;
        if (col.attachedRigidbody != null && col.attachedRigidbody.bodyType == RigidbodyType2D.Dynamic) return false;
        return col.GetComponentInParent<EnemyBase>() == null;
    }

    public static bool IsPointNavigable(Vector2 point, float radius, Transform ignoreRoot = null)
    {
        int overlapCount = CombatPhysicsQueryUtility.OverlapCircleAllLayers(point, radius, ref overlapBuffer, 32);
        for (int i = 0; i < overlapCount; i++)
        {
            Collider2D col = overlapBuffer[i];
            if (!IsRelevantSolid(col))
                continue;
            if (ignoreRoot != null && col.transform.root == ignoreRoot.root)
                continue;
            return false;
        }

        return true;
    }

    public static float GetObstacleDensity(Vector2 point, float radius, Transform ignoreRoot = null)
    {
        int overlapCount = CombatPhysicsQueryUtility.OverlapCircleAllLayers(point, radius, ref overlapBuffer, 32);
        float density = 0f;
        for (int i = 0; i < overlapCount; i++)
        {
            Collider2D col = overlapBuffer[i];
            if (!IsRelevantSolid(col))
                continue;
            if (ignoreRoot != null && col.transform.root == ignoreRoot.root)
                continue;
            density += 1f;
        }

        return density;
    }

    private static bool IsRelevantSolid(Collider2D col)
    {
        return col != null && col.enabled && !col.isTrigger && col.gameObject.activeInHierarchy;
    }
}
