using UnityEngine;
using UnityEngine.InputSystem;

public class CameraController : MonoBehaviour
{
    [Header("Movement")]
    public float PanSpeed = 65f;
    public float SprintMultiplier = 2.0f;
    public Vector2 PanLimit = new Vector2(100f, 100f);

    [Header("Zoom")]
    public float ScrollSpeed = 4.5f;
    public float MinY = 6f;
    public float MaxY = 60f;

    [Header("Smoothing")]
    public float Smoothing = 12f;

    private Vector3 _targetPosition;

    private void Start()
    {
        _targetPosition = transform.position;
    }

    private void Update()
    {
        if (NetworkTelemetry.Instance != null && NetworkTelemetry.Instance.IsGameOver) return;

        // Modal dialogs (pause, help, briefing) own the keyboard and mouse wheel.
        bool blocked = HUDManager.Instance != null && HUDManager.Instance.IsInputBlocked;
        if (blocked)
        {
            transform.position = Vector3.Lerp(transform.position, _targetPosition, Time.unscaledDeltaTime * Smoothing);
            return;
        }

        Vector3 pos = _targetPosition;

        // Calculate screen-relative planar directions so the pan keys always move relative to the view
        Vector3 camForward = transform.forward;
        camForward.y = 0f;
        camForward.Normalize();

        Vector3 camRight = transform.right;
        camRight.y = 0f;
        camRight.Normalize();

        Vector3 moveDir = Vector3.zero;

        float currentSpeed = PanSpeed;

        if (!GameKeys.CtrlHeld)
        {
            if (GameKeys.Held(GameAction.Modifier))
                currentSpeed *= SprintMultiplier;

            if (GameKeys.Held(GameAction.PanUp))
                moveDir += camForward;
            if (GameKeys.Held(GameAction.PanDown))
                moveDir -= camForward;
            if (GameKeys.Held(GameAction.PanRight))
                moveDir += camRight;
            if (GameKeys.Held(GameAction.PanLeft))
                moveDir -= camRight;

            // Zoom-to-fit: frame all nodes
            if (GameKeys.Down(GameAction.FitView))
                ZoomToFit();

            // Speed controls
            if (GameKeys.Down(GameAction.Pause))
                NetworkTelemetry.Instance?.TogglePause();
            if (GameKeys.Down(GameAction.SpeedUp))
                NetworkTelemetry.Instance?.CycleSpeedUp();
            if (GameKeys.Down(GameAction.SpeedDown))
                NetworkTelemetry.Instance?.CycleSpeedDown();
        }

        if (moveDir.sqrMagnitude > 0.001f)
        {
            // Unscaled: the camera must keep working while the simulation is paused or at 3x.
            pos += moveDir.normalized * (currentSpeed * Time.unscaledDeltaTime);
        }

        Mouse mouse = Mouse.current;
        bool overUI = UnityEngine.EventSystems.EventSystem.current != null &&
                      UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject();
        if (mouse != null && !overUI)
        {
            float rawScroll = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(rawScroll) > 0.01f)
            {
                // Normalize: handles raw delta (+/-120) and normalized delta (+/-1)
                float scrollDelta = Mathf.Abs(rawScroll) >= 1.5f ? (rawScroll / 120f) : rawScroll;
                float zoomAmount = scrollDelta * ScrollSpeed;

                if (GameKeys.Held(GameAction.Modifier))
                {
                    zoomAmount *= SprintMultiplier;
                }

                // Dolly along camera forward vector for fast, intuitive zooming
                pos += transform.forward * zoomAmount;
            }
        }

        // Clamping limits
        pos.x = Mathf.Clamp(pos.x, -PanLimit.x, PanLimit.x);
        pos.y = Mathf.Clamp(pos.y, MinY, MaxY);
        pos.z = Mathf.Clamp(pos.z, -PanLimit.y, PanLimit.y);

        _targetPosition = pos;

        // Apply smooth movement
        transform.position = Vector3.Lerp(transform.position, _targetPosition, Time.unscaledDeltaTime * Smoothing);
    }

    // ─── Zoom to Fit ─────────────────────────────────

    /// <summary>
    /// Automatically frames all placed nodes in the viewport.
    /// </summary>
    public void ZoomToFit()
    {
        var allNodes = BaseNode.AllNodes;
        if (allNodes.Count == 0) return;

        Vector3 center = Vector3.zero;
        foreach (var node in allNodes)
            center += node.transform.position;
        center /= allNodes.Count;

        float maxDist = 0f;
        foreach (var node in allNodes)
            maxDist = Mathf.Max(maxDist, Vector3.Distance(center, node.transform.position));

        float desiredY = Mathf.Clamp(maxDist * 1.8f + 10f, MinY, MaxY);
        FocusOn(center, desiredY);
    }

    /// <summary>
    /// Smoothly moves the camera so the given ground point is centred on screen,
    /// keeping the current viewing angle. Height defaults to the current height.
    /// </summary>
    public void FocusOn(Vector3 groundPoint, float height = -1f)
    {
        float y = height > 0f ? Mathf.Clamp(height, MinY, MaxY) : _targetPosition.y;
        Vector3 fwd = transform.forward;
        if (fwd.y > -0.05f)
        {
            _targetPosition = new Vector3(groundPoint.x, y, groundPoint.z);
            return;
        }
        // Walk back along the view ray from the ground point until we reach the target height.
        float t = (y - groundPoint.y) / -fwd.y;
        Vector3 pos = new Vector3(groundPoint.x, groundPoint.y, groundPoint.z) - fwd * t;
        pos.x = Mathf.Clamp(pos.x, -PanLimit.x, PanLimit.x);
        pos.z = Mathf.Clamp(pos.z, -PanLimit.y, PanLimit.y);
        _targetPosition = pos;
    }

    // ─── Speed Control moved to NetworkTelemetry ─────────────────
}
