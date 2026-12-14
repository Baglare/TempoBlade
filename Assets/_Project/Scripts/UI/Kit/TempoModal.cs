using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Modal turleri (3.7-04).</summary>
public enum ModalKind { Standard, Critical, Cost, Blocked, StoryDecision }

/// <summary>
/// Ortak modal (UI-01 §3.6). Altinda ModalUIManager.TryOpenModal/Release, EscapeRouter ve GamePause sozlesmeleri TempoScreen
/// uzerinden aynen kullanilir. Kritikte varsayilan odak Vazgec'tir. Hikaye karari iki asamalidir (CommitGuard): secenek
/// yalniz adaydir; karar AYRI "Onayla" dugmesiyle verilir (UI-03: ayni secenege istemsiz cift tiklama onay sayilmaz).
/// Esc tuketilir ama karari kapatmaz. Callback tek sefer calisir.
/// </summary>
public sealed class TempoModal : TempoScreen
{
    public sealed class Spec
    {
        public ModalKind kind;
        public string title;
        public string body;
        public string confirm = "Onayla";
        public string cancel = "Vazgeç";
        /// <summary>Maliyet: (etiket, deger) satirlari, orn. ("Mevcut altın","500").</summary>
        public List<(string label, string value)> rows = new List<(string, string)>();
        /// <summary>Engel: eksik kaynak satiri (kizil).</summary>
        public string missing;
        /// <summary>Hikaye karari: iki secenek (kimlik, metin, ton).</summary>
        public (string id, string text, FrameTone tone) optionA, optionB;
        public Action<string> onConfirm;
        public Action onCancel;
    }

    private Spec spec;
    private Button confirmButton, cancelButton;
    private readonly CommitGuard guard = new CommitGuard();
    private TempoSelectableVisual optA, optB;
    private Button commitButton;
    private TextMeshProUGUI hint;
    private bool resolved;

    protected override string ModalId => "TempoModal";
    protected override bool PausesGame => true;
    protected override EscapeMode Escape => spec != null && spec.kind == ModalKind.StoryDecision ? EscapeMode.Block : EscapeMode.Close;
    protected override GameObject FirstFocus
    {
        get
        {
            if (spec == null) return null;
            if (spec.kind == ModalKind.Critical || spec.kind == ModalKind.Blocked) return cancelButton != null ? cancelButton.gameObject : null;
            if (spec.kind == ModalKind.StoryDecision) return optA != null ? optA.gameObject : null; // odak adayda, onayda degil
            return confirmButton != null ? confirmButton.gameObject : null;
        }
    }

    /// <summary>Karartmali modal kurar ve acar. Modal kilidi baskasindaysa null.</summary>
    public static TempoModal Show(Spec spec, Camera cam = null)
    {
        TempoCanvasFactory.EnsureEventSystem();
        var canvas = TempoCanvasFactory.Create("TempoModal", UILayers.Modal, null, cam);
        var dim = TempoCanvasFactory.Image(canvas.transform, "Dim", null, TempoUITheme.WithAlpha(TempoUITheme.Black, 0.72f));
        dim.raycastTarget = true;
        TempoCanvasFactory.Stretch(dim.rectTransform);
        var modal = canvas.gameObject.AddComponent<TempoModal>();
        modal.spec = spec;
        RectTransform panel = modal.BuildPanel(canvas.transform);
        TempoCanvasFactory.Anchor(panel, new Vector2(0.5f, 0.5f), Vector2.zero, panel.sizeDelta);
        if (!modal.Open()) { Destroy(canvas.gameObject); return null; }
        return modal;
    }

    /// <summary>Galeri onizlemesi: paneli acmadan (kilit, duraklatma, Esc yok) kurar.</summary>
    public static RectTransform Preview(Transform parent, Spec spec)
    {
        var holder = TempoCanvasFactory.Rect("ModalPreview " + spec.kind, parent);
        var modal = holder.gameObject.AddComponent<TempoModal>();
        modal.spec = spec;
        modal.enabled = false;
        RectTransform panel = modal.BuildPanel(holder);
        holder.sizeDelta = panel.sizeDelta;
        TempoCanvasFactory.Stretch(panel);
        return holder;
    }

    private RectTransform BuildPanel(Transform parent)
    {
        bool story = spec.kind == ModalKind.StoryDecision;
        FrameStyle style = spec.kind == ModalKind.Critical ? FrameStyle.Critical : story ? FrameStyle.Narrative : spec.kind == ModalKind.Blocked ? FrameStyle.Sub : FrameStyle.Narrative;
        var frame = TempoFrame.Create(parent, "ModalPanel", style, FrameTone.Default, true);
        var rt = (RectTransform)frame.transform;
        float w = story ? 900f : 560f;
        float h = story ? 318f : spec.kind == ModalKind.Cost ? 250f : 210f;
        rt.sizeDelta = new Vector2(w, h);

        float x0 = story ? 40f : 120f;
        if (!story)
        {
            UIGlyphs.Kind g = spec.kind == ModalKind.Critical ? UIGlyphs.Kind.Warning : spec.kind == ModalKind.Blocked ? UIGlyphs.Kind.Lock
                : spec.kind == ModalKind.Cost ? UIGlyphs.Kind.Diamond : UIGlyphs.Kind.Info;
            Color gc = spec.kind == ModalKind.Critical ? TempoUITheme.Crimson : spec.kind == ModalKind.Blocked ? TempoUITheme.TextMuted : TempoUITheme.GoldBright;
            var slot = TempoFrame.Create(rt, "IconFrame", FrameStyle.Compact, FrameTone.Default, false);
            TempoCanvasFactory.Place((RectTransform)slot.transform, 28f, 34f, 72f, 72f);
            var icon = TempoCanvasFactory.Image(slot.transform, "Icon", UIGlyphs.Get(g), gc);
            TempoCanvasFactory.Stretch(icon.rectTransform, 18f);
        }

        var title = TempoCanvasFactory.Text(rt, spec.title, TempoUITheme.FontRole.Title, story ? 40f : 28f, TempoUITheme.Ivory,
            story ? TextAlignmentOptions.Center : TextAlignmentOptions.Left, "Title");
        TempoCanvasFactory.Place(title.rectTransform, x0, story ? 22f : 26f, w - x0 - 30f, story ? 50f : 36f);

        var body = TempoCanvasFactory.Text(rt, spec.body, TempoUITheme.FontRole.Text, UITokens.TypeHelper, TempoUITheme.TextMuted,
            story ? TextAlignmentOptions.Center : TextAlignmentOptions.TopLeft, "Body");
        body.textWrappingMode = TextWrappingModes.Normal;
        body.fontStyle = FontStyles.Italic;
        TempoCanvasFactory.Place(body.rectTransform, x0, story ? 78f : 66f, w - x0 - 30f, 48f);

        float y = spec.kind == ModalKind.Cost ? 112f : 118f;
        if (spec.kind == ModalKind.Cost)
        {
            for (int i = 0; i < spec.rows.Count; i++)
            {
                var l = TempoCanvasFactory.Text(rt, spec.rows[i].label, TempoUITheme.FontRole.Text, UITokens.TypeFootnote + 1f, TempoUITheme.TextMuted, TextAlignmentOptions.Left, "RowL");
                TempoCanvasFactory.Place(l.rectTransform, x0, 108f + i * 24f, 220f, 22f);
                var v = TempoCanvasFactory.Text(rt, spec.rows[i].value, TempoUITheme.FontRole.Text, UITokens.TypeFootnote + 1f, TempoUITheme.GoldBright, TextAlignmentOptions.Right, "RowV");
                TempoCanvasFactory.Place(v.rectTransform, w - 170f, 108f + i * 24f, 140f, 22f);
            }
            y = 112f + spec.rows.Count * 24f;
        }
        if (spec.kind == ModalKind.Blocked && !string.IsNullOrEmpty(spec.missing))
        {
            var m = TempoCanvasFactory.Text(rt, spec.missing, TempoUITheme.FontRole.Text, UITokens.TypeHelper, TempoUITheme.Crimson, TextAlignmentOptions.Left, "Missing");
            TempoCanvasFactory.Place(m.rectTransform, x0, 112f, w - x0 - 30f, 26f);
        }

        if (story)
        {
            var a = TempoWidgets.Button(rt, spec.optionA.text, ButtonKind.Secondary, () => Pick(spec.optionA.id), 330f, 64f);
            TempoCanvasFactory.Place((RectTransform)a.transform, w * 0.5f - 360f, 140f, 330f, 64f);
            optA = a.GetComponent<TempoSelectableVisual>();
            optA.Frame.SetStateLayers(0, 0, 0, 0, TempoUITheme.Cyan, TempoUITheme.WithAlpha(TempoUITheme.Cyan, 0.7f));
            var b = TempoWidgets.Button(rt, spec.optionB.text, ButtonKind.Critical, () => Pick(spec.optionB.id), 330f, 64f);
            TempoCanvasFactory.Place((RectTransform)b.transform, w * 0.5f + 30f, 140f, 330f, 64f);
            optB = b.GetComponent<TempoSelectableVisual>();
            optA.Label.fontSize = optB.Label.fontSize = 26f;
            hint = TempoCanvasFactory.Text(rt, "Bir yarıyı işaretle; kararı ayrı Onayla düğmesi verir.", TempoUITheme.FontRole.Text,
                UITokens.TypeFootnote, TempoUITheme.TextDim, TextAlignmentOptions.Center, "Hint");
            TempoCanvasFactory.Place(hint.rectTransform, 40f, 214f, w - 80f, 24f);
            commitButton = TempoWidgets.Button(rt, spec.confirm, ButtonKind.Primary, Commit, 220f, 48f);
            TempoCanvasFactory.Place((RectTransform)commitButton.transform, w * 0.5f - 110f, 250f, 220f, 48f);
            commitButton.interactable = false;
            return rt;
        }

        float by = h - 70f;
        bool single = spec.kind == ModalKind.Blocked;
        cancelButton = TempoWidgets.Button(rt, single ? "Kapat" : spec.cancel, ButtonKind.Secondary, Cancel, 180f, 46f);
        TempoCanvasFactory.Place((RectTransform)cancelButton.transform, single ? w * 0.5f - 90f : w * 0.5f - 200f, by, 180f, 46f);
        if (!single)
        {
            ButtonKind k = spec.kind == ModalKind.Critical ? ButtonKind.Critical : ButtonKind.Primary;
            confirmButton = TempoWidgets.Button(rt, spec.confirm, k, () => Resolve(spec.kind.ToString()), 200f, 46f);
            TempoCanvasFactory.Place((RectTransform)confirmButton.transform, w * 0.5f + 20f, by, 200f, 46f);
            // Kritikte guvenli varsayilan: Vazgec altin (Birincil) gorunur, eylem kizil.
            if (spec.kind == ModalKind.Critical)
                cancelButton.GetComponent<TempoSelectableVisual>().Frame.SetStateLayers(0, 0, 0, 0, TempoUITheme.Gold, TempoUITheme.WithAlpha(TempoUITheme.Gold, 0.5f));
        }
        return rt;
    }

    /// <summary>Secenek yalniz aday yapar; ayni secenege tekrar tiklamak (cift tik dahil) karar vermez.</summary>
    private void Pick(string id)
    {
        if (resolved) return;
        guard.Choose(id, UITween.Now);
        optA.Selected = guard.Candidate == spec.optionA.id;
        optB.Selected = guard.Candidate == spec.optionB.id;
        if (commitButton != null) commitButton.interactable = guard.Candidate != null;
        if (hint != null) hint.text = "Onayla ile kararı ver. Bu seçim geri alınamaz.";
    }

    /// <summary>Ayri onay: aday varsa ve en kisa aralik gectiyse tek sefer karar verir.</summary>
    private void Commit()
    {
        if (resolved || guard.Candidate == null) return;
        string id = guard.Candidate;
        if (guard.Confirm(id, UITween.Now)) Resolve(id);
    }

    private void Resolve(string id)
    {
        if (resolved) return;
        resolved = true;
        Action<string> cb = spec.onConfirm;
        spec.onConfirm = null;
        spec.onCancel = null;
        if (IsOpen) Close();
        cb?.Invoke(id);
        DestroyRoot();
    }

    private void Cancel()
    {
        if (resolved) return;
        resolved = true;
        Action cb = spec.onCancel;
        spec.onConfirm = null;
        spec.onCancel = null;
        if (IsOpen) Close();
        cb?.Invoke();
        DestroyRoot();
    }

    public override void RequestClose()
    {
        if (spec != null && spec.kind == ModalKind.StoryDecision) return; // karar Esc ile kapanmaz
        Cancel();
    }

    private void DestroyRoot()
    {
        if (enabled && GetComponent<Canvas>() != null) Destroy(gameObject);
    }
}
