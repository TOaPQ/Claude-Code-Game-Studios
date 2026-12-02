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
        StickFlight();
    }

    /// <summary>A careful pilot on the drone sticks: holds a height, flies at a set speed along the street and keeps to a lane.</summary>
    static void Pilot(ChainSim sim, float y, float vx, float z)
    {
        var d = sim.Drones[0];
        var v = (d.P - d.Prev) / sim.Cfg.Step;
        var f = d.Forward; var r = d.Right;
        float vf = v.X * f.X + v.Z * f.Z, vr = v.X * r.X + v.Z * r.Z;
        float ex = vx, ez = z - d.P.Z;
        float wantF = ex * f.X + ez * 0.5f * f.Z, wantR = ex * r.X + ez * 0.5f * r.Z;
        d.Throttle = Math.Clamp((y - d.P.Y) * 0.35f - v.Y * 0.5f, -1, 1);
        d.PitchIn = Math.Clamp((wantF - vf) * 0.22f, -1, 1);
        d.RollIn = Math.Clamp((wantR - vr) * 0.22f, -1, 1);
        d.YawIn = Math.Clamp((90f - d.Heading) * 0.04f, -1, 1);
    }

    /// <summary>A person on a keyboard: keys are only on or off, and they react a quarter second late.</summary>
    static void KeyPilot(ChainSim sim, float y, float vx, float z, System.Collections.Generic.Queue<float[]> late)
    {
        Pilot(sim, y, vx, z);
        var d = sim.Drones[0];
        Func<float, float> key = a => a > 0.35f ? 1 : a < -0.35f ? -1 : 0;
        late.Enqueue(new[] { key(d.Throttle), key(d.YawIn), key(d.PitchIn), key(d.RollIn) });
        var k = late.Count > 30 ? late.Dequeue() : new float[4];
        d.Throttle = k[0]; d.YawIn = k[1]; d.PitchIn = k[2]; d.RollIn = k[3];
    }

    static void StickFlight()
    {
        Func<ChainSim> lifted = () =>
        {
            var s = new ChainSim(new ChainConfig(), 3) { DroneControls = true };
            for (int i = 0; i < 720 && !s.Finished; i++) { Pilot(s, 8f, 0f, s.Drones[0].P.Z); s.Step(); }
            return s;
        };
        // a careful pilot carries the cargo over the first building and along the street
        var fly = lifted();
        Check(!fly.Dropped && fly.TrayC.Y > 3f, "stick: throttle lifts the tray with the cargo on (height " + fly.TrayC.Y.ToString("0.0") + "m)");
        float z0 = fly.Drones[0].P.Z;
        for (int i = 0; i < 120 * 40 && !fly.Finished && fly.Cargo.P.X < 55; i++) { Pilot(fly, fly.Cargo.P.X > 14 && fly.Cargo.P.X < 44 ? 15f : 9f, 3.5f, z0); fly.Step(); }
        Check(!fly.Dropped && fly.Cargo.P.X >= 55, "stick: a careful pilot flies the cargo over the first building (" + fly.Cargo.P.X.ToString("0") + "m in " + fly.T.ToString("0.0") + "s, worst slide " + Math.Abs(fly.CargoS).ToString("0.00") + "m)");
        // the same pilot on keys that are only on or off, reacting a quarter second late, still gets there
        var keys = new ChainSim(new ChainConfig(), 3) { DroneControls = true };
        var lateQ = new System.Collections.Generic.Queue<float[]>();
        float kz = keys.Drones[0].P.Z;
        for (int i = 0; i < 120 * 40 && !keys.Finished && keys.Cargo.P.X < 55; i++) { KeyPilot(keys, keys.T < 5 ? 8f : keys.Cargo.P.X > 14 && keys.Cargo.P.X < 44 ? 15f : 9f, keys.T < 5 ? 0f : 3f, kz, lateQ); keys.Step(); }
        Check(!keys.Dropped && keys.Cargo.P.X >= 55, "stick: on/off keys with a 0.25s late reaction still carry the cargo 55m (" + keys.Cargo.P.X.ToString("0") + "m in " + keys.T.ToString("0.0") + "s, dropped " + keys.Dropped + ")");
        // pitch leans the drone and it keeps sliding after the stick is let go
        var coast = lifted();
        var c0 = coast.Drones[0];
        for (int i = 0; i < 72; i++) { c0.PitchIn = 1; c0.Throttle = 0; coast.Step(); }
        float leaned = c0.Pitch;
        c0.PitchIn = 0;
        float xr = c0.P.X;
        for (int i = 0; i < 120; i++) coast.Step();
        Check(leaned > 20f && c0.P.X - xr > 1.2f, "stick: holding pitch leans the drone (" + leaned.ToString("0") + " deg) and it slides on after release (" + (c0.P.X - xr).ToString("0.0") + "m in 1s)");
        // one clumsy push: forward held for 0.8 s, then hands off. It should wobble, not lose the cargo
        var push = lifted();
        var p0 = push.Drones[0];
        float worstTilt = 0;
        for (int i = 0; i < 600 && !push.Finished; i++) { p0.PitchIn = i < 96 ? 1 : 0; p0.Throttle = 0; push.Step(); worstTilt = Math.Max(worstTilt, push.Tilt); }
        Check(!push.Dropped, "stick: holding forward 0.8 s then letting go keeps the cargo on (worst tray tilt " + worstTilt.ToString("0") + " deg, moved " + push.Cargo.P.X.ToString("0.0") + "m)");
        // leaning without throttle costs lift
        var sinkS = lifted();
        var s0 = sinkS.Drones[0];
        float yb = s0.P.Y;
        for (int i = 0; i < 90; i++) { s0.RollIn = 1; s0.Throttle = 0; sinkS.Step(); }
        Check(s0.P.Y < yb - 0.3f, "stick: leaning hard without throttle sinks the drone (" + (yb - s0.P.Y).ToString("0.0") + "m)");
        // yaw turns the nose, and pitch then pushes the new way
        var turn = lifted();
        var t0 = turn.Drones[0];
        float h0 = t0.Heading;
        for (int i = 0; i < 100; i++) { t0.YawIn = 1; t0.Throttle = 0; turn.Step(); }
        t0.YawIn = 0;
        for (int i = 0; i < 60; i++) turn.Step();
        var nf = t0.Forward; var start = t0.P;
        for (int i = 0; i < 90; i++) { t0.PitchIn = 1; turn.Step(); }
        var mv = t0.P - start;
        float along = mv.X * nf.X + mv.Z * nf.Z;
        Check(t0.Heading - h0 > 60f && along > 0.5f && Math.Abs(mv.Z) > Math.Abs(mv.X) * 0.5f, "stick: yaw turns the nose " + (t0.Heading - h0).ToString("0") + " deg and pitch then flies the new way (" + along.ToString("0.0") + "m)");
        // hands off: gusts push the drone off its spot, so it has to be corrected
        var drift = lifted();
        var d0 = drift.Drones[0];
        d0.Throttle = d0.PitchIn = d0.RollIn = d0.YawIn = 0;
        var here = d0.P;
        for (int i = 0; i < 480; i++) drift.Step();
        var dv = d0.P - here;
        float off = MathF.Sqrt(dv.X * dv.X + dv.Z * dv.Z);
        Check(off > 0.5f, "stick: with hands off, gusts move the drone " + off.ToString("0.0") + "m in 4s");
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
        Check(wins >= runs * 0.6, "ride: computer crew arrives in " + wins + "/" + runs + " runs (avg " + (wins > 0 ? tSum / wins : 0).ToString("0") + "s of 120s)");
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
        // workload: every seat should have something to do most of the time, and no seat all of the time
        var busy = new float[3]; var acts = new float[3]; float secs = 0;
        for (int seed = 1; seed <= 20; seed++)
        {
            var w = new RideSim(new RideConfig(), -1, seed);
            while (!w.Finished && w.T < 400) w.Step(1f / 60f);
            for (int r = 0; r < 3; r++) { busy[r] += w.BusyWindows[r]; acts[r] += w.Actions[r]; }
            secs += w.Windows;
        }
        string load = "";
        for (int r = 0; r < 3; r++) load += (r == 0 ? "조향 " : r == 1 ? ", 동력 " : ", 균형 ") + (busy[r] / secs * 100).ToString("0") + "% of seconds (" + (acts[r] / secs * 60).ToString("0") + " presses/min)";
        float lo = Math.Min(busy[0], Math.Min(busy[1], busy[2])) / secs, hi = Math.Max(busy[0], Math.Max(busy[1], busy[2])) / secs;
        // steering is measured from a smooth computer steerer, which reads low: on keys a person steers most of the time
        Check(busy[0] / secs >= 0.3f && busy[1] / secs >= 0.35f && busy[1] / secs <= 0.9f && busy[2] / secs >= 0.35f && busy[2] / secs <= 0.8f, "ride: every seat has work most of the ride and none all of it (" + load + ")");
        // a balance rider who never presses anything: logs stop the bike dead, the front wheel lifts on climbs,
        // and with the weight centred the drops land rough, so the bike is slower than with a computer balance rider
        float lazyT = 0, botT = 0; int lazyLogs = 0, botLogs = 0, botHops = 0, botPops = 0, botJumps = 0;
        for (int seed = 1; seed <= 10; seed++)
        {
            var m = new RideSim(new RideConfig(), RideSim.Balance, seed);
            while (!m.Finished && m.T < 400) m.Step(1f / 60f);
            lazyT += m.Won ? m.T : 200; lazyLogs += m.LogHits;
            var bm = new RideSim(new RideConfig(), -1, seed);
            while (!bm.Finished && bm.T < 400) bm.Step(1f / 60f);
            botT += bm.Won ? bm.T : 200; botLogs += bm.LogHits; botHops += bm.Hops; botPops += bm.Pops; botJumps += bm.Jumps;
        }
        Check(lazyT > botT * 1.15f && lazyLogs > botLogs * 2, "ride: an idle balance rider costs time (avg " + (lazyT / 10).ToString("0") + "s vs " + (botT / 10).ToString("0") + "s, logs hit " + (lazyLogs / 10f).ToString("0.0") + " vs " + (botLogs / 10f).ToString("0.0") + " per ride; computer hops " + (botHops / 10f).ToString("0") + " times, pops " + botPops + " of " + botJumps + " jumps)");
        // weight matters on its own: leaning forward through the steep descents throws the riders over the bars
        int fwdCrash = 0, okCrash = 0;
        for (int seed = 1; seed <= 10; seed++)
        {
            var f = new RideSim(new RideConfig(), RideSim.Balance, seed);
            while (!f.Finished && f.T < 400) { f.Lean = 1; f.Step(1f / 60f); }
            fwdCrash += f.OverBars;
            var cb = new RideSim(new RideConfig(), -1, seed);
            while (!cb.Finished) cb.Step(1f / 60f);
            okCrash += cb.OverBars;
        }
        Check(fwdCrash > 10 && okCrash <= 3, "ride: weight forward on steep ground goes over the bars (" + fwdCrash + " times in 10 rides vs " + okCrash + " for the computer)");
        // power is a choice, not a rhythm: holding Space all the way burns the legs, overspeeds bends and
        // wastes the rollers, so it does worse than a rider who picks when to push
        float mashT = 0, smartT = 0, mashOver = 0, smartOver = 0; int tired = 0, mashCrash = 0, smartCrash = 0;
        for (int seed = 1; seed <= 10; seed++)
        {
            var m = new RideSim(new RideConfig(), RideSim.Power, seed);
            m.OnEvent = e => { if (e == "tired") tired++; };
            while (!m.Finished && m.T < 400) { m.PushInput = true; m.Step(1f / 60f); }
            mashT += m.Won ? m.T : 200; mashOver += m.OverSpeed; mashCrash += m.Crashes;
            var b2 = new RideSim(new RideConfig(), -1, seed);
            while (!b2.Finished && b2.T < 400) b2.Step(1f / 60f);
            smartT += b2.Won ? b2.T : 200; smartOver += b2.OverSpeed; smartCrash += b2.Crashes;
        }
        Check(mashT > smartT * 1.2f && tired > 0, "ride: holding Space all the way loses to choosing when to push (avg " + (mashT / 10).ToString("0") + "s vs " + (smartT / 10).ToString("0") + "s, legs gave out " + (tired / 10f).ToString("0.0") + " times a ride, overspeed in bends " + (mashOver / 10).ToString("0") + "s vs " + (smartOver / 10).ToString("0") + "s, crashes " + mashCrash + " vs " + smartCrash + ")");
        var kinds = new System.Collections.Generic.HashSet<HazardKind>();
        foreach (var h in new RideSim(new RideConfig(), -1, 4).Hazards) kinds.Add(h.Kind);
        Check(kinds.Count == 9, "ride: every kind of course feature and surprise appears on one ride (" + kinds.Count + " kinds)");
        Tricks();
        var a = new RideSim(new RideConfig(), -1, 9); var b = new RideSim(new RideConfig(), -1, 9);
        for (int i = 0; i < 3000; i++) { a.Step(1f / 60f); b.Step(1f / 60f); }
        Check(a.S == b.S && a.D == b.D, "ride: same seed gives the same ride");
    }

    /// <summary>Power seat played by a simple person: push when slow and the legs are fine, and do (or skip) the trick presses.</summary>
    static RideSim TrickRide(int seed, bool doTricks)
    {
        var r = new RideSim(new RideConfig(), RideSim.Power, seed);
        while (!r.Finished && r.T < 400)
        {
            var nr = r.Next();
            float want = nr != null && nr.Kind == HazardKind.Ramp && nr.S - r.S < 160 ? 36 : Math.Min(r.SafeAhead, r.SafeSpeed(r.S)) - 3;
            r.PushInput = r.Speed < want && (r.Stamina > 0.3f || (r.Pushing && r.Stamina > 0.05f));
            if (doTricks && r.TrickPhase == 1 && r.AirDur - r.AirT > 0.4f) r.TrickPress(r.TrickKey[RideSim.Power]);
            if (doTricks && r.TrickPhase == 2 && r.LandMarker > 0.5f) r.TrickLand();
            r.Step(1f / 60f);
        }
        return r;
    }

    static void Tricks()
    {
        int jumps = 0, perfect = 0, missed = 0, wins = 0; float bonus = 0;
        for (int seed = 1; seed <= 20; seed++)
        {
            var r = new RideSim(new RideConfig(), -1, seed);
            while (!r.Finished && r.T < 400) r.Step(1f / 60f);
            jumps += r.Jumps; perfect += r.Perfects; missed += r.MissedRamps; bonus += r.BonusTime; if (r.Won) wins++;
        }
        Check(jumps >= 20 * 3, "ride: the computer crew takes most jump ramps (" + (jumps / 20f).ToString("0.0") + " jumps of 5 per ride, " + (missed / 20f).ToString("0.0") + " missed, " + (perfect / 20f).ToString("0.0") + " perfect flips, " + (bonus / 20f).ToString("0.0") + "s won back per ride)");
        int okP = 0, okJ = 0, noP = 0, noJ = 0, noBad = 0;
        for (int seed = 1; seed <= 20; seed++)
        {
            var a = TrickRide(seed, true); okP += a.Perfects; okJ += a.Jumps;
            var b = TrickRide(seed, false); noP += b.Perfects; noJ += b.Jumps;
            noBad += b.Jumps - b.Perfects;
        }
        Check(okJ > 0 && okP > noP && noP == 0, "ride: a perfect flip needs the person's presses too (with them " + okP + " perfect of " + okJ + " jumps, without " + noP + " of " + noJ + ")");
        // the jump is earned by the power seat: never pushing means too slow to take off
        // rollers: pushing only down the back of each roller beats holding Space through them and beats coasting
        float[] exitV = new float[3];
        for (int mode = 0; mode < 3; mode++)
            for (int seed = 1; seed <= 10; seed++)
            {
                var r = new RideSim(new RideConfig(), RideSim.Power, seed);
                RideSection rs = null;
                foreach (var sec in r.Sections) if (sec.Kind == SectionKind.Rollers) rs = sec;
                while (!r.Finished && r.S < rs.End - 25)
                {
                    float ph = r.RollerPhase(r.S);
                    r.PushInput = ph < 0 ? r.Speed < Math.Min(r.SafeAhead, r.SafeSpeed(r.S)) - 3 && r.Stamina > 0.3f : mode == 0 ? ph >= 0.5f : mode == 1;
                    r.Step(1f / 60f);
                }
                exitV[mode] += r.Speed / 10;
            }
        Check(exitV[0] > exitV[1] + 2 && exitV[0] > exitV[2] + 2, "ride: on the rollers pumping beats holding Space and coasting (exit speed " + exitV[0].ToString("0") + " vs " + exitV[1].ToString("0") + " vs " + exitV[2].ToString("0") + ")");
        // skinny bridge: a steerer who lets go falls off; the computer steerer mostly stays on
        int idleFalls = 0, botFalls = 0;
        for (int seed = 1; seed <= 20; seed++)
        {
            var idle = new RideSim(new RideConfig(), RideSim.Steer, seed);
            while (!idle.Finished && idle.T < 400) { idle.SteerInput = 0; idle.Step(1f / 60f); }
            idleFalls += idle.BridgeFalls;
            var bot = new RideSim(new RideConfig(), -1, seed);
            while (!bot.Finished) bot.Step(1f / 60f);
            botFalls += bot.BridgeFalls;
        }
        Check(idleFalls >= 15 && botFalls <= 5, "ride: on the skinny bridge you have to steer (falls in 20 rides: " + idleFalls + " hands off vs " + botFalls + " computer)");
        // berms: the computer steerer rides the high line, and it carries more speed than the plain bend allows
        float highT = 0, bermT = 0, overPlain = 0;
        for (int seed = 1; seed <= 10; seed++)
        {
            var r = new RideSim(new RideConfig(), -1, seed);
            while (!r.Finished) { r.Step(1f / 60f); if (r.InBerm(r.S) && r.AirT <= 0) { bermT++; if (r.HighLine) highT++; if (r.Speed > r.SafeSpeed(r.S)) overPlain++; } }
        }
        Check(highT / bermT > 0.5f && overPlain / bermT > 0.2f, "ride: berms are ridden high and fast (high line " + (highT / bermT * 100).ToString("0") + "% of berm time, faster than a flat bend allows " + (overPlain / bermT * 100).ToString("0") + "%)");
        var slow = new RideSim(new RideConfig(), RideSim.Power, 5);
        while (!slow.Finished && slow.T < 400) { slow.PushInput = false; slow.Step(1f / 60f); }
        Check(slow.Jumps == 0, "ride: without pushing the bike is too slow for the ramps (" + slow.Jumps + " jumps, " + slow.MissedRamps + " rolled over)");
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
