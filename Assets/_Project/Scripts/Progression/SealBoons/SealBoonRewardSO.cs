using UnityEngine;

/// <summary>Muhur kapisi: bir Muhurdar armagani (calisma aninda kurulur, varlik degildir). Kapinin uzaktan gorunusu
/// odanin bittigi Tempo kademesine baglidir: T0 genel muhur, T1+ Muhurdar isareti ve rengi.</summary>
public class SealBoonRewardSO : RewardDefinitionSO
{
    public BoonId boon;
    public BoonRarity boonRarity;

    public void Setup(BoonId id, BoonRarity r, int vision)
    {
        boon = id;
        boonRarity = r;
        BoonDef d = SealBoonCatalog.Get(id);
        rewardName = d != null ? d.name : id.ToString();
        category = RewardCategory.Utility;
        runRewardType = RunRewardType.Build;
        icon = vision >= 1 && d != null ? SealSigils.Keeper(d.keeper) : SealSigils.Seal();
        tintColor = vision >= 1 && d != null ? SealBoonCatalog.KeeperColors[(int)d.keeper] : new Color(0.75f, 0.7f, 0.9f);
        name = "Muhur_" + rewardName;
    }

    public override void GrantReward(PlayerCombat player) => SealBoonRun.Grant(boon, boonRarity);

    public override string GetDescription()
    {
        BoonDef d = SealBoonCatalog.Get(boon);
        return d != null ? SealBoonCatalog.Describe(d, boonRarity) : rewardName;
    }
}
