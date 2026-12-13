using System.Collections;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Developer Mode Play denemesi: Telemetri (sayaclar, kosu saati, girdi kaydi + tekrar + sapma raporu) ve Asset Lab
/// (calisma aninda kurulan ayri sahne, katalog, model, klip kare adimi, VFX tetigi, oyuna donus).
/// </summary>
public static partial class AstralGameplayPlaytest
{
    private static IEnumerator DevModeTelemetryArea()
    {
        yield return DevModeEnterGameplay();
        DevPerfCounters.EnsureStarted();
        yield return Seconds(1.0);
        string snap = DevPerfCounters.SnapshotText();
        Check("dev:telemetriSayaclar", !string.IsNullOrEmpty(snap) && DevPerfCounters.Read().Count > 0, snap.Length > 400 ? snap.Substring(0, 400) : snap);
        report["devSayaclar"] = snap;
        Check("dev:telemetriKosuSaati", DevRunClockDriver.Clock.Total > 0 && DevRunClockDriver.Clock.Active <= DevRunClockDriver.Clock.Total,
            DevRunClockDriver.Clock.Total.ToString("F1") + " / " + DevRunClockDriver.Clock.Active.ToString("F1"));
        Check("dev:telemetriKareler", DevModeRoot.Instance != null && DevModeRoot.Instance.Frames.Window().Length > 10);

        // Girdi kaydi -> ayni karsilasma baslangicindan tekrar -> olgu dizisi sapma raporu.
        // Batchmode da gercek girdi yok: kayit boyunca deneme klavye/faresi (AstralSliceInputRig) oyuncuyla eslenir,
        // en yakin dusmana dogru yurur ve aralikla saldirir; kayit hem girdi hem savas olgusu icersin.
        bool started = DevInputReplay.StartRecordThenReplay(4f, true, out string why);
        Check("dev:tekrarBasladi", started, why);
        if (started)
        {
            double until = EditorApplication.timeSinceStartup + 60;
            int n = 0;
            while ((DevInputReplay.State == DevInputReplay.Phase.KayitHazirlik || DevInputReplay.State == DevInputReplay.Phase.Kayit)
                   && EditorApplication.timeSinceStartup < until)
            {
                PlayerCombat p = Player();
                if (p != null && DevInputReplay.State == DevInputReplay.Phase.Kayit)
                {
                    AstralSliceInputRig.Pair(p.gameObject);
                    EnemyBase near = Living().OrderBy(e => ((Vector2)(e.transform.position - p.transform.position)).sqrMagnitude).FirstOrDefault();
                    if (near != null)
                    {
                        AstralSliceInputRig.PointAtGameplay(near.transform.position);
                        Vector2 d = near.transform.position - p.transform.position;
                        AstralSliceInputRig.Hold(UnityEngine.InputSystem.Key.D, d.x > 1f); AstralSliceInputRig.Hold(UnityEngine.InputSystem.Key.A, d.x < -1f);
                        AstralSliceInputRig.Hold(UnityEngine.InputSystem.Key.W, d.y > 1f); AstralSliceInputRig.Hold(UnityEngine.InputSystem.Key.S, d.y < -1f);
                    }
                    if (++n % 15 == 0) AstralSliceInputRig.ClickLeft();
                }
                yield return null;
            }
            AstralSliceInputRig.ReleaseAll();
            yield return Until(() => !DevInputReplay.IsBusy, 90);
            Check("dev:tekrarSapmaRaporu", !DevInputReplay.IsBusy && DevInputReplay.LastReport.HasValue, DevInputReplay.LastReportText + " | " + DevInputReplay.Status);
            report["devTekrar"] = DevInputReplay.LastReportText;
        }
        Check("dev:tekrarSonrasiGirdiAcik", UnityEngine.InputSystem.Keyboard.current == null || UnityEngine.InputSystem.Keyboard.current.enabled);
    }

    private static IEnumerator DevModeAssetLabArea()
    {
        Check("dev:labGir", DevAssetLab.Enter(out string why), why);
        yield return Until(() => DevAssetLab.InLab && SceneManager.GetActiveScene().name == "DevAssetLab", 20);
        yield return Seconds(0.5);
        Check("dev:labSahnesi", DevAssetLab.InLab && SceneManager.GetActiveScene().name == "DevAssetLab", SceneManager.GetActiveScene().name);
        DevAssetCatalog.EnsureBuilt();
        Check("dev:labKatalog", DevAssetCatalog.Models.Count > 0 && DevAssetCatalog.Clips.Count > 0, DevAssetCatalog.Summary());
        DevAssetCatalog.ModelItem hero = DevAssetCatalog.Models.FirstOrDefault(m => m.kind == DevAssetCatalog.ModelKind.Kahraman) ?? DevAssetCatalog.Models.FirstOrDefault();
        DevAssetLabStage st = DevAssetLab.Stage;
        bool shown = st != null && hero != null && st.ShowModel(hero, out why);
        Check("dev:labModel", shown && st.Model != null, why + " " + (hero != null ? hero.name : "-"));
        if (shown && st.ModelAnimator != null)
        {
            DevAssetCatalog.ClipItem clip = DevAssetCatalog.Clips.FirstOrDefault(c => c.clip != null && c.heroSet && c.attack != null)
                                         ?? DevAssetCatalog.Clips.FirstOrDefault(c => c.clip != null);
            bool played = clip != null && st.Clip.Play(st.ModelAnimator, clip.clip, out why);
            st.Clip.Paused = true;
            st.Clip.SetFrame(0);
            st.Clip.Step(5);
            Check("dev:labKlipKareAdimi", played && st.Clip.Frame == 5 && st.Clip.FrameCount > 5, why + " " + (clip != null ? clip.Label : "-") + " kare " + st.Clip.Frame + "/" + st.Clip.FrameCount);
        }
        string fired = DevLabEffects.All.Count > 0 ? DevLabEffects.All[0].fire(Vector2.zero, st != null ? st.Follow : null, 0.6f) : "";
        Check("dev:labVfx", fired.Length > 0, fired);
        yield return Seconds(0.5);
        DevAssetLab.ReturnToGame();
        yield return Until(() => !DevAssetLab.InLab && HubManager.Instance != null && SceneManager.GetActiveScene().name == "Hub", 30);
        Check("dev:labdanDonus", !DevAssetLab.InLab && SceneManager.GetActiveScene().name == "Hub", SceneManager.GetActiveScene().name);
    }
}
