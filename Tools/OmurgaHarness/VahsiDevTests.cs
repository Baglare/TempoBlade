using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;

// Hat 3D: yarik zekasi (EnemyFieldPoints / RiftAwareness, saf) ve Vahsi/Dev verisi (denge bandi, oda yerlesimi).
public static partial class Program
{
    private const float SinE = 0.573576f; // sin(35)
    private static float YS => 1f / SinE;

    private static Vector2 V2(float x, float y) => new Vector2(x, y);

    /// <summary>Sahne uzayi (x, z) -> oyun duzlemi.</summary>
    private static Vector2 G(float x, float z) => new Vector2(x, z * SinE);

    private static void RiftFieldRules()
    {
        EnemyFieldPoints.Clear();
        Check("bosluk yokken kenar uzakligi sonsuz", EnemyFieldPoints.HazardEdge(V2(0, 0), out int i0) == float.MaxValue && i0 == -1);
        Vector2 dNone = RiftAwareness.Steer(V2(0, 0), V2(1, 0), 0.5f, true, null, out float s0);
        Check("bosluk yokken yon ve hiz degismez", Near(dNone.x, 1f) && Near(dNone.y, 0f) && Near(s0, 1f));

        // Yarik: sahne merkezi (5, 0), yaricap 2 m.
        EnemyFieldPoints.AddHazard(7, V2(5, 0), 2f, YS);
        Check("tek bosluk kayitli", EnemyFieldPoints.HasHazards && EnemyFieldPoints.Count == 1);
        Check("kenar uzakligi sahne metresiyle (x ekseni)", Near(EnemyFieldPoints.HazardEdge(G(0, 0), out _), 3f, 1e-3f));
        Check("kenar uzakligi sahne metresiyle (z ekseni: oyun y'si basik)",
            Near(EnemyFieldPoints.HazardEdge(G(5, 4), out _), 2f, 1e-3f));
        Check("icerideyse eksi", EnemyFieldPoints.HazardEdge(G(5, 1), out _) < 0f);

        // Uzakta: yon ayni.
        Vector2 far = RiftAwareness.Steer(G(-3, 0), V2(1, 0), 0.5f, true, null, out float sf);
        Check("uzaktan bosluga yuruyen dusman henuz donmez", Near(far.x, 1f) && Near(sf, 1f));
        // Kenar bandinda bosluga dogru: iceri bileseni atilir, yavaslar.
        Vector2 at = G(2.2f, 0.4f); // kenara ~0,85 m
        Vector2 st = RiftAwareness.Steer(at, V2(1, 0), 0.5f, true, null, out float ss);
        Vector2 sceneDir = new Vector2(st.x, st.y * YS).normalized;
        Vector2 outward = (new Vector2(2.2f, 0.4f) - V2(5, 0)).normalized;
        Check("bantta bosluga dogru yurumez (iceri bilesen <= 0)", Vector2.Dot(sceneDir, -outward) <= 1e-3f, "dot=" + Vector2.Dot(sceneDir, -outward));
        Check("bantta yavaslar (0,55..1)", ss < 1f && ss >= RiftAwareness.CautionSpeed - 1e-4f, "hiz=" + ss);
        // Dolasma: dusmanin hedefi boslugun karsi yakasinda; teget hedefin yaninda secilir.
        Vector2 sk = RiftAwareness.Steer(G(2.6f, 0f), V2(1, 0), 0.5f, false, G(8f, 1.5f), out float sk2);
        Check("dolasma: kenara paralel, hedefe yakin yana (yukari)", sk.y > 0.5f && Mathf.Abs(sk.x) < 0.3f, sk.ToString());
        Check("dolasmada (tedirgin olmayan) hiz dusmez", Near(sk2, 1f));
        Vector2 sk3 = RiftAwareness.Steer(G(2.6f, 0f), V2(1, 0), 0.5f, false, G(8f, -1.5f), out _);
        Check("dolasma: hedef asagidaysa asagi", sk3.y < -0.5f, sk3.ToString());
        // Tedirgin olmayan (Vahsi) bantta bosluga yurumeye devam eder, yalniz kenara cok yaklasinca dolasir.
        Vector2 wild = RiftAwareness.Steer(G(1.6f, 0f), V2(1, 0), 0.5f, false, null, out float ws);
        Check("Vahsi: bantta bosluga yurur, hiz tam", Near(wild.x, 1f) && Near(ws, 1f));
        // Bosluktan uzaklasan: yon ayni, hiz tam.
        Vector2 away = RiftAwareness.Steer(G(2.4f, 0f), V2(-1, 0), 0.5f, true, null, out float sa);
        Check("bosluktan uzaklasirken yon ayni ve hiz tam", Near(away.x, -1f) && Near(sa, 1f));

        // Saldiri atilmasi kenarda kisalir: bitis kenara 1,1 m'den yakin olmaz.
        float full = RiftAwareness.ClampLunge(G(-3f, 0f), V2(1, 0), 2f);
        Check("uzakta atilma tam", Near(full, 2f));
        float cut = RiftAwareness.ClampLunge(G(0.5f, 0f), V2(1, 0), 2f);
        float endEdge = EnemyFieldPoints.HazardEdge(G(0.5f, 0f) + V2(cut, 0), out _);
        Check("kenara dogru atilma kisalir", cut < 2f && cut > 0f, "cut=" + cut);
        Check("kisalan atilmanin bitisi kenara >= 1,1 m", endEdge >= RiftAwareness.LungeEdge - 0.2f, "kenar=" + endEdge);
        float side = RiftAwareness.ClampLunge(G(0.5f, 0f), V2(0, 1), 1.5f);
        Check("kenara paralel atilma kisalmaz", Near(side, 1.5f), "side=" + side);
        Check("kenardan uzaklasan atilma kisalmaz", Near(RiftAwareness.ClampLunge(G(2.5f, 0f), V2(-1, 0), 1.5f), 1.5f));

        // Sikistirma: oyuncu kenara yakinsa aci bosluk merkezinin tersine.
        Check("oyuncu uzaktaysa sikistirma yok", !RiftAwareness.TryCornerAngle(G(-4f, 0f), out _));
        Check("oyuncu kenardaysa sikistirma acisi var", RiftAwareness.TryCornerAngle(G(2.4f, 0f), out float ang));
        Check("aci bosluga sirt (180 derece, -x)", Mathf.Abs(Mathf.DeltaAngle(ang, 180f)) < 1f, "aci=" + ang);
        RiftAwareness.TryCornerAngle(G(5f, 3.5f), out float angUp);
        Check("ust kenarda oyuncu: dusman yukaridan (90 derece)", Mathf.Abs(Mathf.DeltaAngle(angUp, 90f)) < 1f, "aci=" + angUp);
        // Bekleme noktasi kenar bandindaysa disari itilir.
        Vector2 kept = RiftAwareness.KeepOffEdge(G(2.5f, 0f));
        Check("bekleme noktasi bandin disina itilir", EnemyFieldPoints.HazardEdge(kept, out _) >= RiftAwareness.CautionBand - 1e-3f);
        Vector2 untouched = RiftAwareness.KeepOffEdge(G(-3f, 0f));
        Check("uzaktaki bekleme noktasi degismez", Near(untouched.x, -3f) && Near(untouched.y, 0f));

        // Iki bosluk: en yakini secilir.
        EnemyFieldPoints.AddHazard(8, V2(-6, 0), 1f, YS);
        EnemyFieldPoints.HazardEdge(G(-4f, 0f), out int nearest);
        Check("iki bosluktan en yakini", nearest == 1);
        Eq("sahibine gore kaldirma", 1, EnemyFieldPoints.Remove(8));
        Eq("ilk sahip kalir", 1, EnemyFieldPoints.Count);

        // Toplanma (Rally) noktasi: gecerli olani bulunur, suresi dolan bulunmaz; bosluk sayilmaz.
        float hs = -100f;
        Check("aciya yakin dusman beklemez", !RiftAwareness.HoldBeforeStrike(20f, 10f, ref hs) && Near(hs, -100f));
        bool h0 = RiftAwareness.HoldBeforeStrike(90f, 10f, ref hs);
        bool h1 = RiftAwareness.HoldBeforeStrike(90f, 10f + RiftAwareness.CornerHold - 0.05f, ref hs);
        bool h2 = RiftAwareness.HoldBeforeStrike(90f, 10f + RiftAwareness.CornerHold + 0.05f, ref hs);
        bool h3 = RiftAwareness.HoldBeforeStrike(90f, 10f + RiftAwareness.CornerHold + RiftAwareness.CornerFree + 0.05f, ref hs);
        Check("acidan uzak dusman once bekler, sonra serbest saldirir, pencere yeniden acilir", h0 && h1 && !h2 && h3,
            h0 + "/" + h1 + "/" + h2 + "/" + h3);
        // Oyuncunun acik yonu 0 derece, bosluk 180'de. 160 derecedeki dusman -40'a giderken en kisa yol 180'den gecer; gecmemeli.
        float a1 = RiftAwareness.StepAroundOpenSide(160f, 0f, -40f, 30f);
        Check("yan adim bosluk yonunden degil acik taraftan dolasir", Near(Mathf.DeltaAngle(0f, a1), 130f, 1e-3f), "aci=" + a1);
        float a2 = RiftAwareness.StepAroundOpenSide(-170f, 0f, 40f, 30f);
        Check("ters yanda da acik taraftan dolasir", Near(Mathf.DeltaAngle(0f, a2), -140f, 1e-3f), "aci=" + a2);
        Check("hedefe yakinsa hedefte durur", Near(RiftAwareness.StepAroundOpenSide(35f, 0f, 40f, 30f), 40f, 1e-3f));
        Check("adimin alt siniri: 3,5 m yaricapta 0,35 m yay ~5,7 derece", Near(RiftAwareness.MinStepDegrees(3.5f), 5.7296f, 1e-3f),
            "derece=" + RiftAwareness.MinStepDegrees(3.5f));
        Check("aciya ulasinca pencere sifirlanir", !RiftAwareness.HoldBeforeStrike(10f, 12f, ref hs) && Near(hs, -100f));
        Check("rally yokken bulunmaz", !EnemyFieldPoints.TryNearestRally(V2(0, 0), 1f, out _, out _));
        EnemyFieldPoints.AddRally(9, V2(0, 4), 0.5f, YS, until: 10f);
        Check("rally bulunur (oyun duzlemine cevrilir)", EnemyFieldPoints.TryNearestRally(V2(0, 0), 5f, out Vector2 rp, out float rr)
            && Near(rp.y, 4f * SinE, 1e-3f) && Near(rr, 0.5f));
        Check("suresi dolan rally bulunmaz", !EnemyFieldPoints.TryNearestRally(V2(0, 0), 11f, out _, out _));
        Check("rally bosluk sayilmaz", EnemyFieldPoints.HazardEdge(G(0, 4), out int ri) > 0f && ri == 0);
        EnemyFieldPoints.Clear();
        Eq("temizlenir", 0, EnemyFieldPoints.Count);
    }

    private static void VahsiDevData()
    {
        string P = Path.Combine(Kok(), "Assets", "_Project");
        string so = Path.Combine(P, "ScriptableObjects");
        string Guid(string ad) => Regex.Match(File.ReadAllText(Path.Combine(so, "Enemies", "Normal", "Enemy_" + ad + ".asset.meta")), "guid: ([0-9a-f]{32})").Groups[1].Value;
        string vahsi = Guid("Berserker"), dev = Guid("Colossus");
        string vasset = File.ReadAllText(Path.Combine(so, "Enemies", "Normal", "Enemy_Berserker.asset"));
        float taban = float.Parse(Regex.Match(vasset, @"\n  damage: ([0-9.]+)").Groups[1].Value, CultureInfo.InvariantCulture);
        Eq("Vahsi taban hasari 18", 18f, taban);

        // Vahsi'nin bes ana hamlesi agir bantta (18-25; ekranda yuvarlanan deger). Denge betiginin okudugu yolla okunur.
        string lib = File.ReadAllText(Path.Combine(P, "Scripts", "Enemy", "Brain", "EnemyMoveLibrary.cs"));
        string blok = Regex.Match(lib, @"public static List<AttackDefinition> Berserker\(\)(.*?)\n    \}", RegexOptions.Singleline).Groups[1].Value;
        var hamle = Regex.Matches(blok, @"\bA\(""(\w+)"",\s*\w+,\s*ThreatWeight\.(\w+),((?:\s*[-0-9.]+f,){7})\s*([-0-9.]+)f")
            .Cast<Match>().ToDictionary(m => m.Groups[1].Value, m => float.Parse(m.Groups[4].Value, CultureInfo.InvariantCulture));
        Eq("Vahsi 8 hamle", 8, hamle.Count);
        foreach (var h in hamle)
        {
            float d = (float)Math.Round(taban * h.Value, 1);
            Check("Vahsi " + h.Key + " agir bantta (" + d + ")", d >= 18f && d <= 25f);
        }
        Check("zincir yukselir (1 < 2 < 3)", hamle["chain1"] < hamle["chain2"] && hamle["chain2"] < hamle["chain3"]);

        // Oda yerlesimi: yalniz yarigi olan arenalarda; her yerlesimde dalganin cani kabaca korunur (vahsi_dev_uygula.py).
        string[] odalar = { "Rooms/Room_07", "Rooms/Route/Route_Human_01", "Rooms/Route/Route_Human_03",
            "Rooms/Route/Route_Demon_01", "Rooms/Route/Route_Demon_03" };
        int v = 0, c = 0;
        foreach (string o in odalar)
        {
            string t = File.ReadAllText(Path.Combine(so, o + ".asset"));
            v += Regex.Matches(t, "guid: " + vahsi).Count;
            c += Regex.Matches(t, "guid: " + dev).Count;
        }
        Eq("Vahsi 4 dalgada", 4, v);
        Eq("Dev 3 dalgada", 3, c);
        // Arena eslemesi: bu odalarin hepsi yarikli arenada (fay ya da meydan). Katalog oda -> arena prefab GUID'i.
        string katalog = File.ReadAllText(Path.Combine(P, "AstralSlice", "Data", "AstralArenaCatalog.asset"));
        string arenaDir = Path.Combine(P, "AstralSlice", "Prefabs", "Arenas");
        var arenaAdi = Directory.GetFiles(arenaDir, "*.prefab.meta").ToDictionary(
            f => Regex.Match(File.ReadAllText(f), "guid: ([0-9a-f]{32})").Groups[1].Value, f => Path.GetFileName(f).Replace(".prefab.meta", ""));
        foreach (string o in odalar)
        {
            string ad = Path.GetFileName(o);
            Match m = Regex.Match(katalog, @"- room: " + ad + @"\s*\n\s*arena: \{fileID: -?\d+, guid: ([0-9a-f]{32})");
            string sahne = m.Success && arenaAdi.TryGetValue(m.Groups[1].Value, out string s) ? s : "?";
            Check(ad + " yarikli arenada (" + sahne + ")", sahne.StartsWith("oda_fay") || sahne.StartsWith("oda_meydan"));
        }
        // Hicbir elit/boss odasina ve ortak A/B bolumune girmedi (ilk karsilasma C2).
        foreach (string o in new[] { "Rooms/Room_03", "Rooms/Room_04", "Rooms/Room_05", "Rooms/Room_06", "Rooms/Room_Elite_Ortak" })
        {
            string t = File.ReadAllText(Path.Combine(so, o + ".asset"));
            Check(Path.GetFileName(o) + " Vahsi/Dev icermez", !t.Contains(vahsi) && !t.Contains(dev));
        }
    }
}
