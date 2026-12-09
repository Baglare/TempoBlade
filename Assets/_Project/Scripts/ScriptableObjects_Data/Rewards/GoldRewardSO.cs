using UnityEngine;

[CreateAssetMenu(fileName = "GoldReward", menuName = "Rewards/Gold")]
public class GoldRewardSO : RewardDefinitionSO
{
    [Header("Gold Ayarları")]
    [Tooltip("Varsayılan altın miktarı (RoomSO'da goldReward > 0 ise o kullanılır)")]
    public int defaultGoldAmount = 10;

    public override void GrantReward(PlayerCombat player)
    {
        if (EconomyManager.Instance == null) return;

        int goldAmount = defaultGoldAmount;

        // RoomSO'daki goldReward değerini kullan (varsa)
        if (RunManager.Instance != null)
        {
            RoomSO currentRoom = RunManager.Instance.GetCurrentRoomData();
            if (currentRoom != null && currentRoom.goldReward > 0)
                goldAmount = currentRoom.goldReward;
        }

        EconomyManager.Instance.AddRunGold(goldAmount);
    }

    /// <summary>Bir odanin temizliginde odenecek miktar: odanin goldReward degeri, yoksa varsayilan.</summary>
    public int AmountFor(RoomSO room) => room != null && room.goldReward > 0 ? room.goldReward : defaultGoldAmount;

    /// <summary>
    /// Kapi aciklamasi odenecek gercek miktari yazar. Odul, kapidan girilen odanin temizliginde o odanin goldReward
    /// degeriyle odenir (GrantReward); kapilar gorunurken o oda kosunun siradaki odasidir.
    /// </summary>
    public override string GetDescription()
    {
        RoomSO room = null;
        if (RunManager.Instance != null)
        {
            bool doorsOpen = RoomManager.Instance == null || !RoomManager.Instance.isRoomActive;
            room = doorsOpen ? RunManager.Instance.GetNextRoom() : RunManager.Instance.GetCurrentRoomData();
        }
        return $"+{AmountFor(room)} Altın";
    }
}
