using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TMPro;

public enum TutorialStepKind { Info, Place, Wire, StartTraffic, WaitServed, WaitBlocked, WaitIncidents, SelectNode, Finish }

/// <summary>One instruction in a guided tutorial.</summary>
public class TutorialStep
{
    public TutorialStepKind Kind;
    public string Title;
    public string Body;
    public int NodeIndex = -1;      // Place: which service (NodePlacementManager index)
    public Vector3 Position;        // Place: exact grid cell
    public Vector3 FromPos;         // Wire: source node cell
    public Vector3 ToPos;           // Wire: target node cell
    public int Count;               // WaitServed / WaitBlocked / WaitIncidents
    internal bool Acknowledged;     // Info / Finish
    internal bool Latched;          // one-shot conditions stay complete
    internal bool Entered;          // SelectNode: only counts selections made after the step began
}

/// <summary>
/// Real-time guided tutorial for campaign levels. Shows a step card, highlights the
/// dock slot or HUD button to use, marks the exact grid cell to build on, draws the
/// cable to create and waits for the player to do it. Steps are re-evaluated every
/// frame against the actual topology, so undoing or selling something steps back.
/// While active, the preparation countdown is held and only the instructed action is
/// allowed (with a Skip button to leave the tutorial at any time).
/// </summary>
public class TutorialManager : MonoBehaviour
{
    public static TutorialManager Instance { get; private set; }

    public bool IsActive { get; private set; }
    public int CurrentIndex { get; private set; } = -1;
    public IReadOnlyList<TutorialStep> Steps => _steps;
    public TutorialStep CurrentStep => IsActive && CurrentIndex >= 0 && CurrentIndex < _steps.Count ? _steps[CurrentIndex] : null;

    /// <summary>Traffic may only start once the tutorial reaches its "start traffic" step.</summary>
    public bool AllowStartTraffic => !IsActive || _startStepIndex < 0 || CurrentIndex >= _startStepIndex;

    private readonly List<TutorialStep> _steps = new List<TutorialStep>();
    private int _startStepIndex = -1;
    private int _levelNumber;

    private const float SnapRadius = 3f;
    private const float MatchRadius = 0.75f;

    private static readonly Color Gold = new Color(0.98f, 0.80f, 0.08f, 1f);

    // ─── UI ──────────────────────────────────────────
    private GameObject _card;
    private TextMeshProUGUI _cardHeader;
    private Image _progressFill;
    private TextMeshProUGUI _cardTitle;
    private TextMeshProUGUI _cardBody;
    private TextMeshProUGUI _cardStatus;
    private Button _nextBtn;
    private Image _uiHighlight;
    private TextMeshProUGUI _uiArrow;
    private RectTransform _highlightTarget;

    // ─── World guides ────────────────────────────────
    private GameObject _marker;
    private LineRenderer _markerRing;
    private LineRenderer _markerBeam;
    private SpriteRenderer _markerDisc;
    private TextMeshPro _markerLabel;
    private GameObject _wireGuide;
    private LineRenderer _wireLine;
    private Transform[] _wireDots;
    private Vector3 _wireFrom, _wireTo;

    // ─────────────────────────────────────────────────
    //  Catalog of scripted tutorials
    // ─────────────────────────────────────────────────

    private static string DoneKey(int levelNumber) => $"Tutorial_L{levelNumber}_Done";

    public static bool HasTutorialFor(CampaignLevel level) => level != null && BuildScript(level.LevelNumber) != null;

    public static bool IsCompletedFor(CampaignLevel level) => level != null && PlayerPrefs.GetInt(DoneKey(level.LevelNumber), 0) == 1;

    /// <summary>Starts the guided tutorial for a campaign level (if one exists).</summary>
    public static TutorialManager Begin(CampaignLevel level)
    {
        List<TutorialStep> steps = level != null ? BuildScript(level.LevelNumber) : null;
        if (steps == null || HUDManager.Instance == null || HUDManager.Instance.OverlayCanvas == null) return null;

        if (Instance != null) Instance.End(false);

        GameObject go = new GameObject("TutorialManager");
        TutorialManager tm = go.AddComponent<TutorialManager>();
        tm._levelNumber = level.LevelNumber;
        tm._steps.AddRange(steps);
        tm._startStepIndex = steps.FindIndex(s => s.Kind == TutorialStepKind.StartTraffic);
        tm.BuildUI(HUDManager.Instance.OverlayCanvas.transform);
        tm.BuildWorldGuides();
        tm.IsActive = true;
        Debug.Log($"[TUTORIAL] Started guided tutorial for level {level.LevelNumber} ({steps.Count} steps).");
        return tm;
    }

    // Helpers to lay a chain out along the camera's screen-horizontal diagonal.
    private static Vector3 Cell(float x, float z) => new Vector3(x, 0.5f, z);

    private static List<TutorialStep> BuildScript(int levelNumber)
    {
        var s = new List<TutorialStep>();
        switch (levelNumber)
        {
            case 1:
            {
                Vector3 gen = Cell(-6, 6), lb = Cell(-2, 2), cpu = Cell(2, -2), st = Cell(6, -6), cpu2 = Cell(4, 1);
                s.Add(Info("Welcome, architect!",
                    "In this mission you'll build your first cloud service. I'll show you <b>what</b> to place, <b>where</b> to place it and <b>how</b> to connect it.\n\nThe preparation timer is paused while you follow along."));
                s.Add(Place(0, gen, "This is where requests from your users come from. It's free."));
                s.Add(Place(1, lb, "A Load Balancer spreads incoming traffic across several servers so no single server is overwhelmed."));
                s.Add(Wire(gen, lb, 0, 1,
                    "Requests travel along cables in the direction you wire them.\n\n<b>Drag</b> from the Generator onto the Load Balancer — or click the Generator, then click the Load Balancer."));
                s.Add(Place(2, cpu, "Compute servers run your application code. They pass data requests on to where the data lives."));
                s.Add(Wire(lb, cpu, 1, 2, "Connect the Load Balancer to the server it should send work to."));
                s.Add(Place(5, st, "Storage (like Amazon S3) is where files live. It completes <b>Static</b> and <b>Upload</b> requests — the two kinds of traffic in this level."));
                s.Add(Wire(cpu, st, 2, 5, "Compute can't store files itself, so connect it to Storage."));
                s.Add(Info("Reading the network",
                    $"Every request type has its own shape and colour: {RequestTypeInfo.GetTag(RequestType.Static)} Static and {RequestTypeInfo.GetTag(RequestType.Upload)} Upload here. The legend top-right lists them all.\n\nThe symbols under each node show what is flowing through it, and the bar shows how full its queue is. Cables turn <color={UIFactory.HexWarn}>yellow</color> and then <color={UIFactory.HexBad}>red</color> when the node they feed is overloaded."));
                s.Add(StartTraffic());
                s.Add(WaitServed(8, "Requests are flowing!", "Each request your Storage completes earns money. Watch the budget in the top bar while <b>8 requests</b> are served."));
                s.Add(Place(2, cpu2, "One server is a single point of failure. Add a second Compute server for redundancy."));
                s.Add(Wire(lb, cpu2, 1, 2, "Connect the Load Balancer to the new server — it will now share traffic between both."));
                s.Add(Wire(cpu2, st, 2, 5, "The new server also needs somewhere to store files."));
                s.Add(Select("Inspect a node", "<b>Click any node</b> to open its inspector: live queue, throughput, upkeep and stats. You can upgrade or sell it from there (or right-click a node)."));
                s.Add(Finish("You're ready!",
                    "That's a complete, redundant architecture. Serve <b>30 requests</b> with at least <b>80% goodput</b> to finish the mission.\n\nTip: press <b>[[Help]]</b> any time for the guide, <b>[[Pause]]</b> to pause."));
                break;
            }
            case 2:
            {
                Vector3 gen = Cell(-8, 8), lb = Cell(-4, 4), cpu = Cell(0, 0), cache = Cell(4, -4), db = Cell(8, -8);
                s.Add(Info("Databases are expensive",
                    "This app mostly <color=#6189FF>■ reads</color> data, with some <color=#FF9933>♦ writes</color>. Every read that reaches the Database costs time and capacity.\n\nYou'll put a <b>Cache</b> in front of it so most reads are answered from memory."));
                s.Add(Place(0, gen, "Start with your users."));
                s.Add(Place(1, lb, "Load Balancers can't talk to Databases directly — they need servers in between."));
                s.Add(Wire(gen, lb, 0, 1, "Drag from the Generator onto the Load Balancer."));
                s.Add(Place(2, cpu, "Your application server."));
                s.Add(Wire(lb, cpu, 1, 2, "Send the traffic to the server."));
                s.Add(Place(7, cache, "A Cache answers about <b>80% of Read</b> queries instantly. Misses and Writes pass through to the Database."));
                s.Add(Wire(cpu, cache, 2, 7, "The server asks the Cache first."));
                s.Add(Place(6, db, "The Database completes Read, Write and Search queries — it's the source of truth."));
                s.Add(Wire(cache, db, 7, 6, "Anything the Cache can't answer goes to the Database."));
                s.Add(StartTraffic());
                s.Add(WaitServed(10, "Cache hits!", "Watch the <b>HIT</b> labels over the Cache — those reads never touch the Database. Serve <b>10 requests</b>."));
                s.Add(Finish("Cache-aside pattern unlocked",
                    "Serve <b>50 requests</b> with <b>85% goodput</b>. If the Database queue fills up, upgrade it or the Cache from the inspector."));
                break;
            }
            case 3:
            {
                Vector3 gen = Cell(-9, 9), fw = Cell(-6, 6), idp = Cell(-3, 3), lb = Cell(0, 0), cpu = Cell(3, -3), cache = Cell(6, -6), db = Cell(9, -9);
                s.Add(Info("Under attack",
                    "Some requests are attacks, always in <color=#F23838>red</color>:\n<color=#F23838>×</color> bot floods, <color=#F23838>▼</color> injection and <color=#F23838>□</color> password guessing.\n\nIf one reaches a server, it's a <b>breach</b>: it costs money and reputation. Stop them at the edge, before anything else."));
                s.Add(Place(0, gen, "Your users — and the attackers hiding among them."));
                s.Add(Place(3, fw, "A Firewall blocks nearly all <b>floods</b> and <b>injection</b> and lets clean traffic through. Always put security first in the chain."));
                s.Add(Wire(gen, fw, 0, 3, "All public traffic must pass through the Firewall."));
                s.Add(Place(11, idp, "The Firewall misses most <b>password guessing</b>: to it, those look like normal logins. An Identity Provider checks who is asking and stops them."));
                s.Add(Wire(fw, idp, 3, 11, "Two checks in a row: Firewall first, then identity."));
                s.Add(Place(1, lb, "Behind both checks, a Load Balancer distributes the clean traffic."));
                s.Add(Wire(idp, lb, 11, 1, "Forward the verified traffic."));
                s.Add(Place(2, cpu, "Your application server."));
                s.Add(Wire(lb, cpu, 1, 2, "Send traffic to the server."));
                s.Add(Place(7, cache, "Cache the frequent reads."));
                s.Add(Wire(cpu, cache, 2, 7, "Server → Cache."));
                s.Add(Place(6, db, "The Database stores everything else."));
                s.Add(Wire(cache, db, 7, 6, "Cache → Database."));
                s.Add(StartTraffic());
                s.Add(WaitBlocked(5, "Shields up", "Watch the Firewall flash <b>BLOCKED</b>. Block <b>5 attacks</b>."));
                s.Add(Finish("Defence in depth",
                    "Block <b>15 attacks</b> with at most <b>2 breaches</b>. Each layer stops what the other one misses. The list at the top right shows what was blocked and what got in."));
                break;
            }
            case 4:
            {
                Vector3 gen = Cell(-8, 8), lb1 = Cell(-1, 6), lb2 = Cell(-6, 1), cpu1 = Cell(4, 1), cpu2 = Cell(-1, -4), db = Cell(5, -5);
                s.Add(Info("What if it breaks?",
                    "In this mission things <b>will</b> fail: cables get cut and servers die. If a part is the only one of its kind, losing it stops everything. That is a <b>single point of failure</b>.\n\nYou'll build two of everything that matters."));
                s.Add(Place(0, gen, "Your users."));
                s.Add(Place(1, lb1, "The first Load Balancer."));
                s.Add(Wire(gen, lb1, 0, 1, "The first way in."));
                s.Add(Place(1, lb2, "A second Load Balancer. If one is unreachable, traffic takes the other."));
                s.Add(Wire(gen, lb2, 0, 1, "The second way in."));
                s.Add(Place(2, cpu1, "The first server."));
                s.Add(Wire(lb1, cpu1, 1, 2, "First Load Balancer → first server."));
                s.Add(Wire(lb2, cpu1, 1, 2, "Second Load Balancer → first server."));
                s.Add(Place(2, cpu2, "The second server. Each one can carry most of the traffic if the other dies."));
                s.Add(Wire(lb1, cpu2, 1, 2, "First Load Balancer → second server."));
                s.Add(Wire(lb2, cpu2, 1, 2, "Second Load Balancer → second server. Now any one cable or server can fail."));
                s.Add(Place(6, db, "One Database for now. Remember this one: it's the only part without a backup."));
                s.Add(Wire(cpu1, db, 2, 6, "First server → Database."));
                s.Add(Wire(cpu2, db, 2, 6, "Second server → Database."));
                s.Add(StartTraffic());
                s.Add(WaitIncidents(1, "A cable is failing",
                    "Soon a warning appears in the <b>INCIDENTS</b> list (left), with a <b>!</b> badge on the cable. Press <b>SPLICE</b> to fix it. If you act before it breaks, nothing is lost.\n\nMeanwhile the traffic takes your second route."));
                s.Add(WaitIncidents(2, "A server is about to die",
                    "Hardware failures give no warning. When it happens, press <b>REPAIR</b>, or select the server and press <b>[[Repair]]</b>.\n\nWatch the other server take over."));
                s.Add(Finish("Find the last weak spot",
                    "The <b>Database</b> still has no backup, and more failures are coming. You have the budget for a second one: place it and connect <b>both</b> servers to it.\n\nPress <b>[[Report]]</b> for the incident report. It names every single point of failure."));
                break;
            }
            case 5:
            {
                Vector3 gen = Cell(-10, 10), cdn = Cell(-6, 6), st = Cell(-1, 7), mq = Cell(-3, 1), cpu1 = Cell(3, 1), cpu2 = Cell(-2, -4), cache = Cell(4, -4), db = Cell(8, -8);
                s.Add(Info("The biggest sale of the year",
                    "Traffic will jump to several times its normal level, three times. Buying servers for the peak is expensive.\n\nInstead you'll <b>answer most requests early</b> and <b>queue the rest</b> until your servers have time."));
                s.Add(Place(0, gen, "Shoppers."));
                s.Add(Place(4, cdn, "Half of this traffic is <color=#4ADE80>● Static</color>: images and pages. A CDN answers <b>95%</b> of it at the edge."));
                s.Add(Wire(gen, cdn, 0, 4, "Everyone reaches the CDN first."));
                s.Add(Place(5, st, "Storage holds the original files for the few requests the CDN misses."));
                s.Add(Wire(cdn, st, 4, 5, "CDN misses go to Storage."));
                s.Add(Place(8, mq, "The key to this level. A Message Queue holds up to <b>100 requests</b> and gives them 15 extra seconds, so a spike becomes a short wait instead of a pile of errors."));
                s.Add(Wire(cdn, mq, 4, 8, "Everything that isn't Static waits in the queue."));
                s.Add(Place(2, cpu1, "Servers take work from the queue at their own pace."));
                s.Add(Wire(mq, cpu1, 8, 2, "Queue → first server."));
                s.Add(Place(2, cpu2, "A second worker empties the queue twice as fast."));
                s.Add(Wire(mq, cpu2, 8, 2, "Queue → second server."));
                s.Add(Place(7, cache, "Cache the reads so the Database isn't the next bottleneck."));
                s.Add(Wire(cpu1, cache, 2, 7, "First server → Cache."));
                s.Add(Wire(cpu2, cache, 2, 7, "Second server → Cache."));
                s.Add(Place(6, db, "The Database handles the orders (writes) and the reads that aren't cached."));
                s.Add(Wire(cache, db, 7, 6, "Cache → Database."));
                s.Add(StartTraffic());
                s.Add(WaitIncidents(1, "First spike",
                    "Watch the Message Queue's bar when the spike hits: it fills up, then drains once the rush is over.\n\nIf your servers stay full, the <b>auto-scaler</b> adds copies for $150 each and removes them later."));
                s.Add(Finish("Bigger ones are coming",
                    "The next spikes are stronger, and a server will spring a memory leak in between. Restart it as soon as the warning appears.\n\nIn the last spike even the <b>CDN</b> gets more than it can handle. For 3 stars, <b>upgrade it</b> before then (right-click it)."));
                break;
            }
            case 6:
            {
                Vector3 gen = Cell(-12, 12), api = Cell(-9, 9), fw = Cell(-6, 6), idp = Cell(-3, 3), lb = Cell(0, 0), cpu1 = Cell(5, 1), cpu2 = Cell(1, -5), db = Cell(6, -6), dlq = Cell(9, -2);
                s.Add(Info("They're coming for you",
                    "A botnet will flood you with attacks, each wave stronger than the last. Filters aren't perfect: in a big enough flood, even <b>1 in 100</b> getting through hurts.\n\nSo first <b>limit</b> the flood, then filter it <b>twice</b>."));
                s.Add(Place(0, gen, "Your users, and the botnet."));
                s.Add(Place(12, api, "An API Gateway accepts at most <b>12 requests per second</b>. The rest gets a polite <b>429</b> (try again later), which costs far less reputation than an error."));
                s.Add(Wire(gen, api, 0, 12, "The rate limit comes first."));
                s.Add(Place(3, fw, "The Firewall blocks nearly all of the flood that is left."));
                s.Add(Wire(api, fw, 12, 3, "Gateway → Firewall."));
                s.Add(Place(11, idp, "The Identity Provider stops password guessing, and most of what the Firewall misses."));
                s.Add(Wire(fw, idp, 3, 11, "Firewall → Identity Provider."));
                s.Add(Place(1, lb, "Only clean traffic gets this far."));
                s.Add(Wire(idp, lb, 11, 1, "Identity Provider → Load Balancer."));
                s.Add(Place(2, cpu1, "The first server."));
                s.Add(Wire(lb, cpu1, 1, 2, "Load Balancer → first server."));
                s.Add(Place(2, cpu2, "The second server, as a backup."));
                s.Add(Wire(lb, cpu2, 1, 2, "Load Balancer → second server."));
                s.Add(Place(6, db, "The Database."));
                s.Add(Wire(cpu1, db, 2, 6, "First server → Database."));
                s.Add(Wire(cpu2, db, 2, 6, "Second server → Database."));
                s.Add(Place(14, dlq, "A Dead-Letter Queue is a safety net: when the Database is down, it keeps the requests that would have been lost."));
                s.Add(Wire(cpu1, dlq, 2, 14, "First server → Dead-Letter Queue."));
                s.Add(Wire(cpu2, dlq, 2, 14, "Second server → Dead-Letter Queue."));
                s.Add(StartTraffic());
                s.Add(WaitIncidents(1, "First flood",
                    "You can't repair a DDoS: the design has to hold. Watch the Gateway answer <b>429</b> while the Firewall and Identity Provider block the rest."));
                s.Add(Finish("Hold the line",
                    "Something behind your defences will fail between the floods, so be ready to press <b>REPAIR</b>.\n\nFor 3 stars you need fewer breaches: use your remaining budget for a <b>third security layer</b>, such as a second Firewall between the first one and the Identity Provider."));
                break;
            }
            default:
                return null;
        }
        return s;
    }

    private static TutorialStep Info(string title, string body) => new TutorialStep { Kind = TutorialStepKind.Info, Title = title, Body = body };
    private static TutorialStep Finish(string title, string body) => new TutorialStep { Kind = TutorialStepKind.Finish, Title = title, Body = body };
    private static TutorialStep StartTraffic() => new TutorialStep
    {
        Kind = TutorialStepKind.StartTraffic,
        Title = "Open the floodgates",
        Body = "Your network is ready. Press the highlighted <b>START</b> button (top-left) to let traffic in."
    };
    private static TutorialStep WaitServed(int n, string title, string body) => new TutorialStep { Kind = TutorialStepKind.WaitServed, Count = n, Title = title, Body = body };
    private static TutorialStep WaitBlocked(int n, string title, string body) => new TutorialStep { Kind = TutorialStepKind.WaitBlocked, Count = n, Title = title, Body = body };
    private static TutorialStep WaitIncidents(int n, string title, string body) => new TutorialStep { Kind = TutorialStepKind.WaitIncidents, Count = n, Title = title, Body = body };
    private static TutorialStep Select(string title, string body) => new TutorialStep { Kind = TutorialStepKind.SelectNode, Title = title, Body = body };

    private static TutorialStep Place(int index, Vector3 pos, string why)
    {
        string name = ServiceName(index);
        return new TutorialStep
        {
            Kind = TutorialStepKind.Place,
            NodeIndex = index,
            Position = pos,
            Title = $"Place a {name}",
            Body = $"{why}\n\nPress <b>[[{GameKeys.Build(index)}]]</b> or click the highlighted <b>{name}</b> slot in the dock, then click the <color=#FACC15>glowing marker</color>."
        };
    }

    private static TutorialStep Wire(Vector3 from, Vector3 to, int fromIndex, int toIndex, string body)
    {
        return new TutorialStep
        {
            Kind = TutorialStepKind.Wire,
            FromPos = from,
            ToPos = to,
            NodeIndex = toIndex,
            Title = $"Connect {ServiceName(fromIndex)} → {ServiceName(toIndex)}",
            Body = body + "\n\nFollow the <color=#FACC15>animated guide line</color>."
        };
    }

    private static string ServiceName(int index) =>
        NodePlacementManager.Instance != null ? NodePlacementManager.Instance.GetNodeNameByIndex(index) : $"Service {index}";

    // ─────────────────────────────────────────────────
    //  Lifecycle
    // ─────────────────────────────────────────────────

    private void Awake()
    {
        Instance = this;
        GameKeys.Changed += RefreshKeyHints;
    }

    private void RefreshKeyHints()
    {
        if (_cardBody != null && CurrentStep != null) _cardBody.text = GameKeys.Format(CurrentStep.Body);
    }

    private void OnDestroy()
    {
        GameKeys.Changed -= RefreshKeyHints;
        if (Instance == this) Instance = null;
        if (_marker != null) Destroy(_marker);
        if (_wireGuide != null) Destroy(_wireGuide);
        if (_card != null) Destroy(_card);
        if (_uiHighlight != null) Destroy(_uiHighlight.gameObject);
        if (_uiArrow != null) Destroy(_uiArrow.gameObject);
        if (WaveManager.Instance != null) WaveManager.Instance.HoldPreparation = false;
    }

    /// <summary>Ends the tutorial. Completed tutorials are remembered per level.</summary>
    public void End(bool completed)
    {
        if (!IsActive) return;
        IsActive = false;
        if (completed)
        {
            PlayerPrefs.SetInt(DoneKey(_levelNumber), 1);
            PlayerPrefs.Save();
            HUDManager.Instance?.ShowAlert("Tutorial complete — good luck!", AlertType.Success);
        }
        else
        {
            HUDManager.Instance?.ShowAlert($"Tutorial skipped. Press {GameKeys.Label(GameAction.Help)} for the guide at any time.", AlertType.Info);
        }
        Debug.Log($"[TUTORIAL] Ended (completed: {completed}).");
        Destroy(gameObject);
    }

    private void Update()
    {
        if (!IsActive) return;

        int next = FirstIncompleteStep();
        if (next != CurrentIndex)
        {
            bool forward = next > CurrentIndex;
            CurrentIndex = next;
            OnStepEntered(forward);
        }

        // The countdown never runs out during the tutorial: traffic starts only from START.
        if (WaveManager.Instance != null)
            WaveManager.Instance.HoldPreparation = true;

        HUDManager hud = HUDManager.Instance;
        if (hud != null && hud.IsEndScreenShown && CampaignManager.Instance != null && CampaignManager.Instance.IsLevelCompleted)
        {
            End(true); // the level was won before the last step — count the tutorial as done
            return;
        }

        // Pause, help and end screens sit on top of the tutorial.
        bool hidden = hud == null || hud.IsModalOpen;
        if (_card != null && _card.activeSelf == hidden) _card.SetActive(!hidden);

        // Enter confirms information steps.
        TutorialStep cur = CurrentStep;
        if (!hidden && MenuNavigator.LastPressFrame != Time.frameCount && cur != null && (cur.Kind == TutorialStepKind.Info || cur.Kind == TutorialStepKind.Finish) &&
            Keyboard.current != null && (Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.numpadEnterKey.wasPressedThisFrame))
        {
            AcknowledgeCurrentStep();
            if (!IsActive) return;
        }

        RefreshStatus();
        AnimateGuides(hidden);
    }

    private void LateUpdate()
    {
        if (!IsActive) return;
        UpdateUIHighlight();
    }

    // ─────────────────────────────────────────────────
    //  Step evaluation
    // ─────────────────────────────────────────────────

    private int FirstIncompleteStep()
    {
        for (int i = 0; i < _steps.Count; i++)
        {
            if (!IsComplete(_steps[i])) return i;
        }
        return _steps.Count - 1;
    }

    private bool IsComplete(TutorialStep s)
    {
        if (s.Latched) return true;
        bool done;
        switch (s.Kind)
        {
            case TutorialStepKind.Info:
            case TutorialStepKind.Finish:
                return s.Acknowledged;
            case TutorialStepKind.Place:
                return FindNodeAt(s.Position, s.NodeIndex) != null; // live: selling it steps back
            case TutorialStepKind.Wire:
            {
                BaseNode a = FindNodeAt(s.FromPos, -1), b = FindNodeAt(s.ToPos, -1);
                return a != null && b != null && a.OutputNodes.Contains(b);
            }
            case TutorialStepKind.StartTraffic:
                done = WaveManager.Instance == null || WaveManager.Instance.TrafficEnabled;
                break;
            case TutorialStepKind.WaitServed:
                done = CampaignManager.Instance == null || CampaignManager.Instance.SuccessfulRequests >= s.Count;
                break;
            case TutorialStepKind.WaitBlocked:
                done = CampaignManager.Instance == null || CampaignManager.Instance.BlockedAttacks >= s.Count;
                break;
            case TutorialStepKind.WaitIncidents:
                done = CampaignManager.Instance == null || CampaignManager.Instance.IncidentsHandled >= s.Count;
                break;
            case TutorialStepKind.SelectNode:
                done = s.Entered && NodePlacementManager.Instance != null && NodePlacementManager.Instance.SelectedNode != null;
                break;
            default:
                return true;
        }
        if (done) s.Latched = true;
        return done;
    }

    /// <summary>Finds the node standing on a tutorial cell (optionally of a given service type).</summary>
    public BaseNode FindNodeAt(Vector3 cell, int nodeIndex)
    {
        var nodes = BaseNode.AllNodes;
        for (int i = 0; i < nodes.Count; i++)
        {
            BaseNode n = nodes[i];
            if (n == null) continue;
            Vector3 p = n.transform.position;
            if (new Vector2(p.x - cell.x, p.z - cell.z).sqrMagnitude > MatchRadius * MatchRadius) continue;
            if (NodePlacementManager.IsService(n, nodeIndex)) return n;
        }
        return null;
    }

    private void OnStepEntered(bool forward)
    {
        TutorialStep s = CurrentStep;
        if (s == null) return;

        int number = CurrentIndex + 1;
        _cardHeader.text = $"<color={UIFactory.HexGold}><b>GUIDED TUTORIAL</b></color>  <color={UIFactory.HexDim}>STEP {number} / {_steps.Count}</color>";
        _progressFill.rectTransform.anchorMax = new Vector2((float)CurrentIndex / Mathf.Max(1, _steps.Count - 1), 1f);
        _cardTitle.text = $"<b>{s.Title}</b>";
        _cardBody.text = GameKeys.Format(s.Body);

        bool needsButton = s.Kind == TutorialStepKind.Info || s.Kind == TutorialStepKind.Finish;
        _nextBtn.gameObject.SetActive(needsButton);
        UIFactory.GetLabel(_nextBtn).text = s.Kind == TutorialStepKind.Finish ? "<b>FINISH</b>" : "<b>NEXT ►</b>  <size=75%><color=#FDE68A>Enter</color></size>";

        // Clear any armed placement that no longer matches the step.
        NodePlacementManager npm = NodePlacementManager.Instance;
        if (npm != null && npm.ArmedIndex >= 0 && (s.Kind != TutorialStepKind.Place || npm.ArmedIndex != s.NodeIndex))
            npm.CancelPlacement();
        if (s.Kind == TutorialStepKind.SelectNode)
        {
            npm?.ClearSelection(); // the last wiring step leaves its source selected
            s.Entered = true;
        }

        // UI highlight target
        _highlightTarget = null;
        if (s.Kind == TutorialStepKind.Place && HUDManager.Instance != null)
        {
            HUDManager.Instance.ScrollDockTo(s.NodeIndex);
            _highlightTarget = HUDManager.Instance.GetDockSlotRect(s.NodeIndex);
        }
        else if (s.Kind == TutorialStepKind.StartTraffic && HUDManager.Instance != null)
        {
            _highlightTarget = HUDManager.Instance.StartButtonRect;
        }

        // World guides + camera
        if (s.Kind == TutorialStepKind.Place)
        {
            ShowMarker(s.Position, $"PLACE {ServiceName(s.NodeIndex).ToUpper()} HERE");
            HideWireGuide();
            EnsureVisible(s.Position);
        }
        else if (s.Kind == TutorialStepKind.Wire)
        {
            HideMarker();
            ShowWireGuide(s.FromPos, s.ToPos);
            EnsureVisible((s.FromPos + s.ToPos) * 0.5f);
        }
        else
        {
            HideMarker();
            HideWireGuide();
        }

        if (!forward) HUDManager.Instance?.ShowAlert("A required node or cable was removed — the tutorial stepped back.", AlertType.Warning);
    }

    /// <summary>Recentres the camera only if the point is outside the comfortable middle of the screen.</summary>
    private static void EnsureVisible(Vector3 worldPoint)
    {
        Camera cam = Camera.main;
        if (cam == null) return;
        Vector3 vp = cam.WorldToViewportPoint(worldPoint);
        bool comfortable = vp.z > 0f && vp.x > 0.28f && vp.x < 0.80f && vp.y > 0.28f && vp.y < 0.80f;
        if (!comfortable) cam.GetComponent<CameraController>()?.FocusOn(worldPoint);
    }

    private void RefreshStatus()
    {
        TutorialStep s = CurrentStep;
        if (s == null || _cardStatus == null) return;
        string status = "";
        switch (s.Kind)
        {
            case TutorialStepKind.Place:
            {
                NodePlacementManager npm = NodePlacementManager.Instance;
                bool armed = npm != null && npm.ArmedIndex == s.NodeIndex;
                status = armed
                    ? $"<color={UIFactory.HexGood}>√ {ServiceName(s.NodeIndex)} selected</color> — now click the marker"
                    : $"<color={UIFactory.HexDim}>Waiting for you to select the {ServiceName(s.NodeIndex)}…</color>";
                break;
            }
            case TutorialStepKind.Wire:
            {
                NodePlacementManager npm = NodePlacementManager.Instance;
                BaseNode from = FindNodeAt(s.FromPos, -1);
                bool fromSelected = npm != null && from != null && npm.SelectedNode == from;
                status = fromSelected
                    ? $"<color={UIFactory.HexGood}>√ {from.NodeName} selected</color> — now click the target node"
                    : $"<color={UIFactory.HexDim}>Waiting for the connection…</color>";
                break;
            }
            case TutorialStepKind.WaitServed:
            {
                int served = CampaignManager.Instance != null ? CampaignManager.Instance.SuccessfulRequests : 0;
                status = $"Served <b>{Mathf.Min(served, s.Count)} / {s.Count}</b>";
                break;
            }
            case TutorialStepKind.WaitBlocked:
            {
                int blocked = CampaignManager.Instance != null ? CampaignManager.Instance.BlockedAttacks : 0;
                status = $"Blocked <b>{Mathf.Min(blocked, s.Count)} / {s.Count}</b>";
                break;
            }
            case TutorialStepKind.WaitIncidents:
            {
                // Point at the fix button for as long as there is something to fix.
                _highlightTarget = HUDManager.Instance != null ? HUDManager.Instance.FirstFixButtonRect : null;
                IncidentManager im = IncidentManager.Instance;
                Incident open = im != null && im.Open.Count > 0 ? im.Open[0] : null;
                status = open == null ? $"<color={UIFactory.HexDim}>All quiet for now…</color>"
                    : open.IsBeingFixed ? $"<color={UIFactory.HexGood}>√ Repair in progress…</color>"
                    : open.IsTrafficEvent ? $"<color={UIFactory.HexWarn}>{IncidentManager.GetTitle(open.Type)}</color> — nothing to fix, your design has to hold"
                    : $"<color={UIFactory.HexWarn}>{IncidentManager.GetTitle(open.Type)}: {open.TargetName}</color> — press the highlighted button";
                break;
            }
            case TutorialStepKind.StartTraffic:
                status = $"<color={UIFactory.HexDim}>Nothing happens until you press START — take your time.</color>";
                break;
            case TutorialStepKind.SelectNode:
                status = $"<color={UIFactory.HexDim}>Click any node in the world…</color>";
                break;
        }
        if (_cardStatus.text != status) _cardStatus.text = status;
        _cardStatus.gameObject.SetActive(!string.IsNullOrEmpty(status));
    }

    /// <summary>Confirms an information step (the NEXT / FINISH button).</summary>
    public void AcknowledgeCurrentStep()
    {
        TutorialStep s = CurrentStep;
        if (s == null) return;
        s.Acknowledged = true;
        if (s.Kind == TutorialStepKind.Finish) End(true);
    }

    // ─────────────────────────────────────────────────
    //  Gatekeeping (called by NodePlacementManager)
    // ─────────────────────────────────────────────────

    /// <summary>Whether a service may be armed right now.</summary>
    public bool AllowArm(int index, out string reason)
    {
        reason = null;
        TutorialStep s = CurrentStep;
        if (s == null || IsFreePlayStep(s)) return true;

        if (s.Kind == TutorialStepKind.Place)
        {
            if (index == s.NodeIndex) return true;
            reason = $"Tutorial: place a {ServiceName(s.NodeIndex)} next (key {GameKeys.Label(GameKeys.Build(s.NodeIndex))}).";
            return false;
        }
        reason = "Tutorial: finish the current step first (see the card bottom-left).";
        return false;
    }

    /// <summary>Snaps a placement onto the tutorial marker, or rejects one that is too far away.</summary>
    public bool AdjustPlacement(int index, ref Vector3 position, out string reason)
    {
        reason = null;
        TutorialStep s = CurrentStep;
        if (s == null || s.Kind != TutorialStepKind.Place || index != s.NodeIndex) return true;

        if (FlatDistance(position, s.Position) <= SnapRadius)
        {
            position = s.Position;
            return true;
        }
        reason = "Tutorial: place it on the glowing marker.";
        return false;
    }

    /// <summary>Snaps the ghost preview onto the marker when the cursor is near it.</summary>
    public void SnapPreview(int index, ref Vector3 position)
    {
        TutorialStep s = CurrentStep;
        if (s != null && s.Kind == TutorialStepKind.Place && index == s.NodeIndex && FlatDistance(position, s.Position) <= SnapRadius)
            position = s.Position;
    }

    /// <summary>Whether a connection may be created right now.</summary>
    public bool AllowWire(BaseNode source, BaseNode target, out string reason)
    {
        reason = null;
        TutorialStep s = CurrentStep;
        if (s == null || IsFreePlayStep(s)) return true;

        if (s.Kind == TutorialStepKind.Wire)
        {
            BaseNode from = FindNodeAt(s.FromPos, -1), to = FindNodeAt(s.ToPos, -1);
            if (source == from && target == to) return true;
            reason = from != null && to != null
                ? $"Tutorial: connect {from.NodeName} → {to.NodeName} (follow the glowing line)."
                : "Tutorial: follow the current step.";
            return false;
        }
        reason = "Tutorial: finish the current step first.";
        return false;
    }

    /// <summary>After traffic starts the player is free to experiment.</summary>
    private bool IsFreePlayStep(TutorialStep s) =>
        s.Kind == TutorialStepKind.WaitServed || s.Kind == TutorialStepKind.WaitBlocked || s.Kind == TutorialStepKind.WaitIncidents ||
        s.Kind == TutorialStepKind.SelectNode || s.Kind == TutorialStepKind.Finish;

    private static float FlatDistance(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

    // ─────────────────────────────────────────────────
    //  UI
    // ─────────────────────────────────────────────────

    private void BuildUI(Transform root)
    {
        Image card = UIFactory.CreatePanel(root, "TutorialCard", new Color(0.035f, 0.05f, 0.095f, 0.97f));
        UIFactory.AddOutline(card, new Color(0.98f, 0.80f, 0.08f, 0.55f), 1.5f);
        _card = card.gameObject;
        UIFactory.Place(card.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(16f, 180f), new Vector2(440f, 10f));

        VerticalLayoutGroup v = card.gameObject.AddComponent<VerticalLayoutGroup>();
        v.padding = new RectOffset(18, 18, 14, 16);
        v.spacing = 8f;
        v.childControlWidth = true;
        v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;
        card.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        _cardHeader = UIFactory.CreateText(card.transform, "Header", "", 13.5f, TextAlignmentOptions.MidlineLeft);

        Image barBg = UIFactory.CreatePanel(card.transform, "Progress", UIFactory.PanelInset, true, false);
        barBg.sprite = UIFactory.RoundedSmallSprite;
        barBg.gameObject.AddComponent<LayoutElement>().preferredHeight = 5f;
        _progressFill = UIFactory.CreatePanel(barBg.transform, "Fill", Gold, true, false);
        _progressFill.sprite = UIFactory.RoundedSmallSprite;
        RectTransform f = _progressFill.rectTransform;
        f.anchorMin = Vector2.zero;
        f.anchorMax = new Vector2(0f, 1f);
        f.offsetMin = Vector2.zero;
        f.offsetMax = Vector2.zero;

        _cardTitle = UIFactory.CreateText(card.transform, "Title", "", 20f, TextAlignmentOptions.TopLeft);
        _cardBody = UIFactory.CreateText(card.transform, "Body", "", 16f, TextAlignmentOptions.TopLeft, new Color(0.80f, 0.85f, 0.92f));
        _cardBody.lineSpacing = 6f;
        _cardStatus = UIFactory.CreateText(card.transform, "Status", "", 14.5f, TextAlignmentOptions.TopLeft, UIFactory.TextPrimary);

        RectTransform row = UIFactory.CreateRect("Buttons", card.transform);
        row.gameObject.AddComponent<LayoutElement>().preferredHeight = 34f;
        HorizontalLayoutGroup h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.spacing = 8f;
        h.childAlignment = TextAnchor.MiddleRight;
        h.childControlWidth = true;
        h.childControlHeight = true;
        h.childForceExpandWidth = false;
        h.childForceExpandHeight = true;

        Button skip = UIFactory.CreateButton(row, "Skip", "SKIP TUTORIAL", new Color(0.14f, 0.17f, 0.26f, 1f), () => End(false), 12f);
        skip.gameObject.AddComponent<LayoutElement>().preferredWidth = 140f;
        _nextBtn = UIFactory.CreateButton(row, "Next", "NEXT ►", UIFactory.ButtonTutorial, AcknowledgeCurrentStep, 13f);
        _nextBtn.gameObject.AddComponent<LayoutElement>().preferredWidth = 120f;

        // Pulsing frame + bouncing arrow for HUD elements
        _uiHighlight = UIFactory.CreatePanel(root, "TutorialHighlight", Gold, false, false);
        _uiHighlight.sprite = UIFactory.RoundedFrameSprite;
        _uiHighlight.type = Image.Type.Sliced;
        _uiHighlight.gameObject.SetActive(false);

        _uiArrow = UIFactory.CreateText(root, "TutorialArrow", "▼", 34f, TextAlignmentOptions.Center, Gold);
        _uiArrow.rectTransform.sizeDelta = new Vector2(40f, 40f);
        _uiArrow.gameObject.SetActive(false);
    }

    private void UpdateUIHighlight()
    {
        bool show = _highlightTarget != null && _highlightTarget.gameObject.activeInHierarchy &&
                    HUDManager.Instance != null && !HUDManager.Instance.IsModalOpen;
        if (_uiHighlight.gameObject.activeSelf != show) _uiHighlight.gameObject.SetActive(show);
        if (_uiArrow.gameObject.activeSelf != show) _uiArrow.gameObject.SetActive(show);
        if (!show) return;

        RectTransform canvasRt = (RectTransform)HUDManager.Instance.OverlayCanvas.transform;
        float scale = canvasRt.lossyScale.x > 0f ? canvasRt.lossyScale.x : 1f;
        Vector3 center = _highlightTarget.TransformPoint(_highlightTarget.rect.center);
        Vector2 size = _highlightTarget.rect.size * (_highlightTarget.lossyScale.x / scale);

        float pulse = 0.5f + 0.5f * Mathf.Sin(GameSettings.MotionTime * 6f);
        RectTransform hl = _uiHighlight.rectTransform;
        hl.anchorMin = hl.anchorMax = hl.pivot = new Vector2(0.5f, 0.5f);
        hl.position = center;
        hl.sizeDelta = size + Vector2.one * (10f + pulse * 6f);
        _uiHighlight.color = new Color(Gold.r, Gold.g, Gold.b, 0.6f + 0.4f * pulse);
        hl.SetAsLastSibling();

        // Arrow points at the element from the side with more room.
        bool targetInLowerHalf = center.y < Screen.height * 0.5f;
        float bob = Mathf.Sin(GameSettings.MotionTime * 5f) * 6f;
        RectTransform ar = _uiArrow.rectTransform;
        ar.anchorMin = ar.anchorMax = ar.pivot = new Vector2(0.5f, 0.5f);
        float offset = (size.y * 0.5f + 30f + bob) * scale;
        ar.position = center + new Vector3(0f, targetInLowerHalf ? offset : -offset, 0f);
        _uiArrow.text = targetInLowerHalf ? "▼" : "▲";
        ar.SetAsLastSibling();
    }

    // ─────────────────────────────────────────────────
    //  World guides
    // ─────────────────────────────────────────────────

    private void BuildWorldGuides()
    {
        // Placement marker: flat glowing disc + ring + light beam + label
        _marker = new GameObject("TutorialMarker");
        GameObject disc = new GameObject("Disc");
        disc.transform.SetParent(_marker.transform, false);
        disc.transform.localPosition = new Vector3(0f, 0.03f, 0f);
        disc.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        _markerDisc = disc.AddComponent<SpriteRenderer>();
        _markerDisc.sprite = UIFactory.SoftGlowSprite;
        _markerDisc.sharedMaterial = UIFactory.UnlitMaterial;
        _markerDisc.color = new Color(Gold.r, Gold.g, Gold.b, 0.55f);
        float spriteSize = UIFactory.SoftGlowSprite.bounds.size.x;
        disc.transform.localScale = Vector3.one * (3.2f / Mathf.Max(0.01f, spriteSize));

        _markerRing = NewLine(_marker.transform, "Ring", 0.07f);
        _markerRing.loop = true;
        _markerRing.useWorldSpace = false;
        const int segs = 48;
        _markerRing.positionCount = segs;
        for (int i = 0; i < segs; i++)
        {
            float a = i / (float)segs * Mathf.PI * 2f;
            _markerRing.SetPosition(i, new Vector3(Mathf.Cos(a) * 0.95f, 0.05f, Mathf.Sin(a) * 0.95f));
        }

        _markerBeam = NewLine(_marker.transform, "Beam", 0.22f);
        _markerBeam.useWorldSpace = false;
        _markerBeam.positionCount = 2;
        _markerBeam.SetPosition(0, new Vector3(0f, 0.05f, 0f));
        _markerBeam.SetPosition(1, new Vector3(0f, 3.2f, 0f));
        _markerBeam.endWidth = 0.02f;
        _markerBeam.startColor = new Color(Gold.r, Gold.g, Gold.b, 0.65f);
        _markerBeam.endColor = new Color(Gold.r, Gold.g, Gold.b, 0f);

        GameObject labelObj = new GameObject("Label");
        labelObj.transform.SetParent(_marker.transform, false);
        labelObj.transform.localPosition = new Vector3(0f, 3.6f, 0f);
        _markerLabel = labelObj.AddComponent<TextMeshPro>();
        if (TMP_Settings.defaultFontAsset != null) _markerLabel.font = TMP_Settings.defaultFontAsset;
        _markerLabel.fontSize = 4.5f;
        _markerLabel.alignment = TextAlignmentOptions.Center;
        _markerLabel.color = Gold;
        _markerLabel.fontStyle = FontStyles.Bold;
        _markerLabel.textWrappingMode = TextWrappingModes.NoWrap;
        _markerLabel.rectTransform.sizeDelta = new Vector2(12f, 2f);
        _marker.SetActive(false);

        // Wire guide: dashed-feel line with travelling dots
        _wireGuide = new GameObject("TutorialWireGuide");
        _wireLine = NewLine(_wireGuide.transform, "Line", 0.06f);
        _wireLine.positionCount = 24;
        _wireDots = new Transform[4];
        var block = new MaterialPropertyBlock();
        for (int i = 0; i < _wireDots.Length; i++)
        {
            GameObject dot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            dot.name = $"Dot_{i}";
            Destroy(dot.GetComponent<Collider>());
            dot.transform.SetParent(_wireGuide.transform, false);
            dot.transform.localScale = Vector3.one * 0.22f;
            Renderer r = dot.GetComponent<Renderer>();
            r.sharedMaterial = UIFactory.UnlitMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            block.SetColor("_Color", Gold);
            block.SetColor("_BaseColor", Gold);
            r.SetPropertyBlock(block);
            _wireDots[i] = dot.transform;
        }
        _wireGuide.SetActive(false);
    }

    private static LineRenderer NewLine(Transform parent, string name, float width)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        LineRenderer lr = go.AddComponent<LineRenderer>();
        lr.material = UIFactory.UnlitMaterial;
        lr.widthMultiplier = 1f;
        lr.startWidth = width;
        lr.endWidth = width;
        lr.startColor = Gold;
        lr.endColor = Gold;
        lr.numCapVertices = 4;
        lr.alignment = LineAlignment.View;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;
        return lr;
    }

    private void ShowMarker(Vector3 cell, string label)
    {
        _marker.transform.position = new Vector3(cell.x, 0f, cell.z);
        _markerLabel.text = label;
        _marker.SetActive(true);
    }

    private void HideMarker()
    {
        if (_marker != null) _marker.SetActive(false);
    }

    private void ShowWireGuide(Vector3 from, Vector3 to)
    {
        _wireFrom = from;
        _wireTo = to;
        _wireGuide.SetActive(true);
    }

    private void HideWireGuide()
    {
        if (_wireGuide != null) _wireGuide.SetActive(false);
    }

    private Vector3 WirePoint(float t)
    {
        BaseNode a = FindNodeAt(_wireFrom, -1), b = FindNodeAt(_wireTo, -1);
        Vector3 pa = a != null ? a.transform.position : _wireFrom;
        Vector3 pb = b != null ? b.transform.position : _wireTo;
        return CableLink.EvaluateCurve(pa, pb, t) + Vector3.up * 0.12f;
    }

    private void AnimateGuides(bool hidden)
    {
        float time = Time.unscaledTime;
        if (_marker != null)
        {
            bool show = !hidden && CurrentStep != null && CurrentStep.Kind == TutorialStepKind.Place;
            if (_marker.activeSelf != show) _marker.SetActive(show);
            if (show)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(GameSettings.MotionTime * 4f);
                _markerRing.transform.localScale = Vector3.one * (1f + pulse * 0.15f);
                _markerRing.startColor = _markerRing.endColor = new Color(Gold.r, Gold.g, Gold.b, 0.55f + 0.45f * pulse);
                _markerDisc.color = new Color(Gold.r, Gold.g, Gold.b, 0.25f + 0.3f * pulse);
                if (Camera.main != null) _markerLabel.transform.rotation = Camera.main.transform.rotation;
            }
        }

        if (_wireGuide != null)
        {
            bool show = !hidden && CurrentStep != null && CurrentStep.Kind == TutorialStepKind.Wire;
            if (_wireGuide.activeSelf != show) _wireGuide.SetActive(show);
            if (show)
            {
                for (int i = 0; i < _wireLine.positionCount; i++)
                    _wireLine.SetPosition(i, WirePoint(i / (float)(_wireLine.positionCount - 1)));
                float a = 0.35f + 0.25f * Mathf.Sin(GameSettings.MotionTime * 4f);
                _wireLine.startColor = _wireLine.endColor = new Color(Gold.r, Gold.g, Gold.b, a);
                for (int i = 0; i < _wireDots.Length; i++)
                {
                    float t = Mathf.Repeat(time * 0.6f + i / (float)_wireDots.Length, 1f);
                    _wireDots[i].position = WirePoint(t);
                }
            }
        }
    }
}
