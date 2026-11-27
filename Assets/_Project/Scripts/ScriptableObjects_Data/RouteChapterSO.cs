using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Rota bolumu verisi (Docs/design/form-sistemi.md, bolum 7; kullanici kararlari 2026-11-27):
/// ortak bolum -> buyuk seytan bossu (form secimi; secilmis kayitta "yanki") -> rotaya ozel 3 oda -> ebeveyn bossu
/// -> ikinci secim (digerini de oldur / birak) -> [oldurulurse diger ebeveyn bossu] -> son boss (kahramanin obur formu) -> son.
/// Asset "TempoBlade/Rota/Rota Bolumu Asset'lerini Olustur" menusuyle Resources/RouteChapter.asset olarak kurulur.
/// Asset yoksa rota bolumu kapalidir; run eskisi gibi buyuk seytan bossunda biter.
/// </summary>
[CreateAssetMenu(menuName = "TempoBlade/Route Chapter", order = 111)]
public class RouteChapterSO : ScriptableObject
{
    public const string ResourcePath = "RouteChapter";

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
    [Tooltip("Rotaya ozel odalar (sirayla).")]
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
