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
            float maxTilt = 0, maxOff = 0;
            while (!sim.Finished && sim.T < 600)
            {
                sim.Step();
                if (float.IsNaN(sim.Cargo.P.Y)) { finite = false; break; }
                maxTilt = Math.Max(maxTilt, sim.Tilt);
                maxOff = Math.Max(maxOff, Math.Abs(sim.CargoS));
            }
            int zaps = 0; foreach (var d in sim.Drones) zaps += d.Zaps;
            Check(finite, "chain n=" + n + " stays finite");
            Check(sim.Won, "chain n=" + n + " autopilot delivers (t=" + sim.T.ToString("0.0") + "s, cargo hp " + sim.CargoHp + ", zaps " + zaps + ", reached " + sim.Far.ToString("0") + "m, dropped " + sim.Dropped + ", worst tilt " + maxTilt.ToString("0.0") + " deg, cargo slid up to " + maxOff.ToString("0.00") + "m)");
        }
        var V = new Func<float, float, float, System.Numerics.Vector3>((x, y, z) => new System.Numerics.Vector3(x, y, z));
        // nobody touches a key: the tray and its cargo stay on the ground
        var idle = new ChainSim(new ChainConfig(), 3);
        for (int i = 0; i < 600; i++) idle.Step();
        Check(idle.Cargo.P.Y < 1.5f && !idle.Dropped, "chain: untouched tray stays put with the cargo on it");
        // two people lift together with short taps and let go: the tray hovers level and keeps the cargo
        var hover = new ChainSim(new ChainConfig(), 3) { TwoPlayer = true };
        for (int i = 0; i < 1800; i++)
        {
            var inp = i < 720 && i % 60 < 24 ? V(0, 1, 0) : V(0, 0, 0);
            hover.Drones[0].Input = inp; hover.Drones[1].Input = inp;
            hover.Step();
        }
        float sink = Math.Abs(hover.Drones[0].P.Y - hover.Drones[0].Prev.Y) / hover.Cfg.Step;
        Check(!hover.Dropped && hover.TrayC.Y > 3f && hover.Tilt < 3f && sink < 0.3f, "chain: lifted tray hovers level with keys released (height " + hover.TrayC.Y.ToString("0.0") + "m, tilt " + hover.Tilt.ToString("0.0") + " deg, drift " + sink.ToString("0.00") + "m/s)");
        // alone with computer teammates: taps lift the tray safely, holding Space too long leaves them behind and tips it
        var taps = new ChainSim(new ChainConfig(), 3);
        for (int i = 0; i < 1800 && !taps.Finished; i++) { taps.Drones[0].Input = i < 720 && i % 60 < 24 ? V(0, 1, 0) : V(0, 0, 0); taps.Step(); }
        Check(!taps.Dropped && taps.TrayC.Y > 3f, "chain: alone, tapping Space lifts the tray with the cargo on (height " + taps.TrayC.Y.ToString("0.0") + "m)");
        var rush = new ChainSim(new ChainConfig(), 3);
        for (int i = 0; i < 1800 && !rush.Finished; i++) { rush.Drones[0].Input = i < 720 ? (i % 60 < 24 ? V(0, 1, 0) : V(0, 0, 0)) : i < 864 ? V(0, 1, 0) : V(0, 0, 0); rush.Step(); }
        Check(rush.Dropped, "chain: alone, holding Space for 1.2 s outruns the computer drones and tips the cargo off");
        // one drone climbs away from the others: the tray tilts and the cargo slides off
        var tip = new ChainSim(new ChainConfig(), 3) { TwoPlayer = true };
        float tipAt = -1;
        for (int i = 0; i < 2400 && !tip.Finished; i++)
        {
            var lift = i < 720 && i % 60 < 24 ? V(0, 1, 0) : V(0, 0, 0);
            tip.Drones[0].Input = i < 900 ? lift : V(0, 1, 0);
            tip.Drones[1].Input = lift;
            tip.Step();
            if (tip.Dropped && tipAt < 0) tipAt = (i - 900) * tip.Cfg.Step;
        }
        Check(tip.Dropped && tip.Finished && !tip.Won, "chain: one drone climbing alone tips the cargo off (after " + tipAt.ToString("0.0") + "s)");
        // one drone flies off sideways: the tray is dragged and pulls the next drone with it
        var drag = new ChainSim(new ChainConfig(), 2) { TwoPlayer = true };
        float moved = 0;
        for (int i = 0; i < 600 && !drag.Finished; i++)
        {
            drag.Drones[0].Input = i < 150 ? V(0, 1, 0) : i < 300 ? V(0, 0, 0) : V(-1, 0, 0);
            drag.Drones[1].Input = i < 150 ? V(0, 1, 0) : V(0, 0, 0);
            float x1 = drag.Drones[1].P.X;
            drag.Step();
            if (i >= 300) moved += drag.Drones[1].P.X - x1;
        }
        Check(moved < -1f, "chain: a drone flying away drags the other one through the tray (moved " + moved.ToString("0.0") + "m)");
        // slamming from full speed one way to the other throws the cargo
        var jerk = new ChainSim(new ChainConfig(), 2) { TwoPlayer = true };
        for (int i = 0; i < 1500 && !jerk.Finished; i++)
        {
            var inp = i < 150 ? V(0, 1, 0) : i < 300 ? V(0, 0, 0) : i < 480 ? V(1, 0, 0) : V(-1, 0, 0);
            jerk.Drones[0].Input = inp; jerk.Drones[1].Input = inp;
            jerk.Step();
        }
        Check(jerk.Dropped, "chain: reversing hard at full speed throws the cargo off");
        // easing off and tapping keeps it on
        var soft = new ChainSim(new ChainConfig(), 2) { TwoPlayer = true };
        for (int i = 0; i < 1500 && !soft.Finished; i++)
        {
            var inp = i < 150 ? V(0, 1, 0) : i < 300 ? V(0, 0, 0) : i < 700 ? V(i % 60 < 30 ? 1 : 0, 0, 0) : V(0, 0, 0);
            soft.Drones[0].Input = inp; soft.Drones[1].Input = inp;
            soft.Step();
        }
        Check(!soft.Dropped && soft.Cargo.P.X > 5f, "chain: gentle taps carry the cargo along (" + soft.Cargo.P.X.ToString("0.0") + "m, slid " + Math.Abs(soft.CargoS).ToString("0.00") + "m)");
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
        Check(wins >= runs * 0.6, "ride: computer crew arrives in " + wins + "/" + runs + " runs (avg " + (wins > 0 ? tSum / wins : 0).ToString("0") + "s of 135s)");
        // nobody pedalling (person in the power seat, never pressing) must not arrive in time
        var lazy = new RideSim(new RideConfig(), RideSim.Power, 3);
        while (!lazy.Finished && lazy.T < 400) lazy.Step(1f / 60f);
        Check(!lazy.Won, "ride: without pedalling the bike does not arrive (" + lazy.FailWhy + ")");
        // the steerer matters: a person in the steering seat who never steers crashes into the surprises
        int idleWins = 0, idleCrash = 0, botCrash = 0, n = 0;
        for (int seed = 1; seed <= 20; seed++)
        {
            var idle = new RideSim(new RideConfig(), RideSim.Steer, seed);
            while (!idle.Finished && idle.T < 400) { idle.SteerInput = 0; idle.Step(1f / 60f); }
            if (idle.Won) idleWins++;
            idleCrash += idle.Crashes;
            var bot = new RideSim(new RideConfig(), -1, seed);
            while (!bot.Finished && bot.T < 400) bot.Step(1f / 60f);
            botCrash += bot.Crashes; n += bot.Hazards.Count;
        }
        Check(idleWins <= 4 && idleCrash > botCrash * 2, "ride: without steering the bike crashes into the surprises (arrived " + idleWins + "/20, crashes " + idleCrash + " vs " + botCrash + " with a computer steerer, " + (n / 20) + " surprises per ride)");
        var kinds = new System.Collections.Generic.HashSet<HazardKind>();
        foreach (var h in new RideSim(new RideConfig(), -1, 4).Hazards) kinds.Add(h.Kind);
        Check(kinds.Count == 5, "ride: every kind of surprise appears on one ride (" + kinds.Count + " kinds)");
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
