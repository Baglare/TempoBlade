using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Hat 3F: Heroine'in Dokuz Ay form zinciri (yazi-masasi-2.md 4.4) veri olarak. Kilic Ustasi Ayaz (3C, 1.7) ayni tabloyu okur:
/// her ay bir form (hamle, capa, darbe sayisi, yanki, cumle). Resources/Bosses/HeroineFormChain.asset; bozuksa ya da yoksa
/// HeroineFormChain.Default() kullanilir.
/// </summary>
[CreateAssetMenu(fileName = "HeroineFormChain", menuName = "TempoBlade/Heroine Form Chain")]
public class HeroineFormChainSO : ScriptableObject
{
    public const string ResourcePath = "Bosses/HeroineFormChain";

    public List<HeroineForm> forms = HeroineFormChain.Default();
}
