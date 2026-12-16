// Developer Mode yalniz editorde, development build'de ve test build'inde (TB_SMOKE, -tbTestBuild) derlenir.
// Yayin build'inde bu dosya yoktur: F12'yi okuyan, test profiline gecen ya da "-tbDev" bayragini taniyan kod derlenmez.
#if UNITY_EDITOR || DEVELOPMENT_BUILD || TB_SMOKE
using System;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Developer Mode oturumu: salt okunur inceleme (normal oyun) ve yalitilmis test oturumu.
///
/// YALITIM SOZLESMESI (S21, K44):
/// - Test oturumuna yalniz guvenli noktada (DevSafePoint: ana menu, Hub, temizlenmis/bos oda; savas ve gercek kosu disi)
///   gecilir. Gecisten ONCE gercek kayit klasorunun parmak izi alinir.
/// - Gecis: SaveSandbox.EnterDevSession (surec boyunca kalici) + SaveManager.EnterDevProfile. Bundan sonra SaveManager
///   diske yazmaz, TbPrefs PlayerPrefs'e yazmaz. Gercek kaydin bellekteki verisi yalniz JSON kopyasi alinarak okunur.
/// - Normal oyuna donus bayragi kapatarak YAPILMAZ: surec (editorde Play oturumu) yeniden baslatilir. Boylece test
///   profilinden etkilenmis hicbir tekil/statik durum normal oyuna tasinmaz.
/// - Sifirlama: test profili oturuma girildigi andaki haline doner ve Hub yeniden yuklenir (yalitim acik kalir).
/// </summary>
public static class DevSession
{
    public const string ArgFlag = "-tbDev";

    public static DevSessionState State { get; private set; } = DevSessionState.Inceleme;
    public static DevProfileKind Kind { get; private set; } = DevProfileKind.Bagimsiz;

    /// <summary>Degisiklik serbest mi: test oturumu acik VE kayit gercekten yalitilmis.</summary>
    public static bool IsTest =>
        State == DevSessionState.Test && SaveSandbox.Active && SaveSandbox.DevSession
        && (SaveManager.Instance == null || SaveManager.Instance.IsSandboxed);

    public static string RealSaveDir => SaveManager.RealSaveDirectory;
    public static string FingerprintAtEntry { get; private set; }
    public static string LastVerify { get; private set; } = "";
    public static float EnteredAtRealtime { get; private set; }
    public static event Action Entered;
    public static event Action ProfileReset;

    private static string initialProfileJson;
    private static DevProfileKind? pendingKopya; // "-tbDev kopya": ilk guvenli noktada girilir

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        State = DevSessionState.Inceleme;
        Kind = DevProfileKind.Bagimsiz;
        FingerprintAtEntry = null;
        LastVerify = "";
        initialProfileJson = null;
        pendingKopya = null;
        Entered = null;
        ProfileReset = null;
    }

    /// <summary>
    /// Komut satiri ("-tbDev bagimsiz|kopya") ya da editor menusu: ilk sahneden once. Bagimsiz profil SaveManager
    /// uyanmadan yalitilir (gercek kayit hic okunmaz); kopya ilk guvenli noktada (ana menu) gercek kaydin bellekteki
    /// kopyasindan kurulur.
    /// </summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void FromCommandLine()
    {
        string mode = null;
        string[] args = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(args, ArgFlag);
        if (i >= 0) mode = i + 1 < args.Length && !args[i + 1].StartsWith("-") ? args[i + 1] : "bagimsiz";
#if UNITY_EDITOR
        if (mode == null)
        {
            mode = UnityEditor.SessionState.GetString(DevModeEditorKeys.StartMode, "");
            UnityEditor.SessionState.EraseString(DevModeEditorKeys.StartMode);
            if (mode.Length == 0) mode = null;
        }
#endif
        if (mode == null) return;
        Debug.Log("[DevMode] Baslangic test oturumu istendi: " + mode);
        if (mode == "kopya") { pendingKopya = DevProfileKind.GercekKopya; return; }
        // Bagimsiz: SaveManager uyanmadan yalitim (SaveSandbox.Enter sozlesmesi). Parmak izi simdi alinir.
        FingerprintAtEntry = DevFingerprint.Of(RealSaveDir);
        SaveSandbox.EnterDevSession();
        State = DevSessionState.Test;
        Kind = DevProfileKind.Bagimsiz;
        EnteredAtRealtime = Time.realtimeSinceStartup;
        RunReplayLog.RecordActions = true;
        DevEventLog.Add(DevEventLog.Cat.Sistem, "Test oturumu açıldı (bağımsız profil, açılışta).");
    }

    /// <summary>Kok her karede cagirir: bekleyen "kopya" girisini ilk guvenli noktada yapar; ilk profil kopyasini tutar.</summary>
    internal static void Tick()
    {
        if (State == DevSessionState.Test && initialProfileJson == null && SaveManager.Instance != null && SaveManager.Instance.IsSandboxed)
        {
            initialProfileJson = JsonUtility.ToJson(SaveManager.Instance.data);
            Entered?.Invoke();
        }
        if (pendingKopya.HasValue && SaveManager.Instance != null && CanEnter(out _))
        {
            pendingKopya = null;
            if (!EnterTest(DevProfileKind.GercekKopya, out string why)) Debug.LogWarning("[DevMode] " + why);
        }
    }

    public static DevSafePoint.Situation Situation()
    {
        var s = new DevSafePoint.Situation { scene = SceneManager.GetActiveScene().name };
        s.modalOpen = ModalUIManager.HasOpenModal;
        RoomManager rm = RoomManager.Instance;
        s.roomActive = rm != null && rm.isRoomActive;
        int living = 0;
        foreach (EnemyBase e in EnemyBase.ActiveEnemies) if (e != null && !e.IsDying) living++;
        s.livingEnemies = living;
        RunManager run = RunManager.Instance;
        // Gercek kosu: Gameplay sahnesinde oda kurulmus ve kosu yeni degil (en az bir oda gecildi ya da suruyor).
        s.runInProgress = s.scene == "Gameplay" && run != null && !SaveSandbox.Active && (run.roomsCleared > 0 || s.roomActive);
        PlayerCombat pc = UnityEngine.Object.FindAnyObjectByType<PlayerCombat>();
        s.playerDead = pc != null && pc.IsDead;
        s.transitioning = !SceneManager.GetActiveScene().isLoaded;
        return s;
    }

    public static bool CanEnter(out string reason)
    {
        if (State == DevSessionState.Test) { reason = "Test oturumu zaten açık."; return false; }
        if (SaveManager.Instance == null) { reason = "Kayıt yöneticisi henüz yok (ana menüyü bekle)."; return false; }
        if (SaveSandbox.Active && !SaveSandbox.DevSession) { reason = "Bu süreç başka bir yalıtımla (dilim/yoklama) açıldı."; return false; }
        return DevSafePoint.Allows(Situation(), out reason);
    }

    /// <summary>Guvenli noktada test oturumuna gecer ve Hub'i yeniden yukler.</summary>
    public static bool EnterTest(DevProfileKind kind, out string reason)
    {
        if (!CanEnter(out reason)) return false;
        SaveManager save = SaveManager.Instance;
        // 1) Yalitimdan once: gercek kaydin parmak izi ve (kopya icin) bellekteki verinin JSON kopyasi. Yazma yok.
        FingerprintAtEntry = DevFingerprint.Of(RealSaveDir);
        string copyJson = kind == DevProfileKind.GercekKopya ? JsonUtility.ToJson(save.data) : null;
        SaveData profile = copyJson == null ? null : JsonUtility.FromJson<SaveData>(copyJson);
        if (kind == DevProfileKind.GercekKopya && profile == null)
        {
            reason = "Kayıt kopyası hazırlanamadı. Normal profil korundu.";
            return false;
        }
        if (!Application.CanStreamedLevelBeLoaded("Hub"))
        {
            reason = "Hub sahnesi yüklenemiyor. Sahne listesinde Hub kaydını kontrol et.";
            return false;
        }
        // 2) Hazirlik tamam. Yalitim (kalici), sonra profil.
        SaveSandbox.EnterDevSession();
        if (!save.EnterDevProfile(profile))
        {
            reason = "Kayıt yalıtılamadı; test oturumu açılmadı.";
            return false;
        }
        State = DevSessionState.Test;
        Kind = profile != null ? DevProfileKind.GercekKopya : DevProfileKind.Bagimsiz;
        EnteredAtRealtime = Time.realtimeSinceStartup;
        initialProfileJson = JsonUtility.ToJson(save.data);
        RunReplayLog.RecordActions = true;
        DevEventLog.Add(DevEventLog.Cat.Sistem, "Test oturumu açıldı: " + KindLabel(Kind) + ". Gerçek kayıt izi " + DevFingerprint.Short(FingerprintAtEntry) + ".");
        Entered?.Invoke();
        // 3) Sahnedeki yoneticiler profili yeniden okusun: Hub temiz yuklenir.
        SceneManager.LoadScene("Hub");
        reason = "";
        return true;
    }

    /// <summary>Test profilini girisdeki haline dondurur, Hub'i yeniden yukler. Yalitim acik kalir.</summary>
    public static bool ResetProfile(out string reason)
    {
        if (!IsTest || initialProfileJson == null) { reason = "Test oturumu açık değil."; return false; }
        SaveData fresh = JsonUtility.FromJson<SaveData>(initialProfileJson);
        if (!SaveManager.Instance.EnterDevProfile(fresh)) { reason = "Profil sıfırlanamadı."; return false; }
        DevEventLog.Add(DevEventLog.Cat.Sistem, "Test profili sıfırlandı (girişteki hali).");
        ProfileReset?.Invoke();
        SceneManager.LoadScene("Hub");
        reason = "";
        return true;
    }

    /// <summary>Gercek kayit klasoru giristeki parmak iziyle ayni mi (yalniz okur).</summary>
    public static bool VerifyRealUntouched(out string detail)
    {
        if (FingerprintAtEntry == null) { detail = "Henüz test oturumu yok; karşılaştırılacak iz alınmadı."; LastVerify = detail; return false; }
        string now = DevFingerprint.Of(RealSaveDir);
        bool same = now == FingerprintAtEntry;
        detail = (same ? "DEĞİŞMEDİ" : "DEĞİŞTİ") + " · giriş " + DevFingerprint.Short(FingerprintAtEntry) + " · şimdi " + DevFingerprint.Short(now)
                 + " · engellenen PlayerPrefs yazımı " + TbPrefs.BlockedWrites;
        LastVerify = detail;
        if (!same) Debug.LogError("[DevMode] Gercek kayit klasoru test oturumunda degisti!\nGiris:\n" + FingerprintAtEntry + "\nSimdi:\n" + now);
        return same;
    }

    /// <summary>
    /// Normal oyuna donus: sureci yeniden baslatir (editorde Play'den cikar ve tekrar girer). Gecici denge degerleri
    /// cikista (DevModeRoot.OnApplicationQuit) ozgun degerlerine yazilir.
    /// </summary>
    public static void ReturnToNormal()
    {
        VerifyRealUntouched(out string d);
        Debug.Log("[DevMode] Normal oyuna donus: " + d);
        DevTuning.RevertAll();
#if UNITY_EDITOR
        UnityEditor.SessionState.SetBool(DevModeEditorKeys.Reenter, true);
        UnityEditor.EditorApplication.ExitPlaymode();
#else
        try
        {
            string exe = System.Diagnostics.Process.GetCurrentProcess().MainModule.FileName;
            string[] args = Environment.GetCommandLineArgs();
            var keep = new System.Text.StringBuilder();
            for (int i = 1; i < args.Length; i++)
            {
                if (args[i] == ArgFlag) { if (i + 1 < args.Length && !args[i + 1].StartsWith("-")) i++; continue; }
                keep.Append('"').Append(args[i].Replace("\"", "")).Append("\" ");
            }
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(exe, keep.ToString().Trim()) { UseShellExecute = false });
        }
        catch (Exception e) { Debug.LogError("[DevMode] Yeniden baslatilamadi: " + e.Message + ". Oyunu elle ac."); }
        Application.Quit();
#endif
    }

    public static string KindLabel(DevProfileKind k) => k == DevProfileKind.GercekKopya ? "gerçek kaydın geçici kopyası" : "bağımsız test profili";

    /// <summary>Degisiklik yapan her kontrolun ortak kapisi. false ise neden doner (panelde gosterilir).</summary>
    public static bool Mutable(out string reason)
    {
        if (IsTest) { reason = ""; return true; }
        reason = "Salt okunur: değişiklik yalnız yalıtılmış test oturumunda yapılabilir (Genel > Test oturumuna geç).";
        return false;
    }
}

/// <summary>Editor menusu ile calisma kodu arasindaki SessionState anahtarlari.</summary>
public static class DevModeEditorKeys
{
    public const string StartMode = "TempoBlade.DevMode.StartMode";   // "bagimsiz" | "kopya"
    public const string Reenter = "TempoBlade.DevMode.Reenter";       // normal oyuna donus: Play'e yeniden gir
    public const string AssetLab = "TempoBlade.DevMode.AssetLab";     // Play acilinca Asset Lab sahnesi kurulsun
}
#endif
