using UnityEngine;

/// <summary>
/// LootBehaviourTracker'in gorunmez yardimcisi (LootBehaviourTracker kendisi kurar): ParrySystem'i (oyuncu prefab'dan dogar, olaylari
/// ornek uzerindedir) bulup abone eder, oldurme karesinin sonunda bekleyen ganimeti cozer, olu dusman kayitlarini temizler.
/// </summary>
public class LootTrackerRunner : MonoBehaviour
{
    private const float PollInterval = 0.25f;
    private float nextPoll;

    private void Update()
    {
        if (Time.unscaledTime < nextPoll) return;
        nextPoll = Time.unscaledTime + PollInterval;
        LootBehaviourTracker.Poll();
    }

    private void LateUpdate()
    {
        LootBehaviourTracker.FlushPending();
    }
}
