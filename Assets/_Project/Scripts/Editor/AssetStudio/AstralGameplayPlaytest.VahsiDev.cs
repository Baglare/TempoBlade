using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>
/// Hat 3D (-tbVahsiDev; Docs/design/vahsi-dev.md): yarik zekasi ve Vahsi/Dev.
/// - Bosluklar dusman hareketine kayitli (yarikli odada var, yariksiz odada yok).
/// - Kendiliginden dusme yok: kenara itilen dusman (Vahsi dahil) yariga dusmez.
/// - Dolasma ve kenar tedirginligi: yolu yariktan gecen Piyade takili kalmadan dolasir, kenara sokulmaz.
/// - Sikistirma: oyuncu kenardayken Piyadeler acik tarafa dizilir.
/// - Vahsi kenardan cekinmez ve agir darbeyle hemen duser; Dev tutunur, ikinci vurusla duser.
/// - Toplanma (Rally) noktasi: kayitliyken dusman oraya yonelir.
/// - Oda verisi: Vahsi Room_07'nin, Dev Route_Human_01'in ikinci dalgasinda.
/// - Govde ve klip: Vahsi ve Dev yeni gorunumde kendi govdesini ve V2 setini giyer.
/// Dusmanlarin kendi hamle secimi rastgeledir; olcumler en kotu deger ve oranlarla yapilir, tek kareye dayanmaz.
/// </summary>
public static partial class AstralGameplayPlaytest
{
    private static IEnumerator VahsiDevScenario()
    {
        report["schema"] = "tb.vahsi-dev/1";
        yield return Until(() => Player() != null && SaveManager.Instance != null && RoomManager.Instance != null, 60);
        if (Player() == null || RoomManager.Instance == null)
        {
            Check("oyunAcildi", false);
            yield break;
        }
        var rows = new List<object>();
        report["olcumler"] = rows;

        // Astral odalar Hub seciminden gelir (odalar senaryosuyla ayni giris).
        SceneManager.LoadScene("Hub");
        yield return Until(() => Object.FindAnyObjectByType<HubManager>() != null, 15);
        yield return Seconds(1.0);
        yield return F8();
        Object.FindAnyObjectByType<HubManager>().StartRun();
        yield return Until(() => Look() != null && Look().Open && Player() != null && AstralRoom.Current != null, 20);
        keepAlive = true;
        yield return Seconds(1.5);
        yield return ClearRoom("ilkOda");
        yield return StartRoom("Room_07.asset", null);
        yield return Seconds(0.5);
        AstralRoom room = AstralRoom.Current;
        AstralArenaProps props = room != null ? room.Props : null;
        bool hasRift = room != null && room.Arena != null && room.Arena.rifts != null && room.Arena.rifts.Length > 0 && props != null;
        Check("yarikliOda", hasRift, room != null && room.Arena != null ? room.Arena.scene : "oda yok");
        Check("boslukKayitli", hasRift && EnemyFieldPoints.HasHazards
            && EnemyFieldPoints.All.Count(p => p.kind == FieldPointKind.Hazard) == room.Arena.rifts.Length,
            EnemyFieldPoints.Count);
        if (!hasRift) yield break;

        // ── Oda verisi: Vahsi ikinci dalgada.
        bool vahsiCame = false;
        for (double until = EditorApplication.timeSinceStartup + 30.0; !vahsiCame && EditorApplication.timeSinceStartup < until;)
        {
            vahsiCame = Living().Any(e => e is EnemyBerserker);
            if (!vahsiCame) foreach (EnemyBase e in Living()) e.TakeDamage(100000f);
            yield return Seconds(0.25);
        }
        Check("vahsiOdada:Room_07", vahsiCame);
        yield return ClearRoom("Room_07");

        AstralArenaData.Rift rift = room.Arena.rifts[0];
        float ys = 1f / AstralArenaData.SinElevation;
        Vector2 riftScene = rift.center;
        Vector2 startScene = new Vector2(room.Arena.start.x, room.Arena.start.y * ys);
        Vector2 open = startScene - riftScene;
        open = open.sqrMagnitude > 0.01f ? open.normalized : Vector2.up;
        // Yarigin cevresinde yurunebilir nokta: sahne acisi (acik yone gore derece) ve kenar uzakligi (metre).
        Vector2 At(float deg, float edge)
        {
            Vector2 d = (Vector2)(Quaternion.Euler(0f, 0f, deg) * open);
            Vector2 s = riftScene + d * (rift.radius + edge);
            return new Vector2(s.x, s.y / ys);
        }
        // Arena siniri icinde (0,5 m payla) ve engelsiz nokta: yarik duvara dayali olabilir, yay noktalari duvarin
        // ustune ya da disina dusebilir (ilk kosuda oyuncu korkulugun ustune konmustu).
        bool Free(Vector2 g)
        {
            float m = 0.5f, my = 0.5f * AstralArenaData.SinElevation;
            return Outside(g) == 0f && Outside(g + new Vector2(m, 0f)) == 0f && Outside(g - new Vector2(m, 0f)) == 0f
                && Outside(g + new Vector2(0f, my)) == 0f && Outside(g - new Vector2(0f, my)) == 0f
                && EnemyLineOfSightUtility.IsPointNavigable(g, 0.35f) && EnemyFieldPoints.HazardEdge(g, out _) > 0.2f;
        }
        var missed = new List<string>();
        // Istenen aciya en yakin serbest nokta: aci acik yone (0) dogru 8 derecelik adimlarla, kenar uzakligi biraz oynar.
        Vector2 Spot(float deg, float edge)
        {
            float sign = Mathf.Sign(deg);
            for (float k = 0f; k <= Mathf.Abs(deg) + 0.01f; k += 8f)
                foreach (float e in new[] { edge, edge * 1.25f + 0.2f, edge * 0.8f })
                {
                    Vector2 g = At(deg - sign * k, e);
                    if (Free(g)) return g;
                }
            missed.Add(deg.ToString("F0") + "/" + edge.ToString("F1"));
            return At(0f, edge);
        }
        float Edge(EnemyBase e) => e == null ? float.MaxValue : EnemyFieldPoints.HazardEdge(e.transform.position, out _);
        Vector2 intoRift(Vector2 from) => (AstralArenaData.ToGameplay(rift.center.x, rift.center.y) - from).normalized;
        EnemyBase Spawn(string prefab, Vector2 at)
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Enemies/" + prefab + ".prefab");
            if (go == null) return null;
            GameObject made = Object.Instantiate(go, at, Quaternion.identity);
            return made.GetComponent<EnemyBase>();
        }
        void Place(EnemyBase e, Vector2 at)
        {
            if (e == null) return;
            Rigidbody2D b = e.GetComponent<Rigidbody2D>();
            if (b != null) { b.position = at; b.linearVelocity = Vector2.zero; }
            e.transform.position = at;
        }
        void PlacePlayerAt(Vector2 at)
        {
            Rigidbody2D prb = Player().GetComponent<Rigidbody2D>();
            if (prb != null) { prb.position = at; prb.linearVelocity = Vector2.zero; }
            Player().transform.position = at;
        }
        void Kill(IEnumerable<EnemyBase> list) { foreach (EnemyBase e in list.ToArray()) if (e != null && !e.IsDying) e.TakeDamage(100000f); }
        EnemyDamagePayload Heavy(Vector2 dir)
        {
            EnemyDamagePayload h = EnemyDamagePayload.FromHealthDamage(1f, Player().gameObject);
            h.stabilityDamage = 100000f;
            h.hasExplicitStabilityDamage = true;
            h.hitDirection = dir;
            return h;
        }
        bool Heeds(EnemyBase e)
        {
            var prop = typeof(EnemyBrain).GetProperty("HeedsRiftEdge", Hidden);
            return prop != null && e is EnemyBrain && (bool)prop.GetValue(e);
        }
        // Yarigin karsi yakalarinda iki yurunebilir nokta (yol yariktan gecer).
        float sideA = 50f;
        for (float a = 120f; a >= 50f; a -= 10f)
            if (Free(At(a, 1.4f)) && Free(At(-a, 1.4f))) { sideA = a; break; }
        rows.Add("yarik yaricapi " + rift.radius.ToString("F2") + " m, yan aci " + sideA);

        // ── 1) Kendiliginden dusme yok: kenara itilen Piyade ve Vahsi dusmez.
        PlacePlayerAt(Spot(0f, 6f));
        int falls0 = props.RiftFalls;
        var pushed = new List<EnemyBase> { Spawn("Enemy_Melee", Spot(0f, 0.4f)), Spawn("Enemy_Berserker", Spot(sideA * 0.5f, 0.4f)) };
        yield return null;
        float pushedMin = float.MaxValue;
        for (int k = 0; k < 6; k++)
        {
            foreach (EnemyBase e in pushed)
                if (e != null && e.IsAlive) EnemyKnockback.Push(e, intoRift(e.transform.position), 2.5f, 0.15f);
            for (double u = EditorApplication.timeSinceStartup + 0.3; EditorApplication.timeSinceStartup < u;)
            {
                foreach (EnemyBase e in pushed) pushedMin = Mathf.Min(pushedMin, Edge(e));
                yield return null;
            }
        }
        bool allAlive = pushed.All(e => e != null && e.IsAlive);
        Check("kendiligindenDusmez", pushed.All(e => e != null) && allAlive && props.RiftFalls == falls0 && pushedMin > -0.35f,
            "canli " + allAlive + ", dusus " + (props.RiftFalls - falls0) + ", kenara en yakin " + pushedMin.ToString("F2"));
        Kill(pushed);
        yield return Seconds(0.5);

        // ── 2) Dolasma + kenar tedirginligi: oyuncu yarigin bir yakasinda, Piyade karsi yakada; yol yariktan gecer.
        Vector2 across = Spot(-sideA, 1.6f);
        PlacePlayerAt(across);
        EnemyBase walker = Spawn("Enemy_Melee", Spot(sideA, 1.2f));
        yield return null;
        Vector2 w0 = walker != null ? (Vector2)walker.transform.position : Vector2.zero;
        float walkerMin = float.MaxValue, path = 0f, startDist = walker != null ? Vector2.Distance(w0, Player().transform.position) : 0f, bestDist = startDist;
        Vector2 last = w0;
        for (double u = EditorApplication.timeSinceStartup + 6.0; walker != null && walker.IsAlive && EditorApplication.timeSinceStartup < u;)
        {
            PlacePlayerAt(across);
            Vector2 now = walker.transform.position;
            path += Vector2.Distance(now, last);
            last = now;
            walkerMin = Mathf.Min(walkerMin, Edge(walker));
            bestDist = Mathf.Min(bestDist, Vector2.Distance(now, Player().transform.position));
            yield return null;
        }
        Shot("vd_dolasma");
        rows.Add("dolasma: yol " + path.ToString("F1") + " m, oyuncuya " + startDist.ToString("F1") + " -> " + bestDist.ToString("F1")
            + ", kenara en yakin " + walkerMin.ToString("F2") + " (aci " + sideA + ")");
        Check("dolasirTakilmaz", walker != null && path > 1.5f && bestDist < startDist - 1.0f,
            "yol " + path.ToString("F1") + ", " + startDist.ToString("F1") + " -> " + bestDist.ToString("F1"));
        Check("kenaraSokulmaz", walker != null && Heeds(walker) && walkerMin > 0.25f, walkerMin.ToString("F2"));
        Kill(new[] { walker });
        yield return Seconds(0.5);

        // ── 3) Sikistirma: oyuncu kenarda; dort Piyade oyuncunun YANLARINDA, kenar boyunca 4-5 m uzakta dogar (yaklasan dusman;
        // saldiri menzilinde yandan baslayan dusman yerini degistirmez, vahsi-dev.md bolum 9). Saldiri sirasi gelen dusman
        // yandan vurur, yalniz bekleyenler acik tarafa kayar; bu yuzden mutlak esik kosudan kosuya 0,25-0,35 arasinda oynadi.
        // Olcum karsilastirmalidir: ayni doguslarla once sikistirma KAPALI (kontrol), sonra ACIK; fark sikistirmanin etkisidir.
        Vector2 pinned = Spot(0f, 0.9f);
        PlacePlayerAt(pinned);
        Vector2 pinnedScene = new Vector2(pinned.x, pinned.y * ys);
        Vector2 away = (pinnedScene - riftScene).normalized;      // oyuncunun acik yonu (sahne)
        Vector2 perp = new Vector2(-away.y, away.x);
        var usedScene = new List<Vector2>();
        // Yan duvara dayaliysa (Room_07'de bir yan duvar) once daha yakin, sonra obur yanda daha uzak nokta aranir;
        // dusman yine yandan yaklasir (dogus yonu ~0). Ayni noktaya iki dusman konmaz.
        Vector2 Side(float s, float d, float back)
        {
            for (int flip = 0; flip < 2; flip++)
            {
                float side = flip == 0 ? s : -s;
                for (float dist = flip == 0 ? d : d + 1.0f; dist >= 2.4f; dist -= 0.35f)
                {
                    Vector2 sc = pinnedScene + perp * side * dist - away * back;
                    Vector2 g = new Vector2(sc.x, sc.y / ys);
                    if (!Free(g) || usedScene.Any(u => (u - sc).magnitude < 0.9f)) continue;
                    usedScene.Add(sc);
                    rows.Add("sikistirma dogusu " + s + "/" + d.ToString("F1") + ": " + (flip == 0 ? "ayni" : "obur") + " yan, "
                        + dist.ToString("F1") + " m");
                    return g;
                }
            }
            missed.Add("yan " + s + "/" + d);
            return new Vector2(pinnedScene.x + perp.x * s * d, (pinnedScene.y + perp.y * s * d) / ys);
        }
        float DotOf(EnemyBase e)
        {
            Vector2 rel = (Vector2)e.transform.position - pinned;
            return Vector2.Dot(new Vector2(rel.x, rel.y * ys).normalized, away);
        }
        Vector2[] crowdAt = { Side(1f, 5.0f, 0f), Side(-1f, 5.0f, 0f), Side(1f, 4.2f, 0.6f), Side(-1f, 4.2f, 0.6f) };
        float crowdMin = float.MaxValue;
        var round = new Dictionary<bool, float[]>();   // acik mi -> {dogus yonu, son 2,5 sn ortalama, acik taraf payi}
        IEnumerable Round(bool cornering)
        {
            RiftAwareness.CornerEnabled = cornering;
            PlacePlayerAt(pinned);
            var crowd = crowdAt.Select(a => Spawn("Enemy_Melee", a)).ToList();
            yield return null;
            float startDot = crowd.Where(e => e != null).Select(DotOf).DefaultIfEmpty(1f).Average();
            int samples = 0, openSide = 0;
            float dotSum = 0f;
            var states = new Dictionary<string, int>();
            var trace = new List<string>();
            double t0 = EditorApplication.timeSinceStartup, nextTrace = t0 + 1.0;
            RiftAwareness.CornerEnabled = true;                  // iz her iki turda da ayni aciya gore yazilir
            RiftAwareness.TryCornerAngle(pinned, out float traceCorner);
            RiftAwareness.CornerEnabled = cornering;
            for (double u = EditorApplication.timeSinceStartup + 7.0; EditorApplication.timeSinceStartup < u;)
            {
                PlacePlayerAt(pinned);
                bool late = u - EditorApplication.timeSinceStartup < 2.5;
                if (EditorApplication.timeSinceStartup >= nextTrace)
                {
                    nextTrace += 1.5;
                    trace.Add((EditorApplication.timeSinceStartup - t0).ToString("F0") + "sn " + string.Join(" | ", crowd.Where(e => e != null && e.IsAlive).Select(e =>
                    {
                        Vector2 rel = (Vector2)e.transform.position - pinned;
                        float a = Mathf.DeltaAngle(traceCorner, Mathf.Atan2(rel.y, rel.x) * Mathf.Rad2Deg);
                        string st = e is EnemyBrain eb ? eb.BrainState.ToString() : "?";
                        return st.Substring(0, Mathf.Min(4, st.Length)) + " " + a.ToString("F0") + "d " + rel.magnitude.ToString("F1") + "m";
                    })));
                }
                foreach (EnemyBase e in crowd)
                {
                    if (e == null || !e.IsAlive) continue;
                    if (e is EnemyBrain b) { string k = b.BrainState.ToString(); states[k] = states.TryGetValue(k, out int c) ? c + 1 : 1; }
                    if (cornering) crowdMin = Mathf.Min(crowdMin, Edge(e));
                    if (!late) continue;
                    float dot = DotOf(e);
                    dotSum += dot;
                    samples++;
                    if (dot > 0f) openSide++;
                }
                yield return null;
            }
            if (cornering) Shot("vd_sikistirma");
            // Tani: dusmanlar zamaninin ne kadarini beklemede (Idle = konumlanma), ne kadarini saldirida gecirdi.
            foreach (string line in trace) rows.Add("iz " + (cornering ? "acik " : "kapali ") + line);
            rows.Add("sikistirma " + (cornering ? "acik" : "kapali") + " durumlar: "
                + string.Join(", ", states.OrderByDescending(kv => kv.Value).Select(kv => kv.Key + " " + kv.Value)));
            if (cornering)
            {
                bool has = RiftAwareness.TryCornerAngle(pinned, out float ca);
                Vector2 cg = new Vector2(Mathf.Cos(ca * Mathf.Deg2Rad), Mathf.Sin(ca * Mathf.Deg2Rad));
                float align = has ? Vector2.Dot(new Vector2(cg.x, cg.y * ys).normalized, away) : -9f;
                rows.Add("sikistirma acisi: " + (has ? ca.ToString("F0") + " derece, acik yonle uyum " + align.ToString("F2") : "YOK")
                    + ", oyuncu kenara " + EnemyFieldPoints.HazardEdge(pinned, out int _).ToString("F2") + " m");
            }
            round[cornering] = new[] { startDot, samples > 0 ? dotSum / samples : -1f, samples > 0 ? (float)openSide / samples : 0f };
            Kill(crowd);
            RiftAwareness.CornerEnabled = true;
            yield return Seconds(0.5);
        }
        foreach (object o in Round(false)) yield return o;
        foreach (object o in Round(true)) yield return o;
        RiftAwareness.CornerEnabled = true;
        string Fmt(float[] r) => "dogusta " + r[0].ToString("F2") + ", son 2,5 sn " + r[1].ToString("F2") + ", acik taraf payi " + r[2].ToString("F2");
        float[] off = round[false], on = round[true];
        rows.Add("sikistirma kapali (kontrol): " + Fmt(off));
        rows.Add("sikistirma acik: " + Fmt(on) + ", kenara en yakin " + crowdMin.ToString("F2"));
        // Pay dort dusmanla ceyreklik adimlarla degisir (kontrol turu hep 0,75): asil olcut ortalama kayma (>= 0,2); pay
        // yalniz gerilemez (entegrasyon 2026-12-05: 10 kosunun 3'unde pay 0,75 -> 0,75; ikisinde kayma 0,30 ve 0,45 iken dustu).
        Check("oyuncuyuKenaraSikistirir", on[0] < 0.15f && on[1] - off[1] >= 0.2f && on[2] >= off[2] && on[2] >= 0.6f,
            "kapali " + off[1].ToString("F2") + " -> acik " + on[1].ToString("F2") + " (pay " + off[2].ToString("F2") + " -> " + on[2].ToString("F2") + ")");
        Check("kalabalikKenaraSokulmaz", crowdMin > 0.2f, crowdMin.ToString("F2"));

        // ── 4) Vahsi kenardan cekinmez, agir darbeyle hemen duser; Dev tutunur, ikinci vurusla duser.
        PlacePlayerAt(Spot(0f, 6f));
        // Kenar noktalari kasten kenarda (Spot'un 0,5 m arena payi burada gecersiz): At ile.
        EnemyBase wild = Spawn("Enemy_Berserker", At(0f, 0.5f));
        EnemyBase big = Spawn("Enemy_Colossus", Spot(sideA * 0.6f, 0.6f));
        yield return null;
        Check("vahsiKenardanCekinmez", wild != null && !Heeds(wild) && big != null && Heeds(big));
        int f1 = props.RiftFalls;
        if (wild != null)
        {
            Place(wild, At(0f, 0.5f));
            yield return null;
            wild.TakeDamage(Heavy(intoRift(wild.transform.position)));
            yield return Seconds(0.6);
        }
        Check("vahsiHemenDuser", wild != null && !wild.IsAlive && props.RiftFalls == f1 + 1 && !props.IsTeetering(wild),
            "dusus " + (props.RiftFalls - f1));
        int f2 = props.RiftFalls;
        bool clung = false, aliveCling = false, secondFell = false;
        if (big != null)
        {
            Place(big, Spot(sideA * 0.6f, 0.6f));
            yield return null;
            big.TakeDamage(Heavy(intoRift(big.transform.position)));
            yield return Seconds(0.3);
            clung = props.IsTeetering(big);
            aliveCling = big.IsAlive && props.RiftFalls == f2;
            Shot("vd_dev_tutunuyor");
            EnemyDamagePayload tap = EnemyDamagePayload.FromHealthDamage(1f, Player().gameObject);
            tap.hitDirection = Vector2.left;
            if (big.IsAlive) big.TakeDamage(tap);
            yield return Seconds(0.6);
            secondFell = !big.IsAlive && props.RiftFalls == f2 + 1;
        }
        Check("devTutunur", big is IRiftTeeter && clung && aliveCling && secondFell,
            "tutundu " + clung + ", tutunurken canli " + aliveCling + ", ikinci vurusla dustu " + secondFell);

        // ── 5) Toplanma (Rally) noktasi: kayitliyken Piyade oraya yonelir; kaldirilinca yonelmez.
        Vector2 watch = Spot(0f, 7f);
        PlacePlayerAt(watch);
        Vector2 rallyAt = Spot(-sideA * 0.5f, 5.5f);
        EnemyBase soldier = Spawn("Enemy_Melee", Spot(sideA * 0.5f, 5.5f));
        yield return null;
        const int RallyOwner = 424242;
        EnemyFieldPoints.AddRally(RallyOwner, new Vector2(rallyAt.x, rallyAt.y * ys), 0.6f, ys);
        float rally0 = soldier != null ? Vector2.Distance(soldier.transform.position, rallyAt) : 0f, rallyBest = rally0;
        for (double u = EditorApplication.timeSinceStartup + 8.0; soldier != null && soldier.IsAlive && EditorApplication.timeSinceStartup < u;)
        {
            PlacePlayerAt(watch);
            rallyBest = Mathf.Min(rallyBest, Vector2.Distance(soldier.transform.position, rallyAt));
            yield return null;
        }
        EnemyFieldPoints.Remove(RallyOwner);
        // Toplanma, saldiri karari gelene kadardir: oyuncu menzile girince Piyade saldiriya doner; yariya inmesi yeterli.
        Check("toplanmaNoktasinaYonelir", soldier != null && rallyBest < 2.0f && rallyBest < rally0 * 0.5f, rally0.ToString("F1") + " -> " + rallyBest.ToString("F1"));
        Kill(new[] { soldier });
        yield return Seconds(0.5);

        // ── 6) Govde ve klip: yeni gorunumde kendi govdesi ve V2 seti.
        Vector2 showAt = Spot(0f, 5f);
        PlacePlayerAt(Spot(0f, 8f));
        string[] prefabs = { "Enemy_Berserker", "Enemy_Colossus" };
        string[] ids = { "enemy_mainspring", "enemy_shoveler" };
        var shown = new List<EnemyBase>();
        for (int i = 0; i < prefabs.Length; i++)
        {
            EnemyBase e = Spawn(prefabs[i], showAt + new Vector2(-1.6f + i * 3.2f, 0f));
            shown.Add(e);
            yield return null;
            e?.Stun(30f);
        }
        yield return Seconds(2.0);
        var lib = CombatAnimationLibrarySO.Instance;
        for (int i = 0; i < shown.Count; i++)
        {
            EnemyBase e = shown[i];
            AstralCharacterVisual v = e != null ? e.GetComponentInChildren<AstralCharacterVisual>(true) : null;
            Bounds b = v != null ? S5Bounds(v) : default;
            rows.Add(prefabs[i] + ": " + (v != null ? v.Id + " gorunur " + v.Shown : "govde yok") + ", boy " + b.size.y.ToString("F2"));
            Check("yeniGovde:" + prefabs[i], v != null && v.Shown && v.Id == ids[i] && b.size.y > 0.5f, v != null ? v.Id : "yok");
            CombatAnimationSetSO set = e != null && lib != null ? lib.EnemySet(ClashChoreography.EnemyKey(e)) : null;
            int v2 = 0;
            foreach (StanceKind k in new[] { StanceKind.Idle, StanceKind.Walk, StanceKind.Run, StanceKind.Hit, StanceKind.Stagger })
            {
                var st = set != null ? set.FindStance(k) : null;
                if (st != null && st.clip != null && AssetDatabase.GetAssetPath(st.clip).Contains("/AstralV2/")) v2++;
            }
            Check("v2Durus:" + prefabs[i], v2 == 5, v2 + "/5");
            var moves = new List<string>();
            int attacks = 0, own = 0;
            if (e is EnemyBrain brain)
                foreach (AttackDefinition m in EnemyMoveLibrary.For(i == 0 ? EnemyArchetype.Berserker : EnemyArchetype.Colossus))
                {
                    if (m == null || !m.IsAttack) continue;
                    attacks++;
                    var a = set != null ? set.FindAttack((AttackMotion)m.motionIndex, m.id, -1) : null;
                    bool ok = a != null && a.clip != null && AssetDatabase.GetAssetPath(a.clip).Contains("/AstralV2/");
                    if (ok) own++;
                    moves.Add(m.id + (ok ? "=" + a.clip.name : "=ortak"));
                }
            rows.Add(prefabs[i] + " hamle klipleri: " + string.Join(", ", moves));
            Check("v2Saldiri:" + prefabs[i], attacks > 0 && own == attacks, own + "/" + attacks);
        }
        // Kurma anahtari kancasi (acik karar 5): zincir sonu acikliginda durur, aciklik bitince yeniden doner.
        var spring = shown.Count > 0 ? shown[0] as EnemyBerserker : null;
        AstralCharacterVisual sv = spring != null ? spring.GetComponentInChildren<AstralCharacterVisual>(true) : null;
        var openingField = typeof(EnemyBerserker).GetField("openingUntil", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        float idleRate = sv != null ? sv.SpinRate : -1f, openRate = -1f, backRate = -1f;
        if (spring != null && sv != null && openingField != null)
        {
            openingField.SetValue(spring, Time.time + 1.0f);
            yield return Seconds(0.4);
            openRate = sv.SpinRate;
            yield return Seconds(1.0);
            backRate = sv.SpinRate;
        }
        rows.Add("kurma anahtari hizi: bos " + idleRate.ToString("F2") + ", aciklik " + openRate.ToString("F2") + ", sonra " + backRate.ToString("F2"));
        Check("anahtarAciklikDurur", Mathf.Abs(idleRate - 1f) < 0.05f && openRate >= 0f && openRate < 0.05f && Mathf.Abs(backRate - 1f) < 0.05f,
            idleRate.ToString("F2") + "/" + openRate.ToString("F2") + "/" + backRate.ToString("F2"));

        foreach (EnemyBase e in shown) if (e != null) e.Stun(0f);
        yield return Seconds(1.0);
        Shot("vd_govdeler");
        for (int k = 0; k < 3; k++)
        {
            yield return Seconds(1.2);
            Shot("vd_hareket_" + k);
        }
        Kill(shown);
        yield return Seconds(0.5);

        // ── 7) Yariksiz oda: bosluk kaydi kalkar. Dev Route_Human_01'in ikinci dalgasinda.
        yield return StartRoom("Room_03.asset", null);
        yield return Seconds(0.5);
        Check("yariksizOdadaBoslukYok", !EnemyFieldPoints.HasHazards, EnemyFieldPoints.Count);
        // Temizlemeden gec: oda temizligi seviye/odul penceresi acip zamani durdurabilir (ilk kosuda timeScale 0).
        yield return StartRoom("Route/Route_Human_01.asset", null);
        bool devCame = false;
        for (double until = EditorApplication.timeSinceStartup + 30.0; !devCame && EditorApplication.timeSinceStartup < until;)
        {
            devCame = Living().Any(e => e is EnemyColossus);
            if (!devCame) foreach (EnemyBase e in Living()) e.TakeDamage(100000f);
            yield return Seconds(0.25);
        }
        Check("devOdada:Route_Human_01", devCame);
        if (devCame) Shot("vd_dev_odada");
        yield return ClearRoom("Route_Human_01");
        Check("noktalarArenada", missed.Count == 0, string.Join(", ", missed));
        Check("senaryoBitti", true);
    }
}
