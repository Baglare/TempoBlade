using System;
using System.Collections.Generic;

// Mimari bulgu duzeltmeleri, arayuz hatti (Docs/design/kaynak-kod-inceleme-6-2026-12-07.md):
// K56 tus atama cakismasi, K62 olum ipucunun hasar baglami, K63 Dene alistirmasinin olgu sahibi.
public static partial class Program
{
    /// <summary>
    /// Varsayilan tus haritasi: PlayerInputActions.inputactions (Gameplay) + TempoKeybinds.ExtraDefaults + sabit tuslar.
    /// Ayarlar panelinin Kontroller sekmesinde kurdugu listeyle ayni bicim.
    /// </summary>
    private static List<TempoKeybindRules.Slot> VarsayilanTusHaritasi()
    {
        var slots = new List<TempoKeybindRules.Slot>
        {
            new TempoKeybindRules.Slot("action:Attack/", "Saldırı", "<Mouse>/leftButton"),
            new TempoKeybindRules.Slot("action:Parry/", "Parry", "<Mouse>/rightButton"),
            new TempoKeybindRules.Slot("action:Dodge/", "Dash", "<Keyboard>/leftShift"),
            new TempoKeybindRules.Slot("action:Finisher/", "İnfaz", "<Keyboard>/space"),
            new TempoKeybindRules.Slot("action:Move/up", "Yukarı", "<Keyboard>/w"),
            new TempoKeybindRules.Slot("action:Move/down", "Aşağı", "<Keyboard>/s"),
            new TempoKeybindRules.Slot("action:Move/left", "Sol", "<Keyboard>/a"),
            new TempoKeybindRules.Slot("action:Move/right", "Sağ", "<Keyboard>/d"),
            new TempoKeybindRules.Slot("extra:Interact", "Etkileşim", "<Keyboard>/e"),
            new TempoKeybindRules.Slot("extra:Stats", "İstatistikler", "<Keyboard>/i"),
            new TempoKeybindRules.Slot("extra:PauseAlt", "Duraklat (ek tuş)", "<Keyboard>/p"),
            new TempoKeybindRules.Slot("extra:Ability", "Silah Yeteneği", "<Keyboard>/q"),
            new TempoKeybindRules.Slot("extra:PatternBook", "Kalıp Defteri", "<Keyboard>/k"),
            new TempoKeybindRules.Slot("extra:PerkTempo", "Tempo Yeteneği", "<Keyboard>/r"),
            new TempoKeybindRules.Slot("extra:PerkForm", "Form Yeteneği", "<Keyboard>/f"),
        };
        slots.AddRange(TempoKeybindRules.Reserved);
        return slots;
    }

    // ───────────────────────── K56 ─────────────────────────
    private static void MimariTusCakismasi()
    {
        List<TempoKeybindRules.Slot> slots = VarsayilanTusHaritasi();
        TempoKeybindRules.Slot hit;

        Eq("yol bicimi: <Keyboard>/leftShift", "keyboard/leftshift", TempoKeybindRules.Normalize("<Keyboard>/leftShift"));
        Eq("yol bicimi: /Keyboard/leftShift ayni", "keyboard/leftshift", TempoKeybindRules.Normalize("/Keyboard/leftShift"));
        Eq("bos yol bos", "", TempoKeybindRules.Normalize(null));
        Check("ayni girdi: bicim ve harf farki onemsiz", TempoKeybindRules.SameInput("<Keyboard>/E", "/Keyboard/e"));
        Check("bos yol hicbir seyle eslesmez", !TempoKeybindRules.SameInput("", ""));
        Check("klavye e ile fare dugmesi ayri", !TempoKeybindRules.SameInput("<Keyboard>/e", "<Mouse>/leftButton"));

        // Varsayilan harita kendi icinde temiz: hicbir yuva baskasinin (ya da sabit tusun) girdisini paylasmaz.
        bool clean = true;
        string dirty = null;
        foreach (TempoKeybindRules.Slot s in slots)
            if (TempoKeybindRules.TryFindConflict(slots, s.id, s.input, out hit)) { clean = false; dirty = s.id + " x " + hit.id; }
        Check("varsayilan haritada cakisma yok", clean, dirty);

        Check("ayni tusa yeniden atama cakisma degil", !TempoKeybindRules.TryFindConflict(slots, "extra:Interact", "<Keyboard>/e", out hit));
        Check("bos tusa atama serbest", !TempoKeybindRules.TryFindConflict(slots, "extra:Interact", "<Keyboard>/g", out hit));
        Check("bos aday cakismaz", !TempoKeybindRules.TryFindConflict(slots, "extra:Interact", "", out hit));

        Check("ek tus TAB'a atanamaz", TempoKeybindRules.TryFindConflict(slots, "extra:Stats", "<Keyboard>/tab", out hit));
        Check("TAB sabit tus olarak bildirilir", hit.reserved && hit.label == "Beceri ağacı", hit.id);
        Check("ek tus Esc'e atanamaz", TempoKeybindRules.TryFindConflict(slots, "extra:PauseAlt", "<Keyboard>/escape", out hit) && hit.reserved);
        Check("ek tus hareket tusuna atanamaz", TempoKeybindRules.TryFindConflict(slots, "extra:Interact", "<Keyboard>/w", out hit));
        Eq("cakisan eylem: Yukari", "action:Move/up", hit.id);
        Check("ek tus baska ek tusa atanamaz", TempoKeybindRules.TryFindConflict(slots, "extra:Ability", "<Keyboard>/f", out hit));
        Eq("cakisan eylem: Form Yetenegi", "extra:PerkForm", hit.id);

        Check("eylem ek tusun girdisine atanamaz", TempoKeybindRules.TryFindConflict(slots, "action:Dodge/", "<Keyboard>/e", out hit));
        Eq("cakisan eylem: Etkilesim", "extra:Interact", hit.id);
        Check("eylem baska eylemin girdisine atanamaz", TempoKeybindRules.TryFindConflict(slots, "action:Parry/", "<Mouse>/leftButton", out hit));
        Eq("cakisan eylem: Saldiri", "action:Attack/", hit.id);
        Check("hareket yonu baska yone atanamaz", TempoKeybindRules.TryFindConflict(slots, "action:Move/up", "<Keyboard>/s", out hit) && hit.id == "action:Move/down");
        Check("eylem TAB'a atanamaz", TempoKeybindRules.TryFindConflict(slots, "action:Finisher/", "<Keyboard>/tab", out hit) && hit.reserved);
        Check("eylem bos tusa atanir", !TempoKeybindRules.TryFindConflict(slots, "action:Dodge/", "<Keyboard>/leftCtrl", out hit));

        // Eski kayitta zaten cakisan atama: sabit tus once soylenir; cakisan yuvanin kendisi baska tusa tasinabilir.
        var eski = new List<TempoKeybindRules.Slot>(slots);
        eski[9] = new TempoKeybindRules.Slot("extra:Stats", "İstatistikler", "<Keyboard>/tab");
        Check("iki eslesmede sabit tus one alinir", TempoKeybindRules.TryFindConflict(eski, "extra:Interact", "<Keyboard>/tab", out hit) && hit.reserved, hit.id);
        Check("eski cakisan yuva baska tusa tasinabilir", !TempoKeybindRules.TryFindConflict(eski, "extra:Stats", "<Keyboard>/j", out hit));
        var atanmamis = new List<TempoKeybindRules.Slot>(slots);
        atanmamis[8] = new TempoKeybindRules.Slot("extra:Interact", "Etkileşim", "");
        Check("atanmamis yuva cakisma uretmez", !TempoKeybindRules.TryFindConflict(atanmamis, "extra:Stats", "<Keyboard>/e", out hit));

        string eylem = TempoKeybindRules.ConflictText("E", slots[8]);
        Check("uyari tusu ve eylemi soyler", eylem.Contains("E ") && eylem.Contains("Etkileşim") && eylem.Contains("Atama yapılmadı"), eylem);
        string sabit = TempoKeybindRules.ConflictText("TAB", TempoKeybindRules.Reserved[1]);
        Check("uyari sabit tusu soyler", sabit.Contains("TAB") && sabit.Contains("sabit") && sabit.Contains("Beceri ağacı"), sabit);
    }

    // ───────────────────────── K62 ─────────────────────────
    private static void MimariOlumBaglami()
    {
        PediaTuning tun = PediaTuning.Default;
        string deathKey = PediaRules.DeathKey("Enemy_Test");

        var hurt = new PediaHurtMemory();
        Eq("darbe yokken sure bilinmiyor", -1f, hurt.SecondsSince(100f));

        var s = new TempoPediaSaveState();
        hurt.Note("Enemy_Test", "cleave", 10f);
        Check("olum: son darbenin sahibine yazilir", hurt.EndRun(s, true, 12f, tun));
        Eq("olum sayaci 1", 1, s.Count(deathKey));
        Eq("toplam olum 1", 1, s.Count(PediaRules.KeyDeaths));
        Check("hamle kaydi", s.deathMoves.Count == 1 && s.deathMoves[0] == "Enemy_Test|cleave");
        Check("olumden sonra baglam bos", hurt.enemyKey == null && hurt.SecondsSince(12f) < 0f);

        // Tamamlanan kosu: olum yazilmaz ama baglam temizlenir; hemen ardindan gelen olum eski darbeye yazilmaz.
        s = new TempoPediaSaveState();
        hurt.Note("Enemy_Test", "cleave", 20f);
        Check("tamamlanan kosu olum yazmaz", !hurt.EndRun(s, false, 21f, tun));
        Eq("tamamlanan kosuda toplam olum artmaz", 0, s.Count(PediaRules.KeyDeaths));
        Check("tamamlanan kosu baglami temizler", hurt.enemyKey == null && hurt.attackKey == null);
        Check("yeni kosuda darbesiz olum eski dusmana yazilmaz", !hurt.EndRun(s, true, 23f, tun));
        Eq("eski dusmanin olum sayaci 0", 0, s.Count(deathKey));
        Eq("toplam olum yine sayilir", 1, s.Count(PediaRules.KeyDeaths));
        Eq("eski hamle kaydi yok", 0, s.deathMoves.Count);

        // Terk edilen kosu da ayni yoldan gecer (death = false).
        s = new TempoPediaSaveState();
        hurt.Note("Enemy_Test", "stab", 30f);
        hurt.EndRun(s, false, 30.5f, tun);
        Check("terk sonrasi olum eski darbeye yazilmaz", !hurt.EndRun(s, true, 31f, tun) && s.Count(deathKey) == 0);

        // Sahne degisimi (oda gecisi) Clear cagirir.
        s = new TempoPediaSaveState();
        hurt.Note("Enemy_Test", "stab", 40f);
        hurt.Clear();
        Check("sahne degisince baglam bos: olum kimseye yazilmaz", !hurt.EndRun(s, true, 41f, tun) && s.Count(deathKey) == 0);

        // Ayni kosuda eski kalmis darbe (sure siniri) davranisi degismedi.
        s = new TempoPediaSaveState();
        hurt.Note("Enemy_Test", "stab", 50f);
        Check("suresi gecmis darbe yazilmaz", !hurt.EndRun(s, true, 50f + tun.deathBlameSeconds + 1f, tun));
        hurt.Note("Enemy_A", "a", 60f);
        hurt.Note("Enemy_B", "b", 61f);
        Check("son darbe gecerli", hurt.EndRun(s, true, 62f, tun) && s.Count(PediaRules.DeathKey("Enemy_B")) == 1 && s.Count(PediaRules.DeathKey("Enemy_A")) == 0);
    }

    // ───────────────────────── K63 ─────────────────────────
    private static void MimariDeneOlguSahibi()
    {
        var echo = new HashSet<int> { 11, 12 };  // alistirmanin yankisi (12: olup yeniden kurulan)
        var other = new List<int> { 50 };        // Hub'daki baska dusman (Egitim Alani yankisi)

        Check("yankinin darbesi sayilir", PediaRules.TrialFactCounts(echo, other, 11, 11));
        Check("yeniden kurulan yanki da sayilir", PediaRules.TrialFactCounts(echo, other, 12, 12));
        Check("baska dusmanin darbesi sayilmaz", !PediaRules.TrialFactCounts(echo, other, 50, 50));
        Check("baska dusman, tehdit kaydi yok: sayilmaz", !PediaRules.TrialFactCounts(echo, other, 50, 0));
        Check("baska dusmanin tehdidi, dusman kimligi yok: sayilmaz", !PediaRules.TrialFactCounts(echo, other, 0, 50));
        Check("yankinin mermisi baska dusmana sekerse sayilir (tehdit yankinin)", PediaRules.TrialFactCounts(echo, other, 50, 11));
        Check("sahibi bilinmeyen olgu eskisi gibi sayilir", PediaRules.TrialFactCounts(echo, other, 0, 0));
        Check("dusman olmayan kaynak (kopuk mermi nesnesi) sayilir", PediaRules.TrialFactCounts(echo, other, 777, 777));
        Check("baska dusman yokken her olgu sayilir", PediaRules.TrialFactCounts(echo, new List<int>(), 11, 11) && PediaRules.TrialFactCounts(echo, null, 0, 0));
        Check("yanki listesi bos, baska dusman var: onun olgusu sayilmaz", !PediaRules.TrialFactCounts(new HashSet<int>(), other, 50, 50));

        // Olgu sahibi anahtar kuralindan bagimsiz: ikisi birlikte aranir (TempoPediaTrials.HandleCounted).
        PediaTrial parry = TempoPediaCatalog.Trial(TempoPediaCatalog.TrialParry);
        Check("Parry alistirmasi: yankinin Parry'si", PediaRules.TrialCounts(parry, PediaRules.KeyParry) && PediaRules.TrialFactCounts(echo, other, 11, 11));
        Check("Parry alistirmasi: baska yankinin Parry'si sayilmaz", PediaRules.TrialCounts(parry, PediaRules.KeyParry) && !PediaRules.TrialFactCounts(echo, other, 50, 50));
    }
}
