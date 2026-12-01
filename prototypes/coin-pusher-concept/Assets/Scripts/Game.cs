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
        public bool perfect, rain, thrown;
        public float blastT, cd, fuse, age;
        public Rigidbody rb;
        public MeshFilter mf;
        public MeshRenderer mr;
        public MeshCollider mc;

        void OnCollisionEnter(Collision c)
        {
            if (state != 0 || game == null) return;
            // A thrown coin that grazes the side glass is still flying: only a surface underneath counts as landing.
            Vector3 at = transform.position, n = Vector3.up;
            if (c.contactCount > 0) { var k = c.GetContact(0); at = k.point; n = k.normal; }
            if (thrown && Mathf.Abs(n.y) < 0.5f) return;
            game.Landed(this, c.relativeVelocity.magnitude, at);
        }
    }

    /// <summary>
    /// The machine, the physics coins and the screen. Rules decides what things are worth;
    /// this class turns PhysX events (a coin left the board) into rule calls and draws the result.
    /// Creates itself when Play starts in any scene, so the project needs no scene file.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public partial class Game : MonoBehaviour, IWorld
    {
        public enum Phase { Title, Play, Shop, End }

        /// <summary>Test switches: the computer plays (used by the batch-mode check).</summary>
        public static bool Auto;
        public static int AutoChar;
        public static bool AutoBuy = true;
        /// <summary>Test bot aims at the densest pile near the front edge instead of at random.</summary>
        public static bool AutoSmart;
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
        LineRenderer traj; Transform landRing, perfectStrip;
        Material lampOn, lampOff, ringMat, stripMat;
        readonly List<Vector3> trajPts = new List<Vector3>();
        bool resolving, aimValid, aimPerfect, holdShelf;
        float holdT;
        float phEnd, resolveT, aimYaw, aimPow = 0.6f, laneAim, botT;
        Vector3 aimHit;
        readonly List<GameObject> towerCoins = new List<GameObject>();
        PhysicsMaterial coinPm, feltPm, slickPm, shelfPm;
        ParticleSystem ps;
        Light sun, lampA, lampB, lampC;

        float ph, shelfZ, laneX, cd, idle, sinceDrop, touchT, feverRainT;
        float shk, slowT, flashA, lastTone, bulbT, roundTime;
        bool warm, paused, labels, won, mouseAim = true, piled, titleReq;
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
            QualitySettings.shadowDistance = 70f;
            QualitySettings.shadows = ShadowQuality.All;
            QualitySettings.shadowResolution = ShadowResolution.VeryHigh;
            QualitySettings.shadowCascades = 2;
            QualitySettings.pixelLightCount = 6;
            QualitySettings.realtimeReflectionProbes = true;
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
            Cam.allowHDR = true; Cam.allowMSAA = true;
            Cam.cullingMask = ~(1 << Stage.ProbeOnlyLayer);
            camGo.AddComponent<PostFx>();
            camGo.AddComponent<AudioListener>();
            camPos = new Vector3(0, 17.5f, 29.5f); camLook = new Vector3(0, 2.0f, 7.0f);
            Cam.transform.position = camPos; Cam.transform.LookAt(camLook);

            sun = NewLight("Sun", LightType.Directional, Art.Hex("#fff2dd"), 0.6f);
            sun.shadows = LightShadows.Soft; sun.shadowStrength = 0.75f;
            sun.transform.rotation = Quaternion.Euler(58, -22, 0);
            lampA = NewLight("LampWarm", LightType.Point, Art.Hex("#ffe2b4"), 1.55f); lampA.range = 34; lampA.transform.position = new Vector3(0, 9, 9);
            lampB = NewLight("LampPink", LightType.Point, Art.Hex("#ff5d8f"), 1.1f); lampB.range = 26; lampB.transform.position = new Vector3(-10, 5, 15);
            lampC = NewLight("LampCyan", LightType.Point, Art.Hex("#4be0c8"), 1.1f); lampC.range = 26; lampC.transform.position = new Vector3(10, 5, 15);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.10f, 0.085f, 0.15f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogDensity = 0.011f;
            RenderSettings.fogColor = Art.Hex("#140a20");
            Art.SetupReflections();

            coinPm = new PhysicsMaterial("coin") { dynamicFriction = 0.15f, staticFriction = 0.17f, bounciness = 0.06f };
            feltPm = new PhysicsMaterial("felt") { dynamicFriction = 0.03f, staticFriction = 0.04f, bounciness = 0.02f, frictionCombine = PhysicsMaterialCombine.Minimum };
            slickPm = new PhysicsMaterial("slick") { dynamicFriction = 0.02f, staticFriction = 0.02f, bounciness = 0.05f, frictionCombine = PhysicsMaterialCombine.Minimum };
            shelfPm = new PhysicsMaterial("shelf") { dynamicFriction = 0.5f, staticFriction = 0.55f, bounciness = 0.02f, frictionCombine = PhysicsMaterialCombine.Maximum };

            coinRoot = new GameObject("Coins").transform; coinRoot.SetParent(transform, false);
            BuildMachine();
            Stage.Build(transform);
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
            Solid("glassL", new Vector3(-hw - 0.05f, 5.5f, (Data.WallZ + ez) / 2f), new Vector3(0.1f, 5f, ez - Data.WallZ), slickPm, false, red);
            Solid("glassR", new Vector3(hw + 0.05f, 5.5f, (Data.WallZ + ez) / 2f), new Vector3(0.1f, 5f, ez - Data.WallZ), slickPm, false, red);
            Solid("scraper", new Vector3(0, (st + 0.06f + 8f) / 2f, Data.WallZ - 0.75f), new Vector3(hw * 2f + 3.2f, 8f - st - 0.06f, 1.5f), slickPm, v, dark);
            float tf = Data.TrayFloor, tz = Data.TrayFront;
            Solid("trayFloor", new Vector3(0, tf - 0.25f, (ez + tz) / 2f), new Vector3(hw * 2f + 1.6f, 0.5f, tz - ez + 0.6f), feltPm, v, feltM);
            Solid("trayL", new Vector3(-hw - 0.5f, (tf - 0.6f) / 2f, (ez + tz) / 2f), new Vector3(0.4f, -0.6f - tf, tz - ez + 0.6f), slickPm, v, red);
            Solid("trayR", new Vector3(hw + 0.5f, (tf - 0.6f) / 2f, (ez + tz) / 2f), new Vector3(0.4f, -0.6f - tf, tz - ez + 0.6f), slickPm, v, red);
            Solid("trayBack", new Vector3(0, (tf - 0.6f) / 2f, ez - 0.3f), new Vector3(hw * 2f + 1.6f, -0.6f - tf, 0.5f), slickPm, v, dark);
            Solid("trayLip", new Vector3(0, tf + 0.7f, tz + 0.15f), new Vector3(hw * 2f + 1.6f, 1.4f, 0.3f), slickPm, v, red);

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
            BuildAimProps();
        }

        static Material Additive(Texture2D tex, Color c)
        {
            // Aim marks are alpha-blended and drawn over everything: added light vanished against the bright
            // coins, and a ring lying on the pile was half buried by the coins next to it.
            var sh = Shader.Find("UI/Default");
            if (sh == null) sh = Shader.Find("Sprites/Default");
            var m = new Material(sh) { mainTexture = tex };
            if (m.HasProperty("unity_GUIZTestMode")) m.SetInt("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.Always);
            m.renderQueue = 3100;
            Tint(m, c);
            return m;
        }

        static void Tint(Material m, Color c) { if (m.HasProperty("_TintColor")) m.SetColor("_TintColor", c); else m.color = c; }

        /// <summary>One dash of the aim line: a solid rounded bar covering 55% of the tile, so the path reads as a dashed line.</summary>
        static Texture2D DashTex()
        {
            const int w = 64, h = 16;
            var t = new Texture2D(w, h, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w, v = Mathf.Abs((y + 0.5f) / h * 2f - 1f);
                    float a = Mathf.Clamp01((0.55f - u) * 12f) * Mathf.Clamp01(u * 12f) * Mathf.Clamp01((0.8f - v) * 4f);
                    px[y * w + x] = new Color(1, 1, 1, a);
                }
            t.SetPixels(px); t.Apply(true);
            return t;
        }

        static Texture2D RingTex()
        {
            const int n = 128;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f, r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = r > 1f ? 0f : Mathf.Clamp01(1f - Mathf.Abs(r - 0.92f) / 0.075f) + 0.12f;
                    px[y * n + x] = new Color(1, 1, 1, a);
                }
            t.SetPixels(px); t.Apply(true);
            return t;
        }

        /// <summary>Dotted trajectory, landing ring (impact radius) and the "딱!" strip.</summary>
        void BuildAimProps()
        {
            var lg = new GameObject("Trajectory"); lg.transform.SetParent(machine, false);
            traj = lg.AddComponent<LineRenderer>();
            traj.useWorldSpace = true; traj.widthMultiplier = 0.2f; traj.numCapVertices = 2;
            traj.textureMode = LineTextureMode.Tile; traj.alignment = LineAlignment.View;
            traj.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; traj.receiveShadows = false;
            traj.sharedMaterial = Additive(DashTex(), new Color(1f, 0.85f, 0.4f, 1f));
            traj.sharedMaterial.mainTextureScale = new Vector2(1.5f, 1f);
            traj.enabled = false;

            var rq = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(rq.GetComponent<Collider>());
            rq.name = "LandRing"; rq.transform.SetParent(machine, false);
            rq.transform.rotation = Quaternion.Euler(90, 0, 0);
            ringMat = Additive(RingTex(), new Color(1f, 0.8f, 0.35f, 1f));
            var rr = rq.GetComponent<MeshRenderer>(); rr.sharedMaterial = ringMat; rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            landRing = rq.transform; rq.SetActive(false);

            var sq = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(sq.GetComponent<Collider>());
            sq.name = "PerfectStrip"; sq.transform.SetParent(machine, false);
            sq.transform.rotation = Quaternion.Euler(90, 0, 0);
            stripMat = Additive(Texture2D.whiteTexture, new Color(1f, 0.45f, 0.75f, 0.5f));
            var sr = sq.GetComponent<MeshRenderer>(); sr.sharedMaterial = stripMat; sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            perfectStrip = sq.transform; sq.SetActive(false);

            lampOn = Art.Mat(Art.Hex("#ff7fc0"), 0, 0.4f, 1f); lampOff = Art.Mat(Art.Hex("#3a3340"));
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
            var sprite = Shader.Find("Legacy Shaders/Particles/Additive");
            if (sprite == null) sprite = Shader.Find("Sprites/Default");
            if (sprite != null) r.sharedMaterial = new Material(sprite) { mainTexture = Art.SoftDot() };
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

        /// <summary>Called by a coin on its first contact after being thrown or rained.</summary>
        public void Landed(Coin c, float speed, Vector3 at)
        {
            c.state = 1;
            if (warm) return;
            if (c.thrown)
            {
                c.thrown = false; holdShelf = false;
                c.rb.collisionDetectionMode = CollisionDetectionMode.Discrete;
                // A thrown coin lands with a thud: without this it keeps most of its forward speed and skids
                // across the pile, and a far throw runs straight off the front edge into the tray.
                Vector3 lv = c.rb.linearVelocity; lv.x *= Data.LandKeep; lv.z *= Data.LandKeep; c.rb.linearVelocity = lv;
                c.rb.angularVelocity *= Data.LandKeep;
                c.perfect = InPerfect(at);
                if (c.perfect)
                {
                    AddFloat("딱!", at + Vector3.up * 0.8f, Art.Hex("#ff9de0"));
                    Tone(1320, 0.07f, 0.2f);
                }
                else Tone(900 + Rand(-80, 80), 0.05f, 0.1f);
                Impact(at, speed, c);
            }
            if (c.type == "tnt") c.fuse = Data.TntFuse;
        }

        bool InPerfect(Vector3 at)
        {
            return Mathf.Abs(at.x) < Data.HalfW && at.z >= shelfZ - 0.15f && at.z <= shelfZ + R.PerfectZone();
        }

        /// <summary>The landing shock: nearby coins are shoved forward, harder the faster the coin came down.</summary>
        void Impact(Vector3 at, float speed, Coin src)
        {
            float k = Mathf.Clamp01(speed / Data.ImpactRef) * (src.perfect ? Data.PerfectImpact : 1f);
            float rad = Data.ImpactRad * (1f + R.Stat("impactRad")) * (src.perfect ? Data.PerfectRad : 1f);
            int hit = 0;
            foreach (var c in coins)
            {
                if (c == null || c == src || c.state != 1) continue;
                Vector3 d = c.rb.position - at;
                if (Mathf.Abs(d.y) > 1.2f) continue;
                d.y = 0;
                float dist = d.magnitude;
                if (dist >= rad) continue;
                float f = (1f - dist / rad) * Data.ImpactForce * k / c.rb.mass;
                Vector3 dir = dist > 0.01f ? d / dist : Vector3.forward;
                c.rb.AddForce(new Vector3(dir.x * f * 0.5f, f * 0.3f, dir.z * f * 0.5f + f * 0.6f), ForceMode.VelocityChange);
                hit++;
            }
            shk = Mathf.Max(shk, 3f + 6f * k);
            Burst(at + Vector3.up * 0.2f, src.perfect ? Art.Hex("#ff9de0") : Art.Hex("#ffd23f"), 8 + Mathf.RoundToInt(14 * k), 6f);
            if (k > 0.5f) Sfx.Noise(0.12f + 0.15f * k);
            idle = 0;
        }

        // ------------------------------------------------------------------ run flow

        public void StartRun(int ch)
        {
            charSel = ch;
            R = new Rules(this, Data.Chars[ch], rnd.Next());
            laneX = laneAim = 0; resolving = false; wheelOn = false; wheelQ = 0; won = false;
            pops.Clear(); floats.Clear(); log.Clear();
            if (!piled) { ClearCoins(); ph = 0; FillBoard(); WarmUp(); }
            piled = false;
            StartRound();
            Stage.RefreshProbe();
        }

        /// <summary>Fills the machine behind the title screen, and keeps that pile for the run that starts next.</summary>
        void Attract()
        {
            ClearCoins(); R = null;
            ph = 0; FillBoard(); WarmUp();
            piled = true;
            Stage.RefreshProbe();
        }

        void Start() { Attract(); }

        void StartRound()
        {
            idle = 0; sinceDrop = 0; cd = 0; roundTime = 0; wheelOn = false; wheelQ = 0; slowT = 0;
            ResetMini();
            R.StartRound();
            int need = Data.BoardFill - BoardCount();
            if (need > 0) Rain(need, "copper");
            for (int i = 0; i < (int)R.Stat("ratSpawn"); i++) Rain(1, "rat");
            phase = Phase.Play; paused = false;
            resolving = false; Resolve(1); // let the refilled pile settle (and the pusher come to rest) before the first throw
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
            R.shakes--; shk = Mathf.Max(shk, 10); idle = 0; Resolve(1);
            foreach (var c in coins)
                if (c != null && c.state == 1)
                    c.rb.AddForce(new Vector3(Rand(-1f, 1f) * Data.ShakeForce, Rand(0.5f, 1f) * Data.ShakeForce, Rand(0.9f, 1.9f) * Data.ShakeForce), ForceMode.VelocityChange);
            Sfx.Noise(0.3f);
            if (auto) Pop("마지막 흔들기!", "아직 끝나지 않았다", 36, "#ff9d4b", 1.1f);
            else Log("판을 흔들었습니다. 남은 횟수 " + R.shakes);
        }

        // ------------------------------------------------------------------ throwing

        static Vector3 LaunchPoint { get { return new Vector3(0, Data.LaunchY, Data.LaunchZ); } }

        /// <summary>Launch velocity for an aim. yaw in degrees (+ = world +X), power 0..1 = landing distance.</summary>
        static Vector3 LaunchVel(float yaw, float pow)
        {
            float D = Mathf.Lerp(Data.AimMinD, Data.AimMaxD, Mathf.Clamp01(pow)), th = Data.LaunchPitch * Mathf.Deg2Rad;
            float h = Mathf.Max(0.1f, Data.LaunchY - Data.AimPlaneY + D * Mathf.Tan(th));
            float v = Mathf.Sqrt(Data.Gravity * D * D / (2f * Mathf.Cos(th) * Mathf.Cos(th) * h));
            float y = yaw * Mathf.Deg2Rad;
            return new Vector3(Mathf.Cos(th) * Mathf.Sin(y), Mathf.Sin(th), Mathf.Cos(th) * Mathf.Cos(y)) * v;
        }

        /// <summary>Sets yaw and power so the throw lands on the board point under the cursor (past the glass = a bank shot).</summary>
        void AimAt(Vector3 screen)
        {
            var ray = Cam.ScreenPointToRay(screen);
            if (ray.direction.y >= -0.01f) return;
            float k = (Data.AimPlaneY - ray.origin.y) / ray.direction.y;
            Vector3 t = ray.origin + ray.direction * k, l = LaunchPoint;
            float dx = t.x - l.x, dz = Mathf.Max(0.3f, t.z - l.z);
            aimYaw = Mathf.Clamp(Mathf.Atan2(dx, dz) * Mathf.Rad2Deg, -Data.AimYawMax, Data.AimYawMax);
            float D = Mathf.Sqrt(dx * dx + dz * dz);
            aimPow = Mathf.Clamp01((D - Data.AimMinD) / (Data.AimMaxD - Data.AimMinD));
        }

        /// <summary>Steps the throw through the same gravity and casts against the real colliders, bouncing off the side glass.</summary>
        void Predict()
        {
            trajPts.Clear(); aimValid = false; aimPerfect = false;
            Vector3 p = LaunchPoint, v = LaunchVel(aimYaw, aimPow);
            trajPts.Add(p);
            const float dt = 1f / 120f;
            int bounces = 0;
            for (int i = 0; i < 600; i++)
            {
                Vector3 nv = v + Physics.gravity * dt, step = (v + nv) * 0.5f * dt;
                v = nv;
                float len = step.magnitude;
                RaycastHit hit;
                if (len > 1e-5f && Physics.SphereCast(p, Data.AimProbe, step / len, out hit, len, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                {
                    Vector3 hp = p + step / len * hit.distance;
                    trajPts.Add(hp);
                    if (Mathf.Abs(hit.normal.y) < 0.5f && bounces < 2)
                    {
                        Vector3 n = hit.normal; float vn = Vector3.Dot(v, n);
                        if (vn < 0) v -= (1f + Data.WallBounce) * vn * n;
                        p = hp + n * 0.03f; bounces++;
                        continue;
                    }
                    aimHit = hit.point; aimValid = true; aimPerfect = InPerfect(hit.point);
                    break;
                }
                p += step;
                if (i % 2 == 0) trajPts.Add(p);
                if (p.y < -3f) break;
            }
        }

        bool CanThrow { get { return phase == Phase.Play && !paused && !resolving && R.hand.Count > 0; } }

        void Throw()
        {
            if (!CanThrow) return;
            var h = R.hand[0]; R.hand.RemoveAt(0);
            var c = Spawn(h.type, LaunchPoint, false, h.bag);
            c.thrown = true;
            c.transform.rotation = Quaternion.Euler(Rand(-4, 4), Rand(0, 360), Rand(-4, 4));
            c.rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            c.rb.linearVelocity = LaunchVel(aimYaw, aimPow);
            c.rb.angularVelocity = new Vector3(0, 14f, 0);
            holdShelf = true; holdT = 0;
            sinceDrop = 0;
            Resolve(Data.ThrowStrokes);
            Sfx.Beep(440, 0.05f, 0.1f); Sfx.Beep(660, 0.06f, 0.08f);
        }

        /// <summary>Runs the pusher for this many more full strokes; play returns to aiming once the board settles.</summary>
        void Resolve(int strokes)
        {
            const float tau = Mathf.PI * 2f;
            float rest = Mathf.Ceil(ph / tau - 0.001f) * tau;
            float end = rest + strokes * tau;
            phEnd = resolving ? Mathf.Max(phEnd, end) : end;
            resolving = true; resolveT = 0; idle = 0;
        }

        void EndResolve()
        {
            resolving = false;
            if (R.combo > 0 || R.pot > 0) R.CashPot();
            if (R.hand.Count > 0) return;
            if (R.score < R.Target() && R.shakes > 0) DoShake(true); else EndRound();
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
            if ((R.fever > 0 || pending.Count > 0) && resolving && phEnd - ph < 0.5f) phEnd += Mathf.PI * 2f; // keep pushing while it rains
            // The pusher waits for the thrown coin to land: if it set off at once, the spot the preview
            // showed in front of it would already be under the shelf when the coin arrived.
            if (holdShelf && (holdT += dt) > Data.HoldMax) holdShelf = false;
            if (ph < phEnd && !holdShelf) MoveShelf(Mathf.Min(dt, (phEnd - ph) / Data.ShelfRate));
            float lim = Data.HalfW - R.LaneWidth() / 2f;
            laneX = Mathf.MoveTowards(laneX, Mathf.Clamp(laneAim, -lim, lim), Data.LaneMove * dt);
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
                if (c.state == 0) { airborne++; if (c.age > 3f) Landed(c, 0f, p); continue; }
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
            if (resolving)
            {
                resolveT += dt;
                bool quiet = airborne == 0 && pending.Count == 0 && R.fever <= 0 && !wheelBusy && !MgActive && stock == 0;
                if (quiet && ph >= phEnd - 1e-4f && (idle > Data.SettleIdle || resolveT > Data.SettleMax)) EndResolve();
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
                if (info.inLane) PocketHit();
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
            if (titleReq) { titleReq = false; Attract(); phase = Phase.Title; }
            if (startReq >= 0) { int ch = startReq; startReq = -1; StartRun(ch); }
            if (Input.GetKeyDown(KeyCode.M)) Sfx.Muted = !Sfx.Muted;
            if (phase == Phase.Play)
            {
                if (Input.GetKeyDown(KeyCode.P) || Input.GetKeyDown(KeyCode.Escape)) paused = !paused;
                if (Input.GetKeyDown(KeyCode.Tab)) speed = speed == 1 ? 2 : speed == 2 ? 4 : 1;
                if (Input.GetKeyDown(KeyCode.L)) labels = !labels;
                if (!paused)
                {
                    MiniUpdate(udt);
                    PlayInput();
                    if (cd > 0) cd -= Time.deltaTime;
                    WheelTick(Mathf.Min(udt, Time.maximumDeltaTime) * speed);
                }
                if (slowT > 0) slowT -= udt;
                Time.timeScale = paused ? 0f : speed * (slowT > 0 ? 0.4f : 1f) * (MgActive ? Data.MgSlow : 1f);
            }
            else
            {
                Time.timeScale = 0f;
                if (Auto) AutoMenus();
                if (phase == Phase.End && Input.GetKeyDown(KeyCode.R)) StartRun(charSel);
                if (phase == Phase.Title) wheel.localRotation = Quaternion.Euler(0, 0, Time.unscaledTime * 20f);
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
            Art.Bulb().SetColor("_EmissionColor", Color.Lerp(Art.Hex("#ffe9a8"), Art.Hex("#7fd4ff"), fever) * (pulse * Art.GlowBoost));
            lampB.intensity = 1.1f + fever * 0.9f * pulse; lampC.intensity = 1.1f + fever * 0.9f * (1f - pulse);
            UpdateProps();
        }

        void PlayInput()
        {
            float udt = Time.unscaledDeltaTime;
            if (MgActive) return; // the click belongs to the mini-game
            if (Auto) { AutoPlay(); return; }
            float vx = Input.mousePosition.x / Mathf.Max(0.01f, Screen.height / Hud.H);
            bool overHud = vx < HudColumn || vx > Hud.W - HudColumn;
            // The camera looks down -Z, so world +X is the left of the screen: A / left arrow raise X.
            float ax = (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow) ? 1f : 0f) - (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow) ? 1f : 0f);
            float ay = (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow) ? 1f : 0f) - (Input.GetKey(KeyCode.DownArrow) ? 1f : 0f);
            if (ax != 0 || ay != 0) mouseAim = false;
            if (Mathf.Abs(Input.GetAxisRaw("Mouse X")) + Mathf.Abs(Input.GetAxisRaw("Mouse Y")) > 0.01f) mouseAim = true;
            if (CanThrow)
            {
                if (ax != 0) aimYaw = Mathf.Clamp(aimYaw + ax * 30f * udt, -Data.AimYawMax, Data.AimYawMax);
                if (ay != 0) aimPow = Mathf.Clamp01(aimPow + ay * 0.5f * udt);
                if (mouseAim && !overHud) AimAt(Input.mousePosition);
                if ((Input.GetMouseButtonDown(0) && !overHud) || Input.GetKeyDown(KeyCode.Space)) Throw();
            }
            else if (resolving)
            {
                // while coins pour, the mouse (or A/D) carries the gold catch lane along the front edge
                if (ax != 0) laneAim = Mathf.Clamp(laneAim + ax * 12f * udt, -Data.HalfW, Data.HalfW);
                if (mouseAim)
                {
                    var ray = Cam.ScreenPointToRay(Input.mousePosition);
                    if (Mathf.Abs(ray.direction.z) > 0.01f)
                    {
                        float k = (Data.EdgeZ - ray.origin.z) / ray.direction.z;
                        if (k > 0) laneAim = Mathf.Clamp((ray.origin + ray.direction * k).x, -Data.HalfW, Data.HalfW);
                    }
                }
            }
            if (Input.GetKeyDown(KeyCode.S)) DoShake(false);
            for (int i = 0; i < 3; i++) if (Input.GetKeyDown(KeyCode.Alpha1 + i)) UsePrize(i);
        }

        /// <summary>Test bot: throws at a random spot on the pile and keeps the lane under the coins nearest the edge.</summary>
        void AutoPlay()
        {
            if (CanThrow)
            {
                botT += Time.deltaTime;
                if (botT < 0.5f) return;
                botT = 0;
                if (R.prizes.Count > 0 && rnd.NextDouble() < 0.25) { UsePrize(0); return; }
                aimYaw = Rand(-30f, 30f); aimPow = Rand(0.35f, 1f);
                if (AutoSmart)
                {
                    // sensible aim: of 40 random aims, take the one whose landing ring covers the most coins near the front edge
                    float best = -1f, by = aimYaw, bp = aimPow;
                    for (int k = 0; k < 40; k++)
                    {
                        aimYaw = Rand(-36f, 36f); aimPow = Rand(0.3f, 1f); Predict();
                        if (!aimValid) continue;
                        float sc = 0;
                        foreach (var c in coins)
                        {
                            if (c == null || c.state != 1 || c.rb.position.z < Data.EdgeZ - 4f) continue;
                            Vector3 d = c.rb.position - aimHit; d.y = 0;
                            if (d.magnitude < Data.ImpactRad) sc += 1f - d.magnitude / Data.ImpactRad;
                        }
                        if (sc > best) { best = sc; by = aimYaw; bp = aimPow; }
                    }
                    aimYaw = by; aimPow = bp;
                }
                Predict(); Throw();
            }
            else if (resolving)
            {
                float sx = 0; int n = 0;
                foreach (var c in coins)
                    if (c != null && c.state == 1 && c.rb.position.z > Data.EdgeZ - 1.2f) { sx += c.rb.position.x; n++; }
                if (n > 0) laneAim = sx / n;
            }
        }

        void UsePrize(int i) { if (phase == Phase.Play && !paused && R.UsePrize(i)) { idle = 0; Resolve(1); Sfx.Beep(784, 0.1f); } }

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
                perfectLamp.GetComponent<Renderer>().sharedMaterial = CanThrow && aimPerfect ? lampOn : lampOff;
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
            bool aim = play && CanThrow;
            aimGhost.gameObject.SetActive(aim); aimBeam.gameObject.SetActive(false);
            traj.enabled = aim; landRing.gameObject.SetActive(aim && aimValid); perfectStrip.gameObject.SetActive(aim);
            if (aim)
            {
                Predict();
                string t = R.hand[0].type; string[] s;
                aimMf.sharedMesh = Art.CoinMesh(t, out s); aimMr.sharedMaterials = Art.CoinMatsFor(t);
                aimGhost.position = LaunchPoint;
                aimGhost.rotation = Quaternion.Euler(0, Time.unscaledTime * 120f, 0);
                traj.positionCount = trajPts.Count;
                for (int i = 0; i < trajPts.Count; i++) traj.SetPosition(i, trajPts[i]);
                var tm = traj.sharedMaterial; tm.mainTextureOffset = new Vector2(-Time.unscaledTime * 1.5f, 0);
                Color col = aimPerfect ? Art.Hex("#ff9de0") : new Color(1f, 0.8f, 0.35f, 1f);
                Tint(tm, new Color(col.r * 1.5f, col.g * 1.5f, col.b * 1.5f, 1f));
                if (aimValid)
                {
                    float d = Data.ImpactRad * (1f + R.Stat("impactRad")) * 2f;
                    landRing.position = aimHit + Vector3.up * 0.06f; landRing.localScale = new Vector3(d, d, 1f);
                    Tint(ringMat, new Color(col.r * 1.3f, col.g * 1.3f, col.b * 1.3f, 0.95f));
                }
                float z = R.PerfectZone();
                perfectStrip.position = new Vector3(0, 0.05f, shelfZ + z / 2f);
                perfectStrip.localScale = new Vector3(Data.HalfW * 2f - 0.2f, z, 1f);
                Tint(stripMat, new Color(1f, 0.4f, 0.75f, aimPerfect ? 0.6f : 0.3f));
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

    }
}
