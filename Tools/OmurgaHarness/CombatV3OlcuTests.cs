using System;
using System.Collections.Generic;

// Combat V3 P9: Olcu (gecici V ve geri alma, zorunlu bekleme Es degil, kalibi bozan olgular, nota yuklemi) ve Insan Kalbi
// yuklem tablosu (eylem basina bir adim). Saf kurallar; calisma katmani ComboPatternTracker / PulseRingController.
public static partial class Program
{
    private static string NotesOf(ComboPatternMatcher m)
    {
        System.Text.StringBuilder sb = new System.Text.StringBuilder();
        for (int i = 0; i < m.Count; i++)
        {
            ComboNote n = m.GetNote(i);
            sb.Append(n == ComboNote.Vurus ? "V" : n == ComboNote.Atilma ? "A" : n == ComboNote.Savusturma ? "S" : n == ComboNote.Carpisma ? "C" : "-");
        }
        return sb.ToString();
    }

    private static void CombatV3Olcu()
    {
        // Gecici V: tampon V'den beri degismediyse tam geri doner.
        ComboPatternMatcher m = new ComboPatternMatcher();
        m.Push(ComboNote.Atilma, 0f);
        ComboPatternMatcher.State before = m.Capture();
        m.Push(ComboNote.Vurus, 0.1f);
        int after = m.Version;
        Eq("V eklendi", "AV", NotesOf(m));
        Check("erken iptal V'yi geri alir", m.RevertAttack(before, after, 0.1f));
        Eq("tampon V'den onceki hal", "A", NotesOf(m));
        Check("savurus acik degil", !m.SwingOpen);

        // Vurgu tamponu sildiyse (Clear) kalip geri gelir.
        m = new ComboPatternMatcher();
        m.Push(ComboNote.Savusturma, 0f);
        m.Push(ComboNote.Vurus, 0.1f);
        m.NotifySwingFinished(0.3f, 0.3f);
        before = m.Capture();
        m.Clear();
        after = m.Version;
        Check("iptal edilen vurgunun kalibi geri gelir", m.RevertAttack(before, after, 0.5f) && NotesOf(m) == "SV");

        // Arada baska nota girdiyse yalniz o V cikar.
        m = new ComboPatternMatcher();
        m.Push(ComboNote.Savusturma, 0f);
        before = m.Capture();
        m.Push(ComboNote.Vurus, 0.1f);
        after = m.Version;
        m.Push(ComboNote.Atilma, 0.12f);
        Check("araya nota girdi: yalniz V cikar", m.RevertAttack(before, after, 0.1f) && NotesOf(m) == "SA", NotesOf(m));
        Check("bilinmeyen V zamani bir sey silmez", !m.RevertAttack(default(ComboPatternMatcher.State), -1, float.NaN) && NotesOf(m) == "SA");

        // Zorunlu bekleme Es degil (her nota icin): A'dan sonra saldiri 0.5'e kadar yasal degilse Es olcumu orada baslar.
        m = new ComboPatternMatcher();
        m.Push(ComboNote.Atilma, 0f);
        m.ExtendAnchor(0.5f, 0.05f);
        NearOk("referans yasal ana kayar", 0.5f, m.Anchor);
        m.Push(ComboNote.Vurus, 0.55f);
        Eq("kilit biter bitmez V: Es yok", "AV", NotesOf(m));
        ComboPatternMatcher plain = new ComboPatternMatcher();
        plain.Push(ComboNote.Atilma, 0f);
        plain.Push(ComboNote.Vurus, 0.55f);
        Eq("kilitsiz ayni bekleme bilincli Es", "A-V", NotesOf(plain));
        m = new ComboPatternMatcher();
        m.Push(ComboNote.Savusturma, 0f);
        m.ExtendAnchor(0.5f, 0.05f);
        m.Push(ComboNote.Vurus, 0.5f + 0.3f);
        Eq("yasal olduktan sonra beklenen sure Es sayilir", "S-V", NotesOf(m));
        m = new ComboPatternMatcher();
        m.Push(ComboNote.Vurus, 0f);
        m.ExtendAnchor(0.9f, 0.05f);
        NearOk("savurus suruyorsa V kurali (NotifySwingFinished) karar verir", 0f, m.Anchor);
        m = new ComboPatternMatcher();
        m.Push(ComboNote.Atilma, 1f);
        m.ExtendAnchor(0.9f, 1.05f);
        NearOk("gecmis yasal an referansi geri almaz", 1f, m.Anchor);
        m = new ComboPatternMatcher();
        m.Push(ComboNote.Atilma, 0f);
        m.ExtendAnchor(1.4f, 0.2f);
        Check("zorunlu bekleme tamponu sifirlamaz", !m.IsExpired(1.6f));

        // Kalibi bozan olgular.
        Check("dusmanin Perfect Parry'si bozar", ComboPatternMatcher.BreaksPattern(CombatFactKind.AttackPerfectParriedByEnemy, false));
        Check("ezici Clash yenilgisi bozar", ComboPatternMatcher.BreaksPattern(CombatFactKind.ClashCrushed, false));
        Check("kirilan gard bozar", ComboPatternMatcher.BreaksPattern(CombatFactKind.PlayerGuardBroken, false));
        Check("savunulmamis agir isabet bozar", ComboPatternMatcher.BreaksPattern(CombatFactKind.HeavyDamageTaken, false));
        Check("Kanli Kabul'le kismi alinan agir isabet bozmaz", !ComboPatternMatcher.BreaksPattern(CombatFactKind.HeavyDamageTaken, true));
        Check("normal dusman Parry'si, blok, hafif hasar ve Gard bozmaz",
            !ComboPatternMatcher.BreaksPattern(CombatFactKind.AttackParriedByEnemy, false)
            && !ComboPatternMatcher.BreaksPattern(CombatFactKind.AttackBlocked, false)
            && !ComboPatternMatcher.BreaksPattern(CombatFactKind.DamageTaken, false)
            && !ComboPatternMatcher.BreaksPattern(CombatFactKind.Guarded, false));

        // Nota yuklemi: Gard, basarisiz savunma ve kaybedilen Clash nota vermez.
        Eq("Parry -> S", ComboNote.Savusturma, ComboPatternMatcher.NoteOf(CombatFactKind.Parry));
        Eq("Kanli Kabul -> S", ComboNote.Savusturma, ComboPatternMatcher.NoteOf(CombatFactKind.BloodAccept));
        Eq("dengeli Clash -> C (kaybedilmemis)", ComboNote.Carpisma, ComboPatternMatcher.NoteOf(CombatFactKind.ClashEven));
        Eq("Gard nota vermez", ComboNote.Es, ComboPatternMatcher.NoteOf(CombatFactKind.Guarded));
        Eq("kaybedilen Clash nota vermez", ComboNote.Es, ComboPatternMatcher.NoteOf(CombatFactKind.ClashLost));
        Eq("ezici yenilgi nota vermez", ComboNote.Es, ComboPatternMatcher.NoteOf(CombatFactKind.ClashCrushed));
        Eq("bosa Parry nota vermez", ComboNote.Es, ComboPatternMatcher.NoteOf(CombatFactKind.ParryWhiffed));
    }

    private static void NearOk(string name, float expected, float actual)
    {
        Check(name, Near(expected, actual), "beklenen=" + expected + " gelen=" + actual);
    }

    private static void CombatV3Heart()
    {
        Check("Insan Kalbi: kacinma ve Perfect Dash", HumanHeartGate.Advances(CombatFactKind.Dodge) && HumanHeartGate.Advances(CombatFactKind.LastMomentDodge));
        Check("Insan Kalbi: kazanilan ve ezici Clash", HumanHeartGate.Advances(CombatFactKind.ClashWon) && HumanHeartGate.Advances(CombatFactKind.ClashOverwhelm));
        Check("Insan Kalbi: Perfect Parry ve normal Parry (plan varsayimi)",
            HumanHeartGate.Advances(CombatFactKind.PerfectParry) && HumanHeartGate.Advances(CombatFactKind.Parry));
        Check("Kanli Kabul adim uretmez", !HumanHeartGate.Advances(CombatFactKind.BloodAccept));
        Check("dengeli Clash, Gard ve basarisiz savunma adim uretmez",
            !HumanHeartGate.Advances(CombatFactKind.ClashEven) && !HumanHeartGate.Advances(CombatFactKind.Guarded)
            && !HumanHeartGate.Advances(CombatFactKind.ParryWhiffed) && !HumanHeartGate.Advances(CombatFactKind.ClashLost));

        HumanHeartGate g = new HumanHeartGate();
        Check("ayni eylem ilk tehdit adim", g.TryStep(CombatFactKind.Parry, 11));
        Check("ayni Parry penceresinin ikinci tehdidi adim degil", !g.TryStep(CombatFactKind.PerfectParry, 11));
        Check("arka arkaya farkli eylem ayri adim (kuresel bekleme yok)", g.TryStep(CombatFactKind.Dodge, 12) && g.TryStep(CombatFactKind.Parry, 13));
        Check("yuklemsiz tur anahtar harcamaz", !g.TryStep(CombatFactKind.BloodAccept, 14) && g.TryStep(CombatFactKind.Parry, 14));
        Check("kimliksiz eylem engellenmez", g.TryStep(CombatFactKind.Parry, 0) && g.TryStep(CombatFactKind.Parry, 0));
        g.Reset();
        Check("sifirlama anahtarlari temizler", g.TryStep(CombatFactKind.Parry, 11));
    }
    // Inceleme P7-9 #5: V gecicidir; taahhutten once iptal edilen saldiri zorla vurguyu (SwordRhythmKit) ve son vurgu
    // bilgisini geri verir (vurgu uygulanmadi).
    private static void CombatV3AccentRevert()
    {
        ComboPattern forced = new ComboPattern { id = "zorla" };
        ComboPattern older = new ComboPattern { id = "eski" };
        AccentMemory before = new AccentMemory { forced = forced, lastPattern = older, lastRoot = 7, lastPerkSourced = false };
        // Iptal edilen saldiri zorla vurguyu tuketti ve son vurguyu kendisi yazdi.
        AccentMemory consumed = new AccentMemory { forced = null, lastPattern = forced, lastRoot = 99, lastPerkSourced = true };
        AccentMemory r = AccentMemory.AfterCancel(before, consumed);
        Check("tuketilen zorla vurgu geri gelir", r.forced == forced);
        Check("son vurgu bilgisi iptal edilen saldiriyi gostermez", r.lastPattern == older && r.lastRoot == 7 && !r.lastPerkSourced);
        ComboPattern fresh = new ComboPattern { id = "yeni" };
        AccentMemory queuedAgain = consumed; queuedAgain.forced = fresh;
        Check("saldiri basladiktan sonra siraya giren yeni zorla vurgu korunur", AccentMemory.AfterCancel(before, queuedAgain).forced == fresh);
        AccentMemory none = new AccentMemory();
        Check("zorla vurgu yoksa yoktan vurgu dogmaz", AccentMemory.AfterCancel(none, none).forced == null);
    }
}
