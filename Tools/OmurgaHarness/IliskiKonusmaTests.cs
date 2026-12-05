using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

// 3C konusma akisi (NpcConversation, gercek diyalog dosyalariyla) ve oyun kancalari (Silahtar uyandirma, Ebe yeniden dogus).
public static partial class Program
{
    private static DialogueBook IliskiBook(string id)
    {
        string path = Path.Combine(Kok(), "Assets", "_Project", "Resources", "Iliski", id + ".txt");
        return DialogueBook.Parse(id, File.Exists(path) ? File.ReadAllText(path) : "");
    }

    /// <summary>Konusmayi sonuna kadar oynatir; her secenekte verilen sirayla secer (yoksa 0).</summary>
    private static List<string> PlayThrough(NpcConversation c, params int[] picks)
    {
        var shown = new List<string>();
        int pick = 0;
        for (int guard = 0; guard < 200 && c != null && !c.Done; guard++)
        {
            DialogueStep st = c.Current;
            if (st == null) break;
            if (st.IsChoice) c.Choose(pick < picks.Length ? picks[pick++] : 0);
            else { shown.Add(st.text); c.Advance(); }
        }
        return shown;
    }

    // ───────────────────────── 48 ─────────────────────────
    private static void IliskiKonusma()
    {
        DialogueBook ebe = IliskiBook(NpcIds.Ebe);
        var all = FreshIliski();
        NpcBondState e = all.Get(NpcIds.Ebe);

        // Tanisma: ilk konusma altin tanidik; secim bag ve ani verir, kademe ilerler.
        NpcConversation c = NpcConversation.Begin(ebe, all, NpcIds.Ebe, 0, 7, false);
        Eq("ilk konusma tanisma", "altin:tanidik", c.SceneId);
        List<string> lines = PlayThrough(c, 0);
        Check("tanisma bitti, satir gosterildi", c.Done && lines.Count >= 2);
        Eq("kademe Tanidik", (int)BondTier.Tanidik, e.tier);
        Check("ilerleyen kademe kaydi", c.TiersGained.Contains(BondTier.Tanidik));
        Check("tanisma gorulmus", e.seen.Contains("altin:tanidik") && !e.pending.Contains("altin:tanidik"));

        // Gundelik: gunde bir bag; ayni satir art arda gelmez.
        int bond = e.bond;
        NpcConversation g1 = NpcConversation.Begin(ebe, all, NpcIds.Ebe, 0, 11, false);
        Check("bekleyen yoksa gundelik", g1.IsCasual && g1.Current != null && !g1.Current.IsChoice);
        Check("gundelik gunde bir bag", g1.DailyBondGiven && e.bond == bond + 1);
        string first = g1.Current.text;
        NpcConversation g2 = NpcConversation.Begin(ebe, all, NpcIds.Ebe, 0, 11, false);
        Check("ayni gun ikinci gundelik bag vermez", !g2.DailyBondGiven && e.bond == bond + 1);
        Check("ayni satir art arda gelmez (ayni tohum)", g2.Current.text != first, first);
        Check("gundelik tek adim, ilerletince biter", !g2.Advance() && g2.Done);
        NpcConversation g3 = NpcConversation.Begin(ebe, all, NpcIds.Ebe, 1, 3, false);
        Check("ertesi gun yine bag", g3.DailyBondGiven);

        // Bekleyen gumus once; verisi olmayan atlanir.
        IliskiRules.Queue(e, "gumus:boyle-bir-sahne-yok");
        IliskiRules.Queue(e, "gumus:ilk-olum");
        NpcConversation s1 = NpcConversation.Begin(ebe, all, NpcIds.Ebe, 1, 5, false);
        Eq("bekleyen gumus oynar", "gumus:ilk-olum", s1.SceneId);
        PlayThrough(s1);
        NpcConversation s2 = NpcConversation.Begin(ebe, all, NpcIds.Ebe, 1, 5, false);
        Check("verisi olmayan konusma kuyrugu tikamaz", s2.IsCasual && e.seen.Contains("gumus:boyle-bir-sahne-yok"));

        // Secenek cevaplari ve anlatim isareti.
        IliskiRules.Queue(e, "gumus:ilk-beyaz-sac");
        NpcConversation s3 = NpcConversation.Begin(ebe, all, NpcIds.Ebe, 12, 5, false);
        Check("anlatim satiri isaretli", s3.Current != null && s3.Current.narration);
        int b3 = e.bond;
        List<string> l3 = PlayThrough(s3, 1);
        Check("cevap satirlari secimden sonra gelir", l3.Contains("Bilirim. Ben seçtim."), string.Join(" / ", l3));
        Check("secim etkisi (bag+3)", e.bond == Math.Min(IliskiRules.Cap(e), b3 + 3));

        // Zincir: Lilith emir kagidi -> emir okundu (ayni konusmada).
        DialogueBook lilithBook = IliskiBook(NpcIds.Lilith);
        var a2 = FreshIliski();
        NpcBondState v = a2.Get(NpcIds.Lilith);
        v.unlocked = true;
        v.tier = (int)BondTier.Guven;
        v.bond = 35;
        v.seen.Add("altin:tanidik");
        IliskiRules.Queue(v, "gumus:emir-kagidi");
        NpcConversation z = NpcConversation.Begin(lilithBook, a2, NpcIds.Lilith, 3, 1, false);
        Eq("emir kagidi oynar", "gumus:emir-kagidi", z.SceneId);
        PlayThrough(z, 0, 0);
        Check("zincirlenen sahne ayni konusmada oynadi", z.Played.SequenceEqual(new[] { "gumus:emir-kagidi", "gumus:emir-okundu" }), string.Join(",", z.Played));
        Check("emir okundu bayragi ve gorev 2", a2.HasFlag("emir-okundu") && v.questStep == 2);

        // Romantik secenek isaretli; "aday" ikinci soruyu zincirler.
        var a3 = FreshIliski();
        NpcBondState v3 = a3.Get(NpcIds.Lilith);
        v3.unlocked = true;
        v3.tier = (int)BondTier.Guven;
        v3.bond = 60;
        v3.questStep = 2;
        v3.seen.Add("altin:tanidik");
        IliskiRules.Remember(v3, MemoryKinds.AgirAn, 2);
        IliskiRules.Queue(v3, "altin:yakinlik");
        NpcConversation r = NpcConversation.Begin(lilithBook, a3, NpcIds.Lilith, 5, 1, false);
        while (r.Current != null && !r.Current.IsChoice) r.Advance();
        int romIdx = r.Current.choices.FindIndex(ch => ch.Romantic);
        Check("Yakinlik'ta romantik secenek isaretli", romIdx >= 0);
        r.Choose(romIdx);
        PlayThrough(r, 0);
        Check("romantizm ikinci soru zincirlendi ve 'Kal' secildi", r.Played.Contains("altin:romantizm-kal") && a3.romance == NpcIds.Lilith,
            string.Join(",", r.Played) + " romance=" + a3.romance);
        Eq("Yakinlik kademesi", (int)BondTier.Yakinlik, v3.tier);

        // Kirginken kademe sahnesi acilmaz; kirgin havuzu konusur.
        DialogueBook ayazBook = IliskiBook(NpcIds.Ayaz);
        var a4 = FreshIliski();
        NpcBondState ay = a4.Get(NpcIds.Ayaz);
        ay.tier = (int)BondTier.Tanidik;
        ay.bond = 40;
        ay.questStep = 1;
        ay.seen.Add("altin:tanidik");
        IliskiRules.Queue(ay, "altin:guven");
        IliskiRules.StartGrudge(ay, "sozunu-kestin", 4);
        NpcConversation k1 = NpcConversation.Begin(ayazBook, a4, NpcIds.Ayaz, 4, 2, false);
        Eq("kirginken once kirginlik gumusu", "gumus:kirgin:sozunu-kestin", k1.SceneId);
        PlayThrough(k1);
        NpcConversation k2 = NpcConversation.Begin(ayazBook, a4, NpcIds.Ayaz, 4, 2, false);
        Check("kirginken kademe sahnesi yerine kirgin havuzu", k2.IsCasual && ayazBook.casual.Any(l => l.state == "kirgin" && l.text == k2.Current.text),
            k2.SceneId + " / " + k2.Current?.text);

        // Ozan: son dize gorulen sona gore.
        Eq("son dize: Insan|KillOther", "altin:son-dize-insan-oldur", NpcConversation.FinalVerseScene("Human|KillOther"));
        Eq("son dize: Iblis|SpareOther", "altin:son-dize-iblis-birak", NpcConversation.FinalVerseScene("Demon|SpareOther"));
        Check("son yoksa son dize yok", NpcConversation.FinalVerseScene("") == null);
        DialogueBook ozanBook = IliskiBook(NpcIds.Ozan);
        var a5 = FreshIliski();
        NpcBondState oz = a5.Get(NpcIds.Ozan);
        oz.unlocked = true;
        oz.tier = (int)BondTier.Yakinlik;
        oz.bond = 100;
        oz.questStep = 3;
        oz.seen.Add("altin:tanidik");
        a5.finalVerse = "Demon|SpareOther";
        IliskiRules.Queue(oz, "altin:baglilik");
        NpcConversation o = NpcConversation.Begin(ozanBook, a5, NpcIds.Ozan, 20, 1, false);
        Eq("Ozan Baglilik", "altin:baglilik", o.SceneId);
        List<string> ol = PlayThrough(o);
        Check("son dize sona gore oynadi", o.Played.Contains("altin:son-dize-iblis-birak"), string.Join(",", o.Played));
        Check("son dize metni gosterildi", ol.Any(x => x.Contains("kimse gitmedi")));
        Eq("Ozan Baglilik kademesi", (int)BondTier.Baglilik, oz.tier);

        // Ebe yeniden dogus verisi ve gecisleri.
        Check("Ebe dogus havuzu (>=6)", ebe.battle.Count(l => l.battleEvent == "dogus") >= 6);
        Check("ad yazilinca bir kez 'kendin dogdun'", ebe.Scene("gumus:dogus-kendin") != null);
        var a6 = FreshIliski();
        Eq("ad yazilmadan: tutuldu", "tutuldu", IliskiRules.RebirthScene(a6));
        a6.heroName = "Deneme";
        IliskiRules.WriteName(a6, 9);
        Eq("ad yazildi: ilk dogus kendin", "kendin", IliskiRules.RebirthScene(a6));
        a6.selfBirthSeen = true;
        Eq("sonra: Ebe tutmaz", "yok", IliskiRules.RebirthScene(a6));
        string fill = DialoguePicker.PickBattle(ebe, a6.Get(NpcIds.Ebe), a6, "dogus", 7, null);
        Check("dogus satiri degiskenle dolar ({gun})", fill != null && !fill.Contains("{"));

        // Silahtar: uyandirma kancasi (WeaponProgressionService cagirir).
        var a7 = FreshIliski();
        NpcBondState sil = a7.Get(NpcIds.Silahtar);
        IliskiRules.NoteAwakenAttempt(a7, 5, 1f, true);
        Check("ilk basarili uyandirma gumusu", sil.pending.Contains("gumus:ilk-uyandirma"));
        Check("%100 deneme zorlama sayilmaz", a7.forceAwakenCount == 0);
        IliskiRules.NoteAwakenAttempt(a7, 5, 0.4f, false);
        bool g = IliskiRules.NoteAwakenAttempt(a7, 5, 0.6f, false);
        Check("iki zorlama: kirginlik yok", !g && !sil.Grudging);
        Check("ucuncu zorlama ayni gun: Demiri dinlemiyorsun", IliskiRules.NoteAwakenAttempt(a7, 5, 0.5f, false) && sil.grudge == "demiri-dinlemiyorsun");
        var a8 = FreshIliski();
        IliskiRules.NoteAwakenAttempt(a8, 1, 0.5f, false);
        IliskiRules.NoteAwakenAttempt(a8, 1, 0.5f, false);
        IliskiRules.NoteAwakenAttempt(a8, 2, 0.5f, false);
        Check("gun degisince sayac sifirlanir", !a8.Get(NpcIds.Silahtar).Grudging && a8.forceAwakenCount == 1);
        Check("Demirci bonusu yalniz eli cekince", IliskiRules.SmithSuccessBonus(a8) == 0f);
        IliskiRules.ChooseDoorframe(a8, true);
        Check("Demirci bonusu +%5", Math.Abs(IliskiRules.SmithSuccessBonus(a8) - 0.05f) < 1e-6f);

        // Bos/gecersiz girdiler.
        Check("kitap yoksa konusma yok", NpcConversation.Begin(null, all, NpcIds.Ebe, 0, 0, false) == null);
        var empty = DialogueBook.Parse(NpcIds.Elyra, "");
        NpcConversation ce = NpcConversation.Begin(empty, FreshIliski(), NpcIds.Elyra, 0, 0, false);
        Check("bos kitap: '...' satiri", ce.IsCasual && ce.Current.text == "...");
    }
}
