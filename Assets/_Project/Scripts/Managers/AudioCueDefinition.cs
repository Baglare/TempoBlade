using System;
using UnityEngine;

/// <summary>
/// Katalogdaki bir olayin sesi: klipler ve calma degerleri. Klip yoksa AudioManager ProceduralSfx yedegini kullanir ama
/// uzamsallik, bekleme ve ses duzeyi carpani yine buradan gelir. Grup, oncelik, ses siniri, bastirma ve katmanlar
/// AudioRouting'dedir. Birden cok klip varsa ayni klip arka arkaya calmaz.
/// </summary>
[Serializable]
public class AudioCueDefinition
{
    public AudioEventId eventId = AudioEventId.None;
    public AudioClip[] clips;
    [Range(0f, 1f)] public float volume = 1f;
    [Range(-3f, 3f)] public float pitch = 1f;
    [Range(0f, 0.5f)] public float pitchRandomRange = 0.05f;
    [Range(0f, 0.5f)] public float volumeRandomRange = 0f;
    [Range(0f, 1f)] public float spatialBlend = 0f;
    public float minDistance = 1f;
    public float maxDistance = 14f;
    public float cooldown = 0f;

    [NonSerialized] private int lastClip = -1;

    public bool HasClip => clips != null && clips.Length > 0;

    public AudioClip GetRandomClip()
    {
        if (!HasClip)
            return null;

        lastClip = AudioVariation.PickIndex(clips.Length, lastClip, UnityEngine.Random.value);
        return clips[lastClip];
    }
}
