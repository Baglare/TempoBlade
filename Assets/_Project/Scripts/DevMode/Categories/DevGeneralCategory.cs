#if UNITY_EDITOR || DEVELOPMENT_BUILD || TB_SMOKE
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Genel: oturum ve guvenlik (test profiline gecis, sifirlama, normal oyuna donus, gercek kayit parmak izi), build ve
/// tohum kimligi, inceleme senaryolari (DevScenarios).
/// </summary>
public sealed class DevGeneralCategory : DevCategory
{
    public override string Title => "Genel";

    private string verify = "";
    private string transitionError;
    private bool showPaths;

    private DevProfileKind? requested;
#if UNITY_EDITOR
    private bool dryRun;
#endif

    // Sahne degisimini IMGUI ciziminden cikar. EnterTest guvenli noktayi yeniden denetler.
    public override void AlwaysTick()
    {
        if (!requested.HasValue) return;
        if (!DevModeRoot.Open) { requested = null; return; }
        DevProfileKind kind = requested.Value;
        requested = null;
#if UNITY_EDITOR
        if (dryRun || DevPointerTrace.Active)
        {
            if (DevPointerTrace.Active) DevPointerTrace.Callback(kind);
            return;
        }
#endif
        transitionError = null;
        if (DevSession.EnterTest(kind, out string why)) return;
        transitionError = "Test oturumu açılamadı. " + why;
        DevEventLog.Add(DevEventLog.Cat.Sistem, transitionError);
    }

    private void Request(DevProfileKind kind)
    {
#if UNITY_EDITOR
        dryRun = DevPointerTrace.Active;
        if (dryRun) DevPointerTrace.Write($"İstek {kind} · {Event.current.rawType}");
#endif
        requested = kind;
    }

    public override void Draw()
    {
        DevGui.Title("Genel · oturum ve güvenlik");

        DevGui.BeginBox();
        DevGui.Row("Oturum", DevSession.IsTest ? "TEST · " + DevSession.KindLabel(DevSession.Kind) : "İnceleme (normal oyun, salt okunur)");
        DevGui.Row("Kayıt yalıtımı", SaveSandbox.Active ? (SaveSandbox.DevSession ? "açık (Developer Mode, süreç sonuna kadar)" : "açık (dilim/yoklama)") : "kapalı: normal kayıt");
        DevGui.Row("SaveManager", SaveManager.Instance == null ? "yok" : SaveManager.Instance.IsSandboxed ? "bellekte test profili, diske yazmaz" : "gerçek kayıt");
        DevGui.Row("PlayerPrefs", SaveSandbox.Active ? "bellek katmanı; engellenen yazım " + TbPrefs.BlockedWrites : "normal");
        showPaths = DevGui.Check(showPaths, "Yerel klasör yollarını göster");
        if (showPaths)
        {
            DevGui.Row("Gerçek kayıt klasörü", DevSession.RealSaveDir);
            DevGui.Row("Çıktı klasörü", DevPaths.OutputDir);
        }
        DevGui.Row("Giriş parmak izi", DevSession.FingerprintAtEntry == null ? "—" : DevFingerprint.Short(DevSession.FingerprintAtEntry));
        DevGui.EndBox();

        if (!DevSession.IsTest)
        {
            DevGui.Sec("Test oturumuna geç (güvenli nokta)");
            bool can = DevSession.CanEnter(out string why);
            GUILayout.Label(can ? "Güvenli nokta: geçilebilir. Geçişten önce gerçek kaydın izi alınır, sonra yalıtım açılır ve Hub yeniden yüklenir."
                                : "Şu an geçilemez: " + why, can ? DevGui.Ok : DevGui.Warn);
            bool old = GUI.enabled;
            GUI.enabled = old && can;
            GUILayout.BeginHorizontal();
            if (DevGui.Push("Bağımsız test profili", DevGui.Button)) Request(DevProfileKind.Bagimsiz);
#if UNITY_EDITOR
            DevGui.Observe(nameof(DevProfileKind.Bagimsiz));
#endif
            if (DevGui.Push("Gerçek kaydın geçici kopyası", DevGui.Button)) Request(DevProfileKind.GercekKopya);
#if UNITY_EDITOR
            DevGui.Observe(nameof(DevProfileKind.GercekKopya));
#endif
            GUILayout.EndHorizontal();
            GUI.enabled = old;
            if (!string.IsNullOrEmpty(transitionError)) GUILayout.Label(transitionError, DevGui.Warn);
            DevGui.Note("Normal savaşta panel yalnız inceler; değişiklik yapan bütün kontroller test oturumunda açılır.");
        }
        else
        {
            DevGui.Sec("Test oturumu");
            GUILayout.BeginHorizontal();
            if (DevGui.MutBtn("Profili sıfırla (girişteki hal)")) DevGui.Result(DevSession.ResetProfile(out string r), r);
            if (DevGui.Push("Gerçek kayıt değişmedi mi?", DevGui.Button)) { DevSession.VerifyRealUntouched(out verify); }
            GUILayout.EndHorizontal();
            if (verify.Length > 0) GUILayout.Label(verify, verify.StartsWith("DEĞİŞMEDİ") ? DevGui.Ok : DevGui.Bad);
            GUILayout.BeginHorizontal();
            if (DevGui.MutBtn("Hub'a git")) SceneManager.LoadScene("Hub");
            if (DevGui.MutBtn("Ana menüye git")) SceneManager.LoadScene("MainMenu");
            GUILayout.EndHorizontal();
            int reverted = DevTuning.Ledger.Modified().Count;
            DevGui.Row("Geçici denge değeri", reverted + " değiştirilmiş (dönüşte geri yazılır)");
        }

        DevGui.Sec("Normal oyuna dönüş");
        DevGui.Note("Dönüş yalıtım bayrağını kapatarak yapılmaz: geçici değerler geri yazılır, gerçek kayıt izi karşılaştırılır ve süreç yeniden başlatılır"
                    + (Application.isEditor ? " (editörde Play oturumundan çıkılıp yeniden girilir)." : " (oyun kendini yeniden açar)."));
        if (DevGui.Push(DevSession.IsTest ? "Test oturumunu kapat ve normal oyuna dön" : "Yeniden başlat (normal oyun)", DevGui.Button))
            DevSession.ReturnToNormal();

        DevGui.Sec("Kimlik");
        RunManager run = RunManager.Instance;
        DevGui.Row("Build", BuildInfo.Label);
        DevGui.Row("Karşılaşma tohumu", run != null ? run.EncounterSeed + (RunManager.EncounterSeedPin.HasValue ? " (iğneli)" : "") : "—");
        DevGui.Row("Tekrar tohumu (RunRng)", RunRng.ReplaySeed.HasValue ? RunRng.ReplaySeed.Value.ToString() : "yok (normal rastgelelik)");
        DevGui.Row("Form", HeroFormState.Current.ToString());
        if (RunReplayLog.Lines.Count > 0) DevGui.Row("Son koşu satırı", RunReplayLog.Lines[RunReplayLog.Lines.Count - 1]);

        DevScenarios.Draw();
    }
}
#endif
