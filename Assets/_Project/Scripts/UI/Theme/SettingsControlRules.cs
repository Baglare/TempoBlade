/// <summary>
/// Ayarlar → Kontroller saf kurallari (UI-03): Input System yolundan klavye semasinda vurgulanacak tusu ya da fare
/// dugmesini cikarir. Gorsel yalniz gercek atamalardan beslenir; uydurma tus gosterilmez.
/// </summary>
public static class SettingsControlRules
{
    /// <summary>
    /// "&lt;Keyboard&gt;/e" → klavye "e"; "&lt;Mouse&gt;/leftButton" → fare "leftButton"; "/Keyboard/leftShift" de kabul edilir.
    /// Taninmayan cihaz (gamepad vb.) iki cikisi da bos birakir.
    /// </summary>
    public static void ParseBinding(string path, out string keyboardControl, out string mouseButton)
    {
        keyboardControl = null;
        mouseButton = null;
        if (string.IsNullOrEmpty(path)) return;
        string p = path.Trim();
        int slash = p.LastIndexOf('/');
        if (slash < 0 || slash == p.Length - 1) return;
        string control = p.Substring(slash + 1);
        string device = p.Substring(0, slash).Trim('/', '<', '>').ToLowerInvariant();
        if (device.StartsWith("keyboard")) keyboardControl = control;
        else if (device.StartsWith("mouse")) mouseButton = control;
    }
}
