using System;
using System.Collections.Generic;
using System.Text;

// Savasin Yankilari (F7): run sonu raporunun SAF metin uretimi. UnityEngine kullanmaz; panel yalniz bunu cizer.
// Belge: Docs/design/skill-tree-ve-combat-overhaul-v1.1.md 4.4

public enum RunOutcome { Death, Victory, Abandoned }

/// <summary>Satir tonu: panel renk ve isaret secimini buradan yapar (renk tek basina anlam tasimaz, metinde isaret de vardir).</summary>
public enum RunReportTone { Neutral, Positive, Loss, Muted }

public sealed class RunReportRow
{
    public string label;
    public string value;
    public string note;
    public RunReportTone tone;
    public string treeId;
}

public sealed class RunReportSection
{
    public string id;
    public string title;
    public List<RunReportRow> rows = new List<RunReportRow>();
    /// <summary>Duz metin satirlari (savas tarzi cumleleri, bos durum aciklamasi vb.).</summary>
    public List<string> lines = new List<string>();
}

public sealed class RunReportTreeCard
{
    public string treeId;
    public string name;
    public List<RunReportRow> rows = new List<RunReportRow>();
    /// <summary>Seviye ici ilerleme 0..1; azami seviyede 1.</summary>
    public float barFraction;
    public string barLabel;
    public bool maxLevel;
    public List<string> notes = new List<string>();

    // UI-04: ayni rakamlarin ham hali (satir metinleri degismez). Nominal, engellenen ve gerceklesen kayip ayri durur.
    public int gained, nominalPenalty, actualLoss, net, levelBefore, levelAfter, newPoints;
    public bool hasLevel;
    public int PreventedLoss { get { return Math.Max(0, nominalPenalty - actualLoss); } }
}

/// <summary>Hata listesinin ham satiri: tur ve kosudaki sayisi.</summary>
public struct RunReportMistake
{
    public CombatFactKind kind;
    public int count;
}

public sealed class RunReportDoc
{
    public string outcomeTitle;
    public bool victory;
    /// <summary>Secili formun agaci; form secilmediyse null (Karma).</summary>
    public string formTreeId;
    public int roomsCleared, gold;
    /// <summary>Gosterilen agaclarin net XP toplami.</summary>
    public int netXp;
    public List<RunReportMistake> mistakes = new List<RunReportMistake>();
    /// <summary>Savas tarzi anahtarlari; yeterli ornek ya da belirgin tarz yoksa null.</summary>
    public string styleKey, secondStyleKey;
    public List<RunReportRow> headerRows = new List<RunReportRow>();
    public List<string> lootLines = new List<string>();
    public List<RunReportTreeCard> trees = new List<RunReportTreeCard>();
    public List<RunReportSection> sections = new List<RunReportSection>();
    /// <summary>Hic XP uretilmediyse nedenini soyleyen tek satir; aksi halde bos.</summary>
    public string noXpLine = string.Empty;
    public bool hasAnyXp;
    /// <summary>Rapor hazirlanamadi: yalniz baslik, aciklama ve dugmeler gosterilir.</summary>
    public bool unavailable;

    /// <summary>Rapor hazirlanamadiginda gosterilen ozetsiz ekran.</summary>
    public static RunReportDoc Unavailable(bool completed) => new RunReportDoc
    {
        victory = completed,
        outcomeTitle = completed ? "Koşu tamamlandı" : "Düştün",
        noXpLine = "Bu koşunun ayrıntılı özeti hazırlanamadı. Kazandıkların etkilenmez.",
        unavailable = true
    };

    public RunReportSection Section(string id)
    {
        for (int i = 0; i < sections.Count; i++) if (sections[i].id == id) return sections[i];
        return null;
    }
}

/// <summary>Bir agacin raporlama aninda kayitli durumu (seviye ve toplam XP).</summary>
public struct TreeProgressInput
{
    public int level;
    public int xp;
}

/// <summary>Savas Okuyucu run profilinden arketip puanlari (0..1) ve ornek sayisi.</summary>
public struct StyleInput
{
    public float samples;
    public float parrier, dancer, berserker, spacer, clasher, opportunist;
}

public sealed class RunReportInput
{
    public SkillRunReport report;
    public RunOutcome outcome;
    public int roomsCleared;
    public int gold;
    public List<string> lootLines;
    /// <summary>Secili formun agaci ("human"/"demon"); form secilmediyse null.</summary>
    public string formTreeId;
    /// <summary>Agac kimligi -> run sonundaki kayitli seviye/XP. Eksikse seviye satirlari kisaltilir.</summary>
    public Dictionary<string, TreeProgressInput> progress;
    public bool hasStyle;
    public StyleInput style;
}

public static class RunReportBuilder
{
    public const string Minus = "−";
    /// <summary>Savas tarzi cumlesi icin gereken en az tehdit ornegi.</summary>
    public const float MinStyleSamples = 8f;
    public const int TopSources = 6;
    public const int TopMistakes = 5;

    // ───────────────────────── etiketler ─────────────────────────

    /// <summary>Olgu turunun Turkce adi; None icin bos.</summary>
    public static string LabelFor(CombatFactKind k)
    {
        switch (k)
        {
            case CombatFactKind.AttackStarted: return "Saldırı";
            case CombatFactKind.AttackWhiffed: return "Boşa saldırı";
            case CombatFactKind.HitLanded: return "İsabetli vuruş";
            case CombatFactKind.AccentLanded: return "Vurgulu vuruş";
            case CombatFactKind.GuardBroken: return "Gard kırma";
            case CombatFactKind.BalanceBroken: return "Denge kırma";
            case CombatFactKind.Kill: return "Öldürme";
            case CombatFactKind.IndirectKill: return "Dolaylı öldürme";
            case CombatFactKind.Execution: return "İnfaz";
            case CombatFactKind.ProjectileReflectHit: return "Yansıtılan mermiyle isabet";
            case CombatFactKind.OpeningUsed: return "Açılan boşluğu kullanma";
            case CombatFactKind.Parry: return "Parry";
            case CombatFactKind.PerfectParry: return "Kusursuz Parry";
            case CombatFactKind.Dodge: return "Kaçınma";
            case CombatFactKind.LastMomentDodge: return "Son anda kaçınma";
            case CombatFactKind.ClashWon: return "Kazanılan çarpışma";
            case CombatFactKind.ClashOverwhelm: return "Ezici çarpışma zaferi";
            case CombatFactKind.ClashEven: return "Berabere biten çarpışma";
            case CombatFactKind.BloodAccept: return "Kanlı Kabul";
            case CombatFactKind.ParryFailed: return "Kaçırılan Parry";
            case CombatFactKind.DodgeFailed: return "Başarısız kaçınma";
            case CombatFactKind.ClashLost: return "Kaybedilen çarpışma";
            case CombatFactKind.BloodAcceptFailed: return "Hatalı Kanlı Kabul";
            case CombatFactKind.DamageTaken: return "Alınan hasar";
            case CombatFactKind.HeavyDamageTaken: return "Alınan ağır hasar";
            case CombatFactKind.PatternBroken: return "Bozulan ölçü kalıbı";
            case CombatFactKind.ChainLost: return "Kopan zincir kombo";
            case CombatFactKind.PatternCompleted: return "Ölçü kalıbı";
            case CombatFactKind.HardPatternCompleted: return "Zorlu ölçü kalıbı";
            case CombatFactKind.PulseOverlap: return "Nabız çakışması";
            case CombatFactKind.PulseFullTurn: return "Nabız halkası tam turu";
            case CombatFactKind.HeartTriggered: return "Kalp tetiklenmesi";
            case CombatFactKind.TierUp: return "Yeni Tempo kademesi";
            case CombatFactKind.TierDown: return "Tempo kademesi kaybı";
            case CombatFactKind.TierCrash: return "T3'ten T0'a düşüş";
            case CombatFactKind.PeakHeld: return "T3'ü koruma";
            case CombatFactKind.RhythmHit: return "Ritim vuruşu";
            case CombatFactKind.Riposte: return "Manuel karşılık (Riposte)";
            case CombatFactKind.ChainSustained: return "Zincir komboyu sürdürme";
            case CombatFactKind.ShadowLungeHit: return "Gölge atılmasıyla isabet";
            case CombatFactKind.VariedActionChain: return "Çeşitli eylem zinciri";
            case CombatFactKind.DodgeCounterHit: return "Kaçış sonrası karşı saldırı";
            case CombatFactKind.BloodCounterHit: return "Kanlı Kabul sonrası karşılık";
            case CombatFactKind.AreaDodge: return "Tehlikeli alan saldırısından kaçınma";
            case CombatFactKind.RhythmMissed: return "Kaçırılan ritim vuruşu";
            case CombatFactKind.TrapCaught: return "Dash sonrası tuzağa yakalanma";
            case CombatFactKind.ComboDropped: return "Iskayla dağılan kombo";
            case CombatFactKind.DoubleBreak: return "Çifte kırılma";
            case CombatFactKind.AttackCancelled: return "Vazgeçilen saldırı";
            case CombatFactKind.ParryWhiffed: return "Boşa Parry";
            case CombatFactKind.ParryWrongDirection: return "Yanlış yöne Parry";
            case CombatFactKind.AttackBlocked: return "Bloklanan saldırı";
            case CombatFactKind.AttackParriedByEnemy: return "Düşmanın savuşturduğu saldırı";
            case CombatFactKind.AttackPerfectParriedByEnemy: return "Düşmanın kusursuz savuşturduğu saldırı";
            case CombatFactKind.ClashCrushed: return "Ezici çarpışma yenilgisi";
            case CombatFactKind.PlayerGuardBroken: return "Kırılan gard";
            case CombatFactKind.Guarded: return "Gardla karşılama";
            default: return string.Empty;
        }
    }

    /// <summary>Arketip adi (PlayerStyleReport ile ayni Turkce adlar).</summary>
    public static string ArchetypeName(string key)
    {
        switch (key)
        {
            case "parrier": return "Savunmacı";
            case "dancer": return "Dansçı";
            case "berserker": return "Saldırgan";
            case "spacer": return "Mesafeci";
            case "clasher": return "Çarpışmacı";
            case "opportunist": return "Fırsatçı";
            default: return "Belirsiz";
        }
    }

    private static string ArchetypeDescription(string key)
    {
        switch (key)
        {
            case "parrier": return "saldırıları Parry ile karşıladın ve savunmayı oyunun merkezine koydun";
            case "dancer": return "düşmanın etrafında Dash ile kaçarak ve açılan boşlukları kollayarak ilerledin";
            case "berserker": return "düşmanın tam üzerine gidip yakın mesafede vurmayı seçtin";
            case "spacer": return "mesafeyi korudun ve düşmanla uzaktan ilgilendin";
            case "clasher": return "kılıç kılıca çarpışmaya girmeyi tercih ettin";
            case "opportunist": return "savunmandan hemen sonra karşılık vererek boşlukları cezalandırdın";
            default: return "belirgin bir yol çizmedin";
        }
    }

    /// <summary>Hata turunun tek cumlelik somut onerisi; hata saymadigimiz tur icin bos.</summary>
    public static string AdviceFor(CombatFactKind k)
    {
        switch (k)
        {
            case CombatFactKind.ParryFailed: return "Parry'yi kılıç inmeden hemen önce bas; erken basıp kaçırdığını hissedersen o saldırıda Dash'e geç.";
            case CombatFactKind.DodgeFailed: return "Dash'i saldırı vuruşa yaklaşırken kullan ve saldırının dışına doğru kaç; erken basarsan düşman yönünü düzeltir.";
            case CombatFactKind.ClashLost: return "Ağır ve kızıl vuruşlara karşı çarpışmaya girme; bunlara Parry ya da Dash ile cevap ver.";
            case CombatFactKind.BloodAcceptFailed: return "Kanlı Kabul'ü darbe değmeden hemen önceki kısa anda ver; erken ya da geç kalırsan ceza alırsın.";
            case CombatFactKind.PatternBroken: return "Kalıbı yarıda kesen kusursuz savuşturma, ezici çarpışma ya da ağır darbeydi; kalıbı sürdürürken okunur ritimden ve ağır darbenin önünden çekil.";
            case CombatFactKind.TierDown: return "Hasar Tempo kademeni düşürüyor; yüksek kademedeyken riskli açılardan uzak dur, önce savun sonra vur.";
            case CombatFactKind.TierCrash: return "T3'ten tek seferde sıfıra düşmek en pahalı hata; T3'teyken ağır saldırılara Parry ya da Dash ile önlem al.";
            case CombatFactKind.ChainLost: return "Zincir komboyu düşman müdahalesi kopardı; vurmadan önce düşmanın saldırı sırasını izle ve zinciri güvenli anda sürdür.";
            case CombatFactKind.RhythmMissed: return "İnsan formunda bir sonraki vuruşu acele etme; kombo penceresinin sonuna doğru basınca ritim vuruşu gelir.";
            case CombatFactKind.TrapCaught: return "Dash'in bittiği yeri önceden seç; kırmızı tuzak halkalarının içine atılma, kenarından geç.";
            case CombatFactKind.ParryWhiffed: return "Parry'yi tehdit yokken basma; boşa Parry uzun bekleme bırakır, emin değilsen Dash'i tut.";
            case CombatFactKind.ParryWrongDirection: return "Parry fare yönüne açılır; basmadan önce fareyi gelen darbenin yönüne çevir, arkadaki tehdide Dash ile cevap ver.";
            case CombatFactKind.AttackParriedByEnemy: return "Aynı ritimde arka arkaya vurma; bekle, hamleni ya da açını değiştir, savunmaya hazır düşmana ağır darbe dene.";
            case CombatFactKind.AttackPerfectParriedByEnemy: return "Okunur saldırı serisi kusursuz savuşturmaya açık; ritmi boz ve savuşturulunca Dash'in açık olup olmadığını bil.";
            case CombatFactKind.ClashCrushed: return "Senden güçlü saldırıya kılıçla karşı koyma; ağır darbelere Dash ya da doğru yönlü Parry ile cevap ver.";
            case CombatFactKind.PlayerGuardBroken: return "Gard bedava değil: ağır darbeleri gardla karşılama, gard dolarken Dash ve Parry kullan.";
            default: return string.Empty;
        }
    }

    /// <summary>
    /// V3 P9: hata sayilmayan ama oyuncunun bilmesi gereken V3 olgularinin kisa aciklamasi (rapor ipucu; hata listesine
    /// girmez). Notr turlerde (blok, gard, vazgecme, cifte kirilma) ne oldugu ve nasil kullanilacagi.
    /// </summary>
    public static string NoteFor(CombatFactKind k)
    {
        switch (k)
        {
            case CombatFactKind.AttackBlocked: return "Bloklanan saldırı kılıcını geri teper ve kısa süre saldıramazsın; blok tutan düşmana yandan ya da arkadan gir, ağır darbe gardını kırar.";
            case CombatFactKind.Guarded: return "Gard seni korur ama Tempo, Karşılık Gücü, ölçü notası ya da XP vermez; ödül zamanında yapılan Parry ve Dash'tedir.";
            case CombatFactKind.AttackCancelled: return "Hazırlıktan vazgeçmek bedelsizdir: notası geri alınır, Karşılık Gücü harcanmaz.";
            case CombatFactKind.DoubleBreak: return "Gard ve denge birlikte kırıldı: büyük açıklıkta ağır darbe ve kalıp bitirişi en verimli anıdır.";
            case CombatFactKind.Riposte: return "Savunmadan sonra kendi saldırınla vurduğun manuel karşılık; otomatik karşı vuruş yoktur.";
            default: return string.Empty;
        }
    }

    private static readonly CombatFactKind[] MistakeKinds =
    {
        CombatFactKind.ParryFailed, CombatFactKind.DodgeFailed, CombatFactKind.ClashLost, CombatFactKind.BloodAcceptFailed,
        CombatFactKind.PatternBroken, CombatFactKind.TierDown, CombatFactKind.TierCrash, CombatFactKind.ChainLost,
        CombatFactKind.RhythmMissed, CombatFactKind.TrapCaught,
        // V3 hata olgulari (AttackBlocked olagan baski, AttackCancelled ve Guarded notr: listede yok)
        CombatFactKind.ParryWhiffed, CombatFactKind.ParryWrongDirection, CombatFactKind.AttackParriedByEnemy,
        CombatFactKind.AttackPerfectParriedByEnemy, CombatFactKind.ClashCrushed, CombatFactKind.PlayerGuardBroken,
    };

    /// <summary>Hata listesine girebilen turler (bos Dash/Parry, mekanik kullanmama vb. nötr olanlar burada yoktur).</summary>
    public static bool IsListedMistake(CombatFactKind k)
    {
        for (int i = 0; i < MistakeKinds.Length; i++) if (MistakeKinds[i] == k) return true;
        return false;
    }

    // ───────────────────────── bicimleme ─────────────────────────

    public static string Plus(int n) { return "+" + n.ToString(); }
    public static string Loss(int n) { return n <= 0 ? "0" : Minus + n.ToString(); }
    public static string Signed(int n) { return n > 0 ? Plus(n) : n < 0 ? Minus + (-n).ToString() : "0"; }

    public static string OutcomeTitle(RunOutcome o)
    {
        switch (o)
        {
            case RunOutcome.Victory: return "Zafer";
            case RunOutcome.Abandoned: return "Yarıda bırakıldı";
            default: return "Düştün";
        }
    }

    private static RunReportRow Row(string label, string value, RunReportTone tone, string note = null, string tree = null)
    {
        return new RunReportRow { label = label, value = value, tone = tone, note = note, treeId = tree };
    }

    private static int CountOf(SkillRunReport r, CombatFactKind k)
    {
        for (int i = 0; i < r.kindCounts.Count; i++) if (r.kindCounts[i].kind == k) return r.kindCounts[i].count;
        return 0;
    }

    private static TreeRunStats StatsOf(SkillRunReport r, string treeId)
    {
        for (int i = 0; i < r.trees.Count; i++) if (r.trees[i].treeId == treeId) return r.trees[i];
        return new TreeRunStats { treeId = treeId };
    }

    // ───────────────────────── ana yapi ─────────────────────────

    public static RunReportDoc Build(RunReportInput input)
    {
        RunReportDoc doc = new RunReportDoc();
        SkillRunReport rep = (input != null && input.report != null) ? input.report : new SkillRunReport();
        RunOutcome outcome = input != null ? input.outcome : RunOutcome.Death;
        doc.outcomeTitle = OutcomeTitle(outcome);
        doc.victory = outcome == RunOutcome.Victory;

        if (input != null)
        {
            doc.formTreeId = string.IsNullOrEmpty(input.formTreeId) ? null : input.formTreeId;
            doc.roomsCleared = input.roomsCleared;
            doc.gold = input.gold;
            doc.headerRows.Add(Row("Temizlenen oda", input.roomsCleared.ToString(), RunReportTone.Neutral));
            doc.headerRows.Add(Row("Kazanılan altın", Plus(input.gold), input.gold > 0 ? RunReportTone.Positive : RunReportTone.Muted));
            if (input.lootLines != null) doc.lootLines.AddRange(input.lootLines);
        }

        // Ozet XP var mi
        int totalGross = 0, totalNominal = 0;
        for (int i = 0; i < rep.trees.Count; i++) { totalGross += rep.trees[i].grossPositive; totalNominal += rep.trees[i].nominalPenalty; }
        doc.hasAnyXp = totalGross > 0 || totalNominal > 0;
        if (!doc.hasAnyXp)
        {
            doc.noXpLine = "Bu run'da hiç XP oluşmadı: eğitim kuklaları, boşluğa yapılan Dash/Parry ve gerçek bir tehdidi olmayan eylemler XP vermez.";
        }

        // Agac kartlari: 4 temel + secili form
        string[] shown = input != null && !string.IsNullOrEmpty(input.formTreeId)
            ? new[] { SkillTreeIds.Dash, SkillTreeIds.Parry, SkillTreeIds.Cadence, SkillTreeIds.Overdrive, input.formTreeId }
            : SkillTreeIds.BaseTrees;
        for (int i = 0; i < shown.Length; i++)
        {
            TreeProgressInput p;
            bool has = input != null && input.progress != null && input.progress.TryGetValue(shown[i], out p);
            p = has ? input.progress[shown[i]] : default(TreeProgressInput);
            RunReportTreeCard card = BuildTreeCard(StatsOf(rep, shown[i]), has, p);
            doc.trees.Add(card);
            doc.netXp += card.net;
        }

        doc.sections.Add(BuildSources(rep));
        doc.mistakes = TopMistakesOf(rep);
        doc.sections.Add(BuildMistakes(doc.mistakes));
        doc.sections.Add(BuildActionStats(rep));
        if (input != null && input.hasStyle)
        {
            RunReportSection style = BuildStyle(input.style);
            if (style != null) doc.sections.Add(style);
            StyleKeys(input.style, out doc.styleKey, out doc.secondStyleKey);
        }
        return doc;
    }

    public static RunReportTreeCard BuildTreeCard(TreeRunStats s, bool hasProgress, TreeProgressInput p)
    {
        RunReportTreeCard c = new RunReportTreeCard();
        c.treeId = s.treeId;
        c.name = SkillTreeIds.IsFormTree(s.treeId) ? SkillTreeIds.TreeDisplayName(s.treeId) + " formu" : SkillTreeIds.TreeDisplayName(s.treeId);

        c.gained = s.grossPositive;
        c.nominalPenalty = s.nominalPenalty;
        c.actualLoss = s.actuallyLost;
        c.net = s.net;
        c.hasLevel = hasProgress;
        c.levelAfter = p.level;
        c.levelBefore = Math.Max(0, p.level - s.levelsGained);
        c.newPoints = hasProgress ? s.levelsGained : 0;

        c.rows.Add(Row("Kazanılan XP", Plus(s.grossPositive), s.grossPositive > 0 ? RunReportTone.Positive : RunReportTone.Muted, null, s.treeId));

        bool atMax = hasProgress && p.level >= SkillXpCurve.MaxLevel;
        if (s.nominalPenalty > 0 || s.actuallyLost > 0)
        {
            string note = null;
            if (s.nominalPenalty != s.actuallyLost)
            {
                if (atMax)
                    note = "Ceza " + Minus + s.nominalPenalty + " idi; azami seviyede seviye ilerlemesi geri alınmaz.";
                else if (s.actuallyLost == 0)
                    note = "Ceza " + Minus + s.nominalPenalty + " idi; seviye koruması bunu tamamen engelledi, seviye içi ilerleme sıfırın altına inmez.";
                else
                    note = "Ceza " + Minus + s.nominalPenalty + " idi; seviye koruması bunun " + (s.nominalPenalty - s.actuallyLost) + " XP'sini geri tuttu.";
            }
            c.rows.Add(Row("Kaybedilen XP", Loss(s.actuallyLost), RunReportTone.Loss, note, s.treeId));
        }
        else
        {
            c.rows.Add(Row("Kaybedilen XP", "0", RunReportTone.Muted, null, s.treeId));
        }

        c.rows.Add(Row("Net XP", Signed(s.net), s.net > 0 ? RunReportTone.Positive : s.net < 0 ? RunReportTone.Loss : RunReportTone.Muted, null, s.treeId));

        if (hasProgress)
        {
            int after = p.level;
            int before = Math.Max(0, after - s.levelsGained);
            string lv = before == after ? "Seviye " + after : "Seviye " + before + " → " + after;
            c.rows.Add(Row("Seviye", lv, s.levelsGained > 0 ? RunReportTone.Positive : RunReportTone.Neutral, null, s.treeId));
            c.rows.Add(Row("Yeni puan", s.levelsGained > 0 ? Plus(s.levelsGained) : "0", s.levelsGained > 0 ? RunReportTone.Positive : RunReportTone.Muted, null, s.treeId));

            if (after >= SkillXpCurve.MaxLevel)
            {
                c.maxLevel = true;
                c.barFraction = 1f;
                c.barLabel = "Azami seviye";
                c.notes.Add("Seviye 25: kalıcı kayıp yok, hatalar yine kaydedilir.");
            }
            else
            {
                int lo = SkillXpCurve.XpForLevel(after);
                int hi = SkillXpCurve.XpForLevel(after + 1);
                int into = Math.Max(0, Math.Min(p.xp - lo, hi - lo));
                c.barFraction = hi > lo ? (float)into / (hi - lo) : 0f;
                c.barLabel = into + " / " + (hi - lo) + " XP";
            }
        }
        else
        {
            c.barFraction = 0f;
        }

        int total = s.successCount + s.failureCount;
        c.rows.Add(Row("Başarı / hata", s.successCount + " / " + s.failureCount, RunReportTone.Neutral, null, s.treeId));
        c.rows.Add(Row("Başarı oranı", total == 0 ? "—" : "%" + (int)Math.Round(s.SuccessRate * 100.0, MidpointRounding.AwayFromZero), RunReportTone.Neutral, null, s.treeId));
        return c;
    }

    private static RunReportSection BuildSources(SkillRunReport rep)
    {
        RunReportSection sec = new RunReportSection { id = "sources", title = "Nereden kazandın" };
        List<FactKindXp> list = new List<FactKindXp>();
        for (int i = 0; i < rep.kindXp.Count; i++) if (rep.kindXp[i].gained > 0) list.Add(rep.kindXp[i]);
        list.Sort(delegate (FactKindXp a, FactKindXp b)
        {
            int c = b.gained.CompareTo(a.gained);
            return c != 0 ? c : ((int)a.kind).CompareTo((int)b.kind);
        });
        if (list.Count == 0)
        {
            sec.lines.Add("Bu run'da XP getiren bir eylem kaydedilmedi.");
            return sec;
        }
        for (int i = 0; i < list.Count && i < TopSources; i++)
        {
            int n = CountOf(rep, list[i].kind);
            sec.rows.Add(Row(LabelFor(list[i].kind), Plus(list[i].gained) + " XP", RunReportTone.Positive, n > 0 ? n + " kez" : null));
        }
        return sec;
    }

    /// <summary>En sik TopMistakes hata; esitlikte olgu sirasi.</summary>
    private static List<RunReportMistake> TopMistakesOf(SkillRunReport rep)
    {
        List<RunReportMistake> list = new List<RunReportMistake>();
        for (int i = 0; i < MistakeKinds.Length; i++)
        {
            int n = CountOf(rep, MistakeKinds[i]);
            if (n > 0) list.Add(new RunReportMistake { kind = MistakeKinds[i], count = n });
        }
        list.Sort(delegate (RunReportMistake a, RunReportMistake b)
        {
            int c = b.count.CompareTo(a.count);
            return c != 0 ? c : ((int)a.kind).CompareTo((int)b.kind);
        });
        if (list.Count > TopMistakes) list.RemoveRange(TopMistakes, list.Count - TopMistakes);
        return list;
    }

    private static RunReportSection BuildMistakes(List<RunReportMistake> list)
    {
        RunReportSection sec = new RunReportSection { id = "mistakes", title = "Neyi geliştirebilirsin" };
        if (list.Count == 0) sec.lines.Add("Bu run'da kayıtlı bir hata yok.");
        foreach (RunReportMistake m in list)
            sec.rows.Add(Row(LabelFor(m.kind), m.count + " kez", RunReportTone.Loss, AdviceFor(m.kind)));
        return sec;
    }

    private static RunReportSection BuildActionStats(SkillRunReport rep)
    {
        RunReportSection sec = new RunReportSection { id = "stats", title = "Temel eylemler" };
        int won = CountOf(rep, CombatFactKind.ClashWon) + CountOf(rep, CombatFactKind.ClashOverwhelm);
        int even = CountOf(rep, CombatFactKind.ClashEven);
        // V3 P5: ezici yenilgi de kaybedilen carpismadir.
        int lost = CountOf(rep, CombatFactKind.ClashLost) + CountOf(rep, CombatFactKind.ClashCrushed);
        int patterns = CountOf(rep, CombatFactKind.PatternCompleted) + CountOf(rep, CombatFactKind.HardPatternCompleted);

        AddStat(sec, "Kusursuz Parry", CountOf(rep, CombatFactKind.PerfectParry));
        AddStat(sec, "Parry", CountOf(rep, CombatFactKind.Parry));
        sec.rows.Add(Row("Çarpışma (kazanılan / berabere / kaybedilen)", won + " / " + even + " / " + lost,
            won + even + lost > 0 ? RunReportTone.Neutral : RunReportTone.Muted));
        // S27: Ikiz Gecis'in yer degistirmesiyle gelen kacinma Dash kacinmasindan ayri satirda (ayni olgu, ayni butce).
        int relocationDodges = Math.Min(rep.relocationDodges, CountOf(rep, CombatFactKind.Dodge));
        AddStat(sec, "Kaçınma", CountOf(rep, CombatFactKind.Dodge) - relocationDodges);
        if (relocationDodges > 0) AddStat(sec, "İkiz Geçiş ile kaçınma", relocationDodges);
        AddStat(sec, "Son anda kaçınma", CountOf(rep, CombatFactKind.LastMomentDodge));
        // V3 P9: manuel karsilik ve odulsuz Gard ayri sayilir.
        AddStat(sec, "Manuel karşılık (Riposte)", CountOf(rep, CombatFactKind.Riposte));
        AddStat(sec, "Gardla karşılama", CountOf(rep, CombatFactKind.Guarded));
        AddStat(sec, "Vurgu (tamamlanan ölçü kalıbı)", patterns);
        AddStat(sec, "Öldürme", CountOf(rep, CombatFactKind.Kill));
        // K08.2: armagan, Onsezi, Nabiz, cevre ya da yoldasla gelen olum ayri sayilir (silah darbesiyle karismaz).
        int indirectKills = CountOf(rep, CombatFactKind.IndirectKill);
        if (indirectKills > 0) AddStat(sec, "Dolaylı öldürme", indirectKills);
        AddStat(sec, "İnfaz", CountOf(rep, CombatFactKind.Execution));
        AddStat(sec, "Gard kırma", CountOf(rep, CombatFactKind.GuardBroken));
        AddStat(sec, "Zirvede kalma (T3)", CountOf(rep, CombatFactKind.PeakHeld));
        return sec;
    }

    private static void AddStat(RunReportSection sec, string label, int n)
    {
        sec.rows.Add(Row(label, n.ToString(), n > 0 ? RunReportTone.Neutral : RunReportTone.Muted));
    }

    /// <summary>Savas tarzi ozeti; ornek yetersizse null (bolum hic gosterilmez).</summary>
    public static RunReportSection BuildStyle(StyleInput st)
    {
        if (st.samples < MinStyleSamples) return null;
        RunReportSection sec = new RunReportSection { id = "style", title = "Savaş tarzı" };
        string first, second;
        StyleKeys(st, out first, out second);
        if (first == null)
        {
            sec.lines.Add("Bu run'da belirgin bir savaş tarzı oluşmadı; farklı yöntemleri dengeli kullandın.");
            return sec;
        }
        sec.lines.Add("Bu run'da ağırlıklı olarak " + ArchetypeName(first) + " oynadın: " + ArchetypeDescription(first) + ".");
        if (second != null)
            sec.lines.Add(ArchetypeName(second) + " yönün de belirgindi: " + ArchetypeDescription(second) + ".");
        // Kullanilmayan yaklasim hata degildir; belge 4.1 uzmanlasmayi cezalandirmaz, bu yuzden eksik yon belirtilmez.
        return sec;
    }

    /// <summary>Baskin (en az 0,1) ve ikincil (en az 0,3 ve baskinin yarisi) tarz; ornek yetersizse ikisi de null.</summary>
    public static void StyleKeys(StyleInput st, out string first, out string second)
    {
        first = second = null;
        if (st.samples < MinStyleSamples) return;
        string[] keys = { "parrier", "dancer", "berserker", "spacer", "clasher", "opportunist" };
        float[] v = { st.parrier, st.dancer, st.berserker, st.spacer, st.clasher, st.opportunist };
        int a = 0;
        for (int i = 1; i < v.Length; i++) if (v[i] > v[a]) a = i;
        if (v[a] < 0.1f) return;
        first = keys[a];
        int b = -1;
        for (int i = 0; i < v.Length; i++)
            if (i != a && (b < 0 || v[i] > v[b])) b = i;
        if (b >= 0 && v[b] >= 0.3f && v[b] >= v[a] * 0.5f) second = keys[b];
    }
}
