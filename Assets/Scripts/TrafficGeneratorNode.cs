using UnityEngine;

/// <summary>
/// Public ingress: simulated clients generating a weighted mix of request types.
/// Weights are normalised, so they do not need to sum to exactly 1.
/// Traffic only flows once the preparation phase is over (see <see cref="WaveManager"/>).
/// </summary>
public class TrafficGeneratorNode : BaseNode
{
    protected override string DefaultNodeName => "Traffic Generator";
    protected override Color DefaultNodeColor => new Color(0.98f, 0.80f, 0.08f);

    protected override float DefaultPurchaseCost => 0f;
    protected override float DefaultBaseUpkeep => 0f;

    public override NodeCategory Category => NodeCategory.Ingress;
    public override string Description => "Internet clients. Emits a mix of request types — wire it to a Firewall, Gateway or Load Balancer.";

    // Nothing may be routed into a traffic source.
    public override bool Accepts(RequestType type) => false;

    public override bool CanFail => false; // the internet doesn't go down

    public float RequestsPerSecond = 1f;

    [Header("Traffic Mix (relative weights)")]
    [Range(0f, 1f)] public float StaticChance    = 0.28f;
    [Range(0f, 1f)] public float ReadChance      = 0.22f;
    [Range(0f, 1f)] public float WriteChance     = 0.12f;
    [Range(0f, 1f)] public float UploadChance    = 0.06f;
    [Range(0f, 1f)] public float SearchChance    = 0.08f;
    [Range(0f, 1f)] public float MaliciousChance = 0.18f;
    [Range(0f, 1f)] public float InferenceChance = 0.06f;

    /// <summary>Relative weights of the attack types, in the order of AttackType.</summary>
    [HideInInspector] public int[] AttackMix = AttackTypeInfo.DefaultMix;

    /// <summary>The part of MaliciousChance that comes from DDoS bursts: always bot floods.</summary>
    [HideInInspector] public float FloodSurge = 0f;

    public float TotalWeight =>
        StaticChance + ReadChance + WriteChance + UploadChance + SearchChance + MaliciousChance + InferenceChance;

    private float _spawnTimer;

    public bool IsEmitting => WaveManager.Instance == null || WaveManager.Instance.TrafficEnabled;

    protected override void Update()
    {
        base.Update();

        if (!IsEmitting || RequestsPerSecond <= 0f) return;

        float interval = 1f / RequestsPerSecond;
        // The old wait can be longer than the new interval: don't make up for it with a burst.
        _spawnTimer = Mathf.Min(_spawnTimer, interval) + Time.deltaTime;
        int guard = 0;
        while (_spawnTimer >= interval && guard++ < 32)
        {
            _spawnTimer -= interval;
            GenerateTraffic();
        }
    }

    protected override string GetLabelStatusText() =>
        IsEmitting ? $"{RequestsPerSecond:F1} req/s" : "STANDBY";

    protected override float GetLabelFill() =>
        IsEmitting ? Mathf.Clamp01(RequestsPerSecond / 10f) : 0f;

    private void GenerateTraffic()
    {
        RequestType type = RollRequestType();
        NetworkRequest req = new NetworkRequest(type);
        if (type == RequestType.Malicious) req.Attack = RollAttackType();
        NetworkTelemetry.Instance?.RegisterRequestSpawned();
        ForwardRequest(req);
    }

    /// <summary>Copies a traffic profile (used by campaign levels and the sandbox).</summary>
    public void ApplyProfile(float rps, float stat, float read, float write, float upload, float search, float malicious, float inference)
    {
        RequestsPerSecond = rps;
        StaticChance = stat;
        ReadChance = read;
        WriteChance = write;
        UploadChance = upload;
        SearchChance = search;
        MaliciousChance = malicious;
        InferenceChance = inference;
    }

    private AttackType RollAttackType() =>
        Random.value * MaliciousChance < FloodSurge ? AttackType.Flood : AttackTypeInfo.Roll(AttackMix);

    private RequestType RollRequestType()
    {
        float total = TotalWeight;
        if (total <= 0f) return RequestType.Static;

        float roll = Random.value * total;
        if ((roll -= StaticChance) < 0f) return RequestType.Static;
        if ((roll -= ReadChance) < 0f) return RequestType.Read;
        if ((roll -= WriteChance) < 0f) return RequestType.Write;
        if ((roll -= UploadChance) < 0f) return RequestType.Upload;
        if ((roll -= SearchChance) < 0f) return RequestType.Search;
        if ((roll -= MaliciousChance) < 0f) return RequestType.Malicious;
        return RequestType.Inference;
    }
}
