using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Captures the running session into a <see cref="SaveGame"/>, rebuilds a loaded one, and autosaves
/// (every minute, when leaving to the menu, on restart and on quit).
/// Created automatically by <see cref="WaveManager"/>.
/// </summary>
public class SaveManager : MonoBehaviour
{
    public static SaveManager Instance { get; private set; }

    public float AutosaveSeconds = 60f;

    private static SaveGame _pending;

    /// <summary>True from choosing a save until its network has been rebuilt.</summary>
    public static bool IsLoading => _pending != null;

    private static GameMode Mode => CampaignManager.Instance != null ? CampaignManager.Instance.CurrentMode : GameMode.Survival;

    private float _autosaveTimer;

    /// <summary>When the game last saved itself (unscaled time), so the HUD can say so.</summary>
    public float LastAutosaveAt { get; private set; } = float.NegativeInfinity;

    private bool _ownsAutosave; // the autosave file belongs to this run, not to an earlier one

    /// <summary>Whether there is a session worth saving right now.</summary>
    public bool CanSave =>
        SaveSystem.Supports(Mode) && !IsLoading && BaseNode.AllNodes.Count > 0 &&
        NetworkTelemetry.Instance != null && !NetworkTelemetry.Instance.IsGameOver;

    private void Awake()
    {
        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private IEnumerator Start()
    {
        if (!IsLoading) yield break;
        yield return null; // let every other manager finish its own Start first

        SaveGame save = _pending;
        try
        {
            Restore(save);
        }
        finally
        {
            _pending = null;
        }
    }

    private void Update()
    {
        // Not while a menu is open: the autosave must not change under the list of saved games.
        if (HUDManager.Instance != null && HUDManager.Instance.IsModalOpen) return;

        _autosaveTimer += Time.unscaledDeltaTime;
        if (_autosaveTimer >= AutosaveSeconds) Autosave();
    }

    private void OnApplicationQuit() => Autosave();

    // ─── Saving ──────────────────────────────────────

    public bool Save(int slot) => CanSave && SaveSystem.Write(Capture(), slot);

    public void Autosave()
    {
        _autosaveTimer = 0f;
        if (!Save(SaveSystem.AutoSlot)) return;
        _ownsAutosave = true;
        LastAutosaveAt = Time.unscaledTime;
    }

    /// <summary>A lost run can't be continued. Manual saves are kept.</summary>
    public void OnGameOver()
    {
        if (!_ownsAutosave) return;
        SaveSystem.Delete(Mode, SaveSystem.AutoSlot);
        _ownsAutosave = false;
    }

    private static SaveGame Capture()
    {
        var ids = new Dictionary<BaseNode, int>();
        foreach (var n in BaseNode.AllNodes) ids[n] = ids.Count;

        var save = new SaveGame
        {
            Version = SaveGame.CurrentVersion,
            Mode = Mode,
            SavedAtUtc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture),
            Telemetry = NetworkTelemetry.Instance.CaptureState()
        };
        foreach (var n in BaseNode.AllNodes) save.Nodes.Add(n.CaptureState(ids));

        // Auto-scaled copies remember which node they belong to.
        foreach (var n in BaseNode.AllNodes)
        {
            if (!n.TryGetComponent<AutoScaler>(out var scaler)) continue;
            foreach (var replica in scaler.Replicas)
                if (replica != null && ids.TryGetValue(replica, out int r)) save.Nodes[r].ReplicaOf = ids[n];
        }

        if (WaveManager.Instance != null) save.Wave = WaveManager.Instance.CaptureState();
        if (Mode == GameMode.Sandbox) save.Sandbox = SandboxRules.Current;
        if (IncidentManager.Instance != null) save.Incidents = IncidentManager.Instance.CaptureState(ids);
        return save;
    }

    // ─── Loading ─────────────────────────────────────

    /// <summary>Opens the game scene and rebuilds the saved session in it.</summary>
    public static void Load(SaveGame save)
    {
        _pending = save;
        CampaignManager cm = CampaignManager.Instance;
        if (cm == null) SceneLoader.Load(CampaignManager.GameSceneName, "Loading...");
        else if (save.Mode == GameMode.Sandbox)
        {
            cm.StartSandboxMode();
            save.Sandbox.Validate();
            SandboxRules.Current = save.Sandbox; // before the scene's managers read them
        }
        else cm.StartSurvivalMode();
    }

    private static void Restore(SaveGame save)
    {
        NodePlacementManager placement = NodePlacementManager.Instance;
        var nodes = new List<BaseNode>();
        foreach (NodeState s in save.Nodes)
        {
            GameObject obj = placement.SpawnNode(s.Service, s.Position);
            BaseNode node = obj != null ? obj.GetComponent<BaseNode>() : null;
            if (node != null) node.RestoreState(s);
            else Debug.LogWarning($"[SAVE] Skipped a node of unknown type {s.Service}.");
            nodes.Add(node); // keeps the numbering intact
        }

        // Cables start at the surface of the new nodes, which physics hasn't seen yet.
        Physics.SyncTransforms();
        for (int i = 0; i < nodes.Count; i++)
        {
            if (nodes[i] == null) continue;
            foreach (int o in save.Nodes[i].Outputs) nodes[i].ConnectTo(Get(nodes, o));

            BaseNode primary = Get(nodes, save.Nodes[i].ReplicaOf);
            if (primary != null && primary.TryGetComponent<AutoScaler>(out var scaler)) scaler.AdoptReplica(nodes[i]);
        }

        NetworkTelemetry.Instance.RestoreState(save.Telemetry);
        IncidentManager.Instance?.RestoreState(save.Incidents, i => Get(nodes, i));
        WaveManager.Instance?.RestoreState(save.Wave); // last: sets the generators' traffic, including active spikes

        if (Camera.main != null && Camera.main.TryGetComponent<CameraController>(out var cam)) cam.ZoomToFit();
        NetworkTelemetry.Instance.SetPaused(true);
        HUDManager.Instance?.NotifyTopologyChanged();
        HUDManager.Instance?.ShowAlert($"Game loaded and paused. Press {GameKeys.Label(GameAction.Pause)} to continue.", AlertType.Success);
        Debug.Log($"[SAVE] Restored {nodes.Count} nodes ({SaveSystem.Describe(save)}).");
    }

    private static BaseNode Get(List<BaseNode> nodes, int index) => index >= 0 && index < nodes.Count ? nodes[index] : null;
}
