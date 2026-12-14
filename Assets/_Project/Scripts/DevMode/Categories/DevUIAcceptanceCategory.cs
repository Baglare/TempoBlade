#if UNITY_EDITOR || DEVELOPMENT_BUILD || TB_SMOKE
using UnityEngine;

/// <summary>
/// Developer Mode kategorisi: UI Kabul (UI-03B). Test oturumunda zengin profil kurar; ana oyun ekranlarini gercek
/// bilesenleriyle acar; P19 centigini eski/yeni arasinda degistirir. Gercek kayda dokunmaz (DevSession.Mutable).
/// </summary>
public sealed class DevUIAcceptanceCategory : DevCategory
{
    public override string Title => "UI Kabul";

    public override void Draw()
    {
        DevGui.Title("UI Kabul");
        DevGui.Note(DevSession.IsTest ? "Test oturumu: profil yalıtılmış; ekranlar gerçek runtime bileşenleriyle açılır."
                                      : "Önce Genel > Test oturumuna geç (bağımsız profil önerilir). Ekranlar okunur, profil kurulamaz.");
        DevGui.Sec("1. Profil");
        if (DevGui.MutBtn("Kabul profilini kur", 220)) DevGui.Result(UIAcceptanceKit.Seed(out string r), r);
        DevGui.Note("Altın " + UIAcceptanceKit.SeedGold + ", her eşyadan ×" + UIAcceptanceKit.SeedItemCount + ", tüm silahlar (biri seviye sınırında), dört ağaçta Skill XP.");

        bool hub = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name.Contains("Hub");
        DevGui.Sec("2. Hub ekranları" + (hub ? string.Empty : " (yalnız Hub'da)"));
        GUI.enabled = hub;
        Row("Dükkân", ("Malzeme", () => UIAcceptanceKit.OpenShop(0)), ("Silah", () => UIAcceptanceKit.OpenShop(1)));
        Row("Demirci", ("Döv", () => UIAcceptanceKit.OpenSmith(0)), ("Uyandır", () => UIAcceptanceKit.OpenSmith(1)), ("Yemin", () => UIAcceptanceKit.OpenSmith(2)));
        Row("Envanter", ("Silahlar", () => UIAcceptanceKit.OpenInventory(0)), ("Heybe", () => UIAcceptanceKit.OpenInventory(1)), ("İstatistikler", () => UIAcceptanceKit.OpenInventory(2)));
        Row("Altı Mühür", ("Seçici", () => UIAcceptanceKit.OpenSeals(-1)), ("Perk Ağacı", () => UIAcceptanceKit.OpenSeals(1)));
        GUI.enabled = true;
        Row("Kapat", ("Tüm ekranlar", UIAcceptanceKit.CloseAll));

        DevGui.Sec("3. P19 savunma çentiği");
        DevGui.Row("Şu an", TempoMeterV2Layer.P19Notch ? "yeni metal çentik (Astra P19)" : "eski çentik");
        if (DevGui.Btn("Eski ↔ yeni", 160)) UIAcceptanceKit.ToggleP19Notch();
        DevGui.Note("Yalnız bu oturumda; kayda yazılmaz. Galeride iki hali yan yana: Docs/design/ui-03b-galeri.");
    }

    private static void Row(string label, params (string text, System.Action act)[] buttons)
    {
        GUILayout.BeginHorizontal();
        GUILayout.Label(label, DevGui.Small, GUILayout.Width(110));
        foreach (var b in buttons)
            if (DevGui.Btn(b.text, 110)) b.act();
        GUILayout.EndHorizontal();
    }
}
#endif
