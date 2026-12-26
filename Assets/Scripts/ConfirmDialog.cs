using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The one question box of the game, used before anything that can't be taken back. It says what will
/// be lost, names the action on the button instead of "Yes", and starts on the safe answer.
/// </summary>
public class ConfirmDialog : MonoBehaviour
{
    private static readonly Color Neutral = new Color(0.12f, 0.16f, 0.26f);
    private static readonly Color Positive = UIFactory.ButtonPrimary;
    private static readonly Color Danger = new Color(0.45f, 0.11f, 0.16f);

    private static ConfirmDialog _current;
    private Action _onCancel;

    public static ConfirmDialog Current => _current != null ? _current : null;
    public static bool IsOpen => _current != null;

    /// <summary>The explanation under the title; may be changed while the question is open.</summary>
    public TextMeshProUGUI Body { get; private set; }

    /// <param name="owner">Anything on the canvas the question belongs to.</param>
    /// <param name="danger">Marks an answer that destroys something in red.</param>
    public static ConfirmDialog Show(Component owner, string title, string body, string confirmLabel, Action onConfirm,
                                     string cancelLabel = "CANCEL", Action onCancel = null, bool danger = true)
    {
        Close();
        Canvas canvas = owner.GetComponentInParent<Canvas>(true).rootCanvas;
        Image backdrop = UIFactory.CreatePanel(canvas.transform, "ConfirmDialog", UIFactory.Backdrop, false, true);
        UIFactory.Fill(backdrop.rectTransform);

        ConfirmDialog dialog = backdrop.gameObject.AddComponent<ConfirmDialog>();
        dialog._onCancel = onCancel;
        _current = dialog;

        Image card = UIFactory.CreatePanel(backdrop.transform, "Card", new Color(UIFactory.PanelRaised.r, UIFactory.PanelRaised.g, UIFactory.PanelRaised.b, 1f));
        Color edge = danger ? UIFactory.Amber : UIFactory.Accent;
        UIFactory.AddOutline(card, new Color(edge.r, edge.g, edge.b, 0.7f), 1.5f);
        UIFactory.Place(card.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(620f, 100f));
        VerticalLayoutGroup v = card.gameObject.AddComponent<VerticalLayoutGroup>();
        v.padding = new RectOffset(36, 36, 30, 30);
        v.spacing = 16f;
        v.childControlWidth = true;
        v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;
        card.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        UIFactory.CreateText(card.transform, "Title", $"<b>{title}</b>", 26f, TextAlignmentOptions.Center);
        dialog.Body = UIFactory.CreateText(card.transform, "Body", body, 17f, TextAlignmentOptions.Center, UIFactory.TextMuted);
        dialog.Body.lineSpacing = 8f;

        RectTransform row = UIFactory.CreateRow(card.transform, "Buttons", 52f, 12f);
        Button cancel = UIFactory.CreateButton(row, "Cancel", cancelLabel, Neutral, dialog.Cancel, 17f);
        cancel.gameObject.AddComponent<DefaultFocus>();
        Button confirm = UIFactory.CreateButton(row, "Confirm", confirmLabel, danger ? Danger : Positive, () =>
        {
            Close();
            onConfirm?.Invoke();
        }, 17f);
        UIFactory.EqualColumn(cancel);
        UIFactory.EqualColumn(confirm);
        return dialog;
    }

    /// <summary>The safe answer: closes the question without doing anything.</summary>
    public void Cancel()
    {
        SoundManager.Play(Sound.UiBack);
        Close();
        _onCancel?.Invoke();
    }

    /// <summary>Removes the question without an answer.</summary>
    public static void Close()
    {
        if (_current == null) return;
        _current.gameObject.SetActive(false); // Destroy waits until the end of the frame
        Destroy(_current.gameObject);
        _current = null;
    }
}
