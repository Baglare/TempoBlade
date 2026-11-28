using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Bir dusman turunun hamle listesi (F3 karar motoru). EnemySO.moveSet atanirsa kod varsayilaninin (EnemyMoveLibrary)
/// yerine gecer. Bos liste = kod varsayilani. Zeka seviyesi istege bagli ezilebilir.
/// Calisma aninda her dusman kendi kopyasini kullanir (asset degismez).
/// </summary>
[CreateAssetMenu(fileName = "MoveSet_", menuName = "TempoBlade/Enemy Move Set", order = 113)]
public class EnemyMoveSetSO : ScriptableObject
{
    [Tooltip("Hamleler. Bos ise dusman turunun kod varsayilani kullanilir.")]
    public List<AttackDefinition> moves = new List<AttackDefinition>();

    [Tooltip("Isaretliyse zeka seviyesi bu degerle ezilir (elit yukseltmesi yine uygulanir).")]
    public bool overrideIntelligence;
    public EnemyIntelligence intelligence = EnemyIntelligence.Trained;
    public EnemyIntelligence eliteIntelligence = EnemyIntelligence.Veteran;

    public List<AttackDefinition> CloneMoves()
    {
        List<AttackDefinition> list = new List<AttackDefinition>();
        if (moves == null) return list;
        for (int i = 0; i < moves.Count; i++)
            if (moves[i] != null) list.Add(moves[i].Clone());
        return list;
    }
}
