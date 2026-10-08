using UnityEngine;

public class ComputeNode : BaseNode
{
    protected override string DefaultNodeName => "Compute Node";
    protected override Color DefaultNodeColor => Color.green;

    protected override float DefaultPurchaseCost => 200f;
    protected override float DefaultBaseUpkeep => 15f;

    protected override void OnRequestProcessed(NetworkRequest req)
    {
        if (OutputNodes.Count > 0)
        {
            ForwardRequest(req);
        }
        else if (req.Type == RequestType.Malicious)
        {
            Debug.LogWarning($"[BREACH] Malicious request {req.Id} breached {NodeName}!");
            NetworkTelemetry.Instance?.RegisterBreach();
            VFXManager.Instance?.SpawnBreachEffect(transform.position);
        }
        else if (req.Type == RequestType.Inference || req.Type == RequestType.Search)
        {
            // Compute nodes can natively solve Inference and Search CPU tasks
            Debug.Log($"[SUCCESS] Request {req.Id} ({req.Type}) processed by {NodeName}.");
            NetworkTelemetry.Instance?.RegisterSuccess(req.Type);
            float reward = RequestTypeInfo.GetReward(req.Type);
            VFXManager.Instance?.SpawnFloatingText(transform.position, $"+${reward:F0}", new Color(0.06f, 0.73f, 0.31f));
            VFXManager.Instance?.SpawnSuccessEffect(transform.position);
        }
        else
        {
            // Read, Write, Static, Upload REQUIRE a backend Database or Storage!
            Debug.LogWarning($"[DROP] {NodeName} cannot complete {req.Type} without a downstream Database or Storage!");
            NetworkTelemetry.Instance?.RegisterDrop();
            VFXManager.Instance?.SpawnDropEffect(transform.position);
        }
    }
}