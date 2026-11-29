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
        public float TimeLimit = 130f;
        public int Hp = 5;
        /// <summary>Half road width in lateral units.</summary>
        public float HalfWidth = 105f;
        /// <summary>0..1, how well the computer riders do their job.</summary>
        public float BotSkill = 0.8f;
        /// <summary>Seconds between pedal beats on flat road and on a climb.</summary>
        public float Beat = 0.62f, BeatUp = 0.5f;
        /// <summary>Road is cut into pieces of this length, each flat, up or down.</summary>
        public float SlopePiece = 250f;
        public int ChainMashNeeded = 7;
        public float CrashTime = 2.2f;
    }

    /// <summary>A parked or slowly weaving car on the road.</summary>
    public sealed class RideCar
    {
        public float S, D, V;
        public bool Hit;
    }

    /// <summary>
    /// Rules for 떼라이딩: one three-seat bike, three jobs (0 조향, 1 동력, 2 정비).
    /// There is no brake; speed only comes from, and only drops with, the pedal rhythm.
    /// Engine-free so it can be tested headless.
    /// </summary>
    public sealed class RideSim
    {
        public const int Steer = 0, Power = 1, Mech = 2;
        static readonly int[] Slopes = { 0, 1, 0, -1, 1, 0, -1, 0, 1, 1, 0, -1 };

        public readonly RideConfig Cfg;
        public readonly List<RideCar> Cars = new List<RideCar>();
        readonly List<float> chainAt = new List<float>();
        readonly Random rng;

        /// <summary>Seat the person sits in, or -1 when the computer rides every seat.</summary>
        public int Role;
        public float T, S, D, Speed, PowerLevel = 0.3f, Crash, Sync, BeatT, BeatFx, MsgT, SteerNow;
        public int Hp, Gear = 2, ChainMash;
        public bool ChainOn = true, Boost, Finished, Won;
        public string Msg = "", BeatWord = "", FailWhy = "";
        /// <summary>Person's steering input, -1..1. Only read when Role is Steer.</summary>
        public float SteerInput;
        /// <summary>Raised with a short tag ("crash", "beat-good", "beat-bad", "gear", "chain", "boost", "fixed").</summary>
        public Action<string> OnEvent;

        // per-seat records for the end report
        public int Crashes;
        public float OffRoad, PowerSum, PowerN, GearOk, GearN, ChainOffTime;

        int lastBeat = -1;
        float botSteerNoise, botGearDelay, botChainFix;

        public RideSim(RideConfig cfg, int role, int seed)
        {
            Cfg = cfg; Role = role; Hp = cfg.Hp;
            rng = new Random(seed);
            for (float s = 140; s < cfg.Length - 60; s += 70 + Rnd() * 90)
                Cars.Add(new RideCar { S = s, D = (Rnd() < .5f ? -1 : 1) * (25 + Rnd() * 55), V = Rnd() < .3f ? (Rnd() - .5f) * 30 : 0 });
            chainAt.Add(450 + Rnd() * 200); chainAt.Add(1150 + Rnd() * 300);
            chainAt.Add(1900 + Rnd() * 250); chainAt.Add(2500 + Rnd() * 200);
        }

        float Rnd() { return (float)rng.NextDouble(); }

        /// <summary>Sideways position of the road centre at distance s (lateral units).</summary>
        public static float RoadX(float s) { return 150f * MathF.Sin(s / 190f) + 70f * MathF.Sin(s / 77f + 1.3f); }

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

        /// <summary>동력: one pedal push. Timing against the beat decides how much power it adds.</summary>
        public void Pedal()
        {
            if (Role != Power || Crash > 0 || Finished) return;
            float ph = BeatPhase();
            PedalAt(Math.Min(ph, 1 - ph));
        }

        void PedalAt(float off)
        {
            if (off < 0.12f) { PowerLevel = Clamp01(PowerLevel + 0.34f); BeatWord = "딱!"; Emit("beat-good"); }
            else if (off < 0.25f) { PowerLevel = Clamp01(PowerLevel + 0.18f); BeatWord = "좋음"; Emit("beat-good"); }
            else { PowerLevel = Clamp01(PowerLevel - 0.16f); BeatWord = "어긋남"; Emit("beat-bad"); }
            BeatFx = 0.35f;
        }

        /// <summary>정비: shift one gear up (+1) or down (-1).</summary>
        public void Shift(int dir)
        {
            if (Role != Mech || Crash > 0 || Finished) return;
            int g = Math.Max(1, Math.Min(3, Gear + dir));
            if (g != Gear) { Gear = g; Emit("gear"); }
        }

        /// <summary>정비: one tap towards putting a dropped chain back on.</summary>
        public void MashChain()
        {
            if (Role != Mech || ChainOn || Crash > 0 || Finished) return;
            ChainMash++;
            Emit("gear");
            if (ChainMash >= Cfg.ChainMashNeeded) { ChainOn = true; Say("체인을 다시 끼웠다"); Emit("fixed"); }
        }

        /// <summary>Move the person to another seat mid-ride.</summary>
        public void SwitchRole(int role) { Role = role; }

        // ---------- step ----------

        void CrashNow(string why)
        {
            if (Crash > 0) return;
            Crash = Cfg.CrashTime; Speed = 0; Hp--;
            Say(why); Emit("crash");
        }

        /// <summary>Advances the ride by dt seconds.</summary>
        public void Step(float dt)
        {
            if (Finished) return;
            T += dt;
            float skill = Cfg.BotSkill;
            int slope = SlopeAt(S);
            if (MsgT > 0) MsgT -= dt;
            if (BeatFx > 0) BeatFx -= dt;
            if (Crash > 0) { Crash -= dt; return; }

            // 동력
            float P = BeatPeriod();
            BeatT += dt;
            float ph = (BeatT % P) / P;
            int bi = (int)(BeatT / P);
            if (IsBot(Power) && bi != lastBeat && ph > 0.02f)
            {
                lastBeat = bi;
                float r = Rnd();
                PedalAt(r < skill * 0.75f ? 0.05f : r < skill + 0.12f ? 0.2f : 0.4f);
            }
            PowerLevel = Clamp01(PowerLevel - 0.27f * dt);

            // 정비
            int ideal = IdealGear(slope);
            if (IsBot(Mech))
            {
                if (Gear != ideal)
                {
                    botGearDelay += dt;
                    if (botGearDelay > 0.5f + (1 - skill) * 2.5f) { Gear += Math.Sign(ideal - Gear); botGearDelay = 0.2f; Emit("gear"); }
                }
                else botGearDelay = 0;
                if (!ChainOn)
                {
                    botChainFix += dt;
                    if (botChainFix > 2.4f) { ChainOn = true; botChainFix = 0; Say("체인을 다시 끼웠다"); Emit("fixed"); }
                }
            }
            if (chainAt.Count > 0 && S > chainAt[0])
            {
                chainAt.RemoveAt(0); ChainOn = false; ChainMash = 0;
                Say("체인이 빠졌다! 정비가 끼워야 한다"); Emit("chain");
            }
            if (!ChainOn) ChainOffTime += dt;
            int gd = Math.Abs(Gear - ideal);
            float gearF = gd == 0 ? 1f : gd == 1 ? 0.62f : 0.38f;
            GearN += dt; if (gd == 0) GearOk += dt;

            // 조향
            float steer;
            if (IsBot(Steer))
            {
                float target = 0, best = 1e9f;
                foreach (float L in new[] { -70f, -35f, 0f, 35f, 70f })
                {
                    float cost = Math.Abs(L - D) * 0.12f + Math.Abs(L) * 0.05f;
                    foreach (var c in Cars)
                    {
                        float ds = c.S - S;
                        if (!c.Hit && ds > -5 && ds < 120 && Math.Abs(c.D + c.V * ds / Math.Max(Speed, 8) - L) < 52) cost += 160 - ds;
                    }
                    if (cost < best) { best = cost; target = L; }
                }
                botSteerNoise += ((Rnd() - .5f) * (1 - skill) * 2.2f - botSteerNoise) * 0.05f;
                steer = Clamp((target - D) / 28f, -1, 1) + botSteerNoise;
            }
            else steer = Clamp(SteerInput, -1, 1);
            SteerNow = steer;
            D += steer * 150 * dt * (0.35f + Speed / 40f);
            D += RoadDX(S) * Speed * 0.5f * dt;   // faster means pushed harder to the outside of a bend
            bool off = Math.Abs(D) > Cfg.HalfWidth;
            if (off) OffRoad += dt;
            if (Math.Abs(D) > Cfg.HalfWidth + 45)
            {
                D = Clamp(D, -Cfg.HalfWidth, Cfg.HalfWidth) * 0.5f;
                Crashes++; CrashNow("길 밖 담장에 부딪혔다"); CheckEnd(); return;
            }
            foreach (var c in Cars)
            {
                c.D += c.V * dt;
                if (Math.Abs(c.D) > 80) c.V = -c.V;
                if (!c.Hit && Math.Abs(c.S - S) < 9 && Math.Abs(c.D - D) < 30)
                {
                    c.Hit = true; Crashes++; CrashNow("차와 부딪혔다"); CheckEnd(); return;
                }
            }

            // 속도: only the pedal rhythm (through the gear) makes speed. No brake exists.
            float tv = 9 + 33 * PowerLevel * gearF + (slope == -1 ? 7 : slope == 1 ? -5 : 0);
            if (!ChainOn) tv = slope == -1 ? 14 : 4;
            if (off) tv = Math.Min(tv, 11);
            bool good = PowerLevel > 0.8f && gd == 0 && !off && ChainOn;
            float before = Sync;
            Sync = good ? Sync + dt : 0;
            Boost = Sync > 2.5f;
            if (Boost) tv += 9;
            if (Boost && before <= 2.5f) { Say("셋이 딱 맞았다! 가속"); Emit("boost"); }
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
                Clamp01(1 - Crashes * 0.22f - OffRoad / t * 2),
                Clamp01(PowerSum / Math.Max(PowerN, 1) / 0.72f),
                Clamp01(GearOk / Math.Max(GearN, 1) - ChainOffTime / t),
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
                !ChainOn ? 0f : gd == 0 ? 1f : gd == 1 ? 0.5f : 0.1f,
            };
        }

        static float Clamp(float v, float a, float b) { return v < a ? a : v > b ? b : v; }
        static float Clamp01(float v) { return Clamp(v, 0, 1); }
    }
}
