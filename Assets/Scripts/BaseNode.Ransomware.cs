using UnityEngine;

/// <summary>
/// Ransomware and isolation.
///  - An infected node keeps working, but every <see cref="SpreadSeconds"/> it reaches a connected node, in
///    either direction of the cable and data services first. After <see cref="LockSeconds"/> its files are
///    locked: it goes offline and only a costly restore (or a long wait) brings it back.
///  - An isolated node exchanges nothing with its neighbours: no requests, no infection.
///  - Security services can't be infected, so ransomware can't get past them.
/// The incident list, the messages and the start of an outbreak are in <see cref="IncidentManager"/>.
/// </summary>
public abstract partial class BaseNode
{
    public const float SpreadSeconds = 10f;
    public const float LockSeconds = 25f;
    private const float MinSpreadNotice = 3f;      // when the next target changes
    private const float CleanRepairSeconds = 5f;
    private const float LockedRestartSeconds = 60f;

    /// <summary>Ransomware is active on this node, but it still works.</summary>
    public bool IsInfected { get; private set; }

    /// <summary>Ransomware has locked its files: offline until restored.</summary>
    public bool IsLocked { get; private set; }

    /// <summary>Cut off from all neighbours by the player.</summary>
    public bool IsIsolated { get; private set; }

    /// <summary>Where the ransomware goes next, or null when it can't reach anything.</summary>
    public BaseNode SpreadTarget { get; private set; }
    public float SpreadIn => _spreadTimer;
    public float LocksIn => _lockTimer;

    private float _spreadTimer;
    private float _lockTimer;
    private GameObject _cage;

    public bool CanBeInfected => CanFail && Category != NodeCategory.Security && !IsFailed && !IsRepairing && !IsInfected;

    /// <summary>Isolation is offered while ransomware is around.</summary>
    public bool CanIsolate => CanFail && !IsFailed && !IsIsolated &&
        IncidentManager.Instance != null && IncidentManager.Instance.HasRansomware;

    /// <summary>What removing the ransomware adds to a repair.</summary>
    private float RansomwareRepairCost =>
        IsLocked ? PurchaseCost * 0.35f : IsInfected ? Mathf.Max(20f, PurchaseCost * 0.15f * Tier) : 0f;

    // ─── Infection ───────────────────────────────────

    /// <summary>Called by the incident when it starts.</summary>
    public void Infect()
    {
        if (!CanBeInfected) return;
        IsInfected = true;
        _spreadTimer = SpreadSeconds;
        _lockTimer = LockSeconds;
        SpreadTarget = FindSpreadTarget();
        VFXManager.Instance?.SpawnParticleBurst(transform.position, RequestTypeInfo.GetColor(RequestType.Malicious), 18, 2.5f, 0.09f);
        VFXManager.Instance?.SpawnFloatingText(transform.position, "INFECTED", UIFactory.Rose);
        HUDManager.Instance?.UpdateNodeInspector();
    }

    /// <summary>Cleaning stops the lock, but not the spreading: that takes isolation.</summary>
    private void UpdateRansomware(float dt)
    {
        if (!IsInfected || IsFailed) return;

        BaseNode target = FindSpreadTarget();
        if (target == null)
        {
            _spreadTimer = SpreadSeconds;
        }
        else
        {
            if (target != SpreadTarget) _spreadTimer = Mathf.Max(_spreadTimer, MinSpreadNotice);
            _spreadTimer -= dt;
        }
        SpreadTarget = target;
        if (target != null && _spreadTimer <= 0f)
        {
            _spreadTimer = SpreadSeconds;
            TrafficVisualizer.Instance?.SpawnPayloadVisual(this, target, RequestType.Malicious, AttackType.Malware);
            IncidentManager.Instance?.StartRansomware(target, this);
            SpreadTarget = FindSpreadTarget();
        }

        if (IsRepairing) return;
        _lockTimer -= dt;
        if (_lockTimer > 0f) return;

        IsInfected = false;
        IsLocked = true;
        SpreadTarget = null;
        NetworkTelemetry.Instance?.RegisterDataLocked(this);
        Fail("files locked by ransomware");
    }

    /// <summary>The next node within reach: data services first, otherwise in build order.</summary>
    private BaseNode FindSpreadTarget()
    {
        if (IsIsolated) return null;
        BaseNode best = null;
        for (int i = 0; i < _allNodes.Count; i++)
        {
            BaseNode n = _allNodes[i];
            if (n == null || n == this || !n.CanBeInfected || n.IsIsolated) continue;
            bool connected = (OutputNodes.Contains(n) && !CableLink.IsLinkDown(this, n)) ||
                             (n.OutputNodes.Contains(this) && !CableLink.IsLinkDown(n, this));
            if (!connected) continue;
            if (n.Category == NodeCategory.Data) return n;
            if (best == null) best = n;
        }
        return best;
    }

    private void ClearRansomware()
    {
        if (IsInfected || IsLocked) SetIsolated(false); // safe again
        IsInfected = IsLocked = false;
        SpreadTarget = null;
    }

    // ─── Isolation ───────────────────────────────────

    /// <summary>The player cuts the node off, or connects it again.</summary>
    public void ToggleIsolation()
    {
        if (IsIsolated)
        {
            SoundManager.Play(Sound.CableConnect);
            SetIsolated(false);
            VFXManager.Instance?.SpawnFloatingText(transform.position, "RECONNECTED", UIFactory.Accent);
        }
        else if (CanIsolate)
        {
            SoundManager.Play(Sound.UiClick);
            SetIsolated(true);
            IncidentManager.Instance.MarkNoticed(this);
            VFXManager.Instance?.SpawnFloatingText(transform.position, "ISOLATED", UIFactory.Accent);
        }
        HUDManager.Instance?.NotifyTopologyChanged();
    }

    public void SetIsolated(bool isolated)
    {
        if (IsIsolated == isolated) return;
        IsIsolated = isolated;
        if (isolated && _cage == null) CreateCage();
        if (_cage != null) _cage.SetActive(isolated);
        Debug.Log($"[RANSOMWARE] {NodeName} is {(isolated ? "isolated" : "connected again")}.");
        if (IsInfected) SpreadTarget = FindSpreadTarget();
    }

    /// <summary>Three rings around the node, one above the other.</summary>
    private void CreateCage()
    {
        // Not a child: the node's own scale would distort it. Update() keeps it in place.
        _cage = new GameObject($"Isolation_{NodeName}");
        _cage.transform.position = transform.position;
        const int points = 40;
        const float radius = 0.95f;
        for (int ring = 0; ring < 3; ring++)
        {
            var obj = new GameObject("Ring");
            obj.transform.SetParent(_cage.transform, false);
            LineRenderer line = obj.AddComponent<LineRenderer>();
            line.useWorldSpace = false;
            line.loop = true;
            line.positionCount = points;
            line.startWidth = line.endWidth = 0.05f;
            line.sharedMaterial = UIFactory.UnlitMaterial;
            line.startColor = line.endColor = UIFactory.Accent;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            float height = -0.4f + ring * 0.45f;
            for (int i = 0; i < points; i++)
            {
                float a = i * Mathf.PI * 2f / points;
                line.SetPosition(i, new Vector3(Mathf.Cos(a) * radius, height, Mathf.Sin(a) * radius));
            }
        }
    }

    // ─── Texts ───────────────────────────────────────

    /// <summary>What the repair button does right now.</summary>
    public string RepairVerb => IsLocked ? "RESTORE" : IsInfected ? "CLEAN" : HasMemoryLeak ? "RESTART" : "REPAIR";

    /// <summary>State for the name plate, or null when there is nothing to say.</summary>
    private string RansomwareLabel =>
        IsLocked ? "DATA LOCKED" : IsIsolated ? "ISOLATED" : IsInfected ? "INFECTED" : null;

    /// <summary>One or two lines for the inspector and tooltip, or empty.</summary>
    private string GetRansomwareText()
    {
        string text = "";
        if (IsInfected)
        {
            text = $"<color={UIFactory.HexBad}><b>Ransomware</b></color> {(IsRepairing ? "is being removed" : $"locks its data in {Mathf.Max(0f, LocksIn):F0}s")}";
            if (SpreadTarget != null) text += $", reaches {SpreadTarget.NodeName} in {Mathf.Max(0f, SpreadIn):F0}s";
        }
        if (IsIsolated)
            text += (text.Length > 0 ? "\n" : "") + $"<color={UIFactory.HexAccent}><b>Isolated:</b></color> no requests get in or out";
        return text;
    }
}
