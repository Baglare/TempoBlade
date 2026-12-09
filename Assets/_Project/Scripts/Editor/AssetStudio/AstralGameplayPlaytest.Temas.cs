using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// K49 (-tbTemas): mekanik - gorsel temas sapmasi. Her silahla gercek girdiyle (sol fare) art arda saldirilir; her
/// saldiri icin oynanisin bildirdigi darbe ani (impactTime), GERCEK ilk isabet gecikmesi (OnAttackStarted -> OnAttackHit),
/// oynayan klip, klibin oynatma hizi ve klipteki darbe noktasindan hesaplanan GORSEL darbe ani kaydedilir.
/// Sapma = gorsel darbe - gercek isabet. Hiz siniri (0,75 / 8) ve klipsiz yedek yol (Controller) ayrica sayilir.
/// Mekanik saat degistirilmez; bu yalniz olcumdur.
/// </summary>
public static partial class AstralGameplayPlaytest
{
    private static IEnumerator TemasScenario()
    {
        report["schema"] = "tb.temas/1";
        yield return Until(() => Player() != null && SaveManager.Instance != null && RoomManager.Instance != null, 60);
        PlayerCombat pc = Player();
        if (pc == null) { Check("oyunAcildi", false); yield break; }
        keepAlive = true;
        AttackRangeDisplay.Override = false;
        yield return F8();
        yield return Seconds(0.5);
        AstralSliceInputRig.Pair(pc.gameObject);
        yield return KitClear();

        var entryOf = new Dictionary<AnimationClip, AttackAnimationEntry>();
        foreach (string guid in AssetDatabase.FindAssets("t:CombatAnimationSetSO"))
        {
            var set = AssetDatabase.LoadAssetAtPath<CombatAnimationSetSO>(AssetDatabase.GUIDToAssetPath(guid));
            if (set == null || set.attacks == null) continue;
            foreach (AttackAnimationEntry e in set.attacks)
                if (e != null && e.clip != null && !entryOf.ContainsKey(e.clip)) entryOf[e.clip] = e;
        }
        HeroAnimatorDriver driver = Object.FindAnyObjectByType<HeroAnimatorDriver>();
        Check("temas:surucuVar", driver != null && driver.clipPlayer != null, entryOf.Count + " klip girdisi");
        if (driver == null || driver.clipPlayer == null) yield break;

        var rows = new List<object>();
        report["olcumler"] = rows;
        var dev = new List<float>();
        var devVsDeclared = new List<float>();
        int attacks = 0, fallback = 0, clampLow = 0, clampHigh = 0, noHit = 0;
        TempoManager tm = TempoManager.Instance;

        foreach (string weaponId in WeaponIds.All)
        {
            yield return KitClear();
            KitEquip(pc, weaponId, WeaponRarity.Normal, "");
            tm.SetTempoImmediate(0f, true);
            yield return null;
            Vector2 aim = pc.CurrentAimDirection.sqrMagnitude < 0.01f ? Vector2.right : pc.CurrentAimDirection.normalized;
            Vector2 p = pc.transform.position;
            KitTarget(p + aim * 1.3f, "Enemy_Dummy");
            yield return Seconds(0.3);

            PlayerAttackFeedbackData started = default;
            float startedAt = -1f, hitAt = -1f;
            int startedId = -1;
            Action<PlayerAttackFeedbackData> onStart = d => { started = d; startedAt = Time.time; startedId = d.attackId; hitAt = -1f; };
            Action<PlayerAttackHitFeedbackData> onHit = d => { if (hitAt < 0f && startedAt >= 0f) hitAt = Time.time; };
            pc.OnAttackStarted += onStart;
            pc.OnAttackHit += onHit;
            try
            {
                for (int a = 0; a < 6; a++)
                {
                    tm.SetTempoImmediate(0f, true);
                    int before = startedId;
                    startedAt = -1f;
                    AstralSliceInputRig.PointAtGameplay((Vector2)pc.transform.position + aim * 3f);
                    AstralSliceInputRig.ClickLeft(3);
                    float guard = Time.time + 1.5f;
                    while (startedAt < 0f && Time.time < guard) yield return null;
                    if (startedAt < 0f) continue;
                    yield return null;
                    yield return null;
                    AnimationClip clip = driver.clipPlayer.CurrentClip;
                    float speed = driver.clipPlayer.CurrentClipSpeed;
                    float t0 = startedAt;
                    PlayerAttackFeedbackData d = started;
                    float end = Time.time + Mathf.Max(0.2f, d.duration) + 0.25f;
                    while (Time.time < end) yield return null;
                    attacks++;
                    float real = hitAt >= 0f ? hitAt - t0 : -1f;
                    float visual = -1f;
                    string state;
                    if (clip != null && entryOf.TryGetValue(clip, out AttackAnimationEntry e) && speed > 0.01f)
                    {
                        visual = clip.length * e.impactNormalized / speed;
                        state = "klip";
                        if (speed <= 0.751f) { clampLow++; state = "klip (alt hiz siniri)"; }
                        else if (speed >= 7.99f) { clampHigh++; state = "klip (ust hiz siniri)"; }
                    }
                    else { fallback++; state = clip != null ? "klip girdisi bulunamadi" : "yedek (Controller)"; }
                    if (real < 0f) noHit++;
                    if (visual >= 0f && real >= 0f) dev.Add(visual - real);
                    if (visual >= 0f && d.impactTime > 0.01f) devVsDeclared.Add(visual - d.impactTime);
                    rows.Add(new Dictionary<string, object>
                    {
                        ["silah"] = weaponId, ["tur"] = d.weaponType.ToString(), ["adim"] = d.comboStep, ["hareket"] = d.motion.ToString(),
                        ["sure"] = d.duration.ToString("F3"), ["bildirilenDarbe"] = d.impactTime.ToString("F3"), ["gercekIsabet"] = real.ToString("F3"),
                        ["klip"] = clip != null ? clip.name : "-", ["hiz"] = speed.ToString("F2"), ["gorselDarbe"] = visual.ToString("F3"),
                        ["sapma"] = visual >= 0f && real >= 0f ? (visual - real).ToString("F3") : "-", ["durum"] = state
                    });
                    yield return GameSeconds(0.15f);
                }
            }
            finally
            {
                pc.OnAttackStarted -= onStart;
                pc.OnAttackHit -= onHit;
                AstralSliceInputRig.ReleaseAll();
            }
            yield return GameSeconds(0.8f);
            pc.transform.position = new Vector3(p.x, p.y, pc.transform.position.z);
        }
        yield return KitClear();
        string Stat(List<float> l)
        {
            if (l.Count == 0) return "ornek yok";
            var abs = l.Select(Mathf.Abs).OrderBy(x => x).ToList();
            float P(float q) => abs[Mathf.Clamp(Mathf.RoundToInt((abs.Count - 1) * q), 0, abs.Count - 1)];
            return "n=" + l.Count + ", ortalama " + l.Average().ToString("F3") + " sn, |sapma| p50 " + P(0.5f).ToString("F3") + " / p95 " + P(0.95f).ToString("F3")
                + " / en buyuk " + abs[abs.Count - 1].ToString("F3") + " sn";
        }
        Check("temas:olculdu", attacks >= WeaponIds.All.Length * 3, attacks + " saldiri");
        Check("temas:olcum:gorselEksiGercekIsabet", true, Stat(dev));
        Check("temas:olcum:gorselEksiBildirilenDarbe", true, Stat(devVsDeclared));
        Check("temas:olcum:hizSiniriVeYedek", true, "alt sinir " + clampLow + ", ust sinir " + clampHigh + ", yedek/klipsiz " + fallback + ", isabetsiz " + noHit + " / " + attacks);
        Check("senaryoBitti", true);
    }
}
