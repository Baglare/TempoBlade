using UnityEngine;

/// <summary>
/// K35: gorev kapisinin okunur isareti. Muhurdar kapi yazisinin (SealBoonView) ustunde Elyra renginde ad; oyuncu yaklasinca
/// kapinin ne yaptigini soyler. Yalniz gorunum: kapinin odulu ve davranisi ElyraMahalle'dedir.
/// </summary>
public class ElyraMahalleIsareti : MonoBehaviour
{
    public const string FarText = "Elyra'nın mahallesi";
    public const string NearText = "Elyra yanında gelir (bir çağrı hakkı) · kapının ödülü aynı";
    public const float LabelHeight = 3.5f;
    public const float NearDistance = 3.6f;

    /// <summary>Test: son cizilen yazi (bos = cizilmedi; OnGUI cizim olmayan kosucuda bos kalabilir).</summary>
    public static string LastDrawn { get; private set; } = "";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { LastDrawn = ""; }

    private RewardDoor door;
    private GUIStyle style, small;

    private void Awake() { door = GetComponent<RewardDoor>(); }

    /// <summary>Isaret su an gorunur mu: bu kapi odanin gorev kapisi ve acik.</summary>
    public bool Visible => door != null && door == ElyraMahalle.OfferedDoor && door.State == RewardDoor.DoorState.Unlocked;

    /// <summary>Oyuncu bu noktadayken cizilecek yazi (gorunmuyorsa bos). Test de cagirir.</summary>
    public string Label(Vector2 player)
    {
        if (!Visible) return "";
        string text = "» " + FarText + " «";
        return Vector2.Distance(player, door.transform.position) <= NearDistance ? text + "\n" + NearText : text;
    }

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint || !Visible || Time.timeScale < 0.01f) return;
        Vector3 s = IsoView.GameplayToScreen(door.transform.position, LabelHeight);
        if (s.z < 0f) return;
        if (style == null)
        {
            int h = Mathf.Max(13, Mathf.RoundToInt(Screen.height / 44f));
            style = new GUIStyle(GUI.skin.label) { fontSize = h, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false };
            small = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(h * 0.75f), alignment = TextAnchor.MiddleCenter, wordWrap = false };
        }
        PlayerCombat pc = FindAnyObjectByType<PlayerCombat>();
        string label = Label(pc != null ? (Vector2)pc.transform.position : new Vector2(9999f, 9999f));
        int nl = label.IndexOf('\n');
        Color tint = Color.Lerp(NpcBody.BodyColor(NpcIds.Elyra), Color.white, 0.35f);
        Shadowed(new Rect(s.x - 260f, Screen.height - s.y - 34f, 520f, 30f), nl >= 0 ? label.Substring(0, nl) : label, style, tint);
        if (nl >= 0) Shadowed(new Rect(s.x - 300f, Screen.height - s.y - 6f, 600f, 24f), label.Substring(nl + 1), small, Color.white);
        LastDrawn = label;
    }

    private static void Shadowed(Rect r, string text, GUIStyle st, Color c)
    {
        st.normal.textColor = new Color(0f, 0f, 0f, 0.8f);
        GUI.Label(new Rect(r.x + 1.5f, r.y + 1.5f, r.width, r.height), text, st);
        st.normal.textColor = c;
        GUI.Label(r, text, st);
    }
}
