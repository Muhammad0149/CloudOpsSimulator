# 🛡️ CloudOps Simulator — Interactive Cloud Architecture & Cyber Defense Simulation

**CloudOps Simulator** is an educational simulation game developed in Unity (C#) as a Final Year Project (FYP). The project gamifies distributed cloud systems and cybersecurity defense concepts, allowing players to design, scale, and protect virtual cloud topologies against dynamic traffic loads, server bottlenecks, and cyber attacks in real time.

---

## 📋 Table of Contents
- [Prerequisites](#-prerequisites)
- [How to Clone and Open the Project](#-how-to-clone-and-open-the-project)
- [Controls & How to Play](#-controls--how-to-play)
- [Core Architecture & Nodes](#-core-architecture--nodes)
- [Telemetry & Game Metrics](#-telemetry--game-metrics)
- [Project Structure](#-project-structure)

---

## ⚙️ Prerequisites

Before getting started, make sure you have the following installed:

- **Git:** [Download Git](https://git-scm.com/)
- **Unity Hub:** [Download Unity Hub](https://unity.com/download)
- **Unity Editor Version:** `6000.3.8f1` (Unity 6)
  - Ensure you have the **Universal Render Pipeline (URP)** and **Windows/Mac Build Support** installed if you plan to build executables.

---

## 🚀 How to Clone and Open the Project

### 1. Clone the Repository
Open your terminal (PowerShell, Command Prompt, or Bash) and clone the repository:

```bash
git clone https://github.com/Muhammad0149/CloudOpsSimulator.git
cd CloudOpsSimulator
```

### 2. Add Project to Unity Hub
1. Launch **Unity Hub**.
2. Click on the **Projects** tab, then click **Add** (or **Add project from disk**).
3. Browse to and select the cloned repository folder (`CloudOpsSimulator`).
4. Ensure the editor version is set to **`6000.3.8f1`** (or compatible Unity 6).

### 3. Open and Run the Game
1. In Unity Hub, click on the project name to open it in the Unity Editor (initial package import may take 1–2 minutes).
2. In the **Project** window at the bottom, navigate to:
   ```
   Assets > Scenes > MainMenu.unity
   ```
3. Double-click **`MainMenu.unity`** to load the game entry point.
4. Press the **Play button (▶️)** at the top of the Unity Editor to launch the Main Menu, select a mode (Campaign, Survival, Sandbox), or explore the Architecture Reference Guide!

---

## 🕹️ Game Modes & Campaign System

CloudOps Simulator provides three distinct gameplay modes managed by the persistent `CampaignManager`:

### 1. 🎓 Campaign Mode (Educational Scenarios)
Structured architectural challenges that introduce cloud design patterns step-by-step with restricted toolsets and specific Service Level Agreement (SLA) objectives:
- **Level 1: Hello Cloud**
  - **Concept:** Client Ingress, Compute Servers, and Object Storage.
  - **Objective:** Successfully process 30 payloads with $\ge 80\%$ Goodput.
  - **Unlocked Dock:** Traffic Generator, Load Balancer, Compute Node, Storage.
- **Level 2: The Cache Advantage**
  - **Concept:** Database offloading using an in-memory Redis cache.
  - **Objective:** Serve 50 queries with $\ge 85\%$ Goodput SLA.
  - **Unlocked Dock:** Traffic Generator, Load Balancer, Compute Node, Database, Cache.
- **Level 3: Perimeter Defense**
  - **Concept:** Edge cybersecurity, DDoS filtering, and botnet mitigation.
  - **Objective:** Serve 40 legitimate requests while blocking $\ge 15$ malicious attacks with at most 2 breaches.
  - **Unlocked Dock:** Traffic Generator, Load Balancer, Compute Node, Firewall, Database, Cache, Auth IdP.
- **Star Rating System (★ ★ ★):** Each level awards 1 to 3 persistent stars stored in `PlayerPrefs` based on Goodput SLA compliance and zero-breach security perfection.
- **Service Locking:** Services not permitted in a scenario are displayed with a `[🔒] LOCKED` indicator on the build dock and rejected if activated via hotkey.
- **Mission Objective Tracker:** Live HUD widget showing remaining payload requirements, Goodput SLA target, blocked attack counts, and breach thresholds.
- **Mission Accomplished Modal:** Clean victory screen featuring awarded stars, detailed performance breakdown, and one-click `[NEXT LEVEL]`, `[REPLAY]`, and `[MAIN MENU]` navigation.

### 2. ⚡ Survival Mode (Endless Wave Escalation)
- An escalating survival challenge where waves advance every 45 seconds, compounding traffic throughput (+25%/wave) and cyber attack frequency (+2%/wave).
- Requires continuous topological expansion, load balancing, multi-tier caching, and real-time node tier upgrades (T1 $\rightarrow$ T3).

### 3. 🧪 Sandbox Mode (Architecture Lab)
- Unconstrained cloud architecture sandbox with **$99,999** starting capital, relaxed penalties (no bankruptcy defeat), and instant access to all 17 infrastructure services.

---

## 🎮 Controls & How to Play

### Node Deployment & Interactive Build Dock
You can deploy infrastructure either by clicking the interactive buttons in the **Horizontally Scrolling Quickbar** or by using keyboard hotkeys `[1]`–`[0]` and `[Y]`–`[K]`. Use the mouse scroll wheel or click the `❮` / `❯` arrow buttons to browse the complete 17-service catalog:

| Key / Button | Node Type | Purchase Cost | Base Upkeep | Description |
| :--- | :--- | :--- | :--- | :--- |
| **`[1]`** | **Traffic Generator** | **Free** ($0) | $0/min | Spawns clients generating legitimate and malicious network requests. |
| **`[2]`** | **Load Balancer** | **$150** | $10/min | Distributes incoming network requests across downstream nodes (Round Robin). |
| **`[3]`** | **Compute Node** | **$200** | $15/min | Processes incoming requests and generates revenue upon successful processing. |
| **`[4]`** | **Firewall** | **$150** | $10/min | Inspects payloads and filters out malicious traffic before reaching servers. |
| **`[5]`** | **CDN** | **$250** | $20/min | Caches STATIC requests for fast response times. Misses are forwarded downstream. |
| **`[6]`** | **Storage** | **$300** | $20/min | Terminating node for STATIC and UPLOAD data requests. |
| **`[7]`** | **Database** | **$350** | $30/min | Terminating node for READ, WRITE, and SEARCH queries. |
| **`[8]`** | **Cache** | **$200** | $15/min | Caches READ queries to reduce load on databases. Misses are forwarded downstream. |
| **`[9]`** | **Message Queue** | **$200** | $15/min | Deep 100-capacity buffer absorbing massive bursts and dispatching asynchronously to workers. |
| **`[0]`** | **GPU Cluster** | **$400** | $35/min | Specialized high-throughput node dedicated to processing AI Inference payloads with bonus rewards. |
| **`[Y]`** | **Search Engine** | **$300** | $25/min | Optimized persistence node resolving SEARCH traffic significantly faster than standard databases. |
| **`[U]`** | **Identity Provider** | **$220** | $18/min | Layer-7 authentication filter intercepting unauthorized tokens and credential attacks (90% detection). |
| **`[I]`** | **API Gateway** | **$200** | $15/min | Ingress proxy with token-bucket rate limiting that issues HTTP 429 backpressure to avoid harsh drops. |
| **`[O]`** | **Serverless Function** | **$100** | $2/min | Near-zero idle upkeep with on-demand pay-per-request execution fee ($0.04) and cold starts. |
| **`[P]`** | **Dead-Letter Queue** | **$180** | $12/min | Buffers failed requests and drains them to restore customer reputation for a small reprocessing fee. |
| **`[J]`** | **Pub/Sub Topic** | **$220** | $15/min | Broadcasts every incoming request simultaneously to all connected subscribers (fan-out pattern). |
| **`[K]`** | **Read Replica** | **$250** | $20/min | Dedicated secondary database scaling out READ traffic with high throughput and low upkeep. |

- **Placement Mode:** Clicking a dock button or pressing its hotkey enters **Placement Mode** and highlights the active dock slot with its purchase price. Left-click anywhere on the grid plane to deploy. If capital is insufficient, an on-screen warning toast alerts the player. Hold **Left-Shift** to place multiple nodes in succession.
- **Overlap Prevention:** The simulation strictly prevents nodes from being placed on top of existing nodes or overlapping within proximity boundaries (`0.85m`).
- **Node Inspector & Lifecycle Management (T1–T3 Upgrades & Selling):**
  - Left-clicking any deployed node opens the slide-out **Node Inspector Panel** displaying live throughput metrics, current queue saturation, operating upkeep, and tier badge.
  - **Upgrade (T1 → T2 → T3):** Upgrading boosts processing speed (+40%) and expands request buffer capacity (+50%) for an upgrade investment (`PurchaseCost × 0.75 × Tier`), triggering a pulse animation.
  - **Decommission (Sell):** Selling refunds 60% of base capital invested (`PurchaseCost × 0.60 × Tier`), cleanly severs all upstream routing connections, and deconstructs physical cables.
- **Physicalized Cable Links & Node Wiring:** 
  - Left-click any deployed node to select it as the **Source**. A glowing, pulsing **cybernetic selection ring** appears around the node at floor level.
  - Left-click another node to establish a link. A physicalized **catenary sagging cable** links the two nodes, complete with:
    - **Surface Transceiver Plugs:** RJ45/SFP+ transceiver collars dynamically flush-mounted to any node's outer collider surface (spheres, cubes, cylinders, or thin walls) with glowing LED indicators (Green for sender, Cyan for receiver).
    - **Solid High-Definition Cable:** Rendered via a unified, anti-aliased LineRenderer in vibrant cyber-cyan (`#38BDF8`) with zero Z-fighting or stippling artifacts.
    - **Catenary Suspension:** Multi-point sagging arc (28 segments) suspended gracefully in mid-air with guaranteed floor clearance (`y >= 0.22f`).
    - **Guided Payload Animation:** Network request packets in `TrafficVisualizer` glide smoothly along the exact curvature of the cable from output port to input port.
  - Right-click or press **`Escape`** at any time to cancel placement mode or deselect nodes.

### Wave-Based Escalating Traffic Progression
- **Preparation & Warmup Countdown:** Each session opens with a 15-second grace period displayed in the top HUD banner to wire up starter architecture.
- **Escalating Wave Difficulty:** Waves advance every 45 seconds, compounding traffic RPS (+25% per wave) and malicious threat frequency (+2% per wave).
- **Dynamic Wave HUD Banner:** Displays current wave number, animated progress bar (`█░`), and live traffic difficulty multiplier (e.g. `x1.5`).

### Defeat & Game-Over Conditions
The simulation continuously audits financial solvency and service delivery:
- **Bankruptcy:** Triggered when operating capital drops below **-$1,000**.
- **SLA Collapse:** Triggered when customer trust / reputation reaches **0%**.
- **Post-Mortem Screen:** Freezes the simulation loop and presents a dark glassmorphic post-mortem card detailing time survived, legitimate requests served, peak ingress throughput (RPS), final Goodput SLA %, and total lifetime revenue earned, with a one-click **Restart Simulation** button.

### Camera Controls & Navigation
- **Pan View:** Press **`W`**, **`A`**, **`S`**, **`D`** (or arrow keys) to smoothly pan the camera across the grid floor relative to your screen view. Hold **`Left-Shift`** to sprint / pan at double speed.
- **Zoom In / Out:** Use the **Mouse Scroll Wheel** to dolly smoothly along the camera's sightline.

### Modernized Command HUD & Quickbar
- **Top Command Header:** Glassmorphic status bar displaying real-time formatted metrics (Budget, Traffic RPS, Goodput %, Reputation %, Drops, and Breaches) with color coding and status pills.
- **Horizontal Scrolling Quickbar:** High-capacity bottom dock with smooth mouse wheel scroll, `<` / `>` arrow navigation buttons, active slot auto-centering, and live purchase cost tags.
- **Wave Progress Indicator:** Real-time wave tracker with countdown timers and difficulty meters.
- **Live Node Selection Rings:** Selected nodes project an animated holographic circle on the floor plane.
- **Node Inspector Card:** Live slide-out telemetry drawer showing node tier, live queue load, processing speed, upkeep, upgrade button, and decommission button.
- **Interactive Tooltips:** Hovering over nodes in the topology displays live queue capacity (`queue/max`), tier, and operating upkeep without blocking mouse raycasts.

---

## 🧩 Core Architecture & Nodes

1. **[TrafficGeneratorNode](Assets/Scripts/TrafficGeneratorNode.cs):**
   - Emits network requests with defined intervals.
   - Generates both standard traffic and malicious payloads across 7 request types.

2. **[FirewallNode](Assets/Scripts/FirewallNode.cs):**
   - Evaluates incoming payloads against a configurable detection probability (`DetectionChance`).
   - Blocks and absorbs malicious traffic, preventing breaches while forwarding safe packets.

3. **[LoadBalancerNode](Assets/Scripts/LoadBalancerNode.cs):**
   - Balances heavy incoming request queues using round-robin routing across all connected output targets, prioritizing specialized nodes.

4. **[ComputeNode](Assets/Scripts/ComputeNode.cs):**
   - General-purpose compute node. Successfully processing legitimate requests earns revenue; processing uncaught malicious requests triggers a security breach penalty.

5. **[CDNNode](Assets/Scripts/CDNNode.cs):**
   - Intercepts and caches STATIC traffic with a high hit rate. Misses and other traffic are forwarded downstream.

6. **[StorageNode](Assets/Scripts/StorageNode.cs):**
   - A dedicated node that permanently stores data, terminating STATIC and UPLOAD traffic.

7. **[DatabaseNode](Assets/Scripts/DatabaseNode.cs):**
   - The core data persistence layer, terminating READ, WRITE, and SEARCH queries.

8. **[CacheNode](Assets/Scripts/CacheNode.cs):**
   - Speeds up database queries by caching READ traffic. Misses and writes are passed through to the database.

9. **[MessageQueueNode](Assets/Scripts/MessageQueueNode.cs):**
   - Massive 100-slot FIFO buffer (SQS/RabbitMQ) absorbing traffic spikes and feeding downstream workers asynchronously.

10. **[GPUClusterNode](Assets/Scripts/GPUClusterNode.cs):**
    - High-performance node dedicated exclusively to batching and processing `Inference` AI requests at high speeds.

11. **[SearchEngineNode](Assets/Scripts/SearchEngineNode.cs):**
    - Specialized database cluster (ElasticSearch) optimized for indexing and executing `Search` traffic with high throughput.

12. **[AuthNode](Assets/Scripts/AuthNode.cs):**
    - Layer-7 Identity Provider (OAuth/Cognito) filtering credential attacks and unauthorized tokens (90% detection chance).

13. **[ApiGatewayNode](Assets/Scripts/ApiGatewayNode.cs):**
    - Ingress reverse proxy with token-bucket rate limiting that gracefully sheds excess traffic using HTTP 429 backpressure.

14. **[ServerlessNode](Assets/Scripts/ServerlessNode.cs):**
    - On-demand compute function (Lambda) with near-zero idle upkeep ($2/min), pay-per-invocation fees ($0.04), and cold start simulation.

15. **[DeadLetterQueueNode](Assets/Scripts/DeadLetterQueueNode.cs):**
    - Error quarantine buffer that absorbs dropped requests and allows reprocessing to recover lost SLA reputation.

16. **[PubSubNode](Assets/Scripts/PubSubNode.cs):**
    - Message broadcast topic duplicating and fan-outing incoming payloads to all connected subscribers in parallel.

17. **[ReadReplicaNode](Assets/Scripts/ReadReplicaNode.cs):**
    - Dedicated read-only database replica scaling out `Read` query handling with lower operating upkeep.

---

## 🛡️ Distributed Resilience & Fault Tolerance

CloudOps Simulator models real-world enterprise fault tolerance and autonomous scaling:

### 1. ⚡ Circuit Breakers ([CircuitBreaker.cs](Assets/Scripts/CircuitBreaker.cs))
Implements the Netflix Hystrix / Resilience4j distributed circuit breaker pattern to halt cascading failures across nodes:
- **State Machine:**
  - `CLOSED (Green LED)`: Normal operation. Every request forwards downstream while monitoring delivery failure rates over a rolling 10-request window.
  - `OPEN (Pulsing Red LED)`: Tripped when failure rate $\ge 50\%$ or 4 consecutive deliveries fail. Protects struggling downstream services by shedding traffic or immediately diverting payloads to a connected **Dead-Letter Queue** or fallback node. Remains OPEN for a configurable cooldown period (default: 6 seconds).
  - `HALF-OPEN (Yellow LED)`: Canary trial state. Allows limited probe requests through to test downstream recovery. If probes succeed, resets to `CLOSED`; if a probe fails, trips immediately back to `OPEN`.
- **Live 3D Indicator:** Each node with a Circuit Breaker displays a physicalized 3D LED status beacon directly on its mesh that dynamically shifts between emerald green, amber yellow, and pulsing crimson red.
- **Node Inspector Telemetry:** Selecting any node with a Circuit Breaker displays live state (`CLOSED`/`OPEN`/`HALF-OPEN`) and total trip count in the Node Inspector panel.

### 2. 📈 Compute Auto-Scaling ([AutoScaler.cs](Assets/Scripts/AutoScaler.cs))
Simulates Kubernetes Horizontal Pod Autoscaling (HPA) and AWS Auto Scaling Groups on compute tiers:
- **Saturation Monitoring:** Continuously evaluates average queue saturation across the compute cluster.
- **Scale-Up Policy:** If cluster queue saturation $\ge 80\%$ for sustained duration (4s), automatically provisions a replica worker node, positions it adjacent to the primary server, and deducts the provisioning cost ($150) from operating capital.
- **Automatic Topology Wiring:** Automatically discovers upstream nodes (Load Balancers, Firewalls, API Gateways) and downstream databases/caches, wiring physical cables and routing rules to the newly spawned replica in real time.
- **Scale-Down Policy:** If cluster queue saturation $\le 20\%$ for sustained duration (8s), cleanly drains and decommissions the extra replica workers, reducing operating upkeep ($12/min per replica).

### 3. 📐 Architectural Tier Connection Validation
Enforces cloud architectural tiers directly during wiring and cable creation in [NodePlacementManager.cs](Assets/Scripts/NodePlacementManager.cs):
- **Ingress $\rightarrow$ Data Tier Restriction:** Public Ingress (`TrafficGeneratorNode`) cannot connect directly to internal Databases, Object Storage, or Search Engines without passing through a security or routing tier (Firewall, API Gateway, or Load Balancer).
- **Load Balancer $\rightarrow$ Data Tier Restriction:** Layer-7 Load Balancers cannot wire directly to raw SQL databases or Object Storage without passing through application servers (`ComputeNode`, `ServerlessNode`, `GPUClusterNode`, or `CacheNode`).
- **Data Persistence Backward Flow Restriction:** Databases, Object Storage, and Read Replicas cannot route backwards into Ingress sources.
- **Dead-Letter Queue Isolation:** Dead-Letter Queues cannot route backwards into Ingress.
- **Interactive Feedback:** Any invalid connection attempt is immediately blocked with an explanatory educational alert toast and visual warning at the target node.

### 4. 🎨 Polish & Responsive Header HUD ([HUDManager.cs](Assets/Scripts/HUDManager.cs))
- **Non-Overlapping Adaptive Layout:** Partitioned top header reserving 270px on the left for the animated `CLOUDOPS DEFENDER` brand card and 265px on the right for navigation (`[MENU]`) and simulation speed controls (`[<<] [||] [>>]`).
- **Dynamic Centered Statistics:** All 6 telemetry indicators (Budget, Traffic RPS, Goodput %, Reputation %, Drops, and Breaches) dynamically scale and center within the available middle region at crisp 15f typography, preventing text or button overlaps across all 16:9, 16:10, and ultrawide resolutions.

### 5. ⚠️ Infrastructure Collapse & Defeat Modal
When infrastructure fails or operating constraints are violated, the game halts simulation time and presents an interactive debrief modal rather than abruptly freezing or exiting:
- **Defeat Triggers:**
  - **Bankruptcy Defeat:** Operating budget falls below -$1,000 (`Budget <= -$1,000`).
  - **SLA Collapse:** Customer reputation drops to 0% due to unhandled packet drops or cyber breaches (`Reputation <= 0%`).
  - **Breach Limit Exceeded:** In Campaign mode, malicious intrusions exceed scenario tolerance (`Breaches > MaxAllowedBreaches`).
  - **SLA Deadline Expired:** In timed Campaign mode, mission duration exceeds deadline (`LevelElapsedTime >= TimeLimitSeconds`).
- **Modal Capabilities & Visual Clarity:**
  - **High-Contrast Deep Navy Backdrop:** Darkened full-screen scrim (`0.015, 0.025, 0.05, 0.94`) with top-sibling priority (`SetAsLastSibling()`) that cleanly covers the viewport.
  - **HUD De-Cluttering:** Automatically hides the bottom quickbar, control hints, node inspector, wave timer, sparkline, and speed buttons so the player's focus is on the failure analysis.
  - **Post-Incident Telemetry Breakdown:** Reports elapsed survival time, total legitimate requests served, peak ingress throughput (RPS), final Goodput SLA compliance, and gross revenue generated.
  - **`[🔄 RESTART LEVEL]` Option:** Restarts the current Campaign level (or reloads the sandbox/survival simulation) and unfreezes simulation time (`Time.timeScale = 1.0f`).
  - **`[🏠 MAIN MENU]` Option:** Returns the player to `MainMenu.unity` to choose another mode or review the Architecture Reference Guide.
  - **Input Safeguards:** Locks out camera panning, keyboard node shortcuts (`[1]`–`[0]`), and cable dragging while the modal is active. Cursor is automatically unlocked and made visible.

---

## 📊 Telemetry & Game Metrics

The simulation features a real-time observability engine via [NetworkTelemetry](Assets/Scripts/NetworkTelemetry.cs) and [HUDManager](Assets/Scripts/HUDManager.cs):

- **💰 Budget:** Operating capital. Increases with successful request completions; decreases with node upkeep costs and security breach penalties.
- **⚡ RPS (Requests Per Second):** Live throughput measurement of network traffic across the topology.
- **📈 Goodput (%):** Ratio of successfully completed legitimate requests relative to total generated requests.
- **⭐ Reputation:** SLA and customer trust rating. Slowly regenerates, but drops rapidly during dropped requests or system breaches.
- **🚫 Drops:** Requests dropped due to unhandled queues or full buffer capacities.
- **⚠️ Breaches:** Malicious attacks that bypassed perimeter security and hit compute servers.

---

## 📁 Project Structure

```
Assets/
├── GridColor.mat        # High-tech cyber grid floor material
├── TechGrid.png         # Seamless 512x512 cyber blueprint grid texture
├── Prefabs/             # Node prefabs (Client, Firewall, Load Balancer, Compute, CDN, Storage, DB, Cache)
├── Scenes/              # Game scenes
│   ├── MainMenu.unity           # Title screen, mode selector, level modal & architecture guide
│   └── SampleScene.unity        # Main interactive 3D simulation scene
├── Scripts/             # Core simulation logic & managers
│   ├── AutoScaler.cs            # Dynamic compute replica auto-scaling & cluster manager
│   ├── BaseNode.cs              # Base abstract class for network nodes
│   ├── CableLink.cs             # Physicalized catenary sagging cables with transceiver plugs
│   ├── CameraController.cs      # Screen-relative panning & sightline zoom
│   ├── CampaignLevel.cs         # ScriptableObject schema for campaign scenarios & objectives
│   ├── CampaignManager.cs       # Persistent singleton managing game modes, level progress & stars
│   ├── CDNNode.cs               # CDN caching node
│   ├── CacheNode.cs             # Redis-style database query cache
│   ├── CircuitBreaker.cs        # CLOSED/OPEN/HALF-OPEN circuit breaker with status LED & fallback
│   ├── ComputeNode.cs           # Backend processing node
│   ├── DatabaseNode.cs          # SQL/NoSQL data persistence layer
│   ├── FirewallNode.cs          # Threat detection & packet filtering
│   ├── HUDManager.cs            # Live telemetry header, quickbar, objective tracker & modals
│   ├── LoadBalancerNode.cs      # Round-robin request router
│   ├── MainMenuManager.cs       # Main menu UI driver, level select modal & reference guide
│   ├── NetworkRequest.cs        # Request payload definition
│   ├── NetworkTelemetry.cs      # System economics & metrics tracker
│   ├── NodePlacementManager.cs  # Player input, node placement & service locking
│   ├── StorageNode.cs           # S3-style object storage node
│   ├── TooltipManager.cs        # Real-time node inspection tooltips
│   ├── TrafficGeneratorNode.cs  # Ingress traffic generator
│   └── TrafficVisualizer.cs     # Real-time packet path visualizer
└── Settings/            # URP and Project configuration assets
    └── Levels/                  # Campaign scenario ScriptableObject assets (Level 1, 2, 3)
```

---

## 🛠️ Unity Editor Manual Setup Guide

Follow these step-by-step instructions in the Unity Editor to configure, test, and tune the resilience systems:

### 1. Enabling Circuit Breakers on Infrastructure Nodes
Circuit Breakers can be attached to any node that routes traffic downstream (e.g., `LoadBalancerNode`, `FirewallNode`, `ApiGatewayNode`) to protect downstream servers from cascading failure:
1. In the **Project** window, navigate to `Assets > Prefabs`.
2. Double-click to open a prefab (e.g., `Load Balancer.prefab` or `Firewall.prefab`).
3. In the **Inspector** window on the right, click **Add Component**.
4. Type and select **`Circuit Breaker`**.
5. Configure the Inspector fields as desired:
   - **Failure Threshold:** `0.5` (trips when 50% of recent deliveries fail).
   - **Consecutive Failures To Trip:** `4` (trips immediately upon 4 consecutive drops).
   - **Cooldown Duration:** `6.0` (stays OPEN shedding traffic for 6 seconds before testing recovery).
   - **Probes Required To Close:** `2` (requires 2 consecutive successful canary probes to reset).
   - **Fallback Node:** *(Optional)* Drag a Dead-Letter Queue or Cache node here, or leave empty to shed traffic safely.
6. Save the prefab (**Ctrl + S**).
7. When you run the game and place the node, notice the physical 3D **LED status sphere** attached to the node:
   - **Green:** Healthy (CLOSED).
   - **Pulsing Red:** Tripped (OPEN, shedding excessive traffic).
   - **Yellow:** Canary probe mode (HALF-OPEN).

### 2. Enabling Dynamic Auto-Scaling on Compute Nodes
Auto-Scaling enables a compute node to dynamically spawn and decommission worker replicas based on real-time traffic demand:
1. In the **Project** window, navigate to `Assets > Prefabs`.
2. Double-click `Compute Node.prefab` to open it in Prefab Mode.
3. Click **Add Component** in the Inspector.
4. Type and select **`Auto Scaler`**.
5. Configure the parameters:
   - **Auto Scaling Enabled:** `true` (checked).
   - **Min Replicas:** `1`.
   - **Max Replicas:** `4`.
   - **Scale Up Threshold:** `0.80` (80% queue saturation).
   - **Scale Down Threshold:** `0.20` (20% queue saturation).
   - **Scale Up Delay:** `4.0` seconds.
   - **Scale Down Delay:** `8.0` seconds.
   - **Replica Cost:** `150`.
   - **Replica Upkeep Per Minute:** `12`.
6. Save the prefab (**Ctrl + S**).
7. In Play Mode, wire a Load Balancer to this Compute Node. When heavy traffic surges push the queue beyond 80% for 4 seconds, the AutoScaler will automatically spawn an adjacent replica compute node, wire all upstream cables and downstream connections, and begin sharing the load!

### 3. Testing Architectural Connection Validation
1. Open `Assets > Scenes > SampleScene.unity` and press **Play (▶️)**.
2. Deploy a **Traffic Generator** `[1]` and a **Database** `[7]`.
3. Attempt to wire the **Traffic Generator directly to the Database** (either by dragging between them or clicking one then the other).
4. **Result:** The connection is rejected, a red warning effect triggers, and an on-screen toast displays:
   > *"Tier Violation: Public Ingress cannot connect directly to internal Databases or Storage. Route through a Firewall, API Gateway, or Load Balancer first."*
5. Deploy a **Compute Node** `[3]`, connect `Traffic Generator -> Load Balancer -> Compute Node -> Database`.
6. **Result:** The connection succeeds cleanly with vibrant cyan catenary cables!

