using UnityEngine;

/// <summary>Dilim panelinin secimleri. Yalniz bellekte; sahne yeniden yuklenince korunur, Play bitince sifirlanir.</summary>
public static class SliceState
{
    public static int weapon;
    /// <summary>-1: gercek Tempo akisi; 0-3: Tempo bu kademede tutulur.</summary>
    public static int lockedTier = -1;
    /// <summary>T4 gorunumu istegi (yalniz gorsel onizleme; TempoManager'in Taskin kapisina dokunulmaz).</summary>
    public static bool previewT4;
    public static int cameraIndex = 1;
    /// <summary>Kamera deneyi: 35 derece bakis + 12 derece yaw + %8 yakin kadraj. Varsayilan kapali.</summary>
    public static bool diagonal;
    public const float DiagonalYaw = 12f, DiagonalZoom = 0.92f;
    /// <summary>Elit gorunumu onizlemesi: yalniz gorsel, varsayilan kapali, gercek elit mekanigine dokunmaz.</summary>
    public static bool eliteLook;
    /// <summary>Deneme: gorsel kok fizik adimlari arasinda cizilir (SliceVisualSmoothing). Varsayilan KAPALI.</summary>
    public static bool smoothVisuals;
    /// <summary>
    /// Otomatik kamera: oda sakinken 30, dovuste 40 derece; yalniz sahnede dusman yokken doner. Varsayilan ACIK (kullanici karari,
    /// 2026-12-01). Acikken cameraIndex kullanilmaz: sabit aci secen panel ve testler bunu kapatir.
    /// </summary>
    public static bool breathCamera = true;
    public const float CalmAngle = 30f, FightAngle = 40f;
    /// <summary>T4'te kahramanin golgesi soluk altin bir isiktir. Varsayilan ACIK (kullanici karari, 2026-12-01).</summary>
    public static bool lightShadow = true;
    /// <summary>Uyari bitince kanal isigi bir anda degil, yavasca geri gelir. Varsayilan ACIK (kullanici karari, 2026-12-01).</summary>
    public static bool softChannelReturn = true;
    public static bool legacyLook;
    public static bool post = true;
    public static TempoBladeForm form = TempoBladeForm.None;

    /// <summary>Gercek yere bakis acilari (derece).</summary>
    public static readonly int[] CameraAngles = { 30, 35, 40, 45 };

    /// <summary>IsoStage.extraPitch karsiligi: 30/35/40/45 = 5/0/-5/-10.</summary>
    public static float ExtraPitch => diagonal ? 0f : Iso3DSettings.ElevationDeg - CameraAngles[cameraIndex];

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        weapon = 0;
        lockedTier = -1;
        previewT4 = false;
        cameraIndex = 1;
        diagonal = false;
        eliteLook = false;
        smoothVisuals = false;
        breathCamera = true;
        lightShadow = true;
        softChannelReturn = true;
        legacyLook = false;
        post = true;
        form = TempoBladeForm.None;
    }
}
