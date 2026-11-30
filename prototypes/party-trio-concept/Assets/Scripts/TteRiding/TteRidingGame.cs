// PROTOTYPE - NOT FOR PRODUCTION
// Question: do the three party-game concepts hold up in 3D with primitive-only art? Date: 2026-11-29
using System.Collections.Generic;
using UnityEngine;
using PartyTrio.Core;

namespace PartyTrio.TteRiding
{
    /// <summary>
    /// 떼라이딩: draws RideSim as a 3D night road with a chase camera.
    /// Riders are fixed seated shapes; cranks, lean and wheels are turned in code.
    /// </summary>
    public class TteRidingGame : MiniGame
    {
        enum Phase { Setup, Play, End }

        const float Fwd = 1f / 3f;      // road units to metres along the road
        const float Side = 1f / 20f;    // lateral units to metres
        const float Curve = 1f / 8f;    // how strongly the road centre line bends on screen
        const float SlopeGrade = 0.07f;      // metres of height per metre on a slope
        const float FixedDt = 1f / 60f;

        static readonly string[] RoleName = { "조향", "동력", "정비" };
        static readonly string[] RoleHex = { "#ff5d73", "#ffc145", "#4de0c1" };
        static readonly string[] RiderModels = { "rider", "rider_b", "rider_c" };
        static readonly string[] CarModels = { "car", "car_suv", "car_taxi", "car_hatch", "car_van" };
        static readonly string[] TreeModels = { "tree", "tree_pine", "tree_fat" };
        static readonly string[] RoleDesc =
        {
            "← → 핸들. 브레이크가 없어서 미리 피해야 합니다. 차를 피하고 길 안쪽을 지킵니다.",
            "박자에 맞춰 Space. 맞을수록 빨라집니다. 속도를 줄이려면 페달을 쉬어야 합니다.",
            "↑ ↓ 기어. 오르막 1단, 평지 2단, 내리막 3단. 체인이 빠지면 Space 연타.",
        };

        Phase phase = Phase.Setup;
        int role;
        bool paused;
        RideSim sim;
        float acc, wheelSpin, shake;
        float[] heights;
        Transform bike, trail;
        bool wheelModel;
        static readonly string[] CarHex = { "#e9e2d0", "#ffc145", "#78c8ff", "#ff8fa3", "#7dff9b" };
        readonly List<Transform> cranks = new List<Transform>();
        readonly List<Transform> wheels = new List<Transform>();
        readonly List<GameObject> marks = new List<GameObject>();
        readonly List<Transform> carT = new List<Transform>();
        Vector3 camPos;

        void Start()
        {
            Cam.fieldOfView = 62f;
            // dusk: low warm sun from behind-left, purple sky, fog that fades the far street into the horizon
            Sun.color = new Color(1f, 0.72f, 0.55f);
            Sun.intensity = 0.95f;
            Sun.transform.rotation = Quaternion.Euler(30, 28, 0);
            Look.Sky(Cam, Sun, Prim.Hex("#5b4bb0"), Prim.Hex("#3a2f66"), Prim.Hex("#141627"), 50f, 240f);
            // the dusk ambient alone left the riders' shadow side nearly black; lift the side and ground light
            RenderSettings.ambientEquatorColor = new Color(0.42f, 0.38f, 0.60f);
            RenderSettings.ambientGroundColor = new Color(0.22f, 0.20f, 0.32f);
        }

        /// <summary>World position of a point on the road: s along it, d sideways.</summary>
        Vector3 Pos(float s, float d)
        {
            float fi = Mathf.Clamp(s, 0, sim.Cfg.Length + 200) / 12f;
            int i = Mathf.Min((int)fi, heights.Length - 2);
            float y = Mathf.Lerp(heights[i], heights[i + 1], fi - i);
            return new Vector3(RideSim.RoadX(s) * Curve + d * Side, y, s * Fwd);
        }

        void Begin()
        {
            ClearWorld();
            cranks.Clear(); wheels.Clear(); marks.Clear(); carT.Clear();
            sim = new RideSim(new RideConfig(), role, Random.Range(1, 99999));
            sim.OnEvent = OnSimEvent;
            int n = (int)((sim.Cfg.Length + 240) / 12f) + 2;
            heights = new float[n];
            for (int i = 1; i < n; i++) heights[i] = heights[i - 1] + sim.SlopeAt((i - 1) * 12f) * SlopeGrade * 12f * Fwd;
            BuildWorld();
            acc = 0; paused = false;
            camPos = Pos(0, 0) + new Vector3(0, 5, -10);
            phase = Phase.Play;
        }

        void OnSimEvent(string e)
        {
            if (e == "crash") { shake = 0.7f; Sfx.Beep(90, 0.4f, 0.45f); }
            else if (e == "beat-good") Sfx.Beep(880, 0.07f, 0.2f);
            else if (e == "beat-bad") Sfx.Beep(180, 0.1f, 0.2f);
            else if (e == "gear") Sfx.Beep(520, 0.04f, 0.15f);
            else if (e == "chain") Sfx.Beep(140, 0.25f, 0.3f);
            else if (e == "boost") Sfx.Beep(1320, 0.2f, 0.25f);
            else if (e == "fixed") Sfx.Beep(990, 0.12f, 0.25f);
        }

        void BuildWorld()
        {
            var root = transform;
            var cfg = sim.Cfg;
            float hw = cfg.HalfWidth;
            var rng = new System.Random(5);
            int idx = 0;
            for (float s = -24; s < cfg.Length + 200; s += 12, idx++)
            {
                Vector3 a = Pos(s, 0), b = Pos(s + 12, 0);
                int slope = s < 0 || s >= cfg.Length ? 0 : sim.SlopeAt(s);
                Color rc = slope > 0 ? Prim.Hex("#33202e") : slope < 0 ? Prim.Hex("#1c2748") : Prim.Hex("#1a1f33");
                var seg = Look.Skin(Prim.Box(root, "road", Vector3.zero, Vector3.one, rc), rc, Look.Asphalt, 5, 6).transform;
                Prim.Stretch(seg, a + Vector3.down * 0.1f, b + Vector3.down * 0.1f, 1f);
                seg.localScale = new Vector3(hw * 2 * Side, 0.2f, seg.localScale.z + 0.05f);
                Prim.Stretch(Prim.Box(root, "edgeL", Vector3.zero, Vector3.one, Prim.Hex("#ff5db1"), 2f).transform, Pos(s, -hw) + Vector3.up * 0.1f, Pos(s + 12, -hw) + Vector3.up * 0.1f, 0.18f);
                Prim.Stretch(Prim.Box(root, "edgeR", Vector3.zero, Vector3.one, Prim.Hex("#39d5ff"), 2f).transform, Pos(s, hw) + Vector3.up * 0.1f, Pos(s + 12, hw) + Vector3.up * 0.1f, 0.18f);
                if (idx % 2 == 0)
                    Prim.Stretch(Prim.Box(root, "dash", Vector3.zero, Vector3.one, new Color(0.8f, 0.8f, 0.85f), 0.4f).transform, a + Vector3.up * 0.02f, Vector3.Lerp(a, b, 0.5f) + Vector3.up * 0.02f, 0.12f);
                if (slope != 0 && idx % 3 == 0)
                {
                    // chevrons on the road: red points uphill, blue points downhill
                    Color cc = slope > 0 ? Prim.Hex("#ff5d73") : Prim.Hex("#7aa2ff");
                    Vector3 tip = Pos(s + (slope > 0 ? 9 : 3), 0) + Vector3.up * 0.03f;
                    Prim.Stretch(Prim.Box(root, "chev", Vector3.zero, Vector3.one, cc, 1f).transform, Pos(s + 6, -26) + Vector3.up * 0.03f, tip, 0.14f);
                    Prim.Stretch(Prim.Box(root, "chev", Vector3.zero, Vector3.one, cc, 1f).transform, Pos(s + 6, 26) + Vector3.up * 0.03f, tip, 0.14f);
                }
                if (idx % 3 == 0)
                    for (int side = -1; side <= 1; side += 2)
                    {
                        float h = 7 + (float)rng.NextDouble() * 20, w = 6 + (float)rng.NextDouble() * 5;
                        float d = side * (hw + 150 + (float)rng.NextDouble() * 110);
                        Vector3 p = Pos(s, d);
                        var bm = Models.Spawn(root, idx % 2 == 0 ? "building_a" : "building_b", new Vector3(p.x, p.y - 4, p.z), Color.white, side > 0 ? 0f : 180f);
                        if (bm != null) { bm.transform.localScale = new Vector3(w, h + 4, 9); continue; }
                        Prim.Box(root, "bldg", new Vector3(p.x, p.y + h / 2 - 2, p.z), new Vector3(w, h + 4, 9), Prim.Hex("#121627"));
                        Color wc = rng.NextDouble() > 0.5 ? Prim.Hex("#ffcd78") : Prim.Hex("#78c8ff");
                        Prim.Box(root, "lit", new Vector3(p.x - side * (w / 2 + 0.03f), p.y + h * (0.3f + 0.5f * (float)rng.NextDouble()), p.z), new Vector3(0.06f, 1.4f, 5.5f), wc, 1f);
                    }
            }
            // pavements, street lamps and trees along both kerbs (lamps and trees are skipped when the models are missing)
            idx = 0;
            Color pave = Prim.Hex("#3b4163");
            for (float s = -24; s < cfg.Length + 200; s += 12, idx++)
                for (int side = -1; side <= 1; side += 2)
                {
                    var walk = Look.Skin(Prim.Box(root, "pavement", Vector3.zero, Vector3.one, pave), pave, Look.Tiles, 1, 2).transform;
                    Prim.Stretch(walk, Pos(s, side * (hw + 62)) + Vector3.up * 0.02f, Pos(s + 12, side * (hw + 62)) + Vector3.up * 0.02f, 1f);
                    walk.localScale = new Vector3(6f, 0.3f, walk.localScale.z + 0.05f);
                    if (s < 0 || s > cfg.Length + 100) continue;
                    Quaternion along = Quaternion.LookRotation(Pos(s + 6, 0) - Pos(s - 6, 0));
                    if (idx % 4 == (side > 0 ? 0 : 2))
                    {
                        var lamp = Models.Spawn(root, "lamp", Pos(s, side * (hw + 25)), Color.white);
                        if (lamp != null) lamp.transform.rotation = along * Quaternion.Euler(0, side > 0 ? 180 : 0, 0);
                    }
                    else if (idx % 4 == (side > 0 ? 2 : 0))
                        Models.Spawn(root, TreeModels[idx % TreeModels.Length], Pos(s, side * (hw + 60)), Color.white, idx * 47f);
                }
            // finish line
            for (int i = 0; i < 10; i++)
                Prim.Box(root, "finish", Pos(cfg.Length, (i - 4.5f) * hw * 0.2f) + Vector3.up * 0.04f, new Vector3(hw * 0.2f * Side, 0.05f, 1.2f), i % 2 == 0 ? Color.white : Prim.Hex("#222222"), i % 2 == 0 ? 0.8f : 0f);
            var gateL = Pos(cfg.Length, -hw); var gateR = Pos(cfg.Length, hw);
            Prim.Box(root, "gateL", gateL + Vector3.up * 3, new Vector3(0.4f, 6, 0.4f), Hud.Good, 1.5f);
            Prim.Box(root, "gateR", gateR + Vector3.up * 3, new Vector3(0.4f, 6, 0.4f), Hud.Good, 1.5f);
            Prim.Box(root, "gateTop", (gateL + gateR) / 2 + Vector3.up * 6, new Vector3(hw * 2 * Side + 0.4f, 0.5f, 0.4f), Hud.Good, 1.5f);

            foreach (var c in sim.Cars)
            {
                var t = new GameObject("car").transform;
                t.SetParent(root, false);
                carT.Add(t);
                if (Models.Spawn(t, CarModels[carT.Count % CarModels.Length], Vector3.zero, Prim.Hex(CarHex[carT.Count % CarHex.Length])) != null) continue;
                Prim.Box(t, "body", new Vector3(0, 0.6f, 0), new Vector3(1.9f, 0.9f, 4.2f), Prim.Hex("#e9e2d0"));
                Prim.Box(t, "cabin", new Vector3(0, 1.3f, 0.2f), new Vector3(1.6f, 0.7f, 2.0f), Prim.Hex("#2a3350"));
                Prim.Box(t, "tailL", new Vector3(-0.6f, 0.7f, -2.11f), new Vector3(0.45f, 0.2f, 0.05f), Prim.Hex("#ff5d73"), 2.5f);
                Prim.Box(t, "tailR", new Vector3(0.6f, 0.7f, -2.11f), new Vector3(0.45f, 0.2f, 0.05f), Prim.Hex("#ff5d73"), 2.5f);
            }

            bike = new GameObject("bike").transform;
            bike.SetParent(root, false);
            // modelled bike, wheels and riders when the models are there; the old primitive bike otherwise
            bool bikeModel = Models.Spawn(bike, "bike3", Vector3.zero, Color.white) != null;
            wheelModel = Models.Has("wheel");
            if (!bikeModel) Prim.Box(bike, "frame", new Vector3(0, 0.75f, 0), new Vector3(0.12f, 0.12f, 4.3f), Prim.Hex("#cfd3e6"));
            for (int i = 0; i < 2; i++)
            {
                Vector3 wp = new Vector3(0, 0.38f, i == 0 ? 2.2f : -2.2f);
                if (wheelModel) { wheels.Add(Models.Spawn(bike, "wheel", wp, Color.white).transform); continue; }
                var wh = Prim.Cyl(bike, "wheel", wp, 0.76f, 0.08f, Prim.Hex("#55597a")).transform;
                wh.localRotation = Quaternion.Euler(0, 0, 90);
                Prim.Box(wh, "spoke", Vector3.zero, new Vector3(0.9f, 1.1f, 0.08f), Prim.Hex("#cfd3e6"));
                wheels.Add(wh);
            }
            if (!bikeModel) Prim.Box(bike, "bar", new Vector3(0, 1.25f, 1.75f), new Vector3(0.9f, 0.08f, 0.08f), Prim.Hex("#cfd3e6"));
            for (int i = 0; i < 3; i++)
            {
                float z = 1.15f - i * 1.15f;
                Color c = Prim.Hex(RoleHex[i]);
                bool riderModel = bikeModel && Models.Spawn(bike, RiderModels[i], new Vector3(0, 1.03f, z - 0.1f), c, 0f, 0.3f) != null;
                if (!riderModel)
                {
                    var body = Prim.Capsule(bike, "rider" + i, new Vector3(0, 1.5f, z), 0.5f, 1.0f, c, 0.35f).transform;
                    body.localRotation = Quaternion.Euler(18, 0, 0);
                    Prim.Ball(bike, "head", new Vector3(0, 2.15f, z + 0.2f), 0.38f, Prim.Hex("#f1d2b6"));
                }
                var cr = new GameObject("crank").transform;
                cr.SetParent(bike, false);
                cr.localPosition = bikeModel ? new Vector3(0, 0.55f, z + 0.25f) : new Vector3(0, 0.6f, z);
                Prim.Box(cr, "arm", Vector3.zero, new Vector3(0.5f, 0.06f, 0.36f), Prim.Hex("#9aa0b8"));
                Prim.Box(cr, "pedalL", new Vector3(-0.3f, 0, 0.18f), new Vector3(0.22f, 0.05f, 0.14f), c, 0.6f);
                Prim.Box(cr, "pedalR", new Vector3(0.3f, 0, -0.18f), new Vector3(0.22f, 0.05f, 0.14f), c, 0.6f);
                cranks.Add(cr);
                marks.Add(Prim.Ball(bike, "me", new Vector3(0, riderModel ? 2.4f : 2.75f, z + 0.2f), 0.22f, Color.white, 2.5f));
            }
            trail = Prim.Box(bike, "trail", new Vector3(0, 0.6f, -5.5f), new Vector3(0.25f, 0.25f, 6f), Prim.Hex("#7df9ff"), 3f).transform;
        }

        void Update()
        {
            if (phase == Phase.Setup)
            {
                if (Keys.Down(KeyCode.Alpha1)) role = 0;
                if (Keys.Down(KeyCode.Alpha2)) role = 1;
                if (Keys.Down(KeyCode.Alpha3)) role = 2;
                if (Keys.Down(KeyCode.Return) || Keys.Down(KeyCode.Space)) Begin();
                return;
            }
            if (Keys.Down(KeyCode.R)) { Begin(); return; }
            if (phase == Phase.Play)
            {
                if (Keys.Down(KeyCode.P)) paused = !paused;
                for (int i = 0; i < 3; i++)
                    if (Keys.Down(KeyCode.Alpha1 + i)) { role = i; sim.SwitchRole(i); }
                if (!paused)
                {
                    if (sim.Role == RideSim.Power && Keys.Down(KeyCode.Space)) sim.Pedal();
                    if (sim.Role == RideSim.Mech)
                    {
                        if (Keys.Down(KeyCode.UpArrow) || Keys.Down(KeyCode.W)) sim.Shift(1);
                        if (Keys.Down(KeyCode.DownArrow) || Keys.Down(KeyCode.S)) sim.Shift(-1);
                        if (Keys.Down(KeyCode.Space)) sim.MashChain();
                    }
                    sim.SteerInput = Mathf.Clamp(Keys.Axis(KeyCode.LeftArrow, KeyCode.RightArrow) + Keys.Axis(KeyCode.A, KeyCode.D), -1, 1);
                    acc += Mathf.Min(0.05f, Time.deltaTime);
                    while (acc >= FixedDt && !sim.Finished) { sim.Step(FixedDt); acc -= FixedDt; }
                    if (sim.Finished)
                    {
                        phase = Phase.End;
                        Sfx.Beep(sim.Won ? 1040 : 140, 0.5f, 0.4f);
                        if (sim.Won)
                        {
                            float best = PlayerPrefs.GetFloat("tte_best", 0);
                            if (best <= 0 || sim.T < best) PlayerPrefs.SetFloat("tte_best", sim.T);
                        }
                    }
                }
            }
            Draw();
        }

        void Draw()
        {
            for (int i = 0; i < carT.Count; i++)
            {
                var c = sim.Cars[i];
                carT[i].position = Pos(c.S, c.D);
                carT[i].rotation = Quaternion.LookRotation(Pos(c.S + 6, c.D) - Pos(c.S - 6, c.D)) * (c.Hit ? Quaternion.Euler(0, 35, 8) : Quaternion.identity);
            }
            Vector3 p = Pos(sim.S, sim.D), ahead = Pos(sim.S + 9, sim.D + sim.SteerNow * 6);
            Vector3 fwd = (ahead - p).normalized;
            float roll = sim.Crash > 0 ? Mathf.Sin(sim.Crash * 9) * 35 : -sim.SteerNow * 10;
            bike.position = p;
            bike.rotation = Quaternion.LookRotation(fwd) * Quaternion.Euler(0, 0, roll);
            float dt = paused || phase != Phase.Play ? 0 : Time.deltaTime;
            wheelSpin += sim.Speed * Fwd / 0.38f * Mathf.Rad2Deg * dt;
            foreach (var w in wheels) w.localRotation = Quaternion.Euler(wheelSpin, 0, wheelModel ? 0 : 90);
            // cranks turn with the pedal beat, and stop when the chain is off
            float crank = sim.ChainOn ? sim.BeatT / sim.BeatPeriod() * 360f : 0;
            foreach (var c in cranks) c.localRotation = Quaternion.Euler(crank, 0, 0);
            for (int i = 0; i < 3; i++) marks[i].SetActive(i == sim.Role);
            trail.gameObject.SetActive(sim.Boost);

            if (shake > 0) shake = Mathf.Max(0, shake - Time.deltaTime * 2);
            Vector3 flat = Pos(sim.S + 6, sim.D) - Pos(sim.S - 6, sim.D);
            flat.y = 0; flat.Normalize();
            Vector3 want = p - flat * 9.5f + Vector3.up * 5f;
            camPos = Vector3.Lerp(camPos, want, 1 - Mathf.Exp(-Time.deltaTime * 6));
            Cam.transform.position = camPos + Random.insideUnitSphere * shake;
            Cam.transform.rotation = Quaternion.LookRotation(p + flat * 9 + Vector3.up * 1.2f - camPos);
        }

        static Color Light(float v) { return v > 0.66f ? Hud.Good : v > 0.33f ? Hud.Warn : Hud.Bad; }

        static string Grade(float v) { return v > 0.85f ? "S" : v > 0.7f ? "A" : v > 0.5f ? "B" : "C"; }

        public override void DrawHud()
        {
            if (phase == Phase.Setup) { DrawSetup(); return; }
            float w = Hud.W;
            var cfg = sim.Cfg;
            Color dark = new Color(0.14f, 0.16f, 0.27f);
            // top: distance, time, bike health
            Hud.Card(10, 6, w - 20, 92, Hud.Panel);
            Hud.Bar(24, 16, w - 424, 10, sim.S / cfg.Length, dark, Hud.Warn);
            Hud.Text("남은 거리 " + Mathf.Max(0, Mathf.CeilToInt((cfg.Length - sim.S) * Fwd / 10) * 10) + "m", w - 390, 8, 150, 24, 15, Hud.Dim);
            float left = Mathf.Max(0, cfg.TimeLimit - sim.T);
            Hud.Text("남은 시간", w - 240, 8, 70, 24, 13, Hud.Dim);
            Hud.Text(Hud.Clock(left), w - 170, 2, 70, 34, 24, left < 25 ? Hud.Bad : Hud.Ink, TextAnchor.MiddleLeft, true);
            for (int i = 0; i < cfg.Hp; i++) Hud.Rect(w - 95 + i * 17, 14, 12, 12, i < sim.Hp ? Hud.Bad : dark);
            float[] st = sim.Lights();
            float cw = (w - 68) / 3;
            for (int i = 0; i < 3; i++)
            {
                float x = 24 + i * (cw + 10);
                bool me = i == sim.Role;
                Hud.Card(x, 42, cw, 48, me ? new Color(0.14f, 0.18f, 0.33f) : new Color(0.08f, 0.1f, 0.18f), false);
                if (me) Hud.Rect(x + 6, 52, 4, 28, Prim.Hex(RoleHex[i]));
                Hud.Text((i + 1) + " " + RoleName[i], x + 16, 46, 120, 24, 17, Prim.Hex(RoleHex[i]), TextAnchor.MiddleLeft, true);
                Hud.Text(me ? "나" : "컴퓨터", x + 16, 68, 100, 20, 12, Hud.Dim);
                Hud.Bar(x + 130, 62, cw - 180, 8, Mathf.Max(0.04f, st[i]), dark, Light(st[i]));
                Hud.Rect(x + cw - 34, 58, 16, 16, Light(st[i]));
            }
            // bottom: my seat's panel
            int r = sim.Role;
            Color col = Prim.Hex(RoleHex[r]);
            float y0 = Hud.H - 124;
            Hud.Card(10, y0, w - 20, 100, Hud.Panel);
            Hud.Rect(18, y0 + 14, 5, 72, col);
            int slope = sim.SlopeAt(sim.S), ideal = sim.IdealGear(slope);
            string slopeName = slope > 0 ? "오르막" : slope < 0 ? "내리막" : "평지";
            string todo = "";
            float px = w - 440;
            if (r == RideSim.Steer)
            {
                todo = Mathf.Abs(sim.D) > cfg.HalfWidth ? "길 안쪽으로 돌아가기!" : "← → 로 차를 피하기. 멈출 수 없으니 미리";
                Hud.Rect(px, y0 + 40, 360, 14, dark);
                float k = cfg.HalfWidth / (cfg.HalfWidth + 40);
                Hud.Rect(px + 180 - k * 176, y0 + 36, 2, 22, Prim.Hex("#ff5db1"));
                Hud.Rect(px + 180 + k * 176, y0 + 36, 2, 22, Prim.Hex("#39d5ff"));
                Hud.Rect(px + 180 + Mathf.Clamp(sim.D / (cfg.HalfWidth + 40), -1, 1) * 176 - 4, y0 + 34, 8, 26, Hud.Ink);
                Hud.Text("길에서의 위치", px, y0 + 64, 200, 20, 12, Hud.Dim);
            }
            if (r == RideSim.Power)
            {
                todo = "표시가 가운데 올 때 Space";
                Hud.Rect(px, y0 + 36, 360, 22, dark);
                Hud.Rect(px + 180 - 45, y0 + 36, 90, 22, new Color(1f, 0.76f, 0.27f, 0.35f));
                Hud.Rect(px + 180 - 22, y0 + 36, 44, 22, Hud.Warn);
                float mx = px + Mathf.Repeat(sim.BeatPhase() + 0.5f, 1f) * 360;
                Hud.Rect(mx - 3, y0 + 30, 6, 34, Color.white);
                if (sim.BeatFx > 0) Hud.Text(sim.BeatWord, px, y0 + 4, 200, 26, 19, sim.BeatWord == "어긋남" ? Hud.Bad : Hud.Good, TextAnchor.MiddleLeft, true);
                Hud.Text("오르막에서는 박자가 빨라집니다. 굽은 길과 내리막에서는 쉬어서 속도를 줄입니다", px - 120, y0 + 66, 500, 20, 12, Hud.Dim, TextAnchor.MiddleRight);
            }
            if (r == RideSim.Mech)
            {
                todo = !sim.ChainOn ? "체인 빠짐! Space 연타 (" + sim.ChainMash + "/" + cfg.ChainMashNeeded + ")"
                    : sim.Gear == ideal ? "기어 맞음. 다음 경사를 지켜보기" : ideal > sim.Gear ? "↑ 기어 올리기" : "↓ 기어 내리기";
                float nextS = (Mathf.Floor(sim.S / cfg.SlopePiece) + 1) * cfg.SlopePiece;
                int ns = sim.SlopeAt(nextS + 1);
                string nextName = ns > 0 ? "오르막" : ns < 0 ? "내리막" : "평지";
                Hud.Text("지금 " + slopeName + "  ·  " + Mathf.CeilToInt((nextS - sim.S) * Fwd) + "m 앞 " + nextName, px, y0 + 6, 400, 24, 16,
                    slope > 0 ? Hud.Bad : slope < 0 ? Prim.Hex("#7aa2ff") : Hud.Ink, TextAnchor.MiddleLeft, true);
                for (int g = 1; g <= 3; g++)
                {
                    Hud.Card(px + (g - 1) * 70, y0 + 36, 60, 34, g == sim.Gear ? col : dark, false);
                    Hud.Text(g + "단", px + (g - 1) * 70, y0 + 36, 60, 34, 17, g == sim.Gear ? Color.black : Hud.Dim, TextAnchor.MiddleCenter, true);
                }
                Hud.Text("오르막 1단 · 평지 2단 · 내리막 3단", px + 215, y0 + 40, 220, 24, 12, Hud.Dim);
            }
            Hud.Text("내 자리: " + RoleName[r] + "  ·  지금 할 일", 36, y0 + 8, 400, 20, 13, Hud.Dim);
            Hud.Text(todo, 36, y0 + 30, px - 60, 36, 24, Hud.Ink, TextAnchor.MiddleLeft, true);
            Hud.Text("속도 " + Mathf.RoundToInt(sim.Speed * 1.2f) + " km/h   ·   1~3 자리 바꾸기   ·   P 일시정지   ·   R 다시", 36, y0 + 72, 600, 20, 12, Hud.Dim);
            if (sim.MsgT > 0)
            {
                Hud.Rect(w / 2 - 260, 130, 520, 46, Hud.Panel);
                Hud.Text(sim.Msg, w / 2 - 260, 130, 520, 46, 24, Color.white, TextAnchor.MiddleCenter, true);
            }
            if (sim.Boost) Hud.Text("셋이 딱 맞는 중  가속!", 0, 184, w, 30, 19, Prim.Hex("#7df9ff"), TextAnchor.MiddleCenter, true);
            if (paused) Hud.Text("일시정지 (P로 계속)", 0, 320, w, 60, 40, Hud.Ink, TextAnchor.MiddleCenter, true);
            if (phase == Phase.End)
            {
                float[] sc = sim.Scores();
                string[] det =
                {
                    "충돌 " + sim.Crashes + "번, 길 밖 " + sim.OffRoad.ToString("0.0") + "초",
                    "평균 박자 힘 " + Mathf.RoundToInt(sim.PowerSum / Mathf.Max(sim.PowerN, 1) * 100) + "%",
                    "기어 맞춘 시간 " + Mathf.RoundToInt(sim.GearOk / Mathf.Max(sim.GearN, 1) * 100) + "%, 체인 빠진 채 " + sim.ChainOffTime.ToString("0.0") + "초",
                };
                var rows = new List<string> { "자리 · 누가 · 기록 · 성적" };
                for (int i = 0; i < 3; i++) rows.Add(RoleName[i] + " · " + (i == sim.Role ? "나" : "컴퓨터") + " · " + det[i] + " · " + Grade(sc[i]));
                string sub = sim.Won
                    ? "걸린 시간 " + sim.T.ToString("0.0") + "초, 남은 자전거 상태 " + sim.Hp + "/" + cfg.Hp
                    : sim.FailWhy + " (진행 " + Mathf.RoundToInt(sim.S / cfg.Length * 100) + "%)";
                int res = EndPanel(sim.Won ? "도착!" : "도착 실패", sub, rows.ToArray(), sim.Won ? Hud.Good : Hud.Bad);
                if (res == 1) Begin();
                if (res == 2) { ClearWorld(); phase = Phase.Setup; }
            }
        }

        void DrawSetup()
        {
            float w = Hud.W, x = (w - 760) / 2, y = 70;
            Hud.Rect(x, y, 760, 560, Hud.Panel);
            Hud.Rect(x + 16, y, 760 - 32, 5, Hud.Warn);
            Hud.Text("떼라이딩", x, y + 22, 760, 50, 38, Hud.Warn, TextAnchor.MiddleCenter, true);
            Hud.Text("3인용 자전거 한 대로 모임 장소까지 갑니다. 한 자리를 고르면 나머지 두 자리는 컴퓨터가 탑니다. 달리는 중에도 1~3 키로 자리를 바꿀 수 있습니다.",
                x + 40, y + 84, 680, 60, 17, Hud.Ink);
            for (int i = 0; i < 3; i++)
            {
                float ry = y + 160 + i * 96;
                if (role == i) Hud.Rect(x + 36, ry - 4, 688, 88, Prim.Hex(RoleHex[i]));
                Hud.Rect(x + 40, ry, 680, 80, new Color(0.08f, 0.1f, 0.18f));
                Hud.Text((i + 1) + ". " + RoleName[i], x + 60, ry + 4, 200, 30, 22, Prim.Hex(RoleHex[i]), TextAnchor.MiddleLeft, true);
                Hud.Text(RoleDesc[i], x + 60, ry + 34, 540, 46, 14, Hud.Ink);   // two lines must fit inside the 80-high row
                if (Hud.Button(x + 610, ry + 20, 96, 40, role == i ? "선택됨" : "고르기", 15)) role = i;
            }
            if (Hud.Button(x + 230, y + 470, 300, 60, "출발 (Enter)", 24)) Begin();
        }
    }
}
