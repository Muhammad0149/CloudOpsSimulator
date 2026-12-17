using System.Collections;
using UnityEngine;

/// <summary>
/// Serverless Function node (AWS Lambda / Google Cloud Functions).
/// Has near-zero idle upkeep ($2/min), but incurs an execution fee per processed request ($0.04).
/// Scales automatically with load, but experiences a brief cold start delay if triggered after being idle.
/// </summary>
public class ServerlessNode : BaseNode
{
    protected override string DefaultNodeName => "Serverless Function";
    protected override Color DefaultNodeColor => new Color(0.52f, 0.80f, 0.09f); // Lime Green

    protected override float DefaultPurchaseCost => 100f;
    protected override float DefaultBaseUpkeep => 2f; // Minimal idle cost

    [Header("Serverless Economics & Mechanics")]
    public float ExecutionCostPerRequest = 0.04f;
    public float ColdStartIdleThreshold = 6f; // Seconds idle before cold start occurs
    public float ColdStartDuration = 0.4f;

    private float _lastProcessedTime = -100f;
    private bool _isColdStarting = false;

    protected override void Awake()
    {
        base.Awake();
        MaxQueueCapacity = 30;
        ProcessingRatePerSecond = 5f;
    }

    protected override void OnRequestProcessed(NetworkRequest req)
    {
        bool isCold = (Time.time - _lastProcessedTime) > ColdStartIdleThreshold;
        _lastProcessedTime = Time.time;

        if (isCold && !_isColdStarting)
        {
            StartCoroutine(ExecuteWithColdStart(req));
        }
        else
        {
            FinishRequestExecution(req);
        }
    }

    private IEnumerator ExecuteWithColdStart(NetworkRequest req)
    {
        _isColdStarting = true;
        Debug.Log($"[COLD START] {NodeName} spinning up new microVM instance...");
        VFXManager.Instance?.SpawnFloatingText(transform.position, "COLD START", new Color(0.52f, 0.80f, 0.09f));
        yield return new WaitForSeconds(ColdStartDuration);
        _isColdStarting = false;
        FinishRequestExecution(req);
    }

    private void FinishRequestExecution(NetworkRequest req)
    {
        // Pay-per-invocation fee
        NetworkTelemetry.Instance?.DeductCost(ExecutionCostPerRequest);

        if (req.Type == RequestType.Malicious)
        {
            Debug.LogWarning($"[BREACH] Malicious payload {req.Id} executed inside {NodeName}!");
            NetworkTelemetry.Instance?.RegisterBreach();
            VFXManager.Instance?.SpawnBreachEffect(transform.position);
            return;
        }

        if (req.Type == RequestType.Inference || req.Type == RequestType.Search)
        {
            // Serverless can compute Inference and Search natively
            Debug.Log($"[SUCCESS] Serverless invocation {req.Id} completed at {NodeName}.");
            NetworkTelemetry.Instance?.RegisterSuccess(req.Type);
            float reward = RequestTypeInfo.GetReward(req.Type);
            VFXManager.Instance?.SpawnFloatingText(transform.position, $"+${reward:F2}", new Color(0.52f, 0.80f, 0.09f));
            VFXManager.Instance?.SpawnSuccessEffect(transform.position);
            return;
        }

        // Database/Storage requests must be forwarded downstream
        if (OutputNodes.Count > 0)
        {
            ForwardRequest(req);
        }
        else
        {
            Debug.LogWarning($"[DROP] Serverless {NodeName} cannot finalize {req.Type} without downstream persistence.");
            NetworkTelemetry.Instance?.RegisterDrop();
            VFXManager.Instance?.SpawnDropEffect(transform.position);
        }
    }
}
