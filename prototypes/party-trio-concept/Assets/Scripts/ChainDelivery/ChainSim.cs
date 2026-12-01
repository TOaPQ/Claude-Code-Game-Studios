// PROTOTYPE - NOT FOR PRODUCTION
// Question: do the three party-game concepts hold up in 3D with primitive-only art? Date: 2026-11-29
using System;
using System.Collections.Generic;
using System.Numerics;

namespace PartyTrio.ChainDelivery
{
    /// <summary>Tuning values for 사슬 배달. Metres and seconds. Edit here, not in the rules.</summary>
    public sealed class ChainConfig
    {
        public float Step = 1f / 120f;
        /// <summary>Rope length between a drone and its corner of the tray. Ropes never stretch.</summary>
        public float Rope = 2.6f;
        /// <summary>Half size of the tray along the street (x) and across it (z).</summary>
        public float TrayHalfX = 2.4f, TrayHalfZ = 1.5f;
        public float PointR = 0.25f;
        public float DroneR = 1f;
        /// <summary>Half size of the cargo box that rides loose on the tray.</summary>
        public float CargoHalf = 0.7f;
        /// <summary>Grip between cargo and tray. The cargo starts to slide when the tray tilts past atan(Mu), about 13 degrees.</summary>
        public float Mu = 0.24f;
        /// <summary>Tray weight carried by each drone, and the cargo's weight, with one drone weighing 1.</summary>
        public float TrayMassPer = 0.12f, CargoMass = 0.45f;
        /// <summary>The cargo also fails after this many electric hits.</summary>
        public int CargoHp = 5;
        public float Thrust = 24f;
        public float Grav = 54f;
        /// <summary>How fast a held key builds up to full thrust (per second). Low values make taps gentle.</summary>
        public float Ramp = 2.2f;
        /// <summary>Seconds a drone takes to trim its hover to the weight on its rope.</summary>
        public float TrimTime = 0.2f;
        /// <summary>Most sideways rope pull a drone trims out by itself.</summary>
        public float SideTrim = 8f;
        /// <summary>Seconds over which the tray's jolts are averaged before the cargo feels them.</summary>
        public float JoltTime = 0.05f;
        /// <summary>Seconds a shocked drone stays off.</summary>
        public float DeadTime = 0.8f;
        /// <summary>Seconds of immunity after a drone turns back on.</summary>
        public float Immune = 1.2f;
        public float CargoImmune = 1.5f;
        /// <summary>Seconds between the cargo leaving the tray and the round ending.</summary>
        public float DropTime = 1.4f;
        /// <summary>Distance along the street (x) to the near edge of the landing roof.</summary>
        public float Goal = 300f;
        /// <summary>Height of the landing roof.</summary>
        public float RoofH = 10f;
        /// <summary>The street runs from MinX to Goal + EndPad. Nothing can leave it.</summary>
        public float MinX = -14f;
        public float EndPad = 30f;
        /// <summary>Flight ceiling.</summary>
        public float Top = 40f;
        public float HalfZ = 6f;
        /// <summary>Share of full thrust the built-in route flies with. Gentle enough to keep the cargo on.</summary>
        public float AutoCap = 0.55f;
        /// <summary>How hard computer drones chase their place, and how much of the leader's thrust they copy at once (0 to 1).</summary>
        public float BotGain = 1.0f, BotAhead = 0.5f;
        /// <summary>Fastest computer drones climb or dive (m/s). A leader that climbs or dives faster leaves them behind and tips the tray.</summary>
        public float BotClimb = 4.5f;
        public float DroneDamp = 0.975f;
        public float DeadDamp = 0.995f;
        public float TrayDamp = 0.99f;
        public float WindForce = 12f;

        // Drone sticks (사람이 조종하는 드론, DroneControls on): mode 2 like a real remote.
        /// <summary>Most the drone tilts when pitch or roll is held, in degrees, and how long it takes to lean over (s).</summary>
        public float MaxTilt = 28f, TiltTime = 0.22f;
        /// <summary>Sideways push at full tilt (m/s2). The drone moves because it leans, so it starts and stops late.</summary>
        public float TiltAcc = 22f;
        /// <summary>Fastest turn (deg/s) and how fast the turn builds up and dies away (deg/s2).</summary>
        public float YawRate = 110f, YawAcc = 420f;
        /// <summary>Climb or dive push at full throttle (m/s2).</summary>
        public float ClimbAcc = 18f;
        /// <summary>Lift lost when leaning: a tilted drone sinks unless throttle makes up for it (m/s2 per unit of lost lift).</summary>
        public float TiltSink = 60f;
        /// <summary>Air drag per step for a stick-flown drone, sideways and up/down. Near 1 means it coasts a long way.</summary>
        public float StickDampH = 0.994f, StickDampV = 0.988f;
        /// <summary>Gusty air that nudges a stick-flown drone off its line (m/s2).</summary>
        public float Turb = 1.5f;
    }

    /// <summary>A drone, a tray corner or the cargo: a point mass moved by position Verlet.</summary>
    public sealed class Body
    {
        public Vector3 P, Prev, Input;
        /// <summary>Thrust actually applied: Input eased by the ramp.</summary>
        public Vector3 Cmd;
        /// <summary>Trim that cancels the steady pull of this drone's rope, and the pull measured this step.</summary>
        public Vector3 Trim, Pull;
        public float Dead, Imm;
        public int Zaps;
        /// <summary>Flown with sticks (DroneControls): throttle, yaw, pitch and roll, each -1 to 1.</summary>
        public bool Manual;
        public float Throttle, YawIn, PitchIn, RollIn;
        /// <summary>Heading in degrees like Unity's yaw (90 looks down the street, +x), turn speed, and the lean it has now (degrees, + pitch is nose down).</summary>
        public float Heading = 90f, YawVel, Pitch, Roll;
        /// <summary>Unit vectors the nose and the right side point along (flat).</summary>
        public Vector3 Forward { get { float h = Heading * 0.017453292f; return new Vector3(MathF.Sin(h), 0, MathF.Cos(h)); } }
        public Vector3 Right { get { float h = Heading * 0.017453292f; return new Vector3(MathF.Cos(h), 0, -MathF.Sin(h)); } }
    }

    /// <summary>Axis-aligned solid block.</summary>
    public struct Block
    {
        public Vector3 Min, Max;
        public Block(Vector3 min, Vector3 max) { Min = min; Max = max; }
    }

    /// <summary>Electric obstacle: a box that blinks or slides, or a turning paddle.</summary>
    public sealed class Hazard
    {
        /// <summary>True for the turning paddle, false for a box.</summary>
        public bool IsBar;
        public Vector3 Center, Size;
        /// <summary>Blink period in seconds. 0 means always on.</summary>
        public float Period, Phase, OnFrac;
        /// <summary>Up-and-down travel for moving plates.</summary>
        public float MoveAmp, MoveSpeed, MovePhase;
        /// <summary>Paddle half length and turn speed (radians per second).</summary>
        public float Len, Speed;

        /// <summary>Is the electricity on at time t?</summary>
        public bool On(float t)
        {
            if (IsBar || Period <= 0f) return true;
            return ((t + Phase) % Period) < Period * OnFrac;
        }

        /// <summary>Seconds until a blinking hazard next turns on (0 while on).</summary>
        public float OffFor(float t)
        {
            if (Period <= 0f) return 0f;
            return On(t) ? 0f : Period - ((t + Phase) % Period);
        }

        /// <summary>Centre of the box at time t (moving plates slide up and down).</summary>
        public Vector3 CenterAt(float t)
        {
            return new Vector3(Center.X, Center.Y + (MoveAmp > 0f ? MathF.Sin(t * MoveSpeed + MovePhase) * MoveAmp : 0f), Center.Z);
        }

        /// <summary>Paddle angle at time t.</summary>
        public float Angle(float t) { return t * Speed; }
    }

    /// <summary>A stretch of the street where wind pushes everything (headwind or downdraft).</summary>
    public struct WindZone
    {
        public float X0, X1, Fx, Fy;
    }

    /// <summary>A wall across the street with one opening. Kept for drawing; collision uses the solid blocks.</summary>
    public struct Gap
    {
        public float X, Y0, Y1;
    }

    /// <summary>
    /// Rules and physics for 사슬 배달, free of any engine type so it can be tested headless.
    /// Each drone holds one corner of a flat tray by a rope. The cargo rides loose on the tray:
    /// it grips by friction only, so a tilted or jerked tray lets it slide off and fall.
    /// The team carries the tray sideways along a street to a landing roof.
    /// </summary>
    public sealed class ChainSim
    {
        public readonly ChainConfig Cfg;
        public readonly List<Body> Drones = new List<Body>();
        /// <summary>Tray corners, one per drone, held rigid to each other.</summary>
        public readonly List<Body> Points = new List<Body>();
        public readonly Body Cargo = new Body();
        public readonly List<Block> Solids = new List<Block>();
        public readonly List<Gap> Gaps = new List<Gap>();
        public readonly List<Hazard> Hazards = new List<Hazard>();
        public readonly List<WindZone> Winds = new List<WindZone>();
        public readonly List<KeyValuePair<float, string>> Hints = new List<KeyValuePair<float, string>>();

        public float T;
        public int CargoHp;
        /// <summary>Furthest the cargo has got along the street.</summary>
        public float Far;
        public bool Finished, Won;
        /// <summary>Tray centre and its axes: U along the tray, W across it, N out of its top face.</summary>
        public Vector3 TrayC, TrayU = Vector3.UnitX, TrayW = Vector3.UnitZ, TrayN = Vector3.UnitY;
        /// <summary>Where the cargo sits on the tray, measured from the tray centre along U and W.</summary>
        public float CargoS, CargoR;
        /// <summary>True while the tray is holding the cargo up. Dropped turns true once it has gone over the edge.</summary>
        public bool OnTray, Dropped;
        /// <summary>When true, drone 0 follows the built-in route (used by tests and demo).</summary>
        public bool Auto;
        /// <summary>When true, drone 1 is driven by a second person instead of the computer.</summary>
        public bool TwoPlayer;
        /// <summary>When true, people fly their drones with sticks like a real remote instead of pushing it around.</summary>
        public bool DroneControls;
        /// <summary>Raised when a drone is shocked (index) or the cargo is hit (-1).</summary>
        public Action<int> OnShock;

        int autoIndex;
        float dropT, slideS, slideR;
        Vector3 trayVel, trayAcc;
        Vector3 prevC, prevU, prevW;
        readonly List<Vector3> slot = new List<Vector3>();     // drone rest place relative to the tray centre
        readonly List<Vector3> corner = new List<Vector3>();   // tray corner relative to the tray centre
        readonly List<Waypoint> route = new List<Waypoint>();

        struct Waypoint { public Vector3 P; public Func<float, bool> Wait; }

        public ChainSim(ChainConfig cfg, int droneCount)
        {
            Cfg = cfg;
            int n = Math.Max(2, Math.Min(4, droneCount));
            float hx = cfg.TrayHalfX, hz = cfg.TrayHalfZ;
            if (n == 2) { corner.Add(new Vector3(-hx, 0, 0)); corner.Add(new Vector3(hx, 0, 0)); }
            else if (n == 3) { corner.Add(new Vector3(-hx, 0, -hz / 2)); corner.Add(new Vector3(hx, 0, -hz / 2)); corner.Add(new Vector3(0, 0, hz)); }   // centred, so each drone carries a third
            else { corner.Add(new Vector3(-hx, 0, -hz)); corner.Add(new Vector3(hx, 0, -hz)); corner.Add(new Vector3(hx, 0, hz)); corner.Add(new Vector3(-hx, 0, hz)); }
            const float lean = 0.8f;   // drones hold their ropes a little outward, like hands on a stretcher
            float up = MathF.Sqrt(cfg.Rope * cfg.Rope - lean * lean);
            var origin = new Vector3(0, cfg.PointR, 0);
            for (int i = 0; i < n; i++)
            {
                Vector3 c = corner[i];
                Vector3 outward = c.X != 0 ? new Vector3(Math.Sign(c.X) * lean, 0, 0) : new Vector3(0, 0, Math.Sign(c.Z) * lean);
                slot.Add(c + outward + new Vector3(0, up, 0));
                Points.Add(new Body { P = origin + c, Prev = origin + c });
                Drones.Add(new Body { P = origin + slot[i], Prev = origin + slot[i] });
            }
            CargoHp = cfg.CargoHp;
            Cargo.P = Cargo.Prev = origin + new Vector3(0, cfg.CargoHalf, 0);
            Frame();
            prevC = TrayC; prevU = TrayU; prevW = TrayW;
            OnTray = true;
            BuildCourse();
        }

        /// <summary>Tray tilt away from level, in degrees.</summary>
        public float Tilt { get { return MathF.Acos(Math.Min(1f, Math.Abs(TrayN.Y))) * 57.29578f; } }

        /// <summary>Tilt at which the cargo starts to slide, in degrees.</summary>
        public float SlipTilt { get { return MathF.Atan(Cfg.Mu) * 57.29578f; } }

        /// <summary>Text for the "지금 할 일" line at the cargo's current place along the street.</summary>
        public string HintNow()
        {
            if (Dropped) return "짐이 판에서 떨어졌다!";
            foreach (var d in Drones) if (d.Dead > 0) return "드론이 꺼졌다! 판이 기울지 않게 버티기";
            if (Tilt > SlipTilt * 0.75f) return "판이 기울었다! 낮은 쪽을 올리기";
            string s = "";
            foreach (var h in Hints) if (Cargo.P.X >= h.Key) s = h.Value;
            return s;
        }

        // ---------- course ----------

        void Hint(float x, string text) { Hints.Add(new KeyValuePair<float, string>(x, text)); }

        /// <summary>Seconds the whole team needs to get through a curtain from its waiting place.</summary>
        float Need() { return 4.0f; }

        void Go(float x, float y, Func<float, bool> wait = null) { route.Add(new Waypoint { P = new Vector3(x, y, 0), Wait = wait }); }

        /// <summary>Building standing on the street.</summary>
        void AddBuilding(float x0, float x1, float h)
        {
            Solids.Add(new Block(new Vector3(x0, 0, -Cfg.HalfZ), new Vector3(x1, h, Cfg.HalfZ)));
        }

        /// <summary>Skybridge hanging down from above the flight ceiling.</summary>
        void AddBridge(float x0, float x1, float bottom)
        {
            Solids.Add(new Block(new Vector3(x0, bottom, -Cfg.HalfZ), new Vector3(x1, Cfg.Top + 6f, Cfg.HalfZ)));
        }

        /// <summary>Wall across the street with an opening between y0 and y1.</summary>
        void AddGap(float x, float y0, float y1)
        {
            AddBuilding(x - 1f, x + 1f, y0);
            AddBridge(x - 1f, x + 1f, y1);
            Gaps.Add(new Gap { X = x, Y0 = y0, Y1 = y1 });
        }

        /// <summary>Blinking electric curtain across the street between two heights.</summary>
        Hazard AddNet(float x, float y0, float y1, float period, float phase, float onFrac)
        {
            var e = new Hazard
            {
                Center = new Vector3(x, (y0 + y1) / 2, 0), Size = new Vector3(0.6f, y1 - y0, Cfg.HalfZ * 2),
                Period = period, Phase = phase, OnFrac = onFrac,
            };
            Hazards.Add(e);
            return e;
        }

        /// <summary>Electric block that slides up and down across the flight path.</summary>
        Hazard AddPlate(float x, float midY, float amp, float speed, float phase)
        {
            var e = new Hazard
            {
                Center = new Vector3(x, midY, 0), Size = new Vector3(3f, 12f, Cfg.HalfZ * 2),
                MoveAmp = amp, MoveSpeed = speed, MovePhase = phase,
            };
            Hazards.Add(e);
            return e;
        }

        void AddBar(float x, float y, float len, float speed)
        {
            Hazards.Add(new Hazard { IsBar = true, Center = new Vector3(x, y, 0), Len = len, Speed = speed });
        }

        void AddWind(float x0, float x1, float dirX, float dirY)
        {
            Winds.Add(new WindZone { X0 = x0, X1 = x1, Fx = dirX * Cfg.WindForce, Fy = dirY * Cfg.WindForce });
        }

        // The street, left to right. Waypoints are for drone 0, which holds the rear-left corner:
        // the tray rides about 2.5 m under the drones and the team is about 7 m long.
        void BuildCourse()
        {
            float cruise = 14f;
            Hint(-100, "다 같이 천천히 들어 올려, 판을 수평으로 유지하며 오른쪽으로");
            Go(0, 7); Go(8, cruise);

            AddBuilding(24, 40, 8); Hint(12, "낮은 건물. 다 같이 같은 높이로 넘어가기");
            Go(18, 17); Go(46, 17);

            AddGap(64, 10, 25); Hint(46, "벽의 틈으로 지나가기. 급하게 멈추면 짐이 미끄러진다");
            Go(54, 19); Go(72, 19);

            var net1 = AddNet(96, 0, Cfg.Top, 7, 0, 0.35f); Hint(74, "전기 그물 앞에서 부드럽게 멈췄다가, 꺼졌을 때 지나가기");
            Go(84, cruise, t => net1.OffFor(t) >= Need()); Go(108, cruise);

            AddWind(116, 150, 0, -0.6f); AddBuilding(124, 142, 12); Hint(108, "내리바람! 판이 지붕에 닿지 않게 다 같이 버티기");
            Go(116, 21); Go(150, 21);

            var plate = AddPlate(168, 20, 11, 0.7f, 0); Hint(150, "오르내리는 전기 판. 올라갔을 때 아래로 낮게");
            Go(156, 6, t => plate.CenterAt(t).Y > 14.5f && plate.CenterAt(t + 0.3f).Y > plate.CenterAt(t).Y); Go(180, 6);

            AddBar(198, 25, 9, 1.25f); Hint(180, "도는 전기 막대 아래로 낮게");
            Go(186, 11); Go(212, 11);

            // tunnel: a building below and a skybridge above leave a long low channel, with a net inside
            AddBuilding(224, 248, 7); AddBridge(224, 248, 22);
            var net2 = AddNet(238, 7, 22, 7, 0.5f, 0.34f); Hint(212, "좁은 통로. 높이를 맞춰 들어가고, 안쪽 전기 그물이 꺼질 때 지나가기");
            Go(216, 15.5f); Go(227, 15.5f, t => net2.OffFor(t) >= Need()); Go(252, 15.5f);

            AddWind(256, 292, -0.7f, 0);
            var net3 = AddNet(270, 0, Cfg.Top, 7, 0, 0.35f); var net4 = AddNet(284, 0, Cfg.Top, 7, 3.5f, 0.35f);
            Hint(254, "맞바람과 번갈아 켜지는 전기 그물 두 장. 바람에 짐이 밀린다");
            Go(258, cruise, t => net3.OffFor(t) >= Need()); Go(273.5f, cruise, t => net4.OffFor(t) >= Need()); Go(289, 17);

            AddBuilding(Cfg.Goal - 4, Cfg.Goal + Cfg.EndPad, Cfg.RoofH); Hint(288, "착륙장이 보인다! 판을 옥상에 살며시 내려놓기");
            Go(Cfg.Goal + 6, Cfg.RoofH + 7); Go(Cfg.Goal + 6, Cfg.RoofH + 2.4f, t => false);
        }

        // ---------- control ----------

        void Control()
        {
            var D = Drones;
            for (int i = 0; i < D.Count; i++)
            {
                var d = D[i];
                if (d.Dead > 0) { d.Input = Vector3.Zero; continue; }
                if (i == 0 && !Auto) continue;                // person 1 (input set by the view)
                if (i == 1 && TwoPlayer) continue;            // person 2
                if (i == 0) { AutoPilot(d); continue; }
                Follow(i, d);
            }
        }

        Vector3 Vel(Body b) { return (b.P - b.Prev) / Cfg.Step; }

        void AutoPilot(Body d)
        {
            if (autoIndex >= route.Count) autoIndex = route.Count - 1;
            var w = route[autoIndex];
            Vector3 target = w.P + new Vector3(0, 0, slot[0].Z);
            Vector3 to = target - d.P, v = Vel(d);
            bool stopHere = w.Wait != null && !w.Wait(T);
            // cruise through plain waypoints by aiming a little past them; brake only where the route waits
            float aimX = stopHere ? to.X : to.X + 3f;
            // climbs and dives at most at half the computer drones' climb speed, so they keep up and the tray stays level
            float vy = Math.Max(-Cfg.BotClimb * 0.5f, Math.Min(Cfg.BotClimb * 0.5f, to.Y * 0.8f));
            var pd = new Vector3(Clamp(aimX / 5f - v.X * 0.12f), Clamp((vy - v.Y) * 0.5f / Cfg.AutoCap), Clamp(to.Z / 2f - v.Z * 0.3f));
            d.Input = pd * Cfg.AutoCap - WindAt(d.P.X) / Cfg.Thrust;
            bool near = Math.Abs(to.X) < (w.Wait == null ? 2.5f : 1.2f) && Math.Abs(to.Y) < 1.6f;
            if (near && !stopHere && autoIndex < route.Count - 1) autoIndex++;
        }

        void Follow(int i, Body d)
        {
            var D = Drones;
            int leaders = TwoPlayer ? 2 : 1;
            Vector3 origin = Vector3.Zero, ff = Vector3.Zero, lv = Vector3.Zero;
            bool leaderDown = false;
            for (int l = 0; l < leaders; l++)
            {
                if (D[l].Dead > 0) leaderDown = true;
                origin += (D[l].P - slot[l]) / leaders;
                ff += D[l].Cmd / leaders;
                lv += Vel(D[l]) / leaders;
            }
            if (leaderDown) { d.Input = Vel(d) * -0.3f; return; }   // hold still rather than follow a falling drone down
            Vector3 to = origin + slot[i] - d.P, rv = Vel(d) - lv;
            // they chase the leader's place rather than copy its keys, so a sudden move leaves them a beat behind and the tray tilts
            float g = Cfg.BotGain, k = Cfg.BotGain * 0.3f;
            // height is matched by climb speed, and that speed is capped: careful teammates, not a rigid frame
            float vy = Math.Max(-Cfg.BotClimb, Math.Min(Cfg.BotClimb, to.Y * 2f + lv.Y));
            float iy = (vy - Vel(d).Y) * 0.5f;
            d.Input = new Vector3(ff.X * Cfg.BotAhead + Clamp(to.X * g - rv.X * k), Clamp(iy), ff.Z * Cfg.BotAhead + Clamp(to.Z * g - rv.Z * k));
        }

        /// <summary>
        /// A real drone's sticks: yaw turns the nose, pitch and roll lean the drone, and leaning is what pushes it.
        /// The lean takes time to build and to level out, the drone keeps sliding until you lean the other way,
        /// leaning costs lift so it sinks, and gusty air keeps nudging it.
        /// </summary>
        Vector3 StickFlight(Body d, int i, float dt)
        {
            d.YawVel = Toward(d.YawVel, Clamp(d.YawIn) * Cfg.YawRate, Cfg.YawAcc * dt);
            d.Heading += d.YawVel * dt;
            float k = 1 - MathF.Exp(-dt / Cfg.TiltTime);
            d.Pitch += (Clamp(d.PitchIn) * Cfg.MaxTilt - d.Pitch) * k;
            d.Roll += (Clamp(d.RollIn) * Cfg.MaxTilt - d.Roll) * k;
            float pr = d.Pitch * 0.017453292f, rr = d.Roll * 0.017453292f;
            float gain = Cfg.TiltAcc / MathF.Tan(Cfg.MaxTilt * 0.017453292f);
            Vector3 push = (d.Forward * MathF.Tan(pr) + d.Right * MathF.Tan(rr)) * gain;
            d.Cmd = new Vector3(0, Toward(d.Cmd.Y, Clamp(d.Throttle), Cfg.Ramp * 1.5f * dt), 0);
            float lost = 1 - MathF.Cos(pr) * MathF.Cos(rr);
            Vector3 gust = new Vector3(MathF.Sin(T * 0.73f + i * 2.1f) + 0.5f * MathF.Sin(T * 1.9f + i),
                                       0.35f * MathF.Sin(T * 1.13f + i * 0.7f),
                                       MathF.Cos(T * 0.57f + i * 3.3f) + 0.5f * MathF.Sin(T * 2.3f + i * 1.7f)) * Cfg.Turb;
            return push + new Vector3(0, d.Cmd.Y * Cfg.ClimbAcc - lost * Cfg.TiltSink, 0) + d.Trim + gust;
        }

        static float Clamp(float v) { return v < -1 ? -1 : v > 1 ? 1 : v; }

        static float Toward(float a, float b, float step) { return Math.Abs(b - a) <= step ? b : a + Math.Sign(b - a) * step; }

        // ---------- step ----------

        /// <summary>Advances the simulation by one fixed step (Cfg.Step seconds).</summary>
        public void Step()
        {
            if (Finished) return;
            float dt = Cfg.Step, dt2 = dt * dt;
            T += dt;
            var D = Drones;
            int n = D.Count;
            Control();

            for (int i = 0; i < n; i++)
            {
                var d = D[i];
                if (d.Dead > 0)
                {
                    d.Dead -= dt;
                    if (d.Dead <= 0) d.Imm = Cfg.Immune;
                }
                if (d.Imm > 0) d.Imm -= dt;
                Vector3 acc;
                bool stick = DroneControls && ((i == 0 && !Auto) || (i == 1 && TwoPlayer));
                d.Manual = stick;
                if (d.Dead > 0) { acc = new Vector3(0, -Cfg.Grav * 0.6f, 0); d.Cmd = Vector3.Zero; d.Pitch *= 0.98f; d.Roll *= 0.98f; }
                else if (stick) acc = StickFlight(d, i, dt);
                else
                {
                    Vector3 inp = d.Input;
                    bool person = (i == 0 && !Auto) || (i == 1 && TwoPlayer);
                    float m = inp.Length(), most = person ? 1f : 1.4f;   // computer drones keep a little in reserve to hold formation
                    if (m > most) inp *= most / m;
                    float step = (person ? Cfg.Ramp : Cfg.Ramp * 3f) * dt;
                    d.Cmd = new Vector3(Toward(d.Cmd.X, inp.X, step), Toward(d.Cmd.Y, inp.Y, step), Toward(d.Cmd.Z, inp.Z, step));
                    acc = d.Cmd * Cfg.Thrust + d.Trim;
                }
                acc += WindAt(d.P.X) * (d.Dead > 0 ? 0.6f : 1f);
                float damp = d.Dead > 0 ? Cfg.DeadDamp : Cfg.DroneDamp;
                Vector3 v = (d.P - d.Prev) * damp;
                if (d.Manual && d.Dead <= 0)
                {
                    v = d.P - d.Prev;
                    v = new Vector3(v.X * Cfg.StickDampH, v.Y * Cfg.StickDampV, v.Z * Cfg.StickDampH);
                }
                d.Prev = d.P;
                d.P += v + acc * dt2;
                d.Pull = Vector3.Zero;
            }
            foreach (var p in Points)
            {
                Vector3 acc = WindAt(p.P.X) * 0.3f + new Vector3(0, -Cfg.Grav, 0);
                Vector3 v = (p.P - p.Prev) * Cfg.TrayDamp;
                p.Prev = p.P;
                p.P += v + acc * dt2;
            }
            {
                var c = Cargo;
                if (c.Imm > 0) c.Imm -= dt;
                if (Dropped)
                {
                    Vector3 v = c.P - c.Prev;
                    c.Prev = c.P;
                    c.P += v + new Vector3(0, -Cfg.Grav, 0) * dt2;
                }
            }

            // each corner carries its share of the tray plus the part of the cargo that rests near it
            var wp = new float[n];
            float sum = 0;
            float sxx = 0, szz = 0;
            foreach (var c in corner) { sxx += c.X * c.X; szz += c.Z * c.Z; }
            for (int i = 0; i < n; i++)
            {
                // static share of a load at (CargoS, CargoR): even at the centre, more for the corners it is near
                float a = 1f / n + CargoS * corner[i].X / sxx + (szz > 0 ? CargoR * corner[i].Z / szz : 0f);
                wp[i] = Math.Max(0.02f, a); sum += wp[i];
            }
            for (int i = 0; i < n; i++) wp[i] = 1f / (Cfg.TrayMassPer + (OnTray ? wp[i] / sum * Cfg.CargoMass : 0f));

            for (int it = 0; it < 8; it++)
            {
                for (int i = 0; i < n; i++)
                {
                    Vector3 d = Points[i].P - D[i].P;
                    float dist = d.Length();
                    if (dist <= Cfg.Rope) continue;
                    float k = (dist - Cfg.Rope) / dist;
                    Vector3 move = d * (k / (1 + wp[i]));
                    D[i].P += move;
                    D[i].Pull -= move;
                    Points[i].P -= d * (k * wp[i] / (1 + wp[i]));
                }
                for (int i = 0; i < n; i++)
                    for (int j = i + 1; j < n; j++)
                    {
                        Vector3 d = Points[j].P - Points[i].P;
                        float dist = d.Length(), rest = (corner[j] - corner[i]).Length();
                        if (dist < 0.0001f) continue;
                        float k = (dist - rest) / dist / (wp[i] + wp[j]);
                        Points[i].P += d * (k * wp[i]);
                        Points[j].P -= d * (k * wp[j]);
                    }
                for (int i = 0; i < n; i++)
                    for (int j = i + 1; j < n; j++)
                    {
                        Vector3 d = D[j].P - D[i].P;
                        float dist = d.Length();
                        if (dist < Cfg.DroneR * 2 && dist > 0.001f)
                        {
                            float k = (dist - Cfg.DroneR * 2) / dist / 2;
                            D[i].P += d * k;
                            D[j].P -= d * k;
                        }
                    }
                foreach (var d in D) Collide(d, Cfg.DroneR);
                foreach (var p in Points) Collide(p, Cfg.PointR);
            }
            // a live drone slowly trims its hover to the weight it feels, so a steady load needs no key held
            foreach (var d in D)
            {
                if (d.Dead > 0) continue;
                // sideways it only trims a little, so a drone that flies off still drags the tray and the others
                Vector3 felt = d.Pull / dt2;
                float side = MathF.Sqrt(felt.X * felt.X + felt.Z * felt.Z), k = side > Cfg.SideTrim ? Cfg.SideTrim / side : 1f;
                felt = new Vector3(felt.X * k, Math.Max(0f, Math.Min(Cfg.Thrust * 0.9f, felt.Y)), felt.Z * k);
                d.Trim += (felt - d.Trim) * (dt / Cfg.TrimTime);
            }

            prevC = TrayC; prevU = TrayU; prevW = TrayW;
            Frame();
            CarryCargo();

            foreach (var e in Hazards)
            {
                if (!Dropped && Touches(e, Cargo.P, Cfg.CargoHalf) && Cargo.Imm <= 0)
                {
                    CargoHp--;
                    Cargo.Imm = Cfg.CargoImmune;
                    if (OnShock != null) OnShock(-1);
                    if (CargoHp <= 0) { Finished = true; Won = false; return; }
                }
                for (int i = 0; i < n; i++)
                {
                    var d = D[i];
                    if (d.Dead > 0 || d.Imm > 0) continue;
                    if (!Touches(e, d.P, Cfg.DroneR)) continue;
                    d.Dead = Cfg.DeadTime;
                    d.Zaps++;
                    if (OnShock != null) OnShock(i);
                }
            }

            if (Dropped)
            {
                dropT += dt;
                if (dropT > Cfg.DropTime) { Finished = true; Won = false; }
                return;
            }
            if (Cargo.P.X > Far) Far = Cargo.P.X;
            if (OnTray && Cargo.P.X > Cfg.Goal + 1.7f && TrayC.Y < Cfg.RoofH + 0.7f)
            {
                bool ok = true;
                foreach (var d in D) if (d.Dead > 0) ok = false;
                if (ok) { Finished = true; Won = true; }
            }
        }

        /// <summary>Works out the tray's centre and axes from its corners.</summary>
        void Frame()
        {
            int n = Points.Count;
            Vector3 c = Vector3.Zero;
            foreach (var p in Points) c += p.P / n;
            Vector3 u = Points[1].P - Points[0].P, nn;
            if (n == 2)
            {
                // two ropes cannot stop the tray rolling about the line between them: it is kept level that way
                Vector3 w0 = Vector3.Cross(u, Vector3.UnitY);
                if (w0.LengthSquared() < 0.0001f) return;
                nn = Vector3.Cross(Vector3.Normalize(w0), u);
            }
            else if (n == 3) nn = Vector3.Cross(Points[1].P - Points[0].P, Points[2].P - Points[0].P);
            else nn = Vector3.Cross(Points[2].P - Points[0].P, Points[3].P - Points[1].P);
            if (nn.LengthSquared() < 0.0001f) return;
            nn = Vector3.Normalize(nn);
            if (nn.Y < 0) nn = -nn;
            u -= nn * Vector3.Dot(u, nn);
            if (u.LengthSquared() < 0.0001f) return;
            u = Vector3.Normalize(u);
            TrayC = c; TrayN = nn; TrayU = u; TrayW = Vector3.Cross(u, nn);
            if (TrayW.Z < 0) TrayW = -TrayW;
        }

        /// <summary>
        /// Slides the cargo over the tray. It feels gravity along the tilt and the tray's own jolts,
        /// and grips by friction only; once its centre passes an edge it falls free.
        /// </summary>
        void CarryCargo()
        {
            var c = Cargo;
            float dt = Cfg.Step;
            if (Dropped)
            {
                if (Collide(c, Cfg.CargoHalf)) dropT = Math.Max(dropT, Cfg.DropTime - 0.5f);
                return;
            }
            Vector3 vel = (TrayC - prevC) / dt;
            Vector3 jolt = (vel - trayVel) / dt;
            trayVel = vel;
            trayAcc += (jolt - trayAcc) * Math.Min(1f, dt / Cfg.JoltTime);
            // what the cargo feels, seen from the tray: gravity and wind, minus the tray's own acceleration
            Vector3 feel = new Vector3(0, -Cfg.Grav, 0) + WindAt(c.P.X) * 0.3f - trayAcc;
            float press = Math.Max(0f, -Vector3.Dot(feel, TrayN));
            float fs = Vector3.Dot(feel, TrayU), fr = Vector3.Dot(feel, TrayW);
            float drive = MathF.Sqrt(fs * fs + fr * fr), grip = Cfg.Mu * press;
            float speed = MathF.Sqrt(slideS * slideS + slideR * slideR);
            if (speed < 0.03f && drive <= grip) { slideS = 0; slideR = 0; }
            else
            {
                // friction acts against the slide (or against the push, from rest)
                float dirS = speed >= 0.03f ? slideS / speed : fs / drive, dirR = speed >= 0.03f ? slideR / speed : fr / drive;
                float ns = slideS + (fs - grip * dirS) * dt, nr = slideR + (fr - grip * dirR) * dt;
                if (speed >= 0.03f && ns * slideS + nr * slideR <= 0) { ns = 0; nr = 0; }   // friction stops it, never reverses it
                slideS = ns; slideR = nr;
            }
            CargoS += slideS * dt; CargoR += slideR * dt;
            c.Prev = c.P;
            c.P = TrayC + TrayU * CargoS + TrayW * CargoR + TrayN * Cfg.CargoHalf;
            OnTray = true;
            if (Math.Abs(CargoS) > Cfg.TrayHalfX || Math.Abs(CargoR) > Cfg.TrayHalfZ)
            {
                Dropped = true; OnTray = false;
                c.Prev = c.P - (vel + TrayU * slideS + TrayW * slideR) * dt;
            }
        }

        Vector3 WindAt(float x)
        {
            Vector3 f = Vector3.Zero;
            foreach (var w in Winds) if (x > w.X0 && x < w.X1) f += new Vector3(w.Fx, w.Fy, 0);
            return f;
        }

        bool Touches(Hazard e, Vector3 p, float r)
        {
            if (e.IsBar)
            {
                float a = e.Angle(T), cx = MathF.Cos(a) * e.Len, cy = MathF.Sin(a) * e.Len;
                return SegDist(p.X, p.Y, e.Center.X - cx, e.Center.Y - cy, e.Center.X + cx, e.Center.Y + cy) < r + 0.2f;
            }
            if (!e.On(T)) return false;
            Vector3 c = e.CenterAt(T), half = e.Size * 0.5f;
            Vector3 n = Vector3.Clamp(p, c - half, c + half);
            float rr = r - 0.13f;
            return (p - n).LengthSquared() < rr * rr;
        }

        static float SegDist(float px, float py, float x1, float y1, float x2, float y2)
        {
            float dx = x2 - x1, dy = y2 - y1;
            float u = ((px - x1) * dx + (py - y1) * dy) / (dx * dx + dy * dy);
            u = u < 0 ? 0 : u > 1 ? 1 : u;
            float ex = px - x1 - u * dx, ey = py - y1 - u * dy;
            return MathF.Sqrt(ex * ex + ey * ey);
        }

        bool Collide(Body b, float r)
        {
            bool hit = false;
            float x0 = Cfg.MinX, x1 = Cfg.Goal + Cfg.EndPad, Z = Cfg.HalfZ;
            if (b.P.X < x0 + r) { b.P.X = x0 + r; b.Prev.X = b.P.X; }
            if (b.P.X > x1 - r) { b.P.X = x1 - r; b.Prev.X = b.P.X; }
            if (b.P.Y > Cfg.Top - r) { b.P.Y = Cfg.Top - r; b.Prev.Y = b.P.Y; }
            if (b.P.Z < -Z + r) { b.P.Z = -Z + r; b.Prev.Z = b.P.Z; }
            if (b.P.Z > Z - r) { b.P.Z = Z - r; b.Prev.Z = b.P.Z; }
            if (b.P.Y < r) { b.P.Y = r; b.Prev.Y = b.P.Y; hit = true; }
            foreach (var s in Solids)
            {
                Vector3 n = Vector3.Clamp(b.P, s.Min, s.Max);
                Vector3 o = b.P - n;
                float dd = o.LengthSquared();
                if (dd >= r * r) continue;
                hit = true;
                if (dd > 0.000001f)
                {
                    float q = MathF.Sqrt(dd);
                    b.P += o * ((r - q) / q);
                    float ax = Math.Abs(o.X), ay = Math.Abs(o.Y), az = Math.Abs(o.Z);
                    if (ax >= ay && ax >= az) b.Prev.X = b.P.X;
                    else if (ay >= az) b.Prev.Y = b.P.Y;
                    else b.Prev.Z = b.P.Z;
                }
                else
                {
                    // centre is inside the block: push out through the nearest face
                    float up = s.Max.Y - b.P.Y, dn = b.P.Y - s.Min.Y, lf = b.P.X - s.Min.X, rt = s.Max.X - b.P.X;
                    float m = Math.Min(Math.Min(up, dn), Math.Min(lf, rt));
                    if (m == up) b.P.Y = s.Max.Y + r;
                    else if (m == dn) b.P.Y = s.Min.Y - r;
                    else if (m == lf) b.P.X = s.Min.X - r;
                    else b.P.X = s.Max.X + r;
                    b.Prev = b.P;
                }
            }
            return hit;
        }
    }
}
