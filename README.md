# 🛡️ CloudOps Simulator — Interactive Cloud Architecture & Cyber Defense Simulation

**CloudOps Simulator** is an educational simulation game developed in Unity (C#) as a Final Year Project (FYP). The project gamifies distributed cloud systems and cybersecurity defense concepts, allowing players to design, scale, and protect virtual cloud topologies against dynamic traffic loads, server bottlenecks, and cyber attacks in real time.

---

## 📋 Table of Contents
- [Prerequisites](#-prerequisites)
- [How to Clone and Open the Project](#-how-to-clone-and-open-the-project)
- [Controls & How to Play](#-controls--how-to-play)
- [Attack Types](#-attack-types)
- [Main Menu, Guide & Settings](#-main-menu-guide--settings)
- [HCI principles in CloudOps](Docs/HCI.md) (separate page with screenshots)
- [User test](Docs/UserTest.md) (tasks, observation sheet and questionnaire to print)
- [Core Architecture & Nodes](#-core-architecture--nodes)
- [Telemetry & Game Metrics](#-telemetry--game-metrics)
- [Project Structure](#-project-structure)

---

## ⚙️ Prerequisites

Before getting started, make sure you have the following installed:

- **Git:** [Download Git](https://git-scm.com/)
- **Unity Hub:** [Download Unity Hub](https://unity.com/download)
- **Unity Editor Version:** `6000.4.0f1` (Unity 6)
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
4. Press the **Play button (▶️)** at the top of the Unity Editor to launch the Main Menu, select a mode (Campaign, Survival, Sandbox), or open the **Guide** or **Settings**.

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
- Attacks start with bot floods and injection. **Password guessing** joins in wave 3 and **malware** in wave 5. See [Attack Types](#-attack-types).
- From wave 2, **live incidents** break things: cable cuts, memory leaks, traffic spikes and (from wave 3) DDoS bursts. They start about every 34 s and get more frequent, and up to three can overlap in later waves. See [Live Incidents](#5--live-incidents-node-health--after-action-report).
- Malware that gets in can bring **ransomware**, which spreads from service to service. See [Ransomware](#ransomware).
- Requires continuous topological expansion, load balancing, multi-tier caching, and real-time node tier upgrades (T1 $\rightarrow$ T3).

### 3. 🧪 Sandbox Mode (Architecture Lab)
- Unconstrained architecture lab: the budget shows as **∞** (it is topped back up automatically) unless you set a limit, there is no defeat, and all 17 services are available.
- **Chaos Lab** (left): break your own design on purpose with **CUT** (a cable), **LEAK** (memory), **CRASH** (a service), **SPIKE**, **DDoS** and **RANSOM** ([ransomware](#ransomware)).
- **Sandbox Controls** (below it): change the traffic, the incidents and the rules while the game runs. Every change applies at once. Click the title to fold the panel away.

| Tab | Setting | Range (default) |
| :--- | :--- | :--- |
| **Traffic** | Requests per second of each generator | 0–20 (2) |
| | Growth every 45 s | 0–100% (steady) |
| | Mix: weight of each of the seven request types, attacks (**Malicious**) included. The number shown is the resulting share. | 0–100 each |
| | Ready-made mixes: **NORMAL**, **SHOP**, **MEDIA**, **AI**, **ATTACK** | (NORMAL) |
| **Attacks** | Mix: weight of each [attack type](#-attack-types) | 0–100 each (35 / 25 / 25 / 15) |
| | How many of each type the Firewall and the Identity Provider stop | 0–100% (see Attack Types) |
| **Incidents** | Random incidents per minute, at most 4 open at a time | 0–12 (off) |
| | Chance of each type: cable cut, memory leak, server crash, traffic spike, DDoS attack, ransomware. Ransomware at 0 also stops malware from bringing it. | 0–100 each (equal) |
| | Strength of spikes and DDoS attacks, also for the buttons | x1.5–x5 (x2) |
| | How long both last | 5–60 s (15 s) |
| **Rules** | Time limits of requests | 50–300% (100%) |
| | Packet animation speed (looks only) | 25–300% (100%) |
| | Overloaded services wear out or stay healthy | (wear out) |
| | Money: unlimited, or start again with $1k, $5k or $20k. There is no defeat either way. | (unlimited) |

- **RESTART STATS** sets goodput, drops, breaches and the other counters back to zero, so you can measure one change on its own. **DEFAULTS** resets every setting.
- The settings are kept on **Restart** and stored in sandbox saves. A new sandbox starts with the defaults.
- With growth on, one generator never sends more than 50 requests per second (spikes and DDoS attacks come on top). Place more generators for more.

---

## 🎮 Controls & How to Play

### Quick Reference
These are the default keys. You can change them in **Settings > Controls**.

| Input | Action |
| :--- | :--- |
| `1`–`0`, `Y` `U` `I` `O` `P` `J` `K`, or click a dock slot | Arm a service for placement |
| Left-click the grid | Place the armed service (hold **Shift** to keep it armed) |
| Click node A, then node B | Wire A → B (A stays selected so you can wire several outputs) |
| Drag from node A onto node B | Wire A → B (the preview line turns green/red for valid/invalid) |
| Right-click a node | Context menu: Repair / Splice cable (when needed), Upgrade, Disconnect outputs, Decommission |
| `Del` / `Backspace` | Sell the selected node |
| `R` | Repair the selected node, or splice a cut cable attached to it |
| `Q` | Isolate or reconnect the selected node (during a ransomware outbreak) |
| `L` | Open / close the after-action report |
| `M` | Open / close finances & metrics |
| `Ctrl` + `Z` | Undo the last placement, wire or upgrade (full refund only within 10 s) |
| `W` `A` `S` `D` / arrows, `Shift` | Pan the camera (faster with Shift) — works while paused |
| Mouse wheel, `F` | Zoom, frame all nodes |
| `Space`, `+` / `−` | Pause / resume, change speed (0.5x – 3x) |
| `H` or `F1` | Guide |
| `Esc` / right-click | Cancel placement or selection; with nothing selected, opens the pause menu |

### Node Deployment & Interactive Build Dock
The bottom dock lists all 17 services with hotkey, live price and a coloured accent. Hovering a slot shows its description; prices turn red when you can't afford them. The slots resize so the whole dock fits on screen; only on very narrow windows does it fall back to scrolling (mouse wheel or the `‹` / `›` buttons). A one-line **coach hint** above the dock tells new players what to do next (place a generator → deploy services → wire them → press START); it is hidden while the guided tutorial is running.

| Key / Button | Node Type | Purchase Cost | Base Upkeep | Description |
| :--- | :--- | :--- | :--- | :--- |
| **`[1]`** | **Traffic Generator** | **Free** ($0) | $0/min | Internet clients emitting a weighted mix of 7 request types, including attacks. |
| **`[2]`** | **Load Balancer** | **$150** | $10/min | Spreads traffic round-robin, sending each request type to the best downstream target. |
| **`[3]`** | **Compute Node** | **$200** | $15/min | Application server. Passes data requests on; can run Search and Inference itself. |
| **`[4]`** | **Firewall** | **$150** | $10/min | Blocks nearly all bot floods and injection, and most malware. Misses most password guessing. |
| **`[5]`** | **CDN** | **$250** | $20/min | Serves 95% of STATIC requests instantly ("HIT"); misses go downstream. |
| **`[6]`** | **Storage** | **$300** | $20/min | Terminal store that completes STATIC and UPLOAD requests. |
| **`[7]`** | **Database** | **$350** | $30/min | Terminal store that completes READ, WRITE and SEARCH queries. |
| **`[8]`** | **Cache** | **$200** | $15/min | Answers 80% of READ queries; misses and writes pass through. |
| **`[9]`** | **Message Queue** | **$200** | $15/min | 100-slot buffer that gives requests +15 s of deadline and feeds workers as they free up. |
| **`[0]`** | **GPU Cluster** | **$400** | $35/min | Completes INFERENCE requests with a 1.5x revenue bonus. |
| **`[Y]`** | **Search Engine** | **$300** | $25/min | Completes SEARCH queries far faster than a database. |
| **`[U]`** | **Identity Provider** | **$220** | $18/min | Blocks nearly all password guessing and most malware, and about half of the rest. |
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
  | ■ | Read (blue) | × ▼ □ ¤ | Attacks (red, see [Attack Types](#-attack-types)) |
  | ♦ | Write (orange) | ◊ | Inference (fuchsia) |
  | ▲ | Upload (yellow) | | |

- **Node labels:** Each node shows its name and tier, a queue bar, and above the name a row of shapes for the request types that flowed through it in the last few seconds. A thin health bar appears along the bottom edge while the node is damaged. The tooltip and inspector show the same **traffic mix** with percentages.

### Defeat & Game-Over Conditions
- **Bankruptcy:** Operating capital drops below **-$1,000**.
- **SLA Collapse:** Reputation reaches **0%**.
- **Campaign only:** More breaches than the level allows, or the optional time limit expires.
- The game-over screen shows time survived, wave reached, requests served, goodput, drops, blocks, breaches, peak traffic, revenue and upkeep, plus the **last drop reason** and **last breached node** to explain what went wrong, and **WHAT TO TRY** with advice that fits the cause. Buttons: **TRY AGAIN** / **RETRY LEVEL**, **INCIDENT REPORT** (if there were any incidents), **METRICS** and **MAIN MENU**.

### Command HUD
- **Top bar:** Brand and current mode; stat chips for Budget (with net income per minute), Traffic, Goodput (coloured against the level's target), Reputation, Drops (+ HTTP 429 count) and Breaches (+ blocked count); speed controls (`«` `||` `»`), finances & metrics (`$`), help (`?`) and **MENU** (pause menu).
- **Phase card (top-left):** Preparation countdown with **START ►**, the current wave with difficulty and next-wave timer, or the campaign clock and progress bar.
- **Incident list (left, Survival and Sandbox):** Every warning and active incident with a countdown and a one-click fix. Click an entry to jump to the problem. **REPORT** opens the after-action report.
- **Traffic card (top-right):** 60-second ingress sparkline with current/peak traffic, a legend showing each request type's packet shape, colour and reward, and the attacks blocked / got in per type.
- **Early warnings (right, below the traffic card):** What is about to go wrong, in how many seconds, and a button that fixes it. The card is hidden while everything is fine. See [Early Warnings](#7--early-warnings).
- **Alerts:** Stacked toasts colour-coded as info, success, warning or danger; repeated messages merge into one with a ×N counter.
- **Pause menu (Esc / MENU):** Resume, Guide, Incident Report, Finances & Metrics, Save / Load (Survival and Sandbox), Settings, Restart, Main Menu. Keys that do the same are shown on the buttons. Opening any menu pauses the simulation and blocks world input; closing it restores the previous speed.
- **Guide (H / F1 / ?):** The same guide as in the main menu (see below). Shown automatically the first time you play.
- **Sound:** Placing, wiring, upgrading, repairing and selling each have their own sound, and so have refused actions, served and lost requests, blocked attacks, breaches, yellow and red alerts, victory and defeat. Traffic sounds get quieter when there is a lot of traffic. The music steps back while a menu is open.
- **Tooltips:** Hovering a node shows its type, description, live queue, rate, upkeep and outputs; it lights the node up and stays on screen.

---

## 🛡 Attack Types

Every malicious request is one of four types. All are red, and each has its own packet shape. ([AttackType.cs](Assets/Scripts/AttackType.cs))

| | Type | Firewall stops | Identity Provider stops | If it gets in |
| :---: | :--- | :---: | :---: | :--- |
| × | **Bot flood** | 97% | 60% | -$10, -2% reputation |
| ▼ | **Injection** | 96% | 50% | -$50, -8% reputation |
| □ | **Password guessing** | 30% | 98% | -$25, -5% reputation |
| ¤ | **Malware** (spiky disc on the cables) | 80% | 80% | -$25, -5% reputation, and the service loses 20% health where services can break. It never goes offline from this damage alone. In Survival and Sandbox, about 1 in 3 brings [ransomware](#ransomware). |

- Both services in a row stop about 98 of 100 attacks. Either one alone lets more than 1 in 5 through when all types occur.
- A **DDoS attack** adds bot floods only.
- The traffic card (top right) counts what was blocked and what got in, per type. The first breach of each type tells you what stops it, and the after-action report names the type that got in most often.
- **Where they occur:** Survival adds types over time (waves 1, 3 and 5). Level 3 has floods, injection and password guessing, and level 6 has all four. Other levels set theirs with `AttackMix` in the level asset. In Sandbox you choose.

## 🧭 Main Menu, Guide & Settings

The main menu starts Campaign, Survival and Sandbox and opens the guide and the settings. The network on the right is live: its packets use the same shapes and colours as in the game.

### Guide
| Tab | What it shows |
| :--- | :--- |
| **Basics** | The five steps of playing and all controls, with your own keys |
| **Requests** | Each request type: what completes it, what it earns and its time limit |
| **Services** | Each of the 17 services: what it does, when to use it, price, upkeep, speed, waiting room and its usual neighbours |
| **Example networks** | Six networks you can copy, with price, strengths and weak points |

### Settings
Also in the pause menu. Everything is remembered between sessions.

| Tab | Options |
| :--- | :--- |
| **Display** | Full screen or windowed, resolution, V-Sync, brightness (50–150%) |
| **Audio** | Master, music and sound effects volume. Moving the effects slider plays a sample |
| **Controls** | Every key. Click one and press the new key. If that key was taken, the two actions swap |
| **Accessibility** | Interface size (small, normal, large), colour-blind friendly colours, reduced motion. A preview shows the colours |

- **Changing the display:** choose a mode and resolution and press **APPLY**. Unless you press **KEEP**, the old setting returns after 12 seconds.
- **In the Unity Editor**, display mode and resolution can't be changed. Test them in a build.
- `Esc`, `Enter` and the mouse always work the same way, and undo is always `Ctrl` plus a key.
- **LARGE** is limited to what fits the window. The settings say so when that happens.

### Using the menus
- **By keyboard:** the arrow keys or `Tab` move a white frame, `Enter` presses the framed button, left / right changes a slider and `Esc` goes back. The keys are listed at the bottom right of every menu.
- **Questions before a loss:** the game asks before restarting or leaving a campaign level, overwriting, loading or deleting a save, starting over an autosave, resetting all keys and quitting. It says what is lost and starts on the safe answer.
- **Autosaved** appears under the game's name after each autosave.

The principles behind this, with screenshots and a five-minute demonstration, are in [Docs/HCI.md](Docs/HCI.md). To check them with real players, use [Docs/UserTest.md](Docs/UserTest.md).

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
    - Layer-7 Identity Provider (OAuth/Cognito) filtering credential attacks and unauthorized tokens (98% of password guessing).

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
- `InterfaceScale` adds the interface size from the settings to this. Call `InterfaceScale.Attach(canvas)` for a new canvas.
- Use `UIFactory.Emerald` / `Amber` / `Rose` (or `HexGood` / `HexWarn` / `HexBad`) for states and `RequestTypeInfo` for request colours. They come from `GamePalette` and follow the colour-blind setting.
- For pulsing effects use `GameSettings.MotionTime` instead of `Time.unscaledTime`, so that **Reduce motion** stops them.
- Change scenes with `SceneLoader.Load`, and ask before a loss with `ConfirmDialog.Show`.
- `UIFactory` provides the shared palette, procedurally generated sprites (rounded panels, circles, stars, soft glows) and builders for panels, text and buttons. No art assets are needed.
- **Font:** [Inter](https://rsms.me/inter/) Regular and SemiBold (`Assets/Fonts`, SIL Open Font License, licence included), set as the TextMesh Pro default. Characters Inter lacks, such as `■` and `♦`, come from LiberationSans. Emoji and `★` are in neither font, so don't use them in UI text.

### 5. 🔥 Live Incidents, Node Health & After-Action Report
([IncidentManager.cs](Assets/Scripts/IncidentManager.cs), [BaseNode.Health.cs](Assets/Scripts/BaseNode.Health.cs), [IncidentReport.cs](Assets/Scripts/IncidentReport.cs))

Random in Survival, up to you in Sandbox (buttons, or random at the rate you set), and scheduled in campaign levels 4–6. Levels 1–3 have none.

**Incidents.** Each one is announced 7 seconds ahead (3 with the Sandbox buttons) with an amber **!** badge over the target. The badge turns red when the incident starts and blue while it is being fixed.

| Incident | What happens | What to do |
| :--- | :--- | :--- |
| **Cable cut** | Nothing can be sent along the cable. Unplugging and re-plugging it doesn't help. | Splice it ($40, 2 s). It recovers by itself after 25 s. |
| **Memory leak** | The node loses 4 health per second until it goes offline. | Restart it (repair). |
| **Traffic spike** | Every generator sends 2.2x the requests for 15 s. | Have spare capacity or a Message Queue. |
| **DDoS burst** | 1.8x requests and far more attacks for 10 s. | Layer a Firewall and an Identity Provider. |
| **Hardware failure** | A node goes offline without being overloaded (campaign levels only). | Repair it, or let traffic use another route. |
| **Ransomware** | It spreads along the cables and locks the data of each service it reaches (Survival and Sandbox). | Isolate (free), then clean. See [below](#ransomware). |
| **Node offline** | A node reached 0 health, usually from overload. | Repair it, or let traffic use another route. |

- **Prevention:** Fixing the target of a cable or leak warning before it starts prevents the incident.

**Node health.**
- An **overloaded** node (queue at least 85% full, or requests timing out in it) loses 2 health per second. Message Queues and Dead-Letter Queues don't wear from load, and keep their messages through an outage.
- Below **70%** health a node slows down, to 40% of its speed just before failing.
- At **0%** it goes **offline** and loses its queue (requests go to a connected Dead-Letter Queue if there is one). Routers send traffic to other working outputs.
- **Repair** (`R`, inspector, incident list or right-click) restores full health in 2.5 s, or 4 s from offline. It costs up to `25% of price × Tier` depending on damage, plus 15% of the price if offline (minimum $10).
- An offline node restarts **by itself** after 25 s at 50% health, so you are never stuck without money.

<a id="ransomware"></a>
**Ransomware** ([BaseNode.Ransomware.cs](Assets/Scripts/BaseNode.Ransomware.cs))

It starts when malware gets into a service (Survival from wave 5, Sandbox), with the **RANSOM** button, or at random in Sandbox. There is one outbreak at a time.

1. **Infected:** the service keeps working. Every **10 s** the ransomware jumps to a connected service, in either direction of the cable. Data services come first.
2. **Data locked:** after **25 s** the service goes offline. A data service costs another $100 and 10% reputation, any other 3% reputation. It restarts by itself only after 60 s.

| Response | How | Effect |
| :--- | :--- | :--- |
| **Isolate** | `Q`, inspector, incident list or right-click | Free and instant. Nothing gets in or out: no ransomware, but no requests either. It doesn't stop the 25 s. |
| **Clean** | `R` or the same places | 5 s. A repair plus 15% of `price × Tier` (at least $20). Without isolation it can still spread meanwhile. |
| **Restore** | The same button, once the data is locked | 5 s. An offline repair plus 35% of the price. |

- **Healthy services** can be isolated too, to protect them. When the last service is clean, everything still isolated reconnects by itself.
- **Prevention:** ransomware can't get past a Firewall or an Identity Provider. One between your servers and your data keeps the data safe (*network segmentation*). A cut cable stops it too.
- In the network, an infected service has a pulsing red base, and an isolated one has three rings and thin grey cables.
- Existing campaign levels don't use it. A level can schedule it like any other incident.

**After-action report** (`L`, the REPORT button, the pause menu or the game-over screen): incidents prevented, fixed and self-recovered, average time to notice and to fix, a timeline of the last 8 incidents, and up to four concrete design changes (e.g. which node was the only route for its traffic).

### 6. 💾 Save & Load
([SaveManager.cs](Assets/Scripts/SaveManager.cs), [SaveSystem.cs](Assets/Scripts/SaveSystem.cs), [SaveData.cs](Assets/Scripts/SaveData.cs), [SaveListView.cs](Assets/Scripts/SaveListView.cs))

Survival and Sandbox each have **three save slots and one autosave**. Campaign levels only take a few minutes and can't be saved part-way; your stars are kept as before.

- **Save or load while playing:** press `Esc` and choose **SAVE / LOAD**. Overwriting, deleting and loading ask you to press the button a second time.
- **Continue from the main menu:** if a mode has saved games, clicking **SURVIVAL** or **SANDBOX** lists them, with **NEW GAME** below. Otherwise the mode starts straight away.
- **Autosave:** every 60 seconds, and when you restart, return to the main menu or quit. It is paused while a menu is open. A new game replaces the previous autosave of that mode.
- **Defeat:** losing a Survival run deletes that run's autosave. Your three slots are kept.
- **What is saved:** nodes, tiers, cables, auto-scaled copies, waiting requests, health and repairs, circuit breakers, ransomware and isolation, budget, reputation, statistics, the wave, and all incidents including open ones. The undo history is not saved.
- **After loading**, the game is paused with every node in view. Press `Space` (or your own pause key) to continue.
- **Files:** JSON in the `Saves` folder of Unity's persistent data path (on Windows `%USERPROFILE%\AppData\LocalLow\DefaultCompany\CloudOps Simulator\Saves`). Damaged files, or files from a newer version, are shown as such and can only be deleted.

### 7. 🔮 Early Warnings
([EarlyWarnings.cs](Assets/Scripts/EarlyWarnings.cs), [HUDManager.Warnings.cs](Assets/Scripts/HUDManager.Warnings.cs))

The game watches trends twice a second and warns before something breaks. It works in every mode, but stays silent before the traffic starts and during the tutorial.

| Warning | Based on | Looks ahead |
| :--- | :--- | :---: |
| **Overload** | The queue keeps growing: a line through its last 6 seconds shows when requests start to be lost. Also shown when an overloaded service is about to wear out and go offline. | 20 s |
| **Growth** | The next wave, or an announced traffic spike or DDoS, is more than the service can process. | 20 s |
| **Money** | Costs are higher than income, and the money runs out. Income is averaged over 30 seconds, usage fees and attacks over 60. The time is a rough guide, because income and attacks come at random: "about 25s", or "almost gone" below 10 seconds. Points at an idle service you could sell. | 45 s |
| **Reputation** | Reputation is falling fast. | 25 s |

- **The fix button** does the cheapest thing that solves it: **REPAIR** if damage slows the service down, **UPGRADE** if one tier is enough, otherwise **ADD** a second one (it arms the service, you place and wire it). Click the rest of the row to go to the service.
- The same warning appears in the inspector of that service and in the **SERVICES** tab of the metrics panel.
- Problems that already have an incident of their own stay in the incident list and aren't shown twice.
- The metrics panel counts how many predicted overloads really happened. Overloads you prevented don't count as "happened".

### 8. ⚠️ Infrastructure Collapse & Defeat Modal
See **Defeat & Game-Over Conditions** above. When the game ends, the simulation freezes, the gameplay HUD is hidden, and all world input (camera, hotkeys, wiring, undo) is locked until you choose an option.

---

## 📊 Telemetry & Game Metrics

The simulation features a real-time observability engine via [NetworkTelemetry](Assets/Scripts/NetworkTelemetry.cs) and [HUDManager](Assets/Scripts/HUDManager.cs):

- **💰 Budget:** Operating capital. Increases with served requests; decreases with upkeep (charged every 5 s once traffic has started) and breach penalties (-$10 to -$50). The chip also shows **net income per minute** (revenue of the last 60 s, minus current upkeep, usage fees and the cost of attacks that got in). Refunds from selling or undo are not counted as revenue.
- **⚡ Traffic:** Requests generated per second, with a 60 s sparkline and peak value.
- **📈 Goodput (%):** Served ÷ (served + dropped + breached + throttled). Blocked attacks and parked dead letters don't count against you.
- **⭐ Reputation:** Customer trust. Regenerates +0.5/s; -0.5 per drop, -0.1 per HTTP 429, -2 to -8 per breach. Dropped or timed-out *attacks* cost nothing.
- **🚫 Drops:** Legitimate requests lost to full queues, missed deadlines or missing routes. The last reason is kept for the game-over screen.
- **⚠️ Breaches:** Attacks that reached an internal service.

### Finances & Metrics Panel
([MetricsView.cs](Assets/Scripts/MetricsView.cs), [TimeChart.cs](Assets/Scripts/TimeChart.cs), [MetricsHistory.cs](Assets/Scripts/MetricsHistory.cs))

Open it with `M`, the **$** button, the pause menu or an end screen. The game is paused while it is open.

- **FINANCES:** money, income, running costs and profit per minute, and how long the money lasts. Two charts show money and income against costs over the whole game. Two lists show where the money came from (per request type, sold services) and where it went (upkeep, new services, upgrades, repairs, usage fees, auto-scaling, attacks that got in).
- **PERFORMANCE:** requests served and lost per second, goodput with its target, response time and reputation over time. Red stretches mark incidents, `W2`, `W3` … mark waves. Point at a chart to read the values of that moment in all four.
- **SERVICES:** every service with its load, queue, requests handled, upkeep and state, the busiest first. Click one to go to it.

One sample per second is recorded once the traffic has started. Long games keep at most 300 samples: when they are full, neighbouring ones are merged, so the charts always cover the whole game. Everything is saved with the game. In files saved before this panel existed, earlier income appears as "Not itemised".

---

## 📁 Project Structure

```
Assets/
├── GridColor.mat        # High-tech cyber grid floor material
├── TechGrid.png         # Seamless 512x512 cyber blueprint grid texture
├── Fonts/               # Inter font files, TextMesh Pro font assets & licence
├── Prefabs/             # Node prefabs (Client, Firewall, Load Balancer, Compute, CDN, Storage, DB, Cache)
├── Resources/           # Files loaded by name: brightness shader and sounds
│   └── Audio/                   # Music/ and Effects/
├── Scenes/              # Game scenes
│   ├── MainMenu.unity           # Title screen, level select, guide & settings
│   └── SampleScene.unity        # Main interactive 3D simulation scene
├── Scripts/             # Core simulation logic & managers
│   ├── ApiGatewayNode.cs        # Token-bucket rate limiter (HTTP 429)
│   ├── AttackType.cs            # Attack types: names, shapes, block rates, damage
│   ├── AuthNode.cs              # Identity provider (blocks password guessing)
│   ├── AutoScaler.cs            # Compute replica auto-scaling
│   ├── BaseNode.cs              # Base class: queue, routing, outcomes, labels, node registry
│   ├── BaseNode.Ransomware.cs   # Infection, spreading, locked data and isolation
│   ├── BaseNode.Save.cs         # Saving and restoring one node
│   ├── BaseNode.Health.cs       # Wear, memory leaks, going offline, repair & automatic restart
│   ├── CableLink.cs             # Cable registry + catenary cables that packets follow
│   ├── CameraController.cs      # Screen-relative panning, zoom & zoom-to-fit
│   ├── CampaignLevel.cs         # ScriptableObject schema for campaign scenarios & objectives
│   ├── CampaignManager.cs       # Persistent game mode, level progress, unlocking & stars
│   ├── CDNNode.cs / CacheNode.cs / DatabaseNode.cs / StorageNode.cs / ReadReplicaNode.cs / SearchEngineNode.cs
│   ├── CircuitBreaker.cs        # CLOSED/OPEN/HALF-OPEN breaker with status LED & fallback
│   ├── ComputeNode.cs / GPUClusterNode.cs / ServerlessNode.cs
│   ├── ConfirmDialog.cs         # The question box used before something is lost
│   ├── DeadLetterQueueNode.cs / MessageQueueNode.cs / PubSubNode.cs
│   ├── EarlyWarnings.cs         # Predicts overloads, money and reputation problems, and suggests a fix
│   ├── FirewallNode.cs          # Edge attack filtering (floods, injection)
│   ├── GameKeys.cs              # All keys: defaults, rebinding, names shown on screen
│   ├── GamePalette.cs           # Status and request colours, normal and colour-blind friendly
│   ├── GameSettings.cs          # Display, brightness, volume & accessibility settings
│   ├── GuideView.cs             # Guide (main menu & in game)
│   ├── HUDManager.cs            # Top bar, phase card, objectives, traffic card, alerts, inspector, dock
│   ├── HUDManager.Incidents.cs  # Incident list, chaos buttons, repair button & after-action report
│   ├── HUDManager.Metrics.cs    # Finances & metrics window
│   ├── HUDManager.Overlays.cs   # Pause menu, guide, settings, campaign briefing, game over & victory screens
│   ├── HUDManager.Sandbox.cs    # Sandbox controls panel
│   ├── HUDManager.Saves.cs      # In-game save / load screen
│   ├── HUDManager.Warnings.cs   # Early warnings card
│   ├── IncidentManager.cs       # Schedules, applies and resolves incidents; keeps their history
│   ├── IncidentReport.cs        # Builds the after-action report text
│   ├── InterfaceScale.cs        # Fits a canvas to the screen and the chosen interface size
│   ├── LoadBalancerNode.cs      # Type-aware round-robin router
│   ├── MainMenuManager.cs       # Main menu & level select (unlocking + stars)
│   ├── MenuNavigator.cs         # Menus by keyboard: focus frame and key hints
│   ├── MetricsHistory.cs        # Samples of the whole game for the charts, kinds of costs
│   ├── MetricsView.cs           # Finances & metrics panel: finances, performance, services
│   ├── NetworkDiagram.cs        # Animated network drawing (main menu & guide)
│   ├── NetworkRequest.cs        # Request model + per-type reward, deadline, colour, destination
│   ├── NetworkTelemetry.cs      # Economy, metrics, speed/pause, defeat conditions
│   ├── NodePlacementManager.cs  # Placement, ghost preview, wiring rules, context menu
│   ├── SandboxRules.cs          # Everything the player can change in Sandbox, with defaults & ready-made mixes
│   ├── SaveData.cs              # Save file format (plain data classes)
│   ├── SaveListView.cs          # List of saved games (main menu & pause menu)
│   ├── SaveManager.cs           # Captures and rebuilds a session, autosave
│   ├── SaveSystem.cs            # Reads & writes save files
│   ├── SceneLoader.cs           # Scene changes behind a loading screen
│   ├── ServiceCatalog.cs        # Texts and numbers of all services, example networks
│   ├── SettingsView.cs          # Settings screen (main menu & in game)
│   ├── SoundManager.cs          # Music and sound effects: loudness, limits, fades
│   ├── TimeChart.cs             # Line chart over time with a cursor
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
4. Adjust the fields, for example **First Wave**, **Early Interval** / **Late Interval** (seconds between incidents), **Warning Seconds**, **Splice Cost** or **Ransomware Chance** (how often malware brings ransomware).
5. Save the scene (**Ctrl + S**).

To use incidents in a campaign level:
1. In the **Project** window, open `Assets > Settings > Levels` and select the level asset.
2. In the **Inspector**, tick **Enable Incidents**.
3. Leave the **Incidents** list empty for random incidents, or press **+** to schedule fixed ones. Each entry has:
   - **Type**: Cable Cut, Memory Leak, Traffic Spike, Ddos Burst, Node Failure or Ransomware.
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

### 7. Settings, Keys & Guide Notes
None of this needs setup in the Editor.

**Changing a sound:** replace its file in `Assets/Resources/Audio/Effects` or `Assets/Resources/Audio/Music` and keep the name. If it is too loud or too quiet, change its `Volume` in the table at the top of `SoundManager.cs`. A missing file only means silence.

**Adding a sound**
1. Put the file in `Assets/Resources/Audio/Effects`, named in snake case, for example `cable_cut.wav`.
2. Add `CableCut` to the `Sound` enum and a line to the table in `SoundManager.cs`: loudness, shortest time between two plays, pitch variation.
3. Call `SoundManager.Play(Sound.CableCut)` where it happens. The volume sliders apply by themselves.

Messages choose their own sound: `HUDManager.ShowAlert` for events (yellow and red ones are heard), `HUDManager.ShowError` when the player tries something that isn't possible.

**Adding a key**
1. Add an entry to the `GameAction` enum and to the bindings in `GameKeys.cs`, in the same order. Placed between `Pause` and `Help`, it appears in the settings by itself.
2. Check it with `GameKeys.Down(...)` or `GameKeys.Held(...)`. Show it with `GameKeys.Label(...)` instead of writing the key in a text.

**Changing a service:** price and name come from `NodePlacementManager`. The upkeep, queue size and speed in `ServiceCatalog.cs` are copies of the values in the node scripts, so change both.

### 8. Early Warnings & Metrics Notes
Neither needs setup in the Editor: `WaveManager` creates the `EarlyWarnings` component when the scene starts, and the panel is part of the HUD. How far the warnings look ahead is set by the constants at the top of `EarlyWarnings.cs`.

**Adding a kind of cost**
1. Add it at the end of the `CostType` enum in `MetricsHistory.cs` (saves store the position).
2. Charge it with `NetworkTelemetry.Instance.DeductCost(amount, CostType.YourCost)`, and give it back with `Refund(amount, CostType.YourCost)`.
3. Give it a readable name in `MetricsView.CostName`. It then appears in the FINANCES tab by itself.

### 9. Resetting Progress and Settings
Stars, finished tutorials, the "seen help" flag, settings and keys are stored in `PlayerPrefs`. To reset only settings or keys, use the **RESET** button on the settings tab. To reset everything, use **Edit > Clear All PlayerPrefs** in the Unity Editor.
