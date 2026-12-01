// PROTOTYPE - NOT FOR PRODUCTION
// Question: does the v6 coin-pusher roguelike hold up with real 3D coin physics? Date: 2026-11-29
using UnityEngine;

namespace CoinPusher
{
    /// <summary>
    /// The room around the machine: arcade carpet, a dark wall with neon tubes, two neighbouring
    /// cabinets, and light panels overhead that exist mainly to be reflected in the coins.
    /// Everything is generated; nothing here collides.
    /// </summary>
    public static class Stage
    {
        static ReflectionProbe probe;

        /// <summary>Light panels sit on this layer: the reflection probe sees them, the camera does not.</summary>
        public const int ProbeOnlyLayer = 1;
        const float TubeGlow = 0.75f, SignGlow = 0.6f, ScreenGlow = 0.3f;

        public static void Build(Transform parent)
        {
            var root = new GameObject("Stage").transform;
            root.SetParent(parent, false);

            var carpet = Art.Textured(Carpet(), new Vector2(9, 9), 0f, 0.12f);
            Art.Box(root, "floor", new Vector3(0, -6.25f, 8), new Vector3(120, 0.2f, 120), carpet, false);
            var wall = Art.Mat(Art.Hex("#150b22"), 0f, 0.25f);
            Art.Box(root, "backWall", new Vector3(0, 12, -11), new Vector3(120, 44, 0.4f), wall, false);
            Art.Box(root, "leftWall", new Vector3(-34, 12, 10), new Vector3(0.4f, 44, 60), wall, false);
            Art.Box(root, "rightWall", new Vector3(34, 12, 10), new Vector3(0.4f, 44, 60), wall, false);

            // neon tubes on the back wall
            Color pink = Art.Hex("#ff4f9a"), cyan = Art.Hex("#3fe6d6"), gold = Art.Hex("#ffd23f"), violet = Art.Hex("#a674ff");
            float[] xs = { -27f, -22f, -17f, -12.5f, 12.5f, 17f, 22f, 27f };
            for (int i = 0; i < xs.Length; i++)
                Art.Box(root, "tube", new Vector3(xs[i], 8f, -10.7f), new Vector3(0.22f, 30f, 0.22f), Art.Mat(i % 2 == 0 ? pink : cyan, 0, 0.3f, TubeGlow), false);
            Art.Box(root, "tubeH1", new Vector3(-19.5f, 14.5f, -10.7f), new Vector3(15f, 0.22f, 0.22f), Art.Mat(violet, 0, 0.3f, TubeGlow), false);
            Art.Box(root, "tubeH2", new Vector3(19.5f, 14.5f, -10.7f), new Vector3(15f, 0.22f, 0.22f), Art.Mat(violet, 0, 0.3f, TubeGlow), false);

            // neighbouring cabinets, mostly glow
            Cabinet(root, new Vector3(-19f, -6.15f, 1f), 14f, cyan, pink);
            Cabinet(root, new Vector3(19f, -6.15f, 1f), -14f, gold, violet);
            Cabinet(root, new Vector3(-30f, -6.15f, 6f), 28f, pink, gold);
            Cabinet(root, new Vector3(30f, -6.15f, 6f), -28f, violet, cyan);

            // overhead light panels: out of the camera's view, but the coins mirror them
            Art.Box(root, "softbox", new Vector3(0, 24, 9), new Vector3(16, 0.3f, 22), Art.Mat(Art.Hex("#fff4e0"), 0, 0.2f, 1.4f), false);
            Art.Box(root, "softboxL", new Vector3(-16, 18, 16), new Vector3(0.3f, 14, 14), Art.Mat(pink, 0, 0.2f, 0.55f), false);
            Art.Box(root, "softboxR", new Vector3(16, 18, 16), new Vector3(0.3f, 14, 14), Art.Mat(cyan, 0, 0.2f, 0.55f), false);
            Art.Box(root, "softboxF", new Vector3(0, 14, 40), new Vector3(30, 14, 0.3f), Art.Mat(Art.Hex("#ffe2b8"), 0, 0.2f, 0.8f), false);
            foreach (var r in root.GetComponentsInChildren<Renderer>())
                if (r.name.StartsWith("softbox")) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.gameObject.layer = ProbeOnlyLayer; }

            var pg = new GameObject("Probe");
            pg.transform.SetParent(root, false);
            pg.transform.position = new Vector3(0, 4.5f, 9f);
            probe = pg.AddComponent<ReflectionProbe>();
            probe.mode = UnityEngine.Rendering.ReflectionProbeMode.Realtime;
            probe.refreshMode = UnityEngine.Rendering.ReflectionProbeRefreshMode.ViaScripting;
            probe.timeSlicingMode = UnityEngine.Rendering.ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            probe.size = new Vector3(140, 90, 140);
            probe.resolution = 256;
            probe.hdr = true;
            probe.clearFlags = UnityEngine.Rendering.ReflectionProbeClearFlags.SolidColor;
            probe.backgroundColor = Art.Hex("#120a1c");
            probe.nearClipPlane = 0.3f; probe.farClipPlane = 150f;
            probe.intensity = 1.15f;
        }

        /// <summary>Re-renders what the coins reflect. Called when the pile is rebuilt.</summary>
        public static void RefreshProbe() { if (probe != null) probe.RenderProbe(); }

        static void Cabinet(Transform root, Vector3 pos, float yaw, Color a, Color b)
        {
            var g = new GameObject("cabinet").transform;
            g.SetParent(root, false);
            g.position = pos; g.rotation = Quaternion.Euler(0, yaw, 0);
            var body = Art.Mat(Art.Hex("#1c1230"), 0.2f, 0.6f);
            Art.Box(g, "body", new Vector3(0, 6.5f, 0), new Vector3(7.5f, 13f, 7f), body, false);
            Art.Box(g, "hood", new Vector3(0, 13.8f, 0.6f), new Vector3(7.9f, 1.8f, 8f), body, false);
            Art.Box(g, "sign", new Vector3(0, 13.8f, 4.62f), new Vector3(7f, 1.2f, 0.1f), Art.Mat(a, 0, 0.3f, SignGlow), false);
            var screen = Art.Box(g, "screen", new Vector3(0, 9f, 3.56f), new Vector3(6f, 4.2f, 0.1f), Art.Mat(b, 0, 0.5f, ScreenGlow), false);
            screen.transform.localRotation = Quaternion.Euler(-12, 0, 0);
            Art.Box(g, "panel", new Vector3(0, 5.6f, 4.2f), new Vector3(7.5f, 0.5f, 2.2f), body, false);
            Art.Box(g, "stripL", new Vector3(-3.8f, 6.5f, 3.52f), new Vector3(0.14f, 13f, 0.14f), Art.Mat(a, 0, 0.3f, SignGlow), false);
            Art.Box(g, "stripR", new Vector3(3.8f, 6.5f, 3.52f), new Vector3(0.14f, 13f, 0.14f), Art.Mat(a, 0, 0.3f, SignGlow), false);
        }

        /// <summary>Old-arcade carpet: dark ground with scattered bright confetti shapes.</summary>
        static Texture2D Carpet()
        {
            const int n = 256;
            var t = new Texture2D(n, n, TextureFormat.RGB24, true);
            var rnd = new System.Random(11);
            var px = new Color[n * n];
            Color ground = Art.Hex("#170d26");
            for (int i = 0; i < px.Length; i++) px[i] = ground * (0.85f + 0.3f * (float)rnd.NextDouble());
            Color[] ink = { Art.Hex("#ff4f9a"), Art.Hex("#3fe6d6"), Art.Hex("#ffd23f"), Art.Hex("#a674ff") };
            for (int k = 0; k < 70; k++)
            {
                int cx = rnd.Next(n), cy = rnd.Next(n), kind = rnd.Next(3), len = 6 + rnd.Next(10);
                Color c = ink[rnd.Next(ink.Length)] * 0.55f;
                float ang = (float)rnd.NextDouble() * Mathf.PI;
                for (int s = -len; s <= len; s++)
                    for (int wv = -1; wv <= 1; wv++)
                    {
                        float fx, fy;
                        if (kind == 0) { fx = cx + Mathf.Cos(ang) * s - Mathf.Sin(ang) * wv; fy = cy + Mathf.Sin(ang) * s + Mathf.Cos(ang) * wv; }
                        else if (kind == 1) { float a2 = s / (float)len * Mathf.PI; fx = cx + Mathf.Cos(a2) * (len * 0.6f + wv); fy = cy + Mathf.Sin(a2) * (len * 0.6f + wv); }
                        else { fx = cx + s; fy = cy + Mathf.Sin(s * 0.9f) * 3f + wv; }
                        int ix = ((Mathf.RoundToInt(fx) % n) + n) % n, iy = ((Mathf.RoundToInt(fy) % n) + n) % n;
                        px[iy * n + ix] = c;
                    }
            }
            t.SetPixels(px); t.Apply(true);
            t.wrapMode = TextureWrapMode.Repeat; t.anisoLevel = 8;
            return t;
        }
    }
}
