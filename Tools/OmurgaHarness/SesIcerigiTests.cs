using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

// 2C Ses icerigi: yeni olay kimlikleri, vurus katmanlari, Tempo kademe sesi, muzik katmani kurallari ve katalog butunlugu.
public static partial class Program
{
    // ───────────────────────── 27 ─────────────────────────
    private static void SesIcerigiRules()
    {
        // Kayitli tamsayilar degismez (katalog varligi tamsayi saklar).
        Eq("TempoTierUp1 = 44", 44, (int)AudioEventId.TempoTierUp1);
        Eq("TempoTierDown = 47", 47, (int)AudioEventId.TempoTierDown);
        Eq("ArenaSlabCrack = 50", 50, (int)AudioEventId.ArenaSlabCrack);
        Eq("ArenaRiftFall = 54", 54, (int)AudioEventId.ArenaRiftFall);
        Eq("LayerHitCut = 105", 105, (int)AudioEventId.LayerHitCut);
        Eq("LayerHitMetal = 106", 106, (int)AudioEventId.LayerHitMetal);
        Check("vurus katmanlari katman olayi", AudioRouting.IsLayer(AudioEventId.LayerHitCut) && AudioRouting.IsLayer(AudioEventId.LayerHitMetal));
        Check("Tempo ve arena olaylari katman degil", !AudioRouting.IsLayer(AudioEventId.TempoTierUp3) && !AudioRouting.IsLayer(AudioEventId.ArenaRiftFall));

        AudioRoute hurt = AudioRouting.For(AudioEventId.EnemyHurt);
        Check("Vurus = et + kesik + metal", HasLayer(hurt, AudioEventId.LayerHitCut) && HasLayer(hurt, AudioEventId.LayerHitMetal));
        Eq("Vurus dusman grubunda", AudioGroup.Enemy, hurt.group);
        Check("Parry katmanlari korunur", HasLayer(AudioRouting.For(AudioEventId.PlayerPerfectParry), AudioEventId.LayerParryCrack)
            && HasLayer(AudioRouting.For(AudioEventId.PlayerParry), AudioEventId.LayerParryThud));

        Eq("Tempo sesi oyuncu grubunda", AudioGroup.Player, AudioRouting.For(AudioEventId.TempoTierUp2).group);
        Check("T3 girisi muzigi acar", AudioRouting.For(AudioEventId.TempoTierUp3).Ducks);
        Check("T1 muzigi kismaz", !AudioRouting.For(AudioEventId.TempoTierUp1).Ducks);
        Eq("Arena sesi dunya grubunda", AudioGroup.World, AudioRouting.For(AudioEventId.ArenaSlabImpact).group);
        Check("Levha carpmasi muzigi kisar", AudioRouting.For(AudioEventId.ArenaSlabImpact).Ducks);
        Check("Kristal vurusu kismaz", !AudioRouting.For(AudioEventId.ArenaCrystalHit).Ducks);
        Check("Kusursuz Parry Tempo sesinden onemli",
            AudioRouting.For(AudioEventId.PlayerPerfectParry).priority > AudioRouting.For(AudioEventId.TempoTierUp3).priority);

        // Tempo kademe sesi: yukselis kademeye gore, dusus tek ses; T0'a yukselis ya da T3'e dusus olmaz.
        Eq("TierUp 1", AudioEventId.TempoTierUp1, AudioTempoCue.For(true, 1));
        Eq("TierUp 2", AudioEventId.TempoTierUp2, AudioTempoCue.For(true, 2));
        Eq("TierUp 3", AudioEventId.TempoTierUp3, AudioTempoCue.For(true, 3));
        Eq("TierUp 0 yok", AudioEventId.None, AudioTempoCue.For(true, 0));
        Eq("TierDown 2", AudioEventId.TempoTierDown, AudioTempoCue.For(false, 2));
        Eq("TierCrash 0", AudioEventId.TempoTierDown, AudioTempoCue.For(false, 0));
        Eq("dusus T3 yok", AudioEventId.None, AudioTempoCue.For(false, 3));
    }

    // ───────────────────────── 28 ─────────────────────────
    private static void MusicLayerRulesTests()
    {
        var buf = new MusicLayerHit[MusicLayerRules.MaxHitsPerBeat];
        Eq("T0 katmansiz", 0, MusicLayerRules.Hits(0, 0, buf));
        Eq("T1 tek tik", 1, MusicLayerRules.Hits(1, 0, buf));
        Check("T1 tik ara vurusta", buf[0].clip == MusicLayerRules.Tick && Math.Abs(buf[0].beatFraction - 0.5f) < 1e-6);
        Eq("T2 uc ses", 3, MusicLayerRules.Hits(2, 0, buf));
        float strong = 0f, weak = 0f;
        for (int i = 0; i < 3; i++) if (buf[i].clip == MusicLayerRules.Pulse) strong = buf[i].gain;
        MusicLayerRules.Hits(2, 1, buf);
        for (int i = 0; i < 3; i++) if (buf[i].clip == MusicLayerRules.Pulse) weak = buf[i].gain;
        Check("T2 nabiz guclu-zayif", strong > weak && weak > 0f);
        Eq("T3 (Savas parcasinda) T2 gibi", 3, MusicLayerRules.Hits(3, 0, buf));
        bool inBeat = true;
        for (int t = 0; t <= 3; t++)
        {
            int n = MusicLayerRules.Hits(t, 0, buf);
            for (int i = 0; i < n; i++) inBeat &= buf[i].beatFraction >= 0f && buf[i].beatFraction < 1f && buf[i].gain > 0f && buf[i].gain <= 1f;
        }
        Check("her ses kendi vurus araliginda", inBeat);

        float[] beats = MusicLayerRules.ParseBeats("# baslik\n0.5\n0.86\r\n\n1.22\n1.20\nbozuk\n1.58\n");
        Eq("harita: yorum, bos, bozuk ve geri giden satir atlanir", 4, beats.Length);
        Eq("ilk vurus", 0.5f, beats[0]);
        Eq("ondan once: 0", 0, MusicLayerRules.FirstBeatAtOrAfter(beats, 0.1f));
        Eq("tam vurusta: o vurus", 1, MusicLayerRules.FirstBeatAtOrAfter(beats, 0.86f));
        Eq("aradaysa sonraki", 2, MusicLayerRules.FirstBeatAtOrAfter(beats, 0.9f));
        Eq("sondan sonra: uzunluk", 4, MusicLayerRules.FirstBeatAtOrAfter(beats, 9f));
        Check("aralik", Math.Abs(MusicLayerRules.Period(beats, 0) - 0.36f) < 1e-4);
        Check("son vurusta onceki aralik", Math.Abs(MusicLayerRules.Period(beats, 3) - 0.36f) < 1e-4);
        Eq("bos metin", 0, MusicLayerRules.ParseBeats("").Length);
    }

    // ───────────────────────── 29 ─────────────────────────
    // Katalogdaki her klip GUID'i depoda bir ses dosyasina karsilik gelir; 2C olaylarinin klibi vardir; muzik katmani dosyalari
    // ve vurus haritasi yerindedir. (Varlik dosyalarini okur; Unity gerekmez.)
    private static void SesKatalogButunlugu()
    {
        string root = RepoRoot();
        string assets = Path.Combine(root, "Assets", "_Project");
        string catalog = Path.Combine(assets, "Resources", "Audio", "DefaultAudioCueCatalog.asset");
        Check("katalog var", File.Exists(catalog));
        if (!File.Exists(catalog)) return;

        var audioGuids = new Dictionary<string, string>();
        foreach (string meta in Directory.GetFiles(assets, "*.meta", SearchOption.AllDirectories))
        {
            string file = meta.Substring(0, meta.Length - 5);
            string ext = Path.GetExtension(file).ToLowerInvariant();
            if (ext != ".ogg" && ext != ".wav") continue;
            Match g = Regex.Match(File.ReadAllText(meta), @"(?m)^guid: ([0-9a-f]{32})");
            if (g.Success) audioGuids[g.Groups[1].Value] = file;
        }

        var clipsOf = new Dictionary<int, List<string>>();
        int current = -1;
        foreach (string line in File.ReadAllLines(catalog))
        {
            Match id = Regex.Match(line, @"^\s*- eventId: (\d+)");
            if (id.Success) { current = int.Parse(id.Groups[1].Value); clipsOf[current] = new List<string>(); continue; }
            Match clip = Regex.Match(line, @"^\s*- \{fileID: 8300000, guid: ([0-9a-f]{32})");
            if (clip.Success && current >= 0) clipsOf[current].Add(clip.Groups[1].Value);
        }

        int missing = 0;
        foreach (var kv in clipsOf)
            foreach (string g in kv.Value)
                if (!audioGuids.ContainsKey(g)) { missing++; Console.WriteLine("  eksik klip: olay " + kv.Key + " guid " + g); }
        Eq("katalogdaki butun klipler depoda", 0, missing);

        AudioEventId[] need =
        {
            AudioEventId.PlayerPerfectParry, AudioEventId.LayerParryCrack, AudioEventId.LayerParryRing, AudioEventId.PlayerParry,
            AudioEventId.LayerParryThud, AudioEventId.PlayerParryFocused, AudioEventId.LayerParryFocusedStart, AudioEventId.PlayerDash,
            AudioEventId.EnemyHurt, AudioEventId.LayerHitCut, AudioEventId.LayerHitMetal, AudioEventId.TempoTierUp1,
            AudioEventId.TempoTierUp2, AudioEventId.TempoTierUp3, AudioEventId.TempoTierDown, AudioEventId.ArenaSlabCrack,
            AudioEventId.ArenaSlabImpact, AudioEventId.ArenaCrystalHit, AudioEventId.ArenaCrystalShatter, AudioEventId.ArenaRiftFall,
        };
        foreach (AudioEventId e in need)
            Check("klibi var: " + e, clipsOf.TryGetValue((int)e, out List<string> c) && c.Count > 0);

        // Klipler Parry/Dash ve Kusursuz/normal karismasin: ayni klip iki olaya atanmaz.
        var owner = new Dictionary<string, int>();
        bool unique = true;
        foreach (var kv in clipsOf)
            foreach (string g in kv.Value)
            {
                if (owner.TryGetValue(g, out int other) && other != kv.Key) unique = false;
                owner[g] = kv.Key;
            }
        Check("her klip tek olayda", unique);

        string layer = Path.Combine(assets, "Resources", "Audio", "Music", "Katman");
        foreach (string f in new[] { "Perc_Tick.ogg", "Perc_Pulse.ogg", "BGM_BladeInMotion_vurus.txt" })
            Check("muzik katmani: " + f, File.Exists(Path.Combine(layer, f)) && File.Exists(Path.Combine(layer, f + ".meta")));
        string mapPath = Path.Combine(layer, "BGM_BladeInMotion_vurus.txt");
        if (File.Exists(mapPath))
        {
            float[] beats = MusicLayerRules.ParseBeats(File.ReadAllText(mapPath));
            Check("vurus haritasi dolu (>400)", beats.Length > 400);
            bool sane = beats.Length > 1;
            for (int i = 1; i < beats.Length; i++)
            {
                float d = beats[i] - beats[i - 1];
                sane &= d > 0.3f && d < 0.42f; // ~143-200 BPM: titreme temizlenmis olmali
            }
            Check("vurus araliklari duzgun (0,30-0,42 sn)", sane);
        }

        // Kucuk ve sikistirilmis: yeni efektlerin her biri 64 KB alti.
        string sfx = Path.Combine(assets, "Audio", "Sfx");
        long biggest = 0;
        if (Directory.Exists(sfx))
            foreach (string f in Directory.GetFiles(sfx, "*.ogg", SearchOption.AllDirectories))
                biggest = Math.Max(biggest, new FileInfo(f).Length);
        Check("Sfx klipleri kucuk (en buyuk " + biggest + " bayt)", biggest > 0 && biggest < 64 * 1024);
    }

    private static string RepoRoot()
    {
        string dir = AppContext.BaseDirectory;
        for (int i = 0; i < 6 && dir != null; i++)
        {
            if (Directory.Exists(Path.Combine(dir, "Assets", "_Project"))) return dir;
            dir = Path.GetDirectoryName(dir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        }
        return Directory.GetCurrentDirectory();
    }
}
