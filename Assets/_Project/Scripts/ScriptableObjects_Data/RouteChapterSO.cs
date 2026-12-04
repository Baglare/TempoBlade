using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Kosu verisi (Docs/design/kosu-yapisi.md; form-sistemi.md bolum 7; hikaye-temeli.md bolum 8):
/// ortak bolum (A: 3 savas + mini boss, B: 2 savas + elit + ilk buyuk boss, C: 2 savas + buyuk seytan) -> form secimi
/// (secilmis kayitta buyuk seytanin "yanki"si) -> rota (I: 2 savas + rota bossu, II: 2 savas + elit) -> ebeveyn bossu
/// -> ikinci secim (digerini de oldur / birak) -> [oldurulurse diger ebeveyn bossu] -> son boss (kahramanin obur formu) -> son.
/// Asset "TempoBlade/Rota/Rota Bolumu Asset'lerini Olustur" menusuyle Resources/RouteChapter.asset olarak kurulur.
/// Asset yoksa rota bolumu kapalidir; run eskisi gibi buyuk seytan bossunda biter.
/// </summary>
[CreateAssetMenu(menuName = "TempoBlade/Route Chapter", order = 111)]
public class RouteChapterSO : ScriptableObject
{
    public const string ResourcePath = "RouteChapter";

    [Header("Ortak bolum")]
    [Tooltip("Ana kosunun form secimine kadarki odalari (sirayla). Son oda formChoiceBossRoom olmali. Bossa Gameplay " +
             "sahnesindeki RunManager.roomSequence kullanilir (RouteFlow.ApplyCommonSection).")]
    public List<RoomSO> commonRooms = new List<RoomSO>();

    [Header("Buyuk seytan bossu")]
    [Tooltip("Form seciminin yapildigi boss odasi (ortak bolumun sonu).")]
    public RoomSO formChoiceBossRoom;
    [Tooltip("Form secilmis kayitta onun yerine oynanan kisa 'yanki' odasi.")]
    public RoomSO echoBossRoom;

    [Header("Rotalar")]
    public RouteDefinition human = new RouteDefinition();
    public RouteDefinition demon = new RouteDefinition();

    public RouteDefinition Get(TempoBladeForm form)
    {
        return form == TempoBladeForm.Human ? human
            : form == TempoBladeForm.Demon ? demon
            : null;
    }

    public bool IsBigBossRoom(RoomSO room)
    {
        return room != null && (room == formChoiceBossRoom || room == echoBossRoom);
    }
}

[Serializable]
public class RouteDefinition
{
    [Tooltip("Rotaya ozel odalar (sirayla): Rota I savaslari + rota bossu, Rota II savaslari + elit odasi. Ebeveyn bossu ayri alanda.")]
    public List<RoomSO> rooms = new List<RoomSO>();
    [Tooltip("Ilk ebeveynin boss odasi (Insan rotasi: Demon King; Iblis rotasi: Heroine).")]
    public RoomSO parentBossRoom;
    [Tooltip("Ikinci secimde 'oldur' secilirse oynanan diger ebeveynin boss odasi.")]
    public RoomSO otherParentBossRoom;
    [Tooltip("Son boss odasi: kahramanin obur formu.")]
    public RoomSO finalBossRoom;

    [Header("Ikinci secim")]
    public string parentDefeatedTitle = "";
    [TextArea(3, 8)] public string parentLastWords = "";
    public string killOptionLabel = "";
    public string spareOptionLabel = "";

    [Header("Son")]
    public string finalBossIntroTitle = "Zaman durdu";
    [TextArea(2, 6)] public string finalBossIntro = "";
    public string endingKillTitle = "";
    [TextArea(3, 8)] public string endingKillText = "";
    public string endingSpareTitle = "";
    [TextArea(3, 8)] public string endingSpareText = "";
}

/// <summary>Ikinci secimin sonucu (run'a ozgu; RunManager tutar).</summary>
public enum RouteSecondChoice
{
    None,
    KillOther,
    SpareOther
}
