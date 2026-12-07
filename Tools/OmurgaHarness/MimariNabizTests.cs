using System;
using System.Collections.Generic;

// Kaynak kod incelemesi (2026-12-07) Nabiz hatti: K17 Insan Cakismasi hakki saldirinin taahhudunde kesinlesir (erken iptal
// hak tuketmez), K57 HUD parlamasi halkanin yonune gore gercek adimlanan yuvayi bulur. Saf kurallar; calisma katmani
// PulseRingController / OlcuNabizHUD.
public static partial class Program
{
    private static void MimariNabizCakisma()
    {
        PulseTokenId t;

        // ── Olagan yol: adim -> Vurgu baslar (ayirma) -> taahhut (tuketim) ──
        HumanConflictClaim c = new HumanConflictClaim();
        Check("K17: adim yokken hak yok", !c.Available(0f) && !c.Reserve(1, 0f));
        c.OnStepFired(PulseTokenId.Nefes, 11f);
        Check("K17: ates eden adim hak acar", c.Available(10.5f));
        Check("K17: Vurgu baslarken hak ayrilir", c.Reserve(7, 10.5f) && c.HasReservation);
        Check("K17: ayirma hakki tuketmez", c.Available(10.5f));
        Check("K17: baska kokun taahhudu Cakisma vermez", !c.Commit(8, out t) && c.HasReservation);
        Check("K17: taahhut Cakisma'yi verir", c.Commit(7, out t) && t == PulseTokenId.Nefes);
        Check("K17: taahhutten sonra hak tukenmis", !c.Available(10.6f) && !c.HasReservation);
        Check("K17: ayni adim ikinci Vurgu'ya Cakisma vermez", !c.Reserve(9, 10.7f) && !c.Commit(9, out t));
        Check("K17: ayni kok iki kez taahhut etmez", !c.Commit(7, out t));

        // ── Erken iptal: hak tuketilmez, odul yok; pencere suruyorsa sonraki Vurgu kullanir ──
        HumanConflictClaim e = new HumanConflictClaim();
        e.OnStepFired(PulseTokenId.Durus, 21f);
        e.Reserve(3, 20.2f);
        Check("K17: iptal ayirmayi birakir", e.Cancel(3) && !e.HasReservation);
        Check("K17: iptal edilen saldiri hak tuketmez", e.Available(20.4f));
        Check("K17: iptal edilen kok sonradan taahhut edemez", !e.Commit(3, out t));
        Check("K17: sonraki Vurgu ayni hakki kullanir", e.Reserve(4, 20.6f) && e.Commit(4, out t) && t == PulseTokenId.Durus);
        Check("K17: baska kokun iptali ayirmayi dusurmez",
            Chain(() => { HumanConflictClaim x = new HumanConflictClaim(); x.OnStepFired(PulseTokenId.Okuma, 5f); x.Reserve(11, 4.5f); return !x.Cancel(12) && x.HasReservation; }));

        // ── Pencere basis aninda degerlendirilir: taahhut pencere bittikten sonra gelse de verilir; iptalden sonra sure isler ──
        HumanConflictClaim w = new HumanConflictClaim();
        w.OnStepFired(PulseTokenId.Sogukkanlilik, 31f);
        Check("K17: pencere icinde basilan Vurgu ayirir", w.Reserve(5, 30.95f));
        Check("K17: taahhut pencereden sonra gelse de Cakisma verilir", w.Commit(5, out t) && t == PulseTokenId.Sogukkanlilik);
        HumanConflictClaim late = new HumanConflictClaim();
        late.OnStepFired(PulseTokenId.Nefes, 41f);
        late.Reserve(6, 40.5f);
        late.Cancel(6);
        Check("K17: iptalden sonra pencere bittiyse yeni Vurgu hak alamaz", !late.Reserve(7, 41.2f) && !late.Commit(7, out t));
        Check("K17: pencere disinda baslayan Vurgu ayiramaz",
            Chain(() => { HumanConflictClaim x = new HumanConflictClaim(); x.OnStepFired(PulseTokenId.Nefes, 5f); return !x.Reserve(1, 5.01f); }));

        // ── Kok 0 (Vurgu degil / kalp Cakisma uretemez): ayirma yok ve onceki ayirma duser ──
        HumanConflictClaim z = new HumanConflictClaim();
        z.OnStepFired(PulseTokenId.Nefes, 51f);
        z.Reserve(20, 50.1f);
        Check("K17: yeni saldiri (Vurgu degil) onceki ayirmayi dusurur", !z.Reserve(0, 50.2f) && !z.HasReservation);
        Check("K17: dusen ayirmanin koku taahhut edemez, hak durur", !z.Commit(20, out t) && z.Available(50.3f));
        Check("K17: kok 0 taahhut / iptal eslesmez", !z.Commit(0, out t) && !z.Cancel(0));

        // ── Es / dinlenen adim: onceki adimin hakki tasinmaz ──
        HumanConflictClaim q = new HumanConflictClaim();
        q.OnStepFired(PulseTokenId.Nefes, 61f);
        q.OnStepQuiet();
        Check("K17: sessiz adim hakki kapatir", !q.Available(60.1f) && !q.Reserve(30, 60.1f));

        // ── Hazirlik sirasinda yeni insan adimi (Dash+saldiri): ayrilan adimin Cakisma'si uygulanir, yeni hak durur ──
        HumanConflictClaim n = new HumanConflictClaim();
        n.OnStepFired(PulseTokenId.Nefes, 71f);
        n.Reserve(40, 70.2f);
        n.OnStepFired(PulseTokenId.Durus, 71.3f);
        Check("K17: araya giren adimda eski jetonun Cakisma'si verilir", n.Commit(40, out t) && t == PulseTokenId.Nefes);
        Check("K17: araya giren adimin hakki tuketilmez", n.Available(70.5f));
        Check("K17: yeni adimin hakki sonraki Vurgu'da", n.Reserve(41, 70.6f) && n.Commit(41, out t) && t == PulseTokenId.Durus);
        HumanConflictClaim n2 = new HumanConflictClaim();
        n2.OnStepFired(PulseTokenId.Okuma, 81f);
        n2.Reserve(50, 80.2f);
        n2.OnStepQuiet();
        Check("K17: araya giren sessiz adim ayrilan Cakisma'yi dusurmez", n2.Commit(50, out t) && t == PulseTokenId.Okuma);
        Check("K17: sessiz adimdan sonra yeni hak yok", !n2.Available(80.3f));
    }

    private static bool Chain(Func<bool> f) { return f(); }

    private static void MimariNabizHudYuvasi()
    {
        PulseTokenId[] four = { PulseTokenId.Kivilcim, PulseTokenId.Yarik, PulseTokenId.Patlama, PulseTokenId.Yanki };

        // ── Ileri yon: eski formulle ayni (Head'in bir oncesi) ──
        PulseRing f = new PulseRing(four);
        bool forwardOk = true, legacySame = true;
        for (int i = 0; i < 9; i++)
        {
            PulseStep s = f.Step();
            int n = f.Steps.Count;
            forwardOk &= PulseRing.SteppedSlot(f.Head, f.Direction, n) == s.slot;
            legacySame &= (f.Head - 1 + n) % n == s.slot;
        }
        Check("K57: ileri yonde adimlanan yuva", forwardOk);
        Check("K57: ileri yonde eski formulle ayni", legacySame);

        // ── Ters yon: gercek yuva Head'in bir SONRASI; eski formul yanlis yuvayi veriyordu ──
        PulseRing r = new PulseRing(four);
        r.Step(); r.Step();          // yuva 0, 1
        r.Reverse();
        bool reverseOk = true, legacyWrong = true;
        List<int> slots = new List<int>();
        for (int i = 0; i < 7; i++)
        {
            PulseStep s = r.Step();
            int n = r.Steps.Count;
            slots.Add(s.slot);
            reverseOk &= PulseRing.SteppedSlot(r.Head, r.Direction, n) == s.slot;
            legacyWrong &= (r.Head - 1 + n) % n != s.slot;
        }
        Eq("K57: ters yonde adim sirasi", "0,3,2,1,0,3,2", string.Join(",", slots));
        Check("K57: ters yonde adimlanan yuva", reverseOk);
        Check("K57: eski formul ters yonde yanlis yuvayi gosteriyordu", legacyWrong);

        // ── Adimdan SONRA yon cevrilse de (olay yayimlanmadan once) ayni yuva ──
        PulseRing m = new PulseRing(four);
        m.Step();
        PulseStep last = m.Step();   // yuva 1
        m.Reverse();
        Eq("K57: adimdan sonra ters cevirme yuvayi degistirmez", last.slot, PulseRing.SteppedSlot(m.Head, m.Direction, m.Steps.Count));
        m.Reverse();
        Eq("K57: iki kez cevirme de degistirmez", last.slot, PulseRing.SteppedSlot(m.Head, m.Direction, m.Steps.Count));

        // ── Atlanan Es (Senkop): parlayan yuva adimlanan jeton, atlanan Es degil; iki yonde ──
        PulseRing k = new PulseRing(new[] { PulseTokenId.Kivilcim, PulseTokenId.Es, PulseTokenId.Yarik, PulseTokenId.Patlama });
        k.Step();                    // yuva 0
        PulseStep skip = k.Step(true);
        Check("K57: atlanan Es'ten sonra adimlanan yuva (ileri)", skip.skippedRest && skip.slot == 2
            && PulseRing.SteppedSlot(k.Head, k.Direction, k.Steps.Count) == 2);
        PulseRing kb = new PulseRing(new[] { PulseTokenId.Kivilcim, PulseTokenId.Es, PulseTokenId.Yarik, PulseTokenId.Patlama });
        kb.Step(); kb.Step(); kb.Step();   // yuva 0, 1, 2
        kb.Reverse();                       // siradaki: yuva 1 (Es)
        PulseStep skipBack = kb.Step(true);
        Check("K57: atlanan Es'ten sonra adimlanan yuva (ters)", skipBack.skippedRest && skipBack.slot == 0
            && PulseRing.SteppedSlot(kb.Head, kb.Direction, kb.Steps.Count) == 0);

        // ── Sinirlar ──
        Eq("K57: bos halka", 0, PulseRing.SteppedSlot(0, 1, 0));
        Eq("K57: ileri sarma (Head 0 -> son yuva)", 2, PulseRing.SteppedSlot(0, 1, 3));
        Eq("K57: ters sarma (Head son -> yuva 0)", 0, PulseRing.SteppedSlot(2, -1, 3));
    }
}
