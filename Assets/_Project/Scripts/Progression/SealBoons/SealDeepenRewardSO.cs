using UnityEngine;

/// <summary>Derinlestirme kapisi: sahip olunan bir armaganin nadirligi bir kademe artar (yeni damar).</summary>
public class SealDeepenRewardSO : RewardDefinitionSO
{
    public BoonId boon;

    public void Setup(BoonId id)
    {
        boon = id;
        BoonDef d = SealBoonCatalog.Get(id);
        rewardName = "Derinleştirme: " + (d != null ? d.name : id.ToString());
        category = RewardCategory.Utility;
        runRewardType = RunRewardType.Build;
        icon = SealSigils.Deepen();
        tintColor = new Color(0.8f, 0.55f, 1f);
        name = "Derinlestirme_" + id;
    }

    public override void GrantReward(PlayerCombat player) => SealBoonRun.Deepen(boon);

    public override string GetDescription() => "Bir armağanına yeni bir damar ekler.";
}
