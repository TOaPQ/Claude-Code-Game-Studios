// PROTOTYPE - NOT FOR PRODUCTION
// Question: do the three party-game concepts hold up in 3D with primitive-only art? Date: 2026-11-29
using System;
using System.Collections.Generic;

namespace PartyTrio.TteRiding
{
    /// <summary>Tuning values for 떼라이딩. Distances are in road units (about a third of a metre).</summary>
    public sealed class RideConfig
    {
        public float Length = 3000f;
        public float TimeLimit = 120f;
        public int Hp = 5;
        /// <summary>Half road width in lateral units. A narrow mountain road.</summary>
        public float HalfWidth = 80f;
        /// <summary>Road distance between surprises (min, extra random).</summary>
        public float HazardGap = 85f, HazardJitter = 45f;
        /// <summary>How far ahead (road units) a surprise can first be seen, and when a falling rock lands.</summary>
        public float SeeAhead = 150f, RockLands = 75f;
        /// <summary>Seconds lost by taking the wrong branch at a fork.</summary>
        public float DeadEndTime = 4f;
        /// <summary>0..1, how well the computer riders do their job.</summary>
        public float BotSkill = 0.8f;
        /// <summary>Crank turn time for the picture only.</summary>
        public float Beat = 0.62f, BeatUp = 0.5f;
        /// <summary>동력: how fast power builds while Space is held, and the power the legs settle to when not pushing.</summary>
        public float PushRate = 0.75f, Cruise = 0.45f;
        /// <summary>동력: stamina used per second of pushing (more uphill), won back per second of easy pedalling (more downhill), and seconds the legs give out at zero.</summary>
        public float StaminaUse = 0.22f, StaminaBack = 0.12f, TiredTime = 3.5f;
        /// <summary>Safe speed through a bend: SafeBase minus SafeDrop for each unit of bend. Faster than that, the bend throws the bike out much harder.</summary>
        public float SafeBase = 50f, SafeDrop = 8f, OverPush = 3.5f;
        /// <summary>Jump ramps: how many, the speed needed to take off, and the air time at that speed (more when faster).</summary>
        public int Ramps = 5;
        public float RampMin = 30f, AirBase = 2.3f;
        /// <summary>Trick in the air: when the key prompt closes, and the landing timing zone (0..1 of the timing phase).</summary>
        public float KeyWindow = 0.95f, ZoneLo = 0.42f, ZoneHi = 0.62f;
        /// <summary>Perfect trick: seconds taken off the clock and seconds of boost.</summary>
        public float TrickTimeBonus = 4f, TrickBoost = 4f;
        /// <summary>Berm (banked corner): riding the high outside line cuts the bend push to this share and raises the safe speed by BermBonus.</summary>
        public float BermPush = 0.3f, BermBonus = 14f;
        /// <summary>Skinny wooden bridge: half width in lateral units, and how much gentler steering is on it.</summary>
        public float BridgeHalf = 24f, BridgeSteer = 0.45f;
        /// <summary>Drop: the slowest speed that clears the ledge, and the air time.</summary>
        public float DropMin = 24f, DropAir = 0.75f;
        /// <summary>Rollers: speed gained per second pushing down the back of a roller, lost per second on its face (more when pushing into it).</summary>
        public float PumpGain = 16f, PumpLoss = 5f, PumpWaste = 9f;
        /// <summary>Stream crossing: top speed in the water and the chain oil it washes off.</summary>
        public float WaterSpeed = 13f;
        /// <summary>Small rock hit in a rock garden: speed kept.</summary>
        public float StoneKeep = 0.55f;
        /// <summary>균형: hop length and the wait before the next, how close to a ramp lip a hop counts as a pop, and the air a pop adds.</summary>
        public float HopTime = 0.42f, HopCool = 0.75f, PopWindow = 14f, PopAir = 0.6f;
        /// <summary>균형: speed lost per second on a climb with the weight back or centred (front wheel lifts), and with the weight off-centre elsewhere.</summary>
        public float ClimbLift = 7f, OffLean = 2.5f;
        /// <summary>Log across the course not hopped: speed kept.</summary>
        public float LogKeep = 0.35f;
        /// <summary>How hard a bend pushes the bike to its outside. Higher means more steering between surprises.</summary>
        public float BendPush = 0.7f;
        public float CrashTime = 2.2f;
    }

    /// <summary>Kinds of surprise on the mountain road.</summary>
    public enum HazardKind { Rock, Animal, Tree, Mud, Ramp, Stone, Drop, Water, Log }

    /// <summary>Pieces of the race course, in the order a downhill / enduro course would string them.</summary>
    public enum SectionKind { Start, Sprint, Berms, RockGarden, JumpLine, Climb, Rollers, Bridge, Drop, Forest, Split, Water, Cliff, Finish }

    /// <summary>One piece of the course: kind, where it starts, its length, its slope (+1 climb, 0 flat, -1 descent) and a side (Split: the A-line side).</summary>
    public sealed class RideSection
    {
        public SectionKind Kind;
        public float S, Len;
        public int Slope, Side;
        public float End { get { return S + Len; } }
    }

    /// <summary>
    /// A surprise on the road at distance S. D is its sideways centre and W its half width (lateral units).
    /// Rocks fall into their lane shortly before the bike gets there; animals run across;
    /// a fallen tree blocks one half; mud slows the bike; at a fork only one side leads on (Good is its sign).
    /// </summary>
    public sealed class RideHazard
    {
        public HazardKind Kind;
        public float S, D, W, Len, V;
        public int Good;
        public bool Hit, Passed;
    }

    /// <summary>
    /// Rules for 떼라이딩: one three-seat bike, three jobs (0 조향, 1 동력, 2 균형).
    /// There is no brake; speed only comes from, and only drops with, the pedal rhythm.
    /// Engine-free so it can be tested headless.
    /// </summary>
    public sealed class RideSim
    {
        public const int Steer = 0, Power = 1, Balance = 2;
        /// <summary>Course order, start to finish, with each piece's length and slope. Modelled on a downhill / enduro race:
        /// start ramp, pedal sprint, berms, rock garden, jumps, a climb, a rhythm section, a skinny bridge, a drop, forest singletrack,
        /// an A/B line split, a stream, a second climb, more berms, a cliff road with rockfall, the big jump line and the finish sprint.</summary>
        static readonly (SectionKind kind, float len, int slope)[] Plan =
        {
            (SectionKind.Start, 120, -1), (SectionKind.Sprint, 200, 0), (SectionKind.Berms, 270, -1), (SectionKind.RockGarden, 160, -1),
            (SectionKind.JumpLine, 270, -1), (SectionKind.Climb, 240, 1), (SectionKind.Rollers, 230, 0), (SectionKind.Bridge, 140, 0),
            (SectionKind.Drop, 140, -1), (SectionKind.Forest, 300, -1), (SectionKind.Split, 230, 0), (SectionKind.Water, 120, 0),
            (SectionKind.Climb, 180, 1), (SectionKind.Berms, 230, -1), (SectionKind.Cliff, 220, -1), (SectionKind.JumpLine, 270, -1),
            (SectionKind.Finish, 160, 0),
        };

        public readonly RideConfig Cfg;
        public readonly List<RideHazard> Hazards = new List<RideHazard>();
        public readonly List<RideSection> Sections = new List<RideSection>();
        float[] dxTab, xTab;
        int lastSection = -1;
        float tapeCool, lastRoller = -1, wobble;
        bool pumpOk = true;
        readonly Random rng;

        /// <summary>Seat the person sits in, or -1 when the computer rides every seat.</summary>
        public int Role;
        public float T, S, D, Speed, PowerLevel = 0.3f, Crash, Sync, BeatT, BeatFx, MsgT, SteerNow;
        /// <summary>동력: legs left (0..1), seconds the legs are gone, and whether the rider is pushing hard right now.</summary>
        public float Stamina = 1f, Tired;
        public bool Pushing;
        /// <summary>Person in the power seat holds Space: push hard. Only read when Role is Power.</summary>
        public bool PushInput;
        /// <summary>Lowest safe speed over the next stretch of road, and how far ahead that tightest bend is (road units).</summary>
        public float SafeAhead = 46f, SafeAt;
        public int Hp;
        public bool Boost, Finished, Won;
        /// <summary>균형: where the riders' weight is (-1 back, 0 centre, 1 forward), seconds left in a hop, and whether this hop popped off a ramp lip.</summary>
        public int Lean;
        public float HopT, hopCool;
        bool popped;
        public string Msg = "", BeatWord = "", FailWhy = "";

        // ---------- jumps and tricks ----------
        /// <summary>Seconds in the air (0 on the ground) and how long this jump lasts.</summary>
        public float AirT, AirDur;
        /// <summary>True when this air time is a trick jump (all seats press); false for a drop off a ledge.</summary>
        public bool TrickAir;
        public int Drops, PumpsGood, Stones, BridgeFalls;
        /// <summary>Key each seat must press (0 ↑, 1 ↓, 2 ←, 3 →), and per seat: 0 waiting, 1 done right, -1 missed. Index 0..2 keys, 3..5 landing timing.</summary>
        public readonly int[] TrickKey = new int[3];
        public readonly int[] TrickOk = new int[6];
        /// <summary>How many of the six presses landed; set on landing. Grade: 2 perfect flip, 1 half, 0 plain, -1 bad landing.</summary>
        public int TrickScore, TrickGrade;
        public int Jumps, Perfects, MissedRamps;
        public float BonusTime;
        float boostT;
        readonly float[] botKeyAt = new float[3], botLandAt = new float[3];
        /// <summary>Person's steering input, -1..1. Only read when Role is Steer.</summary>
        public float SteerInput;
        /// <summary>Raised with a short tag ("crash", "beat-good", "beat-bad", "gear", "chain", "boost", "fixed").</summary>
        public Action<string> OnEvent;

        // per-seat records for the end report
        public int Crashes, Dodged, WrongWay;
        public float OffRoad, PowerSum, PowerN, LeanOk, LeanN, OverSpeed;
        public int Hops, Cleared, LogHits, Pops, OverBars;

        /// <summary>Workload per seat: presses or real steering per seat, and how many one-second windows had any.</summary>
        public readonly int[] Actions = new int[3];
        public readonly int[] BusyWindows = new int[3];
        public int Windows;
        readonly bool[] busyNow = new bool[3];
        float windowT;

        void Act(int seat) { Actions[seat]++; busyNow[seat] = true; }

        float botPushHold;
        bool botPush;
        float botSteerNoise, botLeanDelay;
        readonly HashSet<RideHazard> botHopped = new HashSet<RideHazard>();

        public RideSim(RideConfig cfg, int role, int seed)
        {
            Cfg = cfg; Role = role; Hp = cfg.Hp;
            rng = new Random(seed);
            float at = 0;
            foreach (var p in Plan)
            {
                Sections.Add(new RideSection { Kind = p.kind, S = at, Len = p.len, Slope = p.slope, Side = Rnd() < .5f ? -1 : 1 });
                at += p.len;
            }
            cfg.Length = at;
            BuildRoad();
            float hw = cfg.HalfWidth;
            foreach (var sec in Sections)
            {
                float a = sec.S, L = sec.Len;
                switch (sec.Kind)
                {
                    case SectionKind.RockGarden:
                    {
                        // rows of loose rocks with one clean line that wanders through them
                        float line = (Rnd() - .5f) * 60;
                        for (float rs = a + 25; rs < a + L - 15; rs += 22)
                        {
                            line = Math.Max(-55, Math.Min(55, line + (Rnd() - .5f) * 50));
                            for (float d = -hw + 8; d <= hw - 8; d += 30 + Rnd() * 10)
                                if (Math.Abs(d - line) > 30) Hazards.Add(new RideHazard { Kind = HazardKind.Stone, S = rs + (Rnd() - .5f) * 6, D = d, W = 8, Len = 4 });
                        }
                        break;
                    }
                    case SectionKind.JumpLine:
                        Hazards.Add(new RideHazard { Kind = HazardKind.Ramp, S = a + 60, D = (Rnd() - .5f) * 50, W = 26, Len = 5 });
                        Hazards.Add(new RideHazard { Kind = HazardKind.Ramp, S = a + 205, D = (Rnd() - .5f) * 50, W = 26, Len = 5 });
                        break;
                    case SectionKind.Drop:
                        Hazards.Add(new RideHazard { Kind = HazardKind.Drop, S = a + L * 0.55f, D = 0, W = hw + 40, Len = 3 });
                        break;
                    case SectionKind.Forest:
                    {
                        int side = sec.Side;
                        Hazards.Add(new RideHazard { Kind = HazardKind.Log, S = a + L * 0.12f, D = 0, W = hw + 40, Len = 3 });
                        Hazards.Add(new RideHazard { Kind = HazardKind.Tree, S = a + L * 0.3f, D = side * hw * 0.5f, W = hw * 0.5f + 10, Len = 6 });
                        Hazards.Add(new RideHazard { Kind = HazardKind.Log, S = a + L * 0.47f, D = 0, W = hw + 40, Len = 3 });
                        Hazards.Add(new RideHazard { Kind = HazardKind.Animal, S = a + L * 0.62f, D = -side * (hw + 30), V = side * (38 + Rnd() * 18), W = 13, Len = 7 });
                        Hazards.Add(new RideHazard { Kind = HazardKind.Mud, S = a + L * 0.85f, D = (Rnd() - .5f) * hw * 0.8f, W = 34, Len = 24 });
                        break;
                    }
                    case SectionKind.Split:
                    {
                        // A-line: a kicker on one side. B-line: the other side, rough and slow
                        int g = sec.Side;
                        Hazards.Add(new RideHazard { Kind = HazardKind.Ramp, S = a + L * 0.45f, D = g * 44, W = 22, Len = 5 });
                        for (int k = 0; k < 3; k++)
                            Hazards.Add(new RideHazard { Kind = HazardKind.Stone, S = a + L * (0.3f + k * 0.18f), D = -g * (k % 2 == 0 ? 30 : 58), W = 8, Len = 4 });
                        break;
                    }
                    case SectionKind.Water:
                        Hazards.Add(new RideHazard { Kind = HazardKind.Water, S = a + L * 0.5f, D = 0, W = hw + 40, Len = 22 });
                        break;
                    case SectionKind.Cliff:
                        for (int k = 0; k < 3; k++)
                            Hazards.Add(new RideHazard { Kind = HazardKind.Rock, S = a + 45 + k * 65 + Rnd() * 15, D = (Rnd() - .5f) * hw * 1.2f, W = 20, Len = 8 });
                        break;
                    case SectionKind.Finish:
                        Hazards.Add(new RideHazard { Kind = HazardKind.Log, S = a + L * 0.45f, D = 0, W = hw + 40, Len = 3 });
                        break;
                    case SectionKind.Sprint:
                        Hazards.Add(new RideHazard { Kind = HazardKind.Log, S = a + L * 0.3f, D = 0, W = hw + 40, Len = 3 });
                        Hazards.Add(new RideHazard { Kind = HazardKind.Log, S = a + L * 0.85f, D = 0, W = hw + 40, Len = 3 });
                        Hazards.Add(new RideHazard { Kind = HazardKind.Animal, S = a + L * 0.6f, D = sec.Side * (hw + 30), V = -sec.Side * (38 + Rnd() * 18), W = 13, Len = 7 });
                        break;
                    case SectionKind.Climb:
                        Hazards.Add(new RideHazard { Kind = HazardKind.Tree, S = a + L * 0.5f, D = sec.Side * hw * 0.5f, W = hw * 0.5f + 10, Len = 6 });
                        Hazards.Add(new RideHazard { Kind = HazardKind.Log, S = a + L * 0.8f, D = 0, W = hw + 40, Len = 3 });
                        break;
                }
            }
            Hazards.Sort((a, b) => a.S.CompareTo(b.S));
        }

        float Rnd() { return (float)rng.NextDouble(); }

        /// <summary>How fast the road centre drifts sideways per unit along it, from the course pieces. Every piece starts and ends straight.</summary>
        float PieceDX(RideSection sec, float u)
        {
            float pi = MathF.PI, sd = sec.Side;
            switch (sec.Kind)
            {
                case SectionKind.Sprint: return sd * 0.7f * MathF.Sin(2 * pi * u * 1.5f);
                case SectionKind.Berms:
                {
                    // three banked turns, alternating
                    float v = u * 3; int k = Math.Min(2, (int)v);
                    return sd * (k % 2 == 0 ? 1 : -1) * 2.5f * MathF.Sin(pi * (v - k));
                }
                case SectionKind.RockGarden: return sd * 0.4f * MathF.Sin(2 * pi * u);
                case SectionKind.Climb: return sd * 1.8f * MathF.Sin(2 * pi * u);   // a switchback pair
                case SectionKind.Drop: return u < 0.4f ? sd * 0.6f * MathF.Sin(pi * u / 0.4f) : 0;
                case SectionKind.Forest: return sd * (1.3f * MathF.Sin(4 * pi * u) + 0.6f * MathF.Sin(6 * pi * u));
                case SectionKind.Water: return sd * 0.4f * MathF.Sin(pi * u);
                case SectionKind.Cliff: return sd * (1.5f * MathF.Sin(2 * pi * u) + 0.8f * MathF.Sin(6 * pi * u));
                default: return 0;   // start, jumps, rollers, bridge, split and finish run straight
            }
        }

        void BuildRoad()
        {
            int n = (int)Cfg.Length + 400;
            dxTab = new float[n]; xTab = new float[n];
            foreach (var sec in Sections)
                for (int i = (int)sec.S; i < (int)sec.End && i < n; i++) dxTab[i + 200] = PieceDX(sec, (i - sec.S) / sec.Len);
            for (int i = 1; i < n; i++) xTab[i] = xTab[i - 1] + dxTab[i - 1];
        }

        static float Tab(float[] t, float s)
        {
            float f = Math.Max(0, Math.Min(t.Length - 2, s + 200));
            int i = (int)f;
            return t[i] + (t[i + 1] - t[i]) * (f - i);
        }

        /// <summary>Sideways position of the road centre at distance s (lateral units).</summary>
        public float RoadX(float s) { return Tab(xTab, s); }

        /// <summary>How hard the road bends at s: its sideways drift per unit along it.</summary>
        public float RoadDX(float s) { return Tab(dxTab, s); }

        /// <summary>The course piece at distance s.</summary>
        public RideSection SectionAt(float s)
        {
            foreach (var sec in Sections) if (s < sec.End) return sec;
            return Sections[Sections.Count - 1];
        }

        /// <summary>Index of the course piece at distance s.</summary>
        public int SectionIndex(float s)
        {
            for (int i = 0; i < Sections.Count; i++) if (s < Sections[i].End) return i;
            return Sections.Count - 1;
        }

        /// <summary>True in a banked corner of a berm section.</summary>
        public bool InBerm(float s) { var sec = SectionAt(s); return sec.Kind == SectionKind.Berms && Math.Abs(RoadDX(s)) > 0.6f; }

        /// <summary>True on the bike's current line high on the berm's outside wall.</summary>
        public bool HighLine { get { float dx = RoadDX(S); return InBerm(S) && D * Math.Sign(dx) > Cfg.HalfWidth * 0.25f; } }

        /// <summary>Half width of the riding surface at s: the skinny bridge is narrow.</summary>
        public float WidthAt(float s) { var sec = SectionAt(s); return sec.Kind == SectionKind.Bridge && s > sec.S + 20 && s < sec.End - 20 ? Cfg.BridgeHalf : Cfg.HalfWidth; }

        /// <summary>Rollers: roller length in road units, and the bike's place on the current roller (0..1, the face is the first half), or -1 off the rollers.</summary>
        public const float RollerLen = 30f;
        public float RollerPhase(float s)
        {
            var sec = SectionAt(s);
            if (sec.Kind != SectionKind.Rollers || s < sec.S + 25 || s > sec.End - 25) return -1;
            return ((s - sec.S - 25) % RollerLen) / RollerLen;
        }

        /// <summary>Speed shown on screen as km/h: road units per second times this.</summary>
        public const float KmH = 1.8f;

        /// <summary>Korean name of a course piece.</summary>
        public static string SectionName(SectionKind k)
        {
            switch (k)
            {
                case SectionKind.Start: return "출발 램프";
                case SectionKind.Sprint: return "평지 질주";
                case SectionKind.Berms: return "뱅크 커브";
                case SectionKind.RockGarden: return "바위 정원";
                case SectionKind.JumpLine: return "점프 라인";
                case SectionKind.Climb: return "오르막 지그재그";
                case SectionKind.Rollers: return "연속 둔덕";
                case SectionKind.Bridge: return "외나무 다리";
                case SectionKind.Drop: return "드롭";
                case SectionKind.Forest: return "숲길";
                case SectionKind.Split: return "A/B 갈림길";
                case SectionKind.Water: return "개울 건너기";
                case SectionKind.Cliff: return "낭떠러지 길";
                default: return "결승 질주";
            }
        }

        /// <summary>One-line advice shown when the bike enters a course piece.</summary>
        public static string SectionTip(SectionKind k)
        {
            switch (k)
            {
                case SectionKind.Sprint: return "평지 질주! 동력은 꾹 밟기";
                case SectionKind.Berms: return "뱅크 커브! 바깥 벽을 타면 안 느려진다";
                case SectionKind.RockGarden: return "바위 정원! 빈 줄로, 막히면 점프. 균형은 뒤로";
                case SectionKind.JumpLine: return "점프 라인! 점프대 가운데, 속도 유지";
                case SectionKind.Climb: return "오르막! 균형은 앞으로, 동력은 다리 아껴 쓰기";
                case SectionKind.Rollers: return "연속 둔덕! 올라갈 땐 떼고 내려갈 땐 밟기";
                case SectionKind.Bridge: return "외나무 다리! 가운데로 똑바로";
                case SectionKind.Drop: return "드롭! 속도 " + Math.Round(new RideConfig().DropMin * KmH) + " 넘기고 균형은 뒤로";
                case SectionKind.Forest: return "숲길! 통나무는 점프, 사슴 조심";
                case SectionKind.Split: return "갈림길! 점프대 쪽(A)이 빠르다";
                case SectionKind.Water: return "개울! 물살에 느려진다";
                case SectionKind.Cliff: return "낭떠러지 길! 낙석 그림자 피하기";
                case SectionKind.Finish: return "결승 질주! 전부 쏟아붓기";
                default: return "출발!";
            }
        }

        /// <summary>+1 climb, 0 flat, -1 descent at distance s.</summary>
        public int SlopeAt(float s)
        {
            float c = Math.Max(0, Math.Min(Cfg.Length - 1, s));
            return SectionAt(c).Slope;
        }

        /// <summary>Distance (road units) to where the slope next changes, and the slope after it. Returns 0 distance at the finish.</summary>
        public float NextSlopeChange(float s, out int next)
        {
            int now = SlopeAt(s);
            foreach (var sec in Sections)
                if (sec.S > s && sec.Slope != now) { next = sec.Slope; return sec.S - s; }
            next = now; return 0;
        }

        /// <summary>Where the weight belongs at s: forward on climbs (or the front wheel lifts), back on steep rough ground and drops (or you go over the bars), centred elsewhere.</summary>
        public int IdealLean(float s)
        {
            var k = SectionAt(s).Kind;
            return k == SectionKind.Climb ? 1 : k == SectionKind.Start || k == SectionKind.RockGarden || k == SectionKind.Drop || k == SectionKind.Cliff ? -1 : 0;
        }

        /// <summary>Current beat length in seconds.</summary>
        public float BeatPeriod() { return SlopeAt(S) == 1 ? Cfg.BeatUp : Cfg.Beat; }

        /// <summary>0..1 position inside the current beat (0 and 1 are on the beat).</summary>
        public float BeatPhase() { float p = BeatPeriod(); return (BeatT % p) / p; }

        bool IsBot(int seat) { return Role != seat; }

        void Say(string m) { Msg = m; MsgT = 2.2f; }

        void Emit(string e) { if (OnEvent != null) OnEvent(e); }

        // ---------- person input ----------

        /// <summary>Safe speed through the bend at road distance s.</summary>
        public float SafeSpeed(float s) { return Cfg.SafeBase - Math.Abs(RoadDX(s)) * Cfg.SafeDrop; }

        /// <summary>Safe speed a crew can plan for: a berm ridden on its high line allows more.</summary>
        public float SafePlan(float s) { return SafeSpeed(s) + (InBerm(s) ? Cfg.BermBonus : 0); }

        /// <summary>균형: move the weight forward (+1) or back (-1).</summary>
        public void LeanTo(int dir)
        {
            if (Role != Balance || Crash > 0 || Finished || AirT > 0) return;
            int l = Math.Max(-1, Math.Min(1, Lean + dir));
            if (l != Lean) { Lean = l; Act(Balance); Emit("lean"); }
        }

        /// <summary>균형: Space. Everyone lifts the bike: it clears a log or a loose rock, and off a ramp lip it pops for more air.</summary>
        public void Hop()
        {
            if (Role != Balance) return;
            DoHop();
        }

        void DoHop()
        {
            if (Crash > 0 || Finished || AirT > 0 || HopT > 0 || hopCool > 0) return;
            HopT = Cfg.HopTime; hopCool = Cfg.HopCool; Hops++; Act(Balance); Emit("hop");
            foreach (var h in Hazards)
                if (h.Kind == HazardKind.Ramp && !h.Passed && h.S - S >= 0 && h.S - S < Cfg.PopWindow) { popped = true; break; }
        }

        /// <summary>In the air: the person presses an arrow (0 ↑, 1 ↓, 2 ←, 3 →). Right key in time counts for their seat.</summary>
        public void TrickPress(int key)
        {
            if (AirT <= 0 || Role < 0 || TrickPhase != 1 || TrickOk[Role] != 0) return;
            TrickOk[Role] = key == TrickKey[Role] ? 1 : -1;
            Emit(TrickOk[Role] > 0 ? "trick-ok" : "trick-bad");
        }

        /// <summary>In the air: the person presses Space for the landing. Inside the zone counts for their seat.</summary>
        public void TrickLand()
        {
            if (AirT <= 0 || Role < 0 || TrickPhase != 2 || TrickOk[3 + Role] != 0) return;
            float m = LandMarker;
            TrickOk[3 + Role] = m >= Cfg.ZoneLo && m <= Cfg.ZoneHi ? 1 : -1;
            Emit(TrickOk[3 + Role] > 0 ? "trick-ok" : "trick-bad");
        }

        /// <summary>1 while the arrow prompt is open, 2 during the landing timing, 0 on the ground.</summary>
        public int TrickPhase { get { return AirT <= 0 || !TrickAir ? 0 : AirDur - AirT < Cfg.KeyWindow ? 1 : 2; } }

        /// <summary>0..1 position of the landing marker during the timing phase.</summary>
        public float LandMarker { get { float span = AirDur - Cfg.KeyWindow; return span <= 0 ? 0 : Clamp01((AirDur - AirT - Cfg.KeyWindow) / span); } }

        /// <summary>0..1 of a full flip done so far: every right press turns the bike a sixth of the way round.</summary>
        public float FlipDone { get { int n = 0; foreach (var o in TrickOk) if (o > 0) n++; return n / 6f; } }

        void TakeOff()
        {
            Jumps++; TrickAir = true;
            AirDur = Cfg.AirBase + Math.Max(0, Speed - Cfg.RampMin) * 0.03f + (popped ? Cfg.PopAir : 0);
            AirT = AirDur;
            if (popped) Pops++;
            for (int i = 0; i < 6; i++) TrickOk[i] = 0;
            for (int i = 0; i < 3; i++)
            {
                TrickKey[i] = rng.Next(4);
                botKeyAt[i] = Rnd() < 0.55f + Cfg.BotSkill * 0.35f ? 0.25f + Rnd() * 0.55f : -1;
                botLandAt[i] = Rnd() < 0.5f + Cfg.BotSkill * 0.4f ? Cfg.ZoneLo + 0.02f + Rnd() * (Cfg.ZoneHi - Cfg.ZoneLo - 0.04f) : -1;
            }
            Say(popped ? "팝! 높이 떴다, 묘기 시작" : "점프! 묘기 시작"); Emit("jump");
            popped = false;
        }

        void Land()
        {
            if (!TrickAir)
            {
                Drops++;
                if (Lean > 0) { OverBars++; Crashes++; CrashNow("체중이 앞이라 앞으로 넘어졌다!"); return; }
                if (Lean == 0) { Speed *= 0.6f; Say("드롭 착지가 거칠다. 균형은 뒤로!"); Emit("bump"); return; }
                Say("드롭 착지! 그대로 간다"); Emit("land"); return;
            }
            for (int i = 0; i < 6; i++) if (TrickOk[i] == 0) TrickOk[i] = -1;
            int n = 0; foreach (var o in TrickOk) if (o > 0) n++;
            TrickScore = n;
            if (n == 6)
            {
                TrickGrade = 2; Perfects++;
                T = Math.Max(0, T - Cfg.TrickTimeBonus); BonusTime += Cfg.TrickTimeBonus;
                boostT = Cfg.TrickBoost; PowerLevel = 1;
                Say("완벽한 백플립! 시간 +" + Cfg.TrickTimeBonus + "초, 가속"); Emit("trick-perfect");
            }
            else if (n >= 4)
            {
                TrickGrade = 1;
                T = Math.Max(0, T - Cfg.TrickTimeBonus / 2); BonusTime += Cfg.TrickTimeBonus / 2;
                boostT = Cfg.TrickBoost / 2;
                Say("반 바퀴 묘기 성공! 시간 +" + (Cfg.TrickTimeBonus / 2) + "초"); Emit("trick-half");
            }
            else if (n >= 2) { TrickGrade = 0; Say("무난한 착지"); Emit("land"); }
            else { TrickGrade = -1; Speed *= 0.4f; Hp--; Say("착지 실패! 자전거가 덜컹"); Emit("crash"); }
        }

        /// <summary>Move the person to another seat mid-ride.</summary>
        public void SwitchRole(int role) { Role = role; }

        // ---------- step ----------

        void CrashNow(string why, bool damage = true)
        {
            if (Crash > 0) return;
            Crash = damage ? Cfg.CrashTime : Cfg.DeadEndTime; Speed = 0;
            if (damage) Hp--;
            Say(why); Emit(damage ? "crash" : "deadend");
        }

        /// <summary>True once a hazard can be seen from the bike (falling rocks show their shadow first).</summary>
        public bool Seen(RideHazard h) { return h.S - S < Cfg.SeeAhead; }

        /// <summary>0..1 how far a rock has fallen: 1 means it lies on the road.</summary>
        public float RockFall(RideHazard h)
        {
            float a = Cfg.SeeAhead, b = Cfg.RockLands;
            return Clamp01((a - (h.S - S)) / (a - b));
        }

        /// <summary>Is the hazard blocking its spot right now?</summary>
        public bool Blocking(RideHazard h)
        {
            if (h.Hit) return false;
            if (h.Kind == HazardKind.Rock) return RockFall(h) >= 1;
            if (h.Kind == HazardKind.Animal) return Math.Abs(h.D) < Cfg.HalfWidth + 20;
            return true;
        }

        /// <summary>The next surprise ahead of the bike that has not been passed, or null.</summary>
        public RideHazard Next()
        {
            foreach (var h in Hazards) if (!h.Passed && h.S + h.Len > S) return h;
            return null;
        }

        /// <summary>Korean name of a hazard kind.</summary>
        public static string HazardName(HazardKind k) { return Name(k); }

        static string Name(HazardKind k)
        {
            return k == HazardKind.Ramp ? "점프대" : k == HazardKind.Rock ? "낙석" : k == HazardKind.Animal ? "사슴" : k == HazardKind.Tree ? "쓰러진 나무" : k == HazardKind.Mud ? "진흙"
                : k == HazardKind.Stone ? "바위" : k == HazardKind.Drop ? "드롭" : k == HazardKind.Log ? "통나무" : "개울";
        }

        /// <summary>Short warning text for a hazard, e.g. "낙석! 오른쪽으로".</summary>
        public string Warn(RideHazard h)
        {
            switch (h.Kind)
            {
                case HazardKind.Rock: return RockFall(h) < 1 ? "낙석 주의! 그림자를 피하기" : "길에 바위! 피하기";
                case HazardKind.Animal: return "사슴이 " + (h.V > 0 ? "오른쪽" : "왼쪽") + "으로 건너온다";
                case HazardKind.Tree: return "나무가 " + (h.D < 0 ? "왼쪽" : "오른쪽") + "을 막았다. " + (h.D < 0 ? "오른쪽" : "왼쪽") + "으로";
                case HazardKind.Mud: return "진흙탕. 밟으면 느려진다";
                case HazardKind.Ramp: return "점프대! 가운데로 타고 속도 " + Math.Round(Cfg.RampMin * KmH) + " 넘기";
                case HazardKind.Stone: return "바위! 빈 줄로, 아니면 점프";
                case HazardKind.Log: return "통나무! 균형이 Space로 점프";
                case HazardKind.Drop: return "드롭! 속도 " + Math.Round(Cfg.DropMin * KmH) + " 넘기";
                default: return "개울! 느려지고 기름이 씻긴다";
            }
        }

        /// <summary>Advances the ride by dt seconds.</summary>
        public void Step(float dt)
        {
            if (Finished) return;
            T += dt;
            windowT += dt;
            if (windowT >= 1f)
            {
                windowT -= 1f; Windows++;
                for (int r = 0; r < 3; r++) { if (busyNow[r]) BusyWindows[r]++; busyNow[r] = false; }
            }
            float skill = Cfg.BotSkill;
            int slope = SlopeAt(S);
            if (MsgT > 0) MsgT -= dt;
            if (BeatFx > 0) BeatFx -= dt;
            if (Crash > 0) { Crash -= dt; return; }
            if (tapeCool > 0) tapeCool -= dt;
            int si = SectionIndex(S);
            if (si != lastSection) { lastSection = si; if (si > 0) { Say(SectionTip(Sections[si].Kind)); Emit("section"); } }

            // in the air: everyone does the trick; nothing else happens until the landing
            if (AirT > 0)
            {
                float into = AirDur - AirT;
                for (int i = 0; i < 3 && TrickAir; i++)
                {
                    if (!IsBot(i)) continue;
                    if (TrickPhase == 1 && TrickOk[i] == 0 && botKeyAt[i] >= 0 && into >= botKeyAt[i]) TrickOk[i] = 1;
                    if (TrickPhase == 2 && TrickOk[3 + i] == 0 && botLandAt[i] >= 0 && LandMarker >= botLandAt[i]) TrickOk[3 + i] = 1;
                }
                if (TrickPhase == 2) for (int i = 0; i < 3; i++) if (TrickOk[i] == 0) TrickOk[i] = -1;   // prompt closed
                if (TrickAir) for (int i = 0; i < 3; i++) busyNow[i] = true;
                S += Speed * dt;
                AirT -= dt;
                if (AirT <= 0) { AirT = 0; Land(); CheckEnd(); }
                return;
            }
            if (boostT > 0) boostT -= dt;

            // 동력: hold to push hard (fast, but it costs legs), let go to pedal easy (legs come back).
            // The choices: spend legs on climbs and straights, ease off before tight bends (there is no brake),
            // and pump the rollers.
            for (float a = 10; a <= 90; a += 10)
            {
                float sv = SafePlan(S + a);
                if (a == 10 || sv < SafeAhead) { SafeAhead = sv; SafeAt = a; }
            }
            bool push;
            if (IsBot(Power))
            {
                float target = Math.Min(SafePlan(S), SafeAhead) - 4 + (1 - skill) * 6;
                var nr = Next();
                if (nr != null && nr.Kind == HazardKind.Ramp && nr.S - S < 160) target = Math.Max(target, Cfg.RampMin + 5);   // speed up for the jump
                if (nr != null && nr.Kind == HazardKind.Drop && nr.S - S < 160) target = Math.Max(target, Cfg.DropMin + 6);
                bool legs = Stamina > 0.3f || (Pushing && Stamina > 0.05f) || (slope > 0 && Stamina > 0.12f);
                // decide, then stick with it for a moment, like a person would
                botPushHold -= dt;
                if (botPushHold <= 0)
                {
                    bool want = legs && Speed < (Pushing ? target + 1 : target - 3);
                    if (want != Pushing) botPushHold = 0.5f;
                    botPush = want;
                }
                if (!legs) botPush = false;
                push = botPush;
            }
            else push = PushInput;
            float roller = RollerPhase(S);
            if (IsBot(Power) && roller >= 0 && skill > 0.5f) push = roller >= 0.5f && Stamina > 0.08f;   // pump: ease up the face, push down the back
            if (Tired > 0) { Tired -= dt; push = false; }
            if (push != Pushing && (push || IsBot(Power))) Act(Power);
            if (push) busyNow[Power] = true;
            Pushing = push;
            if (push)
            {
                PowerLevel = Clamp01(PowerLevel + Cfg.PushRate * dt);
                Stamina -= Cfg.StaminaUse * (slope > 0 ? 1.4f : 1f) * dt;
                if (Stamina <= 0)
                {
                    Stamina = 0; Tired = Cfg.TiredTime; Pushing = false;
                    Say("다리가 풀렸다! 잠깐 못 밟는다"); Emit("tired");
                }
            }
            else
            {
                float easy = Tired > 0 ? 0.05f : slope < 0 ? 0.15f : Cfg.Cruise;   // spent legs barely turn the cranks
                PowerLevel += (easy - PowerLevel) * (1 - MathF.Exp(-dt * (Tired > 0 ? 2f : 0.8f)));
                Stamina = Math.Min(1f, Stamina + Cfg.StaminaBack * (slope < 0 ? 1.6f : 1f) * dt);
            }
            BeatT += dt * (0.6f + PowerLevel);   // crank picture only

            // 균형: weight forward on climbs, back on steep rough ground; hop logs and blocking rocks, pop off ramp lips
            if (hopCool > 0) hopCool -= dt;
            if (HopT > 0) HopT -= dt;
            int ideal = IdealLean(S + 25);   // a rider shifts a moment before the ground changes
            if (IsBot(Balance))
            {
                if (Lean != ideal)
                {
                    botLeanDelay += dt;
                    if (botLeanDelay > 0.3f + (1 - skill) * 2f) { Lean += Math.Sign(ideal - Lean); botLeanDelay = 0.15f; Act(Balance); Emit("lean"); }
                }
                else botLeanDelay = 0;
                foreach (var h in Hazards)
                {
                    float ds = h.S - S;
                    if (h.Passed || h.Hit || ds < 0 || ds > 60) continue;
                    bool hopIt = h.Kind == HazardKind.Log || h.Kind == HazardKind.Ramp
                        || (h.Kind == HazardKind.Stone || h.Kind == HazardKind.Tree) && Math.Abs(h.D - D) < h.W + 10;
                    if (!hopIt) continue;
                    float lead = h.Kind == HazardKind.Ramp ? 6 : Speed * Cfg.HopTime * 0.45f;   // take off so the hop peaks over it
                    if (ds > lead || ds < lead - 8) continue;
                    if (!botHopped.Contains(h)) { botHopped.Add(h); if (Rnd() < 0.55f + skill * 0.4f) DoHop(); }
                }
            }
            int leanNow = IdealLean(S);
            LeanN += dt; if (Lean == leanNow) LeanOk += dt;
            float leanDrag = leanNow == 1 && Lean < 1 ? Cfg.ClimbLift * (Lean < 0 ? 1.5f : 1f) : Lean != leanNow ? Cfg.OffLean * Math.Abs(Lean - leanNow) : 0;

            // 조향
            foreach (var h in Hazards)
                if (h.Kind == HazardKind.Animal && !h.Hit && h.S - S < 110 && Math.Abs(h.D) < Cfg.HalfWidth + 40)
                    h.D += h.V * dt;   // the animal starts across once the bike comes near
            var sec = SectionAt(S);
            float width = WidthAt(S), dxNow = RoadDX(S);
            bool onBridge = width < Cfg.HalfWidth, high = HighLine;
            float steer;
            if (IsBot(Steer))
            {
                // the computer steerer only reacts to what it has seen, and a little late at low skill
                float target = 0, best = 1e9f, look = 55 + skill * 55;
                float bermAhead = 0;
                for (float a = 0; a <= 40; a += 10) if (InBerm(S + a)) { bermAhead = Math.Sign(RoadDX(S + a)); break; }
                bool bridgeAhead = WidthAt(S + 30) < Cfg.HalfWidth || onBridge;
                for (float L = -60; L <= 60.1f; L += 15)
                {
                    float cost = Math.Abs(L - D) * 0.1f + Math.Abs(L) * 0.04f;
                    if (bermAhead != 0) cost += Math.Abs(L - bermAhead * 45) * 0.15f;   // ride the berm's high line
                    if (bridgeAhead && Math.Abs(L) > 10) cost += 300;
                    if (sec.Kind == SectionKind.Split && S > sec.S + 15 && Math.Abs(L) < 15) cost += 80;   // the tape down the middle
                    foreach (var h in Hazards)
                    {
                        float ds = h.S - S;
                        if (h.Hit || h.Passed || ds < -h.Len || ds > look) continue;
                        if (h.Kind == HazardKind.Rock && RockFall(h) < 0.35f) continue;
                        if (h.Kind == HazardKind.Drop || h.Kind == HazardKind.Water || h.Kind == HazardKind.Log) continue;
                        float hd = h.D;
                        if (h.Kind == HazardKind.Animal) hd += h.V * Math.Max(0, ds) / Math.Max(Speed, 8);
                        float need = h.W + 16;
                        if (h.Kind == HazardKind.Ramp) { if (Math.Abs(hd - L) > h.W - 8) cost += 60; continue; }   // line up with the ramp
                        if (h.Kind == HazardKind.Mud) { if (Math.Abs(hd - L) < need) cost += 25; continue; }
                        if (h.Kind == HazardKind.Stone) { if (Math.Abs(hd - L) < need) cost += 120 - ds; continue; }
                        if (Math.Abs(hd - L) < need) cost += 200 - ds;
                    }
                    if (cost < best) { best = cost; target = L; }
                }
                botSteerNoise += ((Rnd() - .5f) * (1 - skill) * 2.2f - botSteerNoise) * 0.05f;
                // lean against the bend it can feel pushing it out, then aim for the chosen lane
                float pushK = Cfg.BendPush * (high ? Cfg.BermPush : 1f);
                float rate = 160 * (0.35f + Speed / 40f) * (onBridge ? Cfg.BridgeSteer : 1f);
                float hold = -dxNow * Speed * pushK / rate;
                steer = Clamp(hold * (0.6f + skill * 0.4f) + (target - D) / 24f, -1, 1) + botSteerNoise * (bridgeAhead ? 0.3f : 1f);
            }
            else steer = Clamp(SteerInput, -1, 1);
            SteerNow = steer;
            if (Math.Abs(steer) > 0.2f) busyNow[Steer] = true;
            D += steer * 160 * dt * (0.35f + Speed / 40f) * (onBridge ? Cfg.BridgeSteer : 1f);
            if (onBridge)
            {
                // planks wobble the bike off its line; faster wobbles harder
                wobble += ((Rnd() - .5f) * 120 - wobble) * dt * 1.5f;
                D += wobble * (0.4f + Speed / 40f) * dt;
            }
            float over = Math.Max(0, Speed - (high ? SafePlan(S) : SafeSpeed(S)));
            if (over > 0) OverSpeed += dt;
            D += dxNow * Speed * Cfg.BendPush * (high ? Cfg.BermPush : 1f) * (1 + over / Cfg.OverPush) * dt;   // faster means pushed harder to the outside of a bend
            if (InBerm(S) && D * Math.Sign(dxNow) > Cfg.HalfWidth) D = Math.Sign(dxNow) * Cfg.HalfWidth;   // the berm wall holds the bike
            bool off = Math.Abs(D) > width;
            if (off) OffRoad += dt;
            if (onBridge && Math.Abs(D) > width + 6)
            {
                BridgeFalls++; Crashes++; D = 0;
                CrashNow("다리에서 떨어졌다! 다시 올라탄다"); CheckEnd(); return;
            }
            if (Math.Abs(D) > Cfg.HalfWidth + 35)
            {
                string why = sec.Kind == SectionKind.Cliff ? (D > 0 ? "벼랑 쪽 가드레일에 부딪혔다" : "바위 벽에 긁혔다") : "코스 밖 나무에 부딪혔다";
                D = Clamp(D, -Cfg.HalfWidth, Cfg.HalfWidth) * 0.5f;
                Crashes++; CrashNow(why); CheckEnd(); return;
            }
            if (sec.Kind == SectionKind.Split && S > sec.S + 30 && S < sec.End - 30 && Math.Abs(D) < 10 && tapeCool <= 0)
            {
                Speed *= 0.7f; tapeCool = 1.5f; Say("가운데 코스 테이프에 걸렸다"); Emit("bump");
            }
            bool inMud = false, inWater = false;
            foreach (var h in Hazards)
            {
                if (h.Hit || h.Passed) continue;
                if (h.Kind == HazardKind.Ramp)
                {
                    if (S < h.S) continue;
                    h.Passed = true;
                    if (Math.Abs(h.D - D) >= h.W) { MissedRamps++; Say("점프대를 놓쳤다"); continue; }
                    if (Speed < Cfg.RampMin) { MissedRamps++; Say("속도가 모자라 그냥 넘었다"); Emit("land"); continue; }
                    TakeOff(); CheckEnd(); return;
                }
                if (h.Kind == HazardKind.Drop)
                {
                    if (S < h.S) continue;
                    h.Passed = true;
                    if (Speed < Cfg.DropMin) { Crashes++; CrashNow("느려서 앞바퀴부터 떨어졌다"); CheckEnd(); return; }
                    TrickAir = false; AirDur = AirT = Cfg.DropAir;
                    Emit("drop"); CheckEnd(); return;
                }
                if (S > h.S + h.Len)
                {
                    h.Passed = true;
                    if (h.Kind != HazardKind.Mud && h.Kind != HazardKind.Water && h.Kind != HazardKind.Stone) { Dodged++; Emit("dodge"); }
                    continue;
                }
                if (S < h.S - h.Len || Math.Abs(h.D - D) >= h.W + 10 || !Blocking(h)) continue;
                if (h.Kind == HazardKind.Mud) { if (HopT <= 0) inMud = true; continue; }
                if (h.Kind == HazardKind.Water)
                {
                    inWater = true;
                    if (h.Good == 0) { h.Good = 1; Emit("splash"); }
                    continue;
                }
                bool hoppable = h.Kind == HazardKind.Stone || h.Kind == HazardKind.Log || h.Kind == HazardKind.Tree;
                if (hoppable && HopT > 0) { h.Hit = true; Cleared++; Emit("dodge"); continue; }   // lifted clean over it
                h.Hit = true;
                if (h.Kind == HazardKind.Stone || h.Kind == HazardKind.Log)
                {
                    if (Lean > 0 && SlopeAt(S) < 0) { OverBars++; Crashes++; CrashNow("체중이 앞이라 앞으로 넘어졌다!"); CheckEnd(); return; }
                    if (h.Kind == HazardKind.Log) { LogHits++; Speed *= Cfg.LogKeep; Say("통나무에 걸렸다! 점프했어야"); }
                    else { Stones++; Speed *= Cfg.StoneKeep; D += (Rnd() - .5f) * 24; Say("바위에 덜컹! 느려졌다"); }
                    Emit("bump");
                    continue;
                }
                Crashes++;
                CrashNow(h.Kind == HazardKind.Rock ? "바위에 부딪혔다" : h.Kind == HazardKind.Animal ? "사슴과 부딪혔다" : "쓰러진 나무에 걸렸다");
                CheckEnd(); return;
            }

            // 속도: only pedalling (through the gear) makes speed, and the hill. No brake exists.
            float tv = 9 + 30 * PowerLevel + (slope == -1 ? 7 : slope == 1 ? -5 : 0) - leanDrag;
            if (off) tv = Math.Min(tv, 11);
            if (inMud) tv = Math.Min(tv, 10);
            if (inWater) tv = Math.Min(tv, Cfg.WaterSpeed);
            bool good = PowerLevel > 0.8f && Lean == leanNow && !off;
            float before = Sync;
            Sync = good ? Sync + dt : 0;
            Boost = Sync > 2.5f || boostT > 0;
            if (Boost) tv += 9;
            if (Sync > 2.5f && before <= 2.5f && boostT <= 0) { Say("셋이 딱 맞았다! 가속"); Emit("boost"); }
            Speed += (Math.Max(2, tv) - Speed) * (1 - MathF.Exp(-dt * 1.6f));
            // rollers: pushing down the back of a roller pumps speed in, pushing into its face wastes it
            if (roller >= 0)
            {
                if (roller < 0.5f) Speed -= (Cfg.PumpLoss + (Pushing ? Cfg.PumpWaste : 0)) * dt;
                else Speed += (Pushing ? Cfg.PumpGain : 2f) * dt;
                bool face = roller < 0.5f;
                if (lastRoller >= 0.5f && roller < 0.5f) { if (pumpOk) PumpsGood++; pumpOk = true; }
                if (face && Pushing || !face && !Pushing) pumpOk = false;
                lastRoller = roller;
            }
            else lastRoller = -1;
            S += Speed * dt;
            PowerSum += PowerLevel * dt; PowerN += dt;
            CheckEnd();
        }

        void CheckEnd()
        {
            if (S >= Cfg.Length) { Finished = true; Won = true; }
            else if (Hp <= 0) { Finished = true; FailWhy = "자전거가 망가졌습니다"; }
            else if (T >= Cfg.TimeLimit) { Finished = true; FailWhy = "모임 시간이 지났습니다"; }
        }

        /// <summary>0..1 score per seat for the end report.</summary>
        public float[] Scores()
        {
            float t = Math.Max(T, 1);
            return new[]
            {
                Clamp01(1 - Crashes * 0.2f - WrongWay * 0.15f - OffRoad / t * 2),
                Clamp01(PowerSum / Math.Max(PowerN, 1) / 0.6f - OverSpeed / t * 2),
                Clamp01(LeanOk / Math.Max(LeanN, 1) - LogHits * 0.08f - OverBars * 0.2f),
            };
        }

        /// <summary>0..1 live status per seat for the three status lights.</summary>
        public float[] Lights()
        {
            int ld = Math.Abs(Lean - IdealLean(S));
            return new[]
            {
                1 - Clamp01(Math.Abs(D) / Cfg.HalfWidth) * 0.9f,
                PowerLevel,
                ld == 0 ? 1f : ld == 1 ? 0.45f : 0.1f,
            };
        }

        static float Clamp(float v, float a, float b) { return v < a ? a : v > b ? b : v; }
        static float Clamp01(float v) { return Clamp(v, 0, 1); }
    }
}
