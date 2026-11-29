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
        /// <summary>Rooftop height.</summary>
        public float Goal = 245f;
        public float HalfX = 16f;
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
        /// <summary>Side-to-side travel for moving plates.</summary>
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

        /// <summary>Centre of the box at time t (moving plates slide along x).</summary>
        public Vector3 CenterAt(float t)
        {
            return new Vector3(Center.X + (MoveAmp > 0f ? MathF.Sin(t * MoveSpeed + MovePhase) * MoveAmp : 0f), Center.Y, Center.Z);
        }

        /// <summary>Paddle angle at time t.</summary>
        public float Angle(float t) { return t * Speed; }
    }

    /// <summary>A height band where wind pushes everything sideways.</summary>
    public struct WindZone
    {
        public float H0, H1, Fx;
    }

    /// <summary>A floor with one opening. Kept for drawing; collision uses the solid blocks.</summary>
    public struct Slab
    {
        public float H, HoleX, HoleZ, HoleW, HoleD;
    }

    /// <summary>
    /// Rules and physics for 사슬 배달, free of any engine type so it can be tested headless.
    /// Drones are tied to one heavy cargo by fixed-length chains and haul it up a shaft
    /// between buildings. A shocked drone switches off and hangs as dead weight.
    /// </summary>
    public sealed class ChainSim
    {
        public readonly ChainConfig Cfg;
        public readonly List<Body> Drones = new List<Body>();
        public readonly Body Cargo = new Body();
        public readonly List<Block> Solids = new List<Block>();
        public readonly List<Slab> Slabs = new List<Slab>();
        public readonly List<Hazard> Hazards = new List<Hazard>();
        public readonly List<WindZone> Winds = new List<WindZone>();
        public readonly List<KeyValuePair<float, string>> Hints = new List<KeyValuePair<float, string>>();

        public float T;
        public int CargoHp;
        public float MaxH, PeakDrop;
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
                var p = new Vector3((i - (n - 1) / 2f) * 4.5f, 6.3f, 0);
                Drones.Add(new Body { P = p, Prev = p });
            }
            BuildCourse();
        }

        /// <summary>Text for the "지금 할 일" line at the cargo's current height.</summary>
        public string HintNow()
        {
            bool any = false, all = true;
            foreach (var d in Drones) { if (d.Dead > 0) any = true; else all = false; }
            if (all) return "전부 꺼졌다! 다시 켜질 때까지 떨어지는 중";
            if (any) return "꺼진 드론이 짐과 함께 매달렸다! 위로 버티기";
            string s = "";
            foreach (var h in Hints) if (Cargo.P.Y >= h.Key - 2.7f) s = h.Value;
            return s;
        }

        // ---------- course ----------

        void Hint(float h, string text) { Hints.Add(new KeyValuePair<float, string>(h, text)); }

        float Need() { return 3.0f + 0.3f * (Drones.Count - 1); }

        void AddSlab(float h, float holeX, float holeZ, float holeW, float holeD)
        {
            const float th = 1.2f;
            float X = Cfg.HalfX, Z = Cfg.HalfZ;
            float x0 = holeX - holeW / 2, x1 = holeX + holeW / 2, z0 = Math.Max(-Z, holeZ - holeD / 2), z1 = Math.Min(Z, holeZ + holeD / 2);
            Slabs.Add(new Slab { H = h, HoleX = holeX, HoleZ = (z0 + z1) / 2, HoleW = holeW, HoleD = z1 - z0 });
            if (x0 > -X) Solids.Add(new Block(new Vector3(-X, h, -Z), new Vector3(x0, h + th, Z)));
            if (x1 < X) Solids.Add(new Block(new Vector3(x1, h, -Z), new Vector3(X, h + th, Z)));
            if (z0 > -Z) Solids.Add(new Block(new Vector3(x0, h, -Z), new Vector3(x1, h + th, z0)));
            if (z1 < Z) Solids.Add(new Block(new Vector3(x0, h, z1), new Vector3(x1, h + th, Z)));
            route.Add(new Waypoint { P = new Vector3(holeX, h - 4.7f, (z0 + z1) / 2) });
            route.Add(new Waypoint { P = new Vector3(holeX, h + 12.3f, (z0 + z1) / 2) });
        }

        Hazard AddNet(float h, float period, float phase, float onFrac, float x0, float x1, bool addRoute)
        {
            var e = new Hazard
            {
                Center = new Vector3((x0 + x1) / 2, h, 0), Size = new Vector3(x1 - x0, 0.6f, Cfg.HalfZ * 2),
                Period = period, Phase = phase, OnFrac = onFrac,
            };
            Hazards.Add(e);
            if (addRoute)
            {
                float mx = (x1 - x0 > 28f) ? -8f : (x0 + x1) / 2;
                route.Add(new Waypoint { P = new Vector3(mx, h - 5f, 0), Wait = t => e.OffFor(t) >= Need() });
                route.Add(new Waypoint { P = new Vector3(mx, h + 13f, 0) });
            }
            return e;
        }

        void AddPlate(float h, float speed, float phase)
        {
            var e = new Hazard
            {
                Center = new Vector3(0, h, 0), Size = new Vector3(Cfg.HalfX, 1.7f, Cfg.HalfZ * 2),
                MoveAmp = Cfg.HalfX * 0.5f, MoveSpeed = speed, MovePhase = phase,
            };
            Hazards.Add(e);
            float wx = -Cfg.HalfX + 3.6f;
            route.Add(new Waypoint
            {
                P = new Vector3(wx, h - 5f, 0),
                Wait = t => e.CenterAt(t).X > 0.5f && e.CenterAt(t + 0.3f).X > e.CenterAt(t).X,
            });
            route.Add(new Waypoint { P = new Vector3(wx, h + 14.3f, 0) });
        }

        void AddBar(float h, float len, float speed)
        {
            Hazards.Add(new Hazard { IsBar = true, Center = new Vector3(0, h, 0), Len = len, Speed = speed });
            route.Add(new Waypoint { P = new Vector3(-Cfg.HalfX + 1.9f, h + len * 0.35f + 4.7f, 0) });
        }

        void AddWind(float h, float height, float dir) { Winds.Add(new WindZone { H0 = h, H1 = h + height, Fx = dir * Cfg.WindForce }); }

        void BuildCourse()
        {
            float X = Cfg.HalfX, Z = Cfg.HalfZ;
            Hint(0, "다 같이 위로 당겨야 짐이 뜬다");
            AddSlab(19, 0, 0, 12, 2 * Z); Hint(12, "바닥의 틈으로 지나가기. 짐이 모서리에 걸리지 않게");
            AddSlab(35, -9, -1.5f, 11, 9); Hint(29, "틈이 왼쪽 안으로 옮겨 갔다. 사슬이 모서리에 걸리지 않게");
            AddNet(64, 7, 0, 0.35f, -X, X, true); Hint(55, "전기 그물이 꺼졌을 때 짐까지 지나가기");
            AddWind(73, 15, 1); AddSlab(84, -8, 1.5f, 11, 9); Hint(70, "옆바람! 왼쪽 틈을 향해 버티기");
            AddPlate(101, 0.9f, 0); Hint(93, "움직이는 전기 판을 피해 빈 쪽으로");
            AddBar(115, 10, 1.25f); route.Add(new Waypoint { P = new Vector3(-5, 134.3f, 0) });
            Hint(110, "도는 전기 막대를 피해 벽 쪽으로. 짐이 휘둘려 맞지 않게");
            // narrow tube: two big blocks leave a channel in the middle
            Solids.Add(new Block(new Vector3(-X, 137, -Z), new Vector3(-4, 157, Z)));
            Solids.Add(new Block(new Vector3(4, 137, -Z), new Vector3(X, 157, Z)));
            route.Add(new Waypoint { P = new Vector3(0, 134f, 0) });
            var tubeNet = AddNet(147, 7, 0.5f, 0.34f, -4, 4, false);
            route.Add(new Waypoint { P = new Vector3(0, 142.5f, 0), Wait = t => tubeNet.OffFor(t) >= Need() });
            route.Add(new Waypoint { P = new Vector3(0, 160f, 0) });
            Hint(132, "좁은 통로. 안쪽 전기 그물이 꺼질 때 한 번에");
            AddPlate(171, 1.0f, 2); Hint(163, "전기 판이 다시 온다. 짐까지 다 지나갈 시간을 재기");
            AddWind(187, 15, -1); AddBar(199, 11, -1.4f); Hint(186, "바람과 도는 막대. 벽에 붙어서");
            AddNet(213, 7, 0, 0.35f, -X, X, true); AddNet(233, 7, 3.5f, 0.35f, -X, X, true);
            Hint(207, "전기 그물 두 장이 번갈아 켜진다. 짐은 드론보다 늦게 지나간다");
            Hint(239, "옥상이 보인다! 짐을 착륙장 위로");
            route.Add(new Waypoint { P = new Vector3(0, Cfg.Goal + 13f, 0), Wait = t => false });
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
            while (autoIndex > 0 && d.P.Y < route[autoIndex - 1].P.Y - 4.7f) autoIndex--;
            if (autoIndex >= route.Count) { d.Input = new Vector3(0, 1, 0); return; }
            var w = route[autoIndex];
            Vector3 to = w.P - d.P;
            d.Input = new Vector3(Clamp(to.X / 2.3f), Clamp(to.Y / 0.95f), Clamp(to.Z / 2.3f));
            bool near = to.Length() < 2f;
            bool free = w.Wait == null || w.Wait(T);
            if (near && free)
            {
                bool cargoUnder = d.P.Y - Cargo.P.Y > 4f && Math.Abs(Cargo.P.X - d.P.X) < 5f;
                bool others = true;
                for (int k = 1; k < Drones.Count; k++)
                    if (Drones[k].Dead > 0 || Math.Abs(Drones[k].P.Y - d.P.Y) > 4f) others = false;
                if (cargoUnder && (others || w.Wait == null)) autoIndex++;
            }
            else if (near) d.Input *= 0.3f;
        }

        void Follow(int i, Body d)
        {
            var D = Drones;
            int lead = (TwoPlayer && i > 1) ? 1 : 0;
            float tt = T - Cfg.BotDelay * (i - lead);
            Vector3 target = D[lead].P + new Vector3((i - lead) * 3.3f, -1.3f, 0);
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
                acc.X += WindAt(d.P.Y) * (d.Dead > 0 ? 0.6f : 1f);
                float damp = d.Dead > 0 ? Cfg.DeadDamp : Cfg.DroneDamp;
                Vector3 v = (d.P - d.Prev) * damp;
                d.Prev = d.P;
                d.P += v + acc * dt2;
            }
            {
                var c = Cargo;
                if (c.Imm > 0) c.Imm -= dt;
                Vector3 acc = new Vector3(WindAt(c.P.Y) * 0.5f, -Cfg.Grav, 0);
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

            float h = Cargo.P.Y;
            if (h > MaxH) MaxH = h; else PeakDrop = Math.Max(PeakDrop, MaxH - h);
            if (h > Cfg.Goal + 1.7f)
            {
                bool ok = true;
                foreach (var d in D) if (d.Dead > 0 || d.P.Y <= Cfg.Goal) ok = false;
                if (ok) { Finished = true; Won = true; }
            }
        }

        float WindAt(float h)
        {
            float f = 0;
            foreach (var w in Winds) if (h > w.H0 && h < w.H1) f += w.Fx;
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
            float X = Cfg.HalfX, Z = Cfg.HalfZ;
            if (b.P.X < -X + r) { b.P.X = -X + r; b.Prev.X = b.P.X; }
            if (b.P.X > X - r) { b.P.X = X - r; b.Prev.X = b.P.X; }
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
