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
        /// <summary>Chain length between a drone and the cargo. Chains never stretch.</summary>
        public float Link = 7f;
        /// <summary>Chain length between neighbouring drones. Short, so it is taut most of the time and one drone's move drags the next.</summary>
        public float Tether = 4.2f;
        public float DroneR = 1f;
        public float CargoR = 1.35f;
        /// <summary>The cargo fails after this many electric hits.</summary>
        public int CargoHp = 5;
        /// <summary>Share of total thrust needed to hover the cargo. Below 1 means spare lift.</summary>
        public float Lift = 0.4f;
        public float Thrust = 86f;
        public float Grav = 54f;
        /// <summary>Seconds a shocked drone stays off.</summary>
        public float DeadTime = 2.5f;
        /// <summary>Seconds of immunity after a drone turns back on.</summary>
        public float Immune = 1.2f;
        public float CargoImmune = 1.5f;
        /// <summary>Distance along the street (x) to the near edge of the landing roof.</summary>
        public float Goal = 300f;
        /// <summary>Height of the landing roof.</summary>
        public float RoofH = 10f;
        /// <summary>The street runs from MinX to Goal + EndPad. Nothing can leave it.</summary>
        public float MinX = -14f;
        public float EndPad = 30f;
        /// <summary>Flight ceiling. The route is flown sideways under it, not climbed.</summary>
        public float Top = 40f;
        public float HalfZ = 6f;
        /// <summary>Seconds each computer drone lags behind the one before it.</summary>
        public float BotDelay = 0.36f;
        public float DroneDamp = 0.955f;
        public float DeadDamp = 0.995f;
        public float CargoDamp = 0.985f;
        public float WindForce = 34f;
    }

    /// <summary>A drone or the cargo: a point mass moved by position Verlet.</summary>
    public sealed class Body
    {
        public Vector3 P, Prev, Input;
        public float Dead, Imm;
        public int Zaps;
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
    /// Drones are tied to one heavy cargo by fixed-length chains and carry it sideways along
    /// a street, over roofs and through gaps, to a landing roof at the far end.
    /// A shocked drone switches off and hangs as dead weight.
    /// </summary>
    public sealed class ChainSim
    {
        public readonly ChainConfig Cfg;
        public readonly List<Body> Drones = new List<Body>();
        public readonly Body Cargo = new Body();
        public readonly List<Block> Solids = new List<Block>();
        public readonly List<Gap> Gaps = new List<Gap>();
        public readonly List<Hazard> Hazards = new List<Hazard>();
        public readonly List<WindZone> Winds = new List<WindZone>();
        public readonly List<KeyValuePair<float, string>> Hints = new List<KeyValuePair<float, string>>();

        public float T;
        public int CargoHp;
        /// <summary>Furthest the cargo has got along the street, and the biggest distance it was thrown back.</summary>
        public float Far, PeakBack;
        public bool Finished, Won;
        /// <summary>When true, drone 0 follows the built-in route (used by tests and demo).</summary>
        public bool Auto;
        /// <summary>When true, drone 1 is driven by a second person instead of the computer.</summary>
        public bool TwoPlayer;
        /// <summary>Raised when a drone is shocked (index) or the cargo is hit (-1).</summary>
        public Action<int> OnShock;

        float cargoMass;
        int autoIndex;
        readonly List<Waypoint> route = new List<Waypoint>();
        readonly List<Snapshot> trail = new List<Snapshot>();

        struct Waypoint { public Vector3 P; public Func<float, bool> Wait; }
        struct Snapshot { public float T; public Vector3[] P; }

        public ChainSim(ChainConfig cfg, int droneCount)
        {
            Cfg = cfg;
            int n = Math.Max(2, Math.Min(4, droneCount));
            cargoMass = cfg.Lift * n * cfg.Thrust / cfg.Grav;
            CargoHp = cfg.CargoHp;
            Cargo.P = Cargo.Prev = new Vector3(0, cfg.CargoR, 0);
            for (int i = 0; i < n; i++)
            {
                var p = new Vector3((i - (n - 1) / 2f) * 3.4f, 6.3f, 0);
                Drones.Add(new Body { P = p, Prev = p });
            }
            BuildCourse();
        }

        /// <summary>Text for the "지금 할 일" line at the cargo's current place along the street.</summary>
        public string HintNow()
        {
            bool any = false, all = true;
            foreach (var d in Drones) { if (d.Dead > 0) any = true; else all = false; }
            if (all) return "전부 꺼졌다! 다시 켜질 때까지 떨어지는 중";
            if (any) return "꺼진 드론이 짐과 함께 매달렸다! 위로 버티기";
            string s = "";
            foreach (var h in Hints) if (Cargo.P.X >= h.Key) s = h.Value;
            return s;
        }

        // ---------- course ----------

        void Hint(float x, string text) { Hints.Add(new KeyValuePair<float, string>(x, text)); }

        float Need() { return 2.6f + 0.3f * (Drones.Count - 1); }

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

        // The street, left to right. Heights are chosen so that a cargo hanging one chain length (7 m)
        // under level drones clears each obstacle; spreading the drones apart lifts the cargo higher.
        void BuildCourse()
        {
            float cruise = 14f;
            Hint(-100, "다 같이 위로 당겨 짐을 띄우고, 오른쪽으로 나르기");
            Go(8, cruise);

            AddBuilding(24, 40, 8); Hint(12, "낮은 건물. 짐이 지붕에 걸리지 않게 조금 높이");
            Go(20, 19); Go(46, 19);

            AddGap(64, 10, 25); Hint(46, "벽의 틈으로 지나가기. 짐이 아래 모서리에 걸리지 않게");
            Go(56, 21.5f); Go(72, 21.5f);

            var net1 = AddNet(96, 0, Cfg.Top, 7, 0, 0.35f); Hint(74, "전기 그물이 꺼졌을 때 짐까지 한 번에 지나가기");
            Go(84, cruise, t => net1.OffFor(t) >= Need()); Go(108, cruise);

            AddWind(116, 150, 0, -0.6f); AddBuilding(124, 142, 12); Hint(108, "내리바람! 지붕에 짐이 긁히지 않게 더 높이 버티기");
            Go(118, 23); Go(148, 23);

            var plate = AddPlate(168, 20, 11, 0.9f, 0); Hint(150, "오르내리는 전기 판. 올라갔을 때 아래로");
            Go(158, 12.5f, t => plate.CenterAt(t).Y > 22f && plate.CenterAt(t + 0.3f).Y > plate.CenterAt(t).Y); Go(178, 12.5f);

            AddBar(198, 25, 9, 1.25f); Hint(180, "도는 전기 막대 아래로 낮게. 짐이 휘둘려 맞지 않게");
            Go(186, 12); Go(210, 12);

            // tunnel: a building below and a skybridge above leave a long low channel, with a net inside
            AddBuilding(224, 248, 7); AddBridge(224, 248, 22);
            var net2 = AddNet(238, 7, 22, 7, 0.5f, 0.34f); Hint(212, "좁은 통로. 안쪽 전기 그물이 꺼질 때 한 번에");
            Go(218, 18.5f); Go(229, 18.5f, t => net2.OffFor(t) >= Need()); Go(252, 18.5f);

            AddWind(256, 292, -0.7f, 0);
            var net3 = AddNet(270, 0, Cfg.Top, 7, 0, 0.35f); var net4 = AddNet(284, 0, Cfg.Top, 7, 3.5f, 0.35f);
            Hint(254, "맞바람과 번갈아 켜지는 전기 그물 두 장");
            Go(260, cruise, t => net3.OffFor(t) >= Need() + 0.6f); Go(277, cruise, t => net4.OffFor(t) >= Need() + 0.6f); Go(291, 20);

            AddBuilding(Cfg.Goal - 4, Cfg.Goal + Cfg.EndPad, Cfg.RoofH); Hint(288, "착륙장이 보인다! 짐을 옥상 위로");
            Go(Cfg.Goal + 10, Cfg.RoofH + 10, t => false);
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

        void AutoPilot(Body d)
        {
            while (autoIndex > 0 && d.P.X < route[autoIndex - 1].P.X - 6f) autoIndex--;   // thrown back: redo the last leg
            if (autoIndex >= route.Count) { d.Input = new Vector3(0, 0.4f, 0); return; }
            var w = route[autoIndex];
            Vector3 to = w.P - d.P;
            d.Input = new Vector3(Clamp(to.X / 5f), Clamp(to.Y / 0.95f), Clamp(to.Z / 2.3f));
            bool near = Math.Abs(to.X) < 2.5f && Math.Abs(to.Y) < 2.5f;
            bool free = w.Wait == null || w.Wait(T);
            if (near && free)
            {
                bool cargoUnder = d.P.Y - Cargo.P.Y > 4f && Math.Abs(Cargo.P.X - d.P.X) < 4f;
                bool others = true;
                for (int k = 1; k < Drones.Count; k++)
                    if (Drones[k].Dead > 0 || Math.Abs(Drones[k].P.Y - d.P.Y) > 4f || Math.Abs(Drones[k].P.X - d.P.X) > 7f) others = false;
                if (cargoUnder && (others || w.Wait == null)) autoIndex++;
            }
            else if (near) d.Input *= 0.3f;
        }

        void Follow(int i, Body d)
        {
            var D = Drones;
            int lead = (TwoPlayer && i > 1) ? 1 : 0;
            float tt = T - Cfg.BotDelay * (i - lead);
            Vector3 target = D[lead].P + new Vector3(-(i - lead) * 3.3f, 0, 0);
            for (int k = trail.Count - 1; k >= 0; k--)
                if (trail[k].T <= tt) { target = trail[k].P[lead]; break; }
            var q = D[lead];
            float leadSpeed = (q.P - q.Prev).Length() / Cfg.Step;
            if (leadSpeed < 4f)
            {
                // leader is hovering: spread out around it instead of stacking up
                float a = i * 2.1f;
                target = q.P + new Vector3(MathF.Cos(a) * 2.7f, 0, MathF.Sin(a) * 1.6f);
            }
            Vector3 to = target - d.P;
            var inp = new Vector3(Clamp(to.X / 2f), Clamp(to.Y / 2f), Clamp(to.Z / 2f));
            if (q.Input.Y > 0.3f && d.P.Y < q.P.Y + 1.7f) inp.Y = Math.Max(inp.Y, q.Input.Y);
            foreach (var o in D) if (o.Dead > 0) { inp.Y = Math.Max(inp.Y, 0.9f); break; }
            d.Input = inp;
        }

        static float Clamp(float v) { return v < -1 ? -1 : v > 1 ? 1 : v; }

        // ---------- step ----------

        /// <summary>Advances the simulation by one fixed step (Cfg.Step seconds).</summary>
        public void Step()
        {
            if (Finished) return;
            float dt = Cfg.Step, dt2 = dt * dt;
            T += dt;
            var D = Drones;
            var snap = new Vector3[D.Count];
            for (int i = 0; i < D.Count; i++) snap[i] = D[i].P;
            trail.Add(new Snapshot { T = T, P = snap });
            if (trail.Count > 400) trail.RemoveAt(0);
            Control();

            for (int i = 0; i < D.Count; i++)
            {
                var d = D[i];
                if (d.Dead > 0)
                {
                    d.Dead -= dt;
                    if (d.Dead <= 0) d.Imm = Cfg.Immune;
                }
                if (d.Imm > 0) d.Imm -= dt;
                Vector3 acc;
                if (d.Dead > 0) acc = new Vector3(0, -Cfg.Grav, 0);
                else
                {
                    Vector3 inp = d.Input;
                    float m = inp.Length();
                    if (m > 1f) inp /= m;
                    acc = inp * Cfg.Thrust;
                }
                acc += WindAt(d.P.X) * (d.Dead > 0 ? 0.6f : 1f);
                float damp = d.Dead > 0 ? Cfg.DeadDamp : Cfg.DroneDamp;
                Vector3 v = (d.P - d.Prev) * damp;
                d.Prev = d.P;
                d.P += v + acc * dt2;
            }
            {
                var c = Cargo;
                if (c.Imm > 0) c.Imm -= dt;
                Vector3 acc = WindAt(c.P.X) * 0.5f + new Vector3(0, -Cfg.Grav, 0);
                Vector3 v = (c.P - c.Prev) * Cfg.CargoDamp;
                c.Prev = c.P;
                c.P += v + acc * dt2;
            }

            float wc = 1f / cargoMass;
            for (int it = 0; it < 5; it++)
            {
                foreach (var a in D)
                {
                    Vector3 d = Cargo.P - a.P;
                    float dist = d.Length();
                    if (dist > Cfg.Link)
                    {
                        float k = (dist - Cfg.Link) / dist;
                        a.P += d * (k / (1 + wc));
                        Cargo.P -= d * (k * wc / (1 + wc));
                    }
                    else if (dist < Cfg.DroneR + Cfg.CargoR && dist > 0.001f)
                    {
                        float k = (dist - Cfg.DroneR - Cfg.CargoR) / dist;
                        a.P += d * (k * 0.8f);
                        Cargo.P -= d * (k * 0.2f);
                    }
                }
                // drone-to-drone chains: equal masses, so a pull moves both ends the same amount
                for (int i = 0; i + 1 < D.Count; i++)
                {
                    Vector3 d = D[i + 1].P - D[i].P;
                    float dist = d.Length();
                    if (dist <= Cfg.Tether) continue;
                    float k = (dist - Cfg.Tether) / dist / 2;
                    D[i].P += d * k;
                    D[i + 1].P -= d * k;
                }
                for (int i = 0; i < D.Count; i++)
                    for (int j = i + 1; j < D.Count; j++)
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
                Collide(Cargo, Cfg.CargoR);
            }

            foreach (var e in Hazards)
            {
                if (Touches(e, Cargo.P, Cfg.CargoR) && Cargo.Imm <= 0)
                {
                    CargoHp--;
                    Cargo.Imm = Cfg.CargoImmune;
                    if (OnShock != null) OnShock(-1);
                    if (CargoHp <= 0) { Finished = true; Won = false; return; }
                }
                for (int i = 0; i < D.Count; i++)
                {
                    var d = D[i];
                    if (d.Dead > 0 || d.Imm > 0) continue;
                    if (!Touches(e, d.P, Cfg.DroneR)) continue;
                    d.Dead = Cfg.DeadTime;
                    d.Zaps++;
                    if (OnShock != null) OnShock(i);
                }
            }

            float far = Cargo.P.X;
            if (far > Far) Far = far; else PeakBack = Math.Max(PeakBack, Far - far);
            if (far > Cfg.Goal + 1.7f && Cargo.P.Y > Cfg.RoofH)
            {
                bool ok = true;
                foreach (var d in D) if (d.Dead > 0 || d.P.X <= Cfg.Goal - 6f) ok = false;
                if (ok) { Finished = true; Won = true; }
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

        void Collide(Body b, float r)
        {
            float x0 = Cfg.MinX, x1 = Cfg.Goal + Cfg.EndPad, Z = Cfg.HalfZ;
            if (b.P.X < x0 + r) { b.P.X = x0 + r; b.Prev.X = b.P.X; }
            if (b.P.X > x1 - r) { b.P.X = x1 - r; b.Prev.X = b.P.X; }
            if (b.P.Y > Cfg.Top - r) { b.P.Y = Cfg.Top - r; b.Prev.Y = b.P.Y; }
            if (b.P.Z < -Z + r) { b.P.Z = -Z + r; b.Prev.Z = b.P.Z; }
            if (b.P.Z > Z - r) { b.P.Z = Z - r; b.Prev.Z = b.P.Z; }
            if (b.P.Y < r) { b.P.Y = r; b.Prev.Y = b.P.Y; }
            foreach (var s in Solids)
            {
                Vector3 n = Vector3.Clamp(b.P, s.Min, s.Max);
                Vector3 o = b.P - n;
                float dd = o.LengthSquared();
                if (dd >= r * r) continue;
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
        }
    }
}
