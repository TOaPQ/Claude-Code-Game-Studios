// PROTOTYPE - NOT FOR PRODUCTION
// Question: do the three party-game concepts hold up in 3D with primitive-only art? Date: 2026-11-29
using System.Collections.Generic;
using UnityEngine;
using PartyTrio.Core;

namespace PartyTrio.TteRiding
{
    /// <summary>
    /// 떼라이딩: draws RideSim as a downhill race course at dusk with a low chase camera: taped dirt track through
    /// forest, berms, rock garden, jumps, rollers, a skinny bridge over a gully, a drop, a stream and a cliff road.
    /// Riders are fixed seated shapes; cranks, lean and wheels are turned in code.
    /// </summary>
    public class TteRidingGame : MiniGame
    {
        enum Phase { Setup, Play, End }

        const float Fwd = 0.5f;         // road units to metres along the course (was 1/3: the bike now really covers half again as much ground)
        const float Side = 1f / 20f;    // lateral units to metres
        const float Curve = 0.19f;      // how strongly the course centre line bends on screen (scaled with Fwd so bends keep their angle)
        const float SlopeGrade = 0.08f;      // metres of height per metre on a slope
        const float DropH = 2.4f, RollerH = 2.2f, BankTan = 0.45f;
        const float Step = 6f, ChunkLen = 120f;   // course built in 3 m slabs, grouped in 60 m chunks that are hidden when far away
        const float FixedDt = 1f / 60f;

        static readonly string[] RoleName = { "조향", "동력", "균형" };
        static readonly string[] RoleHex = { "#ff5d73", "#ffc145", "#4de0c1" };
        static readonly string[] RiderModels = { "rider", "rider_b", "rider_c" };
        static readonly string[] TreeModels = { "tree", "tree_pine", "tree_fat" };
        static readonly string[] RoleDesc =
        {
            "← → 핸들. 뱅크 커브는 바깥 벽을 타고, 바위 정원은 빈 줄로, 외나무 다리는 가운데로. 점프대에 줄을 맞추고 쓰러진 나무와 사슴을 피합니다.",
            "Space를 꾹 누르면 힘껏 밟아 빨라지지만 다리가 닳습니다. 오르막과 직선에 힘을 쓰고, 급커브 앞에서는 힘을 빼고, 둔덕은 내려갈 때만 밟으세요.",
            "맨 뒷자리. ↑ ↓ 체중을 앞뒤로(오르막은 앞, 바위·드롭·급경사는 뒤). Space로 다 같이 자전거를 들어 통나무와 바위를 넘고, 점프대 끝에서 누르면 더 높이 뜹니다.",
        };

        Phase phase = Phase.Setup;
        int role;
        bool paused;
        RideSim sim;
        float acc, wheelSpin, shake;
        float[] heights;
        Transform bike, trail;
        bool wheelModel;
        readonly List<Transform> cranks = new List<Transform>();
        readonly List<Transform> wheels = new List<Transform>();
        readonly List<GameObject> marks = new List<GameObject>();
        readonly List<Transform> hazT = new List<Transform>();
        float flipShown, leanShown;
        readonly List<Transform> riders = new List<Transform>();
        readonly List<float> riderZ = new List<float>();
        readonly List<Transform> hazShadow = new List<Transform>();
        Vector3 camPos;
        readonly List<Transform> chunks = new List<Transform>();
        readonly List<float> dropAt = new List<float>();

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

        /// <summary>World position of a point on the course: s along it, d sideways. Includes rollers, drops and berm banking.</summary>
        Vector3 Pos(float s, float d)
        {
            float fi = Mathf.Clamp(s + 240, 0, (heights.Length - 2) * 12f) / 12f;
            int i = Mathf.Min((int)fi, heights.Length - 2);
            float y = Mathf.Lerp(heights[i], heights[i + 1], fi - i);
            foreach (float da in dropAt) if (s > da) y -= DropH;
            float ph = sim.RollerPhase(s);
            if (ph >= 0) y += RollerH * Mathf.Sin(ph * Mathf.PI);
            var sec = sim.SectionAt(s);
            if (sec.Kind == SectionKind.Berms)
            {
                // a berm leans the outside of the corner up like a wall
                float dx = sim.RoadDX(s), hw = sim.Cfg.HalfWidth;
                float k = BankTan * Mathf.Clamp01(Mathf.Abs(dx) / 2.5f);
                y += k * (Mathf.Sign(dx) * Mathf.Clamp(d, -hw - 12, hw + 12) + hw + 12) * Side;
            }
            return new Vector3(sim.RoadX(s) * Curve + d * Side, y, s * Fwd);
        }

        /// <summary>A flat slab of the course between s0 and s1 and between sideways d0 and d1, following the ground.</summary>
        GameObject Strip(Transform parent, string name, float s0, float s1, float d0, float d1, float thick, Color c, Texture2D tex = null, float tile = 1f)
        {
            Vector3 a0 = Pos(s0, d0), a1 = Pos(s0, d1), b0 = Pos(s1, d0), b1 = Pos(s1, d1);
            Vector3 fwd = (b0 + b1 - a0 - a1) * 0.5f, right = (a1 + b1 - a0 - b0) * 0.5f;
            var go = Prim.Box(parent, name, Vector3.zero, Vector3.one, c);
            if (tex != null) Look.Skin(go, c, tex, tile, tile);
            var t = go.transform;
            t.position = (a0 + a1 + b0 + b1) * 0.25f + Vector3.down * thick * 0.5f;
            t.rotation = Quaternion.LookRotation(fwd, Vector3.Cross(fwd, right));
            t.localScale = new Vector3(right.magnitude, thick, fwd.magnitude + 0.12f);
            return go;
        }

        Transform ChunkFor(float s)
        {
            int k = Mathf.Max(0, (int)((s + 240) / ChunkLen));
            while (chunks.Count <= k)
            {
                var t = new GameObject("chunk").transform;
                t.SetParent(transform, false);
                chunks.Add(t);
            }
            return chunks[k];
        }

        void Begin()
        {
            ClearWorld();
            cranks.Clear(); wheels.Clear(); riders.Clear(); riderZ.Clear(); marks.Clear(); hazT.Clear(); hazShadow.Clear(); chunks.Clear(); dropAt.Clear();
            sim = new RideSim(new RideConfig(), role, Random.Range(1, 99999));
            sim.OnEvent = OnSimEvent;
            foreach (var h in sim.Hazards) if (h.Kind == HazardKind.Drop) dropAt.Add(h.S);
            int n = (int)((sim.Cfg.Length + 600) / 12f) + 2;
            heights = new float[n];
            for (int i = 1; i < n; i++) heights[i] = heights[i - 1] + sim.SlopeAt((i - 1) * 12f - 240) * SlopeGrade * 12f * Fwd;
            BuildWorld();
            acc = 0; paused = false;
            camPos = Pos(0, 0) + new Vector3(0, 3, -7);
            phase = Phase.Play;
        }

        void OnSimEvent(string e)
        {
            if (e == "crash") { shake = 0.7f; Sfx.Beep(90, 0.4f, 0.45f); }
            else if (e == "lean") Sfx.Beep(520, 0.04f, 0.15f);
            else if (e == "hop") Sfx.Beep(660, 0.06f, 0.18f);
            else if (e == "tired") Sfx.Beep(200, 0.3f, 0.25f);
            else if (e == "jump") { Sfx.Beep(520, 0.1f, 0.3f); Sfx.Beep(780, 0.15f, 0.3f); }
            else if (e == "drop") Sfx.Beep(420, 0.12f, 0.25f);
            else if (e == "trick-ok") Sfx.Beep(1040, 0.06f, 0.25f);
            else if (e == "trick-bad") Sfx.Beep(160, 0.12f, 0.25f);
            else if (e == "trick-perfect") { Sfx.Beep(880, 0.12f, 0.35f); Sfx.Beep(1320, 0.25f, 0.35f); shake = 0.3f; }
            else if (e == "trick-half") Sfx.Beep(880, 0.15f, 0.3f);
            else if (e == "land") { Sfx.Beep(240, 0.08f, 0.2f); shake = Mathf.Max(shake, 0.25f); }
            else if (e == "bump") { Sfx.Beep(150, 0.08f, 0.25f); shake = Mathf.Max(shake, 0.35f); }
            else if (e == "splash") { Sfx.Beep(300, 0.2f, 0.2f); shake = Mathf.Max(shake, 0.2f); }
            else if (e == "section") Sfx.Beep(700, 0.06f, 0.15f);
            else if (e == "boost") Sfx.Beep(1320, 0.2f, 0.25f);
            else if (e == "dodge") Sfx.Beep(1180, 0.05f, 0.12f);
        }

        static readonly string[] SectionHex =
        {
            "#ffc145", "#7df9ff", "#ff8a3d", "#b9a38a", "#ff5d73", "#ff5d73", "#4de0c1", "#c79a5b",
            "#ff5db1", "#5bd16a", "#ffc145", "#39d5ff", "#ff5d73", "#ff8a3d", "#a89cc8", "#ff5d73", "#4de0c1",
        };

        void BuildWorld()
        {
            var cfg = sim.Cfg;
            float hw = cfg.HalfWidth;
            var rng = new System.Random(5);
            float lowest = 0;
            Color dirt = Prim.Hex("#6b4a32"), dirtDark = Prim.Hex("#553a28"), grass = Prim.Hex("#2f4a2c"), grass2 = Prim.Hex("#38552f");
            Color rock = Prim.Hex("#4b4450"), cliff = Prim.Hex("#3a3442"), wood = Prim.Hex("#8a6038"), tapeR = Prim.Hex("#ff3b4e"), tapeW = Prim.Hex("#f4f4f8");
            int idx = 0;
            for (float s = -60; s < cfg.Length + 200; s += Step, idx++)
            {
                var root = ChunkFor(s);
                var sec = s < 0 ? sim.Sections[0] : sim.SectionAt(s);
                float s1 = s + Step;
                lowest = Mathf.Min(lowest, Pos(s, 0).y);
                bool bridge = sim.WidthAt(s) < hw && sim.WidthAt(s1) < hw;
                bool cliffSide = sec.Kind == SectionKind.Cliff && s >= 0;
                bool crowd = s < 130 || s > cfg.Length - 170;
                // riding surface: packed dirt, a darker racing line in the middle, wooden planks on the skinny bridge
                if (bridge)
                {
                    float bh = cfg.BridgeHalf;
                    Strip(root, "plank", s, s1, -bh, bh, 0.25f, idx % 2 == 0 ? wood : Prim.Hex("#7a5430"), Look.Panels, 1);
                    for (int k = -1; k <= 1; k += 2)
                    {
                        Prim.Stretch(Prim.Box(root, "brail", Vector3.zero, Vector3.one, Prim.Hex("#5e4128")).transform, Pos(s, k * (bh + 3)) + Vector3.up * 0.25f, Pos(s1, k * (bh + 3)) + Vector3.up * 0.25f, 0.14f);
                        if (idx % 2 == 0) Prim.Box(root, "pillar", Pos(s, k * bh) + Vector3.down * 4f, new Vector3(0.3f, 8f, 0.3f), Prim.Hex("#4a3320"));
                    }
                    // the gully under the bridge
                    Strip(root, "gully", s, s1, -hw - 300, hw + 300, 1f, Prim.Hex("#141420")).transform.position += Vector3.down * 9f;
                }
                else
                {
                    Strip(root, "dirt", s, s1, -hw - 8, hw + 8, 0.3f, idx % 3 == 0 ? dirtDark : dirt, Look.Asphalt, 2);
                }
                // course tape on short posts both sides, red and white
                float tapeD = (bridge ? cfg.BridgeHalf + 3 : hw + 12);
                for (int k = -1; k <= 1; k += 2)
                {
                    if (bridge) continue;
                    Vector3 pa = Pos(s, k * tapeD), pb = Pos(s1, k * tapeD);
                    if (idx % 2 == 0) Prim.Box(root, "stake", pa + Vector3.up * 0.5f, new Vector3(0.07f, 1f, 0.07f), Prim.Hex("#d9dcec"));
                    Prim.Stretch(Prim.Box(root, "tape", Vector3.zero, Vector3.one, idx % 2 == 0 ? tapeR : tapeW, 0.3f).transform, pa + Vector3.up * 0.9f, pb + Vector3.up * 0.9f, 0.05f);
                }
                // what is beside the course: hillside forest, a cliff road, or the crowd at the start and finish
                for (int k = -1; k <= 1; k += 2)
                {
                    if (bridge) continue;
                    if (cliffSide && k < 0)
                    {
                        Vector3 foot = Pos(s + Step / 2, -hw - 30);
                        float wh = 7 + (float)rng.NextDouble() * 5;
                        var wall = Look.Skin(Prim.Box(root, "wall", foot + Vector3.left * 2.5f + Vector3.up * (wh / 2 - 0.5f), new Vector3(5f, wh, Step * Fwd + 0.2f), rock), rock, Look.Concrete, 1, wh / 4).transform;
                        wall.rotation = Quaternion.LookRotation(Pos(s1, 0) - Pos(s, 0));
                        if (idx % 3 == 0) Models.Spawn(root, "rock_tall", foot + Vector3.down * 0.3f, Color.white, idx * 61f);
                        continue;
                    }
                    if (cliffSide && k > 0)
                    {
                        Prim.Stretch(Prim.Box(root, "rail", Vector3.zero, Vector3.one, Prim.Hex("#d9dcec"), 0.2f).transform, Pos(s, hw + 30) + Vector3.up * 0.75f, Pos(s1, hw + 30) + Vector3.up * 0.75f, 0.12f);
                        Prim.Box(root, "post", Pos(s, hw + 30) + Vector3.up * 0.4f, new Vector3(0.12f, 0.8f, 0.12f), Prim.Hex("#8a90ad"));
                        var drop = Look.Skin(Strip(root, "drop", s, s1, hw + 32, hw + 700, 1f, cliff), cliff, Look.Concrete, 6, 1).transform;
                        drop.position += Vector3.down * 14f;
                        continue;
                    }
                    if (idx % 2 == 0 || sim.WidthAt(s - Step) < hw) Strip(root, "ground", s, s1 + Step, k < 0 ? -hw - 900 : hw + 8, k < 0 ? -hw - 8 : hw + 900, 0.6f, idx % 4 == 0 ? grass : grass2);
                    if (crowd)
                    {
                        // spectators two deep behind the tape, facing the course
                        for (int q = 0; q < 2; q++)
                        {
                            Vector3 sp = Pos(s + (float)rng.NextDouble() * Step, k * (tapeD + 18 + q * 22));
                            var pr = Prim.Person(root, "fan" + idx + q + k, Color.HSVToRGB((float)rng.NextDouble(), 0.6f, 0.9f), false);
                            pr.position = sp;
                            pr.rotation = Quaternion.Euler(0, k > 0 ? -90 : 90, 0) * Quaternion.Euler(0, (float)rng.NextDouble() * 50 - 25, 0);
                        }
                        continue;
                    }
                    // trees close to the tape: they are what makes the speed show
                    if (rng.NextDouble() < 0.7)
                    {
                        float off = tapeD + 24 + (float)rng.NextDouble() * 70;
                        Models.Spawn(root, TreeModels[(idx + k + 3) % TreeModels.Length], Pos(s + (float)rng.NextDouble() * Step, k * off) + Vector3.down * 0.1f, Color.white, (float)rng.NextDouble() * 360f);
                    }
                    if (rng.NextDouble() < 0.35)
                        Models.Spawn(root, "tree_pine", Pos(s, k * (tapeD + 100 + (float)rng.NextDouble() * 160)), Color.white, idx * 47f);
                    if (rng.NextDouble() < 0.12)
                        Models.Spawn(root, rng.NextDouble() < 0.5 ? "rock" : "stump", Pos(s, k * (tapeD + 26 + (float)rng.NextDouble() * 30)), Color.white, idx * 31f);
                }
            }
            // each course piece starts under a coloured arch, so you see the pieces flash past
            for (int i = 1; i < sim.Sections.Count; i++)
            {
                var sec = sim.Sections[i];
                var root = ChunkFor(sec.S);
                float d = sim.Cfg.HalfWidth + 90;   // posts well outside the camera's widest line
                Color c = Prim.Hex(SectionHex[(int)sec.Kind % SectionHex.Length]);
                Vector3 l = Pos(sec.S, -d), r = Pos(sec.S, d);
                float ah = 7f + Mathf.Max(0, Mathf.Max(l.y, r.y) - Mathf.Min(l.y, r.y));   // above the high side of a berm too
                float baseY = Mathf.Min(l.y, r.y);
                Prim.Box(root, "archL", new Vector3(l.x, baseY + ah / 2, l.z), new Vector3(0.25f, ah, 0.25f), Prim.Hex("#d9dcec"));
                Prim.Box(root, "archR", new Vector3(r.x, baseY + ah / 2, r.z), new Vector3(0.25f, ah, 0.25f), Prim.Hex("#d9dcec"));
                var top = Prim.Box(root, "banner", Vector3.zero, Vector3.one, c, 0.5f).transform;
                Prim.Stretch(top, new Vector3(l.x, baseY + ah - 0.3f, l.z), new Vector3(r.x, baseY + ah - 0.3f, r.z), 0.7f);
                top.localScale = new Vector3(0.12f, 0.9f, top.localScale.z);
            }
            // A/B split: tape down the middle, an orange A board on the jump side and a blue B board on the rough side
            foreach (var sec in sim.Sections)
            {
                if (sec.Kind != SectionKind.Split) continue;
                for (float s = sec.S + 30; s < sec.End - 30; s += Step)
                {
                    var root = ChunkFor(s);
                    Prim.Box(root, "stake", Pos(s, 0) + Vector3.up * 0.5f, new Vector3(0.07f, 1f, 0.07f), Prim.Hex("#d9dcec"));
                    Prim.Stretch(Prim.Box(root, "tape", Vector3.zero, Vector3.one, ((int)(s / Step)) % 2 == 0 ? tapeR : tapeW, 0.3f).transform, Pos(s, 0) + Vector3.up * 0.9f, Pos(s + Step, 0) + Vector3.up * 0.9f, 0.05f);
                }
                var rt = ChunkFor(sec.S + 20);
                float bd = hw + 26;
                Prim.Box(rt, "boardA", Pos(sec.S + 10, sec.Side * bd) + Vector3.up * 2.2f, new Vector3(1.2f, 0.9f, 0.1f), Prim.Hex("#ff8a3d"), 0.25f);
                Prim.Box(rt, "boardB", Pos(sec.S + 10, -sec.Side * bd) + Vector3.up * 2.2f, new Vector3(1.2f, 0.9f, 0.1f), Prim.Hex("#39d5ff"), 0.25f);
                for (int k = -1; k <= 1; k += 2) Prim.Box(rt, "boardPole", Pos(sec.S + 10, k * bd) + Vector3.up * 1.1f, new Vector3(0.1f, 2.2f, 0.1f), Prim.Hex("#8a90ad"));
            }
            // spectators by the jumps and the drop
            foreach (var h in sim.Hazards)
            {
                if (h.Kind != HazardKind.Ramp && h.Kind != HazardKind.Drop) continue;
                for (int q = 0; q < 8; q++)
                {
                    int k = q % 2 == 0 ? -1 : 1;
                    float ss = h.S - 30 + q * 9;
                    if (sim.WidthAt(ss) < hw) continue;
                    var pr = Prim.Person(ChunkFor(ss), "fanJ" + q, Color.HSVToRGB((float)rng.NextDouble(), 0.6f, 0.9f), false);
                    pr.position = Pos(ss, k * (hw + 30 + (float)rng.NextDouble() * 20));
                    pr.rotation = Quaternion.Euler(0, k > 0 ? -90 : 90, 0);
                }
            }
            // a base far below for any gap, and a ring of far peaks
            Look.Skin(Prim.Box(transform, "valley", new Vector3(0, lowest - 40, cfg.Length * Fwd / 2), new Vector3(2400, 1, cfg.Length * Fwd + 1400), Prim.Hex("#1b2430")), Prim.Hex("#1b2430"), Look.Concrete, 60, 60);
            for (int i = 0; i < 30; i++)
            {
                float t = i / 30f, z = -150 + t * (cfg.Length * Fwd + 350), side = i % 2 == 0 ? 1 : -1;
                float x = sim.RoadX(z / Fwd) * Curve + side * (260 + (float)rng.NextDouble() * 200);
                float hgt = 110 + (float)rng.NextDouble() * 140, wid = hgt * (1.1f + (float)rng.NextDouble() * 0.6f);
                var m = Models.Spawn(transform, "mountain", new Vector3(x, lowest - 40, z), Color.white, i * 33f);
                if (m != null) m.transform.localScale = new Vector3(wid, hgt, wid);
            }
            // start hut and finish gate
            var st = ChunkFor(0);
            Prim.Box(st, "startHut", Pos(-40, 0) + Vector3.up * 1.6f, new Vector3((hw + 12) * 2 * Side, 3.2f, 3f), wood);
            var fr = ChunkFor(cfg.Length);
            for (int i = 0; i < 10; i++)
                Prim.Box(fr, "finish", Pos(cfg.Length, (i - 4.5f) * hw * 0.2f) + Vector3.up * 0.04f, new Vector3(hw * 0.2f * Side, 0.05f, 1.2f), i % 2 == 0 ? Color.white : Prim.Hex("#222222"), i % 2 == 0 ? 0.8f : 0f);
            var gateL = Pos(cfg.Length, -hw - 12); var gateR = Pos(cfg.Length, hw + 12);
            Prim.Box(fr, "gateL", gateL + Vector3.up * 3, new Vector3(0.4f, 6, 0.4f), Hud.Good, 1.5f);
            Prim.Box(fr, "gateR", gateR + Vector3.up * 3, new Vector3(0.4f, 6, 0.4f), Hud.Good, 1.5f);
            Prim.Box(fr, "gateTop", (gateL + gateR) / 2 + Vector3.up * 6, new Vector3((hw + 12) * 2 * Side + 0.4f, 0.5f, 0.4f), Hud.Good, 1.5f);

            BuildHazards();
            BuildBike();
        }

        void BuildHazards()
        {
            var root = transform;
            foreach (var h in sim.Hazards)
            {
                var t = new GameObject("hazard").transform;
                t.SetParent(root, false);
                hazT.Add(t);
                Transform shadow = null;
                switch (h.Kind)
                {
                    case HazardKind.Rock:
                        if (Models.Spawn(t, "rock", Vector3.zero, Color.white) == null)
                            Prim.Ball(t, "rock", new Vector3(0, 0.7f, 0), 1.6f, Prim.Hex("#6a6270"));
                        shadow = Prim.Cyl(root, "rockShadow", Vector3.zero, 1f, 0.03f, new Color(0.05f, 0.04f, 0.08f)).transform;
                        break;
                    case HazardKind.Stone:
                    {
                        var m = Models.Spawn(t, "rock", Vector3.zero, Color.white, h.S * 37f);
                        if (m != null) m.transform.localScale = Vector3.one * 0.55f;
                        else Prim.Ball(t, "stone", new Vector3(0, 0.3f, 0), 0.8f, Prim.Hex("#6a6270"));
                        break;
                    }
                    case HazardKind.Animal:
                        if (Models.Spawn(t, "deer", Vector3.zero, Color.white, h.V > 0 ? 90f : -90f) == null)
                            Prim.Box(t, "deer", new Vector3(0, 0.9f, 0), new Vector3(1.4f, 0.9f, 0.5f), Prim.Hex("#a8683a"));
                        break;
                    case HazardKind.Tree:
                    {
                        float side = Mathf.Sign(h.D);
                        var pine = Models.Spawn(t, "tree_pine", new Vector3(side * (h.W * 2 - 14) * Side * 0.5f, 0.6f, 0), Color.white);
                        if (pine != null) pine.transform.localRotation = Quaternion.Euler(0, 0, side * 90f);
                        else Prim.Box(t, "trunk", new Vector3(0, 0.5f, 0), new Vector3(h.W * 2 * Side, 0.6f, 0.6f), Prim.Hex("#5a4630"));
                        Models.Spawn(t, "stump", new Vector3(side * (h.W * Side + 0.6f), 0, 0.6f), Color.white);
                        break;
                    }
                    case HazardKind.Ramp:
                    {
                        // a wooden kicker with hazard stripes on its sides and a bright lip
                        float rw = h.W * 2 * Side;
                        var deck = Prim.Box(t, "ramp", new Vector3(0, 0.55f, 0), new Vector3(rw, 0.18f, 4.2f), Prim.Hex("#b07a45")).transform;
                        deck.localRotation = Quaternion.Euler(-15f, 0, 0);
                        Prim.Box(t, "lip", new Vector3(0, 1.1f, 2.0f), new Vector3(rw, 0.12f, 0.25f), Prim.Hex("#ffc145"), 1.2f);
                        Prim.Box(t, "dirt", new Vector3(0, 0.3f, -0.4f), new Vector3(rw + 0.6f, 0.6f, 3.4f), Prim.Hex("#6b4a32"));
                        for (int k = -1; k <= 1; k += 2)
                            for (int q = 0; q < 4; q++)
                                Prim.Box(t, "stripe", new Vector3(k * rw / 2, 0.25f + q * 0.001f, -1.5f + q * 1.0f), new Vector3(0.1f, 0.5f + q * 0.25f, 0.9f), q % 2 == 0 ? Prim.Hex("#ffc145") : Prim.Hex("#1c1c24"), 0.3f);
                        Prim.Box(t, "flag", new Vector3(-rw / 2 - 0.3f, 1.4f, 2f), new Vector3(0.08f, 2.8f, 0.08f), Prim.Hex("#8a90ad"));
                        Prim.Box(t, "flag", new Vector3(rw / 2 + 0.3f, 1.4f, 2f), new Vector3(0.08f, 2.8f, 0.08f), Prim.Hex("#8a90ad"));
                        Prim.Box(t, "pennant", new Vector3(-rw / 2 - 0.05f, 2.6f, 2f), new Vector3(0.5f, 0.35f, 0.04f), Prim.Hex("#ff5d73"), 1f);
                        Prim.Box(t, "pennant", new Vector3(rw / 2 + 0.55f, 2.6f, 2f), new Vector3(0.5f, 0.35f, 0.04f), Prim.Hex("#39d5ff"), 1f);
                        break;
                    }
                    case HazardKind.Drop:
                    {
                        // a rock ledge: the course falls away by DropH; a yellow line marks the lip
                        float rw = (sim.Cfg.HalfWidth + 12) * 2 * Side;
                        Prim.Box(t, "face", new Vector3(0, -DropH / 2, 0.3f), new Vector3(rw, DropH, 0.6f), Prim.Hex("#4b4450"));
                        Prim.Box(t, "lip", new Vector3(0, 0.03f, -0.1f), new Vector3(rw, 0.06f, 0.3f), Prim.Hex("#ffc145"), 1.2f);
                        Models.Spawn(t, "rock_tall", new Vector3(-rw / 2 - 1.2f, -DropH, 0.8f), Color.white);
                        Models.Spawn(t, "rock_tall", new Vector3(rw / 2 + 1.2f, -DropH, 0.8f), Color.white, 120f);
                        break;
                    }
                    case HazardKind.Water:
                    {
                        float rw = (sim.Cfg.HalfWidth + 40) * 2 * Side, len = h.Len * 2 * Fwd;
                        Prim.Box(t, "water", new Vector3(0, 0.05f, 0), new Vector3(rw + 6, 0.12f, len), Prim.Hex("#2f7fb8"), 0.35f);
                        for (int q = 0; q < 6; q++)
                            Prim.Box(t, "foam", new Vector3((q - 2.5f) * rw / 6, 0.13f, (q % 3 - 1) * len * 0.3f), new Vector3(1.2f, 0.03f, 0.25f), Color.white, 0.5f);
                        Models.Spawn(t, "rock", new Vector3(-rw / 2 - 1.5f, 0, 0), Color.white);
                        Models.Spawn(t, "rock", new Vector3(rw / 2 + 1.5f, 0, 1), Color.white, 90f);
                        break;
                    }
                    case HazardKind.Log:
                    {
                        // a felled trunk across the whole course, with a yellow chevron board so it reads at speed
                        float rw = (sim.Cfg.HalfWidth + 14) * 2 * Side;
                        var lg = Prim.Cyl(t, "log", new Vector3(0, 0.28f, 0), 0.55f, rw / 2, Prim.Hex("#6a4a2e")).transform;
                        lg.localRotation = Quaternion.Euler(0, 0, 90);
                        for (int k = -1; k <= 1; k += 2)
                            Prim.Cyl(t, "ring", new Vector3(k * rw / 2, 0.28f, 0), 0.5f, 0.02f, Prim.Hex("#c8a070")).transform.localRotation = Quaternion.Euler(0, 0, 90);
                        Prim.Box(t, "mark", new Vector3(0, 0.29f, -0.29f), new Vector3(rw * 0.6f, 0.08f, 0.02f), Prim.Hex("#ffc145"), 1f);
                        break;
                    }
                    case HazardKind.Mud:
                        Prim.Cyl(t, "mud", new Vector3(0, 0.03f, 0), 1f, 0.04f, Prim.Hex("#3b2a1c")).transform.localScale = new Vector3(h.W * 2 * Side, 0.04f, h.Len * 2 * Fwd);
                        Prim.Cyl(t, "mudShine", new Vector3(0.3f, 0.05f, 0.4f), 1f, 0.02f, Prim.Hex("#5b4636"), 0.2f).transform.localScale = new Vector3(h.W * Side, 0.02f, h.Len * Fwd);
                        break;
                }
                hazShadow.Add(shadow);
            }
        }

        void BuildBike()
        {
            var root = transform;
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
                var rm = bikeModel ? Models.Spawn(bike, RiderModels[i], new Vector3(0, 1.03f, z - 0.1f), c, 0f, 0.3f) : null;
                bool riderModel = rm != null;
                if (riderModel) { riders.Add(rm.transform); riderZ.Add(z - 0.1f); }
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
                    sim.PushInput = sim.Role == RideSim.Power && Keys.Held(KeyCode.Space) && sim.AirT <= 0;
                    if (sim.AirT > 0)
                    {
                        // in the air every seat does the trick: the shown arrow, then Space for the landing
                        if (Keys.Down(KeyCode.UpArrow) || Keys.Down(KeyCode.W)) sim.TrickPress(0);
                        if (Keys.Down(KeyCode.DownArrow) || Keys.Down(KeyCode.S)) sim.TrickPress(1);
                        if (Keys.Down(KeyCode.LeftArrow) || Keys.Down(KeyCode.A)) sim.TrickPress(2);
                        if (Keys.Down(KeyCode.RightArrow) || Keys.Down(KeyCode.D)) sim.TrickPress(3);
                        if (Keys.Down(KeyCode.Space)) sim.TrickLand();
                    }
                    else if (sim.Role == RideSim.Balance)
                    {
                        if (Keys.Down(KeyCode.UpArrow) || Keys.Down(KeyCode.W)) sim.LeanTo(1);
                        if (Keys.Down(KeyCode.DownArrow) || Keys.Down(KeyCode.S)) sim.LeanTo(-1);
                        if (Keys.Down(KeyCode.Space)) sim.Hop();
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
            for (int k = 0; k < chunks.Count; k++)
            {
                float c0 = k * ChunkLen - 240;
                chunks[k].gameObject.SetActive(c0 + ChunkLen > sim.S - 80 && c0 < sim.S + 560);
            }
            for (int i = 0; i < hazT.Count; i++)
            {
                var h = sim.Hazards[i];
                var t = hazT[i];
                bool near = h.S - sim.S < 480 && sim.S - h.S < 60;
                t.gameObject.SetActive(near);
                if (!near) { if (hazShadow[i] != null) hazShadow[i].gameObject.SetActive(false); continue; }
                Quaternion along = Quaternion.LookRotation(Pos(h.S + 6, h.D) - Pos(h.S - 6, h.D));
                Vector3 at = Pos(h.S, h.D);
                if (h.Kind == HazardKind.Rock)
                {
                    // the rock falls from above into its lane; its shadow on the road grows as it comes
                    float f = sim.RockFall(h);
                    bool falling = sim.Seen(h) && f < 1;
                    t.gameObject.SetActive(sim.Seen(h));
                    t.position = at + Vector3.up * ((1 - f) * (1 - f) * 18f) + (h.Hit ? Vector3.right * Mathf.Sign(h.D + 0.01f) * 2f : Vector3.zero);
                    t.rotation = along * Quaternion.Euler(f * 220f, h.S * 13f, 0);
                    var sh = hazShadow[i];
                    sh.gameObject.SetActive(falling);
                    sh.position = at + Vector3.up * 0.04f;
                    float r = 0.6f + f * 1.8f;
                    sh.localScale = new Vector3(r, 0.03f, r);
                }
                else if (h.Kind == HazardKind.Animal)
                {
                    float bob = Mathf.Abs(Mathf.Sin(Time.time * 9f + i)) * 0.25f;
                    t.position = at + Vector3.up * bob;
                    t.rotation = along * (h.Hit ? Quaternion.Euler(0, 0, 80) : Quaternion.identity);
                }
                else
                {
                    t.position = at;
                    t.rotation = along;
                }
            }
            Vector3 p = Pos(sim.S, sim.D), ahead = Pos(sim.S + 9, sim.D + sim.SteerNow * 6);
            Vector3 fwd = (ahead - p).normalized;
            float roll = sim.Crash > 0 ? Mathf.Sin(sim.Crash * 9) * 35 : -sim.SteerNow * 10;
            // in the air: a jump arc, and the bike turns over a sixth of a flip for every right press.
            // Off a drop it starts at the top of the ledge and falls to the lower ground.
            float air = 0;
            if (sim.AirT > 0)
            {
                float u = 1 - sim.AirT / sim.AirDur;
                if (sim.TrickAir)
                {
                    air = 4f * 3.4f * u * (1 - u);
                    flipShown = Mathf.MoveTowards(flipShown, sim.FlipDone * 360f, 540f * Time.deltaTime);
                }
                else air = DropH * Mathf.Pow(1 - u, 1.6f) + 1.2f * u * (1 - u);
            }
            else if (flipShown != 0) { flipShown = 0; shake = Mathf.Max(shake, 0.35f); }
            if (sim.HopT > 0) air += 1.1f * Mathf.Sin(Mathf.PI * (1 - sim.HopT / sim.Cfg.HopTime));
            bike.position = p + Vector3.up * air;
            // the riders' weight: everyone shifts forward or back on the saddle
            leanShown = Mathf.MoveTowards(leanShown, sim.Lean, 6f * Time.deltaTime);
            foreach (var rd in riders) { rd.localPosition = new Vector3(0, rd.localPosition.y, riderZ[riders.IndexOf(rd)] + leanShown * 0.28f); rd.localRotation = Quaternion.Euler(leanShown * 14f, 0, 0); }
            bike.rotation = Quaternion.LookRotation(fwd) * Quaternion.Euler(-flipShown, 0, sim.AirT > 0 ? 0 : roll);
            float dt = paused || phase != Phase.Play ? 0 : Time.deltaTime;
            wheelSpin += sim.Speed * Fwd / 0.38f * Mathf.Rad2Deg * dt;
            foreach (var w in wheels) w.localRotation = Quaternion.Euler(wheelSpin, 0, wheelModel ? 0 : 90);
            float crank = sim.BeatT / sim.BeatPeriod() * 360f;
            foreach (var c in cranks) c.localRotation = Quaternion.Euler(crank, 0, 0);
            for (int i = 0; i < 3; i++) marks[i].SetActive(i == sim.Role);
            trail.gameObject.SetActive(sim.Boost);

            if (shake > 0) shake = Mathf.Max(0, shake - Time.deltaTime * 2);
            Vector3 flat = Pos(sim.S + 6, sim.D) - Pos(sim.S - 6, sim.D);
            flat.y = 0; flat.Normalize();
            // speed you can feel: the camera drops lower and closer, the view widens and the ground buzzes
            float fast = Mathf.Clamp01((sim.Speed - 18f) / 30f);
            Vector3 want = p - flat * Mathf.Lerp(7.5f, 5.6f, fast) + Vector3.up * (Mathf.Lerp(3.4f, 2.4f, fast) + air * 0.7f);
            camPos = Vector3.Lerp(camPos, want, 1 - Mathf.Exp(-Time.deltaTime * 6));
            Vector3 buzz = Random.insideUnitSphere * (0.04f * fast * fast);
            Cam.transform.position = camPos + Random.insideUnitSphere * shake + buzz;
            Cam.transform.rotation = Quaternion.LookRotation(p + flat * 9 + Vector3.up * (1.2f + air * 0.8f) - camPos);
            Cam.fieldOfView = Mathf.Lerp(Cam.fieldOfView, 64f + fast * 18f + (sim.Boost ? 6f : 0f), 1 - Mathf.Exp(-Time.deltaTime * 3));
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
            // course pieces: where I am, what comes next, and ticks on the progress bar for every piece
            int si = sim.SectionIndex(sim.S);
            var curSec = sim.Sections[si];
            string nextTxt = si + 1 < sim.Sections.Count ? "   다음: " + RideSim.SectionName(sim.Sections[si + 1].Kind) + " " + Mathf.CeilToInt((curSec.End - sim.S) * Fwd) + "m" : "";
            Hud.Text("구간 " + (si + 1) + "/" + sim.Sections.Count + "  " + RideSim.SectionName(curSec.Kind) + nextTxt, 24, 6, w - 424, 18, 13,
                Prim.Hex(SectionHex[(int)curSec.Kind % SectionHex.Length]), TextAnchor.MiddleLeft, true);
            Hud.Bar(24, 26, w - 424, 8, sim.S / cfg.Length, dark, Hud.Warn);
            foreach (var sec in sim.Sections) Hud.Rect(24 + (w - 424) * sec.S / cfg.Length, 24, 2, 12, Hud.Dim);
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
            int slope = sim.SlopeAt(sim.S), ideal = sim.IdealLean(sim.S + 25);
            string slopeName = slope > 0 ? "오르막" : slope < 0 ? "내리막" : "평지";
            string todo = "";
            float px = w - 440;
            if (r == RideSim.Steer)
            {
                float wNow = sim.WidthAt(sim.S);
                todo = Mathf.Abs(sim.D) > wNow ? "길 안쪽으로 돌아가기!"
                    : wNow < cfg.HalfWidth || sim.WidthAt(sim.S + 40) < cfg.HalfWidth ? "외나무 다리! 가운데 똑바로, 살살"
                    : sim.InBerm(sim.S) || sim.InBerm(sim.S + 30) ? (sim.HighLine ? "좋아, 뱅크 벽을 타는 중" : "뱅크 커브: 바깥 벽 쪽으로 붙기")
                    : curSec.Kind == SectionKind.Split ? "갈림길: 점프대 쪽(A)이 빠르다"
                    : "← → 로 피하기. 멈출 수 없으니 미리";
                Hud.Rect(px, y0 + 40, 360, 14, dark);
                float k = cfg.HalfWidth / (cfg.HalfWidth + 40);
                // where the next surprise blocks the road, on the same scale as my position
                var bh = sim.Next();
                if (bh != null && sim.Seen(bh) && bh.Kind != HazardKind.Mud && bh.Kind != HazardKind.Water && bh.Kind != HazardKind.Drop && !(bh.Kind == HazardKind.Rock && sim.RockFall(bh) < 0.3f))
                {
                    float hd = bh.D, hwid = bh.W;
                    float lo = Mathf.Clamp((hd - hwid) / (cfg.HalfWidth + 40), -1, 1), hi = Mathf.Clamp((hd + hwid) / (cfg.HalfWidth + 40), -1, 1);
                    Hud.Rect(px + 180 + lo * 176, y0 + 40, Mathf.Max(4, (hi - lo) * 176), 14, new Color(1f, 0.36f, 0.45f, 0.8f));
                }
                Hud.Rect(px + 180 - k * 176, y0 + 36, 2, 22, Prim.Hex("#ff5db1"));
                Hud.Rect(px + 180 + k * 176, y0 + 36, 2, 22, Prim.Hex("#39d5ff"));
                Hud.Rect(px + 180 + Mathf.Clamp(sim.D / (cfg.HalfWidth + 40), -1, 1) * 176 - 4, y0 + 34, 8, 26, Hud.Ink);
                Hud.Text("길에서의 위치", px, y0 + 64, 200, 20, 12, Hud.Dim);
            }
            if (r == RideSim.Power)
            {
                bool bendSoon = sim.Speed > sim.SafeAhead + 2 && sim.SafeAt < 70;
                float rp = sim.RollerPhase(sim.S);
                var nx = sim.Next();
                bool needSpeed = nx != null && (nx.Kind == HazardKind.Ramp || nx.Kind == HazardKind.Drop) && nx.S - sim.S < 160;
                todo = sim.Tired > 0 ? "다리가 풀렸다. 회복 중..."
                    : rp >= 0 ? (rp < 0.5f ? "둔덕 오르막: 힘 빼기!" : "둔덕 내리막: 꾹 밟기!")
                    : needSpeed && sim.Speed < (nx.Kind == HazardKind.Ramp ? cfg.RampMin : cfg.DropMin) + 3 ? (nx.Kind == HazardKind.Ramp ? "점프대 앞! 속도 올리기" : "드롭 앞! 속도 올리기")
                    : bendSoon ? "급커브 앞! 힘 빼기 (브레이크 없음)"
                    : sim.Stamina < 0.25f ? "다리가 무겁다. 힘 빼고 회복"
                    : slope > 0 ? "오르막. Space 꾹 눌러 밀기"
                    : slope < 0 ? "내리막. 힘 빼고 다리 회복"
                    : "직선. Space 꾹 눌러 속도 올리기";
                // speed against the safe speed of the tightest bend ahead: the gap is the decision
                const float top = 56f;
                Hud.Text("속도", px - 40, y0 + 36, 36, 20, 12, Hud.Dim, TextAnchor.MiddleRight);
                Hud.Rect(px, y0 + 38, 360, 16, dark);
                Hud.Rect(px, y0 + 38, 360 * Mathf.Clamp01(sim.Speed / top), 16, sim.Speed > sim.SafeAhead ? Hud.Bad : sim.Pushing ? col : Hud.Dim);
                float sx = px + 360 * Mathf.Clamp01(sim.SafeAhead / top);
                Hud.Rect(sx - 1, y0 + 32, 3, 28, Hud.Ink);
                Hud.Text("커브 안전 " + Mathf.RoundToInt(sim.SafeAhead * RideSim.KmH), sx - 60, y0 + 12, 120, 20, 12, Hud.Ink, TextAnchor.MiddleCenter);
                Hud.Text("다리", px - 40, y0 + 66, 36, 20, 12, Hud.Dim, TextAnchor.MiddleRight);
                Hud.Rect(px, y0 + 70, 360, 10, dark);
                Hud.Rect(px, y0 + 70, 360 * sim.Stamina, 10, sim.Tired > 0 ? Hud.Bad : sim.Stamina < 0.25f ? Hud.Warn : Hud.Good);
                if (sim.Pushing) Hud.Text("힘주는 중", px + 364, y0 + 36, 66, 20, 12, col, TextAnchor.MiddleLeft, true);   // beside the bar: above it, it collided with the 커브 안전 label
            }
            if (r == RideSim.Balance)
            {
                string[] leanName = { "뒤로", "가운데", "앞으로" };
                var nx = sim.Next();
                bool hopSoon = nx != null && (nx.Kind == HazardKind.Log || nx.Kind == HazardKind.Ramp || nx.Kind == HazardKind.Stone && Mathf.Abs(nx.D - sim.D) < nx.W + 12) && nx.S - sim.S < 70;
                todo = sim.Lean != ideal ? (ideal > sim.Lean ? "↑ 체중 앞으로" : "↓ 체중 뒤로") + " (" + (ideal > 0 ? "오르막" : ideal < 0 ? "급경사·바위·드롭" : "평지·커브") + ")"
                    : hopSoon ? (nx.Kind == HazardKind.Ramp ? "점프대 끝에서 Space! 팝" : nx.Kind == HazardKind.Log ? "통나무! 바로 앞에서 Space" : "바위가 길에! Space로 넘기")
                    : "자세 좋음. 앞의 통나무와 바위 보기";
                Hud.Text("체중", px - 40, y0 + 44, 36, 20, 12, Hud.Dim, TextAnchor.MiddleRight);
                for (int g = -1; g <= 1; g++)
                {
                    bool on = g == sim.Lean, want = g == ideal;
                    Hud.Card(px + (g + 1) * 92, y0 + 36, 84, 34, on ? col : dark, want);
                    Hud.Text(leanName[g + 1], px + (g + 1) * 92, y0 + 36, 84, 34, 16, on ? Color.black : Hud.Dim, TextAnchor.MiddleCenter, true);
                }
                Hud.Text("테두리 = 지금 맞는 자세", px + 284, y0 + 40, 150, 24, 12, Hud.Dim);
                // hop: ready or cooling, and how far the next thing to jump is
                bool ready = sim.HopT <= 0 && sim.hopCool <= 0;
                Hud.Text("점프", px - 40, y0 + 76, 36, 20, 12, Hud.Dim, TextAnchor.MiddleRight);
                Hud.Card(px, y0 + 74, 84, 22, ready ? Hud.Good : dark, false);
                Hud.Text(sim.HopT > 0 ? "점프 중" : ready ? "Space 가능" : "잠깐", px, y0 + 74, 84, 22, 12, ready ? Color.black : Hud.Dim, TextAnchor.MiddleCenter, true);
                if (nx != null && (nx.Kind == HazardKind.Log || nx.Kind == HazardKind.Ramp || nx.Kind == HazardKind.Stone) && nx.S - sim.S < 120)
                    Hud.Text(RideSim.HazardName(nx.Kind) + "까지 " + Mathf.RoundToInt((nx.S - sim.S) * Fwd) + "m", px + 96, y0 + 74, 200, 22, 14, Hud.Ink, TextAnchor.MiddleLeft, true);
            }
            Hud.Text("내 자리: " + RoleName[r] + "  ·  지금 할 일", 36, y0 + 8, 400, 20, 13, Hud.Dim);
            if (sim.AirT > 0 && sim.TrickAir) todo = "공중! 가운데 패널의 키, 다음은 착지 Space";
            Hud.Text(todo, 36, y0 + 30, px - 60, 36, 24, Hud.Ink, TextAnchor.MiddleLeft, true);
            Hud.Text("속도 " + Mathf.RoundToInt(sim.Speed * RideSim.KmH) + " km/h   ·   1~3 자리 바꾸기   ·   P 일시정지   ·   R 다시", 36, y0 + 72, 600, 20, 12, Hud.Dim);
            // the next surprise, as soon as it can be seen: what it is and how far
            var nh = sim.Next();
            if (nh != null && sim.Seen(nh) && phase == Phase.Play)   // a message (boost, chain) must not hide the warning: it sits below it now
            {
                float dist = Mathf.Max(0, (nh.S - sim.S) * Fwd);
                Color wc = dist < 12 ? Hud.Bad : Hud.Warn;
                Hud.Card(w / 2 - 280, 112, 560, 54, Hud.Panel, wc);
                Hud.Text(sim.Warn(nh), w / 2 - 262, 112, 420, 54, 22, wc, TextAnchor.MiddleLeft, true);
                Hud.Text(Mathf.RoundToInt(dist) + "m", w / 2 + 160, 112, 100, 54, 24, Hud.Ink, TextAnchor.MiddleRight, true);
            }
            if (sim.MsgT > 0)
            {
                Hud.Rect(w / 2 - 260, 218, 520, 42, Hud.Panel);
                Hud.Text(sim.Msg, w / 2 - 260, 218, 520, 42, 22, Color.white, TextAnchor.MiddleCenter, true);
            }
            if (sim.Boost) Hud.Text("셋이 딱 맞는 중  가속!", 0, 184, w, 30, 19, Prim.Hex("#7df9ff"), TextAnchor.MiddleCenter, true);
            DrawSpeedLines();
            if (sim.AirT > 0 && sim.TrickAir) DrawTrick();
            if (paused) Hud.Text("일시정지 (P로 계속)", 0, 320, w, 60, 40, Hud.Ink, TextAnchor.MiddleCenter, true);
            if (phase == Phase.End)
            {
                float[] sc = sim.Scores();
                string[] det =
                {
                    "피함 " + sim.Dodged + ", 충돌 " + sim.Crashes + ", 바위 " + sim.Stones + ", 다리 추락 " + sim.BridgeFalls + ", 길 밖 " + sim.OffRoad.ToString("0.0") + "초",
                    "평균 힘 " + Mathf.RoundToInt(sim.PowerSum / Mathf.Max(sim.PowerN, 1) * 100) + "%, 둔덕 펌핑 " + sim.PumpsGood + "번",
                    "자세 맞춘 시간 " + Mathf.RoundToInt(sim.LeanOk / Mathf.Max(sim.LeanN, 1) * 100) + "%, 넘은 장애물 " + sim.Cleared + ", 통나무 걸림 " + sim.LogHits + ", 팝 " + sim.Pops,
                };
                var rows = new List<string> { "자리 · 누가 · 기록 · 성적" };
                for (int i = 0; i < 3; i++) rows.Add(RoleName[i] + " · " + (i == sim.Role ? "나" : "컴퓨터") + " · " + det[i] + " · " + Grade(sc[i]));
                string sub = sim.Won
                    ? "걸린 시간 " + sim.T.ToString("0.0") + "초, 남은 자전거 상태 " + sim.Hp + "/" + cfg.Hp
                      + ", 점프 " + sim.Jumps + "번 (완벽 " + sim.Perfects + ", 놓침 " + sim.MissedRamps + ")"
                    : sim.FailWhy + " (진행 " + Mathf.RoundToInt(sim.S / cfg.Length * 100) + "%)";
                int res = EndPanel(sim.Won ? "도착!" : "도착 실패", sub, rows.ToArray(), sim.Won ? Hud.Good : Hud.Bad);
                if (res == 1) Begin();
                if (res == 2) { ClearWorld(); phase = Phase.Setup; }
            }
        }

        // white streaks rushing past the edges of the screen once the bike is fast
        void DrawSpeedLines()
        {
            float fast = Mathf.Clamp01((sim.Speed - 26f) / 20f) + (sim.Boost ? 0.3f : 0f);
            if (fast <= 0.01f || phase != Phase.Play) return;
            float w = Hud.W, h = Hud.H, t = Time.time;
            for (int i = 0; i < 26; i++)
            {
                float seed = i * 12.9898f;
                float y = Mathf.Repeat(Mathf.Sin(seed) * 437.5f, 1f) * (h - 260) + 110;
                float run = Mathf.Repeat(t * (1.4f + (i % 5) * 0.3f) + i * 0.37f, 1f);
                bool left = i % 2 == 0;
                float len = 60 + 120 * run;
                float x = left ? 200 * (1 - run) - len : w - 200 * (1 - run);
                Hud.Rect(x, y, len, 2, new Color(1, 1, 1, 0.35f * Mathf.Min(1, fast) * (1 - run)));
            }
        }

        static readonly string[] ArrowName = { "↑", "↓", "←", "→" };

        // the trick in the air: every seat presses its arrow, then Space when the marker is in the landing zone
        void DrawTrick()
        {
            float w = Hud.W, cx = w / 2, y = 262;
            var cfg = sim.Cfg;
            Hud.Card(cx - 300, y, 600, 170, Hud.Panel, Prim.Hex("#ffc145"));
            Hud.Text("공중 묘기! 셋이 다 맞히면 백플립", cx - 280, y + 8, 560, 30, 20, Prim.Hex("#ffc145"), TextAnchor.MiddleCenter, true);
            int me = sim.Role;
            if (sim.TrickPhase == 1)
            {
                string ask = me >= 0 && sim.TrickOk[me] == 0 ? ArrowName[sim.TrickKey[me]] + " 누르기!" : me >= 0 && sim.TrickOk[me] > 0 ? "좋아! 다른 자리 기다리는 중" : "놓쳤다";
                Hud.Text(ask, cx - 280, y + 40, 560, 54, 36, Hud.Ink, TextAnchor.MiddleCenter, true);
                float left = 1 - (sim.AirDur - sim.AirT) / cfg.KeyWindow;
                Hud.Rect(cx - 200, y + 98, 400, 6, new Color(0.14f, 0.16f, 0.27f));
                Hud.Rect(cx - 200, y + 98, 400 * Mathf.Clamp01(left), 6, Hud.Warn);
            }
            else
            {
                Hud.Text(me >= 0 && sim.TrickOk[3 + me] == 0 ? "착지! 노란 칸에서 Space" : "착지 준비", cx - 280, y + 40, 560, 34, 24, Hud.Ink, TextAnchor.MiddleCenter, true);
                float bx = cx - 220, bw = 440;
                Hud.Rect(bx, y + 80, bw, 18, new Color(0.14f, 0.16f, 0.27f));
                Hud.Rect(bx + bw * cfg.ZoneLo, y + 80, bw * (cfg.ZoneHi - cfg.ZoneLo), 18, Hud.Warn);
                Hud.Rect(bx + bw * sim.LandMarker - 3, y + 74, 6, 30, Color.white);
            }
            // how each seat is doing: arrow and landing
            for (int i = 0; i < 3; i++)
            {
                float sx = cx - 270 + i * 186;
                Color rc = Prim.Hex(RoleHex[i]);
                Hud.Text(RoleName[i] + (i == me ? " (나)" : ""), sx, y + 116, 90, 22, 14, rc, TextAnchor.MiddleLeft, true);
                for (int k = 0; k < 2; k++)
                {
                    int o = sim.TrickOk[i + k * 3];
                    Color c = o > 0 ? Hud.Good : o < 0 ? Hud.Bad : new Color(0.3f, 0.33f, 0.45f);
                    Hud.Card(sx + 96 + k * 38, y + 116, 30, 24, c, false);
                    Hud.Text(k == 0 ? "키" : "착", sx + 96 + k * 38, y + 116, 30, 24, 12, Color.black, TextAnchor.MiddleCenter, true);
                }
            }
            Hud.Text("한 번 맞힐 때마다 자전거가 1/6 바퀴 돕니다", cx - 280, y + 144, 560, 20, 12, Hud.Dim, TextAnchor.MiddleCenter);
        }

        void DrawSetup()
        {
            float w = Hud.W, x = (w - 760) / 2, y = 70;
            Hud.Rect(x, y, 760, 560, Hud.Panel);
            Hud.Rect(x + 16, y, 760 - 32, 5, Hud.Warn);
            Hud.Text("떼라이딩", x, y + 22, 760, 50, 38, Hud.Warn, TextAnchor.MiddleCenter, true);
            Hud.Text("3인용 자전거 한 대로 산악 자전거 대회 코스를 내려갑니다. 뱅크 커브, 바위 정원, 점프 라인, 연속 둔덕, 외나무 다리, 드롭, 개울까지 17개 구간입니다. 한 자리를 고르면 나머지 두 자리는 컴퓨터가 탑니다. 1~3 키로 자리를 바꿀 수 있습니다.",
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
