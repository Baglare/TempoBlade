using System;
using System.Collections.Generic;

/// <summary>
/// Bir NPC ile tek konusma (saf C#; panel bunu gosterir, Omurga test eder). Sira: hic tanismadiysa tanisma altini;
/// yoksa bekleyen konusma (once altin, sonra gumus); yoksa gundelik havuzdan bir satir. Secenek etkileri hemen uygulanir;
/// sahne bitince gorulmus sayilir, kademe sahnesiyse kademe ilerler, "sonra:" ile zincirlenen sahne ardindan oynar.
/// Konusma yarida kapatilirsa (Abandon) secimi yapilmis sahne yine gorulmus sayilir ve zincir bekleyenlere yazilir:
/// secim etkileri tam bir kez uygulanir. Su an secilemeyecek romantik secenek gosterilmez (tek iliski kurali).
/// </summary>
public class NpcConversation
{
    public readonly string npc;
    public readonly NpcBondState state;
    private readonly IliskiSaveState all;
    private readonly DialogueBook book;
    private readonly int day;

    /// <summary>Su an oynayan sahne ("altin:guven"...); gundelik satirda bos.</summary>
    public string SceneId { get; private set; } = "";
    public bool IsCasual => SceneId == "";
    public bool Done { get; private set; }
    /// <summary>Gundelik konusma bag verdiyse true (gunde bir).</summary>
    public bool DailyBondGiven { get; private set; }
    /// <summary>Oynanip bitirilen sahneler (rapor/test).</summary>
    public readonly List<string> Played = new List<string>();
    /// <summary>Bu konusmada ilerleyen kademeler.</summary>
    public readonly List<BondTier> TiersGained = new List<BondTier>();

    private readonly List<DialogueStep> steps = new List<DialogueStep>();
    private readonly Queue<string> chained = new Queue<string>();
    private int index;
    /// <summary>Oynayan sahnede bir secim yapildi (etkileri canli veriye uygulandi).</summary>
    private bool choiceMade;
    /// <summary>Oynayan sahne "sonra:" zinciriyle acildi (bekleyenlerde kaydi yok).</summary>
    private bool sceneFromChain;

    public DialogueStep Current => !Done && index < steps.Count ? steps[index] : null;

    private NpcConversation(DialogueBook book, IliskiSaveState all, string npc, int day)
    {
        this.book = book;
        this.all = all;
        this.npc = npc;
        this.day = day;
        state = all.Get(npc);
    }

    /// <summary>Konusmayi kurar. injured: yoldas yarali (gundelik "yarali" havuzu). seed: havuz secimi.</summary>
    public static NpcConversation Begin(DialogueBook book, IliskiSaveState all, string npc, int dayIndex, int seed, bool injured)
    {
        if (book == null || all == null || string.IsNullOrEmpty(npc)) return null;
        all.Ensure();
        var c = new NpcConversation(book, all, npc, dayIndex);
        string first = c.PickScene();
        if (first != null) c.LoadScene(first);
        else c.LoadCasual(seed, injured);
        return c;
    }

    /// <summary>Konusmanin acacagi sahne: tanisma, sonra bekleyenler (verisi olmayani atlar). Yoksa null.</summary>
    private string PickScene()
    {
        string meet = IliskiRules.TierSceneId(BondTier.Tanidik);
        if (state.tier == (int)BondTier.Yabanci && !state.seen.Contains(meet) && book.Scene(meet) != null) return meet;
        for (int guard = 0; guard < 64; guard++)
        {
            string id = IliskiRules.NextPending(state);
            if (id == null) return null;
            if (book.Scene(id) != null) return id;
            IliskiRules.MarkSeen(state, id); // verisi olmayan konusma kuyrugu tikamasin
        }
        return null;
    }

    private void LoadScene(string id, bool fromChain = false)
    {
        SceneId = id;
        steps.Clear();
        index = 0;
        choiceMade = false;
        sceneFromChain = fromChain;
        DialogueScene scene = book.Scene(id);
        if (scene != null)
            foreach (DialogueStep s in scene.steps)
            {
                if (s.IsChoice)
                {
                    DialogueStep open = OpenChoices(s);
                    if (open != null) steps.Add(open);
                    continue;
                }
                string text = DialoguePicker.Fill(s.text, state, all, day);
                if (text != null) steps.Add(new DialogueStep { text = text, narration = s.narration });
            }
        if (steps.Count == 0) FinishScene();
    }

    /// <summary>
    /// Secenek grubunun su an secilebilir hali. Romantik secenek ("aday", "romantizm") romantizm kurulamayacaksa
    /// (baska adayla suruyor ya da bu NPC ile bitmis) gizlenir; yoksa basari cevabi gosterilip iliski kurulmazdi (K37).
    /// Hepsi aciksa ayni adim doner; hic secenek kalmazsa null (adim atlanir).
    /// </summary>
    private DialogueStep OpenChoices(DialogueStep group)
    {
        if (IliskiRules.CanChooseRomance(all, state)) return group;
        List<DialogueChoice> open = null;
        for (int i = 0; i < group.choices.Count; i++)
        {
            if (!group.choices[i].Romantic) { if (open != null) open.Add(group.choices[i]); continue; }
            if (open == null) open = group.choices.GetRange(0, i);
        }
        if (open == null) return group;
        return open.Count > 0 ? new DialogueStep { choices = open } : null;
    }

    private void LoadCasual(int seed, bool injured)
    {
        SceneId = "";
        steps.Clear();
        index = 0;
        choiceMade = false;
        sceneFromChain = false;
        DailyBondGiven = IliskiRules.TryDailyTalk(state, day);
        string mood = DialoguePicker.CasualState(state, injured, IliskiRules.EbeTired(all.deathDays, day), seed);
        string line = DialoguePicker.PickCasual(book, state, all, mood, seed, day) ?? "...";
        steps.Add(new DialogueStep { text = line });
    }

    /// <summary>Satiri gec (secenekte bir sey yapmaz; Choose kullan). Konusma bittiyse false.</summary>
    public bool Advance()
    {
        if (Done) return false;
        DialogueStep cur = Current;
        if (cur != null && cur.IsChoice) return true;
        index++;
        if (index >= steps.Count) FinishScene();
        return !Done;
    }

    /// <summary>Secenegi secer: etkiler uygulanir, NPC'nin cevabi siradaki satirlar olur. Konusma surerse true.</summary>
    public bool Choose(int choice)
    {
        DialogueStep cur = Current;
        if (cur == null || !cur.IsChoice || choice < 0 || choice >= cur.choices.Count) return !Done;
        DialogueChoice c = cur.choices[choice];
        foreach (string next in DialogueEffects.Apply(all, state, c.effects, day)) chained.Enqueue(next);
        choiceMade = true;
        var replies = new List<DialogueStep>();
        foreach (string r in c.replies)
        {
            bool narration = r.StartsWith("* ", StringComparison.Ordinal);
            string text = DialoguePicker.Fill(narration ? r.Substring(2) : r, state, all, day);
            if (text != null) replies.Add(new DialogueStep { text = text, narration = narration });
        }
        steps.InsertRange(index + 1, replies);
        index++;
        if (index >= steps.Count) FinishScene();
        return !Done;
    }

    private void FinishScene()
    {
        CommitScene();
        while (chained.Count > 0)
        {
            string next = ResolveChain(chained.Dequeue());
            if (next == null || book.Scene(next) == null || state.seen.Contains(next)) continue;
            state.pending.Remove(next);
            LoadScene(next, true);
            if (!Done && steps.Count > 0) return;
        }
        Done = true;
    }

    /// <summary>Oynayan sahne gorulmus sayilir; kademe sahnesiyse kademe ilerler.</summary>
    private void CommitScene()
    {
        if (SceneId == "") return;
        IliskiRules.MarkSeen(state, SceneId);
        Played.Add(SceneId);
        if (SceneId.StartsWith("altin:", StringComparison.Ordinal)
            && IliskiRules.TryParseTier(SceneId.Substring(6), out BondTier t) && (int)t == state.tier + 1
            && IliskiRules.CompleteTierScene(state, day))
            TiersGained.Add(state.Tier);
    }

    /// <summary>
    /// Konusma bitmeden kapatildi (Esc, sahne degisimi). Secim etkileri Choose aninda canli veriye yazildigi icin secimi
    /// yapilmis sahne tamamlanmis sayilir (gorulur, kademe sahnesiyse kademe ilerler): yeniden acilinca bastan oynayip
    /// bag/ani/tercihi ikinci kez uygulamaz. Henuz oynamamis zincir sahneleri ("sonra:") bekleyenlere yazilir ve sonraki
    /// konusmada ayni sirayla oynar. Secimi yapilmamis sahne eskisi gibi bekler; zincirle acildiysa bekleyenlere geri konur
    /// (yoksa kaydi hicbir yerde kalmazdi). Bitmis konusmada bir sey yapmaz.
    /// </summary>
    public void Abandon()
    {
        if (Done) return;
        var later = new List<string>();
        if (SceneId != "")
        {
            if (choiceMade) CommitScene();
            else if (sceneFromChain) later.Add(SceneId);
        }
        while (chained.Count > 0)
        {
            string next = ResolveChain(chained.Dequeue());
            if (next != null && book.Scene(next) != null) later.Add(next);
        }
        // NextPending en yeni kaydi once verir: oynama sirasi korunsun diye sondan basa yazilir (Queue gorulmusu atlar).
        for (int i = later.Count - 1; i >= 0; i--) IliskiRules.Queue(state, later[i]);
        Done = true;
    }

    /// <summary>
    /// Zincir adini cozer: Ozan'in "altin:son-dize"si gorulen sona gore dort cesitten birine doner (son yoksa null).
    /// </summary>
    public string ResolveChain(string id)
    {
        if (id == "altin:son-dize") return FinalVerseScene(all.finalVerse);
        return id;
    }

    /// <summary>"Human|KillOther" -> "altin:son-dize-insan-oldur". Bilinmeyen son -> null.</summary>
    public static string FinalVerseScene(string endingKey)
    {
        switch (endingKey)
        {
            case "Human|KillOther": return "altin:son-dize-insan-oldur";
            case "Human|SpareOther": return "altin:son-dize-insan-birak";
            case "Demon|KillOther": return "altin:son-dize-iblis-oldur";
            case "Demon|SpareOther": return "altin:son-dize-iblis-birak";
            default: return null;
        }
    }
}
