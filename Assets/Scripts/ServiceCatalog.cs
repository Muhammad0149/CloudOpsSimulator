using System.Collections.Generic;

/// <summary>What the dock and the guide show about one service. Texts are written for players.</summary>
public class ServiceInfo
{
    public int Index;
    public string ShortName;  // fits a dock slot
    public string Tag;        // two to three letters
    public string Hex;
    public float Upkeep;      // per minute at tier 1
    public int Queue;         // waiting requests at tier 1
    public float Speed;       // requests per second at tier 1
    public string What;
    public string When;
    public string Tip;
    public RequestType[] Handles = new RequestType[0]; // completes these itself
    public bool Blocks;       // stops attacks
    public bool OnlyHandles;  // refuses every other type
    public int[] Before = new int[0];
    public int[] After = new int[0];

    public string Name => NodePlacementManager.GetServiceName(Index);
    public float Price => NodePlacementManager.GetDefaultCostForIndex(Index);

    public bool CanHandle(RequestType type) => System.Array.IndexOf(Handles, type) >= 0;
}

/// <summary>A small example network. The guide draws it and lets packets run through it.</summary>
public class NetworkDesign
{
    public string Title;
    public string Summary;
    public string GoodFor;
    public string WatchOut;
    public (int service, float x, float y)[] Nodes;
    public (int from, int to)[] Links;

    public float Price
    {
        get
        {
            float sum = 0f;
            foreach (var n in Nodes) sum += ServiceCatalog.All[n.service].Price;
            return sum;
        }
    }
}

/// <summary>
/// Facts about every service (index = NodePlacementManager index) and the guide's example designs.
/// Upkeep, queue and speed repeat the defaults in the node scripts: change both together.
/// </summary>
public static class ServiceCatalog
{
    private const int Gen = 0, Lb = 1, Cpu = 2, Fw = 3, Cdn = 4, S3 = 5, Db = 6, Mem = 7, Mq = 8,
                      Gpu = 9, Idx = 10, Idp = 11, Api = 12, Fn = 13, Dlq = 14, Pub = 15, Rep = 16;

    private static RequestType[] Types(params RequestType[] types) => types;

    public static readonly ServiceInfo[] All =
    {
        new ServiceInfo { Index = Gen, ShortName = "Generator", Tag = "GEN", Hex = "#FACC15",
            What = "Your users. It sends a mix of requests into your network, and sometimes attacks.",
            When = "Always the first thing you place. It's free.",
            Tip = "It can't be connected straight to a Database, Storage, Read Replica or Search Engine.",
            After = new[] { Fw, Lb, Cdn } },

        new ServiceInfo { Index = Lb, ShortName = "Load Balancer", Tag = "LB", Hex = "#38BDF8", Upkeep = 10, Queue = 50, Speed = 20,
            What = "Shares traffic between servers and sends each request to one that can deal with it.",
            When = "As soon as you have more than one server.",
            Tip = "It can't be connected straight to a Database or Storage. Put a server in between.",
            Before = new[] { Fw }, After = new[] { Cpu, Fn, Gpu } },

        new ServiceInfo { Index = Cpu, ShortName = "Compute", Tag = "CPU", Hex = "#4ADE80", Upkeep = 15, Queue = 10, Speed = 2,
            What = "Your application server. It answers Search and Inference itself and passes the rest on to where the data lives.",
            When = "In every network, usually two or more behind a Load Balancer.",
            Tip = "It's slow, so it fills up first. If it stays busy it can add copies of itself for $150 each.",
            Handles = Types(RequestType.Search, RequestType.Inference),
            Before = new[] { Lb }, After = new[] { Mem, Db, S3 } },

        new ServiceInfo { Index = Fw, ShortName = "Firewall", Tag = "FW", Hex = "#F87171", Upkeep = 10, Queue = 30, Speed = 12, Blocks = true,
            What = "Blocks bot floods, injection and most malware. Normal requests pass.",
            When = "First in line, right after the Traffic Generator.",
            Tip = "It misses most password guessing. Add an Identity Provider behind it.",
            Before = new[] { Gen }, After = new[] { Idp, Lb } },

        new ServiceInfo { Index = Cdn, ShortName = "CDN", Tag = "CDN", Hex = "#22D3EE", Upkeep = 20, Queue = 30, Speed = 12,
            What = "Answers 95% of Static requests on the spot, so they never reach your servers.",
            When = "Near the entrance, when you get a lot of Static traffic.",
            Tip = "Connect it to Storage as well, for the few requests it can't answer.",
            Handles = Types(RequestType.Static),
            Before = new[] { Gen }, After = new[] { S3, Lb } },

        new ServiceInfo { Index = S3, ShortName = "Storage", Tag = "S3", Hex = "#CBD5E1", Upkeep = 20, Queue = 20, Speed = 5, OnlyHandles = true,
            What = "Keeps files. It completes Static and Upload requests.",
            When = "In every network: nothing else can complete an Upload.",
            Tip = "Requests end here, so it has no outgoing connections.",
            Handles = Types(RequestType.Static, RequestType.Upload),
            Before = new[] { Cpu, Cdn } },

        new ServiceInfo { Index = Db, ShortName = "Database", Tag = "DB", Hex = "#FB923C", Upkeep = 30, Queue = 15, Speed = 4, OnlyHandles = true,
            What = "Keeps records. It completes Read, Write and Search requests.",
            When = "In every network: nothing else can complete a Write.",
            Tip = "Expensive and easily overloaded. Put a Cache or Read Replica in front of it.",
            Handles = Types(RequestType.Read, RequestType.Write, RequestType.Search),
            Before = new[] { Cpu, Mem } },

        new ServiceInfo { Index = Mem, ShortName = "Cache", Tag = "MEM", Hex = "#E879F9", Upkeep = 15, Queue = 25, Speed = 10,
            What = "Answers 80% of Read requests from memory and passes the rest to the Database.",
            When = "Between your servers and the Database, once Reads pile up.",
            Tip = "Often cheaper than a second Database.",
            Handles = Types(RequestType.Read),
            Before = new[] { Cpu }, After = new[] { Db } },

        new ServiceInfo { Index = Mq, ShortName = "Msg Queue", Tag = "MQ", Hex = "#818CF8", Upkeep = 15, Queue = 100, Speed = 0,
            What = "A waiting room for 100 requests. It gives each one 15 extra seconds and hands them out when a server has room.",
            When = "In front of your servers, to survive sudden traffic spikes.",
            Tip = "It buys time, not speed. If it never empties, you need more servers.",
            Before = new[] { Lb }, After = new[] { Cpu, Fn } },

        new ServiceInfo { Index = Gpu, ShortName = "GPU Cluster", Tag = "GPU", Hex = "#F472B6", Upkeep = 35, Queue = 20, Speed = 8, OnlyHandles = true,
            What = "Completes Inference (AI) requests quickly and earns 50% more for each.",
            When = "When Inference requests slow down your servers.",
            Tip = "It only takes Inference, so keep normal servers next to it.",
            Handles = Types(RequestType.Inference),
            Before = new[] { Lb, Cpu } },

        new ServiceInfo { Index = Idx, ShortName = "Search", Tag = "IDX", Hex = "#2DD4BF", Upkeep = 25, Queue = 25, Speed = 8, OnlyHandles = true,
            What = "Completes Search requests twice as fast as a Database.",
            When = "When Search requests take up your Database.",
            Tip = "It only takes Search.",
            Handles = Types(RequestType.Search),
            Before = new[] { Lb, Cpu } },

        new ServiceInfo { Index = Idp, ShortName = "Identity", Tag = "IDP", Hex = "#FBBF24", Upkeep = 18, Queue = 20, Speed = 8, Blocks = true,
            What = "Checks who is asking. Stops password guessing and most malware.",
            When = "Behind a Firewall, as a second check.",
            Tip = "On its own it misses many floods and injections. Together they stop about 98 of 100 attacks.",
            Before = new[] { Fw }, After = new[] { Lb } },

        new ServiceInfo { Index = Api, ShortName = "API Gateway", Tag = "API", Hex = "#C084FC", Upkeep = 15, Queue = 40, Speed = 15,
            What = "Limits how many requests come in. The rest is told to try again later, which costs little reputation.",
            When = "At the entrance, when floods of traffic overwhelm you.",
            Tip = "It limits attacks but doesn't block them. Keep a Firewall behind it.",
            Before = new[] { Gen }, After = new[] { Fw, Lb } },

        new ServiceInfo { Index = Fn, ShortName = "Serverless", Tag = "FN", Hex = "#A3E635", Upkeep = 2, Queue = 30, Speed = 5,
            What = "A server you pay for by use: almost no upkeep, but $0.04 per request.",
            When = "For occasional traffic, or as a cheap extra server.",
            Tip = "After a few idle seconds the next request has to wait for it to start up.",
            Handles = Types(RequestType.Search, RequestType.Inference),
            Before = new[] { Lb, Mq }, After = new[] { Db, S3 } },

        new ServiceInfo { Index = Dlq, ShortName = "Dead-Letter", Tag = "DLQ", Hex = "#EF4444", Upkeep = 12, Queue = 60, Speed = 3,
            What = "Catches requests that would have been lost and tries them again.",
            When = "Connected to servers whose Database or Storage fills up or fails.",
            Tip = "Connect it to a Message Queue or a server to retry. Without one it only softens the reputation loss.",
            Before = new[] { Cpu }, After = new[] { Mq, Fn } },

        new ServiceInfo { Index = Pub, ShortName = "Pub/Sub", Tag = "PUB", Hex = "#60A5FA", Upkeep = 15, Queue = 35, Speed = 8,
            What = "Sends a copy of every request to all connected services.",
            When = "When you want several services to receive the same request.",
            Tip = "Copies add load but earn nothing. To share traffic, use a Load Balancer.",
            Before = new[] { Lb }, After = new[] { Cpu, Fn } },

        new ServiceInfo { Index = Rep, ShortName = "Read Replica", Tag = "REP", Hex = "#F59E0B", Upkeep = 20, Queue = 35, Speed = 6,
            What = "A copy of the Database that completes every Read and passes Writes on.",
            When = "When Reads overload the Database and a Cache isn't enough.",
            Tip = "Connect it to a Database, or Writes have nowhere to go.",
            Handles = Types(RequestType.Read),
            Before = new[] { Cpu }, After = new[] { Db } },
    };

    public static readonly NetworkDesign[] Designs =
    {
        new NetworkDesign { Title = "First network",
            Summary = "The smallest network that can serve every type of request. The server passes records to the Database and files to Storage.",
            GoodFor = "Your first minutes. Everything else builds on it.",
            WatchOut = "Nothing stops attacks, and one failure stops everything.",
            Nodes = new[] { (Gen, 0f, 0f), (Lb, 1f, 0f), (Cpu, 2f, 0f), (Db, 3f, 0.7f), (S3, 3f, -0.7f) },
            Links = new[] { (0, 1), (1, 2), (2, 3), (2, 4) } },

        new NetworkDesign { Title = "Safe entrance",
            Summary = "Two checks in a row, before anything else. The Firewall blocks floods and injection, the Identity Provider password guessing. Malware takes both.",
            GoodFor = "Survival, and any level with attacks.",
            WatchOut = "All traffic goes through both checks. Upgrade them as traffic grows.",
            Nodes = new[] { (Gen, 0f, 0f), (Fw, 1f, 0f), (Idp, 2f, 0f), (Lb, 3f, 0f), (Cpu, 4f, 0.7f), (Cpu, 4f, -0.7f), (Db, 5f, 0.7f), (S3, 5f, -0.7f) },
            Links = new[] { (0, 1), (1, 2), (2, 3), (3, 4), (3, 5), (4, 6), (4, 7), (5, 6), (5, 7) } },

        new NetworkDesign { Title = "Answer early",
            Summary = "The CDN answers most Static requests and the Cache most Reads. Your slow, expensive services only see what is left.",
            GoodFor = "More traffic for less money.",
            WatchOut = "Writes and Uploads can't be answered early. They still need the Database and Storage.",
            Nodes = new[] { (Gen, 0f, 0f), (Cdn, 1f, 0f), (S3, 2f, -0.9f), (Lb, 2f, 0.4f), (Cpu, 3f, 1f), (Cpu, 3f, -0.2f), (Mem, 4f, 0.4f), (Db, 5f, 0.4f) },
            Links = new[] { (0, 1), (1, 2), (1, 3), (3, 4), (3, 5), (4, 6), (5, 6), (6, 7) } },

        new NetworkDesign { Title = "Survive spikes",
            Summary = "Requests wait in the Message Queue instead of failing, and servers take them when they have room. The Dead-Letter Queue sends lost ones back for another try.",
            GoodFor = "Sudden rushes and short outages.",
            WatchOut = "The queue has to empty between rushes. If it doesn't, add servers.",
            Nodes = new[] { (Gen, 0f, 0f), (Mq, 1f, 0f), (Cpu, 2f, 1f), (Cpu, 2f, -1f), (Dlq, 2f, 0f), (Db, 3f, 0.7f), (S3, 3f, -0.7f) },
            Links = new[] { (0, 1), (1, 2), (1, 3), (2, 5), (2, 6), (3, 5), (3, 6), (2, 4), (3, 4), (4, 1) } },

        new NetworkDesign { Title = "No weak spot",
            Summary = "Two of everything, and every part connected to both of the next. Any single cable or service can fail and requests still arrive.",
            GoodFor = "Late Survival waves and levels with incidents.",
            WatchOut = "Expensive. Double the parts that fail or fill up most often first.",
            Nodes = new[] { (Gen, 0f, 0f), (Lb, 1f, 0.7f), (Lb, 1f, -0.7f), (Cpu, 2f, 0.7f), (Cpu, 2f, -0.7f), (Db, 3f, 1.2f), (Db, 3f, 0.4f), (S3, 3f, -0.4f), (S3, 3f, -1.2f) },
            Links = new[] { (0, 1), (0, 2), (1, 3), (1, 4), (2, 3), (2, 4), (3, 5), (3, 6), (3, 7), (3, 8), (4, 5), (4, 6), (4, 7), (4, 8) } },

        new NetworkDesign { Title = "AI and search",
            Summary = "The Load Balancer sends each type to the service made for it: Inference to the GPU Cluster and Search to the Search Engine.",
            GoodFor = "Traffic with many Inference and Search requests.",
            WatchOut = "Both specialists have high upkeep. They only pay off when they are busy.",
            Nodes = new[] { (Gen, 0f, 0f), (Lb, 1f, 0f), (Gpu, 2f, 1.2f), (Cpu, 2f, 0.4f), (Cpu, 2f, -0.4f), (Idx, 2f, -1.2f), (Db, 3f, 0.5f), (S3, 3f, -0.5f) },
            Links = new[] { (0, 1), (1, 2), (1, 3), (1, 4), (1, 5), (3, 6), (3, 7), (4, 6), (4, 7) } },
    };

    /// <summary>The network that runs on the title screen.</summary>
    public static readonly NetworkDesign TitleScreen = new NetworkDesign
    {
        Nodes = new[] { (Gen, 0f, 0f), (Fw, 1f, 0f), (Lb, 2f, 0f), (Cpu, 3f, 1f), (Cpu, 3f, -1f), (Mem, 4f, 0.6f), (S3, 4f, -1f), (Gpu, 3f, 0f), (Db, 5f, 0.6f) },
        Links = new[] { (0, 1), (1, 2), (2, 3), (2, 4), (2, 7), (3, 5), (4, 5), (3, 6), (4, 6), (5, 8) }
    };

    /// <summary>A service with its usual neighbours.</summary>
    public static NetworkDesign Neighbourhood(int index)
    {
        ServiceInfo info = All[index];
        var nodes = new List<(int, float, float)>();
        var links = new List<(int, int)>();
        nodes.Add((index, 1f, 0f));
        AddColumn(info.Before, 0f, true);
        AddColumn(info.After, 2f, false);
        return new NetworkDesign { Title = info.Name, Nodes = nodes.ToArray(), Links = links.ToArray() };

        void AddColumn(int[] services, float x, bool incoming)
        {
            for (int i = 0; i < services.Length; i++)
            {
                nodes.Add((services[i], x, (services.Length - 1) * 0.5f - i));
                links.Add(incoming ? (nodes.Count - 1, 0) : (0, nodes.Count - 1));
            }
        }
    }
}
