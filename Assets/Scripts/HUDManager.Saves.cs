using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>The in-game save / load screen, opened from the pause menu (Survival and Sandbox).</summary>
public partial class HUDManager
{
    private GameObject _savesModal;
    private SaveListView _saveList;

    private static GameMode CurrentMode => CampaignManager.Instance != null ? CampaignManager.Instance.CurrentMode : GameMode.Survival;

    private void CreateSavesModal(Transform root)
    {
        if (!SaveSystem.Supports(CurrentMode)) return;

        RectTransform card = CreateModal(root, "SavedGames", 860f, out _savesModal);
        // It opens on top of the pause menu, which must not shine through.
        _savesModal.GetComponent<Image>().color = new Color(UIFactory.Backdrop.r, UIFactory.Backdrop.g, UIFactory.Backdrop.b, 0.97f);

        ModalText(card, "Title", "<b>SAVE / LOAD</b>", 28f);
        ModalText(card, "Sub", "The game also saves itself every minute and when you leave.", 14f, TextAlignmentOptions.Center, UIFactory.TextMuted);
        _saveList = new SaveListView(card, CurrentMode, true);

        RectTransform row = ModalButtonRow(card);
        row.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
        Button close = UIFactory.CreateButton(row, "Close", "BACK", new Color(0.08f, 0.22f, 0.40f, 1f), CloseSaves, 16f);
        close.gameObject.AddComponent<LayoutElement>().preferredWidth = 240f;
    }

    public void OpenSaves()
    {
        if (_savesModal == null || IsEndScreenShown) return;
        _saveList.Refresh();
        OpenModal(_savesModal);
    }

    private void CloseSaves() => CloseModal(_savesModal); // the pause menu underneath stays open
}
