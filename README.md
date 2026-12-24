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
- **Level 4: Single Point of Failure**
  - **Concept:** Redundancy: backup routes, a second server and fast repairs.
  - **Objective:** Serve 300 requests with $\ge 90\%$ Goodput within 240 s while two cables are cut, a Compute Node and the Database fail, and a Load Balancer leaks memory.
  - **Unlocked Dock:** Traffic Generator, Load Balancer, Compute Node, Database, Cache, Read Replica.
- **Level 5: Black Friday**
  - **Concept:** Absorbing load with a CDN, a Message Queue and auto-scaling.
  - **Objective:** Serve 550 requests with $\ge 88\%$ Goodput within 240 s through three traffic spikes (2.5x, 3.5x and 5x) and a memory leak.
  - **Unlocked Dock:** Traffic Generator, Load Balancer, Compute Node, CDN, Storage, Database, Cache, Message Queue, Serverless.
- **Level 6: Under Siege**
  - **Concept:** Rate limiting, layered security and catching failed requests.
  - **Objective:** Serve 260 requests and block 250 attacks with $\ge 80\%$ Goodput and at most 14 breaches within 240 s, through three growing DDoS bursts, a Database failure and a cable cut.
  - **Unlocked Dock:** Traffic Generator, Load Balancer, Compute Node, Firewall, Database, Cache, Message Queue, Auth IdP, API Gateway, Dead-Letter Queue.
- **Scheduled Incidents (Levels 4–6):** These levels run a fixed list of incidents: the same types at the same times on every attempt. You can only win once all of them are dealt with (**Incidents survived N / M** in the objective tracker). They give you 90 seconds to build instead of 15. See [Live Incidents](#5--live-incidents-node-health--after-action-report).
- **Mission Briefing:** Every level opens with a briefing card (story, objectives, starting budget, available services and an architect's tip). The simulation stays paused until you start the mission.
- **Guided Tutorial (Levels 1–6):** The first time you play a level, the briefing offers **START TUTORIAL** (or **PLAY WITHOUT GUIDE**). The tutorial teaches the level in real time, one step at a time ([TutorialManager.cs](Assets/Scripts/TutorialManager.cs)):
  - A **step card** (bottom-left) explains *what* to build and *why*, with a progress bar and **SKIP TUTORIAL**. Information steps continue with **NEXT** or `Enter`.
  - The **dock slot** or **START button** to use is framed in gold with a bouncing arrow.
  - A **glowing marker** on the grid shows exactly *where* to place each service; placements near it snap onto it.
  - An **animated guide line** shows *which* cable to draw and in which direction.
  - Only the instructed action is allowed (other services, wrong cables and START are refused with a hint), and the preparation timer is frozen until you press START.
  - Steps are checked against the real network every frame: if you sell or undo something the tutorial needs, it steps back.
  - After traffic starts, the tutorial waits for real results (e.g. 8 requests served, 5 attacks blocked) and then shows how to inspect a node. In levels 4–6 it waits for the first incident and frames the fix button when there is something to fix.
  - Finishing (or winning the level) marks the tutorial as done; the briefing then offers **REPLAY TUTORIAL**.
- **Star Rating System (★ ★ ★):** Each level awards 1–3 stars, saved in `PlayerPrefs`. **1 star:** objectives met. The limits for 2 and 3 stars are set per level and shown in the briefing:

  | Level | 3 stars | 2 stars |
  | :--- | :--- | :--- |
  | 1–3 | goodput ≥ 95%, no breaches | goodput ≥ 85%, at most 1 breach |
  | 4 | goodput ≥ 97% | goodput ≥ 93% |
  | 5 | goodput ≥ 99% | goodput ≥ 92% |
  | 6 | goodput ≥ 83%, at most 3 breaches | goodput ≥ 80%, at most 8 breaches |

- **Progressive Unlocking:** Level 1 is always open; each later level unlocks once the previous level has at least one star. The level select shows locked levels, earned stars and a total-stars counter.
- **Service Locking:** Services not permitted in a scenario show a `LOCKED` tag on the build dock and are rejected if armed by hotkey.
- **Fixed Traffic Profile:** Each level defines its own request mix (including the new `InferenceChance` field) and it is applied to every generator you place. Survival waves never override it.
- **Mission Objective Tracker:** Live checklist (√ met / ○ pending / × failed) for requests served, attacks blocked, goodput target, incidents survived, breach limit (only in levels with attacks) and optional budget/time limits. The level clock only runs once traffic has started.
- **Mission Complete Screen:** Animated star reveal, rating explanation, real stats (served, goodput, time, blocked, breaches, revenue) and **NEXT LEVEL** / **REPLAY** / **MAIN MENU**, plus **REPORT** in levels with incidents. On the last level the button reads **FINISH CAMPAIGN**.

### 2. ⚡ Survival Mode (Endless Wave Escalation)
- Starts with a **15-second preparation phase**: no traffic and no upkeep bills while you build. Press **START ►** on the phase card to begin early.
- Waves then advance every 45 seconds: generator traffic grows +25% per wave and the attack share grows from 18% (+2% per wave, capped at 45%).
- From wave 2, **live incidents** break things: cable cuts, memory leaks, traffic spikes and (from wave 3) DDoS bursts. They start about every 34 s and get more frequent, and up to three can overlap in later waves. See [Live Incidents](#5--live-incidents-node-health--after-action-report).
- Requires continuous topological expansion, load balancing, multi-tier caching, and real-time node tier upgrades (T1 $\rightarrow$ T3).

### 3. 🧪 Sandbox Mode (Architecture Lab)
- Unconstrained architecture lab: the budget shows as **∞** (it is topped back up automatically), there is no defeat, and all 17 services are available.
- **Chaos Lab:** nothing breaks at random here. Use the **CUT CABLE**, **LEAK**, **SPIKE** and **DDoS** buttons (left) to break your own design on purpose and see how it copes.

---

## 🎮 Controls & How to Play

### Quick Reference

| Input | Action |
| :--- | :--- |
| `1`–`0`, `Y` `U` `I` `O` `P` `J` `K`, or click a dock slot | Arm a service for placement |
| Left-click the grid | Place the armed service (hold **Shift** to keep it armed) |
| Click node A, then node B | Wire A → B (A stays selected so you can wire several outputs) |
| Drag from node A onto node B | Wire A → B (the preview line turns green/red for valid/invalid) |
| Right-click a node | Context menu: Repair / Splice cable (when needed), Upgrade, Disconnect outputs, Decommission |
| `Del` / `Backspace` | Sell the selected node |
| `R` | Repair the selected node, or splice a cut cable attached to it |
| `L` | Open / close the after-action report |
| `Ctrl` + `Z` | Undo the last placement, wire or upgrade (full refund only within 10 s) |
| `W` `A` `S` `D` / arrows, `Shift` | Pan the camera (faster with Shift) — works while paused |
| Mouse wheel, `F` | Zoom, frame all nodes |
| `Space`, `+` / `−` | Pause / resume, change speed (0.5x – 3x) |
| `H` or `F1` | How-to-play overlay |
| `Esc` / right-click | Cancel placement or selection; with nothing selected, opens the pause menu |

### Node Deployment & Interactive Build Dock
The bottom dock lists all 17 services with hotkey, live price and a coloured accent. Hovering a slot shows its description; prices turn red when you can't afford them. The slots resize so the whole dock fits on screen; only on very narrow windows does it fall back to scrolling (mouse wheel or the `‹` / `›` buttons). A one-line **coach hint** above the dock tells new players what to do next (place a generator → deploy services → wire them → press START); it is hidden while the guided tutorial is running.

| Key / Button | Node Type | Purchase Cost | Base Upkeep | Description |
| :--- | :--- | :--- | :--- | :--- |
| **`[1]`** | **Traffic Generator** | **Free** ($0) | $0/min | Internet clients emitting a weighted mix of 7 request types, including attacks. |
| **`[2]`** | **Load Balancer** | **$150** | $10/min | Spreads traffic round-robin, sending each request type to the best downstream target. |
| **`[3]`** | **Compute Node** | **$200** | $15/min | Application server. Passes data requests on; can run Search and Inference itself. |
| **`[4]`** | **Firewall** | **$150** | $10/min | Blocks 85% of attacks on arrival and forwards clean traffic. |
| **`[5]`** | **CDN** | **$250** | $20/min | Serves 95% of STATIC requests instantly ("HIT"); misses go downstream. |
| **`[6]`** | **Storage** | **$300** | $20/min | Terminal store that completes STATIC and UPLOAD requests. |
| **`[7]`** | **Database** | **$350** | $30/min | Terminal store that completes READ, WRITE and SEARCH queries. |
| **`[8]`** | **Cache** | **$200** | $15/min | Answers 80% of READ queries; misses and writes pass through. |
| **`[9]`** | **Message Queue** | **$200** | $15/min | 100-slot buffer that gives requests +15 s of deadline and feeds workers as they free up. |
| **`[0]`** | **GPU Cluster** | **$400** | $35/min | Completes INFERENCE requests with a 1.5x revenue bonus. |
| **`[Y]`** | **Search Engine** | **$300** | $25/min | Completes SEARCH queries far faster than a database. |
| **`[U]`** | **Identity Provider** | **$220** | $18/min | Authentication gate that rejects 90% of attacks. |
| **`[I]`** | **API Gateway** | **$200** | $15/min | Token-bucket rate limiter: excess traffic gets HTTP 429 (small reputation cost) instead of a drop. |
| **`[O]`** | **Serverless Function** | **$100** | $2/min | Pay-per-call compute ($0.04 per call) with cold starts after 6 s idle. |
| **`[P]`** | **Dead-Letter Queue** | **$180** | $12/min | Catches requests that would be dropped. Wired to a worker it retries them (up to 2 times); otherwise it parks them for a small fee and a tiny reputation recovery. |
| **`[J]`** | **Pub/Sub Topic** | **$220** | $15/min | Fan-out: copies each message to every subscriber. Copies add load but no extra revenue. |
| **`[K]`** | **Read Replica** | **$250** | $20/min | Completes READ queries; forwards other types to a connected primary. |

- **Placement:** The ghost preview pulses green where placement is valid and red where it is blocked (too close to another node, or not enough budget). The price shown on the dock is exactly what is charged.
- **Node Inspector:** Clicking a node opens an inspector with its description, a live queue bar, throughput, upkeep, lifetime stats (served / routed / dropped / blocked / breaches), its outputs, health (when damaged), circuit-breaker and auto-scaler state, and **REPAIR** (when needed), **UPGRADE**, **UNWIRE** and **SELL** buttons.
  - **Upgrade (T1 → T2 → T3):** +40% processing speed and +50% queue capacity for `PurchaseCost × 0.75 × Tier`.
  - **Sell:** Refunds `PurchaseCost × 0.60 × Tier` (down to half of that for a badly damaged node) and removes every cable to and from the node.
- **Routing:** Every routing node sends each request to outputs that *serve* that type first, then to outputs that merely *accept* it, round-robin, spilling over to the next target when one is full. Only when nothing can take it is the request sent to a Dead-Letter Queue or dropped.
- **Deadlines (SLOs):** Static 4 s, Read 5 s, Write 6 s, Search 6 s, Upload 8 s, Inference 9 s. A request still queued past its deadline is dropped.
- **Cables & Packets:** Cables sag between surface-mounted plugs and shift cyan → amber → red as the target's queue fills. Packets travel along the actual cable curve at a steady speed (about 0.5–1.6 s per cable) with a glow and a short trail (pooled, capped at 400 on screen).
- **Reading the traffic:** Every request type has its own **shape and colour**, used for the packets, the HUD legend, the help screens and node labels, so types can be told apart even without colour:

  | Shape | Type | Shape | Type |
  | :---: | :--- | :---: | :--- |
  | ● | Static (green) | ○ | Search (cyan) |
  | ■ | Read (blue) | × | Malicious (red, spinning) |
  | ♦ | Write (orange) | ◊ | Inference (fuchsia) |
  | ▲ | Upload (yellow) | | |

- **Node labels:** Each node shows its name and tier, a queue bar, and above the name a row of shapes for the request types that flowed through it in the last few seconds. A thin health bar appears along the bottom edge while the node is damaged. The tooltip and inspector show the same **traffic mix** with percentages.

### Defeat & Game-Over Conditions
- **Bankruptcy:** Operating capital drops below **-$1,000**.
- **SLA Collapse:** Reputation reaches **0%**.
- **Campaign only:** More breaches than the level allows, or the optional time limit expires.
- The game-over screen shows time survived, wave reached, requests served, goodput, drops, blocks, breaches, peak traffic, revenue and upkeep, plus the **last drop reason** and **last breached node** to explain what went wrong. Buttons: **TRY AGAIN** / **RETRY LEVEL**, **INCIDENT REPORT** (if there were any incidents) and **MAIN MENU**.

### Command HUD
- **Top bar:** Brand and current mode; stat chips for Budget (with net income per minute), Traffic, Goodput (coloured against the level's target), Reputation, Drops (+ HTTP 429 count) and Breaches (+ blocked count); speed controls (`«` `||` `»`), help (`?`) and **MENU** (pause menu).
- **Phase card (top-left):** Preparation countdown with **START ►**, the current wave with difficulty and next-wave timer, or the campaign clock and progress bar.
- **Incident list (left, Survival and Sandbox):** Every warning and active incident with a countdown and a one-click fix. Click an entry to jump to the problem. **REPORT** opens the after-action report.
- **Traffic card (top-right):** 60-second ingress sparkline with current/peak traffic and a legend showing each request type's packet shape, colour and reward.
- **Alerts:** Stacked toasts colour-coded as info, success, warning or danger; repeated messages merge into one with a ×N counter.
- **Pause menu (Esc / MENU):** Resume, How to Play, Incident Report, Save / Load (Survival and Sandbox), Restart, Main Menu. Opening any menu pauses the simulation and blocks world input; closing it restores the previous speed.
- **Help overlay (H / F1 / ?):** Controls, request types with destinations and rewards, and the core rules. Shown automatically the first time you play.
- **Tooltips:** Hovering a node shows its type, description, live queue, rate, upkeep and outputs; it lights the node up and stays on screen.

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
Enforced when wiring in [NodePlacementManager.cs](Assets/Scripts/NodePlacementManager.cs). Invalid attempts are rejected with an explanatory alert, and the drag preview line turns red before you release:
- **No self-links or duplicates.**
- **Nothing routes into a Traffic Generator** — generators are ingress sources only.
- **No two-node loops** (A → B when B → A already exists).
- **Terminal data stores (Database, Storage) never forward** — they complete requests.
- **Ingress → Data tier:** A Traffic Generator cannot connect straight to a Database, Read Replica, Storage or Search Engine; route through a Firewall, API Gateway or Load Balancer first.
- **Load Balancer → Data tier:** A Load Balancer cannot wire straight to a Database or Storage; put Compute, Serverless or a Cache in between.
- **Dead-Letter Queues** may only re-drive into Compute, Serverless or a Message Queue.

### 4. 🎨 Resolution-Independent UI ([HUDManager.cs](Assets/Scripts/HUDManager.cs), [UIFactory.cs](Assets/Scripts/UIFactory.cs))
- Both scenes scale the UI from a 1920×1080 reference (`CanvasScaler` → *Scale With Screen Size*, match 0.5), so the layout looks the same on 1080p, 1440p, 4K and ultrawide. The build dock stretches with the screen and sizes its slots so all 17 fit without clipping.
- `UIFactory` provides the shared palette, procedurally generated sprites (rounded panels, circles, stars, soft glows) and builders for panels, text and buttons. No art assets are needed, and the UI only uses characters that exist in the default TextMesh Pro font (the old emoji and ★ glyphs rendered as empty boxes).

### 5. 🔥 Live Incidents, Node Health & After-Action Report
([IncidentManager.cs](Assets/Scripts/IncidentManager.cs), [BaseNode.Health.cs](Assets/Scripts/BaseNode.Health.cs), [IncidentReport.cs](Assets/Scripts/IncidentReport.cs))

Random in Survival, triggered by you in Sandbox, and scheduled in campaign levels 4–6. Levels 1–3 have none.

**Incidents.** Each one is announced 7 seconds ahead (3 in Sandbox) with an amber **!** badge over the target. The badge turns red when the incident starts and blue while it is being fixed.

| Incident | What happens | What to do |
| :--- | :--- | :--- |
| **Cable cut** | Nothing can be sent along the cable. Unplugging and re-plugging it doesn't help. | Splice it ($40, 2 s). It recovers by itself after 25 s. |
| **Memory leak** | The node loses 4 health per second until it goes offline. | Restart it (repair). |
| **Traffic spike** | Every generator sends 2.2x the requests for 15 s. | Have spare capacity or a Message Queue. |
| **DDoS burst** | 1.8x requests and far more attacks for 10 s. | Layer a Firewall and an Identity Provider. |
| **Hardware failure** | A node goes offline without being overloaded (campaign levels only). | Repair it, or let traffic use another route. |
| **Node offline** | A node reached 0 health, usually from overload. | Repair it, or let traffic use another route. |

- **Prevention:** Fixing the target of a cable or leak warning before it starts prevents the incident.

**Node health.**
- An **overloaded** node (queue at least 85% full, or requests timing out in it) loses 2 health per second. Message Queues and Dead-Letter Queues don't wear from load, and keep their messages through an outage.
- Below **70%** health a node slows down, to 40% of its speed just before failing.
- At **0%** it goes **offline** and loses its queue (requests go to a connected Dead-Letter Queue if there is one). Routers send traffic to other working outputs.
- **Repair** (`R`, inspector, incident list or right-click) restores full health in 2.5 s, or 4 s from offline. It costs up to `25% of price × Tier` depending on damage, plus 15% of the price if offline (minimum $10).
- An offline node restarts **by itself** after 25 s at 50% health, so you are never stuck without money.

**After-action report** (`L`, the REPORT button, the pause menu or the game-over screen): incidents prevented, fixed and self-recovered, average time to notice and to fix, a timeline of the last 8 incidents, and up to four concrete design changes (e.g. which node was the only route for its traffic).

### 6. 💾 Save & Load
([SaveManager.cs](Assets/Scripts/SaveManager.cs), [SaveSystem.cs](Assets/Scripts/SaveSystem.cs), [SaveData.cs](Assets/Scripts/SaveData.cs), [SaveListView.cs](Assets/Scripts/SaveListView.cs))

Survival and Sandbox each have **three save slots and one autosave**. Campaign levels only take a few minutes and can't be saved part-way; your stars are kept as before.

- **Save or load while playing:** press `Esc` and choose **SAVE / LOAD**. Overwriting, deleting and loading ask you to press the button a second time.
- **Continue from the main menu:** if a mode has saved games, clicking **SURVIVAL** or **SANDBOX** lists them, with **NEW GAME** below. Otherwise the mode starts straight away.
- **Autosave:** every 60 seconds, and when you restart, return to the main menu or quit. It is paused while a menu is open. A new game replaces the previous autosave of that mode.
- **Defeat:** losing a Survival run deletes that run's autosave. Your three slots are kept.
- **What is saved:** nodes, tiers, cables, auto-scaled copies, waiting requests, health and repairs, circuit breakers, budget, reputation, statistics, the wave, and all incidents including open ones. The undo history is not saved.
- **After loading**, the game is paused with every node in view. Press `Space` to continue.
- **Files:** JSON in the `Saves` folder of Unity's persistent data path (on Windows `%USERPROFILE%\AppData\LocalLow\DefaultCompany\CloudOps Simulator\Saves`). Damaged files, or files from a newer version, are shown as such and can only be deleted.

### 7. ⚠️ Infrastructure Collapse & Defeat Modal
See **Defeat & Game-Over Conditions** above. When the game ends, the simulation freezes, the gameplay HUD is hidden, and all world input (camera, hotkeys, wiring, undo) is locked until you choose an option.

---

## 📊 Telemetry & Game Metrics

The simulation features a real-time observability engine via [NetworkTelemetry](Assets/Scripts/NetworkTelemetry.cs) and [HUDManager](Assets/Scripts/HUDManager.cs):

- **💰 Budget:** Operating capital. Increases with served requests; decreases with upkeep (charged every 5 s once traffic has started) and breach penalties (-$25). The chip also shows **net income per minute** (rolling 60 s revenue minus current upkeep). Refunds from selling or undo are not counted as revenue.
- **⚡ Traffic:** Requests generated per second, with a 60 s sparkline and peak value.
- **📈 Goodput (%):** Served ÷ (served + dropped + breached + throttled). Blocked attacks and parked dead letters don't count against you.
- **⭐ Reputation:** Customer trust. Regenerates +0.5/s; -0.5 per drop, -0.1 per HTTP 429, -5 per breach. Dropped or timed-out *attacks* cost nothing.
- **🚫 Drops:** Legitimate requests lost to full queues, missed deadlines or missing routes. The last reason is kept for the game-over screen.
- **⚠️ Breaches:** Attacks that reached an internal service.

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
│   ├── ApiGatewayNode.cs        # Token-bucket rate limiter (HTTP 429)
│   ├── AuthNode.cs              # Identity provider (blocks 90% of attacks)
│   ├── AutoScaler.cs            # Compute replica auto-scaling
│   ├── BaseNode.cs              # Base class: queue, routing, outcomes, labels, node registry
│   ├── BaseNode.Save.cs         # Saving and restoring one node
│   ├── BaseNode.Health.cs       # Wear, memory leaks, going offline, repair & automatic restart
│   ├── CableLink.cs             # Cable registry + catenary cables that packets follow
│   ├── CameraController.cs      # Screen-relative panning, zoom & zoom-to-fit
│   ├── CampaignLevel.cs         # ScriptableObject schema for campaign scenarios & objectives
│   ├── CampaignManager.cs       # Persistent game mode, level progress, unlocking & stars
│   ├── CDNNode.cs / CacheNode.cs / DatabaseNode.cs / StorageNode.cs / ReadReplicaNode.cs / SearchEngineNode.cs
│   ├── CircuitBreaker.cs        # CLOSED/OPEN/HALF-OPEN breaker with status LED & fallback
│   ├── ComputeNode.cs / GPUClusterNode.cs / ServerlessNode.cs
│   ├── DeadLetterQueueNode.cs / MessageQueueNode.cs / PubSubNode.cs
│   ├── FirewallNode.cs          # Edge attack filtering (85%)
│   ├── HUDManager.cs            # Top bar, phase card, objectives, traffic card, alerts, inspector, dock
│   ├── HUDManager.Incidents.cs  # Incident list, chaos buttons, repair button & after-action report
│   ├── HUDManager.Overlays.cs   # Pause menu, help, campaign briefing, game over & victory screens
│   ├── HUDManager.Saves.cs      # In-game save / load screen
│   ├── IncidentManager.cs       # Schedules, applies and resolves incidents; keeps their history
│   ├── IncidentReport.cs        # Builds the after-action report text
│   ├── LoadBalancerNode.cs      # Type-aware round-robin router
│   ├── MainMenuManager.cs       # Main menu, level select (unlocking + stars) & guide
│   ├── NetworkRequest.cs        # Request model + per-type reward, deadline, colour, destination
│   ├── NetworkTelemetry.cs      # Economy, metrics, speed/pause, defeat conditions
│   ├── NodePlacementManager.cs  # Placement, ghost preview, wiring rules, context menu
│   ├── SaveData.cs              # Save file format (plain data classes)
│   ├── SaveListView.cs          # List of saved games (main menu & pause menu)
│   ├── SaveManager.cs           # Captures and rebuilds a session, autosave
│   ├── SaveSystem.cs            # Reads & writes save files
│   ├── TooltipManager.cs        # Hover tooltips + node hover highlight
│   ├── TrafficGeneratorNode.cs  # Ingress traffic generator
│   ├── TrafficVisualizer.cs     # Pooled, shape-coded packets travelling along cables
│   ├── TutorialManager.cs       # Real-time guided tutorial (step card, markers, guide lines)
│   ├── UIFactory.cs             # Shared UI palette, generated sprites & widget builders
│   ├── UndoManager.cs           # Ctrl+Z for placement, wiring & upgrades
│   ├── VFXManager.cs            # Particle bursts & floating text (shared materials, rate-limited)
│   └── WaveManager.cs           # Preparation phase & survival wave escalation
└── Settings/            # URP and Project configuration assets
    └── Levels/                  # Campaign scenario ScriptableObject assets (Level 1–6)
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
4. **Result:** The connection is rejected, an "INVALID" marker appears over the target, and an alert explains why:
   > *"Tier violation: public ingress cannot reach the data tier directly. Route through a Firewall, API Gateway or Load Balancer first."*
5. Deploy a **Compute Node** `[3]`, connect `Traffic Generator -> Load Balancer -> Compute Node -> Database`.
6. **Result:** The connection succeeds cleanly with vibrant cyan catenary cables!

### 4. Tuning Incidents
Incidents need no setup: `WaveManager` creates an `IncidentManager` with default values when the scene starts. To change the values:
1. Open `Assets > Scenes > SampleScene.unity`.
2. In the **Hierarchy**, select the object that has the **Wave Manager** component.
3. In the **Inspector**, click **Add Component** and select **`Incident Manager`**.
4. Adjust the fields, for example **First Wave**, **Early Interval** / **Late Interval** (seconds between incidents), **Warning Seconds** or **Splice Cost**.
5. Save the scene (**Ctrl + S**).

To use incidents in a campaign level:
1. In the **Project** window, open `Assets > Settings > Levels` and select the level asset.
2. In the **Inspector**, tick **Enable Incidents**.
3. Leave the **Incidents** list empty for random incidents, or press **+** to schedule fixed ones. Each entry has:
   - **Type**: Cable Cut, Memory Leak, Traffic Spike, Ddos Burst or Node Failure.
   - **At Seconds**: when the warning appears, counted from the start of traffic.
   - **Target**: the dock index of the service to hit (0 Generator, 1 Load Balancer, 2 Compute, 3 Firewall, 4 CDN, 5 Storage, 6 Database, 7 Cache, 8 Message Queue, 9 GPU, 10 Search, 11 Identity Provider, 12 API Gateway, 13 Serverless, 14 Dead-Letter Queue, 15 Pub/Sub, 16 Read Replica), or `-1` for any. For a cable cut, this is where the cable starts.
   - **Cable To**: for a cable cut, the service at the other end (`-1` = any).
   - **Strength**: traffic multiplier for spikes and DDoS bursts (`0` = default).
4. Optionally set **Preparation Seconds** and the **Three Star** / **Two Star** limits, then save the project (**Ctrl + S**).

To add another campaign level:
1. In the **Project** window, select a level in `Assets > Settings > Levels`, press **Ctrl + D** and edit the copy. Give it the next **Level Number**.
2. Open `Assets > Scenes > MainMenu.unity` and select the object that has the **Campaign Manager** component.
3. Drag the new asset to the end of the **Levels** list and save the scene (**Ctrl + S**). Levels 4–6 are already in the list.

### 5. Save System Notes
Saving needs no setup: `WaveManager` creates a `SaveManager` when the scene starts. To change how often the game autosaves, add a **`Save Manager`** component to the object with the **Wave Manager** in `SampleScene.unity`, set **Autosave Seconds** and save the scene.

When you add something to a node or manager that must survive a reload:
1. Add a field to the matching class in `SaveData.cs`.
2. Fill it in that class's `CaptureState` and read it back in `RestoreState`.
3. Files saved earlier load with the field's default value. If that isn't good enough, raise `SaveGame.CurrentVersion` and handle the old version in `SaveSystem.Read`.

New node types are saved automatically once they are in `NodePlacementManager.ServiceTypes`. Add new ones at the end of the list: saves store the position in it.

### 6. Main Menu Note
`MainMenu.unity` still contains an older copy of the menu that was saved into the scene. `MainMenuManager` deletes and rebuilds it every time the scene starts, so you don't need to do anything. If you want the editor's Scene view to match the game, you can optionally delete the `MainMenuRoot`, `LevelSelectModal` and `GuideModal` objects under the menu's Canvas and save the scene.

### 6. Resetting Campaign Progress
Stars, finished tutorials and the "seen help" flag are stored in `PlayerPrefs`. To reset them, use **Edit > Clear All PlayerPrefs** in the Unity Editor.
