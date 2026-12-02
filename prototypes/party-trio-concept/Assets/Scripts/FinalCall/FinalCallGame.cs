// PROTOTYPE - NOT FOR PRODUCTION
// Question: do the three party-game concepts hold up in 3D with primitive-only art? Date: 2026-11-29
using System.Collections.Generic;
using UnityEngine;
using PartyTrio.Core;

namespace PartyTrio.FinalCall
{
    /// <summary>
    /// 파이널 콜: draws the generated airport with boxes and the travellers as capsules.
    /// Seen in first person through the eyes of traveller 0; the mouse (or Q/E and the
    /// left/right arrows) turns the view.
    /// People only glide and bob (walk and run); every mission is a hand-operation window.
    /// </summary>
    public class FinalCallGame : MiniGame
    {
        enum Phase { Setup, Play, End }

        const float FixedDt = 1f / 60f;
        static readonly string[] PersonHex = { "#39d5ff", "#ff5db1", "#ffc145", "#7dff9b" };
        static readonly string[] Arrow = { "←", "↑", "→", "↓" };

        Phase phase = Phase.Setup;
        string seedText = "";
        int travellers = 2;
        bool paused, passOpen;
        FinalCallSim sim;
        const float EyeHeight = 1.65f, MouseDeg = 2.4f, WallH = 4.2f;
        float acc, camYaw, camPitch;
        Spot target;
        string hint = "";

        readonly List<Transform> people = new List<Transform>();
        readonly List<GameObject> dots = new List<GameObject>();
        readonly Dictionary<Spot, GameObject> gateGo = new Dictionary<Spot, GameObject>();
        readonly Dictionary<Spot, List<GameObject>> queueGo = new Dictionary<Spot, List<GameObject>>();
        GameObject ring, beacon;

        void Start()
        {
            seedText = Random.Range(1, 9999).ToString();
            Look.Room(Cam, Prim.Hex("#0d1020"), new Color(0.78f, 0.8f, 0.92f), new Color(0.56f, 0.58f, 0.72f), new Color(0.36f, 0.37f, 0.48f), 45f, 150f);
            Cam.fieldOfView = 72f;
            Cam.nearClipPlane = 0.08f;
            Sun.color = new Color(1f, 0.97f, 0.9f);
            Sun.intensity = 0.55f;
            Sun.transform.rotation = Quaternion.Euler(70, 25, 0);
            Cam.transform.position = new Vector3(0, 20, -20);
            Cam.transform.rotation = Quaternion.Euler(45, 0, 0);
        }

        static Color NeedColor(Need n)
        {
            return n == Need.Each ? Prim.Hex("#ff8fa3") : n == Need.Shared ? Prim.Hex("#39d5ff") : n == Need.Both ? Prim.Hex("#ffc145") : Prim.Hex("#7dff9b");
        }

        static string NeedTag(Need n) { return n == Need.Each ? "필수" : n == Need.Shared ? "일행" : n == Need.Both ? "단체" : "개인"; }

        void Begin()
        {
            ClearWorld();
            people.Clear(); dots.Clear(); gateGo.Clear(); queueGo.Clear();
            int seed;
            if (!int.TryParse(seedText, out seed)) { seed = Random.Range(1, 9999); }
            sim = new FinalCallSim(new FcConfig(), seed, travellers);
            seedText = sim.Port.Seed.ToString();
            sim.OnEvent = e =>
            {
                if (e == "done") { Sfx.Beep(880, 0.1f, 0.3f); Sfx.Beep(1320, 0.14f, 0.25f); }
                else if (e == "ok") Sfx.Beep(700, 0.06f, 0.2f);
                else if (e == "bad") Sfx.Beep(140, 0.15f, 0.25f);
                else if (e == "tick") Sfx.Beep(420, 0.04f, 0.15f);
                else if (e == "announce") { Sfx.Beep(660, 0.2f, 0.35f); Sfx.Beep(520, 0.3f, 0.35f); }
                else if (e == "board") Sfx.Beep(700, 0.2f, 0.3f);
            };
            BuildWorld();
            acc = 0; paused = false; camYaw = 0; camPitch = 0;
            phase = Phase.Play;
        }

        void BuildWorld()
        {
            var port = sim.Port;
            float cell = port.Cell;
            var root = transform;
            int[] dx = { 1, -1, 0, 0 }, dz = { 0, 0, 1, -1 };
            foreach (var c in port.Chunks)
            {
                Color floor = c.T.Zone == Zone.Land ? Prim.Hex("#3d4670") : c.T.Zone == Zone.Security ? Prim.Hex("#54477a") : c.T.Zone == Zone.Air ? Prim.Hex("#35516e") : Prim.Hex("#356260");
                // each piece gets a slightly different shade so the joins between pieces can be seen
                floor *= 0.9f + (c.Id * 37 % 10) * 0.025f; floor.a = 1;
                for (int i = 0; i < c.W; i++)
                    for (int j = 0; j < c.D; j++)
                    {
                        int x = c.X + i, z = c.Z + j;
                        Vector3 mid = new Vector3(port.Mid(x), 0, port.Mid(z));
                        Look.Skin(Prim.Box(root, "floor", mid + Vector3.down * 0.1f, new Vector3(cell, 0.2f, cell), floor), floor, Look.Tiles, 3, 3);
                        // ceiling with two light strips; it casts no shadow so the room stays lit from above
                        Color ceil = Prim.Hex("#aab0c8");
                        Look.NoShadow(Look.Skin(Prim.Box(root, "ceiling", mid + Vector3.up * (WallH + 0.1f), new Vector3(cell, 0.2f, cell), ceil), ceil, Look.Ceiling, 6, 6));
                        bool alongX = (x + z) % 2 == 0;
                        for (int k = -1; k <= 1; k += 2)
                            Look.NoShadow(Prim.Box(root, "lightStrip", mid + new Vector3(alongX ? 0 : k * 3f, WallH - 0.02f, alongX ? k * 3f : 0),
                                alongX ? new Vector3(6f, 0.06f, 0.7f) : new Vector3(0.7f, 0.06f, 6f), Prim.Hex("#fff6e0"), 1f));
                        for (int d = 0; d < 4; d++)
                        {
                            int nx = x + dx[d], nz = z + dz[d];
                            Vector3 edge = mid + new Vector3(dx[d], 0, dz[d]) * (cell / 2);
                            Vector3 along = dx[d] != 0 ? new Vector3(0.3f, 1, cell) : new Vector3(cell, 1, 0.3f);
                            var other = port.At(nx, nz);
                            if (!port.Linked(x, z, nx, nz))
                            {
                                if (other != null && Airport.Key(nx, nz) < Airport.Key(x, z)) continue;   // the neighbour already drew this wall
                                Color wc = c.T.Zone == Zone.Air ? Prim.Hex("#5f7498") : c.T.Zone == Zone.Security ? Prim.Hex("#7a6f98") : Prim.Hex("#6a7498");
                                Look.Skin(Prim.Box(root, "wall", edge + Vector3.up * (WallH / 2), new Vector3(along.x, WallH, along.z), wc), wc, Look.Panels, 6, 1);
                                Prim.Box(root, "cove", edge + Vector3.up * (WallH - 0.12f), new Vector3(along.x + 0.1f, 0.08f, along.z + 0.1f), Prim.Hex("#7df9ff"), 0.9f);
                            }
                            else if (other.Id != c.Id && (c.T.Zone == Zone.Security) != (other.T.Zone == Zone.Security) && c.T.Zone == Zone.Security)
                            {
                                // checkpoint arch on both faces of the security piece
                                Color ac = other.T.Zone == Zone.Land ? Prim.Hex("#ff8fa3") : Prim.Hex("#7dff9b");
                                Prim.Box(root, "arch", edge + Vector3.up * 3.2f, new Vector3(along.x, 0.3f, along.z), ac, 1.5f);
                                Vector3 side = dx[d] != 0 ? Vector3.forward : Vector3.right;
                                Prim.Box(root, "post", edge + side * (cell / 2 - 0.2f) + Vector3.up * 1.6f, new Vector3(0.4f, 3.2f, 0.4f), ac, 1f);
                                Prim.Box(root, "post", edge - side * (cell / 2 - 0.2f) + Vector3.up * 1.6f, new Vector3(0.4f, 3.2f, 0.4f), ac, 1f);
                            }
                        }
                    }
                if (c.T.Fixed == "walkway")
                {
                    Vector3 mid = new Vector3((port.Mid(c.X) + port.Mid(c.X + c.W - 1)) / 2, 0.03f, (port.Mid(c.Z) + port.Mid(c.Z + c.D - 1)) / 2);
                    Prim.Box(root, "walkway", mid, new Vector3(c.W > 1 ? c.W * cell - 2 : 2.4f, 0.06f, c.D > 1 ? c.D * cell - 2 : 2.4f), Prim.Hex("#39d5ff"), 0.9f);
                }
            }
            foreach (var s in port.Spots)
            {
                Vector3 p = new Vector3(s.X, 0, s.Z);
                // counters, gates and shops stand with their back to a wall and face into the room
                Quaternion face = Quaternion.Euler(0, s.Yaw, 0);
                if (s.Kind == "checkin" && Models.Spawn(root, "counter", p, Color.white, s.Yaw) != null)
                {
                    var staff = Prim.Person(root, "staff", Prim.Hex("#4a5aa0"), false);   // stands behind the desk, facing the passenger
                    staff.position = p + face * new Vector3(0.45f, 0, 1.5f);
                    staff.rotation = face * Quaternion.Euler(0, 180, 0);
                }
                else if (s.Kind == "security" && Models.Spawn(root, "scanner", p, Color.white) != null) { }
                else if (s.Kind == "gate" && Models.Spawn(root, "gate", p, Color.white, s.Yaw) != null)
                {
                    gateGo[s] = Prim.Box(root, "gateSign", p + face * new Vector3(0, 3.35f, 1.2f), new Vector3(2.8f, 0.6f, 0.3f), Hud.Dim);
                    gateGo[s].transform.rotation = face;
                    Models.Spawn(root, "bench", p + face * new Vector3(-2.2f, 0, -1.2f), Color.white, s.Yaw);
                    Models.Spawn(root, "plant", p + face * new Vector3(-2.2f, 0, 0.5f), Color.white);
                }
                else if (s.Kind == "photo" && Models.Spawn(root, "photo", p, Color.white) != null)
                    Prim.Cyl(root, "photoZone", p + Vector3.up * 0.02f, s.Reach * 2, 0.04f, Prim.Hex("#ffc145"), 0.35f);
                else if (s.Kind == "closed" && Models.Spawn(root, "shutter", p, Color.white, s.Yaw) != null) { }
                else if (s.Kind != "checkin" && s.Kind != "security" && s.Kind != "gate" && s.Kind != "photo" && s.Kind != "closed"
                    && Models.Spawn(root, "kiosk", p, KindColor(s.Kind), s.Yaw, 1f) != null) { }
                else if (s.Kind == "checkin")
                {
                    Prim.Box(root, "counter", p + new Vector3(0, 0.55f, 0.7f), new Vector3(2.6f, 1.1f, 0.9f), Prim.Hex("#3d4672"));
                    Prim.Box(root, "sign", p + new Vector3(0, 2.3f, 0.9f), new Vector3(2.6f, 0.5f, 0.1f), Prim.Hex("#ff8fa3"), 1.3f);
                }
                else if (s.Kind == "security")
                {
                    Prim.Box(root, "scanL", p + new Vector3(0, 1.1f, -1.0f), new Vector3(1.2f, 2.2f, 0.2f), Prim.Hex("#55597a"));
                    Prim.Box(root, "scanR", p + new Vector3(0, 1.1f, 1.0f), new Vector3(1.2f, 2.2f, 0.2f), Prim.Hex("#55597a"));
                    Prim.Box(root, "scanTop", p + new Vector3(0, 2.3f, 0), new Vector3(1.2f, 0.2f, 2.2f), Prim.Hex("#ff8fa3"), 1.3f);
                    Prim.Box(root, "belt", p + new Vector3(-1.6f, 0.45f, 1.6f), new Vector3(3f, 0.9f, 0.7f), Prim.Hex("#2a3152"));
                }
                else if (s.Kind == "gate")
                {
                    Prim.Box(root, "door", p + new Vector3(0, 1.4f, 1.2f), new Vector3(2.4f, 2.8f, 0.25f), Prim.Hex("#0c0f1c"));
                    gateGo[s] = Prim.Box(root, "gateSign", p + new Vector3(0, 3.1f, 1.2f), new Vector3(2.8f, 0.6f, 0.3f), Hud.Dim);
                    Prim.Box(root, "bench", p + new Vector3(-2.2f, 0.25f, -1.2f), new Vector3(0.6f, 0.5f, 2.4f), Prim.Hex("#3d4672"));
                }
                else if (s.Kind == "photo")
                {
                    Prim.Box(root, "pole", p + new Vector3(0, 1.3f, 1.6f), new Vector3(0.3f, 2.6f, 0.3f), Prim.Hex("#55597a"));
                    Prim.Box(root, "board", p + new Vector3(0, 3.2f, 1.6f), new Vector3(4.4f, 1.6f, 0.2f), Prim.Hex("#ffc145"), 1.2f);
                    Prim.Cyl(root, "photoZone", p + Vector3.up * 0.02f, s.Reach * 2, 0.04f, Prim.Hex("#ffc145"), 0.35f);
                }
                else if (s.Kind == "closed")
                {
                    Prim.Box(root, "shutter", p + new Vector3(0, 1.1f, 0.9f), new Vector3(2.6f, 2.2f, 0.5f), Prim.Hex("#232a45"));
                }
                else
                {
                    Color kc = KindColor(s.Kind);
                    Prim.Box(root, "shop", p + new Vector3(0, 0.55f, 0.9f), new Vector3(2.6f, 1.1f, 0.9f), Prim.Hex("#2f3760"));
                    Prim.Box(root, "shopBack", p + new Vector3(0, 1.4f, 1.5f), new Vector3(2.6f, 2.8f, 0.2f), Prim.Hex("#232a45"));
                    Prim.Box(root, "shopSign", p + new Vector3(0, 2.9f, 1.35f), new Vector3(2.6f, 0.5f, 0.15f), kc, 1.4f);
                }
                if (s.HasQueue)
                {
                    var line = new List<GameObject>();
                    // the line runs from the counter out into the room, everyone facing the counter
                    Vector3 outDir = s.Kind == "security" ? Vector3.left : Quaternion.Euler(0, s.Yaw, 0) * Vector3.back;
                    Vector3 sideOff = s.Kind == "security" ? new Vector3(0, 0, -1.2f) : Vector3.zero;
                    for (int j = 0; j < 7; j++)
                    {
                        var q = Prim.Person(root, "queue", Prim.Hex("#565d80"), j % 2 == 0);
                        q.position = new Vector3(s.X, 0, s.Z) + sideOff + outDir * (1.3f + 0.95f * j);
                        q.rotation = Quaternion.LookRotation(-outDir);
                        line.Add(q.gameObject);
                    }
                    queueGo[s] = line;
                }
            }
            for (int i = 0; i < sim.P.Count; i++) people.Add(Prim.Person(root, i == 0 ? "나" : "일행" + i, Prim.Hex(PersonHex[i]), true));
            for (int i = 0; i < 48; i++) dots.Add(Prim.Ball(root, "guide", Vector3.zero, 0.28f, Color.white, 2.2f));
            people[0].gameObject.SetActive(false);   // first person: my own body would block the view
            ring = Prim.Cyl(root, "target", Vector3.zero, 3.4f, 0.05f, Color.white, 1.8f);
            // tall light pillar over the next place, seen above the walls from anywhere
            beacon = Look.NoShadow(Prim.Box(root, "beacon", Vector3.zero, new Vector3(0.22f, WallH, 0.22f), Color.white, 1f));
        }

        // Mouse look reads the legacy axes; with only the new Input System active these throw, and Q/E still turn.
        static float MouseAxis(string name)
        {
            try { return Input.GetAxisRaw(name); } catch (System.Exception) { return 0f; }
        }

        static void LockMouse(bool on)
        {
            Cursor.lockState = on ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !on;
        }

        void OnDestroy()
        {
            LockMouse(false);
            if (Host != null && Host.Cam != null) Host.Cam.nearClipPlane = 0.3f;
        }

        void OnApplicationFocus(bool focus) { if (!focus) LockMouse(false); }

        static Color KindColor(string kind)
        {
            switch (kind)
            {
                case "exch": case "sim": case "duty": case "gift": case "water": return Prim.Hex("#39d5ff");
                default: return Prim.Hex("#7dff9b");
            }
        }

        void Update()
        {
            LockMouse(phase == Phase.Play && !paused);
            if (phase == Phase.Setup)
            {
                if (Keys.Down(KeyCode.Return)) Begin();
                return;
            }
            if (phase == Phase.Play)
            {
                if (sim.Mini == null && Keys.Down(KeyCode.R)) { Begin(); return; }
                if (Keys.Down(KeyCode.P)) paused = !paused;
                if (Keys.Down(KeyCode.Tab)) passOpen = !passOpen;
                if (!paused)
                {
                    if (sim.Mini != null)
                    {
                        if (Keys.Down(KeyCode.LeftArrow)) sim.MiniKey(FinalCallSim.KeyLeft);
                        if (Keys.Down(KeyCode.UpArrow)) sim.MiniKey(FinalCallSim.KeyUp);
                        if (Keys.Down(KeyCode.RightArrow)) sim.MiniKey(FinalCallSim.KeyRight);
                        if (Keys.Down(KeyCode.DownArrow)) sim.MiniKey(FinalCallSim.KeyDown);
                        if (Keys.Down(KeyCode.Space)) sim.MiniKey(FinalCallSim.KeySpace);
                        if (Keys.Down(KeyCode.X)) sim.MiniKey(FinalCallSim.KeyLeave);
                    }
                    else if (Keys.Down(KeyCode.Space)) sim.Interact();
                    float ax = 0;
                    if (sim.Mini == null)
                    {
                        // the arrows turn instead of strafing, so the game is playable with one hand and no mouse
                        float turn = Mathf.Clamp(Keys.Axis(KeyCode.Q, KeyCode.E) + Keys.Axis(KeyCode.LeftArrow, KeyCode.RightArrow), -1, 1);
                        camYaw += turn * 120f * Time.deltaTime + MouseAxis("Mouse X") * MouseDeg;
                        camPitch = Mathf.Clamp(camPitch - MouseAxis("Mouse Y") * MouseDeg, -55f, 60f);
                        ax = Keys.Axis(KeyCode.A, KeyCode.D);
                    }
                    float az = Mathf.Clamp(Keys.Axis(KeyCode.S, KeyCode.W) + Keys.Axis(KeyCode.DownArrow, KeyCode.UpArrow), -1, 1);
                    float yr = camYaw * Mathf.Deg2Rad;
                    float dirX = Mathf.Cos(yr) * ax + Mathf.Sin(yr) * az, dirZ = -Mathf.Sin(yr) * ax + Mathf.Cos(yr) * az;
                    bool sprint = Keys.Shift || Keys.Held(KeyCode.C);
                    acc += Mathf.Min(0.05f, Time.deltaTime);
                    while (acc >= FixedDt && !sim.Finished)
                    {
                        sim.MovePerson(dirX, dirZ, sprint, FixedDt);
                        sim.Step(FixedDt);
                        acc -= FixedDt;
                    }
                    if (sim.Finished)
                    {
                        phase = Phase.End;
                        Sfx.Beep(sim.Won ? 1046 : 110, 0.6f, 0.4f);
                    }
                }
            }
            else if (Keys.Down(KeyCode.R)) { Begin(); return; }
            Draw();
        }

        void Draw()
        {
            var port = sim.Port;
            hint = sim.Hint(out target);
            foreach (var kv in gateGo)
            {
                bool mine = kv.Key.Gate == sim.Gate;
                Prim.Paint(kv.Value, mine ? Hud.Good : Prim.Hex("#4a5278"), mine ? 2f : 0f);
            }
            foreach (var kv in queueGo)
            {
                int n = Mathf.CeilToInt(kv.Key.Queue);
                for (int j = 0; j < kv.Value.Count; j++)
                {
                    // someone in the line standing on the camera would fill the whole first-person view
                    Vector3 q = kv.Value[j].transform.position;
                    float qd = (q.x - sim.P[0].X) * (q.x - sim.P[0].X) + (q.z - sim.P[0].Z) * (q.z - sim.P[0].Z);
                    kv.Value[j].SetActive(j < n && qd > 1.2f * 1.2f);
                }
            }
            for (int i = 1; i < people.Count; i++)
            {
                var t = sim.P[i];
                // a companion standing right on top of me would fill the whole first-person view
                float near = (t.X - sim.P[0].X) * (t.X - sim.P[0].X) + (t.Z - sim.P[0].Z) * (t.Z - sim.P[0].Z);
                people[i].gameObject.SetActive(!t.Boarded && near > 1.4f * 1.4f);
                float bob = t.Moving ? Mathf.Abs(Mathf.Sin(sim.T * 11f + i)) * 0.14f : 0;
                people[i].position = new Vector3(t.X, bob, t.Z);
                people[i].rotation = Quaternion.Euler(t.Moving ? 8 : 0, t.Face * Mathf.Rad2Deg, 0);
            }
            // floor guide line from me to the place the hint points at
            var me = sim.P[0];
            var pts = new List<Vector3> { new Vector3(me.X, 0.2f, me.Z) };
            if (target != null && !me.Boarded)
            {
                foreach (var c in sim.GuidePath(target)) pts.Add(new Vector3(port.Mid(c[0]), 0.2f, port.Mid(c[1])));
                pts.Add(new Vector3(target.X, 0.2f, target.Z));
                ring.SetActive(true);
                float pulse = 1 + Mathf.Sin(sim.T * 6) * 0.12f;
                ring.transform.position = new Vector3(target.X, 0.05f, target.Z);
                ring.transform.localScale = new Vector3(3.4f * pulse, 0.025f, 3.4f * pulse);
                beacon.SetActive(true);
                beacon.transform.position = new Vector3(target.X, WallH / 2, target.Z);
            }
            else { ring.SetActive(false); beacon.SetActive(false); }
            int used = 0;
            float carry = 1.2f - Mathf.Repeat(sim.T * 3f, 1.5f);
            for (int k = 0; k + 1 < pts.Count && used < dots.Count; k++)
            {
                float len = Vector3.Distance(pts[k], pts[k + 1]);
                float d = carry;
                for (; d < len && used < dots.Count; d += 1.5f)
                {
                    dots[used].SetActive(true);
                    dots[used++].transform.position = Vector3.Lerp(pts[k], pts[k + 1], d / len);
                }
                carry = d - len;
            }
            for (; used < dots.Count; used++) dots[used].SetActive(false);

            // first person: the camera is my eyes; a small bob stands in for a walk animation
            float step = me.Moving && phase == Phase.Play ? Mathf.Abs(Mathf.Sin(sim.T * 9f)) * 0.07f : 0;
            Cam.transform.position = new Vector3(me.X, EyeHeight + step, me.Z);
            Cam.transform.rotation = Quaternion.Euler(camPitch, camYaw, 0);
        }

        /// <summary>North-up map of the whole airport; first person hides the layout the old top view showed.</summary>
        void DrawMap(Traveller me)
        {
            var port = sim.Port;
            int x0 = int.MaxValue, x1 = int.MinValue, z0 = int.MaxValue, z1 = int.MinValue;
            foreach (var c in port.Chunks)
            {
                x0 = Mathf.Min(x0, c.X); x1 = Mathf.Max(x1, c.X + c.W); z0 = Mathf.Min(z0, c.Z); z1 = Mathf.Max(z1, c.Z + c.D);
            }
            float px = Mathf.Min(14f, 220f / Mathf.Max(1, x1 - x0), 220f / Mathf.Max(1, z1 - z0));
            float mw = (x1 - x0) * px, mh = (z1 - z0) * px;
            float ox = Hud.W - mw - 22, oy = Hud.H - mh - 40;   // stays clear of the launcher's Esc/M line at the bottom
            Hud.Rect(ox - 8, oy - 8, mw + 16, mh + 16, Hud.Panel);
            foreach (var c in port.Chunks)
            {
                Color col = c.T.Zone == Zone.Land ? Prim.Hex("#3a4470") : c.T.Zone == Zone.Security ? Prim.Hex("#7a4a78") : c.T.Zone == Zone.Air ? Prim.Hex("#2f5a80") : Prim.Hex("#2f6a66");
                Hud.Rect(ox + (c.X - x0) * px + 1, oy + (z1 - c.Z - c.D) * px + 1, c.W * px - 2, c.D * px - 2, col);
            }
            float cell = port.Cell;
            if (target != null) Hud.Rect(ox + (target.X / cell - x0) * px - 4, oy + (z1 - target.Z / cell) * px - 4, 8, 8, Color.white);
            for (int i = sim.P.Count - 1; i >= 0; i--)
            {
                var t = sim.P[i];
                if (t.Boarded) continue;
                float sx = ox + (t.X / cell - x0) * px, sy = oy + (z1 - t.Z / cell) * px;
                Hud.Rect(sx - 3, sy - 3, 6, 6, Prim.Hex(PersonHex[i]));
                if (i != 0) continue;
                float yr = camYaw * Mathf.Deg2Rad;   // short tick shows which way I am looking
                for (int k = 1; k <= 3; k++) Hud.Rect(sx + Mathf.Sin(yr) * k * 4 - 1.5f, sy - Mathf.Cos(yr) * k * 4 - 1.5f, 3, 3, Prim.Hex(PersonHex[0]));
            }
        }

        public override void DrawHud()
        {
            if (phase == Phase.Setup) { DrawSetup(); return; }
            float w = Hud.W;
            var me = sim.P[0];
            // labels over places near me
            foreach (var s in sim.Port.Spots)
            {
                if (s.Kind == "closed") { continue; }
                float dist = Mathf.Sqrt((s.X - me.X) * (s.X - me.X) + (s.Z - me.Z) * (s.Z - me.Z));
                if (dist > 22 && s != target) continue;
                var m = me.Todo.Find(x => !x.Done && x.Kind == s.Kind);
                bool mineGate = s.Gate == sim.Gate;
                Color c = s.Gate >= 0 ? (mineGate ? Hud.Good : Hud.Dim) : m != null ? NeedColor(m.Need) : Hud.Dim;
                string text = s.Name + (s.HasQueue ? "  줄 " + Mathf.CeilToInt(s.Queue) + "명" : "");
                Hud.WorldLabel(Cam, new Vector3(s.X, 3.9f, s.Z + 1), text, s == target ? 17 : 14, c, true);   // the lit room is too bright for bare text
                if (m != null && m.Mini == MiniKind.Wait && m.Prog > 0)
                    Hud.WorldLabel(Cam, new Vector3(s.X, 1.2f, s.Z), m.Label + " " + Mathf.CeilToInt(m.Dur - m.Prog) + "초", 16, Hud.Good, true);
            }
            for (int i = 1; i < sim.P.Count; i++)
            {
                var t = sim.P[i];
                if (t.Boarded) continue;
                Vector3 head = new Vector3(t.X, 2.5f, t.Z);
                string tag = "일행" + (sim.P.Count > 2 ? " " + i : "");
                if (t.WorkLabel != null) tag += " · " + t.WorkLabel;
                Hud.WorldLabel(Cam, head, tag, 13, Color.white, true);
                if (t.Say != null) Hud.WorldLabel(Cam, head + Vector3.up * 1.1f, t.Say, 15, Color.white, true);
            }

            if (me.Say != null && !me.Boarded) Hud.Text(me.Say, 0, Hud.H - 140, w, 30, 17, Color.white, TextAnchor.MiddleCenter, true);
            if (phase == Phase.Play && sim.Mini == null) Hud.Rect(w / 2 - 2, Hud.H / 2 - 2, 4, 4, new Color(1, 1, 1, 0.8f));
            DrawMap(me);

            // boarding pass
            float bx = 16, by = 14, bw = 236;
            Color paper = Prim.Hex("#f3efe4"), ink = Prim.Hex("#151a2e"), grey = Prim.Hex("#6b6f80");
            // folded by default: the full list covers a third of the first-person view (Tab opens it)
            float bh = passOpen ? 150 + me.Todo.Count * 46 + 60 : 214;
            Hud.Card(bx, by, bw, bh, paper);
            Hud.Card(bx, by, bw, 46, Prim.Hex("#1d2a55"), false);
            Hud.Rect(bx, by + 24, bw, 22, Prim.Hex("#1d2a55"));
            Hud.Text("탑승권", bx + 14, by + 6, 120, 34, 22, Color.white, TextAnchor.MiddleLeft, true);
            Hud.Text("CG 507", bx + bw - 94, by + 10, 80, 26, 14, Prim.Hex("#c9d3ff"), TextAnchor.MiddleRight);
            bool urgent = sim.Left < sim.Cfg.FinalCall;
            Hud.Text("출발까지", bx + 14, by + 52, 100, 18, 12, grey);
            Hud.Text(Hud.Clock(sim.Left), bx + 14, by + 66, 120, 44, 34, urgent ? Prim.Hex("#d6263f") : ink, TextAnchor.MiddleLeft, true);
            Hud.Text("탑승구", bx + bw - 94, by + 52, 80, 18, 12, grey, TextAnchor.MiddleRight);
            Hud.Text("A" + (sim.Gate + 1), bx + bw - 94, by + 66, 80, 44, 34, sim.GateChanged && sim.BannerT > 0 ? Prim.Hex("#d6263f") : ink, TextAnchor.MiddleRight, true);
            float y = by + 124;
            if (!passOpen)
            {
                Hud.Text("남은 일 " + me.Todo.FindAll(x => !x.Done).Count + "개  ·  Tab 펼치기", bx + 14, y - 4, bw - 28, 24, 15, ink, TextAnchor.MiddleLeft, true);
                y += 30;
            }
            else foreach (var m in me.Todo)
            {
                Hud.Rect(bx + 12, y, 18, 18, m.Done ? Prim.Hex("#2f9e5b") : Prim.Hex("#9a9482"));
                if (!m.Done) Hud.Rect(bx + 14, y + 2, 14, 14, Color.white);
                Hud.Text(m.Label, bx + 38, y - 4, 130, 24, 16, m.Done ? Prim.Hex("#8a8676") : ink, TextAnchor.MiddleLeft, true);
                Hud.Rect(bx + bw - 54, y, 42, 18, NeedColor(m.Need));
                Hud.Text(NeedTag(m.Need), bx + bw - 54, y, 42, 18, 11, Color.black, TextAnchor.MiddleCenter, true);
                string sub = "";
                if (m.Done) sub = m.Need == Need.Both ? "다 같이 완료" : m.By == 0 ? "내가 완료" : "일행이 완료";
                else if (m.Need == Need.Shared) sub = m.Claim == 0 ? "내가 맡음" : m.Claim > 0 ? (sim.P[m.Claim].WorkLabel == m.Label ? "일행이 하는 중" : "일행이 맡음") : "아직 아무도 안 맡음";
                else if (m.Need == Need.Both) sub = "모두 같은 자리에";
                else if (m.Id == "sec") sub = "지나면 못 돌아옴";
                Hud.Text(sub, bx + 38, y + 18, 180, 18, 11, grey);
                y += 46;
            }
            Hud.Text("체력 (Shift 달리기)", bx + 14, y + 4, 200, 18, 12, grey);
            Hud.Bar(bx + 14, y + 26, bw - 28, 10, me.Stamina / 100f, Prim.Hex("#d8d2c0"), me.Stamina < 25 ? Prim.Hex("#d6263f") : Prim.Hex("#1d2a55"));

            // objective: one centred card at the top, with the distance marker out in the world
            float ow = Mathf.Min(720f, w - 560f), ox = (w - ow) / 2;
            Hud.Card(ox, 14, ow, 62, Hud.Panel, target != null ? Hud.Good : Hud.Dim);
            Hud.Text("지금 할 일", ox + 24, 18, 200, 20, 12, Hud.Dim);
            Hud.Text(hint, ox + 24, 34, ow - 40, 36, 20, Hud.Ink, TextAnchor.MiddleLeft, true);
            Hud.Text("공항 번호 " + sim.Port.Seed + "   ·   Tab 탑승권   ·   P 일시정지   ·   R 다시", 16, Hud.H - 26, 500, 22, 12, Hud.Dim, TextAnchor.MiddleLeft);
            if (target != null && !me.Boarded && phase == Phase.Play && sim.Mini == null)
            {
                float far = Mathf.Sqrt((target.X - me.X) * (target.X - me.X) + (target.Z - me.Z) * (target.Z - me.Z));
                Hud.Waypoint(Cam, new Vector3(target.X, 2.3f, target.Z), Mathf.RoundToInt(far) + "m", Hud.Good, bx + bw, by + bh, 130, 160);
            }
            if (sim.ToastT > 0)
            {
                Hud.Rect(w / 2 - 300, Hud.H - 90, 600, 36, new Color(0.84f, 0.15f, 0.25f, 0.95f));
                Hud.Text(sim.Toast, w / 2 - 300, Hud.H - 90, 600, 36, 16, Color.white, TextAnchor.MiddleCenter, true);
            }
            if (sim.BannerT > 0)
            {
                Hud.Card(w / 2 - 320, 90, 640, 48, Hud.Warn);
                Hud.Text(sim.Banner, w / 2 - 320, 90, 640, 48, 21, Prim.Hex("#2a1c00"), TextAnchor.MiddleCenter, true);
            }
            if (urgent && phase == Phase.Play)
            {
                Color rc = new Color(0.84f, 0.15f, 0.25f, 0.35f + 0.3f * Mathf.Sin(sim.T * 8));
                Hud.Rect(0, 0, w, 6, rc); Hud.Rect(0, Hud.H - 6, w, 6, rc); Hud.Rect(0, 0, 6, Hud.H, rc); Hud.Rect(w - 6, 0, 6, Hud.H, rc);
            }
            if (sim.Mini != null) DrawMini(w);
            if (paused) Hud.Text("일시정지 (P로 계속)", 0, 320, w, 60, 40, Hud.Ink, TextAnchor.MiddleCenter, true);
            if (phase == Phase.End) DrawEnd();
        }

        void DrawMini(float w)
        {
            var mi = sim.Mini;
            var m = mi.M;
            float mw = 460, mh = 160, x = (w - mw) / 2 + (mi.Err > 0 ? Random.Range(-6f, 6f) : 0), y = Hud.H - 290;
            Hud.Card(x - 3, y - 3, mw + 6, mh + 6, NeedColor(m.Need));
            Hud.Rect(x, y, mw, mh, new Color(0.04f, 0.05f, 0.1f, 0.97f));
            Hud.Text(m.Label, x + 20, y + 10, 260, 30, 21, Color.white, TextAnchor.MiddleLeft, true);
            Hud.Text("X 나오기", x + mw - 120, y + 12, 100, 24, 13, Hud.Dim, TextAnchor.MiddleRight);
            Color dark = new Color(0.14f, 0.16f, 0.27f);
            if (mi.Queueing)
            {
                Hud.Text("줄 서는 중  " + mi.Wait.ToString("0.0") + "초", x + 20, y + 52, 300, 26, 17, Hud.Ink);
                int n = Mathf.CeilToInt(mi.Wait / sim.Cfg.QueueSec);
                for (int j = 0; j < n; j++) Hud.Rect(x + 24 + j * 30, y + 100, 20, 30, Prim.Hex("#565d80"));
                Hud.Rect(x + 24 + n * 30, y + 100, 20, 30, Prim.Hex("#39d5ff"));
            }
            else if (m.Mini == MiniKind.Seq)
            {
                string what = m.Id == "ck" ? "여권과 짐을 순서대로 올리기 (방향키)" : m.Id == "exch" ? "지폐를 순서대로 세기 (방향키)" : "순서대로 받기 (방향키)";
                Hud.Text(what, x + 20, y + 46, 420, 24, 15, Hud.Ink);
                for (int j = 0; j < mi.Seq.Length; j++)
                {
                    Hud.Rect(x + 20 + j * 62, y + 82, 52, 52, j < mi.Index ? Prim.Hex("#2f9e5b") : j == mi.Index ? Hud.Warn : dark);
                    Hud.Text(Arrow[mi.Seq[j]], x + 20 + j * 62, y + 82, 52, 52, 28, j == mi.Index ? Color.black : Color.white, TextAnchor.MiddleCenter, true);
                }
            }
            else if (m.Mini == MiniKind.Timing)
            {
                Hud.Text(m.Need == Need.Both ? "다 같이 웃을 때 Space로 찰칵" : "표시가 초록 칸에 올 때 Space (" + mi.Hits + "/2)", x + 20, y + 46, 420, 24, 15, Hud.Ink);
                Hud.Rect(x + 20, y + 92, mw - 40, 26, dark);
                Hud.Rect(x + 20 + (mw - 40) * 0.37f, y + 92, (mw - 40) * 0.26f, 26, Prim.Hex("#2f9e5b"));
                Hud.Rect(x + 20 + (mw - 52) * sim.TimingPos(), y + 86, 12, 38, Color.white);
            }
            else if (m.Mini == MiniKind.Mash)
            {
                Hud.Text("Space를 연타하기", x + 20, y + 46, 420, 24, 15, Hud.Ink);
                Hud.Bar(x + 20, y + 92, mw - 40, 26, mi.Taps / (float)FinalCallSim.TapsNeeded, dark, Hud.Good);
            }
        }

        void DrawEnd()
        {
            var rows = new List<string> { "누가 · 끝낸 일 · 탑승" };
            var rest = new List<Mission>();
            for (int i = 0; i < sim.P.Count; i++)
            {
                var t = sim.P[i];
                rows.Add((i == 0 ? "나" : "일행 " + i) + " · " + t.Count + "개 · " + (t.Boarded ? "탑승" : "못 탐"));
                rest.AddRange(sim.Leftover(t));
            }
            string sub;
            if (sim.Won) sub = new string('★', sim.Stars()) + new string('☆', 3 - sim.Stars()) + "  출발 " + Mathf.FloorToInt(sim.Left) + "초 전에 모두 탔습니다.";
            else
            {
                sub = rest.Count > 0 ? "끝내지 못한 일: " + FinalCallSim.Labels(rest) + "." : "할 일은 다 했지만 탑승구에 늦었습니다.";
                if (rest.Exists(m => m.Landside && m.Id != "sec") && sim.P.Exists(p => p.PastSecurity)) sub += " 보안검색을 지난 뒤라 되돌아갈 수 없었습니다.";
            }
            int r = EndPanel(sim.Won ? "탑승 완료!" : "비행기를 놓쳤습니다", sub, rows.ToArray(), sim.Won ? Hud.Good : Hud.Bad);
            if (r == 1) Begin();
            if (r == 2) { ClearWorld(); phase = Phase.Setup; }
        }

        void DrawSetup()
        {
            float w = Hud.W, x = (w - 760) / 2, y = 70;
            Hud.Rect(x, y, 760, 560, Hud.Panel);
            Hud.Rect(x + 16, y, 760 - 32, 5, Prim.Hex("#39d5ff"));
            Hud.Text("파이널 콜", x, y + 22, 760, 50, 38, Prim.Hex("#39d5ff"), TextAnchor.MiddleCenter, true);
            Hud.Text("출발 3분 30초 전, 매번 새로 만들어지는 공항입니다. 탑승권의 할 일을 일행과 나눠 끝내고 모두 탑승구에 가야 합니다. 보안검색을 지나면 되돌아갈 수 없습니다.",
                x + 40, y + 84, 680, 80, 17, Hud.Ink);
            Hud.Text("공항 번호 (같은 번호면 같은 공항)", x + 40, y + 180, 320, 24, 15, Hud.Dim);
            seedText = Hud.Field(x + 40, y + 210, 160, 40, seedText, 6);
            if (Hud.Button(x + 215, y + 210, 130, 40, "새 번호", 16)) seedText = Random.Range(1, 9999).ToString();
            Hud.Text("인원 (나 + 컴퓨터 일행)", x + 420, y + 180, 300, 24, 15, Hud.Dim);
            for (int n = 2; n <= 4; n++)
                if (Hud.Toggle(x + 420 + (n - 2) * 100, y + 210, 90, 40, n + "명", travellers == n)) travellers = n;
            Hud.Text("1인칭 시점입니다. 마우스로 둘러보고 WASD로 걷습니다 (Shift 달리기)\n마우스 없이도 됩니다: 방향키 위/아래로 걷고 좌/우 또는 Q/E로 돕니다\nSpace 일하기, Tab 탑승권 펼치기. 창이 뜨면 안내대로 누르고 X로 나옵니다\n바닥의 흰 점선과 하얀 빛기둥이 다음 장소, 오른쪽 아래 지도가 전체 공항입니다",
                x + 40, y + 280, 680, 130, 16, Hud.Ink);
            if (Hud.Button(x + 230, y + 460, 300, 60, "입장 (Enter)", 24)) Begin();
        }
    }
}
