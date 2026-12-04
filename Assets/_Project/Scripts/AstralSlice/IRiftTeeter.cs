/// <summary>
/// Hat 3D: bu arayuzu tasiyan siradan dusman da yariga elit gibi tutunarak duser (AstralArenaProps: ilk agir darbede kenarda
/// tutunur, ikinci birincil vurus dusurur, gelmezse toparlanir). Dev (Kiyici) buyuk govdesiyle tutunur: 320 canli dusman tek
/// darbeyle yok olmaz, ama arkasina gecip yariga dogru vuran oyuncu iki vurusla kazanir. Tip adina bakilmaz.
/// </summary>
public interface IRiftTeeter
{
    bool RiftTeeters { get; }
}
