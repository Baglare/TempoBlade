using System;
using System.Collections.Generic;
using System.Linq;

// 3B donan saniye: an secimi, tavanlar, bilinen tehdit, kayit ve defter baglari.
public static partial class Program
{
    private static DonanSaniyeTehdit Tehdit(string owner, bool parryable = true, bool area = false, bool projectile = false,
        bool sealedElite = false, float age = 0.2f, float left = 0.4f)
    {
        return new DonanSaniyeTehdit { ownerKey = owner, parryable = parryable, area = area, projectile = projectile,
            sealedElite = sealedElite, age = age, timeToHit = left };
    }

    // ───────────────────────── 3B-1 ─────────────────────────
    private static void DonanSecim()
    {
        DonanSaniyeAyar ay = DonanSaniyeAyar.Default;
        IList<DonanSaniyeAn> anlar = DonanSaniyeRules.Anlar;
        var s = new TempoPediaSaveState();
        Eq("Er'in Parry'lenir kesigi: Er ani", DonanSaniyeRules.Er, DonanSaniyeRules.Pick(anlar, Tehdit("Enemy_Melee"), s, ay)?.id);
        Eq("Er'in kizil darbesi Er ani degil, kizil ani", DonanSaniyeRules.Kizil,
            DonanSaniyeRules.Pick(anlar, Tehdit("Enemy_Melee", parryable: false), s, ay)?.id);
        Eq("Duellocunun kizil inisi: kizil", DonanSaniyeRules.Kizil, DonanSaniyeRules.Pick(anlar, Tehdit("Enemy_Duelist", false), s, ay)?.id);
        Check("Duellocunun Parry'lenir darbesi: an yok", DonanSaniyeRules.Pick(anlar, Tehdit("Enemy_Duelist"), s, ay) == null);
        Eq("Ors'un kizil darbesi: Ors ani (ozel olan kazanir)", DonanSaniyeRules.Ors,
            DonanSaniyeRules.Pick(anlar, Tehdit("Enemy_OrsParcasi", false), s, ay)?.id);
        Check("Ors'un Parry'lenir darbesi: an yok", DonanSaniyeRules.Pick(anlar, Tehdit("Enemy_OrsParcasi"), s, ay) == null);
        Eq("Kor'un alan fitili: Kor", DonanSaniyeRules.Kor, DonanSaniyeRules.Pick(anlar, Tehdit("Enemy_Kamikaze", false, area: true), s, ay)?.id);
        Check("alan tehdidi kizil ani almaz", DonanSaniyeRules.Pick(anlar, Tehdit("Enemy_Trapper", false, area: true), s, ay) == null);
        Check("Parry'lenmez mermi kizil ani almaz", DonanSaniyeRules.Pick(anlar, Tehdit("Enemy_Trapper", false, projectile: true), s, ay) == null);
        Eq("Muhurlu elit (Duellocu) kizil darbede bile Muhurlu ani", DonanSaniyeRules.Muhurlu,
            DonanSaniyeRules.Pick(anlar, Tehdit("Enemy_Duelist", false, sealedElite: true), s, ay)?.id);
        Eq("Muhurlu Er'in Parry'lenir kesigi de Muhurlu", DonanSaniyeRules.Muhurlu,
            DonanSaniyeRules.Pick(anlar, Tehdit("Enemy_Melee", sealedElite: true), s, ay)?.id);
        Eq("Atilgan", DonanSaniyeRules.Atilgan, DonanSaniyeRules.Pick(anlar, Tehdit("Enemy_Dasher"), s, ay)?.id);
        Eq("Buyucu (Parry'lenmez buyu de)", DonanSaniyeRules.Buyucu, DonanSaniyeRules.Pick(anlar, Tehdit("Enemy_Caster", false), s, ay)?.id);
        Eq("Nisanci", DonanSaniyeRules.Nisanci, DonanSaniyeRules.Pick(anlar, Tehdit("Enemy_Deadeye"), s, ay)?.id);
        Eq("Suikastci", DonanSaniyeRules.Suikastci, DonanSaniyeRules.Pick(anlar, Tehdit("Enemy_Assassin"), s, ay)?.id);
        Eq("Muhafiz (kizil ceza vurusu da)", DonanSaniyeRules.Muhafiz, DonanSaniyeRules.Pick(anlar, Tehdit("Enemy_Warden", false), s, ay)?.id);
        Check("bilinmeyen tur, Parry'lenir: an yok", DonanSaniyeRules.Pick(anlar, Tehdit("Enemy_Resonator"), s, ay) == null);

        // Isaret ekranda mi, tepki payi var mi.
        Check("uyari yeni acildi: bekle", !DonanSaniyeRules.Ready(Tehdit("Enemy_Melee", age: 0.05f), ay));
        Check("darbeye cok az kaldi: durma", !DonanSaniyeRules.Ready(Tehdit("Enemy_Melee", left: 0.1f), ay));
        Check("okunur ve pay var: dur", DonanSaniyeRules.Ready(Tehdit("Enemy_Melee"), ay));

        // Gosterilen an bir daha gelmez; ozel an bittiyse genele dusulmez.
        Check("Er gosterildi", DonanSaniyeRules.MarkShown(s, DonanSaniyeRules.Get(DonanSaniyeRules.Er)));
        Check("ikinci isaret bir sey degistirmez", !DonanSaniyeRules.MarkShown(s, DonanSaniyeRules.Get(DonanSaniyeRules.Er)));
        Check("Er bir daha yok", DonanSaniyeRules.Pick(anlar, Tehdit("Enemy_Melee"), s, ay) == null);
        DonanSaniyeRules.MarkShown(s, DonanSaniyeRules.Get(DonanSaniyeRules.Ors));
        Check("Ors gosterildikten sonra Ors kizili kizil anini almaz", DonanSaniyeRules.Pick(anlar, Tehdit("Enemy_OrsParcasi", false), s, ay) == null);
        Eq("kizil hala bekliyor (Duellocu)", DonanSaniyeRules.Kizil, DonanSaniyeRules.Pick(anlar, Tehdit("Enemy_Duelist", false), s, ay)?.id);
        Eq("sayac iki", 2, s.Count(DonanSaniyeRules.ShownCount));
        Eq("defter notu sayaci", 1, s.Count(DonanSaniyeRules.LineKey(DonanSaniyeRules.Er)));
    }

    // ───────────────────────── 3B-2 ─────────────────────────
    private static void DonanTavan()
    {
        DonanSaniyeAyar ay = DonanSaniyeAyar.Default;
        var s = new TempoPediaSaveState();
        Eq("en cok 10 an", 10, ay.maxMoments);
        Check("tanimli an sayisi ~10 (8..10)", DonanSaniyeRules.Anlar.Length >= 8 && DonanSaniyeRules.Anlar.Length <= ay.maxMoments,
            DonanSaniyeRules.Anlar.Length.ToString());
        Check("ayar kapali: yok", !DonanSaniyeRules.Eligible(false, s, ay, 0, 0, -1f));
        Check("ilk kosu, ilk an: var", DonanSaniyeRules.Eligible(true, s, ay, 0, 0, -1f));
        Check("4. kosu: var", DonanSaniyeRules.Eligible(true, s, ay, ay.maxRuns - 1, 0, -1f));
        Check("ilk kosular bitti: yok", !DonanSaniyeRules.Eligible(true, s, ay, ay.maxRuns, 0, -1f));
        Check("kosu tavani: yok", !DonanSaniyeRules.Eligible(true, s, ay, 0, ay.perRunCap, -1f));
        Check("son andan hemen sonra: yok", !DonanSaniyeRules.Eligible(true, s, ay, 0, 1, ay.minGapSeconds - 1f));
        Check("aralik dolunca: var", DonanSaniyeRules.Eligible(true, s, ay, 0, 1, ay.minGapSeconds));
        foreach (DonanSaniyeAn a in DonanSaniyeRules.Anlar) DonanSaniyeRules.MarkShown(s, a);
        Check("butun anlar gosterildi: toplam tavan", s.Count(DonanSaniyeRules.ShownCount) == DonanSaniyeRules.Anlar.Length
            && (DonanSaniyeRules.Anlar.Length < ay.maxMoments || !DonanSaniyeRules.Eligible(true, s, ay, 0, 0, -1f)));
        s.Add(DonanSaniyeRules.ShownCount, 50);
        Check("sayac tavani asinca yok", !DonanSaniyeRules.Eligible(true, s, ay, 0, 0, -1f));

        // Yeniden goster: bayraklar ve tavan silinir, ilk kosular o anki kosudan sayilir; defter notlari kalir.
        int removed = DonanSaniyeRules.ResetShown(s, 12);
        Eq("silinen bayrak", DonanSaniyeRules.Anlar.Length, removed);
        Check("yeniden: 12. kosuda yine var", DonanSaniyeRules.Eligible(true, s, ay, 12, 0, -1f));
        Check("taban + 5 kosu sonra yok", !DonanSaniyeRules.Eligible(true, s, ay, 12 + ay.maxRuns, 0, -1f));
        Check("defter notu kaldi", s.Count(DonanSaniyeRules.LineKey(DonanSaniyeRules.Er)) == 1);
        Eq("Er yeniden secilir", DonanSaniyeRules.Er, DonanSaniyeRules.Pick(DonanSaniyeRules.Anlar, Tehdit("Enemy_Melee"), s, ay)?.id);
        DonanSaniyeRules.ResetShown(s, 3);
        Check("ikinci sifirlama tabani yeniler (3)", DonanSaniyeRules.Eligible(true, s, ay, 7, 0, -1f) && !DonanSaniyeRules.Eligible(true, s, ay, 8, 0, -1f));
    }

    // ───────────────────────── 3B-3 ─────────────────────────
    // K60 (kullanici karari 2026-12-08): "turden 8 oldurme = biliniyor" kurali kalkti. Oldurme yalniz "karsilasildi"
    // kanitidir. Eski kayitta oldurmeyle kapanmis an (an.bilinen bayragi) kapali KALIR ama gosterildi/ogrenildi okunmaz.
    // Ogrenmeyle (mekanik basari) kapanma: KararEgitimTests.
    private static void DonanBilinen()
    {
        DonanSaniyeAyar ay = DonanSaniyeAyar.Default;
        DonanSaniyeAn er = DonanSaniyeRules.Get(DonanSaniyeRules.Er);
        var s = new TempoPediaSaveState();
        s.Add(PediaRules.KillKey("Enemy_Melee"), 500);
        Eq("cok olduren de Er anini gorur (oldurme ogrenme degil)", DonanSaniyeRules.Er,
            DonanSaniyeRules.Pick(DonanSaniyeRules.Anlar, Tehdit("Enemy_Melee"), s, ay)?.id);
        Check("oldurmeyle sessiz kapanma yok", DonanSaniyeRules.KnownMatch(DonanSaniyeRules.Anlar, Tehdit("Enemy_Melee"), s, ay) == null);

        // Eski kayit: bayrak ve defter notu eski kuralla (oldurme) yazilmis.
        var old = new TempoPediaSaveState();
        old.Add(PediaRules.KillKey("Enemy_Melee"), 8);
        old.SetFlag(DonanSaniyeRules.KnownFlag(DonanSaniyeRules.Er));
        old.Raise(DonanSaniyeRules.LineKey(DonanSaniyeRules.Er), 1);
        Check("eski kayitta kapanmis an kapali kalir (surpriz donma yok)", DonanSaniyeRules.Done(er, old)
            && DonanSaniyeRules.Pick(DonanSaniyeRules.Anlar, Tehdit("Enemy_Melee"), old, ay) == null);
        Check("eski kapanis karsilasildi okunur", DonanSaniyeRules.Encountered(er, old));
        Check("eski kapanis gosterildi okunmaz", !DonanSaniyeRules.Shown(er, old));
        Check("eski kapanis ogrenildi okunmaz (basari uydurulmaz)", !DonanSaniyeRules.Learned(er, old));
        Eq("tavana sayilmamis", 0, old.Count(DonanSaniyeRules.ShownCount));
        Eq("defter notu yazili kalir", 1, old.Count(DonanSaniyeRules.LineKey(DonanSaniyeRules.Er)));
        Check("kapanan ikinci kez kapanmaz", !DonanSaniyeRules.MarkKnown(old, er));
        Check("kapanan bir daha eslesmez", DonanSaniyeRules.KnownMatch(DonanSaniyeRules.Anlar, Tehdit("Enemy_Melee"), old, ay) == null);
        Check("turu olmayan an (kizil) oldurmeyle kapanmaz",
            DonanSaniyeRules.KnownMatch(DonanSaniyeRules.Anlar, Tehdit("Enemy_Duelist", false), s, ay) == null);
    }

    // ───────────────────────── 3B-4 ─────────────────────────
    private static void DonanDefter()
    {
        PediaTuning tun = PediaTuning.Default;
        foreach (DonanSaniyeAn a in DonanSaniyeRules.Anlar)
        {
            Check("kart dolu: " + a.id, !string.IsNullOrWhiteSpace(a.title) && !string.IsNullOrWhiteSpace(a.line));
            Check("kart kisa (<= 80 harf): " + a.id, a.line.Length <= 80, a.line.Length.ToString());
            int words = a.line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Length;
            Check("kart tek satirlik soz (<= 14 kelime): " + a.id, words <= 14, words.ToString());
            PediaPage p = TempoPediaCatalog.Get(a.pageId);
            Check("sayfa var: " + a.pageId, p != null);
            if (p == null) continue;
            int idx = p.lines.FindIndex(l => l.gate == PediaGate.Moment && l.counter == DonanSaniyeRules.LineKey(a.id));
            Check("sayfada kenar notu: " + a.id, idx >= 0 && p.lines[idx].voice == PediaVoice.Kenar && p.lines[idx].text.Contains(a.line));
            if (idx < 0) continue;
            PediaLine line = p.lines[idx];
            Check("not gizli (iz yok): " + a.id, !PediaRules.LineVisibleLocked(line, tun));
            var s = new TempoPediaSaveState();
            if (!string.IsNullOrEmpty(p.openFlag)) s.SetFlag(p.openFlag);
            Check("an olmadan not yazili degil: " + a.id, !PediaRules.LineOpen(p, line, s, tun));
            Eq("ilerleme 0 (iz cizmez): " + a.id, 0f, PediaRules.Progress(p, line, s, tun));
            DonanSaniyeRules.MarkShown(s, a);
            Check("an sonrasi not yazili: " + a.id, PediaRules.LineOpen(p, line, s, tun));
            Check("okunmamis sayilir: " + a.id, PediaRules.Unread(p, s, tun) > 0);
            if (!string.IsNullOrEmpty(a.trialId))
            {
                PediaTrial t = TempoPediaCatalog.Trial(a.trialId);
                Check("alistirma var: " + a.trialId, t != null);
                Check("sayfa Dene tasir: " + a.id, p.trialId == a.trialId || (p.trialId != null && TempoPediaCatalog.Trial(p.trialId) != null));
            }
            else Check("Dene'siz an yalniz Muhurlu (Hub'da canlanamaz): " + a.id, a.id == DonanSaniyeRules.Muhurlu);
        }
        Check("an kimlikleri tekil", DonanSaniyeRules.Anlar.Select(a => a.id).Distinct().Count() == DonanSaniyeRules.Anlar.Length);

        // Yeni alistirmalar: sira yok, kendi izi, yankisi ve olgu anahtari.
        foreach (PediaTrial t in TempoPediaCatalog.Trials.Where(x => x.track == TempoPediaCatalog.TrackMoment))
        {
            Check("donan saniye alistirmasi sirasiz: " + t.id, string.IsNullOrEmpty(t.requires) && PediaRules.TrialAvailable(t, new TempoPediaSaveState()));
            Check("alistirma sayfasi var: " + t.id, TempoPediaCatalog.Pages.Any(pg => pg.trialId == t.id));
        }
        PediaTrial red = TempoPediaCatalog.Trial(TempoPediaCatalog.TrialRed);
        Check("kizil alistirmasina yalniz kizil Dash sayilir", PediaRules.TrialCounts(red, PediaRules.KeyDodgeRed) && !PediaRules.TrialCounts(red, PediaRules.KeyDodge));
        PediaTrial area = TempoPediaCatalog.Trial(TempoPediaCatalog.TrialArea);
        Check("alan alistirmasina yalniz alandan Dash", PediaRules.TrialCounts(area, PediaRules.KeyDodgeArea) && !PediaRules.TrialCounts(area, PediaRules.KeyDodgeRed));
        Check("Saptirma sayfasi mermili yankiyi tasir (2B'den kalan)", TempoPediaCatalog.Get("mekanik.saptirma")?.trialId == TempoPediaCatalog.TrialDeflect);
        var st = new TempoPediaSaveState();
        st.MarkTrialDone(TempoPediaCatalog.TrialParry);
        Eq("Temel Savas sirasi donan saniye alistirmalarina karismaz", TempoPediaCatalog.TrialDash,
            PediaRules.NextTrial(TempoPediaCatalog.Trials, st, TempoPediaCatalog.TrackBasic)?.id);

        // Kart yeri: tehdidi de oyuncuyu da ortmez, ekranda kalir.
        const float W = 0.41f, H = 0.19f, BW = 0.085f, BH = 0.15f, G = 0.04f;
        bool Clear(float cx, float cy, float tx, float ty, float px, float py) =>
            !(Math.Abs(cx - tx) < W / 2 + BW && Math.Abs(cy - ty) < H / 2 + BH)
            && !(Math.Abs(cx - px) < W / 2 + BW && Math.Abs(cy - py) < H / 2 + BH);
        bool OnScreen(float cx, float cy) => cx - W / 2 >= 0f && cx + W / 2 <= 1f && cy - H / 2 >= 0f && cy + H / 2 <= 1f;
        DonanSaniyeRules.CardAnchor(0.3f, 0.5f, 0.2f, 0.5f, W, H, BW, BH, G, out float x1, out float y1);
        Check("oyuncu solda: kart tehdidin saginda", x1 > 0.3f && Clear(x1, y1, 0.3f, 0.5f, 0.2f, 0.5f) && OnScreen(x1, y1));
        // 3B ekran goruntusundeki durum: tehdit sagda, oyuncu hemen solunda; eski kural karti oyuncunun ustune koyuyordu.
        DonanSaniyeRules.CardAnchor(0.84f, 0.53f, 0.74f, 0.55f, W, H, BW, BH, G, out float x2, out float y2);
        Check("tehdit sag kenarda, oyuncu yaninda: kart ikisini de ortmez", Clear(x2, y2, 0.84f, 0.53f, 0.74f, 0.55f) && OnScreen(x2, y2));
        Check("sag yan sigmazsa alta ya da uste gecer", Math.Abs(y2 - 0.53f) > H / 2);
        DonanSaniyeRules.CardAnchor(0.5f, 0.2f, 0.42f, 0.2f, W, H, BW, BH, G, out float x3, out float y3);
        Check("asagida yer yoksa kart yukarida ya da yanda", Clear(x3, y3, 0.5f, 0.2f, 0.42f, 0.2f) && OnScreen(x3, y3));
        DonanSaniyeRules.CardAnchor(0.02f, 0.98f, 0.02f, 0.98f, W, H, BW, BH, G, out float x4, out float y4);
        Check("kose: kart ekrandan tasmaz", OnScreen(x4, y4));
        DonanSaniyeRules.CardAnchor(0.2f, 0.5f, 0.2f, 0.5f, W, H, BW, BH, G, out float x5, out float _);
        Check("oyuncu bilinmiyor: kart genis yana acilir", x5 > 0.2f);
    }
}
