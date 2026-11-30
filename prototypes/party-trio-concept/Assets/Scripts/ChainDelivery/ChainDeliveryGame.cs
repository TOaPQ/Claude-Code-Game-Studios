// PROTOTYPE - NOT FOR PRODUCTION
// Question: do the three party-game concepts hold up in 3D with primitive-only art? Date: 2026-11-29
using System.Collections.Generic;
using UnityEngine;
using PartyTrio.Core;
using N = System.Numerics;

namespace PartyTrio.ChainDelivery
{
    /// <summary>
    /// 사슬 배달: draws ChainSim with primitives and feeds it keyboard input.
    /// Nothing here is animated by clips; rotors and tilt are set in code.
    /// </summary>
    public class ChainDeliveryGame : MiniGame
    {
        enum Phase { Setup, Play, End }

        static readonly string[] DroneHex = { "#39d5ff", "#ffc145", "#ff5db1", "#7dff9b" };

        Phase phase = Phase.Setup;
        int droneCount = 3;
        bool twoPlayer;
        bool paused;
        ChainSim sim;
        float acc, camH, shake;

        readonly List<Transform> droneT = new List<Transform>();
        readonly List<Transform[]> rotorT = new List<Transform[]>();
        readonly List<GameObject> droneBody = new List<GameObject>();
        readonly List<GameObject> chainGo = new List<GameObject>();
        readonly List<GameObject> hazardGo = new List<GameObject>();
        readonly List<Transform> gusts = new List<Transform>();
        Transform cargoT;
        GameObject cargoBox;

        static Vector3 U(N.Vector3 v) { return new Vector3(v.X, v.Y, v.Z); }

        void Start()
        {
            Cam.fieldOfView = 50f;
            Sun.color = new Color(0.8f, 0.85f, 1f);
            Sun.intensity = 0.9f;
            Look.Sky(Cam, Sun, Prim.Hex("#3a4bb0"), Prim.Hex("#1a1f44"), Prim.Hex("#0c0f1c"), 70f, 320f);
            Sun.transform.rotation = Quaternion.Euler(62, 20, 0);
            Cam.transform.position = new Vector3(0, 14, -40);
            Cam.transform.rotation = Quaternion.Euler(8, 0, 0);
        }

        void Begin()
        {
            ClearWorld();
            droneT.Clear(); rotorT.Clear(); droneBody.Clear(); chainGo.Clear(); hazardGo.Clear(); gusts.Clear();
            sim = new ChainSim(new ChainConfig(), droneCount) { TwoPlayer = twoPlayer };
            sim.OnShock = i =>
            {
                shake = i < 0 ? 0.6f : 0.45f;
                Sfx.Beep(i < 0 ? 90 : 120, 0.3f, 0.4f);
            };
            BuildWorld();
            acc = 0; camH = 8; paused = false;
            phase = Phase.Play;
        }

        void BuildWorld()
        {
            var cfg = sim.Cfg;
            float X = cfg.HalfX, Z = cfg.HalfZ, top = cfg.Goal + 30;
            var root = transform;
            Color wall = Prim.Hex("#10152a");
            Prim.Box(root, "ground", new Vector3(0, -0.5f, 0), new Vector3(X * 2 + 60, 1, Z * 2 + 40), Prim.Hex("#0c0f1c"));
            wall = Prim.Hex("#2a3152");
            Look.Skin(Prim.Box(root, "left", new Vector3(-X - 10, top / 2, 0), new Vector3(20, top, Z * 2), wall), wall, Look.Concrete, 4, top / 6f);
            Look.Skin(Prim.Box(root, "right", new Vector3(X + 10, top / 2, 0), new Vector3(20, top, Z * 2), wall), wall, Look.Concrete, 4, top / 6f);
            Look.Skin(Prim.Box(root, "back", new Vector3(0, top / 2, Z + 5), new Vector3(X * 2 + 40, top, 10), Prim.Hex("#222a4a")), Prim.Hex("#222a4a"), Look.Concrete, 10, top / 6f);
            // lit windows on the back wall and neon edges on the side walls
            var rng = new System.Random(11);
            for (float h = 4; h < top - 4; h += 5.5f)
                for (float x = -X + 2; x < X; x += 4f)
                {
                    double v = rng.NextDouble();
                    if (v < 0.55) continue;
                    Prim.Box(root, "win", new Vector3(x, h, Z - 0.05f), new Vector3(2.2f, 2.6f, 0.1f),
                        v > 0.8 ? Prim.Hex("#ffcd78") : Prim.Hex("#6ec8ff"), 0.9f);
                }
            Prim.Box(root, "neonL", new Vector3(-X, top / 2, -Z), new Vector3(0.25f, top, 0.25f), Prim.Hex("#39d5ff"), 2f);
            Prim.Box(root, "neonR", new Vector3(X, top / 2, -Z), new Vector3(0.25f, top, 0.25f), Prim.Hex("#ff5db1"), 2f);

            // floors: drawn as gratings so the camera can see through them; the opening gets a bright frame
            foreach (var s in sim.Slabs)
            {
                for (float x = -X + 0.75f; x < X; x += 1.5f)
                {
                    bool inHoleX = x > s.HoleX - s.HoleW / 2 && x < s.HoleX + s.HoleW / 2;
                    float z0 = s.HoleZ - s.HoleD / 2, z1 = s.HoleZ + s.HoleD / 2;
                    if (!inHoleX) Beam(x, s.H, -Z, Z);
                    else { if (z0 > -Z + 0.01f) Beam(x, s.H, -Z, z0); if (z1 < Z - 0.01f) Beam(x, s.H, z1, Z); }
                }
                Color fc = Prim.Hex("#7dff9b");
                float y = s.H + 0.6f, hx0 = s.HoleX - s.HoleW / 2, hx1 = s.HoleX + s.HoleW / 2, hz0 = s.HoleZ - s.HoleD / 2, hz1 = s.HoleZ + s.HoleD / 2;
                Prim.Box(root, "frame", new Vector3(hx0, y, s.HoleZ), new Vector3(0.3f, 1.3f, s.HoleD), fc, 0.7f);
                Prim.Box(root, "frame", new Vector3(hx1, y, s.HoleZ), new Vector3(0.3f, 1.3f, s.HoleD), fc, 0.7f);
                Prim.Box(root, "frame", new Vector3(s.HoleX, y, hz0), new Vector3(s.HoleW, 1.3f, 0.3f), fc, 0.7f);
                Prim.Box(root, "frame", new Vector3(s.HoleX, y, hz1), new Vector3(s.HoleW, 1.3f, 0.3f), fc, 0.7f);
            }
            // tall solid blocks (the narrow tube) are the solids that are not part of a floor
            foreach (var b in sim.Solids)
            {
                if (b.Max.Y - b.Min.Y < 3f) continue;
                Vector3 c = U((b.Min + b.Max) * 0.5f), size = U(b.Max - b.Min);
                Prim.Box(root, "tube", c, size, Prim.Hex("#2a3152"));
            }
            foreach (var e in sim.Hazards)
            {
                GameObject go;
                if (e.IsBar)
                {
                    go = Prim.Box(root, "bar", U(e.Center), new Vector3(e.Len * 2, 0.7f, Z * 2), Prim.Hex("#ff3b5c"), 0.8f);
                    Prim.Cyl(root, "hub", U(e.Center), 1.6f, Z * 2, Prim.Hex("#e6e9ff")).transform.rotation = Quaternion.Euler(90, 0, 0);
                }
                else go = Prim.Box(root, "electric", U(e.Center), U(e.Size), Prim.Hex("#ff3b5c"), 0.8f);
                hazardGo.Add(go);
            }
            foreach (var w in sim.Winds)
                for (int i = 0; i < 10; i++)
                {
                    var g = Prim.Box(root, "gust", Vector3.zero, new Vector3(3.5f, 0.12f, 0.12f), Prim.Hex("#a0dcff"), 1.2f).transform;
                    g.position = new Vector3(0, Mathf.Lerp(w.H0 + 1, w.H1 - 1, i / 9f), -Z + 1 + (i * 37 % 10));
                    gusts.Add(g);
                }
            Prim.Box(root, "roof", new Vector3(0, cfg.Goal - 0.5f, Z - 2), new Vector3(X * 2, 1, 4), Prim.Hex("#1c2342"));
            Prim.Box(root, "pad", new Vector3(0, cfg.Goal, 0), new Vector3(X * 2 - 6, 0.25f, 0.5f), Prim.Hex("#7dff9b"), 2.5f);

            cargoT = new GameObject("cargo").transform;
            cargoT.SetParent(root, false);
            float cs = cfg.CargoR * 1.7f;
            cargoBox = Models.Spawn(cargoT, "crate", Vector3.zero, Prim.Hex("#c79a55"));
            if (cargoBox != null) cargoBox.transform.localScale = Vector3.one * cs;
            else
            {
                cargoBox = Prim.Box(cargoT, "crate", Vector3.zero, Vector3.one * cs, Prim.Hex("#c79a55"));
                Prim.Box(cargoT, "band", Vector3.zero, new Vector3(cs * 1.04f, cs * 0.18f, cs * 1.04f), Prim.Hex("#6e4f22"));
            }

            for (int i = 0; i < sim.Drones.Count; i++)
            {
                var t = new GameObject("drone" + i).transform;
                t.SetParent(root, false);
                t.localScale = Vector3.one * 1.7f;   // drawn larger than the sim body: from the side camera the true size was too small to follow
                Color c = Prim.Hex(DroneHex[i]);
                var model = Models.Spawn(t, "drone", Vector3.zero, c, 0f, 0.6f);
                if (model != null) droneBody.Add(model);
                else
                {
                    droneBody.Add(Prim.Box(t, "body", Vector3.zero, new Vector3(1.3f, 0.5f, 1.3f), c, 1.2f));
                    Prim.Box(t, "armA", Vector3.zero, new Vector3(2.6f, 0.12f, 0.18f), Prim.Hex("#c9cee6")).transform.localRotation = Quaternion.Euler(0, 45, 0);
                    Prim.Box(t, "armB", Vector3.zero, new Vector3(2.6f, 0.12f, 0.18f), Prim.Hex("#c9cee6")).transform.localRotation = Quaternion.Euler(0, -45, 0);
                }
                var rs = new Transform[4];
                for (int k = 0; k < 4; k++)
                {
                    float a = (45 + k * 90) * Mathf.Deg2Rad;
                    Vector3 rp = new Vector3(Mathf.Cos(a) * 1.25f, 0.2f, Mathf.Sin(a) * 1.25f);
                    var rotor = Models.Spawn(t, "rotor", rp, Color.white);
                    rs[k] = (rotor != null ? rotor : Prim.Box(t, "rotor", rp, new Vector3(1.1f, 0.04f, 0.14f), Color.white, 0.6f)).transform;
                }
                droneT.Add(t); rotorT.Add(rs);
                chainGo.Add(Prim.Box(root, "chain" + i, Vector3.zero, Vector3.one, Hud.Good, 1f));
            }
        }

        void Beam(float x, float h, float z0, float z1)
        {
            Prim.Box(transform, "beam", new Vector3(x, h + 0.6f, (z0 + z1) / 2), new Vector3(0.5f, 1.2f, z1 - z0), Prim.Hex("#2a3152"));
        }

        void Update()
        {
            if (phase == Phase.Setup)
            {
                if (Keys.Down(KeyCode.Return) || Keys.Down(KeyCode.Space)) Begin();
                return;
            }
            if (Keys.Down(KeyCode.R)) { Begin(); return; }
            if (phase == Phase.Play)
            {
                if (Keys.Down(KeyCode.P)) paused = !paused;
                if (!paused)
                {
                    acc += Mathf.Min(0.05f, Time.deltaTime);
                    while (acc >= sim.Cfg.Step && !sim.Finished)
                    {
                        ReadInput();
                        sim.Step();
                        acc -= sim.Cfg.Step;
                    }
                    if (sim.Finished) Finish();
                }
            }
            Draw();
        }

        void ReadInput()
        {
            var a = sim.Drones[0];
            if (a.Dead <= 0)
            {
                float x = Mathf.Clamp(Keys.Axis(KeyCode.A, KeyCode.D) + Keys.Axis(KeyCode.LeftArrow, KeyCode.RightArrow), -1, 1);
                float z = Mathf.Clamp(Keys.Axis(KeyCode.S, KeyCode.W) + Keys.Axis(KeyCode.DownArrow, KeyCode.UpArrow), -1, 1);
                float y = (Keys.Held(KeyCode.Space) || Keys.Held(KeyCode.E) ? 1 : 0) - (Keys.Held(KeyCode.Q) ? 1 : 0);
                a.Input = new N.Vector3(x, y, z);
            }
            if (twoPlayer && sim.Drones[1].Dead <= 0)
                sim.Drones[1].Input = new N.Vector3(Keys.Axis(KeyCode.J, KeyCode.L), Keys.Axis(KeyCode.U, KeyCode.O), Keys.Axis(KeyCode.K, KeyCode.I));
        }

        void Finish()
        {
            phase = Phase.End;
            Sfx.Beep(sim.Won ? 1040 : 120, 0.5f, 0.4f);
            if (sim.Won)
            {
                string key = "chain_best_" + droneCount;
                float best = PlayerPrefs.GetFloat(key, 0);
                if (best <= 0 || sim.T < best) PlayerPrefs.SetFloat(key, sim.T);
            }
        }

        void Draw()
        {
            var cfg = sim.Cfg;
            float t = sim.T;
            for (int i = 0; i < sim.Hazards.Count; i++)
            {
                var e = sim.Hazards[i];
                var go = hazardGo[i];
                if (e.IsBar) go.transform.rotation = Quaternion.Euler(0, 0, e.Angle(t) * Mathf.Rad2Deg);
                else
                {
                    go.transform.position = U(e.CenterAt(t));
                    bool on = e.On(t);
                    Prim.Paint(go, on ? Prim.Hex("#ff3b5c") : Prim.Hex("#3a1c2a"), on ? 0.8f : 0f);
                }
            }
            for (int i = 0; i < gusts.Count; i++)
            {
                var w = sim.Winds[i / 10];
                float span = cfg.HalfX * 2 - 4;
                float off = Mathf.Repeat(t * w.Fx * 0.5f + i * 6.3f, span);
                var p = gusts[i].position;
                gusts[i].position = new Vector3(-cfg.HalfX + 2 + off, p.y, p.z);
            }
            Vector3 cp = U(sim.Cargo.P);
            cargoT.position = cp;
            bool flash = sim.Cargo.Imm > 0 && Mathf.Sin(t * 30) > 0;
            Models.Tint(cargoBox, flash ? Prim.Hex("#ff8fa3") : Prim.Hex("#c79a55"), flash ? 1.5f : 0f);
            float sum = 0;
            for (int i = 0; i < sim.Drones.Count; i++)
            {
                var d = sim.Drones[i];
                Vector3 p = U(d.P), v = (p - U(d.Prev)) / cfg.Step;
                bool dead = d.Dead > 0;
                droneT[i].position = p;
                droneT[i].rotation = dead
                    ? Quaternion.Euler(Mathf.Sin(t * 5 + i) * 40, 0, Mathf.Cos(t * 4 + i) * 40)
                    : Quaternion.Euler(Mathf.Clamp(v.z * 1.5f, -25, 25), 0, Mathf.Clamp(-v.x * 1.5f, -25, 25));
                Models.Tint(droneBody[i], dead ? Prim.Hex("#555b78") : Prim.Hex(DroneHex[i]), dead ? 0f : 0.6f);
                foreach (var r in rotorT[i]) r.localRotation = Quaternion.Euler(0, dead ? 0 : t * 2400f, 0);
                float dist = (p - cp).magnitude, ten = Mathf.Clamp01((dist / cfg.Link - 0.8f) / 0.2f);
                Prim.Stretch(chainGo[i].transform, p, cp, 0.16f);
                Prim.Paint(chainGo[i], ten > 0.66f ? Hud.Bad : ten > 0.33f ? Hud.Warn : Hud.Good, 1.2f);
                sum += p.y;
            }
            float target = (sum / sim.Drones.Count + cp.y) / 2;
            camH = Mathf.Lerp(camH, target, 1 - Mathf.Exp(-Time.deltaTime * 4));
            if (shake > 0) shake = Mathf.Max(0, shake - Time.deltaTime * 2);
            Vector3 jitter = Random.insideUnitSphere * shake;
            Cam.transform.position = new Vector3(0, camH + 7, -cfg.HalfZ - 34) + jitter;
            Cam.transform.rotation = Quaternion.LookRotation(new Vector3(0, camH, 0) - new Vector3(0, camH + 7, -cfg.HalfZ - 34));
        }

        public override void DrawHud()
        {
            float w = Hud.W;
            if (phase == Phase.Setup) { DrawSetup(); return; }
            var cfg = sim.Cfg;
            // height bar
            float bh = 480, bx = 34, by = 130;
            Hud.Card(bx - 22, by - 34, 58, bh + 68, Hud.Panel);
            Hud.Rect(bx, by, 14, bh, new Color(0.1f, 0.13f, 0.22f));
            float f = Mathf.Clamp01(sim.Cargo.P.Y / cfg.Goal);
            Hud.Rect(bx, by + bh * (1 - f), 14, bh * f, Prim.Hex("#39d5ff"));
            Hud.Rect(bx - 4, by + bh * (1 - Mathf.Clamp01(sim.MaxH / cfg.Goal)), 22, 2, Hud.Dim);
            Hud.Text("옥상", bx - 20, by - 26, 54, 22, 14, Hud.Good, TextAnchor.MiddleCenter, true);
            Hud.Text(Mathf.RoundToInt(sim.Cargo.P.Y) + "m", bx - 20, by + bh + 4, 54, 22, 14, Hud.Ink, TextAnchor.MiddleCenter, true);
            // hint
            float pw = Mathf.Min(820, w - 240), px = (w - pw) / 2;
            Hud.Rect(px, 14, pw, 62, Hud.Panel);
            Hud.Text("지금 할 일", px + 18, 18, 200, 20, 13, Hud.Dim);
            bool anyDead = false;
            foreach (var d in sim.Drones) if (d.Dead > 0) anyDead = true;
            Hud.Text(sim.HintNow(), px + 18, 36, pw - 150, 34, 21, anyDead ? Hud.Bad : Hud.Ink, TextAnchor.MiddleLeft, true);
            Hud.Text("시간", px + pw - 120, 18, 100, 20, 13, Hud.Dim, TextAnchor.MiddleRight);
            Hud.Text(Hud.Clock(sim.T), px + pw - 120, 36, 100, 34, 24, Hud.Ink, TextAnchor.MiddleRight, true);
            Hud.Card(w - 166, 88, 150, 60, Hud.Panel);
            Hud.Text("짐 상태", w - 150, 94, 120, 20, 13, Hud.Dim);
            for (int i = 0; i < cfg.CargoHp; i++)
                Hud.Rect(w - 150 + i * 22, 119, 17, 17, i < sim.CargoHp ? Prim.Hex("#c79a55") : new Color(0.16f, 0.19f, 0.31f));
            for (int i = 0; i < sim.Drones.Count; i++)
            {
                var d = sim.Drones[i];
                string tag = d.Dead > 0 ? "꺼짐 " + d.Dead.ToString("0.0") : i == 0 ? "나" : (i == 1 && twoPlayer) ? "2P" : "컴";
                // each tag sits a little higher than the last, so they stay readable while the drones fly bunched up
                Hud.WorldLabel(Cam, droneT[i].position + Vector3.up * (1.6f + i * 0.9f), tag, 14, d.Dead > 0 ? Hud.Bad : Hud.Ink);
            }
            foreach (var e in sim.Hazards)
                if (!e.IsBar && e.Period > 0 && !e.On(sim.T) && Mathf.Abs(e.Center.Y - camH) < 22)
                    Hud.WorldLabel(Cam, U(e.Center) + Vector3.up * 1.2f, "꺼짐 " + e.OffFor(sim.T).ToString("0.0"), 14, Hud.Dim);
            Hud.WorldLabel(Cam, new Vector3(0, cfg.Goal + 2.5f, 0), "옥상 착륙장", 18, Hud.Good);
            if (sim.PeakDrop > 10)
                Hud.Text("가장 크게 떨어진 높이 " + Mathf.RoundToInt(sim.PeakDrop) + "m", w - 330, Hud.H - 54, 310, 22, 14, Hud.Bad, TextAnchor.MiddleRight);
            if (paused) Hud.Text("일시정지 (P로 계속)", 0, 320, w, 60, 40, Hud.Ink, TextAnchor.MiddleCenter, true);
            if (phase == Phase.End)
            {
                var rows = new List<string> { "드론 · 누가 · 감전된 횟수" };
                for (int i = 0; i < sim.Drones.Count; i++)
                    rows.Add((i + 1) + "번 · " + (i == 0 ? "나" : (i == 1 && twoPlayer) ? "2P" : "컴퓨터") + " · " + sim.Drones[i].Zaps + "번");
                float best = PlayerPrefs.GetFloat("chain_best_" + droneCount, 0);
                string sub = sim.Won
                    ? "걸린 시간 " + sim.T.ToString("0.0") + "초" + (best > 0 ? " (최고 기록 " + best.ToString("0.0") + "초)" : "") + ", 짐 상태 " + sim.CargoHp + "/" + cfg.CargoHp + ", 가장 크게 떨어진 높이 " + Mathf.RoundToInt(sim.PeakDrop) + "m"
                    : "옥상까지 " + Mathf.Max(0, Mathf.RoundToInt(cfg.Goal - sim.Cargo.P.Y)) + "m 남기고 짐이 전기에 " + cfg.CargoHp + "번 닿았습니다.";
                int r = EndPanel(sim.Won ? "배달 완료!" : "짐이 망가졌습니다", sub, rows.ToArray(), sim.Won ? Hud.Good : Hud.Bad);
                if (r == 1) Begin();
                if (r == 2) { ClearWorld(); phase = Phase.Setup; }
            }
        }

        void DrawSetup()
        {
            float w = Hud.W, x = (w - 720) / 2, y = 90;
            Hud.Rect(x, y, 720, 520, Hud.Panel);
            Hud.Rect(x + 16, y, 720 - 32, 5, Prim.Hex("#7dff9b"));   // inset: a full-width bar pokes out past the rounded corners
            Hud.Text("사슬 배달", x, y + 24, 720, 50, 38, Prim.Hex("#7dff9b"), TextAnchor.MiddleCenter, true);
            Hud.Text("드론들이 무거운 짐 하나에 사슬로 묶여 있습니다. 다 같이 위로 당겨야 짐이 뜨고, 전기에 닿은 드론은 잠깐 꺼져서 짐과 함께 매달립니다. 짐이 전기에 다섯 번 닿으면 실패입니다.",
                x + 40, y + 90, 640, 90, 18, Hud.Ink);
            Hud.Text("드론 수", x + 40, y + 196, 200, 24, 15, Hud.Dim);
            for (int n = 2; n <= 4; n++)
                if (Hud.Toggle(x + 40 + (n - 2) * 110, y + 226, 100, 40, n + "대", droneCount == n)) droneCount = n;
            Hud.Text("두 번째 드론", x + 400, y + 196, 200, 24, 15, Hud.Dim);
            if (Hud.Toggle(x + 400, y + 226, 130, 40, "컴퓨터", !twoPlayer)) twoPlayer = false;
            if (Hud.Toggle(x + 545, y + 226, 130, 40, "둘이 한 키보드", twoPlayer)) twoPlayer = true;
            Hud.Text("나: WASD(또는 방향키) 이동, Space 위로, Q 아래로\n2P: IJKL 이동, O 위로, U 아래로\nP 일시정지, R 다시 시작",
                x + 40, y + 296, 640, 90, 17, Hud.Ink);
            if (Hud.Button(x + 210, y + 420, 300, 60, "출발 (Enter)", 24)) Begin();
        }
    }
}
