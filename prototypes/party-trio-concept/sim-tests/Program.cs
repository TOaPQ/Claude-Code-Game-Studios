// PROTOTYPE - NOT FOR PRODUCTION
// Headless checks for the rule code of the three games. Run with: dotnet run
using System;
using PartyTrio.ChainDelivery;
using PartyTrio.TteRiding;
using PartyTrio.FinalCall;

static class Program
{
    static int failed;

    static void Check(bool ok, string what)
    {
        Console.WriteLine((ok ? "PASS  " : "FAIL  ") + what);
        if (!ok) failed++;
    }

    static int Main(string[] args)
    {
        if (args.Length > 1 && args[0] == "map") { Map(int.Parse(args[1])); return 0; }
        Chain();
        Ride();
        Airports();
        Console.WriteLine(failed == 0 ? "ALL PASS" : failed + " FAILED");
        return failed == 0 ? 0 : 1;
    }

    static void Chain()
    {
        for (int n = 2; n <= 4; n++)
        {
            var sim = new ChainSim(new ChainConfig(), n) { Auto = true };
            bool finite = true;
            int steps = 0;
            while (!sim.Finished && sim.T < 600) { sim.Step(); steps++; if (float.IsNaN(sim.Cargo.P.Y)) { finite = false; break; } }
            int zaps = 0; foreach (var d in sim.Drones) zaps += d.Zaps;
            Check(finite, "chain n=" + n + " stays finite");
            Check(sim.Won, "chain n=" + n + " autopilot delivers (t=" + sim.T.ToString("0.0") + "s, cargo hp " + sim.CargoHp + ", zaps " + zaps + ", reached " + sim.Far.ToString("0") + "m, thrown back " + sim.PeakBack.ToString("0") + "m)");
        }
        // a cargo that nobody lifts must stay on the ground
        var idle = new ChainSim(new ChainConfig(), 3) { TwoPlayer = false };
        for (int i = 0; i < 600; i++) idle.Step();
        Check(idle.Cargo.P.Y < 3f, "chain: idle leader cannot lift the cargo alone");
        // taut drone-to-drone chains: when only the lead drone flies off, the others are dragged along
        var drag = new ChainSim(new ChainConfig(), 3);
        float before = drag.Drones[2].P.X;
        drag.TwoPlayer = true;                                  // drone 1 gets no computer input either
        for (int i = 0; i < 240; i++) { drag.Drones[0].Input = new System.Numerics.Vector3(1, 0.6f, 0); drag.Drones[1].Input = System.Numerics.Vector3.Zero; drag.Drones[2].Input = System.Numerics.Vector3.Zero; drag.Step(); }
        Check(drag.Drones[1].P.X - 0f > 1f, "chain: a drone flying away drags its chained neighbour (moved " + drag.Drones[1].P.X.ToString("0.0") + "m)");
        float gap01 = System.Numerics.Vector3.Distance(drag.Drones[0].P, drag.Drones[1].P);
        Check(gap01 <= drag.Cfg.Tether + 0.3f, "chain: neighbouring drones never get further apart than the chain (" + gap01.ToString("0.0") + "m)");
    }

    static void Ride()
    {
        int wins = 0, runs = 40; float tSum = 0;
        for (int seed = 1; seed <= runs; seed++)
        {
            var sim = new RideSim(new RideConfig(), -1, seed);
            while (!sim.Finished && sim.T < 400) sim.Step(1f / 60f);
            if (sim.Won) { wins++; tSum += sim.T; }
        }
        Check(wins >= runs * 0.6, "ride: computer crew arrives in " + wins + "/" + runs + " runs (avg " + (wins > 0 ? tSum / wins : 0).ToString("0") + "s of 130s)");
        // nobody pedalling (person in the power seat, never pressing) must not arrive in time
        var lazy = new RideSim(new RideConfig(), RideSim.Power, 3);
        while (!lazy.Finished && lazy.T < 400) lazy.Step(1f / 60f);
        Check(!lazy.Won, "ride: without pedalling the bike does not arrive (" + lazy.FailWhy + ")");
        var a = new RideSim(new RideConfig(), -1, 9); var b = new RideSim(new RideConfig(), -1, 9);
        for (int i = 0; i < 3000; i++) { a.Step(1f / 60f); b.Step(1f / 60f); }
        Check(a.S == b.S && a.D == b.D, "ride: same seed gives the same ride");
    }

    static void Airports()
    {
        int seeds = 300, wins = 0, maxAttempts = 0, chunksMin = 99, chunksMax = 0; float walkMax = 0, leftSum = 0;
        bool sameSeedSame = true, oneWay = true, allReach = true;
        for (int seed = 1; seed <= seeds; seed++)
        {
            var sim = new FinalCallSim(new FcConfig(), seed, 2 + seed % 3) { Auto = true };
            var port = sim.Port;
            maxAttempts = Math.Max(maxAttempts, sim.Attempts);
            chunksMin = Math.Min(chunksMin, port.Chunks.Count); chunksMax = Math.Max(chunksMax, port.Chunks.Count);
            walkMax = Math.Max(walkMax, port.LongestWalk);
            // landside traveller must not be able to path into airside, and the other way round
            foreach (var s in port.Spots)
            {
                if (s.Kind == "closed" || s.Kind == "security") continue;
                bool air = port.At(s.CellX, s.CellZ).T.Zone != Zone.Land;
                if (air && port.Path(port.StartX, port.StartZ, s.CellX, s.CellZ, false) != null) oneWay = false;
                if (!air && port.Path(port.SecX, port.Spots.Find(q => q.Kind == "security").CellZ, s.CellX, s.CellZ, true) != null) oneWay = false;
            }
            foreach (var t in sim.P) foreach (var m in t.Todo) if (!port.Spots.Exists(s => s.Kind == m.Kind)) allReach = false;
            var again = new FinalCallSim(new FcConfig(), seed, 2 + seed % 3);
            if (again.Port.Chunks.Count != port.Chunks.Count || again.Port.Spots.Count != port.Spots.Count) sameSeedSame = false;
            else for (int i = 0; i < port.Spots.Count; i++) if (port.Spots[i].X != again.Port.Spots[i].X || port.Spots[i].Kind != again.Port.Spots[i].Kind) sameSeedSame = false;
            while (!sim.Finished) sim.Step(1f / 60f);
            if (sim.Won) { wins++; leftSum += sim.Left; }
        }
        Check(true, "airport: " + seeds + " seeds generated, worst case needed " + maxAttempts + " attempts, " + chunksMin + "-" + chunksMax + " pieces, longest walk " + walkMax.ToString("0") + "m");
        Check(allReach, "airport: every mission has a place in every airport");
        Check(oneWay, "airport: security is one-way in every airport");
        Check(sameSeedSame, "airport: same seed gives the same airport");
        Check(wins >= seeds * 0.9, "final call: computer party boards in " + wins + "/" + seeds + " airports (avg " + (wins > 0 ? leftSum / wins : 0).ToString("0") + "s to spare)");
    }

    // dotnet run -- map 123 : prints an airport as text (L landside, S security, A airside, G gate; capital letter = a place)
    static void Map(int seed)
    {
        var sim = new FinalCallSim(new FcConfig(), seed, 2);
        var port = sim.Port;
        Console.WriteLine("seed " + port.Seed + ", pieces " + port.Chunks.Count);
        for (int z = 6; z >= -6; z--)
        {
            string line = "";
            for (int x = -1; x <= 14; x++)
            {
                var c = port.At(x, z);
                if (c == null) { line += " .  "; continue; }
                char zc = c.T.Zone == Zone.Land ? 'l' : c.T.Zone == Zone.Security ? 's' : c.T.Zone == Zone.Air ? 'a' : 'g';
                int spots = port.Spots.FindAll(s => s.CellX == x && s.CellZ == z && s.Kind != "closed").Count;
                line += " " + zc + (c.Id % 36 < 10 ? (char)('0' + c.Id % 36) : (char)('a' + c.Id % 36 - 10)) + (spots > 0 ? spots.ToString() : " ") + (port.Linked(x, z, x + 1, z) ? "-" : "|").Replace("|", port.At(x + 1, z) != null ? "|" : " ");
            }
            Console.WriteLine(line);
        }
        foreach (var c in port.Chunks) Console.WriteLine("  " + c.Id + " " + c.T.Name + " @" + c.X + "," + c.Z + " " + c.W + "x" + c.D);
        foreach (var s in port.Spots) if (s.Kind != "closed") Console.WriteLine("  spot " + s.Name + " cell " + s.CellX + "," + s.CellZ);
        foreach (var m in sim.P[0].Todo) Console.WriteLine("  todo " + m.Label + " (" + m.Need + ")");
    }
}
