// PROTOTYPE - NOT FOR PRODUCTION
// Question: does the v6 coin-pusher roguelike hold up with real 3D coin physics? Date: 2026-11-29
using System.Collections.Generic;
using UnityEngine;

namespace CoinPusher
{
    /// <summary>
    /// Looks: materials, the reflection environment, and the models made in Blender
    /// (tools/make_models.py writes them to Assets/Resources/Models). If a model file is
    /// missing the game still runs with a plain generated shape.
    /// </summary>
    public static class Art
    {
        static Material baseMat;
        static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
        static readonly Dictionary<string, Mesh> coinMeshes = new Dictionary<string, Mesh>();
        static readonly Dictionary<string, string[]> coinSlots = new Dictionary<string, string[]>();
        static readonly Dictionary<int, Mesh> prisms = new Dictionary<int, Mesh>();
        static Texture2D felt;

        public static Color Hex(string hex)
        {
            Color c;
            return ColorUtility.TryParseHtmlString(hex, out c) ? c : Color.magenta;
        }

        static Material NewMat()
        {
            if (baseMat == null)
            {
                var tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
                baseMat = tmp.GetComponent<Renderer>().sharedMaterial;
                Object.Destroy(tmp);
            }
            return new Material(baseMat);
        }

        /// <summary>How bright "glow 1" is in HDR. Above 1 so glowing parts feed the bloom.</summary>
        public const float GlowBoost = 2.4f;

        /// <summary>A cached Standard material. glow 0..1 trades lit colour for emission (no HDR here).</summary>
        public static Material Mat(Color c, float metal = 0f, float gloss = 0.3f, float glow = 0f)
        {
            string key = ColorUtility.ToHtmlStringRGBA(c) + metal.ToString("0.00") + gloss.ToString("0.00") + glow.ToString("0.00");
            Material m;
            if (mats.TryGetValue(key, out m) && m != null) return m;
            m = NewMat();
            m.color = c;
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", gloss);
            if (glow > 0f && m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                // The camera renders in HDR with bloom, so emission above 1 reads as light instead of clipping.
                Color lit = c * (1f - 0.6f * Mathf.Clamp01(glow)); lit.a = c.a;
                m.color = lit;
                m.SetColor("_EmissionColor", c * (glow * GlowBoost));
            }
            mats[key] = m;
            return m;
        }

        /// <summary>Material for a named slot of a Blender model (names are set in make_models.py).</summary>
        public static Material Named(string slot)
        {
            string s = slot.ToLowerInvariant();
            // parts added from the reference photos (tools/REFERENCES.md)
            if (s.Contains("mirror")) return Mat(Hex("#dfe6f2"), 1f, 0.96f);
            if (s.Contains("alu")) return Mat(Hex("#aab0ba"), 1f, 0.55f);
            if (s.Contains("ledred")) return Mat(Hex("#ff2a2a"), 0f, 0.4f, 1.2f);
            if (s.Contains("printyellow")) return Mat(Hex("#f2b01e"), 0f, 0.75f);
            if (s.Contains("printred")) return Mat(Hex("#c8162f"), 0f, 0.75f);
            if (s.Contains("printblue")) return Mat(Hex("#141a4a"), 0.1f, 0.7f);
            if (s.Contains("printpurple")) return Mat(Hex("#3a1d6e"), 0.1f, 0.7f);
            if (s.Contains("ledpink")) return Mat(Hex("#ff4f9a"), 0f, 0.4f, 1.3f);
            if (s.Contains("ledcyan")) return Mat(Hex("#3fe6d6"), 0f, 0.4f, 1.3f);
            if (s.Contains("ledgold")) return Mat(Hex("#ffc640"), 0f, 0.4f, 1.3f);
            if (s.Contains("wheeltext")) return Mat(Hex("#fff6d8"), 0f, 0.4f, 0.7f);
            if (s.Contains("glasspane")) return Glass();
            if (s.Contains("shelftop")) return Mat(Hex("#232a4a"), 0.85f, 0.72f);
            if (s.Contains("star")) return Mat(Hex("#ffe28a"), 0f, 0.5f, 1.1f);
            if (s.Contains("gold")) return Mat(Hex("#f2c14e"), 1f, 0.78f);
            if (s.Contains("chrome")) return Mat(Hex("#dfe6f0"), 1f, 0.9f);
            if (s.Contains("felt")) return Felt();
            if (s.Contains("cabinetdark")) return Mat(Hex("#2a1020"), 0.1f, 0.55f);
            if (s.Contains("cabinet")) return Mat(Hex("#b10f2c"), 0.35f, 0.9f);
            if (s.Contains("bulb")) return Bulb();
            if (s.Contains("neon")) return Mat(Hex("#ffd23f"), 0f, 0.4f, 1f);
            if (s.Contains("glass")) return Mat(Hex("#1b2238"), 0.6f, 0.95f);
            if (s.Contains("wheela")) return Mat(Hex("#e63462"), 0.1f, 0.8f, 0.18f);
            if (s.Contains("wheelb")) return Mat(Hex("#2b9eb3"), 0.1f, 0.8f, 0.18f);
            if (s.Contains("wheelc")) return Mat(Hex("#fcab10"), 0.1f, 0.8f, 0.18f);
            if (s.Contains("wheeld")) return Mat(Hex("#44af69"), 0.1f, 0.8f, 0.18f);
            if (s.Contains("black")) return Mat(Hex("#10121a"), 0.2f, 0.5f);
            if (s.Contains("stripe")) return Mat(Hex("#ffd23f"), 0.2f, 0.7f, 0.2f);
            return Mat(Hex("#8a8f9c"), 0.3f, 0.5f);
        }

        static Material bulb;
        /// <summary>The one shared light-bulb material; Game pulses its emission.</summary>
        public static Material Bulb()
        {
            if (bulb == null)
            {
                bulb = NewMat();
                bulb.color = Hex("#3a2d10");
                bulb.EnableKeyword("_EMISSION");
                bulb.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                bulb.SetColor("_EmissionColor", Hex("#ffe9a8") * GlowBoost);
            }
            return bulb;
        }

        static Material feltMat;
        /// <summary>The playfield bed: dark glossy laminate with a printed lattice and a yellow border, as on real machines. One copy covers a whole face.</summary>
        static Material Felt()
        {
            if (feltMat != null) return feltMat;
            if (felt == null)
            {
                const int n = 512;
                felt = new Texture2D(n, n, TextureFormat.RGB24, true);
                var rnd = new System.Random(7);
                var px = new Color[n * n];
                Color a = Hex("#12173a"), b = Hex("#18204c"), line = Hex("#2c3c8c"), gold = Hex("#e0b040");
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        Color c = Color.Lerp(a, b, (float)rnd.NextDouble());
                        float u = (x + y) % 64, v = ((x - y) % 64 + 64) % 64;
                        if (u < 2 || v < 2) c = Color.Lerp(c, line, 0.55f);
                        if ((u < 5 && v < 5)) c = Color.Lerp(c, gold, 0.7f);
                        int edge = Mathf.Min(Mathf.Min(x, n - 1 - x), Mathf.Min(y, n - 1 - y));
                        if (edge >= 10 && edge < 14) c = Color.Lerp(c, gold, 0.8f);
                        px[y * n + x] = c;
                    }
                felt.SetPixels(px); felt.Apply(true);
                felt.wrapMode = TextureWrapMode.Clamp; felt.anisoLevel = 8;
            }
            feltMat = NewMat();
            feltMat.color = Color.white;
            feltMat.mainTexture = felt;
            if (feltMat.HasProperty("_Glossiness")) feltMat.SetFloat("_Glossiness", 0.72f); // real beds are glossy laminate, not felt
            return feltMat;
        }

        /// <summary>A material that shows a generated texture (carpet and the like).</summary>
        public static Material Textured(Texture2D tex, Vector2 tiling, float metal, float gloss)
        {
            var m = NewMat();
            m.color = Color.white; m.mainTexture = tex; m.mainTextureScale = tiling;
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", gloss);
            return m;
        }

        static Material glass;
        /// <summary>Clear cabinet glass: nearly invisible head-on, with reflections at a glance.</summary>
        static Material Glass()
        {
            if (glass != null) return glass;
            glass = NewMat();
            glass.SetFloat("_Mode", 3f);
            glass.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One);
            glass.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            glass.SetInt("_ZWrite", 0);
            glass.DisableKeyword("_ALPHATEST_ON"); glass.DisableKeyword("_ALPHABLEND_ON");
            glass.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            glass.renderQueue = 3000;
            glass.color = new Color(0.75f, 0.9f, 1f, 0.06f);
            glass.SetFloat("_Metallic", 0.1f); glass.SetFloat("_Glossiness", 0.96f);
            return glass;
        }

        static Texture2D softDot;
        /// <summary>Soft round sprite for sparks.</summary>
        public static Texture2D SoftDot()
        {
            if (softDot != null) return softDot;
            const int n = 32;
            softDot = new Texture2D(n, n, TextureFormat.RGBA32, false);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Mathf.Sqrt((x - 15.5f) * (x - 15.5f) + (y - 15.5f) * (y - 15.5f)) / 15.5f;
                    float a = Mathf.Clamp01(1f - d); a *= a;
                    softDot.SetPixel(x, y, new Color(a, a, a, a));
                }
            softDot.Apply(false);
            return softDot;
        }

        /// <summary>
        /// Coin materials by slot. Plain coins are solid metal. Special coins are arcade tokens:
        /// gold rim and emblem around a glossy enamel centre in the coin's colour.
        /// </summary>
        public static Material CoinSlot(string type, string slot)
        {
            var d = Data.Coins[type];
            Color c = Hex(d.col);
            bool plain = d.tag == null || d.tag == "귀금속";
            string s = slot.ToLowerInvariant();
            if (plain)
            {
                if (type == "copper") c = Hex("#c9713a");
                if (type == "silver") c = Hex("#a4abb8"); // satin nickel, not a mirror: mirror-bright silver blew out to white in a pile
                if (s.Contains("emblem")) return Mat(Color.Lerp(c, Color.white, 0.1f), 1f, 0.74f);
                if (s.Contains("enamel")) return Mat(c * 0.8f + new Color(0, 0, 0, 1), 1f, 0.5f);
                return Mat(c, 1f, 0.7f);
            }
            // special coins are coloured plastic chips with a gold-foil print, like real pusher chips
            if (s.Contains("emblem")) return Mat(Hex("#f6d57a"), 1f, 0.8f);
            if (s.Contains("enamel")) return Mat(c * 0.85f + new Color(0, 0, 0, 1), 0f, 0.85f, 0.08f);
            return Mat(c, 0f, 0.8f);
        }

        /// <summary>The visible coin mesh (Blender model, or a generated disc if the file is missing).</summary>
        public static Mesh CoinMesh(string type, out string[] slots)
        {
            Mesh m;
            if (coinMeshes.TryGetValue(type, out m)) { slots = coinSlots[type]; return m; }
            var prefab = Resources.Load<GameObject>("Models/coin_" + type);
            slots = new[] { "Face" };
            if (prefab != null)
            {
                var mf = prefab.GetComponentInChildren<MeshFilter>();
                var mr = prefab.GetComponentInChildren<MeshRenderer>();
                if (mf != null && mf.sharedMesh != null)
                {
                    m = mf.sharedMesh;
                    var sm = mr != null ? mr.sharedMaterials : new Material[0];
                    slots = new string[Mathf.Max(1, m.subMeshCount)];
                    for (int i = 0; i < slots.Length; i++) slots[i] = i < sm.Length && sm[i] != null ? sm[i].name : "Face";
                }
            }
            if (m == null) m = Prism(Data.Coins[type].r, Data.CoinThick, 28);
            coinMeshes[type] = m; coinSlots[type] = slots;
            return m;
        }

        /// <summary>Materials for a coin model's slots, in slot order.</summary>
        public static Material[] CoinMatsFor(string type)
        {
            string[] slots; CoinMesh(type, out slots);
            var o = new Material[slots.Length];
            for (int i = 0; i < o.Length; i++) o[i] = CoinSlot(type, slots[i]);
            return o;
        }

        /// <summary>A flat-capped cylinder (axis Y). Low side counts are used as convex colliders.</summary>
        public static Mesh Prism(float r, float h, int sides)
        {
            int key = Mathf.RoundToInt(r * 1000f) * 100000 + Mathf.RoundToInt(h * 1000f) * 100 + sides;
            Mesh m;
            if (prisms.TryGetValue(key, out m) && m != null) return m;
            var v = new List<Vector3>(); var nrm = new List<Vector3>(); var tri = new List<int>();
            float y = h * 0.5f;
            for (int cap = 0; cap < 2; cap++)
            {
                float s = cap == 0 ? 1f : -1f;
                int c0 = v.Count;
                v.Add(new Vector3(0, y * s, 0)); nrm.Add(Vector3.up * s);
                for (int i = 0; i < sides; i++)
                {
                    float a = i * Mathf.PI * 2f / sides;
                    v.Add(new Vector3(Mathf.Cos(a) * r, y * s, Mathf.Sin(a) * r)); nrm.Add(Vector3.up * s);
                }
                for (int i = 0; i < sides; i++)
                {
                    int p = c0 + 1 + i, q = c0 + 1 + (i + 1) % sides;
                    if (cap == 0) { tri.Add(c0); tri.Add(q); tri.Add(p); } else { tri.Add(c0); tri.Add(p); tri.Add(q); }
                }
            }
            int s0 = v.Count;
            for (int i = 0; i <= sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                var n = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                v.Add(n * r + Vector3.up * y); nrm.Add(n);
                v.Add(n * r - Vector3.up * y); nrm.Add(n);
            }
            for (int i = 0; i < sides; i++)
            {
                int p = s0 + i * 2;
                tri.Add(p); tri.Add(p + 2); tri.Add(p + 1);
                tri.Add(p + 1); tri.Add(p + 2); tri.Add(p + 3);
            }
            m = new Mesh { name = "prism" };
            m.SetVertices(v); m.SetNormals(nrm); m.SetTriangles(tri, 0); m.RecalculateBounds();
            prisms[key] = m;
            return m;
        }

        /// <summary>
        /// Instantiates a Blender model under a parent and repaints its slots with our materials.
        /// Returns null when the model file is missing.
        /// </summary>
        public static GameObject Model(string name, Transform parent)
        {
            var prefab = Resources.Load<GameObject>("Models/" + name);
            if (prefab == null) return null;
            var go = Object.Instantiate(prefab, parent, false);
            go.name = name;
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>())
            {
                var sm = r.sharedMaterials;
                for (int i = 0; i < sm.Length; i++) sm[i] = Named(sm[i] != null ? sm[i].name : "");
                r.sharedMaterials = sm;
            }
            foreach (var c in go.GetComponentsInChildren<Collider>()) Object.Destroy(c);
            return go;
        }

        /// <summary>A plain box (used for invisible colliders and for the fallback look).</summary>
        public static GameObject Box(Transform parent, string name, Vector3 pos, Vector3 size, Material mat, bool collide, bool visible = true)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = size;
            if (!collide) Object.Destroy(go.GetComponent<Collider>());
            var r = go.GetComponent<Renderer>();
            if (!visible) r.enabled = false; else r.sharedMaterial = mat;
            return go;
        }

        /// <summary>
        /// A small generated cube map so metal has something to reflect: a dim warm room
        /// with a bright ceiling strip and a few coloured lamps.
        /// </summary>
        public static void SetupReflections()
        {
            const int n = 64;
            var cube = new Cubemap(n, TextureFormat.RGBA32, true);
            Vector3[] lamps = { new Vector3(0.5f, 0.8f, 0.4f), new Vector3(-0.6f, 0.6f, 0.5f), new Vector3(0f, 0.4f, -0.9f), new Vector3(0.9f, 0.2f, -0.3f) };
            Color[] lampCol = { Hex("#fff1c9"), Hex("#ff7ab8"), Hex("#7fd4ff"), Hex("#ffd23f") };
            for (int f = 0; f < 6; f++)
            {
                var px = new Color[n * n];
                for (int yy = 0; yy < n; yy++)
                    for (int xx = 0; xx < n; xx++)
                    {
                        float u = (xx + 0.5f) / n * 2f - 1f, w = (yy + 0.5f) / n * 2f - 1f;
                        Vector3 d;
                        switch ((CubemapFace)f)
                        {
                            case CubemapFace.PositiveX: d = new Vector3(1, -w, -u); break;
                            case CubemapFace.NegativeX: d = new Vector3(-1, -w, u); break;
                            case CubemapFace.PositiveY: d = new Vector3(u, 1, w); break;
                            case CubemapFace.NegativeY: d = new Vector3(u, -1, -w); break;
                            case CubemapFace.PositiveZ: d = new Vector3(u, -w, 1); break;
                            default: d = new Vector3(-u, -w, -1); break;
                        }
                        d.Normalize();
                        Color c = Color.Lerp(Hex("#120a14"), Hex("#4a3550"), Mathf.Clamp01(d.y * 0.5f + 0.5f));
                        if (d.y > 0.55f && Mathf.Abs(d.x) < 0.45f) c += Hex("#fff4dc") * 0.9f;
                        for (int i = 0; i < lamps.Length; i++)
                        {
                            float k = Mathf.Clamp01((Vector3.Dot(d, lamps[i].normalized) - 0.9f) * 10f);
                            c += lampCol[i] * k;
                        }
                        c.a = 1f;
                        px[yy * n + xx] = c;
                    }
                cube.SetPixels(px, (CubemapFace)f);
            }
            cube.Apply(true);
            RenderSettings.defaultReflectionMode = UnityEngine.Rendering.DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = cube;
            RenderSettings.reflectionIntensity = 1f;
        }
    }
}
