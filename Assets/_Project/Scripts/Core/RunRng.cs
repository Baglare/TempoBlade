using System;

/// <summary>
/// K23: kosu ici rastgelelik akislarinin yeniden oynatma tohumu (saf C#). Developer Mode test altyapisinin parcasidir.
///
/// ReplaySeed BOSKEN (normal oyun) hicbir sey degismez: her akis eskisi gibi kendi tohumsuz kaynagindan cekilir.
/// DOLUYKEN kosunun oynanisi etkileyen akislari bu tohumdan turetilir: Muhurdar kapi teklifleri (SealBoonRun), ganimet
/// (LootBehaviourTracker) ve oda kurulumundaki UnityEngine.Random cagrilari (dogus noktasi, elit donusumu, rota dusmani
/// degisimi; RoomManager oda basinda InitState verir). Karsilasma plani icin RunManager.EncounterSeedPin (K25) ayrica verilir.
/// Garanti edilmeyenler: fizik, kare suresine bagli AI kararlari, oyuncu girdisi; gorsel / ses rastgeleligi kapsam disidir.
/// </summary>
public static class RunRng
{
    /// <summary>Yeniden oynatma tohumu; null = normal oyun (akislar tohumsuz).</summary>
    public static int? ReplaySeed;

    /// <summary>Adli akis icin kaynak: tohum varsa ondan turetilir (ayni tohum + ayni ad = ayni dizi), yoksa tohumsuz.</summary>
    public static Random Stream(string name, int index = 0)
    {
        return ReplaySeed.HasValue ? new Random(Mix(ReplaySeed.Value, name, index)) : new Random();
    }

    /// <summary>Tohum, akis adi ve siradan kararli (surecten bagimsiz) 32 bit karisim.</summary>
    public static int Mix(int seed, string name, int index)
    {
        unchecked
        {
            uint h = 2166136261u;
            if (name != null)
                for (int i = 0; i < name.Length; i++) { h ^= name[i]; h *= 16777619u; }
            h ^= (uint)seed; h *= 16777619u;
            h ^= (uint)index; h *= 16777619u;
            h ^= h >> 15; h *= 2246822519u; h ^= h >> 13;
            return (int)h;
        }
    }
}
