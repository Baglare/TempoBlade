using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// UI-04 duzeltme turu (-tbUI04Duzeltme): yalniz dort kusur. Yan duvar kemeri, armagan karti ile kapi adlari, yakin kapi
/// karti, TempoPedia kaydirmasi. Genis UI-04 senaryosu (-tbUI04) degismedi.
/// </summary>
public static partial class AstralGameplayPlaytest
{
    private static IEnumerator UI04RScenario()
    {
        report["schema"] = "tb.ui04r/1";
        uiShots = "Docs/AssetStudio/onizleme/unity/ui04r";
        yield return Until(() => Player() != null && SaveManager.Instance != null, 60);
        SceneManager.LoadScene("Hub");
        yield return Until(() => HubManager.Instance != null && SceneManager.GetActiveScene().name == "Hub", 30);
        yield return Seconds(1.0);
        bool entered = DevSession.EnterTest(DevProfileKind.Bagimsiz, out string why);
        Check("ui04r:testOturumu", entered && DevSession.IsTest, why);
        if (!entered) yield break;
        yield return Until(() => HubManager.Instance != null && SceneManager.GetActiveScene().name == "Hub", 30);
        yield return Seconds(0.5);
        Check("ui04r:profil", UIAcceptanceKit.Seed(out string seed), seed);
        DonanSaniye.Ayar.perRunCap = 0;
        if (!AstralGameplayLook.Wanted) yield return F8();
        yield return Seconds(0.5);
        yield return UI04RPedia();

        Check("ui04r:kosuBasladi", DevProgress.StartRunFromHub(out string run), run);
        yield return Until(() => SceneManager.GetActiveScene().name == "Gameplay" && Player() != null && RoomManager.Instance != null && Living().Count > 0, 30);
        yield return Seconds(1.0);
        keepAlive = true;
        yield return UI04RDoors();
        Check("ui04r:gercekKayitDokunulmadi", DevFingerprint.Of(SaveManager.RealSaveDirectory) == DevSession.FingerprintAtEntry);
        Check("senaryoBitti", true);
    }

    private static IEnumerator UI04RPedia()
    {
        TempoPediaSaveState s = TempoPediaBook.State;
        s.SetFlag(PediaRules.SeenFlag("Enemy_Melee"));
        s.Add(PediaRules.KillKey("Enemy_Melee"), 16);
        Check("pedia:acildi", TempoPediaPanel.Open("dusman.Enemy_Melee"));
        yield return Seconds(0.3);
        ScrollRect scroll = TempoPediaPanel.PageScroll;
        Component root = TempoPediaPanel.Root.transform;
        bool bar = scroll.verticalScrollbar.gameObject.activeInHierarchy, atTop = scroll.verticalNormalizedPosition > 0.99f;
        Check("pedia:cubukGorunur", bar && atTop, scroll.content.rect.height + " / " + scroll.viewport.rect.height);
        yield return UiPanel(root, "05_tempopedia_ust");
        AstralSliceInputRig.Tap(Key.PageDown);
        for (int i = 0; i < 12; i++) yield return null;
        Check("pedia:pgDnKaydirir", scroll.verticalNormalizedPosition < 0.99f, scroll.verticalNormalizedPosition);
        AstralSliceInputRig.Tap(Key.End);
        for (int i = 0; i < 12; i++) yield return null;
        Check("pedia:sonSatirOkunur", PediaLastInside(scroll, out string last), last);
        yield return UiPanel(root, "05b_tempopedia_alt");

        // Butun sayfalar: acik satirlariyla birlikte son yazi kaydirmanin sonunda goruntunun icinde mi.
        foreach (PediaPage p in TempoPediaCatalog.Pages) if (!string.IsNullOrEmpty(p.openFlag)) s.SetFlag(p.openFlag);
        var bad = new List<string>();
        int seen = 0, longer = 0;
        foreach (PediaPage p in TempoPediaCatalog.Pages)
        {
            TempoPediaPanel.ShowPage(p.id);
            if (TempoPediaPanel.CurrentPageId != p.id) continue;
            yield return null;
            yield return null;
            seen++;
            if (scroll.content.rect.height > scroll.viewport.rect.height) longer++;
            scroll.verticalNormalizedPosition = 0f;
            yield return null;
            if (!PediaLastInside(scroll, out string t)) bad.Add(p.id + ": " + t);
        }
        Check("pedia:butunSayfalarSonunaKadar", bad.Count == 0 && seen >= 10 && longer > 0, seen + " sayfa, " + longer + " uzun; " + string.Join(" | ", bad.Take(4)));
        yield return Esc();
        Check("pedia:escKapatir", !TempoPediaPanel.IsOpen && !ModalUIManager.HasOpenModal);
    }

    /// <summary>Son yazinin alt kenari, solma payinin ustunde mi (kaydirma en alttayken).</summary>
    private static bool PediaLastInside(ScrollRect scroll, out string detail)
    {
        var corners = new Vector3[4];
        float low = float.MaxValue;
        string text = "";
        foreach (TMPro.TMP_Text t in scroll.content.GetComponentsInChildren<TMPro.TMP_Text>(false))
        {
            if (string.IsNullOrEmpty(t.text)) continue;
            t.rectTransform.GetWorldCorners(corners);
            float y = scroll.viewport.InverseTransformPoint(corners[0]).y;
            if (y < low) { low = y; text = t.text; }
        }
        float floor = scroll.viewport.rect.yMin + scroll.viewport.GetComponent<RectMask2D>().softness.y;
        detail = (low - floor).ToString("F0") + " birim pay: " + (text.Length > 50 ? text.Substring(0, 50) : text);
        return low >= floor - 0.5f;
    }

    private static IEnumerator UI04RDoors()
    {
        SealBoonRun.ResetRun();
        SealBoonRun.SeedForTest(7);
        TempoManager.Instance.SetTempoImmediate(97f, true);
        yield return ClearRoom("ui04r");
        yield return Until(() => SealBoonRun.Doors.Keys.Any(d => d != null && d.State == RewardDoor.DoorState.Unlocked), 10);
        TempoManager.Instance.SetTempoImmediate(97f, true);
        SealBoonRun.AssignDoors(RoomManagerDoors(), PossibleRewards(), true);
        AstralSeal[] turned = AstralRoom.Current.Seals.Where(x => x.Turned).ToArray();
        Check("kemer:yanDuvarKamerayaDoner", turned.Length > 0 && turned.All(x => Mathf.Abs(Vector3.SignedAngle(Vector3.back, x.transform.localRotation * Vector3.forward, Vector3.up)) < 46f), turned.Length);
        var seal = SealBoonRun.Doors.FirstOrDefault(d => d.Value.offer == SealBoonRun.Offer.Seal && d.Key.State == RewardDoor.DoorState.Unlocked);
        Check("kapi:muhurVar", seal.Key != null);
        if (seal.Key == null) yield break;
        Transform pc = Player().transform;
        Vector2 at = seal.Key.transform.position, inward = ((Vector2)pc.position - at).normalized;
        Move(pc, at + inward * 4.6f);
        yield return Seconds(2.2);
        DoorsUntouched("yan"); // acilis buyume animasyonu bittikten sonra olculur
        yield return UiComposite("01c_kapilar_yan_duvar");
        Move(pc, at + inward * 2.3f);
        yield return Seconds(1.2);
        NearCardClear("yan");
        yield return UiComposite("01d_kapi_yakin_yan_duvar");

        RoomManager oldRoom = RoomManager.Instance;
        seal.Key.InteractDoor(pc.gameObject);
        yield return Until(() => RoomManager.Instance != null && RoomManager.Instance != oldRoom && Player() != null && Living().Count > 0, 20);
        yield return Seconds(0.8);
        yield return ClearRoom("ui04rodul");
        yield return Until(() => SealBoonRun.Owned.Count > 0, 5);
        yield return Seconds(0.4);
        int open = SealBoonRun.Doors.Keys.Count(d => d != null && d.State == RewardDoor.DoorState.Unlocked);
        UiBox grant = SealBoonView.GrantBox;
        Check("armagan:kapiAdiCakismaz", SealBoonView.GrantVisible && !grant.Empty && SealBoonView.LabelBoxes.All(b => b.Overlap(grant) == 0f),
            SealBoonView.LabelBoxes.Count + " / " + open + " yazi gorunur");
        yield return UiComposite("02_armagan");
        yield return Seconds(4.2);

        TempoManager.Instance.SetTempoImmediate(97f, true);
        SealBoonRun.AssignDoors(RoomManagerDoors(), PossibleRewards(), true);
        DoorsUntouched("arka");
        Check("kemer:arkaDuvarAyni", AstralRoom.Current.Seals.All(x => !x.Turned));
        var front = SealBoonRun.Doors.Where(d => d.Value.offer == SealBoonRun.Offer.Seal && d.Key.State == RewardDoor.DoorState.Unlocked).Select(d => d.Key).FirstOrDefault();
        Check("kapi:arkaDuvar", front != null);
        if (front == null) yield break;
        Vector2 centre = Vector2.zero;
        foreach (RewardDoor d in SealBoonRun.Doors.Keys) centre += (Vector2)d.transform.position / SealBoonRun.Doors.Count;
        Move(Player().transform, centre + Vector2.down * 4.2f);
        yield return Seconds(2.2);
        Check("armagan:kapananKarttanSonraYaziDoner", !SealBoonView.GrantVisible && SealBoonView.LabelBoxes.Count > 0, SealBoonView.LabelBoxes.Count);
        yield return UiComposite("01_kapilar");
        Move(Player().transform, (Vector2)front.transform.position + Vector2.down * 2.3f);
        yield return Seconds(1.2);
        NearCardClear("arka");
        yield return UiComposite("01b_kapi_yakin");
    }

    /// <summary>Kapinin yeri ve tetigi arena verisiyle ayni (yalniz gorsel kemer doner).</summary>
    private static void DoorsUntouched(string where)
    {
        AstralRoom room = AstralRoom.Current;
        bool ok = room != null && room.Doors.Length > 0;
        var sizes = new List<string>();
        for (int i = 0; ok && i < room.Doors.Length; i++)
        {
            Transform t = room.Doors[i].transform;
            Vector2 size = Vector2.Scale(t.GetComponent<BoxCollider2D>().size, t.lossyScale);
            Vector2 want = Mathf.Abs(room.DoorInward(i).x) > 0.8f ? new Vector2(1.3f, 1.9f) : new Vector2(1.9f, 1.3f);
            ok = Vector2.Distance(t.localPosition, room.DoorPoint(i)) < 0.001f && Vector2.Distance(size, want) < 0.01f;
            sizes.Add(size.ToString("F2"));
        }
        Check("kapi:yerVeTetikAyni:" + where, ok, string.Join(" ", sizes));
    }

    private static void NearCardClear(string where)
    {
        UiBox card = SealBoonView.NearBox, arch = SealBoonView.ArchBox, hero = SealBoonView.PlayerBox;
        Check("kart:kemerVeOyuncuAcik:" + where, SealBoonView.NearVisible && !card.Empty && !arch.Empty && !hero.Empty
            && card.Overlap(arch) == 0f && card.Overlap(hero) == 0f,
            "kart " + card.x.ToString("F0") + "," + card.y.ToString("F0") + " " + card.w.ToString("F0") + "x" + card.h.ToString("F0")
            + "; kemer " + arch.x.ToString("F0") + "," + arch.y.ToString("F0") + " " + arch.w.ToString("F0") + "x" + arch.h.ToString("F0")
            + "; oyuncu " + hero.x.ToString("F0") + "," + hero.y.ToString("F0") + " " + hero.w.ToString("F0") + "x" + hero.h.ToString("F0"));
    }
}
