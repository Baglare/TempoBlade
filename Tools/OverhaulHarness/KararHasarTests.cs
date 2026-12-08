using System;
using System.Collections.Generic;

// Kullanici kararlari 2026-12-08, hasar hatti: K08 C (ek hasar etki bazinda siniflanir) ve K04'un kalan kismi (Muhurdar
// armaganlarinin savurus kancasi hazirlikta degil taahhutte). Saf kurallar AstralSlice/OnseziReadRules.cs dosyasinin
// sonundadir (EffectDamagePolicy, SwingCommit). Dusmanin iki hasar yolunun kendisi (EnemyBase.TakeDamage /
// TakeSecondaryDamage) ve ganimet sahipligi Unity'de -tbMuhur ve -tbOnsezi senaryolarinin "K-hasar" bloklariyla denenir.
public static partial class Program
{
    // K08 C: yalniz ana darbenin ayni hedefteki buyutmesi birincil; tetiklenen, yankilanan, zamanla isleyen etki ikincil.
    private static void KararHasarPolicy()
    {
        Eq("Merkez dalgasi ikincil", EffectDamageRoute.Secondary, EffectDamagePolicy.RouteOf(EffectDamageId.OnseziMerkezDalgasi));
        Eq("Onsezi okuma vurusu ana darbenin buyutmesi: birincil", EffectDamageRoute.Primary,
            EffectDamagePolicy.RouteOf(EffectDamageId.OnseziOkumaVurusu));
        Eq("Kum Tasmasi hedefte bitiricinin buyutmesi: birincil", EffectDamageRoute.Primary,
            EffectDamagePolicy.RouteOf(EffectDamageId.KumTasmasiHedef));
        Eq("Kum Tasmasi cevreye sicrayan pay ikincil", EffectDamageRoute.Secondary,
            EffectDamagePolicy.RouteOf(EffectDamageId.KumTasmasiCevre));

        // Her kare isleyen etkiler (birincil yolda her karede sendeleme, kirilma olgusu ve zincir uretiyordu).
        Eq("Agirlasma ezilmesi zamanla isleyen etki", EffectDamageKind.OverTime, EffectDamagePolicy.KindOf(EffectDamageId.AgirlasmaEzilme));
        Eq("Kutle alani zamanla isleyen etki", EffectDamageKind.OverTime, EffectDamagePolicy.KindOf(EffectDamageId.KutleAlan));
        Check("her kare isleyen etkiler ikincil",
            EffectDamagePolicy.IsSecondary(EffectDamageId.AgirlasmaEzilme) && EffectDamagePolicy.IsSecondary(EffectDamageId.KutleAlan));

        // Yanki adli armaganlar Nabiz yankisiyla ayni politikada.
        Eq("Gecikmis Ses yankidir", EffectDamageKind.Echo, EffectDamagePolicy.KindOf(EffectDamageId.GecikmisSes));
        Eq("Dun yankidir", EffectDamageKind.Echo, EffectDamagePolicy.KindOf(EffectDamageId.Dun));
        Check("yankilar ikincil",
            EffectDamagePolicy.IsSecondary(EffectDamageId.GecikmisSes) && EffectDamagePolicy.IsSecondary(EffectDamageId.Dun));

        // Savunmanin, hareketin ve olumun tetikledigi tek seferlik etkiler: savunma kendi kendini besleyemez, Dash bir
        // oyuncu saldirisi degildir.
        EffectDamageId[] triggered =
        {
            EffectDamageId.OrsDonusuDuvar, EffectDamageId.Kivilcim, EffectDamageId.SertAdim, EffectDamageId.IkinciGolge,
            EffectDamageId.KoroKalkani, EffectDamageId.SonSoz, EffectDamageId.AgirlasmaYayilim, EffectDamageId.KuyuAgzi,
            EffectDamageId.Ufuk, EffectDamageId.KumTasmasiCevre, EffectDamageId.OnseziMerkezDalgasi,
        };
        bool allTriggeredSecondary = true;
        foreach (EffectDamageId id in triggered)
            allTriggeredSecondary &= EffectDamagePolicy.KindOf(id) == EffectDamageKind.Triggered && EffectDamagePolicy.IsSecondary(id);
        Check("tetiklenen alan/patlama/sarsinti etkileri ikincil", allTriggeredSecondary);

        // Tek kural butun kimliklerde: birincil yol yalniz ana darbe buyutmesine acik.
        var primaries = new List<EffectDamageId>();
        bool ruleHolds = true;
        int count = 0;
        foreach (EffectDamageId id in Enum.GetValues(typeof(EffectDamageId)))
        {
            count++;
            bool primary = EffectDamagePolicy.RouteOf(id) == EffectDamageRoute.Primary;
            if (primary) primaries.Add(id);
            ruleHolds &= primary == (EffectDamagePolicy.KindOf(id) == EffectDamageKind.MainBlowBonus);
            ruleHolds &= EffectDamagePolicy.IsSecondary(id) != primary;
        }
        Check("birincil yol yalniz ana darbe buyutmesine acik", ruleHolds);
        Eq("envanter: 17 hasar etkisi", 17, count);
        Check("birincil kalan iki etki: okuma vurusu ve Kum Tasmasi hedefi",
            primaries.Count == 2 && primaries.Contains(EffectDamageId.OnseziOkumaVurusu) && primaries.Contains(EffectDamageId.KumTasmasiHedef),
            string.Join(",", primaries));
        Eq("siniflandirilmamis yeni kimlik ikincil baslar (birincil acik karar ister)", EffectDamageRoute.Secondary,
            EffectDamagePolicy.RouteOf((EffectDamageId)9999));

        // Sayisal denge: ikincil yola alinan etki birincil yolun ortuk denge payini tasir (miktar ayni, kirilma yok).
        NearEq("ikincil denge payi birincil yolun ortuk payi (can x 0,65)", 6.5f, EffectDamagePolicy.SecondaryBalance(10f));
        NearEq("pay sabiti", 0.65f, EffectDamagePolicy.ImplicitBalanceShare);
        NearEq("hasarsiz etki denge de vermez", 0f, EffectDamagePolicy.SecondaryBalance(0f));
        NearEq("negatif hasar denge vermez", 0f, EffectDamagePolicy.SecondaryBalance(-4f));
    }

    // K04 (kalan kisim): armaganin savurus kaydi hazirlikta alinir, taahhutte islenir, iptalde duser.
    private static void KararHasarSwingCommit()
    {
        CombatFactBus bus = new CombatFactBus();
        SwingCommit<int> gate = default(SwingCommit<int>);
        var committed = new List<int>(); // taahhut edilen savuruslarin kombo adimi (Ikinci Golge vurusu, ComboStep kaydi)
        bus.OnFact += f =>
        {
            if (!f.IsPrimary) return;
            if (f.kind == CombatFactKind.AttackStarted)
            {
                if (gate.TryCommit(f.rootId, out int step)) committed.Add(step);
            }
            else if (f.kind == CombatFactKind.AttackCancelled) gate.Cancel(f.rootId);
        };

        Check("kurulmamis kapi kayit vermez", !gate.TryCommit(3, out int none) && none == 0);

        // Hazirlik -> taahhut: kayit bir kez islenir.
        long a = bus.NewRoot();
        gate.Arm(a, 0);
        Check("hazirlikta kayit bekler, islenmez", gate.Armed && committed.Count == 0);
        bus.Publish(bus.Primary(CombatFactKind.AttackStarted, a, 0f));
        Check("taahhutte kayit islenir", committed.Count == 1 && committed[0] == 0 && !gate.Armed);
        bus.Publish(bus.Primary(CombatFactKind.AttackStarted, a, 0f));
        Eq("ayni kok ikinci kez islemez", 1, committed.Count);

        // Bas - iptal et - yine bas: eski kod her basista golgeden vuruyordu (taahhutsuz hasar).
        for (int i = 0; i < 5; i++)
        {
            long r = bus.NewRoot();
            gate.Arm(r, 2);
            bus.Publish(bus.Primary(CombatFactKind.AttackCancelled, r, 0f));
            bus.Publish(bus.Primary(CombatFactKind.AttackStarted, r, 0f)); // iptalden sonra gelse de islenmez
        }
        Eq("iptal edilen bes hazirlik hic islenmez", 1, committed.Count);
        Check("iptal edilen 3. adim kombo adimi kaydini degistirmez", committed[committed.Count - 1] == 0 && !gate.Armed);

        // Taahhut edilmeden yerini yenisine birakan savurus islenmez; yenisi islenir.
        long c = bus.NewRoot(), d = bus.NewRoot();
        gate.Arm(c, 1);
        gate.Arm(d, 2);
        bus.Publish(bus.Primary(CombatFactKind.AttackStarted, c, 0f));
        Eq("yerini yenisine birakan savurus islenmez", 1, committed.Count);
        bus.Publish(bus.Primary(CombatFactKind.AttackStarted, d, 0f));
        Check("yeni savurus kendi kaydiyla islenir", committed.Count == 2 && committed[1] == 2);

        // Baska saldirinin iptali bekleyen kaydi dusurmez.
        long e = bus.NewRoot();
        gate.Arm(e, 1);
        bus.Publish(bus.Primary(CombatFactKind.AttackCancelled, d, 0f));
        Check("baska kokun iptali kaydi dusurmez", gate.Armed);
        bus.Publish(bus.Primary(CombatFactKind.AttackStarted, e, 0f));
        Check("kendi taahhudunde islenir", committed.Count == 3 && committed[2] == 1);

        // Ikincil (perk/jeton urunu) saldiri olgusu kapiyi acmaz.
        long g = bus.NewRoot();
        gate.Arm(g, 0);
        bus.Publish(CombatFactBus.Child(bus.Primary(CombatFactKind.AttackStarted, g, 0f), CombatFactKind.AttackStarted));
        Check("ikincil olgu kaydi islemez", committed.Count == 3 && gate.Armed);

        // Koksuz kayit olguyla eslesemez (armagan bu durumda kapiyi kullanmaz, hemen isler).
        gate.Arm(0, 7);
        Check("koksuz kayit taahhut olgusuyla acilmaz", !gate.TryCommit(0, out int zero) && zero == 0);

        // Oyuncu degisti / armagan sokuldu: bekleyen kayit silinir.
        gate.Arm(g, 4);
        gate.Clear();
        Check("temizlenen kapi kayit vermez", !gate.Armed && !gate.TryCommit(g, out int cleared) && cleared == 0);
        Check("temizlenen kapida iptal etkisiz", !gate.Cancel(g));
    }
}
