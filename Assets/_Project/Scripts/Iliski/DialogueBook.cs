using System;
using System.Collections.Generic;
using System.Text;

/// <summary>Bir konusmanin bir adimi: NPC satiri, anlatim ya da secenek grubu.</summary>
public class DialogueStep
{
    public string text = "";
    public bool narration;
    public List<DialogueChoice> choices; // null degilse secenek grubu
    public bool IsChoice => choices != null;
}

public class DialogueChoice
{
    public string text = "";
    /// <summary>Etkiler: "bag+3", "bag-2", "romantizm", "dostluk", "kirgin:neden", "gorev:2", "pervaz:cek", "sonra:altin:x"...</summary>
    public readonly List<string> effects = new List<string>();
    /// <summary>NPC'nin bu secenege cevabi (sirayla).</summary>
    public readonly List<string> replies = new List<string>();
    /// <summary>Romantik secenek: gorunur isaret tasir (iliski-sistemi §3.1 madde 1).</summary>
    public bool Romantic => effects.Contains("romantizm") || effects.Contains("aday");
}

/// <summary>Gumus ya da altin sahne (bir kez oynar).</summary>
public class DialogueScene
{
    public string id = "";
    public readonly List<DialogueStep> steps = new List<DialogueStep>();
}

/// <summary>Tekrar eden havuz satiri (gundelik ya da savas).</summary>
public class DialogueLine
{
    public string text = "";
    public int minTier;
    /// <summary>Havuz durumu: "" (olagan), "kirgin", "yarali", "yorgun", "romantik", "ozlem".</summary>
    public string state = "";
    /// <summary>Savas satiri olayi ("gordum", "sirtin-acik", "bu-benimdi", "bitti"...); gundelikte bos.</summary>
    public string battleEvent = "";
}

/// <summary>
/// Bir NPC'nin diyalog verisi. Satirlar kodda degil duz metin dosyasindadir (Resources/Iliski/&lt;npc&gt;.txt). Bicim:
/// <code>
/// # yorum
/// [gundelik]                  gundelik havuz ("- " ile baslayan satirlar)
/// [gundelik kademe=guven]     bu kademeden itibaren
/// [gundelik durum=kirgin]     durum havuzu: kirgin | yarali | yorgun | romantik | ozlem
/// [savas olay=gordum]         savasta kisa satir havuzu
/// [gumus ilk-olum]            gumus sahne "gumus:ilk-olum"; duz satir = NPC, "* " = anlatim
/// [altin tanidik]             altin sahne "altin:tanidik"
/// ? Secenek metni => bag+3 romantizm     secenek; "= " ile baslayan satirlar o secenegin cevabi
/// </code>
/// Degiskenler: {ad} (kahramanin adi; yoksa satir atlanir), {gun}, {ani:koruma} (o anidaki dusman).
/// </summary>
public class DialogueBook
{
    public string npc = "";
    public readonly List<DialogueLine> casual = new List<DialogueLine>();
    public readonly List<DialogueLine> battle = new List<DialogueLine>();
    public readonly Dictionary<string, DialogueScene> scenes = new Dictionary<string, DialogueScene>(StringComparer.Ordinal);
    public readonly List<string> errors = new List<string>();

    public static DialogueBook Parse(string npc, string text)
    {
        var book = new DialogueBook { npc = npc ?? "" };
        if (string.IsNullOrEmpty(text)) { book.errors.Add("bos dosya"); return book; }
        string section = null, stateKey = "", battleEvent = "";
        int minTier = 0;
        DialogueScene scene = null;
        DialogueStep group = null;
        DialogueChoice lastChoice = null;
        string[] lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        for (int n = 0; n < lines.Length; n++)
        {
            string raw = lines[n].TrimEnd();
            string line = raw.Trim();
            if (line.Length == 0) { group = null; lastChoice = null; continue; }
            if (line.StartsWith("#", StringComparison.Ordinal)) continue;
            if (line.StartsWith("[", StringComparison.Ordinal) && line.EndsWith("]", StringComparison.Ordinal))
            {
                group = null; lastChoice = null; scene = null;
                string[] parts = line.Substring(1, line.Length - 2).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                section = parts.Length > 0 ? parts[0] : "";
                stateKey = ""; battleEvent = ""; minTier = 0;
                string sceneKey = null;
                for (int i = 1; i < parts.Length; i++)
                {
                    string p = parts[i];
                    int eq = p.IndexOf('=');
                    if (eq < 0) { sceneKey = p; continue; }
                    string k = p.Substring(0, eq), v = p.Substring(eq + 1);
                    if (k == "kademe")
                    {
                        if (IliskiRules.TryParseTier(v, out BondTier t)) minTier = (int)t;
                        else book.errors.Add("satir " + (n + 1) + ": bilinmeyen kademe " + v);
                    }
                    else if (k == "durum") stateKey = v;
                    else if (k == "olay") battleEvent = v;
                    else book.errors.Add("satir " + (n + 1) + ": bilinmeyen anahtar " + k);
                }
                if (section == "gumus" || section == "altin")
                {
                    if (string.IsNullOrEmpty(sceneKey)) { book.errors.Add("satir " + (n + 1) + ": sahne kimligi yok"); section = null; continue; }
                    string id = section + ":" + sceneKey;
                    if (book.scenes.ContainsKey(id)) book.errors.Add("satir " + (n + 1) + ": tekrar eden sahne " + id);
                    scene = new DialogueScene { id = id };
                    book.scenes[id] = scene;
                }
                else if (section != "gundelik" && section != "savas")
                {
                    book.errors.Add("satir " + (n + 1) + ": bilinmeyen bolum " + section);
                    section = null;
                }
                continue;
            }
            if (section == null) { book.errors.Add("satir " + (n + 1) + ": bolum disinda metin"); continue; }

            if (section == "gundelik" || section == "savas")
            {
                if (!line.StartsWith("- ", StringComparison.Ordinal)) { book.errors.Add("satir " + (n + 1) + ": havuz satiri '- ' ile baslamali"); continue; }
                var dl = new DialogueLine { text = line.Substring(2).Trim(), minTier = minTier, state = stateKey, battleEvent = battleEvent };
                (section == "savas" ? book.battle : book.casual).Add(dl);
                continue;
            }

            // sahne
            if (line.StartsWith("? ", StringComparison.Ordinal))
            {
                if (group == null)
                {
                    group = new DialogueStep { choices = new List<DialogueChoice>() };
                    scene.steps.Add(group);
                }
                string body = line.Substring(2);
                var choice = new DialogueChoice();
                int arrow = body.IndexOf("=>", StringComparison.Ordinal);
                if (arrow >= 0)
                {
                    foreach (string e in body.Substring(arrow + 2).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
                        choice.effects.Add(e);
                    body = body.Substring(0, arrow);
                }
                choice.text = body.Trim();
                group.choices.Add(choice);
                lastChoice = choice;
                continue;
            }
            if (line.StartsWith("= ", StringComparison.Ordinal))
            {
                if (lastChoice == null) { book.errors.Add("satir " + (n + 1) + ": cevap seceneksiz"); continue; }
                lastChoice.replies.Add(line.Substring(2).Trim());
                continue;
            }
            group = null; lastChoice = null;
            bool narr = line.StartsWith("* ", StringComparison.Ordinal);
            scene.steps.Add(new DialogueStep { text = narr ? line.Substring(2).Trim() : line, narration = narr });
        }
        foreach (var kv in book.scenes)
            if (kv.Value.steps.Count == 0) book.errors.Add("bos sahne " + kv.Key);
        return book;
    }

    public DialogueScene Scene(string id)
    {
        return id != null && scenes.TryGetValue(id, out DialogueScene s) ? s : null;
    }

    /// <summary>Havuzdaki satir sayisi (durum ve kademe filtresiz).</summary>
    public int CasualCount(string state = "")
    {
        int c = 0;
        foreach (DialogueLine l in casual) if (l.state == state) c++;
        return c;
    }
}

/// <summary>Gundelik ve savas satirlarini secer; degiskenleri doldurur (saf).</summary>
public static class DialoguePicker
{
    /// <summary>
    /// Gundelik havuzun durumu: kirginsa "kirgin", yaraliysa "yarali", Ebe yorgunsa "yorgun"; romantizm yolunda bazen
    /// "romantik". Havuz bossa olagan havuza duser.
    /// </summary>
    public static string CasualState(NpcBondState s, bool injured, bool ebeTired, int roll)
    {
        if (s == null) return "";
        if (s.Grudging) return "kirgin";
        if (injured) return "yarali";
        if (ebeTired && s.id == NpcIds.Ebe) return "yorgun";
        if (s.path == (int)BondPath.Romantizm && (roll & 3) == 0) return "romantik";
        return "";
    }

    /// <summary>
    /// Havuzdan satir: durum havuzu (bossa olagan), kademe uygun, degiskenleri dolabilen, son soylenenle ayni olmayan.
    /// Tek aday varsa (ve son soylenen oysa) yine o. Hic yoksa null.
    /// </summary>
    public static string PickCasual(DialogueBook book, NpcBondState s, IliskiSaveState all, string state, int seed, int dayIndex)
    {
        if (book == null || s == null) return null;
        List<string> pool = Candidates(book.casual, s, all, state, "", dayIndex);
        if (pool.Count == 0 && state != "") pool = Candidates(book.casual, s, all, "", "", dayIndex);
        if (pool.Count == 0) return null;
        if (pool.Count > 1) pool.Remove(s.lastCasual);
        string pick = pool[Math.Abs(seed) % pool.Count];
        s.lastCasual = pick;
        return pick;
    }

    public static string PickBattle(DialogueBook book, NpcBondState s, IliskiSaveState all, string battleEvent, int seed, string last)
    {
        if (book == null) return null;
        List<string> pool = Candidates(book.battle, s, all, null, battleEvent, 0);
        if (pool.Count == 0) return null;
        if (pool.Count > 1 && last != null) pool.Remove(last);
        return pool[Math.Abs(seed) % pool.Count];
    }

    private static List<string> Candidates(List<DialogueLine> lines, NpcBondState s, IliskiSaveState all, string state, string battleEvent, int dayIndex)
    {
        var list = new List<string>();
        foreach (DialogueLine l in lines)
        {
            if (state != null && l.state != state) continue;
            if (l.battleEvent != battleEvent) continue;
            if (s != null && l.minTier > s.tier) continue;
            string filled = Fill(l.text, s, all, dayIndex);
            if (filled != null && !list.Contains(filled)) list.Add(filled);
        }
        return list;
    }

    /// <summary>Degiskenleri doldurur; doldurulamayan degisken varsa null (satir atlanir).</summary>
    public static string Fill(string text, NpcBondState s, IliskiSaveState all, int dayIndex)
    {
        if (string.IsNullOrEmpty(text) || text.IndexOf('{') < 0) return text;
        var sb = new StringBuilder();
        int i = 0;
        while (i < text.Length)
        {
            int open = text.IndexOf('{', i);
            if (open < 0) { sb.Append(text, i, text.Length - i); break; }
            int close = text.IndexOf('}', open);
            if (close < 0) { sb.Append(text, i, text.Length - i); break; }
            sb.Append(text, i, open - i);
            string key = text.Substring(open + 1, close - open - 1);
            string value = Resolve(key, s, all, dayIndex);
            if (value == null) return null;
            sb.Append(value);
            i = close + 1;
        }
        return sb.ToString();
    }

    private static string Resolve(string key, NpcBondState s, IliskiSaveState all, int dayIndex)
    {
        if (key == "ad") return all != null && !string.IsNullOrEmpty(all.heroName) ? all.heroName : null;
        if (key == "gun") return IliskiRules.DisplayDay(dayIndex).ToString();
        if (key.StartsWith("ani:", StringComparison.Ordinal) && s != null)
        {
            string kind = key.Substring(4);
            for (int i = s.memories.Count - 1; i >= 0; i--)
                if (s.memories[i].kind == kind && !string.IsNullOrEmpty(s.memories[i].enemy)) return s.memories[i].enemy;
            return null;
        }
        return null;
    }
}
