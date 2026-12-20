using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Önizleme yalnız bellekteki bağımsız profilde çalışır. Normal Play kilitleri korur.</summary>
[InitializeOnLoad]
public static class LilithHubMenu
{
    const string Menu = "TempoBlade/Asset Studio/Lilith/";
    const string Pending = "TempoBlade.CH11.Hub";
    const string Legacy = "TempoBlade.CH11.Legacy";
    static int ticks;
    static bool placed;

    static LilithHubMenu()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Pending,false))
            {
                SessionState.EraseBool(Pending);
                ticks = 0;
                placed = false;
                EditorApplication.update += Boot;
            }
            if (state == PlayModeStateChange.EnteredEditMode)
            {
                EditorApplication.update -= Boot;
                SessionState.EraseBool(Pending);
            }
        };
    }

    [MenuItem(Menu+"Hub'da dene (bağımsız Play)")]
    static void Play()
    {
        SessionState.SetString(DevModeEditorKeys.StartMode,"bagimsiz");
        SessionState.SetBool(Pending,true);
        EditorApplication.EnterPlaymode();
    }

    [MenuItem(Menu+"Eski görünümü kullan")]
    static void Toggle() => SessionState.SetBool(Legacy,!SessionState.GetBool(Legacy,false));

    [MenuItem(Menu+"Hub'da dene (bağımsız Play)",true)]
    [MenuItem(Menu+"Eski görünümü kullan",true)]
    static bool Ready()
    {
        UnityEditor.Menu.SetChecked(Menu+"Eski görünümü kullan",SessionState.GetBool(Legacy,false));
        return !EditorApplication.isPlayingOrWillChangePlaymode;
    }

    static void Boot()
    {
        if (!EditorApplication.isPlaying || ++ticks > 1800 || !DevSession.IsTest || DevSession.Kind != DevProfileKind.Bagimsiz)
        {
            EditorApplication.update -= Boot;
            Debug.LogWarning("Lilith önizlemesi için bağımsız test profili ve Hub gerekli.");
            return;
        }
        if (SaveManager.Instance == null || !SceneManager.GetActiveScene().isLoaded) return;
        if (SceneManager.GetActiveScene().name != "Hub")
        {
            if (ticks%30 == 1) SceneManager.LoadScene("Hub");
            return;
        }
        if (!HubManager.Instance || IliskiService.Data == null) return;
        if (!AstralGameplayLook.Wanted) AstralGameplayLook.SetWanted(true);
        if (!AstralHub.Current || !AstralHub.Current.Modern) return;
        if (!placed)
        {
            IliskiService.Data.Get(NpcIds.Lilith).unlocked = true;
            HubNpc.SpawnAll(SceneManager.GetActiveScene());
            placed = true;
            return;
        }
        var npc = HubNpc.Find(NpcIds.Lilith);
        var player = Object.FindAnyObjectByType<PlayerController>();
        if (!npc || !player) return;
        Vector2 point = (Vector2)npc.transform.position + new Vector2(1.2f,-.30f);
        if (player.TryGetComponent(out Rigidbody2D rb)) rb.position = point;
        player.transform.position = point;
        EditorApplication.update -= Boot;
    }

    [MenuItem(Menu+"Bitirici hareketi göster")]
    static void Finish() => HubNpc.Find(NpcIds.Lilith).Body.PlayOnce("Act");

    [MenuItem(Menu+"Bitirici hareketi göster",true)]
    static bool CanFinish() => EditorApplication.isPlaying && DevSession.IsTest && HubNpc.Find(NpcIds.Lilith);
}
