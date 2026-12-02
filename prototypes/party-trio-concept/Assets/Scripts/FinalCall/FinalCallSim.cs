// PROTOTYPE - NOT FOR PRODUCTION
// Question: do the three party-game concepts hold up in 3D with primitive-only art? Date: 2026-11-29
using System;
using System.Collections.Generic;

namespace PartyTrio.FinalCall
{
    /// <summary>Tuning values for 파이널 콜. Metres and seconds.</summary>
    public sealed class FcConfig
    {
        public float Cell = 12f;
        public float TimeLimit = 210f;
        public float Speed = 6f;
        public float Sprint = 1.6f;
        public float BotSpeed = 6.4f;
        /// <summary>Share of the time limit after which the gate changes.</summary>
        public float GateChangeAt = 0.4f;
        /// <summary>Seconds left when the final call sounds.</summary>
        public float FinalCall = 30f;
        /// <summary>Seconds each person in a queue takes.</summary>
        public float QueueSec = 3f;
        public float StaminaDrain = 28f, StaminaRest = 22f, StaminaWalk = 10f;
        public float WalkwayBoost = 1.5f;
        public float BodyRadius = 0.45f;
    }

    /// <summary>How a mission is played in the hand-operation window.</summary>
    public enum MiniKind { Seq, Timing, Mash, Wait }

    /// <summary>Who has to do a mission.</summary>
    public enum Need { Each, Shared, Both, Mine }

    /// <summary>One line on the boarding pass.</summary>
    public sealed class Mission
    {
        public string Id, Label, Kind;
        public MiniKind Mini;
        public Need Need;
        public float Dur, Prog;
        public bool Done, Landside;
        /// <summary>Who finished it and who said they would do it (-1 for nobody).</summary>
        public int By = -1, Claim = -1;
    }

    /// <summary>A traveller: the person (index 0) or a computer companion.</summary>
    public sealed class Traveller
    {
        public int I;
        public float X, Z, Face, Stamina = 100, SayT;
        public bool PastSecurity, Boarded, Moving;
        public int Count;
        public string Say;
        public List<Mission> Todo = new List<Mission>();
        internal Mission Work; internal float WorkT;
        internal List<int[]> Path; internal Spot PathTo;
        /// <summary>Label of what a computer companion is doing right now, or null.</summary>
        public string WorkLabel { get { return Work != null ? Work.Label : null; } }
    }

    /// <summary>State of the open hand-operation window.</summary>
    public sealed class MiniState
    {
        public Mission M; public Spot Spot;
        public bool Queueing; public float Wait, Err;
        public int Index, Hits, Taps;
        /// <summary>Arrow sequence: 0 left, 1 up, 2 right, 3 down.</summary>
        public int[] Seq;
    }

    /// <summary>
    /// Rules for 파이널 콜: travellers split the things people do at an airport and all
    /// have to board before the deadline. Engine-free so it can be tested headless.
    /// </summary>
    public sealed class FinalCallSim
    {
        public const int KeyLeft = 0, KeyUp = 1, KeyRight = 2, KeyDown = 3, KeySpace = 4, KeyLeave = 5;
        public const int TapsNeeded = 12;

        public readonly FcConfig Cfg;
        public readonly Airport Port;
        public readonly List<Traveller> P = new List<Traveller>();
        public readonly int Attempts;
        readonly Random rng;

        public float T, Left, BannerT, ToastT;
        public int Gate;
        public bool GateChanged, FinalCalled, Finished, Won;
        /// <summary>When true the computer also plays traveller 0 (tests and demo).</summary>
        public bool Auto;
        public string Banner, Toast;
        public MiniState Mini;
        /// <summary>Raised with a short tag: "done", "ok", "bad", "tick", "announce", "board".</summary>
        public Action<string> OnEvent;
        float arrive = 2f;

        static readonly string[][] LandShared = { new[] { "exch", "환전하기", "seq", "5" }, new[] { "sim", "유심 찾기", "seq", "4" } };
        static readonly string[][] AirShared = { new[] { "duty", "면세품 받기", "seq", "5" }, new[] { "gift", "기념품 사기", "timing", "4" }, new[] { "water", "물 사기", "mash", "3" } };
        static readonly string[][] Personal = { new[] { "charge", "폰 충전", "wait", "10" }, new[] { "eat", "밥 먹기", "mash", "3" }, new[] { "toilet", "화장실", "wait", "6" }, new[] { "cafe", "커피 사기", "wait", "6" } };

        public FinalCallSim(FcConfig cfg, int seed, int travellers)
        {
            Cfg = cfg;
            rng = new Random(seed * 31 + 7);
            int n = Math.Max(2, Math.Min(4, travellers));

            // this round's boarding pass
            var shared = new List<Mission>();
            var land = Pick(LandShared, 1 + rng.Next(2));
            var air = Pick(AirShared, 2);
            foreach (var d in land) shared.Add(Make(d, Need.Shared, true));
            var photo = new Mission { Id = "photo", Label = "출발 인증샷", Kind = "photo", Mini = MiniKind.Timing, Need = Need.Both, Dur = 2, Landside = true };
            foreach (var d in air) shared.Add(Make(d, Need.Shared, false));
            var landKinds = new List<string>(); var airKinds = new List<string>();
            foreach (var m in shared) (m.Landside ? landKinds : airKinds).Add(m.Kind);
            for (int i = 0; i < n; i++)
            {
                var t = new Traveller { I = i };
                t.Todo.Add(new Mission { Id = "ck", Label = "체크인", Kind = "checkin", Mini = MiniKind.Seq, Need = Need.Each, Dur = 3, Landside = true });
                foreach (var m in shared) if (m.Landside) t.Todo.Add(m);
                t.Todo.Add(photo);
                t.Todo.Add(new Mission { Id = "sec", Label = "보안검색", Kind = "security", Mini = MiniKind.Timing, Need = Need.Each, Dur = 3, Landside = true });
                foreach (var m in shared) if (!m.Landside) t.Todo.Add(m);
                foreach (var d in Pick(Personal, 2))
                {
                    t.Todo.Add(Make(d, Need.Mine, false));
                    if (!airKinds.Contains(d[0])) airKinds.Add(d[0]);
                }
                P.Add(t);
            }
            Port = Airport.Generate(seed, cfg.Cell, landKinds, airKinds, out Attempts);
            for (int i = 0; i < n; i++)
            {
                P[i].X = Port.Mid(Port.StartX) + (i - (n - 1) / 2f) * 1.4f;
                P[i].Z = Port.Mid(Port.StartZ) - 2.5f;
            }
            foreach (var s in Port.Spots) if (s.HasQueue) s.Queue = 2 + rng.Next(5);
            Left = cfg.TimeLimit;
            Gate = rng.Next(3);
            // the first companion calls the first shared errand so the split is visible from the start
            shared[0].Claim = 1;
            Speak(1, "나는 " + shared[0].Label + "부터 하고 올게!");
        }

        List<string[]> Pick(string[][] from, int count)
        {
            var list = new List<string[]>(from);
            var res = new List<string[]>();
            while (res.Count < count && list.Count > 0)
            {
                int i = rng.Next(list.Count);
                res.Add(list[i]); list.RemoveAt(i);
            }
            return res;
        }

        static Mission Make(string[] d, Need need, bool landside)
        {
            MiniKind mini = d[2] == "seq" ? MiniKind.Seq : d[2] == "timing" ? MiniKind.Timing : d[2] == "mash" ? MiniKind.Mash : MiniKind.Wait;
            return new Mission { Id = d[0], Label = d[1], Kind = d[0], Mini = mini, Need = need, Dur = float.Parse(d[3], System.Globalization.CultureInfo.InvariantCulture), Landside = landside };
        }

        void Emit(string e) { if (OnEvent != null) OnEvent(e); }
        void Speak(int i, string text) { if (i < P.Count) { P[i].Say = text; P[i].SayT = 3.5f; } }
        void ShowToast(string text) { Toast = text; ToastT = 2.2f; }

        // ---------- queries ----------

        /// <summary>Missions a traveller has not finished.</summary>
        public List<Mission> Leftover(Traveller p) { return p.Todo.FindAll(m => !m.Done); }

        /// <summary>The usable spot a traveller is standing at, or null.</summary>
        public Spot NearSpot(Traveller p)
        {
            Spot best = null; float bd = 1e9f;
            foreach (var s in Port.Spots)
            {
                if (s.Kind == "closed") continue;
                float d = Dist(s.X - p.X, s.Z - p.Z);
                if (d < s.Reach && d < bd) { bd = d; best = s; }
            }
            return best;
        }

        Mission MissionAt(Traveller p, Spot s) { return p.Todo.Find(m => !m.Done && m.Kind == s.Kind); }

        /// <summary>Position of the timing bar's marker, 0..1. The green zone is around 0.5.</summary>
        public float TimingPos() { return (MathF.Sin(T * 3.2f) + 1) / 2; }

        static float Dist(float dx, float dz) { return MathF.Sqrt(dx * dx + dz * dz); }

        Spot Best(Traveller p, string kind)
        {
            Spot best = null; float bc = 1e9f;
            foreach (var s in Port.Spots)
            {
                if (s.Kind != kind) continue;
                float c = MathF.Ceiling(s.Queue) * Cfg.QueueSec * Cfg.Speed + Dist(s.X - p.X, s.Z - p.Z);
                if (c < bc) { bc = c; best = s; }
            }
            return best;
        }

        /// <summary>What a traveller should do next. Also drives the "지금 할 일" line for the person.</summary>
        public void Plan(int i, bool claim, out Mission mission, out Spot spot)
        {
            var p = P[i];
            mission = null;
            if (!p.PastSecurity)
            {
                var ck = p.Todo.Find(m => m.Id == "ck");
                if (!ck.Done) { mission = ck; spot = Best(p, "checkin"); return; }
                foreach (var m in p.Todo)
                {
                    if (m.Need != Need.Shared || !m.Landside || m.Done) continue;
                    bool free = m.Claim == i || m.Claim < 0 || P[m.Claim].PastSecurity;
                    if (!free) continue;
                    if (claim) m.Claim = i;
                    mission = m; spot = Best(p, m.Kind); return;
                }
                var ph = p.Todo.Find(m => m.Id == "photo");
                if (!ph.Done && !P.Exists(o => o.PastSecurity)) { mission = ph; spot = Best(p, "photo"); return; }
                mission = p.Todo.Find(m => m.Id == "sec"); spot = Best(p, "security"); return;
            }
            foreach (var m in p.Todo)
            {
                if (m.Need != Need.Shared || m.Landside || m.Done) continue;
                if (m.Claim != i && m.Claim >= 0) continue;
                if (claim) m.Claim = i;
                mission = m; spot = Best(p, m.Kind); return;
            }
            foreach (var m in p.Todo)
                if (m.Need == Need.Mine && !m.Done) { mission = m; spot = Best(p, m.Kind); return; }
            spot = Port.Spots.Find(s => s.Gate == Gate);
        }

        /// <summary>One-line instruction for the person plus the place it points to.</summary>
        public string Hint(out Spot target)
        {
            var p = P[0];
            target = null;
            if (p.Boarded) return "탑승 완료. 일행을 기다리는 중";
            if (Mini != null) { target = Mini.Spot; return Mini.Queueing ? "줄 서는 중. 너무 길면 X로 나와 다른 줄로" : "창에 나온 대로 누르기"; }
            Mission m; Spot s;
            Plan(0, false, out m, out s);
            target = s;
            if (m == null)
            {
                var rest = Leftover(p);
                string wait = rest.Count > 0 ? "일행이 " + Labels(rest) + " 하는 중. " : "";
                return wait + "탑승구 A" + (Gate + 1) + "로 가기";
            }
            if (m.Need == Need.Both) return "출발 전광판 앞에 다 같이 모여 Space로 인증샷";
            if (m.Mini == MiniKind.Wait) return s.Name + "에서 가만히 서서 " + m.Label;
            if (m.Id == "sec")
            {
                var before = Leftover(p).FindAll(x => x.Landside && x.Id != "sec");
                if (before.Count > 0) return "보안검색 전에 끝내기: " + Labels(before);
            }
            return s.Name + "(으)로 가서 Space: " + m.Label;
        }

        /// <summary>Comma-joined labels.</summary>
        public static string Labels(List<Mission> list)
        {
            var names = new List<string>();
            foreach (var m in list) if (!names.Contains(m.Label)) names.Add(m.Label);
            return string.Join(", ", names);
        }

        // ---------- rules ----------

        void Complete(Mission m, int by)
        {
            if (m.Done) return;
            m.Done = true; m.By = by;
            P[by].Count++;
            if (m.Id == "sec") P[by].PastSecurity = true;
            if (m.Need == Need.Both) foreach (var o in P) if (o.I != by) o.Count++;
            Emit("done");
        }

        bool AllAt(Spot s)
        {
            foreach (var o in P) if (!o.Boarded && NearSpot(o) != s) return false;
            return true;
        }

        /// <summary>The person presses Space next to a spot.</summary>
        public void Interact()
        {
            var p = P[0];
            if (Mini != null || p.Boarded || Finished || Auto) return;
            var s = NearSpot(p);
            if (s == null) { ShowToast("여기서는 할 일이 없습니다"); return; }
            if (s.Kind == "gate")
            {
                if (s.Gate != Gate) ShowToast("우리 탑승구는 A" + (Gate + 1) + " 입니다");
                else if (Leftover(p).Count > 0) ShowToast("남은 일이 있어 탑승할 수 없습니다: " + Labels(Leftover(p)));
                return;
            }
            var m = MissionAt(p, s);
            if (m == null) { ShowToast("여기 일은 이미 끝났거나 내 일이 아닙니다"); return; }
            if (m.Id == "sec" && !p.Todo.Find(x => x.Id == "ck").Done) { ShowToast("탑승권이 없습니다. 체크인부터!"); return; }
            if (m.Mini == MiniKind.Wait) return;
            if (P.Exists(o => o.I != 0 && o.Work == m)) { ShowToast("일행이 이미 하고 있습니다"); return; }
            if (m.Need == Need.Both && !AllAt(s)) { ShowToast("일행이 다 와야 찍을 수 있습니다"); return; }
            if (m.Need == Need.Shared) m.Claim = 0;
            var mi = new MiniState { M = m, Spot = s, Queueing = s.HasQueue && s.Queue > 0, Wait = s.HasQueue ? MathF.Ceiling(s.Queue) * Cfg.QueueSec : 0 };
            if (m.Mini == MiniKind.Seq)
            {
                mi.Seq = new int[m.Id == "ck" ? 5 : 6];
                for (int k = 0; k < mi.Seq.Length; k++) mi.Seq[k] = rng.Next(4);
            }
            Mini = mi;
            Emit("tick");
        }

        /// <summary>A key press while the hand-operation window is open (see the Key constants).</summary>
        public void MiniKey(int key)
        {
            var mi = Mini;
            if (mi == null) return;
            if (key == KeyLeave) { Mini = null; ShowToast("자리에서 나왔습니다"); return; }
            if (mi.Queueing) return;
            var m = mi.M;
            if (m.Mini == MiniKind.Seq && key <= KeyDown)
            {
                if (key == mi.Seq[mi.Index]) { mi.Index++; Emit("ok"); if (mi.Index >= mi.Seq.Length) FinishMini(); }
                else { mi.Index = 0; mi.Err = 0.3f; Emit("bad"); }
            }
            else if (m.Mini == MiniKind.Timing && key == KeySpace)
            {
                if (MathF.Abs(TimingPos() - 0.5f) < 0.13f) { mi.Hits++; Emit("ok"); if (mi.Hits >= (m.Need == Need.Both ? 1 : 2)) FinishMini(); }
                else { mi.Err = 0.3f; Emit("bad"); }
            }
            else if (m.Mini == MiniKind.Mash && key == KeySpace)
            {
                mi.Taps++; Emit("tick");
                if (mi.Taps >= TapsNeeded) FinishMini();
            }
        }

        void FinishMini() { var mi = Mini; Mini = null; Complete(mi.M, 0); }

        bool CanStand(Traveller p, float x, float z)
        {
            float r = Cfg.BodyRadius;
            int cx = Port.CellOf(p.X), cz = Port.CellOf(p.Z);
            for (int k = 0; k < 4; k++)
            {
                int sx = Port.CellOf(x + (k % 2 == 0 ? -r : r)), sz = Port.CellOf(z + (k < 2 ? -r : r));
                if (!Port.Allowed(sx, sz, p.PastSecurity)) return false;
                if ((sx != cx || sz != cz) && !Port.Linked(cx, cz, sx, sz)) return false;
            }
            return true;
        }

        /// <summary>Moves the person. dirX/dirZ is the wanted direction in world space, any length.</summary>
        public void MovePerson(float dirX, float dirZ, bool sprint, float dt)
        {
            var p = P[0];
            if (Finished || Auto || p.Boarded || Mini != null) { p.Moving = false; return; }
            float len = Dist(dirX, dirZ);
            p.Moving = len > 0.01f;
            bool run = sprint && p.Moving && p.Stamina > 0;
            if (run) p.Stamina = Math.Max(0, p.Stamina - Cfg.StaminaDrain * dt);
            else p.Stamina = Math.Min(100, p.Stamina + (p.Moving ? Cfg.StaminaWalk : Cfg.StaminaRest) * dt);
            if (!p.Moving) return;
            float sp = Cfg.Speed * (run ? Cfg.Sprint : 1) * BoostAt(p) * dt;
            float nx = p.X + dirX / len * sp, nz = p.Z + dirZ / len * sp;
            if (CanStand(p, nx, nz)) { p.X = nx; p.Z = nz; }
            else if (CanStand(p, nx, p.Z)) p.X = nx;
            else if (CanStand(p, p.X, nz)) p.Z = nz;
            p.Face = MathF.Atan2(dirX, dirZ);
        }

        float BoostAt(Traveller p)
        {
            var c = Port.At(Port.CellOf(p.X), Port.CellOf(p.Z));
            return c != null && c.T.Fixed == "walkway" ? Cfg.WalkwayBoost : 1f;
        }

        bool WalkTo(Traveller p, Spot s, float offX, float dt)
        {
            int cx = Port.CellOf(p.X), cz = Port.CellOf(p.Z);
            if (p.PathTo != s || p.Path == null)
            {
                p.Path = Port.Path(cx, cz, s.CellX, s.CellZ, p.PastSecurity) ?? new List<int[]>();
                p.PathTo = s;
            }
            float tx, tz;
            if (p.Path.Count > 0) { tx = Port.Mid(p.Path[0][0]); tz = Port.Mid(p.Path[0][1]); }
            else { tx = s.X + offX; tz = s.Z - (s.Kind == "gate" || s.Kind == "photo" ? 0 : 1.2f); }
            float dx = tx - p.X, dz = tz - p.Z, d = Dist(dx, dz);
            if (d < 0.4f)
            {
                if (p.Path.Count > 0) { p.Path.RemoveAt(0); return false; }
                p.Moving = false;
                return true;
            }
            float step = Math.Min(d, Cfg.BotSpeed * BoostAt(p) * dt);
            p.X += dx / d * step; p.Z += dz / d * step;
            p.Face = MathF.Atan2(dx, dz); p.Moving = true;
            return false;
        }

        void RunBot(int i, float dt)
        {
            var p = P[i];
            if (p.Boarded) return;
            if (p.Work != null)
            {
                p.Moving = false;
                if (p.Work.Done) { p.Work = null; return; }
                p.WorkT -= dt;
                if (p.WorkT <= 0)
                {
                    var m = p.Work; p.Work = null;
                    Complete(m, i);
                    if (m.Need == Need.Shared && m.Landside) Speak(i, m.Label + " 끝! 전광판 앞에서 사진 찍자");
                    if (m.Id == "sec") Speak(i, "먼저 들어간다!");
                }
                return;
            }
            Mission mission; Spot s;
            Plan(i, true, out mission, out s);
            if (s == null) return;
            float off = mission != null && mission.Need == Need.Both ? (i - (P.Count - 1) / 2f) * 1.3f : 0;
            bool at = WalkTo(p, s, off, dt);
            if (mission == null)
            {
                if (at && Leftover(p).Count == 0) { p.Boarded = true; Emit("board"); }
                return;
            }
            if (!at) return;
            if (mission.Need == Need.Both)
            {
                if (AllAt(s)) { if (Auto) { mission.Prog += dt; if (mission.Prog > 2) Complete(mission, i); } }
                else if (i == 1 && p.Say == null && !P[0].PastSecurity) Speak(i, "인증샷 찍자! 전광판 앞으로 와");
                return;
            }
            if (mission.Mini == MiniKind.Wait) { mission.Prog += dt; if (mission.Prog >= mission.Dur) Complete(mission, i); return; }
            p.Work = mission;
            p.WorkT = (s.HasQueue ? MathF.Ceiling(s.Queue) * Cfg.QueueSec : 0) + mission.Dur;
        }

        /// <summary>Advances the round by dt seconds.</summary>
        public void Step(float dt)
        {
            if (Finished) return;
            T += dt; Left -= dt;
            foreach (var s in Port.Spots) if (s.HasQueue) s.Queue = Math.Max(0, s.Queue - dt / Cfg.QueueSec);
            arrive -= dt;
            if (arrive <= 0)
            {
                arrive = 0.4f + (float)rng.NextDouble() * 0.75f;
                var lines = Port.Spots.FindAll(s => s.HasQueue);
                var q = lines[rng.Next(lines.Count)];
                if (q.Queue < 7) q.Queue += 1;
            }

            var me = P[0];
            if (Auto) RunBot(0, dt);
            else if (!me.Boarded)
            {
                if (Mini != null)
                {
                    if (Mini.Err > 0) Mini.Err -= dt;
                    if (Mini.Queueing) { Mini.Wait -= dt; if (Mini.Wait <= 0) { Mini.Queueing = false; Emit("ok"); } }
                }
                else
                {
                    var s = NearSpot(me);
                    foreach (var m in me.Todo)
                    {
                        if (m.Done || m.Mini != MiniKind.Wait) continue;
                        // waiting jobs only count while standing still at the place; walking off starts over
                        if (s != null && s.Kind == m.Kind && !me.Moving) { m.Prog += dt; if (m.Prog >= m.Dur) Complete(m, 0); }
                        else if (s == null || s.Kind != m.Kind) m.Prog = 0;
                    }
                    if (s != null && s.Gate == Gate && Leftover(me).Count == 0) { me.Boarded = true; Emit("board"); }
                }
            }
            for (int i = 1; i < P.Count; i++) RunBot(i, dt);

            if (!GateChanged && Left < Cfg.TimeLimit * (1 - Cfg.GateChangeAt))
            {
                GateChanged = true;
                int old = Gate;
                Gate = (old + 1 + rng.Next(2)) % 3;
                Banner = "탑승구 변경  A" + (old + 1) + " → A" + (Gate + 1); BannerT = 5;
                foreach (var p in P) p.PathTo = null;
                Emit("announce");
            }
            if (!FinalCalled && Left < Cfg.FinalCall)
            {
                FinalCalled = true;
                Banner = "마지막 탑승 안내! CG 507편 승객은 지금 A" + (Gate + 1) + "로"; BannerT = 5;
                Emit("announce");
            }
            foreach (var p in P) if (p.Say != null) { p.SayT -= dt; if (p.SayT <= 0) p.Say = null; }
            if (ToastT > 0) ToastT -= dt;
            if (BannerT > 0) BannerT -= dt;

            if (P.TrueForAll(p => p.Boarded)) { Finished = true; Won = true; Mini = null; }
            else if (Left <= 0) { Finished = true; Won = false; Mini = null; }
        }

        /// <summary>1 to 3 stars for a win, by seconds left.</summary>
        public int Stars() { return !Won ? 0 : Left >= 60 ? 3 : Left >= 25 ? 2 : 1; }

        /// <summary>Cells from the person to a spot, for the floor guide line. May be empty.</summary>
        public List<int[]> GuidePath(Spot target)
        {
            if (target == null) return new List<int[]>();
            var me = P[0];
            return Port.Path(Port.CellOf(me.X), Port.CellOf(me.Z), target.CellX, target.CellZ, me.PastSecurity) ?? new List<int[]>();
        }
    }
}
