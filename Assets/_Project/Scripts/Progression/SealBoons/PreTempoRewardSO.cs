using UnityEngine;

/// <summary>On-Tempo kapisi: sonraki odaya T2'de girersin, ilk saniyelerde Onsezi penceresi genisler. Etkisi oda
/// baslarken uygulanir (SealBoonRun.OnRoomStarting); oda bitince verilen odul bir sey yapmaz.</summary>
public class PreTempoRewardSO : RewardDefinitionSO
{
    public void Setup()
    {
        rewardName = "Ön-Tempo";
        category = RewardCategory.Tempo;
        runRewardType = RunRewardType.Resource;
        icon = SealSigils.PreTempo();
        tintColor = new Color(0.5f, 0.95f, 1f);
        name = "OnTempo";
    }

    public override void GrantReward(PlayerCombat player) { }

    public override string GetDescription() => "Sonraki odaya T2'de girersin; ilk 15 sn Önsezi hayaletleri daha erken belirir.";
}
