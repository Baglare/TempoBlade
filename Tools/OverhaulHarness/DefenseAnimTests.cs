using System;
using System.Collections.Generic;
using System.Reflection;

// Hat 2D baglamsal savunma animasyonu: klip secimi (en ozel kural, Kusursuz Parry dususu, eslesme yoksa genel klip) ve
// "kural suresi degismez" (secim kural sayilarina dokunmaz, karsilama bolumu kural suresine sigar). Program.Main cagirir.
public static partial class Program
{
    static void DefenseAnimGroups()
    {
        Group("2D baglamsal Parry: klip secimi", DaSelection);
        Group("2D baglamsal Parry: kural suresi degismez", DaTiming);
        Group("2D baglamsal Parry: tampon ayni karede cikar", DaBuffer);
        Group("2D baglamsal Parry: Kusursuz'da anahtar poz basta", DaKeyPose);
    }

    /// <summary>
    /// Karar B, 2. sart: klip kesilirken girdi tamponu kaybolmaz. Ayni Parry iki ikiz cozucuyle kosar; birinde savunma
    /// tuttugu kare baglamsal klip hesabi (secim, sinir, hiz, anahtar poz) yapilir. Tamponlanan saldiri ve Dash iki
    /// cozucuden ayni karede ve ilk yasal karede cikmali (klip yuzunden bir kare gecikme yok).
    /// </summary>
    private static void DaBuffer()
    {
        var r = new ActionRules();
        const float dt = 1f / 60f;
        var rules = DefenseAnimationMatch.DefaultRules();
        foreach (ActionKind kind in new[] { ActionKind.Attack, ActionKind.Dash })
            foreach (DefenseOutcomeClass outcome in new[] { DefenseOutcomeClass.Normal, DefenseOutcomeClass.Perfect })
            {
                var frames = new int[2];
                var kinds = new ActionKind[2];
                float legal = 0f, contact = 0f;
                for (int twin = 0; twin < 2; twin++)
                {
                    var a = new ActionResolver(r);
                    a.Begin(P2Parry(r), a.Request(ActionKind.Parry, 0f), 0.18f, 0f);
                    contact = a.Hand.ActiveStart + 0.05f;
                    ActionDecision req = a.Request(kind, contact - 0.02f);
                    if (req.Accepted)
                    {
                        // Parry sirasinda zaten yasal (Dash hareket seridinde): tampona girmez, basildigi karede cikar.
                        frames[twin] = 0; kinds[twin] = kind; legal = contact - 0.02f;
                        continue;
                    }
                    a.SetOutcomeCooldown(ActionKind.Parry, DefenseOutcomeRules.Cooldown(r, outcome, false, false));
                    a.CutActive(ActionKind.Parry, contact);
                    if (twin == 1)
                    {
                        var dk = outcome == DefenseOutcomeClass.Perfect ? DefenseAnimKind.PerfectParry : DefenseAnimKind.Parry;
                        DefenseAnimationRule rule = DefenseAnimationMatch.Resolve(rules, DaCtx(dk, "Melee", "slash", DefenseMotionClass.RightToLeft, DefenseWeightClass.Light));
                        float lim = DefenseAnimationMatch.LimitSeconds(r, dk);
                        DefenseAnimationMatch.PlaybackSpeed(0.4f, 0.55f, 1f, lim);
                        DefenseAnimationMatch.KeyPoseStart(0.4f, 0.55f, 0.12f, 1f, lim, out float _);
                        Check("ikiz: klip secildi (" + kind + ", " + outcome + ")", rule != null);
                    }
                    else legal = a.EarliestLegal(kind, contact);
                    frames[twin] = -1;
                    for (int f = 1; f < 120; f++)
                    {
                        float t = contact + f * dt;
                        a.Tick(t); a.Drain(null);
                        if (a.TryReleaseBuffer(t, out ActionDecision d)) { frames[twin] = f; kinds[twin] = d.kind; break; }
                    }
                }
                string tag = kind + " / " + outcome;
                Check("tamponlanan " + tag + " kaybolmaz", frames[0] >= 0 && frames[1] >= 0 && kinds[1] == kind, frames[1] + ". kare, " + kinds[1]);
                Eq("klipli ve klipsiz ayni kare: " + tag, frames[0], frames[1]);
                if (frames[1] == 0) continue;
                float at = contact + frames[1] * dt;
                Check("ilk yasal karede cikar: " + tag, at >= legal - 1e-5f && at - legal < dt + 1e-5f, at + " / yasal " + legal);
            }
    }

    /// <summary>
    /// Karar B, 3. sart: Kusursuz Parry'de karsilama bolumu sinira sigmiyorsa sure uzatilmaz; klip temas pozundan baslar
    /// (anahtar poz ilk karede), kalan karsilama yine sigmiyorsa hizlanir. Sigan klip bastan ve set hizinda oynar.
    /// </summary>
    private static void DaKeyPose()
    {
        var r = new ActionRules();
        float lpp = DefenseAnimationMatch.LimitSeconds(r, DefenseAnimKind.PerfectParry);
        float start = DefenseAnimationMatch.KeyPoseStart(0.4f, 0.55f, 0.3f, 1f, lpp, out float speed);
        NearEq("sigmayan Kusursuz klip temas pozundan baslar", 0.3f, start);
        Check("kalan karsilama sinira sigar", 0.4f * (0.55f - start) / speed <= lpp + 1e-4f, (0.4f * (0.55f - start) / speed).ToString());
        Check("hiz yavaslamaz", speed >= 1f - 1e-6f, speed.ToString());
        NearEq("kalan zaten sigiyorsa set hizinda", 1f, DefenseAnimationMatch.KeyPoseStart(0.4f, 0.4f, 0.2f, 1f, 0.2f, out float s2) >= 0f ? s2 : -1f);
        float st0 = DefenseAnimationMatch.KeyPoseStart(0.2f, 0.5f, 0.3f, 1f, lpp, out float s3);
        Check("sigan klip bastan ve set hizinda", st0 == 0f && Math.Abs(s3 - 1f) < 1e-6f);
        float st4 = DefenseAnimationMatch.KeyPoseStart(1.4f, 0.6f, 0.2f, 1f, lpp, out float s4);
        Check("cok uzun klip: anahtar pozdan baslar ve yine sigar", Math.Abs(st4 - 0.2f) < 1e-6f && 1.4f * (0.6f - st4) / s4 <= lpp + 1e-4f);
        float st5 = DefenseAnimationMatch.KeyPoseStart(0.4f, 0.55f, 0.9f, 1f, lpp, out float _);
        Check("anahtar poz karsilama sonundan sonra olamaz", st5 <= 0.55f - 0.05f + 1e-6f, st5.ToString());
    }

    private static DefenseAnimContext DaCtx(DefenseAnimKind k, string enemy, string attack, DefenseMotionClass m, DefenseWeightClass w)
    {
        return new DefenseAnimContext { kind = k, enemyType = enemy, attackId = attack, motion = m, weight = w };
    }

    private static string DaMove(List<DefenseAnimationRule> rules, DefenseAnimContext c)
    {
        DefenseAnimationRule r = DefenseAnimationMatch.Resolve(rules, c);
        return r != null ? r.move : null;
    }

    private static void DaSelection()
    {
        var rules = DefenseAnimationMatch.DefaultRules();
        var L = DefenseWeightClass.Light; var H = DefenseWeightClass.Heavy;

        Eq("Piyade slash (sagdan sola) -> Parry_RTL", "Parry_RTL", DaMove(rules, DaCtx(DefenseAnimKind.Parry, "Melee", "slash", DefenseMotionClass.RightToLeft, L)));
        Eq("Piyade slash_back (soldan saga) -> Parry_LTR", "Parry_LTR", DaMove(rules, DaCtx(DefenseAnimKind.Parry, "Melee", "slash_back", DefenseMotionClass.LeftToRight, L)));
        Eq("Duellocu saplamasi -> Parry_Thrust", "Parry_Thrust", DaMove(rules, DaCtx(DefenseAnimKind.Parry, "Duelist", "thrust", DefenseMotionClass.Thrust, L)));
        Eq("Suikastci bicaklamasi -> Parry_Thrust", "Parry_Thrust", DaMove(rules, DaCtx(DefenseAnimKind.Parry, "Assassin", "stab", DefenseMotionClass.Thrust, L)));
        Eq("Yukaridan hafif inis -> Parry_Overhead", "Parry_Overhead", DaMove(rules, DaCtx(DefenseAnimKind.Parry, "Melee", "vertical_slash", DefenseMotionClass.Overhead, L)));
        Eq("Vahsi agir zincir 1 -> Parry_Heavy", "Parry_Heavy", DaMove(rules, DaCtx(DefenseAnimKind.Parry, "Berserker", "chain1", DefenseMotionClass.RightToLeft, H)));
        Eq("Vahsi agir zincir 2 -> Parry_Heavy", "Parry_Heavy", DaMove(rules, DaCtx(DefenseAnimKind.Parry, "Berserker", "chain2", DefenseMotionClass.LeftToRight, H)));
        Eq("Muhafiz yere vurusu Kanli Kabul -> BloodAccept_Slam", "BloodAccept_Slam", DaMove(rules, DaCtx(DefenseAnimKind.BloodAccept, "Warden", "punish", DefenseMotionClass.Slam, H)));
        Eq("Duellocu agir yukaridan Kanli Kabul -> BloodAccept_Slam", "BloodAccept_Slam", DaMove(rules, DaCtx(DefenseAnimKind.BloodAccept, "Duelist", "overhead", DefenseMotionClass.Overhead, H)));

        // Kusursuz Parry kendi kurali yoksa ayni yonun Parry hareketi.
        Eq("Kusursuz Parry Parry kuralina duser", "Parry_RTL", DaMove(rules, DaCtx(DefenseAnimKind.PerfectParry, "Melee", "slash", DefenseMotionClass.RightToLeft, L)));
        var withPerfect = new List<DefenseAnimationRule>(rules)
        {
            new DefenseAnimationRule("ozel", DefenseAnimKind.PerfectParry, DefenseMotionClass.RightToLeft, DefenseWeightClass.Any, "Perfect_RTL")
        };
        Eq("Kusursuz Parry kendi kurali varsa onu secer", "Perfect_RTL", DaMove(withPerfect, DaCtx(DefenseAnimKind.PerfectParry, "Melee", "slash", DefenseMotionClass.RightToLeft, L)));
        Eq("Siradan Parry Kusursuz kuralini almaz", "Parry_RTL", DaMove(withPerfect, DaCtx(DefenseAnimKind.Parry, "Melee", "slash", DefenseMotionClass.RightToLeft, L)));

        // Eslesme yok -> null (genel Parry klibi).
        Check("Mermi saptirma eslesmez (genel klip)", DaMove(rules, DaCtx(DefenseAnimKind.Deflect, "Caster", "bolt", DefenseMotionClass.Other, L)) == null);
        Check("Kalkan darbesi eslesmez (genel klip)", DaMove(rules, DaCtx(DefenseAnimKind.Parry, "Warden", "shove", DefenseMotionClass.Other, L)) == null);
        Check("Yatay Kanli Kabul eslesmez (genel klip)", DaMove(rules, DaCtx(DefenseAnimKind.BloodAccept, "Melee", "rend_heavy", DefenseMotionClass.RightToLeft, H)) == null);
        Check("Bos kural listesi null", DefenseAnimationMatch.Resolve(new List<DefenseAnimationRule>(), DaCtx(DefenseAnimKind.Parry, "Melee", "slash", DefenseMotionClass.RightToLeft, L)) == null);
        Check("Kural listesi yok null", DefenseAnimationMatch.Resolve(null, DaCtx(DefenseAnimKind.Parry, "Melee", "slash", DefenseMotionClass.RightToLeft, L)) == null);

        // Ozgulluk: dusmana ve kimlige ozel kural genelden once gelir; uymayan dusmanda genel kural kalir.
        var special = new List<DefenseAnimationRule>(rules)
        {
            new DefenseAnimationRule("Duellocu thrust ozel", DefenseAnimKind.Parry, DefenseMotionClass.Thrust, DefenseWeightClass.Any, "Parry_Thrust_Duel", "Duelist", "thrust")
        };
        Eq("Dusman+kimlik kurali kazanir", "Parry_Thrust_Duel", DaMove(special, DaCtx(DefenseAnimKind.Parry, "Duelist", "thrust", DefenseMotionClass.Thrust, L)));
        Eq("Baska dusman genel kurali alir", "Parry_Thrust", DaMove(special, DaCtx(DefenseAnimKind.Parry, "Assassin", "stab", DefenseMotionClass.Thrust, L)));
        Eq("Dusman adinin basi eslesir (Duelist_Elite)", "Parry_Thrust_Duel", DaMove(special, DaCtx(DefenseAnimKind.Parry, "Duelist_Elite", "thrust", DefenseMotionClass.Thrust, L)));
        Check("Hareket adi bos kural secilmez", DefenseAnimationMatch.Resolve(new List<DefenseAnimationRule> { new DefenseAnimationRule() },
            DaCtx(DefenseAnimKind.Parry, "Melee", "slash", DefenseMotionClass.RightToLeft, L)) == null);
        Check("Butun varsayilan hareketler adli listede", rules.TrueForAll(r => Array.IndexOf(DefenseAnimationMatch.Moves, r.move) >= 0));
    }

    private static Dictionary<string, string> DaSnapshot(object o)
    {
        var d = new Dictionary<string, string>();
        foreach (FieldInfo f in o.GetType().GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
            d[f.Name] = Convert.ToString(f.GetValue(o), System.Globalization.CultureInfo.InvariantCulture);
        return d;
    }

    private static void DaTiming()
    {
        var r = new ActionRules();
        var before = DaSnapshot(r);
        var rules = DefenseAnimationMatch.DefaultRules();
        foreach (DefenseAnimKind k in new[] { DefenseAnimKind.Parry, DefenseAnimKind.PerfectParry, DefenseAnimKind.BloodAccept, DefenseAnimKind.Deflect })
        {
            DefenseAnimationMatch.Resolve(rules, DaCtx(k, "Melee", "slash", DefenseMotionClass.RightToLeft, DefenseWeightClass.Light));
            DefenseAnimationMatch.LimitSeconds(r, k);
        }
        var after = DaSnapshot(r);
        bool same = before.Count == after.Count;
        foreach (var kv in before) same &= after.TryGetValue(kv.Key, out string v) && v == kv.Value;
        Check("Secim ve sure hesabi ActionRules'ta hicbir alani degistirmez", same);
        // Kural sayilari bu hattin varsaydigi degerlerde (degisirse sinir da kendiliginden degisir; burada yalniz tanik).
        NearEq("Parry penceresi 0,18 sn", 0.18f, r.parryWindowSecondsV3);
        NearEq("Kusursuz pencere 0,08 sn", 0.08f, r.parryPerfectWindowSecondsV3);
        NearEq("Odaklanmis baslangic carpani 0,75", 0.75f, r.focusedStartMultiplier);
        NearEq("Odaklanmis bekleme carpani 0,8", 0.8f, r.focusedCooldownMultiplier);

        float lp = DefenseAnimationMatch.LimitSeconds(r, DefenseAnimKind.Parry);
        float lpp = DefenseAnimationMatch.LimitSeconds(r, DefenseAnimKind.PerfectParry);
        float lb = DefenseAnimationMatch.LimitSeconds(r, DefenseAnimKind.BloodAccept);
        NearEq("Parry siniri = toparlanma + normal bekleme x odak", r.parryRecovery + r.parryCooldownNormal * r.focusedCooldownMultiplier, lp);
        NearEq("Kusursuz siniri = toparlanma + Perfect bekleme x odak", r.parryRecovery + r.parryCooldownPerfect * r.focusedCooldownMultiplier, lpp);
        NearEq("Kanli Kabul siniri = toparlanma + normal bekleme x odak", r.bloodAcceptRecovery + r.BloodAcceptOutcomeCooldown(DefenseOutcomeClass.Normal) * r.focusedCooldownMultiplier, lb);
        Check("Kusursuz siniri siradan Parry'den uzun degil", lpp <= lp);
        Check("Odaksiz (carpan 1) bekleme siniri asmaz", lp <= r.parryRecovery + r.parryCooldownNormal + 1e-5f);

        // Karsilama bolumu sinira sigar; kisa klip yavaslatilmaz.
        float[] lengths = { 0.2f, 0.36f, 0.55f, 0.9f, 1.4f };
        float[] ends = { 0.3f, 0.6f, 1f };
        bool fits = true, never = true;
        foreach (float len in lengths)
            foreach (float e in ends)
                foreach (float lim in new[] { lp, lpp, lb })
                {
                    float s = DefenseAnimationMatch.PlaybackSpeed(len, e, 1f, lim);
                    fits &= len * e / s <= lim + 1e-4f;
                    never &= s >= 1f - 1e-6f;
                }
        Check("Her uzunlukta karsilama bolumu kural suresine sigar", fits);
        Check("Klip hicbir zaman yavaslatilmaz", never);
        NearEq("Zaten sigan klip set hizinda kalir", 1.2f, DefenseAnimationMatch.PlaybackSpeed(0.3f, 0.5f, 1.2f, 0.26f));
        NearEq("Uzun karsilama tam sinira hizlanir", 0.36f * 0.6f / lpp, DefenseAnimationMatch.PlaybackSpeed(0.36f, 0.6f, 1f, lpp));
    }
}
