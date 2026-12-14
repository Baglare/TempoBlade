using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Tam ekran panel yasam dongusu tabani (UI-01 §3.10). Sozlesmeler (CLAUDE.md) degismez, yalniz tek yerden cagrilir:
/// Open: ModalUIManager.TryOpenModal (istenirse) → EscapeRouter.Push / PushBlocking → GamePause.Hold (istenirse) → onceki
/// secimi kaydet → ilk odak. Close: tersi; tween'ler iptal, UIScope abonelikleri birakilir, odak geri verilir.
/// Kapali ekranda Update calismaz (bilesen kapatilir).
/// </summary>
public abstract class TempoScreen : MonoBehaviour
{
    public enum EscapeMode { Close, Block, None }

    protected readonly UIScope scope = new UIScope();

    private GameObject previousSelection;
    private bool open;

    public bool IsOpen => open;

    /// <summary>ModalUIManager kimligi; bos ise modal kilidi alinmaz (HUD ustu kucuk paneller).</summary>
    protected virtual string ModalId => null;
    protected virtual bool PausesGame => false;
    protected virtual EscapeMode Escape => EscapeMode.Close;
    /// <summary>Acilista odaklanacak nesne (yoksa odak degismez).</summary>
    protected virtual GameObject FirstFocus => null;

    /// <summary>Panel kuruldu ve acilabilir mi. Modal kilidi baskasindaysa false.</summary>
    public bool Open()
    {
        if (open) return true;
        if (!string.IsNullOrEmpty(ModalId) && !ModalUIManager.Instance.TryOpenModal(ModalId, gameObject)) return false;

        open = true;
        gameObject.SetActive(true);
        enabled = true;
        if (Escape == EscapeMode.Close) EscapeRouter.Push(this, RequestClose);
        else if (Escape == EscapeMode.Block) EscapeRouter.PushBlocking(this);
        if (PausesGame) GamePause.Hold(this);

        var es = EventSystem.current;
        previousSelection = es != null ? es.currentSelectedGameObject : null;
        OnOpened();
        GameObject focus = FirstFocus;
        if (es != null && focus != null) es.SetSelectedGameObject(focus);
        return true;
    }

    /// <summary>Esc ve kapat dugmesi buraya gelir; alt sinif onay isteyebilir (ornek: kaydedilmemis degisiklik).</summary>
    public virtual void RequestClose() => Close();

    public void Close()
    {
        if (!open) return;
        open = false;
        OnClosing();
        Teardown();
        gameObject.SetActive(false);
    }

    private void Teardown()
    {
        UITween.CancelAll(this);
        scope.Dispose();
        EscapeRouter.Pop(this);
        GamePause.Release(this);
        if (!string.IsNullOrEmpty(ModalId)) ModalUIManager.Release(ModalId);
        var es = EventSystem.current;
        if (es != null && previousSelection != null && previousSelection.activeInHierarchy) es.SetSelectedGameObject(previousSelection);
        previousSelection = null;
    }

    protected virtual void OnOpened() { }
    protected virtual void OnClosing() { }

    protected virtual void OnDestroy()
    {
        if (open) { open = false; Teardown(); }
        else scope.Dispose();
    }
}
