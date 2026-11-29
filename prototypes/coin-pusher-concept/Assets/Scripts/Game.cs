// PROTOTYPE - NOT FOR PRODUCTION
// Question: does the v6 coin-pusher roguelike hold up with real 3D coin physics? Date: 2026-11-29
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CoinPusher
{
    /// <summary>One physical coin. state: 0 in the air, 1 on the machine, 2 in the tray (scored), 3 lost.</summary>
    public class Coin : MonoBehaviour
    {
        public Game game;
        public string type;
        public int lv = 1, ate, state;
        public BagEntry bag;
        public bool perfect, rain;
        public float blastT, cd, fuse, age;
        public Rigidbody rb;
        public MeshFilter mf;
        public MeshRenderer mr;
        public MeshCollider mc;

        void OnCollisionEnter(Collision c) { if (state == 0 && game != null) game.Landed(this); }
    }

    /// <summary>
    /// The machine, the physics coins and the screen. Rules decides what things are worth;
    /// this class turns PhysX events (a coin left the board) into rule calls and draws the result.
    /// Creates itself when Play starts in any scene, so the project needs no scene file.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public class Game : MonoBehaviour, IWorld
    {
        public enum Phase { Title, Play, Shop, End }

        /// <summary>Test switches: the computer plays (used by the batch-mode check).</summary>
        public static bool Auto;
        public static int AutoChar;
        public static bool AutoBuy = true;
        /// <summary>Seconds (real time) the bot waits on the title and shop screens before acting.</summary>
        public static float AutoMenuDelay;
        float autoMenuT;

        public static Game I { get; private set; }
        public Phase phase = Phase.Title;
        public Rules R;
        public Camera Cam { get; private set; }

        readonly List<Coin> coins = new List<Coin>();
        readonly List<Coin> tray = new List<Coin>();
        readonly List<Coin> specials = new List<Coin>();
        class Pending { public float t; public string type; public bool fromTower; }
        readonly List<Pending> pending = new List<Pending>();
        class FloatText { public string t; public Vector3 p; public Color c; public float age; }
        readonly List<FloatText> floats = new List<FloatText>();
        class PopText { public string t, sub; public int size; public Color c; public float age, life; }
        readonly List<PopText> pops = new List<PopText>();
        readonly List<string> log = new List<string>();

        Transform coinRoot, machine, wheel, towerRoot, laneStrip, aimGhost, aimBeam;
        MeshFilter aimMf; MeshRenderer aimMr;
        Rigidbody shelf;
        GameObject perfectLamp;
        readonly List<GameObject> towerCoins = new List<GameObject>();
        PhysicsMaterial coinPm, feltPm, slickPm, shelfPm;
        ParticleSystem ps;
        Light sun, lampA, lampB, lampC;

        float ph, shelfZ, laneT, laneX, aimX, cd, idle, sinceDrop, touchT, feverRainT;
        float shk, slowT, flashA, lastTone, bulbT, roundTime;
        bool warm, paused, labels = true, won, mouseAim = true;
        int speed = 1, airborne, charSel, startReq = -1;
        bool wheelOn, wheelApplied; float wheelT; int wheelRes, wheelQ;
        Vector3 camPos, camLook;
        System.Random rnd = new System.Random();
        double best; int wins;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects()) go.SetActive(false);
            new GameObject("CoinPusher").AddComponent<Game>();
        }

        float Rand(float a, float b) { return a + (float)rnd.NextDouble() * (b - a); }

        // ------------------------------------------------------------------ setup

        void Awake()
        {
            I = this;
            Application.targetFrameRate = 60;
            Time.fixedDeltaTime = 1f / 60f;
            // At most two physics steps per frame at x1 (eight at x4). Without this cap one hitch at x4 asks for
            // so many catch-up steps that the next frame is slow too, and the game never recovers.
            Time.maximumDeltaTime = Data.MaxFrameTime;
            Physics.gravity = new Vector3(0, -Data.Gravity, 0);
            Physics.defaultSolverIterations = 10;
            Physics.defaultSolverVelocityIterations = 2;
            Physics.defaultMaxDepenetrationVelocity = 6f;
            QualitySettings.shadowDistance = 90f;
            QualitySettings.antiAliasing = 4;
            double.TryParse(PlayerPrefs.GetString("cp_best", "0"), out best);
            wins = PlayerPrefs.GetInt("cp_wins", 0);

            var camGo = new GameObject("Camera");
            camGo.transform.SetParent(transform, false);
            camGo.tag = "MainCamera";
            Cam = camGo.AddComponent<Camera>();
            Cam.clearFlags = CameraClearFlags.SolidColor;
            Cam.backgroundColor = Art.Hex("#0d0812");
            Cam.fieldOfView = 50f; Cam.nearClipPlane = 0.5f; Cam.farClipPlane = 200f;
            camGo.AddComponent<AudioListener>();
            camPos = new Vector3(0, 17.5f, 29.5f); camLook = new Vector3(0, 2.0f, 7.0f);
            Cam.transform.position = camPos; Cam.transform.LookAt(camLook);

            sun = NewLight("Sun", LightType.Directional, Art.Hex("#fff2dd"), 0.95f);
            sun.shadows = LightShadows.Soft; sun.shadowStrength = 0.75f;
            sun.transform.rotation = Quaternion.Euler(58, -22, 0);
            lampA = NewLight("LampWarm", LightType.Point, Art.Hex("#ffd9a0"), 1.3f); lampA.range = 34; lampA.transform.position = new Vector3(0, 9, 9);
            lampB = NewLight("LampPink", LightType.Point, Art.Hex("#ff5d8f"), 1.1f); lampB.range = 26; lampB.transform.position = new Vector3(-10, 5, 15);
            lampC = NewLight("LampCyan", LightType.Point, Art.Hex("#4be0c8"), 1.1f); lampC.range = 26; lampC.transform.position = new Vector3(10, 5, 15);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.34f, 0.31f, 0.4f);
            RenderSettings.fog = false;
            Art.SetupReflections();

            coinPm = new PhysicsMaterial("coin") { dynamicFriction = 0.15f, staticFriction = 0.17f, bounciness = 0.06f };
            feltPm = new PhysicsMaterial("felt") { dynamicFriction = 0.03f, staticFriction = 0.04f, bounciness = 0.02f, frictionCombine = PhysicsMaterialCombine.Minimum };
            slickPm = new PhysicsMaterial("slick") { dynamicFriction = 0.02f, staticFriction = 0.02f, bounciness = 0.05f, frictionCombine = PhysicsMaterialCombine.Minimum };
            shelfPm = new PhysicsMaterial("shelf") { dynamicFriction = 0.5f, staticFriction = 0.55f, bounciness = 0.02f, frictionCombine = PhysicsMaterialCombine.Maximum };

            coinRoot = new GameObject("Coins").transform; coinRoot.SetParent(transform, false);
            BuildMachine();
            BuildParticles();
            Time.timeScale = 0f;
        }

        Light NewLight(string name, LightType type, Color c, float intensity)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var l = go.AddComponent<Light>();
            l.type = type; l.color = c; l.intensity = intensity;
            return l;
        }

        GameObject Solid(string name, Vector3 pos, Vector3 size, PhysicsMaterial pm, bool visible, Material mat)
        {
            var go = Art.Box(machine, name, pos, size, mat, true, visible);
            go.GetComponent<Collider>().sharedMaterial = pm;
            return go;
        }

        /// <summary>
        /// Colliders are plain boxes written here; what you see is the Blender model laid over them.
        /// The numbers come from Data and are mirrored in tools/make_models.py.
        /// </summary>
        void BuildMachine()
        {
            machine = new GameObject("Machine").transform; machine.SetParent(transform, false);
            bool model = Art.Model("machine", machine) != null;
            bool v = !model;
            float hw = Data.HalfW, ez = Data.EdgeZ, gz = Data.GutZ, st = Data.ShelfTop;
            var red = Art.Named("cabinet"); var dark = Art.Named("cabinetdark"); var feltM = Art.Named("felt");

            Solid("board", new Vector3(0, -0.3f, ez / 2f), new Vector3(hw * 2f, 0.6f, ez), feltPm, v, feltM);
            Solid("wallL", new Vector3(-hw - 0.8f, 1.2f, (gz - 1f) / 2f), new Vector3(1.6f, 3.6f, gz + 1f), slickPm, v, red);
            Solid("wallR", new Vector3(hw + 0.8f, 1.2f, (gz - 1f) / 2f), new Vector3(1.6f, 3.6f, gz + 1f), slickPm, v, red);
            Solid("outerL", new Vector3(-hw - 1.85f, 1.2f, (gz + ez) / 2f), new Vector3(0.5f, 3.6f, ez - gz), slickPm, v, red);
            Solid("outerR", new Vector3(hw + 1.85f, 1.2f, (gz + ez) / 2f), new Vector3(0.5f, 3.6f, ez - gz), slickPm, v, red);
            Solid("scraper", new Vector3(0, (st + 0.06f + 8f) / 2f, Data.WallZ - 0.75f), new Vector3(hw * 2f + 3.2f, 8f - st - 0.06f, 1.5f), slickPm, v, dark);
            float tf = Data.TrayFloor, tz = Data.TrayFront;
            Solid("trayFloor", new Vector3(0, tf - 0.25f, (ez + tz) / 2f), new Vector3(hw * 2f + 1.6f, 0.5f, tz - ez + 0.6f), feltPm, v, feltM);
            Solid("trayL", new Vector3(-hw - 0.5f, (tf - 0.6f) / 2f, (ez + tz) / 2f), new Vector3(0.4f, -0.6f - tf, tz - ez + 0.6f), slickPm, v, red);
            Solid("trayR", new Vector3(hw + 0.5f, (tf - 0.6f) / 2f, (ez + tz) / 2f), new Vector3(0.4f, -0.6f - tf, tz - ez + 0.6f), slickPm, v, red);
            Solid("trayBack", new Vector3(0, (tf - 0.6f) / 2f, ez - 0.3f), new Vector3(hw * 2f + 1.6f, -0.6f - tf, 0.5f), slickPm, v, dark);
            Solid("trayLip", new Vector3(0, tf + 0.7f, tz + 0.15f), new Vector3(hw * 2f + 1.6f, 1.4f, 0.3f), slickPm, v, red);
            Art.Box(machine, "roomFloor", new Vector3(0, -6.2f, 8), new Vector3(90, 0.2f, 90), Art.Mat(Art.Hex("#140c1a"), 0f, 0.15f), false);

            // The moving shelf: coins land on it, the fixed wall scrapes them off its front edge
            // when it pulls back, and its front face shoves the pile on the board.
            var sg = new GameObject("Shelf");
            sg.transform.SetParent(machine, false);
            shelfZ = Data.ShelfMin;
            sg.transform.position = new Vector3(0, 0, shelfZ);
            var bc = sg.AddComponent<BoxCollider>();
            bc.center = new Vector3(0, st / 2f + 0.01f, -4f); bc.size = new Vector3(hw * 2f - 0.1f, st - 0.02f, 8f);
            bc.sharedMaterial = shelfPm;
            shelf = sg.AddComponent<Rigidbody>();
            shelf.isKinematic = true; shelf.interpolation = RigidbodyInterpolation.Interpolate;
            if (Art.Model("pusher", sg.transform) == null)
                Art.Box(sg.transform, "shelfLook", bc.center, bc.size, Art.Named("chrome"), false);

            wheel = new GameObject("Wheel").transform; wheel.SetParent(machine, false);
            wheel.position = new Vector3(0, 5.0f, Data.WallZ + 0.12f);
            if (Art.Model("wheel", wheel) == null)
            {
                var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Destroy(disc.GetComponent<Collider>());
                disc.transform.SetParent(wheel, false);
                disc.transform.localRotation = Quaternion.Euler(90, 0, 0);
                disc.transform.localScale = new Vector3(3.2f, 0.08f, 3.2f);
                disc.GetComponent<Renderer>().sharedMaterial = Art.Named("wheela");
            }

            towerRoot = new GameObject("Tower").transform; towerRoot.SetParent(machine, false);
            towerRoot.position = new Vector3(hw + 0.8f, 3.18f, 4f);
            laneStrip = Art.Box(machine, "lane", new Vector3(0, 0.03f, ez - 0.3f), new Vector3(Data.LaneWidth, 0.05f, 0.6f), Art.Mat(Art.Hex("#ffd23f"), 0, 0.4f, 1f), false).transform;
            perfectLamp = Art.Box(machine, "perfectLamp", new Vector3(0, st + 0.5f, Data.WallZ + 0.03f), new Vector3(hw * 2f - 0.6f, 0.18f, 0.06f), Art.Mat(Art.Hex("#3a3340")), false);

            var ag = new GameObject("Aim"); ag.transform.SetParent(machine, false);
            aimGhost = ag.transform; aimMf = ag.AddComponent<MeshFilter>(); aimMr = ag.AddComponent<MeshRenderer>();
            aimMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            aimBeam = Art.Box(machine, "aimBeam", Vector3.zero, new Vector3(0.05f, 1f, 0.05f), Art.Mat(Color.white, 0, 0.2f, 1f), false).transform;
            aimBeam.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            aimGhost.gameObject.SetActive(false); aimBeam.gameObject.SetActive(false);
        }

        void BuildParticles()
        {
            var go = new GameObject("Sparks");
            go.transform.SetParent(transform, false);
            ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true; main.playOnAwake = false; main.maxParticles = 600;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 0.35f; main.useUnscaledTime = false;
            var em = ps.emission; em.enabled = false;
            var sh = ps.shape; sh.enabled = false;
            var r = go.GetComponent<ParticleSystemRenderer>();
            var sprite = Shader.Find("Sprites/Default");
            if (sprite != null) r.sharedMaterial = new Material(sprite);
            ps.Play();
        }

        void Burst(Vector3 pos, Color c, int n, float speed = 6f)
        {
            if (warm || ps == null) return;
            for (int i = 0; i < n; i++)
            {
                var ep = new ParticleSystem.EmitParams();
                ep.position = pos;
                ep.velocity = new Vector3(Rand(-1, 1), Rand(0.3f, 1.6f), Rand(-1, 1)) * speed;
                ep.startColor = c; ep.startSize = Rand(0.1f, 0.26f); ep.startLifetime = Rand(0.35f, 0.8f);
                ps.Emit(ep, 1);
            }
        }

        // ------------------------------------------------------------------ coins

        Coin Spawn(string type, Vector3 pos, bool rain, BagEntry bag = null)
        {
            var go = new GameObject("coin");
            go.transform.SetParent(coinRoot, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(Rand(-8, 8), Rand(0, 360), Rand(-8, 8));
            var c = go.AddComponent<Coin>();
            c.game = this; c.bag = bag; c.rain = rain;
            c.mf = go.AddComponent<MeshFilter>(); c.mr = go.AddComponent<MeshRenderer>();
            c.mc = go.AddComponent<MeshCollider>(); c.mc.convex = true; c.mc.sharedMaterial = coinPm;
            SetType(c, type, false);
            c.rb = go.AddComponent<Rigidbody>();
            c.rb.mass = Data.Coins[type].m;
            c.rb.linearDamping = 0.05f; c.rb.angularDamping = 0.8f; c.rb.maxAngularVelocity = 18f;
            c.rb.maxDepenetrationVelocity = 6f;
            coins.Add(c);
            return c;
        }

        void SetType(Coin c, string type, bool live = true)
        {
            var d = Data.Coins[type];
            c.type = type;
            string[] slots;
            c.mf.sharedMesh = Art.CoinMesh(type, out slots);
            c.mr.sharedMaterials = Art.CoinMatsFor(type);
            c.mc.sharedMesh = Art.Prism(d.r, Data.CoinThick, 12);
            c.transform.localScale = Vector3.one;
            if (live && c.rb != null) { c.rb.mass = d.m; c.rb.WakeUp(); }
        }

        void Kill(Coin c)
        {
            if (c == null) return;
            c.state = 4;
            Destroy(c.gameObject);
        }

        void ClearCoins()
        {
            // SetActive first: Destroy waits for the end of the frame, and the warm-up that follows simulates in this one.
            foreach (var c in coins) if (c != null) { c.gameObject.SetActive(false); Destroy(c.gameObject); }
            coins.Clear(); tray.Clear(); pending.Clear(); specials.Clear();
        }

        int BoardCount()
        {
            int n = 0;
            foreach (var c in coins) if (c != null && c.state <= 1) n++;
            return n;
        }

        void FillCoin(float x, float y, float z)
        {
            var c = Spawn(rnd.NextDouble() < 0.12 ? "silver" : "copper", new Vector3(x + Rand(-0.02f, 0.02f), y, z + Rand(-0.02f, 0.02f)), true);
            c.transform.rotation = Quaternion.Euler(0, Rand(0, 360), 0);
        }

        /// <summary>
        /// Lays the pile the way a machine that has been running looks: several coins deep in front of
        /// the pusher, thinning to one coin at the edge. A single flat layer takes about a minute of
        /// dropping before anything falls, because the pile has to build this wedge first.
        /// </summary>
        void FillBoard()
        {
            float z0 = Data.ShelfMin + Data.ShelfStroke + 0.65f, step = Data.CoinThick + 0.02f;
            for (int layer = 0; layer < Data.FillReach.Length; layer++)
            {
                int row = 0;
                for (float z = z0 + Data.FillReach[layer] * (Data.EdgeZ - 0.6f - z0); z > z0 - 0.01f; z -= 1.02f, row++)
                    for (float x = -Data.HalfW + 0.58f + ((row + layer) % 2) * 0.5f; x < Data.HalfW - 0.55f; x += 1.04f)
                        if (rnd.NextDouble() < 0.94) FillCoin(x, 0.1f + layer * step, z);
            }
            for (int layer = 0; layer < Data.FillShelfLayers; layer++)
                for (float z = Data.WallZ + 0.6f; z < Data.ShelfMin - 0.5f; z += 1.03f)
                    for (float x = -Data.HalfW + 0.6f + (layer % 2) * 0.5f; x < Data.HalfW - 0.55f; x += 1.04f)
                        FillCoin(x, Data.ShelfTop + 0.1f + layer * step, z);
        }

        /// <summary>
        /// Runs the physics by hand, dropping coins like a player would, until coins have started to
        /// fall off the front edge. The player then starts on a pile that pays out from the first drop.
        /// </summary>
        void WarmUp()
        {
            warm = true;
            var mode = Physics.simulationMode;
            Physics.simulationMode = SimulationMode.Script;
            int fell = 0, steps = 0, every = Mathf.Max(1, Mathf.RoundToInt(Data.DropCd / Time.fixedDeltaTime));
            float began = Time.realtimeSinceStartup;
            for (int i = 0; i < Data.WarmMaxSteps && (i < Data.WarmMinSteps || fell < Data.WarmFalls); i++)
            {
                steps = i + 1;
                if (i % every == 0) Spawn("copper", new Vector3(Mathf.Sin(i * 0.013f) * 5.3f, Data.DropY, Data.DropZ), false);
                MoveShelf(Time.fixedDeltaTime);
                Physics.Simulate(Time.fixedDeltaTime);
                if (i % 10 != 0) continue;
                for (int k = coins.Count - 1; k >= 0; k--)
                {
                    Vector3 p = coins[k].rb.position;
                    if (p.y > -0.45f) continue;
                    if (p.z > Data.EdgeZ - 0.25f) fell++;
                    coins[k].gameObject.SetActive(false); Destroy(coins[k].gameObject); coins.RemoveAt(k);
                }
            }
            Physics.simulationMode = mode;
            for (int i = coins.Count - 1; i >= 0; i--)
            {
                var c = coins[i];
                if (c.rb.position.y < -0.45f) { Destroy(c.gameObject); coins.RemoveAt(i); }
                else { c.state = 1; c.rain = true; }
            }
            warm = false;
            Debug.Log("[CP] warm-up " + steps + " steps, " + coins.Count + " coins, " + fell + " fell, " + ((Time.realtimeSinceStartup - began) * 1000f).ToString("0") + " ms");
        }

        void MoveShelf(float dt)
        {
            ph += Data.ShelfRate * dt;
            shelfZ = Data.ShelfMin + Data.ShelfStroke * (0.5f - 0.5f * Mathf.Cos(ph));
            shelf.MovePosition(new Vector3(0, 0, shelfZ));
        }

        /// <summary>Called by a coin on its first contact after being dropped or rained.</summary>
        public void Landed(Coin c)
        {
            c.state = 1;
            if (warm) return;
            if (!c.rain)
            {
                if (Mathf.Cos(ph) > R.PerfectWindow())
                {
                    c.perfect = true;
                    AddFloat("딱!", c.transform.position + Vector3.up * 0.6f, Color.white);
                    Tone(1320, 0.07f, 0.2f);
                }
                else Tone(900 + Rand(-80, 80), 0.03f, 0.07f);
            }
            if (c.type == "tnt") c.fuse = Data.TntFuse;
        }

        // ------------------------------------------------------------------ run flow

        public void StartRun(int ch)
        {
            ClearCoins();
            charSel = ch;
            R = new Rules(this, Data.Chars[ch], rnd.Next());
            ph = 0; laneT = Rand(0, 6f); wheelOn = false; wheelQ = 0; won = false;
            pops.Clear(); floats.Clear(); log.Clear();
            FillBoard(); WarmUp();
            StartRound();
        }

        void StartRound()
        {
            idle = 0; sinceDrop = 0; cd = 0; roundTime = 0; wheelOn = false; wheelQ = 0; slowT = 0;
            R.StartRound();
            int need = Data.BoardFill - BoardCount();
            if (need > 0) Rain(need, "copper");
            for (int i = 0; i < (int)R.Stat("ratSpawn"); i++) Rain(1, "rat");
            phase = Phase.Play; paused = false;
            Sfx.Beep(392, 0.12f); Sfx.Beep(523, 0.16f); Sfx.Beep(659, 0.2f);
        }

        void EndRound()
        {
            double sc = R.score, tg = R.Target(); int rd = R.round;
            var res = R.EndRound();
            Debug.Log("[CP] round " + (rd + 1) + " score " + sc.ToString("0") + " target " + tg.ToString("0") + " time " + roundTime.ToString("0.0") + "s falls " + R.rs.falls + " combo " + R.rs.combo + " -> " + res);
            if (res == RoundEnd.Shop) { phase = Phase.Shop; Sfx.Beep(523, 0.12f); Sfx.Beep(784, 0.2f); return; }
            won = res == RoundEnd.Win;
            phase = Phase.End;
            if (R.run.score > best) { best = R.run.score; PlayerPrefs.SetString("cp_best", best.ToString("R")); }
            if (won) { wins++; PlayerPrefs.SetInt("cp_wins", wins); }
            PlayerPrefs.Save();
            Debug.Log("[CP] run over win=" + won + " total " + R.run.score.ToString("0") + " rounds " + R.round);
        }

        void DoShake(bool auto)
        {
            if (phase != Phase.Play || paused || R.shakes <= 0) return;
            R.shakes--; shk = Mathf.Max(shk, 10); idle = 0;
            foreach (var c in coins)
                if (c != null && c.state == 1)
                    c.rb.AddForce(new Vector3(Rand(-2.2f, 2.2f), Rand(1.5f, 3f), Rand(2.5f, 5.5f)), ForceMode.VelocityChange);
            Sfx.Noise(0.3f);
            if (auto) Pop("마지막 흔들기!", "아직 끝나지 않았다", 36, "#ff9d4b", 1.1f);
            else Log("판을 흔들었습니다. 남은 횟수 " + R.shakes);
        }

        void Drop()
        {
            if (phase != Phase.Play || paused || cd > 0 || R.hand.Count == 0) return;
            var h = R.hand[0]; R.hand.RemoveAt(0);
            float r = Data.Coins[h.type].r;
            var at = new Vector3(Mathf.Clamp(aimX, -Data.HalfW + r + 0.05f, Data.HalfW - r - 0.05f), Data.DropY, Data.DropZ);
            // Holding the button over one spot builds a stack up to the drop height: start above it, never inside it.
            for (int i = 0; i < 12 && Physics.CheckSphere(at, r * 0.9f); i++) at.y += 0.3f;
            Spawn(h.type, at, false, h.bag);
            cd = Mathf.Max(cd, -Time.deltaTime) + Data.DropCd; sinceDrop = 0;
            Sfx.Beep(520, 0.04f, 0.06f);
        }

        void Explode(Vector3 pos, Coin src)
        {
            float rad = R.BlastRadius();
            foreach (var c in coins)
            {
                if (c == null || c == src || c.state != 1) continue;
                Vector3 d = c.transform.position - pos;
                float dist = d.magnitude;
                if (dist >= rad || dist < 0.001f) continue;
                float f = (1f - dist / rad) * Data.BlastForce / c.rb.mass;
                Vector3 dir = d / dist;
                c.rb.AddForce(new Vector3(dir.x * f, f * 0.35f, dir.z * f + f * 0.5f), ForceMode.VelocityChange);
                c.blastT = Data.BlastMark;
            }
            if (src != null) Kill(src);
            shk = Mathf.Max(shk, 12); idle = 0;
            Burst(pos + Vector3.up * 0.3f, Art.Hex("#ffb347"), 34, 9f);
            Sfx.Noise(0.45f); Sfx.Beep(80, 0.3f, 0.3f);
        }

        void Touch(Coin a, Coin b)
        {
            string t = a.type + "+" + b.type;
            if (t == "seed+water" || t == "water+seed")
            {
                var s = a.type == "seed" ? a : b; var w = s == a ? b : a;
                Kill(w); SetType(s, "tree"); s.lv = 1; Fx(s, "돈나무!", "#8fd16a");
            }
            else if (t == "tree+water" || t == "water+tree")
            {
                var tr = a.type == "tree" ? a : b; var w = tr == a ? b : a;
                if (tr.lv < 4)
                {
                    Kill(w); tr.lv++;
                    float k = 1f + 0.09f * (tr.lv - 1);
                    tr.transform.localScale = new Vector3(k, 1f, k); tr.rb.WakeUp();
                    Fx(tr, "쑥쑥 ×" + (1 << (tr.lv - 1)), "#8fd16a");
                }
            }
            else if (t == "rabbit+rabbit")
            {
                int n = 0;
                foreach (var c in coins) if (c != null && c.type == "rabbit" && c.state <= 1) n++;
                if (a.cd <= 0 && b.cd <= 0 && n < Data.RabbitCap)
                {
                    float cdv = Data.RabbitCd / (1f + R.Stat("breed"));
                    a.cd = b.cd = cdv;
                    var k = Spawn("rabbit", (a.transform.position + b.transform.position) / 2f + Vector3.up * 0.5f, true);
                    k.cd = cdv; Fx(k, "새끼!", "#f4c6d7");
                }
            }
            else if (t == "cat+rat" || t == "rat+cat")
            {
                var cat = a.type == "cat" ? a : b; var rat = cat == a ? b : a;
                Kill(rat); cat.ate++;
                int g = R.CatAte();
                Fx(cat, g > 0 ? "냠! 티켓 +" + g : "냠!", "#ffb347");
            }
        }

        void Fx(Coin c, string t, string col)
        {
            if (warm) return;
            Color cc = Art.Hex(col);
            AddFloat(t, c.transform.position + Vector3.up * 0.7f, cc);
            Burst(c.transform.position, cc, 8);
            Tone(990, 0.08f, 0.15f);
        }

        void FixedUpdate()
        {
            if (phase != Phase.Play) return;
            float dt = Time.fixedDeltaTime;
            roundTime += dt;
            MoveShelf(dt);
            laneT += Data.LaneSpeed * dt;
            float lw = R.LaneWidth();
            laneX = (Data.HalfW - lw / 2f) * Mathf.Sin(laneT);
            idle += dt; sinceDrop += dt;
            R.Tick(dt);
            if (R.fever > 0)
            {
                idle = 0; feverRainT -= dt;
                if (feverRainT <= 0) { feverRainT = Data.FeverRainEvery; double q = rnd.NextDouble(); Rain(1, q < 0.05 ? "gold" : q < 0.3 ? "silver" : "copper"); }
            }
            for (int i = pending.Count - 1; i >= 0; i--)
            {
                var p = pending[i]; p.t -= dt;
                if (p.t > 0) continue;
                pending.RemoveAt(i);
                if (BoardCount() >= Data.LiveCap) continue;
                if (p.fromTower)
                {
                    var c = Spawn(p.type, towerRoot.position + new Vector3(Rand(-0.3f, 0.3f), Rand(0.2f, 2.5f), Rand(-0.4f, 0.4f)), true);
                    c.rb.linearVelocity = new Vector3(Rand(-9f, -2.5f), Rand(1f, 4f), Rand(0.5f, 6f));
                }
                else Spawn(p.type, new Vector3(Rand(-5.2f, 5.2f), Rand(4.5f, 7f), Rand(Data.ShelfMin + Data.ShelfStroke + 0.8f, Data.EdgeZ - 2.2f)), true);
            }

            airborne = 0; specials.Clear();
            Coin firstCat = null;
            for (int i = coins.Count - 1; i >= 0; i--)
            {
                var c = coins[i];
                if (c == null || c.state == 4) { coins.RemoveAt(i); continue; }
                Vector3 p = c.rb.position;
                c.age += dt;
                if (c.state <= 1 && p.y < -0.45f) { Fell(c, p); continue; }
                if (c.state == 0) { airborne++; if (c.age > 3f) Landed(c); continue; }
                if (c.state == 3) { if (p.y < -1.6f || c.age > 60f) Kill(c); continue; }
                if (c.state == 2) { if (p.y < -9f) Kill(c); continue; }
                if (c.blastT > 0) c.blastT -= dt;
                if (c.cd > 0) c.cd -= dt;
                if (c.fuse > 0) { c.fuse -= dt; if (c.fuse <= 0) { Explode(p, c); continue; } }
                var d = Data.Coins[c.type];
                if (d.tag != null && d.tag != "귀금속") { specials.Add(c); if (c.type == "cat" && firstCat == null) firstCat = c; }
            }
            if (firstCat != null) ChaseRats(dt);
            touchT -= dt;
            if (touchT <= 0) { touchT = Data.TouchEvery; TouchPass(); }

            bool wheelBusy = wheelQ > 0 || (wheelOn && !wheelApplied);
            if (R.hand.Count == 0 && airborne == 0 && pending.Count == 0 && idle > 2.6f && sinceDrop > 2.6f && !wheelBusy && R.combo == 0 && R.fever <= 0)
            {
                if (R.score < R.Target() && R.shakes > 0) DoShake(true); else EndRound();
            }
        }

        void ChaseRats(float dt)
        {
            foreach (var c in specials)
            {
                if (c.type != "cat") continue;
                Coin bestRat = null; float bd = Data.CatRange * Data.CatRange;
                foreach (var r in specials)
                    if (r.type == "rat") { float d = (r.transform.position - c.transform.position).sqrMagnitude; if (d < bd) { bd = d; bestRat = r; } }
                if (bestRat == null) continue;
                Vector3 dir = bestRat.transform.position - c.transform.position; dir.y = 0;
                if (dir.sqrMagnitude > 0.0001f) c.rb.AddForce(dir.normalized * Data.CatPull, ForceMode.Acceleration);
            }
        }

        void TouchPass()
        {
            for (int i = 0; i < specials.Count; i++)
                for (int j = i + 1; j < specials.Count; j++)
                {
                    var a = specials[i]; var b = specials[j];
                    if (a == null || b == null || a.state != 1 || b.state != 1) continue;
                    Vector3 d = a.transform.position - b.transform.position;
                    float reach = Data.Coins[a.type].r * a.transform.localScale.x + Data.Coins[b.type].r * b.transform.localScale.x + 0.12f;
                    if (Mathf.Abs(d.y) > 0.45f || d.x * d.x + d.z * d.z > reach * reach) continue;
                    Touch(a, b);
                }
        }

        void Fell(Coin c, Vector3 p)
        {
            if (warm) { Kill(c); return; }
            bool front = p.z > Data.EdgeZ - 0.25f && Mathf.Abs(p.x) < Data.HalfW + 0.3f;
            var info = new FallInfo { type = c.type, lv = c.lv, ate = c.ate, bag = c.bag, perfect = c.perfect, blasted = c.blastT > 0, x = p.x, z = Data.EdgeZ };
            if (front)
            {
                info.inLane = Mathf.Abs(p.x - laneX) <= R.LaneWidth() / 2f;
                c.state = 2; idle = 0;
                tray.Add(c);
                while (tray.Count > Data.TrayCap) { Kill(tray[0]); tray.RemoveAt(0); }
                R.FrontFall(info);
                Burst(new Vector3(p.x, 0.1f, Data.EdgeZ), info.inLane ? Art.Hex("#ffd23f") : Art.Hex("#ffe9a8"), info.inLane ? 6 : 1, 4f);
            }
            else
            {
                info.z = p.z;
                c.state = 3; c.age = 0;
                R.SideFall(info);
            }
        }

        // ------------------------------------------------------------------ IWorld

        public void Rain(int n, string type)
        {
            for (int i = 0; i < n; i++) pending.Add(new Pending { t = 0.2f + i * 0.05f, type = type });
            idle = 0;
        }

        public void ExplodeCenter() { Explode(new Vector3(0, 0.3f, Data.EdgeZ - 4f), null); }
        public void ExplodeFront(float x) { Explode(new Vector3(x, 0.3f, Data.EdgeZ - 0.8f), null); }

        public void SpinWheel()
        {
            if (wheelOn) { wheelQ++; return; }
            wheelOn = true; wheelApplied = false; wheelT = 0; wheelRes = rnd.Next(Data.Wheel.Count);
            Sfx.Beep(523, 0.05f);
        }

        public void CollapseTower(int n)
        {
            for (int i = 0; i < n; i++) pending.Add(new Pending { t = 0.05f + i * 0.04f, type = "copper", fromTower = true });
            for (int i = 0; i < n / 8; i++) pending.Add(new Pending { t = 0.3f + i * 0.1f, type = "gold", fromTower = true });
            idle = 0; Sfx.Noise(0.4f);
        }

        public int PlateCoppers(int max)
        {
            int n = 0;
            foreach (var c in coins)
            {
                if (n >= max) break;
                if (c != null && c.state == 1 && c.type == "copper") { SetType(c, "silver"); Burst(c.transform.position, Art.Hex("#cfd6e6"), 2, 3f); n++; }
            }
            return n;
        }

        public void Pop(string title, string sub, int size, string col, float life)
        {
            if (warm) return;
            pops.Add(new PopText { t = title, sub = sub, size = size, c = Art.Hex(col), life = life });
            if (pops.Count > 3) pops.RemoveAt(0);
        }

        public void Float(string text, float x, float z, string col) { AddFloat(text, new Vector3(x, 0.6f, z), Art.Hex(col)); }

        void AddFloat(string t, Vector3 p, Color c)
        {
            if (warm) return;
            floats.Add(new FloatText { t = t, p = p, c = c });
            if (floats.Count > 40) floats.RemoveAt(0);
        }

        public void Juice(float shake, float slow, float flash)
        {
            shk = Mathf.Max(shk, shake); slowT = Mathf.Max(slowT, slow); flashA = Mathf.Max(flashA, flash);
            if (flash > 0.05f) Sfx.Noise(0.2f + flash);
        }

        public void Tone(float freq, float dur, float vol)
        {
            if (warm || Time.unscaledTime - lastTone < 0.028f) return;
            lastTone = Time.unscaledTime;
            Sfx.Beep(Mathf.Round(freq / 4f) * 4f, dur, vol);
        }

        public void Log(string line)
        {
            log.Add(line);
            if (log.Count > 3) log.RemoveAt(0);
        }

        // ------------------------------------------------------------------ frame

        void Update()
        {
            float udt = Time.unscaledDeltaTime;
            if (startReq >= 0) { int ch = startReq; startReq = -1; StartRun(ch); }
            if (Input.GetKeyDown(KeyCode.M)) Sfx.Muted = !Sfx.Muted;
            if (phase == Phase.Play)
            {
                if (Input.GetKeyDown(KeyCode.P) || Input.GetKeyDown(KeyCode.Escape)) paused = !paused;
                if (Input.GetKeyDown(KeyCode.Tab)) speed = speed == 1 ? 2 : speed == 2 ? 4 : 1;
                if (Input.GetKeyDown(KeyCode.L)) labels = !labels;
                if (!paused)
                {
                    PlayInput();
                    if (cd > 0) cd -= Time.deltaTime;
                    WheelTick(Mathf.Min(udt, Time.maximumDeltaTime) * speed);
                }
                if (slowT > 0) slowT -= udt;
                Time.timeScale = paused ? 0f : speed * (slowT > 0 ? 0.4f : 1f);
            }
            else
            {
                Time.timeScale = 0f;
                if (Auto) AutoMenus();
                if (phase == Phase.End && Input.GetKeyDown(KeyCode.R)) StartRun(charSel);
            }

            for (int i = floats.Count - 1; i >= 0; i--) { var f = floats[i]; f.age += udt; f.p.y += udt * 1.6f; if (f.age > 1.1f) floats.RemoveAt(i); }
            for (int i = pops.Count - 1; i >= 0; i--) { pops[i].age += udt; if (pops[i].age > pops[i].life) pops.RemoveAt(i); }
            if (flashA > 0) flashA = Mathf.Max(0, flashA - udt * 1.2f);
            if (shk > 0) shk = Mathf.Max(0, shk - udt * 30f);
            Cam.transform.position = camPos + new Vector3(Rand(-1, 1), Rand(-1, 1), 0) * shk * 0.012f;
            Cam.transform.LookAt(camLook);

            bulbT += udt;
            float fever = R != null && R.fever > 0 ? 1f : 0f;
            float pulse = 0.55f + 0.45f * Mathf.Sin(bulbT * (fever > 0 ? 14f : 3f));
            Art.Bulb().SetColor("_EmissionColor", Color.Lerp(Art.Hex("#ffe9a8"), Art.Hex("#7fd4ff"), fever) * pulse);
            lampB.intensity = 1.1f + fever * 0.9f * pulse; lampC.intensity = 1.1f + fever * 0.9f * (1f - pulse);
            UpdateProps();
        }

        void PlayInput()
        {
            bool hold = false;
            if (Auto)
            {
                aimX = Mathf.Sin(Time.time * 0.9f) * 5f; hold = true;
                if (R.prizes.Count > 0 && rnd.NextDouble() < 0.01) R.UsePrize(0);
            }
            else
            {
                // The camera looks down -Z, so world +X is the left of the screen: D / right arrow must lower X.
                float ax = (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow) ? 1f : 0f) - (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow) ? 1f : 0f);
                if (ax != 0) { mouseAim = false; aimX = Mathf.Clamp(aimX + ax * 9f * Time.unscaledDeltaTime, -5.5f, 5.5f); }
                if (Mathf.Abs(Input.GetAxisRaw("Mouse X")) > 0.01f) mouseAim = true;
                float vx = Input.mousePosition.x / Mathf.Max(0.01f, Screen.height / Hud.H);
                bool overHud = vx < 256f || vx > Hud.W - 256f;
                if (mouseAim)
                {
                    var ray = Cam.ScreenPointToRay(Input.mousePosition);
                    float k = (Data.ShelfTop - ray.origin.y) / ray.direction.y;
                    if (k > 0 && !overHud) aimX = Mathf.Clamp((ray.origin + ray.direction * k).x, -5.5f, 5.5f);
                }
                hold = Input.GetKey(KeyCode.Space) || (Input.GetMouseButton(0) && !overHud);
                if (Input.GetKeyDown(KeyCode.S)) DoShake(false);
                for (int i = 0; i < 3; i++) if (Input.GetKeyDown(KeyCode.Alpha1 + i)) UsePrize(i);
            }
            if (hold) Drop();
        }

        void UsePrize(int i) { if (phase == Phase.Play && !paused && R.UsePrize(i)) { idle = 0; Sfx.Beep(784, 0.1f); } }

        void WheelTick(float udt)
        {
            if (!wheelOn) return;
            wheelT += udt;
            float seg = 360f / Data.Wheel.Count, target = (wheelRes + 0.5f) * seg;
            float k = Mathf.Clamp01(wheelT / Data.WheelSpin);
            float ang = target + 360f * Data.WheelTurns * Mathf.Pow(1f - k, 3f);
            wheel.localRotation = Quaternion.Euler(0, 0, ang);
            if (k < 1f) { if (Mathf.FloorToInt(ang / seg) != Mathf.FloorToInt((ang + 6f) / seg)) Tone(700, 0.03f, 0.05f); }
            else if (!wheelApplied) { wheelApplied = true; R.ApplyWheel(wheelRes); idle = 0; Sfx.Beep(784, 0.1f); Sfx.Beep(1176, 0.2f); }
            if (wheelT >= Data.WheelSpin + Data.WheelHold)
            {
                wheelOn = false;
                if (wheelQ > 0) { wheelQ--; SpinWheel(); }
            }
        }

        void UpdateProps()
        {
            bool play = phase == Phase.Play && R != null;
            if (play)
            {
                float lw = R.LaneWidth();
                laneStrip.localPosition = new Vector3(laneX, 0.03f, Data.EdgeZ - 0.3f);
                laneStrip.localScale = new Vector3(lw, 0.05f, 0.6f);
                bool inWin = Mathf.Cos(ph) > R.PerfectWindow();
                perfectLamp.GetComponent<Renderer>().sharedMaterial = inWin ? Art.Mat(Color.white, 0, 0.4f, 1f) : Art.Mat(Art.Hex("#3a3340"));
                while (towerCoins.Count < R.tower)
                {
                    int i = towerCoins.Count;
                    var go = new GameObject("towerCoin");
                    go.transform.SetParent(towerRoot, false);
                    go.transform.localPosition = new Vector3(Rand(-0.05f, 0.05f), (i + 0.5f) * Data.CoinThick, Rand(-0.05f, 0.05f));
                    go.transform.localRotation = Quaternion.Euler(0, Rand(0, 360), 0);
                    string[] s;
                    go.AddComponent<MeshFilter>().sharedMesh = Art.CoinMesh(i % 8 == 7 ? "gold" : "copper", out s);
                    go.AddComponent<MeshRenderer>().sharedMaterials = Art.CoinMatsFor(i % 8 == 7 ? "gold" : "copper");
                    towerCoins.Add(go);
                }
                while (towerCoins.Count > R.tower) { Destroy(towerCoins[towerCoins.Count - 1]); towerCoins.RemoveAt(towerCoins.Count - 1); }
            }
            bool aim = play && R.hand.Count > 0;
            aimGhost.gameObject.SetActive(aim); aimBeam.gameObject.SetActive(aim);
            if (aim)
            {
                string t = R.hand[0].type; string[] s;
                aimMf.sharedMesh = Art.CoinMesh(t, out s); aimMr.sharedMaterials = Art.CoinMatsFor(t);
                aimGhost.position = new Vector3(aimX, Data.DropY, Data.DropZ);
                aimGhost.rotation = Quaternion.Euler(0, Time.unscaledTime * 120f, 0);
                float top = Data.DropY - 0.2f, bot = Data.ShelfTop + 0.05f;
                aimBeam.position = new Vector3(aimX, (top + bot) / 2f, Data.DropZ);
                aimBeam.localScale = new Vector3(0.05f, top - bot, 0.05f);
            }
        }

        void AutoMenus()
        {
            if (phase != Phase.Title && phase != Phase.Shop) { autoMenuT = 0; return; }
            autoMenuT += Time.unscaledDeltaTime;
            if (autoMenuT < AutoMenuDelay) return;
            autoMenuT = 0;
            if (phase == Phase.Title) StartRun(AutoChar);
            else if (phase == Phase.Shop)
            {
                var sh = R.shop;
                R.ShopAct("bonus", rnd.Next(sh.bonus.Count));
                if (AutoBuy)
                    for (int n = 0; n < 8; n++)
                    {
                        var opts = new List<KeyValuePair<string, int>>();
                        for (int i = 0; i < sh.chips.Count; i++) if (!sh.chips[i].sold && R.cash >= R.ChipPrice(sh.chips[i].id) && R.ChipOk(sh.chips[i].id)) opts.Add(new KeyValuePair<string, int>("chip", i));
                        for (int i = 0; i < sh.packs.Count; i++) if (!sh.packs[i].sold && R.cash >= Data.Packs[sh.packs[i].pack].p) opts.Add(new KeyValuePair<string, int>("pack", i));
                        if (opts.Count == 0) break;
                        var o = opts[rnd.Next(opts.Count)];
                        R.ShopAct(o.Key, o.Value);
                    }
                StartRound();
            }
        }

        // ------------------------------------------------------------------ HUD

        void OnGUI()
        {
            Hud.Begin();
            if (phase == Phase.Title) { DrawTitle(); return; }
            if (R == null) return;
            if (!(phase == Phase.End && won)) DrawPlayHud(); // after a win the round counter has already moved on
            if (phase == Phase.Shop) DrawShop();
            else if (phase == Phase.End) DrawEnd();
            else if (paused)
            {
                Hud.Rect(0, 0, Hud.W, Hud.H, new Color(0, 0, 0, 0.55f));
                Hud.Text("일시정지", 0, 250, Hud.W, 60, 44, Hud.Ink, TextAnchor.MiddleCenter, true);
                if (Hud.Button(Hud.W / 2 - 230, 340, 220, 50, "계속 (P)")) paused = false;
                if (Hud.Button(Hud.W / 2 + 10, 340, 220, 50, "처음 화면으로")) { ClearCoins(); phase = Phase.Title; }
            }
            if (flashA > 0) Hud.Rect(0, 0, Hud.W, Hud.H, new Color(1, 1, 1, Mathf.Min(0.6f, flashA)));
        }

        void CoinChip(string type, float x, float y, float s)
        {
            var d = Data.Coins[type];
            Hud.Rect(x, y, s, s, Art.Hex(d.col));
            if (d.g != null) Hud.Text(d.g.Substring(0, 1), x, y, s, s, (int)(s * 0.6f), new Color(0.08f, 0.06f, 0.1f), TextAnchor.MiddleCenter, true);
        }

        void DrawTitle()
        {
            float w = Hud.W;
            Hud.Rect(0, 0, w, Hud.H, Art.Hex("#0d0812"));
            Hud.Text("와르르", 0, 46, w, 80, 64, Art.Hex("#ffd23f"), TextAnchor.MiddleCenter, true);
            Hud.Text("동전 밀기 로그라이크 · 유니티 3D · 진짜 물리로 쌓이고 쏟아지는 동전", 0, 128, w, 30, 18, Hud.Dim, TextAnchor.MiddleCenter);
            float cw = 340, gap = 26, x0 = (w - (cw * 3 + gap * 2)) / 2, y = 190;
            for (int i = 0; i < Data.Chars.Count; i++)
            {
                var ch = Data.Chars[i]; float x = x0 + i * (cw + gap); Color col = Art.Hex(ch.col);
                Hud.Rect(x, y, cw, 330, Hud.Panel); Hud.Rect(x, y, cw, 6, col);
                Hud.Text(ch.n, x + 22, y + 22, cw - 44, 40, 30, col, TextAnchor.MiddleLeft, true);
                Hud.Text(ch.hook, x + 22, y + 70, cw - 44, 50, 18, Hud.Ink);
                Hud.Text(ch.d, x + 22, y + 124, cw - 44, 60, 16, Hud.Dim);
                float cx = x + 22;
                for (int k = 0; k < ch.bagTypes.Length; k++)
                {
                    CoinChip(ch.bagTypes[k], cx, y + 200, 26);
                    Hud.Text("×" + ch.bagCounts[k], cx + 30, y + 200, 50, 26, 15, Hud.Ink, TextAnchor.MiddleLeft);
                    cx += 78;
                }
                if (Hud.Button(x + 22, y + 258, cw - 44, 50, ch.n + "로 시작", 20)) startReq = i;
            }
            Hud.Text("마우스로 조준하고 누르고 있으면 동전이 떨어집니다 (Space, A/D도 가능) · S 흔들기 · 1~3 경품 · Tab 속도 · P 일시정지 · M 소리",
                0, 548, w, 30, 15, Hud.Dim, TextAnchor.MiddleCenter);
            Hud.Text("역대 최고 " + Data.Fmt(best) + "점 · 완주 " + wins + "회", 0, 580, w, 30, 15, Hud.Dim, TextAnchor.MiddleCenter);
        }

        void DrawPlayHud()
        {
            float w = Hud.W; double tg = R.Target();
            // left: run status
            float x = 12, y = 12, pw = 236;
            Hud.Rect(x, y, pw, 330, Hud.Panel);
            Hud.Text((R.round + 1) + " 라운드" + (R.round < Data.Rounds ? " / " + Data.Rounds : " (무한)"), x + 14, y + 10, pw - 28, 30, 22, Hud.Ink, TextAnchor.MiddleLeft, true);
            Hud.Text("점수", x + 14, y + 46, 80, 20, 13, Hud.Dim);
            Hud.Text(Data.Fmt(R.score), x + 14, y + 62, pw - 28, 36, 28, R.score >= tg ? Hud.Good : Art.Hex("#ffd23f"), TextAnchor.MiddleLeft, true);
            Hud.Bar(x + 14, y + 102, pw - 28, 10, (float)(R.score / tg), new Color(1, 1, 1, 0.12f), R.score >= tg ? Hud.Good : Art.Hex("#ffd23f"));
            Hud.Text("목표 " + Data.Fmt(tg), x + 14, y + 116, pw - 28, 20, 14, Hud.Dim);
            Hud.Text("티켓 " + R.cash, x + 14, y + 144, pw - 28, 24, 17, Hud.Ink);
            Hud.Text("영구 배율 ×" + R.PermMult().ToString("0.00"), x + 14, y + 168, pw - 28, 24, 17, Art.Hex("#c9a0ff"));
            Hud.Text("칩", x + 14, y + 200, 60, 20, 13, Hud.Dim);
            float cy = y + 220;
            foreach (var kv in R.chips) { Hud.Text(Data.Chips[kv.Key].n + " " + kv.Value + "단계", x + 14, cy, pw - 28, 20, 14, Hud.Ink); cy += 20; }
            if (R.chips.Count == 0) Hud.Text("아직 없음", x + 14, cy, pw - 28, 20, 14, Hud.Dim);
            // log
            float ly = Hud.H - 20 - log.Count * 40;
            for (int i = 0; i < log.Count; i++) { Hud.Rect(x, ly + i * 40, pw, 38, Hud.Panel); Hud.Text(log[i], x + 8, ly + i * 40 + 2, pw - 16, 36, 12, i == log.Count - 1 ? Hud.Ink : Hud.Dim); }

            // right: hand and tools
            float rx = w - pw - 12;
            Hud.Rect(rx, y, pw, 400, Hud.Panel);
            Hud.Text("손에 든 동전 " + R.hand.Count + "닢", rx + 14, y + 10, pw - 28, 26, 18, Hud.Ink, TextAnchor.MiddleLeft, true);
            for (int i = 0; i < Mathf.Min(R.hand.Count, 16); i++) CoinChip(R.hand[i].type, rx + 14 + (i % 8) * 26, y + 42 + (i / 8) * 26, 23);
            if (phase == Phase.Play)
            {
                if (Hud.Button(rx + 14, y + 104, pw - 28, 38, "흔들기 (S) · " + R.shakes + "번", 16)) DoShake(false);
                for (int i = 0; i < Data.PrizeSlots; i++)
                {
                    string label = i < R.prizes.Count ? (i + 1) + ". " + Data.Prizes[R.prizes[i]].n : (i + 1) + ". 빈 경품 칸";
                    if (Hud.Button(rx + 14, y + 150 + i * 40, pw - 28, 34, label, 15) && i < R.prizes.Count) UsePrize(i);
                }
                if (Hud.Button(rx + 14, y + 276, (pw - 36) / 2, 34, "속도 ×" + speed, 15)) speed = speed == 1 ? 2 : speed == 2 ? 4 : 1;
                if (Hud.Button(rx + 22 + (pw - 36) / 2, y + 276, (pw - 36) / 2, 34, paused ? "계속" : "일시정지", 15)) paused = !paused;
            }
            Hud.Text(R.fever > 0 ? "피버! " + R.fever.ToString("0.0") + "초" : "피버까지", rx + 14, y + 320, pw - 28, 20, 14, R.fever > 0 ? Art.Hex("#7fd4ff") : Hud.Dim);
            Hud.Bar(rx + 14, y + 342, pw - 28, 10, R.fever > 0 ? R.fever / R.FeverLength() : R.heat / (float)R.heatNeed, new Color(1, 1, 1, 0.12f), Art.Hex("#7fd4ff"));
            Hud.Text("탑 " + R.tower + "닢 · 룰렛 " + R.nextWheel + "콤보", rx + 14, y + 362, pw - 28, 22, 14, Hud.Dim);

            // top centre: the pot
            if (phase == Phase.Play && (R.combo > 0 || R.pot > 0))
            {
                float bw = 420, bx = (w - bw) / 2;
                Hud.Rect(bx, 10, bw, 78, Hud.Panel);
                Hud.Text(R.combo + " 콤보", bx + 16, 14, 150, 30, 22, Art.Hex("#4be0c8"), TextAnchor.MiddleLeft, true);
                Hud.Text("묶음 " + Data.Fmt(R.pot) + " × " + (R.ChainMult() * R.PermMult()).ToString("0.0"), bx + 150, 14, bw - 166, 30, 22, Art.Hex("#ffd23f"), TextAnchor.MiddleRight, true);
                Hud.Text("= " + Data.Fmt(R.pot * R.ChainMult() * R.PermMult()) + "점 · 끊기면 정산", bx + 16, 44, bw - 32, 22, 14, Hud.Dim, TextAnchor.MiddleRight);
                Hud.Bar(bx + 16, 70, bw - 32, 8, R.comboTMax > 0 ? R.comboT / R.comboTMax : 0, new Color(1, 1, 1, 0.12f), R.comboT < 0.4f ? Hud.Bad : Art.Hex("#4be0c8"));
            }

            if (phase != Phase.Play) return;
            Hud.WorldLabel(Cam, new Vector3(laneX, 0.1f, Data.EdgeZ + 0.5f), "×" + Data.LaneX.ToString("0"), 16, Art.Hex("#ffd23f"));
            if (wheelOn)
            {
                float seg = 360f / Data.Wheel.Count;
                for (int i = 0; i < Data.Wheel.Count; i++)
                {
                    float a = (i + 0.5f) * seg * Mathf.Deg2Rad;
                    Vector3 lp = new Vector3(Mathf.Sin(a) * Data.WheelLabelR, Mathf.Cos(a) * Data.WheelLabelR, 0.2f);
                    bool hit = wheelApplied && i == wheelRes;
                    Hud.WorldLabel(Cam, wheel.TransformPoint(lp), Data.Wheel[i].s, hit ? 17 : 12, hit ? Art.Hex("#ffd23f") : Hud.Ink, hit);
                }
            }
            if (labels)
            {
                int shown = 0;
                foreach (var c in specials)
                {
                    if (c == null || c.state != 1 || shown++ > 50) continue;
                    var d = Data.Coins[c.type];
                    if (d.g != null) Hud.WorldLabel(Cam, c.transform.position + Vector3.up * 0.25f, d.g, 12, Color.white);
                }
            }
            foreach (var f in floats)
            {
                Color c = f.c; c.a = Mathf.Clamp01(1.4f - f.age * 1.3f);
                Hud.WorldLabel(Cam, f.p, f.t, 16, c);
            }
            float py = 300; // below the roulette wheel so alerts do not cover it
            for (int i = pops.Count - 1; i >= 0; i--)
            {
                var p = pops[i];
                float k = Mathf.Clamp01(p.age / 0.12f), fade = Mathf.Clamp01((p.life - p.age) / 0.3f);
                int size = Mathf.RoundToInt(p.size * (0.6f + 0.4f * k));
                Color c = p.c; c.a = fade;
                Hud.Text(p.t, 2, py + 2, w, size * 1.4f, size, new Color(0, 0, 0, 0.7f * fade), TextAnchor.MiddleCenter, true);
                Hud.Text(p.t, 0, py, w, size * 1.4f, size, c, TextAnchor.MiddleCenter, true);
                py += size * 1.3f;
                if (!string.IsNullOrEmpty(p.sub)) { Hud.Text(p.sub, 0, py, w, 26, 17, new Color(1, 1, 1, fade), TextAnchor.MiddleCenter); py += 28; }
                py += 8;
            }
        }

        bool Card(float x, float y, float w, float h, string title, string tag, string desc, string buy, bool canBuy, bool sold, bool fit)
        {
            Hud.Rect(x, y, w, h, sold ? new Color(0.1f, 0.1f, 0.14f, 0.9f) : new Color(0.12f, 0.13f, 0.22f, 0.96f));
            if (fit) Hud.Rect(x, y, w, 4, Hud.Good);
            Hud.Text(title, x + 12, y + 8, w - 24, 24, 17, sold ? Hud.Dim : Hud.Ink, TextAnchor.MiddleLeft, true);
            if (tag != null) Hud.Text(tag, x + w - 92, y + 8, 80, 22, 13, Hud.Warn, TextAnchor.MiddleRight);
            bool wide = h < 100 && buy != null; // short cards put the button beside the text instead of under it
            float bx = wide ? x + w - 142 : x + 12;
            Hud.Text(desc, x + 12, y + 34, wide ? w - 166 : w - 24, buy == null ? h - 42 : wide ? h - 38 : h - 74, 13, Hud.Dim);
            if (buy == null) return false;
            if (sold) { Hud.Text("받음", bx, y + h - 36, 120, 28, 14, Hud.Dim, TextAnchor.MiddleLeft); return false; }
            GUI.enabled = canBuy;
            bool hit = Hud.Button(bx, y + h - 38, 130, 30, buy, 15);
            GUI.enabled = true;
            return hit;
        }

        void DrawShop()
        {
            var sh = R.shop; float w = Hud.W;
            Hud.Rect(0, 0, w, Hud.H, new Color(0, 0, 0, 0.72f));
            float pw = 1120, x0 = (w - pw) / 2, y = 14, cw = (pw - 60) / 3;
            Hud.Rect(x0, y, pw, Hud.H - 28, Hud.Panel);
            Hud.Text("상점 · 다음은 " + (R.round + 1) + " 라운드 (목표 " + Data.Fmt(R.Target()) + "점)", x0 + 20, y + 10, pw - 240, 34, 24, Hud.Ink, TextAnchor.MiddleLeft, true);
            Hud.Text("티켓 " + R.cash, x0 + pw - 220, y + 10, 200, 34, 24, Art.Hex("#ffd23f"), TextAnchor.MiddleRight, true);
            string tag = R.TopTag();
            Hud.Text(sh.note + (tag != null ? " · 내 빌드: " + tag + " (초록 줄은 내 빌드 맞춤 보장 칸)" : ""), x0 + 20, y + 46, pw - 40, 22, 14, Hud.Dim);

            float ry = y + 74;
            Hud.Text("덤 (하나만 무료)", x0 + 20, ry, 300, 20, 14, Hud.Warn);
            for (int i = 0; i < sh.bonus.Count; i++)
                if (Card(x0 + 20 + i * (cw + 10), ry + 22, cw, 84, sh.bonus[i].name, null, sh.bonus[i].desc, "받기", !sh.bonusTaken, sh.bonusTaken, false)) R.ShopAct("bonus", i);

            ry += 116;
            Hud.Text("칩 (" + R.chips.Count + "/" + Data.ChipSlots + "칸, 같은 칩은 3단계까지)", x0 + 20, ry, 500, 20, 14, Hud.Warn);
            for (int i = 0; i < sh.chips.Count; i++)
            {
                var o = sh.chips[i]; var c = Data.Chips[o.id]; int p = R.ChipPrice(o.id); float cx = x0 + 20 + i * (cw + 10);
                string title = c.n + (R.Lvl(o.id) > 0 && !o.sold ? " → " + (R.Lvl(o.id) + 1) + "단계" : "");
                if (Card(cx, ry + 22, cw, 112, title, c.tag, c.d, "티켓 " + p, R.cash >= p && R.ChipOk(o.id), o.sold, o.fit)) R.ShopAct("chip", i);
                if (!o.sold && Hud.Button(cx + 150, ry + 22 + 74, 80, 30, o.locked ? "찜 ✔" : "찜", 14)) R.ShopAct("lockc", i);
            }

            ry += 144;
            Hud.Text("동전 (주머니에 영구히 들어가고, 매 라운드 돌아옵니다)", x0 + 20, ry, 600, 20, 14, Hud.Warn);
            for (int i = 0; i < sh.packs.Count; i++)
            {
                var o = sh.packs[i]; var p = Data.Packs[o.pack]; float cx = x0 + 20 + i * (cw + 10);
                string desc = "";
                foreach (var t in p.types) desc += Data.Coins[t].d + " ";
                if (Card(cx, ry + 22, cw, 112, p.n, Rules.PackTag(p), desc, "티켓 " + p.p, R.cash >= p.p, o.sold, o.fit)) R.ShopAct("pack", i);
                if (!o.sold && Hud.Button(cx + 150, ry + 22 + 74, 80, 30, o.locked ? "찜 ✔" : "찜", 14)) R.ShopAct("lockp", i);
            }

            ry += 144;
            var pz = Data.Prizes[sh.prize.id];
            Hud.Text("경품 (" + R.prizes.Count + "/" + Data.PrizeSlots + ")", x0 + 20, ry, 300, 20, 14, Hud.Warn);
            if (Card(x0 + 20, ry + 22, cw, 100, pz.n, "한 번 쓰기", pz.d, "티켓 " + pz.p, R.cash >= pz.p && R.prizes.Count < Data.PrizeSlots, sh.prize.sold, false)) R.ShopAct("prize", 0);
            float mx = x0 + 30 + cw;
            Card(mx, ry + 22, cw, 100, "내 칩 (누르면 절반 값에 팝니다)", null, R.chips.Count == 0 ? "아직 없음" : "", null, false, false, false);
            int ci = 0; string sell = null;
            foreach (var kv in R.chips)
            {
                if (Hud.Button(mx + 12 + (ci % 3) * 112, ry + 58 + (ci / 3) * 30, 108, 26, Data.Chips[kv.Key].n + " " + kv.Value, 12)) sell = kv.Key;
                ci++;
            }
            if (sell != null) R.ShopAct("sell", 0, sell);
            string goals = "";
            for (int i = R.round; i < Data.Rounds; i++) goals += (i + 1) + "R " + Data.Fmt(Data.Targets[i]) + (i < Data.Rounds - 1 ? " · " : "");
            if (goals == "") goals = "무한 모드: 매 라운드 ×" + Data.EndlessX.ToString("0");
            Card(mx + cw + 10, ry + 22, cw, 100, "앞으로의 목표", null, goals, null, false, false, false);

            float by = Hud.H - 70;
            GUI.enabled = R.cash >= (sh.rerolls > 0 ? Data.Reroll : 0);
            if (Hud.Button(x0 + 20, by, 280, 44, sh.rerolls > 0 ? "새로고침 · 티켓 " + Data.Reroll : "새로고침 (첫 번째 무료)", 16)) R.ShopAct("reroll", 0);
            GUI.enabled = true;
            if (Hud.Button(x0 + pw - 340, by, 320, 44, (R.round + 1) + " 라운드 시작", 20)) StartRound();
        }

        void DrawEnd()
        {
            float w = Hud.W, pw = 720, x = (w - pw) / 2, y = 150;
            Hud.Rect(0, 0, w, Hud.H, new Color(0, 0, 0, 0.7f));
            Hud.Rect(x, y, pw, 400, Hud.Panel);
            Hud.Rect(x, y, pw, 6, won ? Hud.Good : Hud.Bad);
            Hud.Text(won ? "완주!" : "여기까지", x, y + 26, pw, 60, 46, won ? Hud.Good : Hud.Ink, TextAnchor.MiddleCenter, true);
            Hud.Text(R.ch.n + " · " + (won ? R.round + " 라운드 전부 통과" : (R.round + 1) + " 라운드에서 멈춤"), x, y + 96, pw, 26, 17, Hud.Dim, TextAnchor.MiddleCenter);
            Hud.Text("총점 " + Data.Fmt(R.run.score) + " · 최고 정산 " + Data.Fmt(R.run.big), x, y + 140, pw, 34, 24, Art.Hex("#ffd23f"), TextAnchor.MiddleCenter, true);
            Hud.Text("최고 콤보 " + R.run.combo + " · 떨어뜨린 동전 " + Data.Fmt(R.run.falls) + " · 룰렛 " + R.run.wheels + "회", x, y + 184, pw, 26, 17, Hud.Ink, TextAnchor.MiddleCenter);
            Hud.Text("역대 최고 " + Data.Fmt(best) + " · 완주 " + wins + "회", x, y + 216, pw, 26, 15, Hud.Dim, TextAnchor.MiddleCenter);
            float bx = x + 40, bw = (pw - 100) / 3;
            if (Hud.Button(bx, y + 300, bw, 54, "한 판 더 (R)", 19)) startReq = charSel;
            if (Hud.Button(bx + bw + 10, y + 300, bw, 54, "처음 화면", 19)) { ClearCoins(); phase = Phase.Title; }
            if (won && Hud.Button(bx + (bw + 10) * 2, y + 300, bw, 54, "무한 모드로 계속", 19))
            {
                R.endless = true;
                R.OpenShop("무한 모드: 목표가 라운드마다 " + Data.EndlessX.ToString("0") + "배.");
                phase = Phase.Shop;
            }
        }
    }
}
