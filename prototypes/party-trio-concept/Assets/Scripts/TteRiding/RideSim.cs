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
        public float TimeLimit = 135f;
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
        /// <summary>Shifting gear while power is above this and pushing throws the chain.</summary>
        public float ShiftLoad = 0.7f;
        /// <summary>Jump ramps: how many, the speed needed to take off, and the air time at that speed (more when faster).</summary>
        public int Ramps = 5;
        public float RampMin = 30f, AirBase = 2.3f;
        /// <summary>Trick in the air: when the key prompt closes, and the landing timing zone (0..1 of the timing phase).</summary>
        public float KeyWindow = 0.95f, ZoneLo = 0.42f, ZoneHi = 0.62f;
        /// <summary>Perfect trick: seconds taken off the clock and seconds of boost.</summary>
        public float TrickTimeBonus = 4f, TrickBoost = 4f;
        /// <summary>Road is cut into pieces of this length, each flat, up or down.</summary>
        public float SlopePiece = 170f;
        /// <summary>Chain oil used per second (more on a climb and in mud), what one oil tap adds, and below what the chain grinds.</summary>
        public float OilUse = 0.09f, OilTap = 0.34f, OilLow = 0.35f;
        /// <summary>How hard a bend pushes the bike to its outside. Higher means more steering between surprises.</summary>
        public float BendPush = 0.7f;
        public int ChainMashNeeded = 7;
        public float CrashTime = 2.2f;
    }

    /// <summary>Kinds of surprise on the mountain road.</summary>
    public enum HazardKind { Rock, Animal, Tree, Mud, Fork, Ramp }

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
    /// Rules for 떼라이딩: one three-seat bike, three jobs (0 조향, 1 동력, 2 정비).
    /// There is no brake; speed only comes from, and only drops with, the pedal rhythm.
    /// Engine-free so it can be tested headless.
    /// </summary>
    public sealed class RideSim
    {
        public const int Steer = 0, Power = 1, Mech = 2;
        // mountain road: a long climb, a ridge, then a long way down
        static readonly int[] Slopes = { 0, 1, 1, 0, 1, -1, 1, 0, -1, -1, 0, -1 };

        public readonly RideConfig Cfg;
        public readonly List<RideHazard> Hazards = new List<RideHazard>();
        readonly List<float> chainAt = new List<float>();
        readonly Random rng;

        /// <summary>Seat the person sits in, or -1 when the computer rides every seat.</summary>
        public int Role;
        public float T, S, D, Speed, PowerLevel = 0.3f, Crash, Sync, BeatT, BeatFx, MsgT, SteerNow, Oil = 1f;
        /// <summary>동력: legs left (0..1), seconds the legs are gone, and whether the rider is pushing hard right now.</summary>
        public float Stamina = 1f, Tired;
        public bool Pushing;
        /// <summary>Person in the power seat holds Space: push hard. Only read when Role is Power.</summary>
        public bool PushInput;
        /// <summary>Lowest safe speed over the next stretch of road, and how far ahead that tightest bend is (road units).</summary>
        public float SafeAhead = 46f, SafeAt;
        public int Hp, Gear = 2, ChainMash;
        public bool ChainOn = true, Boost, Finished, Won;
        public string Msg = "", BeatWord = "", FailWhy = "";

        // ---------- jumps and tricks ----------
        /// <summary>Seconds in the air (0 on the ground) and how long this jump lasts.</summary>
        public float AirT, AirDur;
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
        public float OffRoad, PowerSum, PowerN, GearOk, GearN, ChainOffTime, DryTime, OverSpeed;
        public int LoadDrops;

        /// <summary>Workload per seat: presses or real steering per seat, and how many one-second windows had any.</summary>
        public readonly int[] Actions = new int[3];
        public readonly int[] BusyWindows = new int[3];
        public int Windows;
        readonly bool[] busyNow = new bool[3];
        float windowT;

        void Act(int seat) { Actions[seat]++; busyNow[seat] = true; }

        float botPushHold;
        bool botPush;
        float botSteerNoise, botGearDelay, botChainFix;

        public RideSim(RideConfig cfg, int role, int seed)
        {
            Cfg = cfg; Role = role; Hp = cfg.Hp;
            rng = new Random(seed);
            var kinds = new[] { HazardKind.Rock, HazardKind.Tree, HazardKind.Animal, HazardKind.Mud, HazardKind.Rock, HazardKind.Fork, HazardKind.Animal, HazardKind.Tree };
            int k = rng.Next(kinds.Length);
            float hw = cfg.HalfWidth;
            for (float s = 170; s < cfg.Length - 120; s += cfg.HazardGap + Rnd() * cfg.HazardJitter, k++)
            {
                var h = new RideHazard { Kind = kinds[k % kinds.Length], S = s, Len = 8 };
                int side = Rnd() < .5f ? -1 : 1;
                switch (h.Kind)
                {
                    case HazardKind.Rock: h.D = (Rnd() - .5f) * hw * 1.2f; h.W = 20; break;
                    case HazardKind.Tree: h.D = side * hw * 0.5f; h.W = hw * 0.5f + 10; h.Len = 6; break;
                    case HazardKind.Animal: h.D = side * (hw + 30); h.V = -side * (38 + Rnd() * 18); h.W = 13; h.Len = 7; break;
                    case HazardKind.Mud: h.D = (Rnd() - .5f) * hw * 0.8f; h.W = 34; h.Len = 28; break;
                    case HazardKind.Fork: h.Good = side; h.D = -side * hw * 0.5f; h.W = hw * 0.5f + 6; h.Len = 10; break;
                }
                Hazards.Add(h);
            }
            // jump ramps, spread along the ride, with clear road before and after them
            for (int r = 0; r < cfg.Ramps; r++)
            {
                float rs = 380 + r * (cfg.Length - 700) / Math.Max(1, cfg.Ramps - 1) + (Rnd() - .5f) * 80;
                Hazards.RemoveAll(h => h.S > rs - 90 && h.S < rs + 130);
                Hazards.Add(new RideHazard { Kind = HazardKind.Ramp, S = rs, D = (Rnd() - .5f) * hw * 0.9f, W = 26, Len = 5 });
            }
            Hazards.Sort((a, b) => a.S.CompareTo(b.S));
            chainAt.Add(450 + Rnd() * 200); chainAt.Add(1150 + Rnd() * 300);
            chainAt.Add(1900 + Rnd() * 250); chainAt.Add(2500 + Rnd() * 200);
        }

        float Rnd() { return (float)rng.NextDouble(); }

        /// <summary>Sideways position of the road centre at distance s (lateral units).</summary>
        public static float RoadX(float s) { return 190f * MathF.Sin(s / 150f) + 90f * MathF.Sin(s / 61f + 1.3f); }

        static float RoadDX(float s) { return (RoadX(s + 1) - RoadX(s - 1)) / 2f; }

        /// <summary>+1 climb, 0 flat, -1 descent at distance s.</summary>
        public int SlopeAt(float s)
        {
            float c = Math.Max(0, Math.Min(Cfg.Length - 1, s));
            return Slopes[(int)(c / Cfg.SlopePiece) % Slopes.Length];
        }

        /// <summary>Gear that fits the slope: 1 uphill, 2 flat, 3 downhill.</summary>
        public int IdealGear(int slope) { return slope > 0 ? 1 : slope < 0 ? 3 : 2; }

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

        /// <summary>Gear change while the power rider strains: the chain jumps off.</summary>
        bool ShiftUnderLoad()
        {
            if (!Pushing || PowerLevel < Cfg.ShiftLoad) return false;
            ChainOn = false; ChainMash = 0; LoadDrops++;
            Say("힘줄 때 기어를 바꿔서 체인이 빠졌다!"); Emit("chain");
            return true;
        }

        /// <summary>정비: shift one gear up (+1) or down (-1).</summary>
        public void Shift(int dir)
        {
            if (Role != Mech || Crash > 0 || Finished || AirT > 0) return;
            int g = Math.Max(1, Math.Min(3, Gear + dir));
            if (g != Gear) { Gear = g; Act(Mech); Emit("gear"); ShiftUnderLoad(); }
        }

        /// <summary>정비: Space. Puts a dropped chain back on (several taps), otherwise oils the chain.</summary>
        public void MashChain()
        {
            if (Role != Mech || Crash > 0 || Finished || AirT > 0) return;
            if (ChainOn) { OilChain(); return; }
            ChainMash++;
            Act(Mech);
            Emit("gear");
            if (ChainMash >= Cfg.ChainMashNeeded) { ChainOn = true; Say("체인을 다시 끼웠다"); Emit("fixed"); }
        }

        void OilChain()
        {
            if (Oil > 0.97f) return;
            Oil = Math.Min(1f, Oil + Cfg.OilTap);
            Act(Mech);
            Emit("oil");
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
        public int TrickPhase { get { return AirT <= 0 ? 0 : AirDur - AirT < Cfg.KeyWindow ? 1 : 2; } }

        /// <summary>0..1 position of the landing marker during the timing phase.</summary>
        public float LandMarker { get { float span = AirDur - Cfg.KeyWindow; return span <= 0 ? 0 : Clamp01((AirDur - AirT - Cfg.KeyWindow) / span); } }

        /// <summary>0..1 of a full flip done so far: every right press turns the bike a sixth of the way round.</summary>
        public float FlipDone { get { int n = 0; foreach (var o in TrickOk) if (o > 0) n++; return n / 6f; } }

        void TakeOff()
        {
            Jumps++;
            AirDur = Cfg.AirBase + Math.Max(0, Speed - Cfg.RampMin) * 0.03f;
            AirT = AirDur;
            for (int i = 0; i < 6; i++) TrickOk[i] = 0;
            for (int i = 0; i < 3; i++)
            {
                TrickKey[i] = rng.Next(4);
                botKeyAt[i] = Rnd() < 0.55f + Cfg.BotSkill * 0.35f ? 0.25f + Rnd() * 0.55f : -1;
                botLandAt[i] = Rnd() < 0.5f + Cfg.BotSkill * 0.4f ? Cfg.ZoneLo + 0.02f + Rnd() * (Cfg.ZoneHi - Cfg.ZoneLo - 0.04f) : -1;
            }
            Say("점프! 묘기 시작"); Emit("jump");
        }

        void Land()
        {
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

        static string Name(HazardKind k)
        {
            return k == HazardKind.Ramp ? "점프대" : k == HazardKind.Rock ? "낙석" : k == HazardKind.Animal ? "사슴" : k == HazardKind.Tree ? "쓰러진 나무" : k == HazardKind.Mud ? "진흙" : "갈림길";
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
                case HazardKind.Ramp: return "점프대! 가운데로 타고 속도 " + Math.Round(Cfg.RampMin * 1.2f) + " 넘기";
                default: return "갈림길! 모임 장소는 " + (h.Good < 0 ? "왼쪽" : "오른쪽");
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

            // in the air: everyone does the trick; nothing else happens until the landing
            if (AirT > 0)
            {
                float into = AirDur - AirT;
                for (int i = 0; i < 3; i++)
                {
                    if (!IsBot(i)) continue;
                    if (TrickPhase == 1 && TrickOk[i] == 0 && botKeyAt[i] >= 0 && into >= botKeyAt[i]) TrickOk[i] = 1;
                    if (TrickPhase == 2 && TrickOk[3 + i] == 0 && botLandAt[i] >= 0 && LandMarker >= botLandAt[i]) TrickOk[3 + i] = 1;
                }
                if (TrickPhase == 2) for (int i = 0; i < 3; i++) if (TrickOk[i] == 0) TrickOk[i] = -1;   // prompt closed
                for (int i = 0; i < 3; i++) busyNow[i] = true;
                S += Speed * dt;
                AirT -= dt;
                if (AirT <= 0) { AirT = 0; Land(); CheckEnd(); }
                return;
            }
            if (boostT > 0) boostT -= dt;

            // 동력: hold to push hard (fast, but it costs legs), let go to pedal easy (legs come back).
            // The choices: spend legs on climbs and straights, ease off before tight bends (there is no brake),
            // and ease off when the mechanic needs to change gear, or the chain jumps.
            int idealNow = IdealGear(slope);
            for (float a = 10; a <= 80; a += 10)
            {
                float sv = SafeSpeed(S + a);
                if (a == 10 || sv < SafeAhead) { SafeAhead = sv; SafeAt = a; }
            }
            bool push;
            if (IsBot(Power))
            {
                float target = Math.Min(SafeSpeed(S), SafeAhead) - 4 + (1 - skill) * 6;
                var nr = Next();
                if (nr != null && nr.Kind == HazardKind.Ramp && nr.S - S < 160) target = Math.Max(target, Cfg.RampMin + 5);   // speed up for the jump
                bool wantGear = Gear != idealNow && ChainOn;
                bool legs = Stamina > 0.3f || (Pushing && Stamina > 0.05f) || (slope > 0 && Stamina > 0.12f);
                // decide, then stick with it for a moment, like a person would
                botPushHold -= dt;
                if (botPushHold <= 0)
                {
                    bool want = !wantGear && legs && Speed < (Pushing ? target + 1 : target - 3);
                    if (want != Pushing) botPushHold = 0.5f;
                    botPush = want;
                }
                if (wantGear || !legs) botPush = false;
                push = botPush;
            }
            else push = PushInput;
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

            // 정비
            int ideal = IdealGear(slope);
            if (IsBot(Mech))
            {
                if (Gear != ideal && Pushing && PowerLevel >= Cfg.ShiftLoad && skill > 0.5f) { }   // waits for the power rider to ease off
                else if (Gear != ideal)
                {
                    botGearDelay += dt;
                    if (botGearDelay > 0.5f + (1 - skill) * 2.5f) { Gear += Math.Sign(ideal - Gear); botGearDelay = 0.2f; Act(Mech); Emit("gear"); ShiftUnderLoad(); }
                }
                else botGearDelay = 0;
                if (!ChainOn)
                {
                    botChainFix += dt;
                    if (Rnd() < dt * 3.5f) Act(Mech);   // a computer mechanic mashes too
                    if (botChainFix > 2.4f) { ChainOn = true; botChainFix = 0; Say("체인을 다시 끼웠다"); Emit("fixed"); }
                }
            }
            // chain oil runs out; dry chain grinds, an empty one jumps off
            if (ChainOn)
            {
                Oil = Math.Max(0, Oil - Cfg.OilUse * (slope > 0 ? 1.5f : 1f) * dt);
                if (IsBot(Mech) && Oil < 0.55f && Rnd() < dt * (1.5f + skill * 3f)) OilChain();
                if (Oil <= 0) { ChainOn = false; ChainMash = 0; Oil = 0.5f; Say("기름이 말라 체인이 빠졌다!"); Emit("chain"); }
            }
            if (chainAt.Count > 0 && S > chainAt[0])
            {
                chainAt.RemoveAt(0); ChainOn = false; ChainMash = 0;
                Say("체인이 빠졌다! 정비가 끼워야 한다"); Emit("chain");
            }
            if (!ChainOn) ChainOffTime += dt;
            if (ChainOn && Oil < Cfg.OilLow) DryTime += dt;
            int gd = Math.Abs(Gear - ideal);
            float gearF = (gd == 0 ? 1f : gd == 1 ? 0.62f : 0.38f) * (Oil < Cfg.OilLow ? 0.8f : 1f);
            GearN += dt; if (gd == 0) GearOk += dt;

            // 조향
            foreach (var h in Hazards)
                if (h.Kind == HazardKind.Animal && !h.Hit && h.S - S < 110 && Math.Abs(h.D) < Cfg.HalfWidth + 40)
                    h.D += h.V * dt;   // the animal starts across once the bike comes near
            float steer;
            if (IsBot(Steer))
            {
                // the computer steerer only reacts to what it has seen, and a little late at low skill
                float target = 0, best = 1e9f, look = 55 + skill * 55;
                for (float L = -60; L <= 60.1f; L += 15)
                {
                    float cost = Math.Abs(L - D) * 0.1f + Math.Abs(L) * 0.04f;
                    foreach (var h in Hazards)
                    {
                        float ds = h.S - S;
                        if (h.Hit || h.Passed || ds < -h.Len || ds > look) continue;
                        if (h.Kind == HazardKind.Rock && RockFall(h) < 0.35f) continue;
                        float hd = h.D;
                        if (h.Kind == HazardKind.Animal) hd += h.V * Math.Max(0, ds) / Math.Max(Speed, 8);
                        float need = h.W + 16;
                        if (h.Kind == HazardKind.Ramp) { if (Math.Abs(hd - L) > h.W - 8) cost += 60; continue; }   // line up with the ramp
                        if (h.Kind == HazardKind.Mud) { if (Math.Abs(hd - L) < need) cost += 25; continue; }
                        if (Math.Abs(hd - L) < need) cost += 200 - ds;
                    }
                    if (cost < best) { best = cost; target = L; }
                }
                botSteerNoise += ((Rnd() - .5f) * (1 - skill) * 2.2f - botSteerNoise) * 0.05f;
                // lean against the bend it can feel pushing it out, then aim for the chosen lane
                float hold = -RoadDX(S) * Speed * Cfg.BendPush / (160 * (0.35f + Speed / 40f));
                steer = Clamp(hold * (0.6f + skill * 0.4f) + (target - D) / 24f, -1, 1) + botSteerNoise;
            }
            else steer = Clamp(SteerInput, -1, 1);
            SteerNow = steer;
            if (Math.Abs(steer) > 0.2f) busyNow[Steer] = true;
            D += steer * 160 * dt * (0.35f + Speed / 40f);
            float over = Math.Max(0, Speed - SafeSpeed(S));
            if (over > 0) OverSpeed += dt;
            D += RoadDX(S) * Speed * Cfg.BendPush * (1 + over / Cfg.OverPush) * dt;   // faster means pushed harder to the outside of a bend
            bool off = Math.Abs(D) > Cfg.HalfWidth;
            if (off) OffRoad += dt;
            if (Math.Abs(D) > Cfg.HalfWidth + 35)
            {
                string why = D > 0 ? "벼랑 쪽 가드레일에 부딪혔다" : "바위 벽에 긁혔다";
                D = Clamp(D, -Cfg.HalfWidth, Cfg.HalfWidth) * 0.5f;
                Crashes++; CrashNow(why); CheckEnd(); return;
            }
            bool inMud = false;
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
                if (S > h.S + h.Len)
                {
                    h.Passed = true;
                    if (h.Kind != HazardKind.Mud) { Dodged++; Emit("dodge"); }
                    continue;
                }
                if (S < h.S - h.Len || Math.Abs(h.D - D) >= h.W + 10 || !Blocking(h)) continue;
                if (h.Kind == HazardKind.Mud) { inMud = true; Oil = Math.Max(0, Oil - 0.25f * dt); continue; }
                h.Hit = true;
                if (h.Kind == HazardKind.Fork) { WrongWay++; CrashNow("막다른 길! 되돌아 나왔다", false); CheckEnd(); return; }
                Crashes++;
                CrashNow(h.Kind == HazardKind.Rock ? "바위에 부딪혔다" : h.Kind == HazardKind.Animal ? "사슴과 부딪혔다" : "쓰러진 나무에 걸렸다");
                CheckEnd(); return;
            }

            // 속도: only the pedal rhythm (through the gear) makes speed. No brake exists.
            float tv = 9 + 33 * PowerLevel * gearF + (slope == -1 ? 7 : slope == 1 ? -5 : 0);
            if (!ChainOn) tv = slope == -1 ? 14 : 4;
            if (off) tv = Math.Min(tv, 11);
            if (inMud) tv = Math.Min(tv, 10);
            bool good = PowerLevel > 0.8f && gd == 0 && !off && ChainOn;
            float before = Sync;
            Sync = good ? Sync + dt : 0;
            Boost = Sync > 2.5f || boostT > 0;
            if (Boost) tv += 9;
            if (Sync > 2.5f && before <= 2.5f && boostT <= 0) { Say("셋이 딱 맞았다! 가속"); Emit("boost"); }
            Speed += (Math.Max(2, tv) - Speed) * (1 - MathF.Exp(-dt * 1.6f));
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
                Clamp01(PowerSum / Math.Max(PowerN, 1) / 0.6f - OverSpeed / t * 2 - LoadDrops * 0.15f),
                Clamp01(GearOk / Math.Max(GearN, 1) - ChainOffTime / t - DryTime / t),
            };
        }

        /// <summary>0..1 live status per seat for the three status lights.</summary>
        public float[] Lights()
        {
            int gd = Math.Abs(Gear - IdealGear(SlopeAt(S)));
            return new[]
            {
                1 - Clamp01(Math.Abs(D) / Cfg.HalfWidth) * 0.9f,
                PowerLevel,
                !ChainOn ? 0f : Oil < Cfg.OilLow ? 0.3f : gd == 0 ? 1f : gd == 1 ? 0.5f : 0.1f,
            };
        }

        static float Clamp(float v, float a, float b) { return v < a ? a : v > b ? b : v; }
        static float Clamp01(float v) { return Clamp(v, 0, 1); }
    }
}
