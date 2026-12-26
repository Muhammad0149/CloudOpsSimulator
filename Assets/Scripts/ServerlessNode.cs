using System.Collections;
using UnityEngine;

/// <summary>
/// Serverless function (Lambda). Almost no idle upkeep, but each invocation costs a fee
/// and the first call after a quiet period pays a cold-start delay.
/// Behaves like a compute node otherwise.
/// </summary>
public class ServerlessNode : BaseNode
{
    protected override string DefaultNodeName => "Serverless Function";
    protected override Color DefaultNodeColor => new Color(0.64f, 0.90f, 0.21f); // Lime

    protected override float DefaultPurchaseCost => 100f;
    protected override float DefaultBaseUpkeep => 2f;

    public override NodeCategory Category => NodeCategory.Compute;
    public override string Description => "Pay-per-use compute: $2/min idle + $0.04 per call. Cold-starts after 6s idle.";

    [Header("Serverless Economics & Mechanics")]
    public float ExecutionCostPerRequest = 0.04f;
    public float ColdStartIdleThreshold = 6f;
    public float ColdStartDuration = 0.4f;

    private float _lastProcessedTime = -100f;
    private bool _isColdStarting = false;

    protected override void Awake()
    {
        base.Awake();
        if (MaxQueueCapacity == 10) MaxQueueCapacity = 30;
        if (ProcessingRatePerSecond == 2f) ProcessingRatePerSecond = 5f;
    }

    protected override void ProcessQueue()
    {
        // While the micro-VM boots, requests wait in the queue.
        if (_isColdStarting) return;
        base.ProcessQueue();
    }

    protected override void OnRequestProcessed(NetworkRequest req)
    {
        bool isCold = (Time.time - _lastProcessedTime) > ColdStartIdleThreshold;
        _lastProcessedTime = Time.time;

        if (isCold)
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
        VFXManager.Instance?.SpawnFloatingText(transform.position, "COLD START", new Color(0.64f, 0.90f, 0.21f), true);
        yield return new WaitForSeconds(ColdStartDuration);
        _isColdStarting = false;
        _lastProcessedTime = Time.time;
        FinishRequestExecution(req);
    }

    private void FinishRequestExecution(NetworkRequest req)
    {
        NetworkTelemetry.Instance?.DeductCost(ExecutionCostPerRequest, CostType.UsageFees);

        if (ValidOutputCount > 0 && TryDeliver(req, out _, out _)) return;

        if (req.Type == RequestType.Inference || req.Type == RequestType.Search)
        {
            CompleteRequest(req);
            return;
        }

        if (req.Type == RequestType.Malicious)
        {
            BreachRequest(req);
            return;
        }

        if (TryDeadLetter(req)) return;
        DropRequest(req, $"{NodeName} cannot finalize {req.Type} without downstream persistence");
    }
}
