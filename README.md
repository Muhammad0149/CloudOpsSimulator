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
   Assets > Scenes > SampleScene.unity
   ```
3. Double-click **`SampleScene.unity`** to load the main simulation scene.
4. Press the **Play button (▶️)** at the top of the Unity Editor to start the simulation.

---

## 🎮 Controls & How to Play

### Node Deployment & Interactive Build Dock
You can deploy infrastructure either by clicking the interactive buttons in the **Bottom Build Dock** or by using keyboard hotkeys `[1]`–`[8]`. Each node carries a capital acquisition cost and recurring operational upkeep:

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
- **Interactive Build Dock:** Bottom dock with clickable buttons, node purchase costs, and active state highlights when arming node placement.
- **Live Node Selection Rings:** Selected nodes project an animated holographic circle on the floor plane.
- **Node Inspector Card:** Live slide-out telemetry drawer showing node tier, live queue load, processing speed, upkeep, upgrade button, and decommission button.
- **Interactive Tooltips:** Hovering over nodes in the topology displays live queue capacity (`queue/max`), tier, and operating upkeep without blocking mouse raycasts.

---

## 🧩 Core Architecture & Nodes

1. **[TrafficGeneratorNode](Assets/Scripts/TrafficGeneratorNode.cs):**
   - Emits network requests with defined intervals.
   - Generates both standard traffic and malicious payloads to simulate attacks.

2. **[FirewallNode](Assets/Scripts/FirewallNode.cs):**
   - Evaluates incoming payloads against a configurable detection probability (`DetectionChance`).
   - Blocks and absorbs malicious traffic, preventing breaches while forwarding safe packets.

3. **[LoadBalancerNode](Assets/Scripts/LoadBalancerNode.cs):**
   - Balances heavy incoming request queues using round-robin routing across all connected output targets.

4. **[ComputeNode](Assets/Scripts/ComputeNode.cs):**
   - Acts as the backend server. Successfully processing legitimate requests earns revenue; processing uncaught malicious requests triggers a security breach penalty.

5. **[CDNNode](Assets/Scripts/CDNNode.cs):**
   - Intercepts and caches STATIC traffic with a high hit rate. Misses and other traffic are forwarded downstream.

6. **[StorageNode](Assets/Scripts/StorageNode.cs):**
   - A dedicated node that permanently stores data, terminating STATIC and UPLOAD traffic.

7. **[DatabaseNode](Assets/Scripts/DatabaseNode.cs):**
   - The core data persistence layer, terminating READ, WRITE, and SEARCH queries.

8. **[CacheNode](Assets/Scripts/CacheNode.cs):**
   - Speeds up database queries by caching READ traffic. Misses and writes are passed through to the database.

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
├── Scenes/              # Game scenes (SampleScene.unity)
├── Scripts/             # Core simulation logic & managers
│   ├── BaseNode.cs              # Base abstract class for network nodes
│   ├── CableLink.cs             # Physicalized catenary sagging cables with transceiver plugs
│   ├── CameraController.cs      # Screen-relative panning & sightline zoom
│   ├── CDNNode.cs               # CDN caching node
│   ├── CacheNode.cs             # Redis-style database query cache
│   ├── ComputeNode.cs           # Backend processing node
│   ├── DatabaseNode.cs          # SQL/NoSQL data persistence layer
│   ├── FirewallNode.cs          # Threat detection & packet filtering
│   ├── HUDManager.cs            # Live telemetry header & build quickbar
│   ├── LoadBalancerNode.cs      # Round-robin request router
│   ├── NetworkRequest.cs        # Request payload definition
│   ├── NetworkTelemetry.cs      # System economics & metrics tracker
│   ├── NodePlacementManager.cs  # Player input & node placement
│   ├── StorageNode.cs           # S3-style object storage node
│   ├── TooltipManager.cs        # Real-time node inspection tooltips
│   ├── TrafficGeneratorNode.cs  # Ingress traffic generator
│   └── TrafficVisualizer.cs     # Real-time packet path visualizer
└── Settings/            # URP and Project configuration assets
```
