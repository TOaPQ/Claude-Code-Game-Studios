// PROTOTYPE - NOT FOR PRODUCTION
// Question: do the three party-game concepts hold up in 3D with primitive-only art? Date: 2026-11-29
using System.Collections.Generic;
using UnityEngine;
using PartyTrio.Core;
using N = System.Numerics;

namespace PartyTrio.ChainDelivery
{
    /// <summary>
    /// 사슬 배달: draws ChainSim (drones roped to a tray, loose cargo on top) and feeds it keyboard input.
    /// Nothing here is animated by clips; rotors and tilt are set in code.
    /// </summary>
    public class ChainDeliveryGame : MiniGame
    {
        enum Phase { Setup, Play, End }

        static readonly string[] DroneHex = { "#39d5ff", "#ffc145", "#ff5db1", "#7dff9b" };

        Phase phase = Phase.Setup;
        int droneCount = 3;
        bool twoPlayer;
        bool stickMode = true;   // 실제 드론식 조작 (스로틀, 요, 피치, 롤)
        bool paused;
        ChainSim sim;
        float acc, camH, camX, shake;
        // drone camera: smoothed place, heading, bank and field of view
        Vector3 camPos;
        float camYaw = 90f, camRoll, camFov = 84f;
        bool camSnap;
        /// <summary>true: onboard drone cam (FPV) on my drone; false: the old chase view behind the formation. V switches.</summary>
        bool fpv = true;
        float fpvTilt = 35f, fpvPitch, fpvRoll;

        readonly List<Transform> droneT = new List<Transform>();
        readonly List<Transform[]> rotorT = new List<Transform[]>();
        readonly List<GameObject> droneBody = new List<GameObject>();
        readonly List<GameObject> chainGo = new List<GameObject>();
        readonly List<GameObject> hazardGo = new List<GameObject>();
        readonly List<Transform> gusts = new List<Transform>();
        Transform cargoT, trayT;
        float tumble;
        GameObject cargoBox;

        static Vector3 U(N.Vector3 v) { return new Vector3(v.X, v.Y, v.Z); }

        void Start()
        {
            Cam.fieldOfView = 84f;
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
            sim = new ChainSim(new ChainConfig(), droneCount) { TwoPlayer = twoPlayer, DroneControls = stickMode };
            sim.OnShock = i =>
            {
                shake = i < 0 ? 0.6f : 0.45f;
                Sfx.Beep(i < 0 ? 90 : 120, 0.3f, 0.4f);
            };
            BuildWorld();
            acc = 0; camH = 10; camX = 0; paused = false;
            camYaw = 90f; camRoll = 0; camFov = 84f; camSnap = true;
            phase = Phase.Play;
        }

        void BuildWorld()
        {
            var cfg = sim.Cfg;
            float Z = cfg.HalfZ, x0 = cfg.MinX - 30, x1 = cfg.Goal + cfg.EndPad + 30, len = x1 - x0, mid = (x0 + x1) / 2;
            var root = transform;
            // the street the cargo is carried along, with a pavement and a skyline behind it
            Color road = Prim.Hex("#22273f"), pave = Prim.Hex("#3b4163");
            Look.Skin(Prim.Box(root, "street", new Vector3(mid, -0.5f, 0), new Vector3(len, 1, Z * 2 + 8), road), road, Look.Asphalt, len / 8f, 3);
            for (float x = x0; x < x1; x += 8f)
                Prim.Box(root, "dash", new Vector3(x, 0.02f, 0), new Vector3(3.5f, 0.04f, 0.25f), new Color(0.8f, 0.8f, 0.85f), 0.3f);
            var rng = new System.Random(11);
            for (int side = -1; side <= 1; side += 2)
            {
                Look.Skin(Prim.Box(root, "pavement", new Vector3(mid, -0.35f, side * (Z + 9)), new Vector3(len, 1, 10), pave), pave, Look.Tiles, len / 8f, 1);
                for (float x = x0; x < x1;)
                {
                    float w = 9 + (float)rng.NextDouble() * 9, h = 26 + (float)rng.NextDouble() * 40;
                    var b = Models.Spawn(root, rng.Next(2) == 0 ? "building_a" : "building_b", new Vector3(x + w / 2, 0, side * (Z + 16 + (float)rng.NextDouble() * 6)), Color.white, side > 0 ? 180f : 0f);
                    if (b != null) b.transform.localScale = new Vector3(w, h, 10);
                    else Prim.Box(root, "skyline", new Vector3(x + w / 2, h / 2, side * (Z + 19)), new Vector3(w, h, 10), Prim.Hex("#161b30"));
                    x += w + 1.5f;
                }
                for (float x = x0 + 6 + (side < 0 ? 11 : 0); x < x1; x += 22f)
                {
                    Models.Spawn(root, "lamp", new Vector3(x, 0, side * (Z + 4.5f)), Color.white, side * 90f);
                    Models.Spawn(root, ((int)x / 22) % 2 == 0 ? "tree" : "tree_fat", new Vector3(x + 11, 0, side * (Z + 6f)), Color.white, x * 7f);
                }
            }

            // solids from the rules: buildings stand on the street, skybridges hang from above
            Color bridge = Prim.Hex("#39426a");
            foreach (var b in sim.Solids)
            {
                Vector3 c = U((b.Min + b.Max) * 0.5f), size = U(b.Max - b.Min);
                if (b.Min.Y <= 0.01f)
                {
                    var m = Models.Spawn(root, size.x > 6 ? "building_a" : "building_b", new Vector3(c.x, 0, c.z), Color.white);
                    if (m != null) m.transform.localScale = size;
                    else Prim.Box(root, "building", c, size, Prim.Hex("#161b30"));
                    Prim.Box(root, "roofEdge", new Vector3(c.x, b.Max.Y + 0.08f, c.z), new Vector3(size.x + 0.3f, 0.16f, size.z + 0.3f), Prim.Hex("#39d5ff"), 0.6f);
                }
                else
                {
                    Look.Skin(Prim.Box(root, "bridge", c, new Vector3(size.x, size.y, size.z + 16), bridge), bridge, Look.Concrete, Mathf.Max(1, size.x / 6f), size.y / 6f);
                    Prim.Box(root, "bridgeEdge", new Vector3(c.x, b.Min.Y - 0.08f, c.z), new Vector3(size.x + 0.3f, 0.16f, size.z + 0.3f), Prim.Hex("#ff5db1"), 0.6f);
                }
            }
            foreach (var g in sim.Gaps)
            {
                Color fc = Prim.Hex("#7dff9b");
                Prim.Box(root, "gapLow", new Vector3(g.X, g.Y0 + 0.2f, 0), new Vector3(2.5f, 0.4f, Z * 2 + 0.4f), fc, 0.7f);
                Prim.Box(root, "gapHigh", new Vector3(g.X, g.Y1 - 0.2f, 0), new Vector3(2.5f, 0.4f, Z * 2 + 0.4f), fc, 0.7f);
            }
            foreach (var e in sim.Hazards)
            {
                GameObject go;
                if (e.IsBar)
                {
                    go = Prim.Box(root, "bar", U(e.Center), new Vector3(e.Len * 2, 0.7f, Z * 2), Prim.Hex("#ff3b5c"), 0.8f);
                    Prim.Cyl(root, "hub", U(e.Center), 1.6f, Z * 2, Prim.Hex("#e6e9ff")).transform.rotation = Quaternion.Euler(90, 0, 0);
                    Prim.Box(root, "mast", new Vector3(e.Center.X, (e.Center.Y + cfg.Top + 6) / 2, Z + 0.6f), new Vector3(0.8f, cfg.Top + 6 - e.Center.Y, 0.8f), Prim.Hex("#55597a"));
                }
                else
                {
                    // seen edge-on a curtain is a sliver, so it is drawn at least 1.1 m thick
                    Vector3 vs = U(e.Size);
                    if (e.MoveAmp <= 0) vs.x = Mathf.Max(vs.x, 1.1f);
                    go = Prim.Box(root, "electric", U(e.Center), vs, Prim.Hex("#ff3b5c"), 0.8f);
                    if (e.MoveAmp <= 0)
                    {
                        for (int k = -1; k <= 1; k += 2)   // emitter posts on both kerbs frame the curtain as a gate
                            Prim.Box(root, "post", new Vector3(e.Center.X, e.Center.Y, k * (Z + 0.3f)), new Vector3(1.6f, e.Size.Y + 1.2f, 0.5f), Prim.Hex("#55597a"));
                        for (int k = -1; k <= 1; k += 2)   // yellow emitter heads mark the gate even while the power is off
                            Prim.Box(root, "emitter", new Vector3(e.Center.X, e.Center.Y + k * (e.Size.Y / 2 + 0.35f), 0), new Vector3(2.2f, 0.7f, Z * 2 + 0.6f), Prim.Hex("#ffd23f"), 0.5f);
                    }
                }
                hazardGo.Add(go);
            }
            foreach (var w in sim.Winds)
                for (int i = 0; i < 10; i++)
                {
                    bool vertical = Mathf.Abs(w.Fy) > Mathf.Abs(w.Fx);
                    var g = Prim.Box(root, "gust", Vector3.zero, vertical ? new Vector3(0.12f, 3.5f, 0.12f) : new Vector3(3.5f, 0.12f, 0.12f), Prim.Hex("#a0dcff"), 0.8f).transform;
                    gusts.Add(g);
                }
            // start pad and the landing roof at the far end
            Prim.Cyl(root, "startPad", new Vector3(0, 0.03f, 0), 9f, 0.06f, Prim.Hex("#39d5ff"), 0.5f);
            float padX = cfg.Goal + 10;
            Prim.Cyl(root, "pad", new Vector3(padX, cfg.RoofH + 0.2f, 0), 10f, 0.1f, Prim.Hex("#7dff9b"), 0.9f);
            Prim.Cyl(root, "padInner", new Vector3(padX, cfg.RoofH + 0.26f, 0), 6f, 0.1f, Prim.Hex("#161b30"));
            Prim.Box(root, "padBeacon", new Vector3(cfg.Goal - 3, cfg.RoofH + 4, Z - 0.5f), new Vector3(0.3f, 8, 0.3f), Prim.Hex("#7dff9b"), 0.9f);

            cargoT = new GameObject("cargo").transform;
            cargoT.SetParent(root, false);
            trayT = new GameObject("tray").transform;
            trayT.SetParent(root, false);
            float tx = cfg.TrayHalfX * 2 + 0.5f, tz = cfg.TrayHalfZ * 2 + 0.5f;
            Prim.Box(trayT, "plate", new Vector3(0, -0.1f, 0), new Vector3(tx, 0.2f, tz), Prim.Hex("#d9dcec"));
            Prim.Box(trayT, "stripe", new Vector3(0, 0.01f, 0), new Vector3(1.7f, 0.02f, 1.7f), Prim.Hex("#7dff9b"), 0.5f);   // where the cargo started
            for (int k = -1; k <= 1; k += 2)   // warning edges: past these the cargo is gone
            {
                Prim.Box(trayT, "edgeX", new Vector3(k * (tx / 2 - 0.12f), 0.01f, 0), new Vector3(0.24f, 0.03f, tz), Prim.Hex("#ff3b5c"), 0.6f);
                Prim.Box(trayT, "edgeZ", new Vector3(0, 0.01f, k * (tz / 2 - 0.12f)), new Vector3(tx, 0.03f, 0.24f), Prim.Hex("#ff3b5c"), 0.6f);
            }
            tumble = 0;
            float cs = cfg.CargoHalf * 2f;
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
                t.localScale = Vector3.one * 1.15f;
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
                if (Keys.Down(KeyCode.V)) { fpv = !fpv; camSnap = true; }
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
            if (stickMode) { ReadSticks(); return; }
            var a = sim.Drones[0];
            if (a.Dead <= 0)
            {
                // the camera looks down the street (+x), so W is forward and A is left (+z)
                float x = Mathf.Clamp(Keys.Axis(KeyCode.S, KeyCode.W) + Keys.Axis(KeyCode.DownArrow, KeyCode.UpArrow), -1, 1);
                float z = Mathf.Clamp(Keys.Axis(KeyCode.D, KeyCode.A) + Keys.Axis(KeyCode.RightArrow, KeyCode.LeftArrow), -1, 1);
                float y = (Keys.Held(KeyCode.Space) || Keys.Held(KeyCode.E) ? 1 : 0) - (Keys.Held(KeyCode.Q) ? 1 : 0);
                a.Input = new N.Vector3(x, y, z);
            }
            if (twoPlayer && sim.Drones[1].Dead <= 0)
                sim.Drones[1].Input = new N.Vector3(Keys.Axis(KeyCode.K, KeyCode.I), Keys.Axis(KeyCode.U, KeyCode.O), Keys.Axis(KeyCode.L, KeyCode.J));
        }

        // Mode 2, like a real remote: left stick throttle and yaw, right stick pitch and roll.
        // Alone: W/S throttle, A/D yaw, arrows pitch and roll.
        // Two on one keyboard: 1P W/S A/D + T/G F/H, 2P arrows + I/K J/L.
        void ReadSticks()
        {
            var a = sim.Drones[0];
            if (a.Dead <= 0)
            {
                a.Throttle = Keys.Axis(KeyCode.S, KeyCode.W);
                a.YawIn = Keys.Axis(KeyCode.A, KeyCode.D);
                if (twoPlayer)
                {
                    a.PitchIn = Keys.Axis(KeyCode.G, KeyCode.T);
                    a.RollIn = Keys.Axis(KeyCode.F, KeyCode.H);
                }
                else
                {
                    a.PitchIn = Keys.Axis(KeyCode.DownArrow, KeyCode.UpArrow);
                    a.RollIn = Keys.Axis(KeyCode.LeftArrow, KeyCode.RightArrow);
                }
            }
            if (twoPlayer && sim.Drones[1].Dead <= 0)
            {
                var b = sim.Drones[1];
                b.Throttle = Keys.Axis(KeyCode.DownArrow, KeyCode.UpArrow);
                b.YawIn = Keys.Axis(KeyCode.LeftArrow, KeyCode.RightArrow);
                b.PitchIn = Keys.Axis(KeyCode.K, KeyCode.I);
                b.RollIn = Keys.Axis(KeyCode.J, KeyCode.L);
            }
        }

        void Finish()
        {
            phase = Phase.End;
            Sfx.Beep(sim.Won ? 1040 : 120, 0.5f, 0.4f);
            if (sim.Won)
            {
                string key = "tray_best_" + droneCount;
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
                    bool on = e.On(t);
                    Vector3 hp = U(e.CenterAt(t));
                    if (e.Period > 0 && e.MoveAmp <= 0)
                    {
                        // a switched-off curtain folds back to a thin strip against one post: as a full dark
                        // slab it would hide the way ahead from the camera behind the group
                        var hs = go.transform.localScale; hs.z = on ? e.Size.Z : 0.3f; go.transform.localScale = hs;
                        if (!on) hp.z = cfg.HalfZ - 0.2f;
                    }
                    go.transform.position = hp;
                    Prim.Paint(go, on ? Prim.Hex("#ff3b5c") : Prim.Hex("#7a4460"), on ? 0.8f : 0.1f);
                }
            }
            for (int i = 0; i < gusts.Count; i++)
            {
                // streaks drift the way the wind blows and wrap around inside their stretch of street
                var w = sim.Winds[i / 10];
                float spanX = w.X1 - w.X0 - 4, spanY = cfg.Top - 6;
                float gx = Mathf.Repeat(i * 13.7f + t * w.Fx * 0.5f, spanX), gy = Mathf.Repeat(i * 7.3f + t * w.Fy * 0.5f, spanY);
                gusts[i].position = new Vector3(w.X0 + 2 + gx, 3 + gy, -cfg.HalfZ + 1 + (i * 37 % 10));
            }
            Vector3 cp = U(sim.Cargo.P);
            Quaternion trayRot = Quaternion.LookRotation(U(sim.TrayW), U(sim.TrayN));
            trayT.SetPositionAndRotation(U(sim.TrayC), trayRot);
            if (sim.Dropped) tumble += Time.deltaTime * 260f;
            cargoT.SetPositionAndRotation(cp, sim.Dropped ? trayRot * Quaternion.Euler(tumble, 0, tumble * 0.6f) : trayRot);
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
                    ? Quaternion.Euler(Mathf.Sin(t * 5 + i) * 40, d.Manual ? d.Heading : 0, Mathf.Cos(t * 4 + i) * 40)
                    : d.Manual ? Quaternion.Euler(0, d.Heading, 0) * Quaternion.Euler(d.Pitch, 0, -d.Roll)
                    : Quaternion.Euler(Mathf.Clamp(v.z * 1.5f, -25, 25), 0, Mathf.Clamp(-v.x * 1.5f, -25, 25));
                Models.Tint(droneBody[i], dead ? Prim.Hex("#555b78") : Prim.Hex(DroneHex[i]), dead ? 0f : 0.6f);
                foreach (var r in rotorT[i]) r.localRotation = Quaternion.Euler(0, dead ? 0 : t * 2400f, 0);
                // rope to this drone's corner of the tray: grey while slack, bright once it carries weight
                Vector3 corner = U(sim.Points[i].P);
                bool taut = (p - corner).magnitude > cfg.Rope * 0.985f;
                Prim.Stretch(chainGo[i].transform, p, corner, fpv && i == 0 ? 0.035f : 0.1f);   // my own rope starts at the lens: thin, or it covers the tray
                Prim.Paint(chainGo[i], taut ? Prim.Hex(DroneHex[i]) : Prim.Hex("#8a90ad"), taut ? 0.9f : 0f);
                sum += p.y;
            }
            if (fpv) { FpvCamera(); return; }
            droneT[0].gameObject.SetActive(true);
            // chase camera: rides behind and above my drone, turns with its nose, banks a little with it and
            // widens with speed. Smoothed so it floats like a gimbal instead of snapping, and wide so the tray,
            // the other drones and the way ahead all stay in view.
            var me = sim.Drones[0];
            Vector3 mp = U(me.P), mv = (mp - U(me.Prev)) / cfg.Step;
            float yawTarget = me.Manual ? me.Heading : 90f;
            float bankTarget = me.Manual ? me.Roll * 0.4f : Mathf.Clamp(-mv.z * 1.2f, -10, 10);
            float tiltTarget = me.Manual ? me.Pitch * 0.25f : 0f;
            float dtc = Time.deltaTime;
            camYaw = camSnap ? yawTarget : Mathf.LerpAngle(camYaw, yawTarget, 1 - Mathf.Exp(-dtc * 3.5f));
            camRoll = Mathf.Lerp(camRoll, bankTarget, 1 - Mathf.Exp(-dtc * 5f));
            Quaternion yawQ = Quaternion.Euler(0, camYaw, 0);
            Vector3 fwd = yawQ * Vector3.forward;
            // halfway between me and the tray, so the whole formation sits in the lower half of the picture
            Vector3 focus = Vector3.Lerp(mp, U(sim.TrayC), 0.45f);
            Vector3 want = focus - fwd * 9.5f + Vector3.up * 4.2f;
            camPos = camSnap ? want : Vector3.Lerp(camPos, want, 1 - Mathf.Exp(-dtc * 4.5f));
            camSnap = false;
            if (shake > 0) shake = Mathf.Max(0, shake - Time.deltaTime * 2);
            Vector3 jitter = Random.insideUnitSphere * shake;
            Vector3 eye = camPos;
            // never sit inside a building or a skybridge: in the tunnel the camera drops under the bridge
            foreach (var b in sim.Solids)
            {
                if (eye.x < b.Min.X - 1.5f || eye.x > b.Max.X + 1.5f || eye.z < b.Min.Z - 1.5f || eye.z > b.Max.Z + 1.5f) continue;
                if (b.Min.Y > 0.01f) eye.y = Mathf.Min(eye.y, b.Min.Y - 1.2f);
                else eye.y = Mathf.Max(eye.y, b.Max.Y + 1.2f);
            }
            eye.y = Mathf.Clamp(eye.y, 1.5f, cfg.Top + 2f);
            eye.z = Mathf.Clamp(eye.z, -cfg.HalfZ - 2.5f, cfg.HalfZ + 2.5f);   // stay inside the street, off the side buildings
            camX = eye.x + 9.5f;   // labels and hazard timers use this as "where the camera is looking"
            camH = focus.y;
            Cam.transform.position = eye + jitter;
            Vector3 look = focus + fwd * 10f - Vector3.up * (1.2f + tiltTarget * 0.08f);
            Cam.transform.rotation = Quaternion.LookRotation(look - eye) * Quaternion.Euler(0, 0, camRoll);
            float speed = new Vector2(mv.x, mv.z).magnitude;
            camFov = Mathf.Lerp(camFov, 84f + Mathf.Clamp(speed * 0.8f, 0, 8), 1 - Mathf.Exp(-dtc * 2f));
            Cam.fieldOfView = camFov;
        }

        // onboard drone cam: mounted on my drone just behind its nose, looking ahead and down at the tray,
        // and it pitches and rolls with the drone the way an FPV camera does. My own drone is hidden (the lens is in it);
        // my rope runs from the bottom of the picture to the tray.
        void FpvCamera()
        {
            var cfg = sim.Cfg;
            var me = sim.Drones[0];
            float dtc = Time.deltaTime;
            Vector3 mp = U(me.P), mv = (mp - U(me.Prev)) / cfg.Step;
            droneT[0].gameObject.SetActive(false);
            float yaw = me.Manual ? me.Heading : 90f;
            float pitch = me.Manual ? me.Pitch : Mathf.Clamp(mv.x * 1.5f, -25, 25);
            float roll = me.Manual ? me.Roll : Mathf.Clamp(-mv.z * 1.5f, -25, 25);
            // tilt the lens down far enough that the tray stays in the lower part of the picture
            Vector3 toTray = U(sim.TrayC) - mp;
            Vector3 flatFwd = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
            float ahead = Vector3.Dot(toTray, flatFwd);
            float trayDown = Mathf.Atan2(-toTray.y, Mathf.Max(0.5f, ahead + 3f)) * Mathf.Rad2Deg;
            float tiltWant = Mathf.Clamp(trayDown - 12f, 18f, 55f);
            fpvTilt = camSnap ? tiltWant : Mathf.Lerp(fpvTilt, tiltWant, 1 - Mathf.Exp(-dtc * 2f));
            // the camera follows the drone's own pitch and roll, but on a soft mount: half the pitch (like an FPV
            // camera's uptilt, so leaning forward does not show only the ground) and 60% of the roll (full roll was dizzying)
            fpvPitch = camSnap ? pitch * 0.5f : Mathf.Lerp(fpvPitch, pitch * 0.5f, 1 - Mathf.Exp(-dtc * 10f));
            fpvRoll = camSnap ? roll * 0.6f : Mathf.Lerp(fpvRoll, roll * 0.6f, 1 - Mathf.Exp(-dtc * 10f));
            Quaternion body = Quaternion.Euler(0, yaw, 0) * Quaternion.Euler(fpvPitch, 0, -fpvRoll);
            Vector3 eye = mp + body * new Vector3(0, 0.25f, -0.6f);
            if (shake > 0) shake = Mathf.Max(0, shake - dtc * 2);
            float buzz = me.Dead > 0 ? 0.08f : 0.008f;   // motor vibration, worse when the drone is knocked out
            Cam.transform.position = eye + Random.insideUnitSphere * (shake + buzz);
            Cam.transform.rotation = body * Quaternion.Euler(fpvTilt, 0, 0);
            float speed = new Vector2(mv.x, mv.z).magnitude;
            camFov = Mathf.Lerp(camFov, 92f + Mathf.Clamp(speed * 1.2f, 0, 10), 1 - Mathf.Exp(-dtc * 2f));
            Cam.fieldOfView = camFov;
            camPos = eye; camYaw = yaw; camSnap = false;
            camX = mp.x + 6f;
            camH = mp.y;
        }

        public override void DrawHud()
        {
            float w = Hud.W;
            if (phase == Phase.Setup) { DrawSetup(); return; }
            var cfg = sim.Cfg;
            // progress along the street
            float bw = Mathf.Min(640, w - 520), bx = (w - bw) / 2, by = Hud.H - 62;
            Hud.Card(bx - 20, by - 14, bw + 40, 50, Hud.Panel);
            float span = cfg.Goal + 10;
            Hud.Rect(bx, by + 14, bw, 8, new Color(0.1f, 0.13f, 0.22f));
            Hud.Rect(bx, by + 14, bw * Mathf.Clamp01(sim.Far / span), 8, Prim.Hex("#39d5ff"));
            Hud.Rect(bx + bw * Mathf.Clamp01(sim.Far / span) - 1, by + 10, 2, 16, Hud.Dim);
            Hud.Text("출발", bx, by - 10, 60, 20, 12, Hud.Dim);
            Hud.Text("착륙장까지 " + Mathf.Max(0, Mathf.RoundToInt(cfg.Goal - sim.Far)) + "m", bx, by - 10, bw, 20, 13, Hud.Ink, TextAnchor.MiddleCenter, true);
            Hud.Text("옥상", bx + bw - 60, by - 10, 60, 20, 12, Hud.Good, TextAnchor.MiddleRight, true);
            // hint
            float pw = Mathf.Min(820, w - 240), px = (w - pw) / 2;
            Hud.Rect(px, 14, pw, 62, Hud.Panel);
            Hud.Text("지금 할 일", px + 18, 18, 200, 20, 13, Hud.Dim);
            bool anyDead = false;
            foreach (var d in sim.Drones) if (d.Dead > 0) anyDead = true;
            string hintNow = sim.HintNow();
            bool longHint = hintNow.Length > 30;   // long lines wrapped to three rows and were cut off at 21 pt
            Hud.Text(hintNow, px + 18, longHint ? 32 : 36, pw - 150, longHint ? 42 : 34, longHint ? 16 : 21, anyDead ? Hud.Bad : Hud.Ink, TextAnchor.MiddleLeft, true);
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
                Hud.WorldLabel(Cam, droneT[i].position + Vector3.up * (1.5f + i * 0.3f), tag, 14, d.Dead > 0 ? Hud.Bad : Hud.Ink);
            }
            foreach (var e in sim.Hazards)
                if (!e.IsBar && e.Period > 0 && !e.On(sim.T) && Mathf.Abs(e.Center.X - camX) < 40)
                    Hud.WorldLabel(Cam, U(e.Center) + Vector3.up * 1.2f, "꺼짐 " + e.OffFor(sim.T).ToString("0.0"), 14, Hud.Dim);
            // from far down the street the label would float over buildings that are not the landing roof
            if (cfg.Goal + 10 - camX < 90) Hud.WorldLabel(Cam, new Vector3(cfg.Goal + 10, cfg.RoofH + 3f, 0), "옥상 착륙장", 18, Hud.Good);
            // tilt gauge: the mark is where the cargo starts to slide
            float slip = sim.SlipTilt, tilt = sim.Tilt, gx = w - 226, gy = 158, gw = 180;
            Color tc = tilt > slip ? Hud.Bad : tilt > slip * 0.6f ? Hud.Warn : Hud.Good;
            Hud.Card(w - 242, gy - 6, 226, 92, Hud.Panel);
            Hud.Text("판 기울기", gx, gy, 100, 20, 13, Hud.Dim);
            Hud.Text(tilt.ToString("0") + "°", gx + gw - 60, gy - 2, 60, 24, 18, tc, TextAnchor.MiddleRight, true);
            Hud.Rect(gx, gy + 28, gw, 8, new Color(0.1f, 0.13f, 0.22f));
            Hud.Rect(gx, gy + 28, gw * Mathf.Clamp01(tilt / (slip * 2)), 8, tc);
            Hud.Rect(gx + gw / 2 - 1, gy + 24, 2, 16, Hud.Ink);
            // where the cargo sits between the tray's two ends
            Hud.Text("짐 위치", gx, gy + 44, 100, 20, 13, Hud.Dim);
            float off = Mathf.Clamp(sim.CargoS / cfg.TrayHalfX, -1, 1), offZ = Mathf.Clamp01(Mathf.Abs(sim.CargoR) / cfg.TrayHalfZ);
            float worst = Mathf.Max(Mathf.Abs(off), offZ);
            Hud.Rect(gx, gy + 68, gw, 6, new Color(0.1f, 0.13f, 0.22f));
            Hud.Rect(gx + gw / 2 + off * (gw / 2 - 6) - 6, gy + 63, 12, 16, worst > 0.7f ? Hud.Bad : worst > 0.35f ? Hud.Warn : Prim.Hex("#c79a55"));
            DrawOsd();
            if (paused) Hud.Text("일시정지 (P로 계속)", 0, 320, w, 60, 40, Hud.Ink, TextAnchor.MiddleCenter, true);
            if (phase == Phase.End)
            {
                var rows = new List<string> { "드론 · 누가 · 감전된 횟수" };
                for (int i = 0; i < sim.Drones.Count; i++)
                    rows.Add((i + 1) + "번 · " + (i == 0 ? "나" : (i == 1 && twoPlayer) ? "2P" : "컴퓨터") + " · " + sim.Drones[i].Zaps + "번");
                float best = PlayerPrefs.GetFloat("tray_best_" + droneCount, 0);
                string sub = sim.Won
                    ? "걸린 시간 " + sim.T.ToString("0.0") + "초" + (best > 0 ? " (최고 기록 " + best.ToString("0.0") + "초)" : "") + ", 짐 상태 " + sim.CargoHp + "/" + cfg.CargoHp
                    : sim.Dropped ? "착륙장까지 " + Mathf.Max(0, Mathf.RoundToInt(cfg.Goal - sim.Far)) + "m 남기고 짐이 판에서 미끄러져 떨어졌습니다."
                    : "착륙장까지 " + Mathf.Max(0, Mathf.RoundToInt(cfg.Goal - sim.Far)) + "m 남기고 짐이 전기에 " + cfg.CargoHp + "번 닿았습니다.";
                int r = EndPanel(sim.Won ? "배달 완료!" : sim.Dropped ? "짐을 떨어뜨렸습니다" : "짐이 망가졌습니다", sub, rows.ToArray(), sim.Won ? Hud.Good : Hud.Bad);
                if (r == 1) Begin();
                if (r == 2) { ClearWorld(); phase = Phase.Setup; }
            }
        }

        // drone camera overlay: frame corners, REC, height, speed, heading and where my two sticks are
        void DrawOsd()
        {
            float w = Hud.W, h = Hud.H;
            Color line = new Color(1f, 1f, 1f, 0.55f);
            const float m = 10, L = 34, th = 2;
            Hud.Rect(m, m, L, th, line); Hud.Rect(m, m, th, L, line);
            Hud.Rect(w - m - L, m, L, th, line); Hud.Rect(w - m - th, m, th, L, line);
            Hud.Rect(m, h - m - th, L, th, line); Hud.Rect(m, h - m - L, th, L, line);
            Hud.Rect(w - m - L, h - m - th, L, th, line); Hud.Rect(w - m - th, h - m - L, th, L, line);
            // centre mark
            Hud.Rect(w / 2 - 14, h / 2 - 1, 10, 2, line); Hud.Rect(w / 2 + 4, h / 2 - 1, 10, 2, line);
            Hud.Rect(w / 2 - 1, h / 2 - 14, 2, 10, line);
            var me = sim.Drones[0];
            if (fpv)
            {
                // artificial horizon: a long line that stays level with the ground as the drone pitches and rolls
                var keep = GUI.matrix;
                float px = Hud.H / Mathf.Max(1f, 2f * Mathf.Tan(Cam.fieldOfView * 0.5f * Mathf.Deg2Rad));   // canvas pixels per unit of tan
                float hy = h / 2 - Mathf.Tan((fpvTilt + fpvPitch) * Mathf.Deg2Rad) * px;
                bool show = hy > 150 && hy < h - 160;   // off the picture's middle it would cross the cards
                GUIUtility.RotateAroundPivot(-fpvRoll, new Vector2(w / 2, hy) * (Screen.height / Hud.H));
                if (show)
                {
                    Hud.Rect(w / 2 - 260, hy - 1, 200, 2, new Color(0.49f, 1f, 0.6f, 0.7f));
                    Hud.Rect(w / 2 + 60, hy - 1, 200, 2, new Color(0.49f, 1f, 0.6f, 0.7f));
                    Hud.Rect(w / 2 - 62, hy - 1, 2, 10, new Color(0.49f, 1f, 0.6f, 0.7f));
                    Hud.Rect(w / 2 + 60, hy - 1, 2, 10, new Color(0.49f, 1f, 0.6f, 0.7f));
                }
                GUI.matrix = keep;
            }
            Hud.Text(fpv ? "드론캠  ·  V 뒤에서 보기" : "뒤에서 보기  ·  V 드론캠", w - 260, h - 40, 240, 22, 12, Hud.Dim, TextAnchor.MiddleRight);
            Vector3 v = (U(me.P) - U(me.Prev)) / sim.Cfg.Step;
            float hdg = Mathf.Repeat(me.Manual ? me.Heading : 90f, 360f);
            // telemetry card on the left, below the REC line
            float x = 24, y = 96;
            Hud.Card(x - 8, y - 8, 196, 118, new Color(0.02f, 0.03f, 0.07f, 0.6f), false);
            bool rec = Mathf.Repeat(Time.unscaledTime, 1f) < 0.6f;
            Hud.Rect(x, y + 6, 10, 10, rec ? Hud.Bad : new Color(0.4f, 0.15f, 0.2f));
            Hud.Text("REC  " + Hud.Clock(sim.T), x + 18, y - 2, 160, 24, 14, Hud.Ink, TextAnchor.MiddleLeft, true);
            Hud.Text("높이", x, y + 24, 60, 22, 13, Hud.Dim);
            Hud.Text(me.P.Y.ToString("0.0") + " m", x + 60, y + 24, 110, 22, 15, Hud.Ink, TextAnchor.MiddleRight, true);
            Hud.Text("속도", x, y + 46, 60, 22, 13, Hud.Dim);
            Hud.Text(new Vector2(v.x, v.z).magnitude.ToString("0.0") + " m/s", x + 60, y + 46, 110, 22, 15, Hud.Ink, TextAnchor.MiddleRight, true);
            Hud.Text("방향", x, y + 68, 60, 22, 13, Hud.Dim);
            Hud.Text(Mathf.RoundToInt(hdg).ToString("000") + "°", x + 60, y + 68, 110, 22, 15, Mathf.Abs(Mathf.DeltaAngle(hdg, 90f)) > 45 ? Hud.Warn : Hud.Ink, TextAnchor.MiddleRight, true);
            Hud.Text("상승 " + (v.y >= 0 ? "+" : "") + v.y.ToString("0.0"), x, y + 88, 180, 20, 12, Hud.Dim);
            if (!me.Manual) return;
            // the two sticks, like on a remote: left throttle and yaw, right pitch and roll
            float sy = h - 132, sz = 76;
            for (int k = 0; k < 2; k++)
            {
                float sx = 24 + k * (sz + 16);
                Hud.Card(sx, sy, sz, sz, new Color(0.02f, 0.03f, 0.07f, 0.6f), false);
                Hud.Rect(sx + sz / 2 - 0.5f, sy + 6, 1, sz - 12, new Color(1, 1, 1, 0.25f));
                Hud.Rect(sx + 6, sy + sz / 2 - 0.5f, sz - 12, 1, new Color(1, 1, 1, 0.25f));
                float ax = k == 0 ? me.YawIn : me.RollIn, ay = k == 0 ? me.Throttle : me.PitchIn;
                Hud.Rect(sx + sz / 2 + ax * (sz / 2 - 10) - 6, sy + sz / 2 - ay * (sz / 2 - 10) - 6, 12, 12, Prim.Hex(DroneHex[0]));
                Hud.Text(k == 0 ? "스로틀·회전" : "앞뒤·좌우", sx - 8, sy + sz + 2, sz + 16, 18, 11, Hud.Dim, TextAnchor.MiddleCenter);
            }
        }

        void DrawSetup()
        {
            float w = Hud.W, x = (w - 720) / 2, y = 90;
            Hud.Rect(x, y, 720, 600, Hud.Panel);
            Hud.Rect(x + 16, y, 720 - 32, 5, Prim.Hex("#7dff9b"));   // inset: a full-width bar pokes out past the rounded corners
            Hud.Text("사슬 배달", x, y + 24, 720, 50, 38, Prim.Hex("#7dff9b"), TextAnchor.MiddleCenter, true);
            Hud.Text("드론들이 판 하나의 모서리를 줄로 하나씩 잡고 있고, 짐은 그 판 위에 그냥 얹혀 있습니다. 한 대만 높아지거나 급하게 움직이면 판이 기울고 짐이 미끄러져 떨어집니다. 컴퓨터 일행은 천천히만 따라 올라오니, 키를 오래 누르지 말고 짧게 톡톡 눌러 수평을 맞추며, 건물 사이 거리를 따라 오른쪽 끝 옥상에 판을 내려놓으세요. 전기에 닿은 드론은 잠깐 꺼집니다.",
                x + 40, y + 84, 640, 108, 14, Hud.Ink);   // five lines at 16 pt ran past the box and the last one was cut off
            Hud.Text("드론 수", x + 40, y + 196, 200, 24, 15, Hud.Dim);
            for (int n = 2; n <= 4; n++)
                if (Hud.Toggle(x + 40 + (n - 2) * 110, y + 226, 100, 40, n + "대", droneCount == n)) droneCount = n;
            Hud.Text("두 번째 드론", x + 400, y + 196, 200, 24, 15, Hud.Dim);
            if (Hud.Toggle(x + 400, y + 226, 130, 40, "컴퓨터", !twoPlayer)) twoPlayer = false;
            if (Hud.Toggle(x + 545, y + 226, 130, 40, "둘이 한 키보드", twoPlayer)) twoPlayer = true;
            Hud.Text("조작", x + 40, y + 284, 200, 24, 15, Hud.Dim);
            if (Hud.Toggle(x + 40, y + 314, 200, 40, "실제 드론식 (어려움)", stickMode)) stickMode = true;
            if (Hud.Toggle(x + 255, y + 314, 150, 40, "간단하게", !stickMode)) stickMode = false;
            string keys = stickMode
                ? (twoPlayer
                    ? "1P: W/S 스로틀(위아래), A/D 회전, T/G 앞뒤 기울기, F/H 좌우 기울기\n2P: ↑ ↓ 스로틀, ← → 회전, I/K 앞뒤 기울기, J/L 좌우 기울기"
                    : "왼손 W/S 스로틀(위아래), A/D 회전\n오른손 ↑ ↓ 앞뒤 기울기, ← → 좌우 기울기")
                  + "\n기울인 만큼 밀려가고, 손을 떼도 한참 미끄러집니다. 반대로 기울여 멈추세요. 바람에도 흘러갑니다."
                : "나: W/S(또는 ↑ ↓) 앞뒤, A/D(또는 ← →) 좌우, Space 위로, Q 아래로\n2P: I/K 앞뒤, J/L 좌우, O 위로, U 아래로";
            Hud.Text(keys + "\nP 일시정지, R 다시 시작", x + 40, y + 368, 640, 120, 16, Hud.Ink);
            if (Hud.Button(x + 210, y + 510, 300, 60, "출발 (Enter)", 24)) Begin();
        }
    }
}
