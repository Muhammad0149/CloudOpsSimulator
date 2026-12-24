using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The list of saved games for one mode: the autosave and the manual slots, each with its details and
/// SAVE / LOAD / DELETE buttons. Used by the main menu (load only) and the in-game save screen.
/// </summary>
public class SaveListView
{
    private static readonly Color SaveColor = UIFactory.ButtonPrimary;
    private static readonly Color LoadColor = UIFactory.ButtonSelected;
    private static readonly Color DeleteColor = new Color(0.30f, 0.10f, 0.14f, 1f);

    private readonly RectTransform _rows;
    private readonly TextMeshProUGUI _status;
    private readonly GameMode _mode;
    private readonly bool _inGame;

    /// <param name="inGame">Offer SAVE, and ask before loading (the current game would be lost).</param>
    public SaveListView(Transform parent, GameMode mode, bool inGame)
    {
        _mode = mode;
        _inGame = inGame;

        _rows = UIFactory.CreateRect("SaveRows", parent);
        VerticalLayoutGroup v = _rows.gameObject.AddComponent<VerticalLayoutGroup>();
        v.spacing = 10f;
        v.childControlWidth = true;
        v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;

        _status = UIFactory.CreateText(parent, "SaveStatus", "", 14f, TextAlignmentOptions.Center);
        _status.gameObject.AddComponent<LayoutElement>().preferredHeight = 20f;
        Refresh();
    }

    public void Refresh(string status = "")
    {
        _status.text = status;
        for (int i = _rows.childCount - 1; i >= 0; i--)
        {
            GameObject old = _rows.GetChild(i).gameObject;
            old.SetActive(false); // Destroy waits until the end of the frame; the layout shouldn't
            UnityEngine.Object.Destroy(old);
        }
        for (int slot = SaveSystem.AutoSlot; slot <= SaveSystem.ManualSlots; slot++) CreateRow(slot);
    }

    private void CreateRow(int slot)
    {
        SaveGame save = SaveSystem.Read(_mode, slot, out string problem);
        bool auto = slot == SaveSystem.AutoSlot;

        Image row = UIFactory.CreatePanel(_rows, $"Slot_{slot}", save != null ? UIFactory.PanelRaised : UIFactory.PanelInset);
        row.gameObject.AddComponent<LayoutElement>().preferredHeight = 70f;
        HorizontalLayoutGroup h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.padding = new RectOffset(20, 14, 12, 12);
        h.spacing = 8f;
        h.childAlignment = TextAnchor.MiddleLeft;
        h.childControlWidth = true;
        h.childControlHeight = true;
        h.childForceExpandWidth = false;
        h.childForceExpandHeight = true;

        string title = auto ? "AUTOSAVE" : $"SLOT {slot}";
        string details = save != null ? SaveSystem.Describe(save) : problem ?? "Empty";
        string hex = save != null ? UIFactory.HexText : problem != null ? UIFactory.HexBad : UIFactory.HexDim;
        string date = save != null ? $"   <color={UIFactory.HexDim}>{SaveSystem.DescribeDate(save)}</color>" : "";
        TextMeshProUGUI text = UIFactory.CreateText(row.transform, "Text",
            $"<size=85%><color={UIFactory.HexAccent}><b>{title}</b></color>{date}</size>\n<color={hex}>{details}</color>",
            15f, TextAlignmentOptions.MidlineLeft);
        text.lineSpacing = 8f;
        UIFactory.EqualColumn(text); // takes the space the buttons leave

        bool used = save != null || problem != null;
        if (_inGame && !auto) AddButton(row.transform, used ? "OVERWRITE" : "SAVE", SaveColor, 116f, () =>
        {
            if (used) Ask($"Overwrite slot {slot}?", $"{details}\nis replaced by the current game. This can't be undone.", "OVERWRITE", () => Save(slot));
            else Save(slot);
        });
        if (save != null) AddButton(row.transform, "LOAD", LoadColor, 96f, () =>
        {
            if (_inGame) Ask($"Load {(auto ? "the autosave" : $"slot {slot}")}?", "The current game ends. Anything since its last save is lost.", "LOAD", () => Load(slot));
            else Load(slot);
        });
        if (used) AddButton(row.transform, "DELETE", DeleteColor, 96f, () =>
            Ask($"Delete {(auto ? "the autosave" : $"slot {slot}")}?", $"{details}\nThis can't be undone.", "DELETE", () => Delete(slot)));
    }

    private static void AddButton(Transform row, string label, Color color, float width, UnityEngine.Events.UnityAction action)
    {
        Button button = UIFactory.CreateButton(row, label, label, color, action, 14f);
        button.gameObject.AddComponent<LayoutElement>().preferredWidth = width;
    }

    /// <summary>Asks before something is lost, naming the save it is about.</summary>
    private void Ask(string title, string body, string confirm, Action action) => ConfirmDialog.Show(_rows, title, body, confirm, action);

    private void Save(int slot)
    {
        SaveManager manager = SaveManager.Instance;
        if (manager == null || !manager.CanSave)
            Refresh($"<color={UIFactory.HexWarn}>Place at least one node before saving.</color>");
        else
            Refresh(manager.Save(slot)
                ? $"<color={UIFactory.HexGood}>Saved to slot {slot}.</color>"
                : $"<color={UIFactory.HexBad}>The game could not be saved. Check that the disk isn't full.</color>");
    }

    private void Load(int slot)
    {
        SaveGame save = SaveSystem.Read(_mode, slot, out _);
        if (save != null) SaveManager.Load(save);
        else Refresh($"<color={UIFactory.HexBad}>That save can't be loaded any more.</color>");
    }

    private void Delete(int slot)
    {
        Refresh(SaveSystem.Delete(_mode, slot) ? "Deleted." : $"<color={UIFactory.HexBad}>That file could not be deleted.</color>");
    }
}
