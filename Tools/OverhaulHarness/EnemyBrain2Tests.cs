using System;
using System.Collections.Generic;
using System.IO;
using System.Globalization;

// Kalan dusmanlarin karar motoruna donusumu: hamle listeleri, boss profili -> hamle eslemesi, kacinma/boss sersemleme
// kurallari, zeka seviyeleri, duello kurali, cesitlilik bandi ve durus erken bitisi. RunExtraGroups() icinden cagrilir.
public static partial class Program
{
    public static void EnemyBrain2Groups()
    {
        Group("EB2-1 Donusen turlerin hamle listeleri", B2ConvertedMoves);
        Group("EB2-2 Zeka seviyeleri ve aileler", B2Intelligence);
        Group("EB2-3 Boss profili -> hamle (13 tur)", B2BossMapping);
        Group("EB2-4 Boss dizileri ve ekler", B2BossSequences);
        Group("EB2-5 Alti boss profil asset'i", B2BossAssets);
        Group("EB2-6 Kacinma ve boss sersemleme kurali", B2ReactionRules);
        Group("EB2-7 Duello kurali", B2Duel);
        Group("EB2-8 Cesitlilik bandi ve durus erken bitisi", B2BandAndStance);
    }

    private static void B2ValidateList(string label, List<AttackDefinition> moves)
    {
        Check(label + " liste bos degil", moves != null && moves.Count > 0);
        List<string> issues = new List<string>();
        HashSet<string> ids = new HashSet<string>();
        bool unique = true, trackOk = true;
        foreach (AttackDefinition m in moves)
        {
            issues.AddRange(AttackDefinition.Validate(m, 0.22f, 0.35f));
            if (!ids.Add(m.id)) unique = false;
            if (m.IsAttack && m.trackSeconds > m.windup + 1e-4f) trackOk = false;
        }
        Check(label + " adalet kurallarina uyar", issues.Count == 0, string.Join("; ", issues));
        Check(label + " kimlikler tekil", unique);
        Check(label + " izleme hazirliktan uzun degil", trackOk);
    }

    private static AttackDefinition B2Find(List<AttackDefinition> l, string id) => l.Find(m => m.id == id);

    // ───────────────────────── 1 ─────────────────────────
    private static void B2ConvertedMoves()
    {
        EnemyArchetype[] types = { EnemyArchetype.Dasher, EnemyArchetype.Deadeye, EnemyArchetype.Kamikaze, EnemyArchetype.WardenLinker };
        foreach (EnemyArchetype a in types) B2ValidateList(a.ToString(), EnemyMoveLibrary.For(a));

        List<AttackDefinition> dasher = EnemyMoveLibrary.Dasher();
        AttackDefinition shot = B2Find(dasher, "shot");
        Check("Dasher atisi menzilli, carpisilmaz", EnemyMoveLibrary.IsRangedMotion(shot.motionIndex) && !shot.clashable);
        AttackDefinition side = B2Find(dasher, "side_dash");
        Check("Dasher yan atilma saldiri degil, maliyet 0", !side.IsAttack && side.threatCost == 0 && side.lungeDistance > 4f);
        AttackDefinition evade = B2Find(dasher, "evade");
        Check("Dasher kacinma gozlenen saldiriya bagli, saldiri degil", evade.requiresPlayerAttack && !evade.IsAttack && evade.threatCost == 0);
        Check("Dasher kacinma bekleme sureli (zar yerine)", evade.cooldown >= 2f);
        Check("Dasher kacinma Egitimli", evade.minIntelligence == EnemyIntelligence.Trained);

        List<AttackDefinition> fe = EnemyMoveLibrary.DasherFalseExit(0.22f, 0.3f, 0.38f);
        B2ValidateList("Dasher Sahte Cikis", fe);
        AttackDefinition snap = B2Find(fe, "snap");
        Check("Sahte Cikis hamlesi kendi uyarisi (adil taban ustu) ve izlemesi", snap.IsAttack && snap.windup >= 0.35f && snap.trackSeconds > 0f && snap.Has(AttackTag.FollowUp));
        Check("Sahte Cikis atilmalari saldiri degil", !B2Find(fe, "false_exit").IsAttack && !B2Find(fe, "false_exit_escape").IsAttack);
        Check("Sahte Cikis Veteran (elit)", B2Find(fe, "false_exit").minIntelligence == EnemyIntelligence.Veteran);

        List<AttackDefinition> dead = EnemyMoveLibrary.Deadeye();
        AttackDefinition aim = B2Find(dead, "aim_shot");
        Check("Deadeye nisan kilidi: taahhut %70, izleme taahhude kadar", Math.Abs(aim.commitAt01 - 0.7f) < 1e-3f && aim.trackSeconds <= aim.windup * aim.commitAt01 + 1e-3f);
        Check("Deadeye yer degistirme saldiri degil", !B2Find(dead, "reposition").IsAttack);
        Check("Deadeye kontrol atisi uyarili zincir adimi", B2Find(dead, "control_shot").IsAttack && B2Find(dead, "control_shot").Has(AttackTag.FollowUp));

        List<AttackDefinition> kam = EnemyMoveLibrary.Kamikaze();
        AttackDefinition fuse = B2Find(kam, "fuse");
        Check("Kamikaze fitili alan: parry'lenir (sondurur), carpisilmaz, kacilir", fuse.weight == ThreatWeight.Area && fuse.parryable && !fuse.clashable && fuse.dodgeable);
        Check("Kamikaze fitili maliyet 2, taahhutten sonra zirhli", fuse.threatCost == 2 && fuse.superArmor && fuse.commitAt01 >= 0.45f);
        Check("Kamikaze fitili agir taban", fuse.windup >= 0.35f && fuse.IsHeavy);
        Check("Kamikaze zincir fitili yalniz zincirle", B2Find(kam, "chain_fuse").Has(AttackTag.FollowUp));

        List<AttackDefinition> link = EnemyMoveLibrary.WardenLinker();
        Check("WardenLinker hamleleri saldiri degil, butce 0", link.TrueForAll(m => !m.IsAttack && m.threatCost == 0));

        List<AttackDefinition> berserk = EnemyMoveLibrary.WardenBerserk(13f, 0.35f, 1.4f);
        B2ValidateList("Warden gozu donmus", berserk);
        AttackDefinition charge = berserk[0];
        NearEq("Warden hucum mesafesi = hiz x sure", 4.55f, charge.lungeDistance);
        Check("Warden hucumu uyarili ve sinirli izleme", charge.windup >= 0.22f && charge.trackSeconds < charge.windup && charge.trackDegreesPerSecond <= 200f);
    }

    // ───────────────────────── 2 ─────────────────────────
    private static void B2Intelligence()
    {
        Eq("Dasher Egitimli", EnemyIntelligence.Trained, EnemyMoveLibrary.DefaultIntelligence(EnemyArchetype.Dasher, false));
        Eq("Dasher elit Veteran", EnemyIntelligence.Veteran, EnemyMoveLibrary.DefaultIntelligence(EnemyArchetype.Dasher, true));
        Eq("Deadeye Egitimli", EnemyIntelligence.Trained, EnemyMoveLibrary.DefaultIntelligence(EnemyArchetype.Deadeye, false));
        Eq("Kamikaze Icgudusel", EnemyIntelligence.Instinct, EnemyMoveLibrary.DefaultIntelligence(EnemyArchetype.Kamikaze, false));
        Eq("Kamikaze elit de Icgudusel", EnemyIntelligence.Instinct, EnemyMoveLibrary.DefaultIntelligence(EnemyArchetype.Kamikaze, true));
        Eq("WardenLinker Egitimli", EnemyIntelligence.Trained, EnemyMoveLibrary.DefaultIntelligence(EnemyArchetype.WardenLinker, false));
        Eq("Boss Usta", EnemyIntelligence.Master, EnemyMoveLibrary.DefaultIntelligence(EnemyArchetype.Boss, false));
        Eq("Dasher -> Assassin ailesi", EnemyArchetype.Assassin, EnemyMoveLibrary.Family(EnemyArchetype.Dasher));
        Eq("Deadeye -> Caster ailesi", EnemyArchetype.Caster, EnemyMoveLibrary.Family(EnemyArchetype.Deadeye));
        Eq("Kamikaze -> Berserker ailesi", EnemyArchetype.Berserker, EnemyMoveLibrary.Family(EnemyArchetype.Kamikaze));
        Eq("WardenLinker -> Resonator ailesi", EnemyArchetype.Resonator, EnemyMoveLibrary.Family(EnemyArchetype.WardenLinker));
        // Kacinma Egitimli seviyede secilebilir; Icgudusel secemez.
        AttackDefinition evade = B2Find(EnemyMoveLibrary.Dasher(), "evade");
        BrainContext c = new BrainContext { distance = 2f, lineOfSight = true, intelligence = EnemyIntelligence.Instinct, budgetAvailable = 9, playerAttacking = true };
        Check("Icgudusel kacinma secemez", !UtilityBrain.IsValid(evade, c, null));
        c.intelligence = EnemyIntelligence.Trained;
        Check("Egitimli, oyuncu saldirirken kacinma secebilir", UtilityBrain.IsValid(evade, c, null));
        c.playerAttacking = false;
        Check("Oyuncu saldirmiyorsa kacinma yok", !UtilityBrain.IsValid(evade, c, null));
    }

    // ───────────────────────── 3 ─────────────────────────
    private static EnemyMoveLibrary.BossMoveSpec B2Spec(BossMoveType t, float w = 1f, bool heavy = false)
    {
        return new EnemyMoveLibrary.BossMoveSpec
        {
            type = t, weight = w, minRange = 0f, maxRange = 99f, recovery = 0.6f, moveCooldown = 0f, windup = 0.6f, count = 3,
            radius = 2.5f, damageMultiplier = 1f, duration = 1.2f, heavy = heavy
        };
    }

    private static void B2BossMapping()
    {
        List<EnemyMoveLibrary.BossMoveSpec> specs = new List<EnemyMoveLibrary.BossMoveSpec>();
        for (int i = 0; i < EnemyMoveLibrary.BossMoveTypeCount; i++) specs.Add(B2Spec((BossMoveType)i, 1f + i * 0.1f));
        List<AttackDefinition> moves = EnemyMoveLibrary.BossMoves(specs, EnemyMoveLibrary.BossTuning.Default, true);
        B2ValidateList("Boss 13 tur", moves);

        for (int i = 0; i < EnemyMoveLibrary.BossMoveTypeCount; i++)
        {
            BossMoveType t = (BossMoveType)i;
            AttackDefinition lead = B2Find(moves, EnemyMoveLibrary.BossKey(t));
            Check("bas hamle var: " + t, lead != null);
            if (lead == null) continue;
            Check("bas hamle tek basina secilebilir: " + t, !lead.Has(AttackTag.FollowUp));
            NearEq("bas hamle agirligi profilden: " + t, 1f + i * 0.1f, lead.baseWeight);
            if (lead.IsAttack) Check("boss saldirisi super zirhli: " + t, lead.superArmor);
        }

        AttackDefinition slam = B2Find(moves, "ground_slam");
        Check("yer vurusu alan: parry/carpisma yok, kacilir", slam.weight == ThreatWeight.Area && !slam.parryable && !slam.clashable && slam.dodgeable && slam.threatCost == 3);
        AttackDefinition leap = B2Find(moves, "leap");
        Check("sicrama alan: parry/carpisma yok, kacilir", leap.weight == ThreatWeight.Area && !leap.parryable && !leap.clashable && leap.dodgeable);
        Check("sicrama hedefi taahhutten once donar (izleme <= taahhut)", leap.trackSeconds <= leap.windup * leap.commitAt01 + 1e-3f);
        AttackDefinition dash = B2Find(moves, "dash");
        Check("atilma carpisilir ve parry'lenir", dash.clashable && dash.parryable && dash.lungeDistance > 3f);
        Check("golge atilmasi carpisilir", B2Find(moves, "shadow_dash").clashable);
        AttackDefinition comboLast = B2Find(moves, "combo_last");
        Check("kombo sonu agir: parry'lenmez, carpisilir", comboLast.IsHeavy && !comboLast.parryable && comboLast.clashable && comboLast.Has(AttackTag.FollowUp));
        Check("kombo ilk vurus hafif", B2Find(moves, "combo").parryable);
        AttackDefinition guard = B2Find(moves, "guard");
        Check("gard durusu gard sayacini kullanir, saldiri degil", guard.guardDuringWindup && !guard.IsAttack && guard.threatCost == 0);
        Check("gard karsiligi zincir adimi", B2Find(moves, "guard_counter").Has(AttackTag.FollowUp));
        AttackDefinition delayed = B2Find(moves, "delayed");
        Check("gecikmeli vurus sahte hamle: taahhutten once iptal", delayed.Has(AttackTag.Feint) && delayed.feintAt01 < delayed.commitAt01 && delayed.Has(AttackTag.AntiParry));
        Check("gecikmeli vurusun gercek darbesi ayri adim", B2Find(moves, "delayed_strike").IsAttack && B2Find(moves, "delayed_strike").Has(AttackTag.FollowUp));
        Check("Kanli Kabul durusu saldiri degil", !B2Find(moves, "blood_stance").IsAttack);
        AttackDefinition bl = B2Find(moves, "blood_lunge");
        Check("Kanli Kabul atilmasi agir ve carpisilir", bl.IsHeavy && !bl.parryable && bl.clashable);
        Check("cagirma saldiri degil", !B2Find(moves, "summon").IsAttack);
        Check("mermi hamleleri carpisilmaz (mermi kendi tehdidi)", !B2Find(moves, "fan").clashable && !B2Find(moves, "bullets").clashable
            && EnemyMoveLibrary.IsRangedMotion(B2Find(moves, "fan").motionIndex));
        Check("zincir agir son adimi var", B2Find(moves, "chain_last_heavy") != null && !B2Find(moves, "chain_last_heavy").parryable);
        Check("yanki atilma adimi saldiri degil", B2Find(moves, "echo_dash") != null && !B2Find(moves, "echo_dash").IsAttack);
        // V3 P8: Adim rastgele dokunulmaz zincir adimi degil, ritim okumasiyla gorunur siyrilma (tepkisel, zar yok).
        Check("Insan golgesi Adim'i saldiri degil, tepkisel siyrilma", B2Find(moves, "sidestep") != null && !B2Find(moves, "sidestep").IsAttack
            && B2Find(moves, "sidestep").Has(AttackTag.Reactive) && B2Find(moves, "sidestep").defenseKind == (int)EnemyDefenseKind.Slip
            && !B2Find(moves, "sidestep").Has(AttackTag.FollowUp));
        Check("Adim yalniz Insan golgesinde", B2Find(EnemyMoveLibrary.BossMoves(specs, EnemyMoveLibrary.BossTuning.Default, false), "sidestep") == null);

        // Profil uyari degeri adil tabanin altindaysa tabana cekilir.
        EnemyMoveLibrary.BossMoveSpec low = B2Spec(BossMoveType.GroundSlam);
        low.windup = 0.1f;
        AttackDefinition lowSlam = EnemyMoveLibrary.BossMoves(new List<EnemyMoveLibrary.BossMoveSpec> { low }, EnemyMoveLibrary.BossTuning.Default, false)[0];
        Check("cok kisa profil uyarisi agir tabana cekilir", lowSlam.windup >= 0.35f);

        // Profilsiz boss: eski repertuvar.
        List<EnemyMoveLibrary.BossMoveSpec> p1 = EnemyMoveLibrary.LegacyBossSpecs(1, EnemyMoveLibrary.BossTuning.Default, 0.5f, 0.2f);
        List<EnemyMoveLibrary.BossMoveSpec> p2 = EnemyMoveLibrary.LegacyBossSpecs(2, EnemyMoveLibrary.BossTuning.Default, 0.5f, 0.2f);
        Check("profilsiz 1. faz: kombo + atilma", p1.Count == 2 && p1[0].type == BossMoveType.MeleeCombo && p1[1].type == BossMoveType.SprintDash);
        Check("profilsiz kombo yakin, atilma uzak", p1[0].maxRange <= p1[1].minRange + 1e-3f);
        Check("profilsiz 2. faz: mermi halkasi", p2.Count == 1 && p2[0].type == BossMoveType.BulletRing);
        B2ValidateList("profilsiz boss 1. faz", EnemyMoveLibrary.BossMoves(p1, EnemyMoveLibrary.BossTuning.Default, false));
        B2ValidateList("profilsiz boss 2. faz", EnemyMoveLibrary.BossMoves(p2, EnemyMoveLibrary.BossTuning.Default, false));
    }

    // ───────────────────────── 4 ─────────────────────────
    private static void B2BossSequences()
    {
        List<string> combo = EnemyMoveLibrary.BossSequence(BossMoveType.MeleeCombo, 0, true, 3, "");
        Check("3'lu kombo: ara + agir son", combo.Count == 2 && combo[0] == "combo_2" && combo[1] == "combo_last");
        Check("tek vuruslu kombo dizisiz", EnemyMoveLibrary.BossSequence(BossMoveType.MeleeCombo, 0, true, 1, "").Count == 0);
        List<string> chain = EnemyMoveLibrary.BossSequence(BossMoveType.ChainStrike, 4, true, 3, "");
        Check("4'lu zincir: 2 ara + agir son", chain.Count == 3 && chain[2] == "chain_last_heavy" && chain[0] == "chain_next");
        List<string> chainLight = EnemyMoveLibrary.BossSequence(BossMoveType.ChainStrike, 2, false, 3, "");
        Check("2'li hafif zincir: yalniz son", chainLight.Count == 1 && chainLight[0] == "chain_last");
        Check("en az 2 vurus (count 1 bile)", EnemyMoveLibrary.BossSequence(BossMoveType.ChainStrike, 1, false, 3, "").Count == 1);

        // Ayni turden ikinci girdi "#2" ekiyle ayrilir; dizi adimlari da ekli.
        List<EnemyMoveLibrary.BossMoveSpec> twin = new List<EnemyMoveLibrary.BossMoveSpec> { B2Spec(BossMoveType.ChainStrike), B2Spec(BossMoveType.ChainStrike, 2f) };
        List<AttackDefinition> m = EnemyMoveLibrary.BossMoves(twin, EnemyMoveLibrary.BossTuning.Default, false);
        B2ValidateList("ikiz zincir girdisi", m);
        Check("ikinci girdi ekli bas hamle", B2Find(m, "chain#2") != null && Math.Abs(B2Find(m, "chain#2").baseWeight - 2f) < 1e-3f);
        List<string> s2 = EnemyMoveLibrary.BossSequence(BossMoveType.ChainStrike, 3, false, 3, "#2");
        Check("ekli dizi ekli adimlara gider", s2.TrueForAll(id => B2Find(m, id) != null));
        Eq("ek ayrilir", "chain_next", EnemyMoveLibrary.StripSuffix("chain_next#2"));
        Eq("ek okunur", "#2", EnemyMoveLibrary.SuffixOf("chain_next#2"));
        Eq("eksiz kimlik", "", EnemyMoveLibrary.SuffixOf("combo"));

        // Agirligi 0 girdi hamle uretmez.
        List<EnemyMoveLibrary.BossMoveSpec> zero = new List<EnemyMoveLibrary.BossMoveSpec> { B2Spec(BossMoveType.GroundSlam, 0f) };
        Check("agirlik 0 girdi atlanir", EnemyMoveLibrary.BossMoves(zero, EnemyMoveLibrary.BossTuning.Default, false).Count == 0);
    }

    // ───────────────────────── 5 ─────────────────────────
    private static string B2FindBossFolder()
    {
        string dir = AppContext.BaseDirectory;
        for (int i = 0; i < 8 && dir != null; i++)
        {
            string p = Path.Combine(dir, "Assets", "_Project", "ScriptableObjects", "Bosses");
            if (Directory.Exists(p)) return p;
            dir = Path.GetDirectoryName(dir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        }
        return null;
    }

    // Asset YAML'inden phase1Moves / phase2Moves girdilerini okur (yalniz sayi alanlari; Unity gerekmez).
    private static List<EnemyMoveLibrary.BossMoveSpec> B2ParsePhase(string[] lines, string listName)
    {
        List<EnemyMoveLibrary.BossMoveSpec> list = new List<EnemyMoveLibrary.BossMoveSpec>();
        bool inList = false;
        EnemyMoveLibrary.BossMoveSpec cur = default;
        bool has = false;
        foreach (string raw in lines)
        {
            string line = raw.TrimEnd();
            if (line.StartsWith("  " + listName + ":")) { inList = true; if (line.EndsWith("[]")) break; continue; }
            if (!inList) continue;
            if (line.StartsWith("  ") && !line.StartsWith("  -") && !line.StartsWith("    ")) break; // sonraki alan
            string t = line.Trim();
            if (t.StartsWith("- type:"))
            {
                if (has) list.Add(cur);
                cur = default; has = true;
                cur.type = (BossMoveType)int.Parse(t.Substring(7).Trim(), CultureInfo.InvariantCulture);
                continue;
            }
            int c = t.IndexOf(':');
            if (c < 0 || !has) continue;
            string k = t.Substring(0, c).Trim(), v = t.Substring(c + 1).Trim();
            float f;
            if (!float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out f)) continue;
            switch (k)
            {
                case "weight": cur.weight = f; break;
                case "minRange": cur.minRange = f; break;
                case "maxRange": cur.maxRange = f; break;
                case "recovery": cur.recovery = f; break;
                case "moveCooldown": cur.moveCooldown = f; break;
                case "windup": cur.windup = f; break;
                case "count": cur.count = (int)f; break;
                case "radius": cur.radius = f; break;
                case "damageMultiplier": cur.damageMultiplier = f; break;
                case "duration": cur.duration = f; break;
                case "heavy": cur.heavy = f > 0.5f; break;
            }
        }
        if (has) list.Add(cur);
        return list;
    }

    private static void B2BossAssets()
    {
        string folder = B2FindBossFolder();
        Check("boss profil klasoru bulundu", folder != null);
        if (folder == null) return;
        string[] files = Directory.GetFiles(folder, "*.asset");
        // 2A kosu yapisi: ilk buyuk boss ve iki rota bossu icin yer tutucu profil (Boss_YerTutucu_*); mini boss yer tutucusu
        // Hat 3A'da kalici Boss_OrsParcasi oldu.
        int placeholders = Array.FindAll(files, f => Path.GetFileName(f).StartsWith("Boss_YerTutucu_")).Length;
        Eq("yedi kalici boss profili (Ors Parcasi dahil)", 7, files.Length - placeholders);
        Eq("uc yer tutucu boss profili (2A; mini boss 3A'da kalici)", 3, placeholders);
        HashSet<BossMoveType> used = new HashSet<BossMoveType>();
        foreach (string f in files)
        {
            string name = Path.GetFileNameWithoutExtension(f);
            string[] lines = File.ReadAllLines(f);
            bool mirrorHuman = Array.Exists(lines, l => l.Trim() == "isMirror: 1") && Array.Exists(lines, l => l.Trim() == "mirrorForm: 1");
            foreach (string phase in new[] { "phase1Moves", "phase2Moves" })
            {
                List<EnemyMoveLibrary.BossMoveSpec> specs = B2ParsePhase(lines, phase);
                if (specs.Count == 0) continue;
                List<AttackDefinition> moves = EnemyMoveLibrary.BossMoves(specs, EnemyMoveLibrary.BossTuning.Default, mirrorHuman);
                B2ValidateList(name + " " + phase, moves);
                Dictionary<BossMoveType, int> seen = new Dictionary<BossMoveType, int>();
                bool allLeads = true;
                foreach (EnemyMoveLibrary.BossMoveSpec s in specs)
                {
                    if (s.weight <= 0f) continue;
                    used.Add(s.type);
                    int n; seen.TryGetValue(s.type, out n); seen[s.type] = n + 1;
                    string id = EnemyMoveLibrary.BossKey(s.type) + (n == 0 ? "" : "#" + (n + 1));
                    AttackDefinition lead = B2Find(moves, id);
                    if (lead == null || lead.Has(AttackTag.FollowUp)) allLeads = false;
                    foreach (string step in EnemyMoveLibrary.BossSequence(s.type, s.count, s.heavy, 3, n == 0 ? "" : "#" + (n + 1)))
                        if (B2Find(moves, step) == null) allLeads = false;
                }
                Check(name + " " + phase + " her girdinin bas hamlesi ve dizi adimlari var", allLeads);
            }
        }
        Check("profiller en az 12 hamle turunu kullaniyor", used.Count >= 12, "kullanilan=" + used.Count);
    }

    // ───────────────────────── 6 ─────────────────────────
    private static void B2ReactionRules()
    {
        Check("kacinma: karar anlinda, oyuncu hazirlikta, menzilde", EnemyReactionRules.EvadeAllowed(true, true, 2f, 4f, false));
        Check("kacinma: kendi hamlesi surerken yok", !EnemyReactionRules.EvadeAllowed(false, true, 2f, 4f, false));
        Check("kacinma: vurus inmisse (hazirlik degil) yok", !EnemyReactionRules.EvadeAllowed(true, false, 2f, 4f, false));
        Check("kacinma: menzil disinda yok", !EnemyReactionRules.EvadeAllowed(true, true, 5f, 4f, false));
        Check("kacinma: ceza penceresinde yok", !EnemyReactionRules.EvadeAllowed(true, true, 2f, 4f, true));

        Check("boss: senaryolu arada sersemleme yok", !EnemyReactionRules.BossAcceptsStun(true, true, true, 2f, true));
        Check("boss: denge kirilmasi keser", EnemyReactionRules.BossAcceptsStun(false, true, false, 0.3f, false));
        // V3 P8: kesip kesmemek hamle verisinin karari (EnemyParryReactionRules.Plan); kesen tepkinin sersemlemesi kabul edilir.
        Check("boss: parry tepkisinin kestigi hamlede sersemleme kabul", EnemyReactionRules.BossAcceptsStun(false, false, true, 0.25f, false));
        Check("boss: isabet sendelemesi yok", !EnemyReactionRules.BossAcceptsStun(false, false, false, 0.1f, true));
        Check("boss: uzun dis sersemleme aralikla", EnemyReactionRules.BossAcceptsStun(false, false, false, 1.2f, true)
            && !EnemyReactionRules.BossAcceptsStun(false, false, false, 1.2f, false));

        // Uzun sersemleme araligi BreakLimiter ile: 3 sn dolmadan ikinci yok.
        BreakLimiter gap = new BreakLimiter(EnemyReactionRules.BossLongStunGap);
        Check("ilk uzun sersemleme serbest", gap.CanBreak(0f));
        gap.NoteBreakStarted(); gap.NoteBreakEnded(1.2f);
        Check("bitisinden 3 sn icinde ikinci yok", !gap.CanBreak(3.5f));
        Check("3 sn sonra serbest", gap.CanBreak(4.3f));
    }

    // ───────────────────────── 7 ─────────────────────────
    private static void B2Duel()
    {
        DuelEncounterRules r = new DuelEncounterRules();
        Check("duello: katilan oda ilk dalgada", EncounterDensity.IsDuel(r, DensityEncounter.Normal, 1, 0, true, 0, true, false, false));
        Check("duello: ikinci dalgada yok", !EncounterDensity.IsDuel(r, DensityEncounter.Normal, 1, 1, true, 5, true, false, false));
        Check("duello: elit odada yok", !EncounterDensity.IsDuel(r, DensityEncounter.Elite, 1, 0, true, 5, true, false, false));
        Check("duello: aday yoksa yok", !EncounterDensity.IsDuel(r, DensityEncounter.Normal, 1, 0, true, 5, false, false, false));
        Check("duello: dalgada baska zorunlu (elit/boss) varsa yok", !EncounterDensity.IsDuel(r, DensityEncounter.Normal, 1, 0, true, 5, true, true, false));
        Check("duello: kalabalik dalgada yok", !EncounterDensity.IsDuel(r, DensityEncounter.Normal, 1, 0, true, 5, true, false, true));
        Check("duello: kapaliyken yok", !EncounterDensity.IsDuel(new DuelEncounterRules { enabled = false }, DensityEncounter.Normal, 1, 0, true, 5, true, false, false));
        Check("duello: ilk odalarda tohumlu yok", !EncounterDensity.IsDuel(new DuelEncounterRules { chance = 1f }, DensityEncounter.Normal, 1, 0, false, 1, true, false, false));
        Check("duello: olasilik 1 ve yeterli oda", EncounterDensity.IsDuel(new DuelEncounterRules { chance = 1f }, DensityEncounter.Normal, 1, 0, false, 2, true, false, false));
        Check("duello: olasilik 0 ise yalniz katilim", !EncounterDensity.IsDuel(new DuelEncounterRules { chance = 0f }, DensityEncounter.Normal, 1, 0, false, 9, true, false, false));

        // Tohumlu olasilik ~%8 ve deterministik.
        int hits = 0;
        for (int s = 0; s < 4000; s++) if (EncounterDensity.IsDuel(r, DensityEncounter.Normal, s * 7919 + 13, 0, false, 5, true, false, false)) hits++;
        float rate = hits / 4000f;
        Check("tohumlu duello orani %8 civari", rate > 0.05f && rate < 0.11f, "oran=" + rate);
        Check("ayni tohum ayni karar", EncounterDensity.IsDuel(r, DensityEncounter.Normal, 777, 0, false, 5, true, false, false)
            == EncounterDensity.IsDuel(r, DensityEncounter.Normal, 777, 0, false, 5, true, false, false));
        Check("duello ve kalabalik ayri zar", EncounterDensity.DuelSeedSalt != 0);

        List<bool> cap = new List<bool> { false, true, true };
        List<bool> canElite = new List<bool> { true, false, true };
        List<bool> elite = new List<bool> { false, false, false };
        Eq("duellocu: uygun ve elit yapilabilir tek aday", 2, EncounterDensity.PickDuelist(cap, canElite, elite, 5));
        Eq("duellocu: aday yok", -1, EncounterDensity.PickDuelist(new List<bool> { false, true }, new List<bool> { true, false }, new List<bool> { false, false }, 5));
        List<bool> cap2 = new List<bool> { true, true, true };
        List<bool> ce2 = new List<bool> { true, true, true };
        List<bool> el2 = new List<bool> { false, true, false };
        Eq("duellocu: zaten elit olan oncelikli", 1, EncounterDensity.PickDuelist(cap2, ce2, el2, 99));

        DuelEncounterRules opt = new DuelEncounterRules { optInRooms = new[] { "Room_Duel_01" } };
        Check("katilim asset adiyla", opt.OptedIn("Room_Duel_01", "Avlu"));
        Check("katilim oda adiyla (buyuk/kucuk harf)", opt.OptedIn("x", "room_duel_01"));
        Check("katilmayan oda", !opt.OptedIn("Room_02", "Avlu"));

        // Altin ayni yoldan: dalganin butun payi tek duellocuya.
        int[] gold = EncounterDensity.DistributeGold(new List<int> { 12 }, 40);
        Check("duellocu dalganin butun altinini tasir", gold.Length == 1 && gold[0] == 40);
        Check("duello can carpani tanimli", r.healthMultiplier >= 1f && r.damageMultiplier > 0f);
    }

    // ───────────────────────── 8 ─────────────────────────
    private static void B2BandAndStance()
    {
        AttackDefinition a = new AttackDefinition { id = "a", baseWeight = 1f, maxRange = 9f, windup = 0.5f, threatCost = 1 };
        AttackDefinition b = new AttackDefinition { id = "b", baseWeight = 2.2f, maxRange = 9f, windup = 0.5f, threatCost = 1 };
        List<AttackDefinition> l = new List<AttackDefinition> { a, b };
        BrainContext c = new BrainContext { distance = 4.5f, lineOfSight = true, intelligence = EnemyIntelligence.Master, budgetAvailable = 9 };
        Check("varsayilan bant dusuk agirligi eler", UtilityBrain.Choose(l, c, null, 0.01f) == b);
        Check("bant 0: dusuk agirlik da secilebilir (boss profil agirligi)", UtilityBrain.Choose(l, c, null, 0.01f, 0f) == a);
        Check("bant 0: yuksek roll yuksek agirlik", UtilityBrain.Choose(l, c, null, 0.95f, 0f) == b);

        EnemyStateMachine m = new EnemyStateMachine();
        AttackDefinition stance = new AttackDefinition { id = "guard", tags = AttackTag.NonAttack, windup = 0.1f, active = 2f, recovery = 0.2f, threatCost = 0, commitAt01 = 0.5f };
        m.Begin(stance, 0.1f, 0f);
        BrainTransition tr;
        Check("durus taahhude gecer", m.Tick(0.11f, out tr) && m.State == EnemyBrainState.Commit);
        Check("durus erken biter -> toparlanma", m.FinishActiveEarly(0.5f, out tr) && m.State == EnemyBrainState.Recover && tr.to == EnemyBrainState.Recover);
        NearEq("toparlanma suresi veri", 0.7f, m.StateEnd);

        EnemyStateMachine m2 = new EnemyStateMachine();
        AttackDefinition atk = new AttackDefinition { id = "hit", windup = 0.3f, active = 0.2f, recovery = 0.3f, threatCost = 1 };
        m2.Begin(atk, 0.3f, 0f);
        m2.Tick(0.31f, out tr);
        Check("saldirinin etkin evresi erken bitirilemez", !m2.FinishActiveEarly(0.35f, out tr) && m2.State == EnemyBrainState.Commit);
        Check("hazirlikta erken bitis yok", !new EnemyStateMachine().FinishActiveEarly(0f, out tr));
    }
}
