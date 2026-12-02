// PROTOTYPE - NOT FOR PRODUCTION
// Question: do the three party-game concepts hold up in 3D with primitive-only art? Date: 2026-11-29
using System.Collections.Generic;
using UnityEngine;

namespace PartyTrio.Core
{
    /// <summary>
    /// Builds shapes from Unity's built-in primitives: floors, walls, roads, lights, and the
    /// fallback for any model that is missing (see Models).
    /// Colliders are stripped because every game runs its own small simulation.
    /// </summary>
    public static class Prim
    {
        static Material baseMat;
        static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();

        /// <summary>Parses "#rrggbb".</summary>
        public static Color Hex(string hex)
        {
            Color c;
            return ColorUtility.TryParseHtmlString(hex, out c) ? c : Color.magenta;
        }

        /// <summary>Shared material for a colour. glow above 0 makes it emissive (neon look).</summary>
        public static Material Mat(Color c, float glow = 0f)
        {
            string key = ColorUtility.ToHtmlStringRGBA(c) + "_" + glow.ToString("0.00");
            Material m;
            if (cache.TryGetValue(key, out m) && m != null) return m;
            if (baseMat == null)
            {
                var tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
                baseMat = tmp.GetComponent<Renderer>().sharedMaterial;
                Object.Destroy(tmp);
            }
            m = new Material(baseMat);
            m.color = c;
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.15f);
            if (glow > 0f && m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                // No HDR or bloom here, so emission above 1 only clips every channel to white
                // (pink, red and green neon all came out white). Keep the hue: trade lit colour for emission.
                float k = Mathf.Clamp01(glow);
                Color lit = c * (1f - 0.85f * k); lit.a = c.a;
                m.color = lit;
                m.SetColor("_EmissionColor", c * (0.9f * k));
            }
            cache[key] = m;
            return m;
        }

        /// <summary>Creates a primitive under a parent with local position, scale and colour.</summary>
        public static GameObject Make(PrimitiveType type, Transform parent, string name, Vector3 pos, Vector3 scale, Color c, float glow = 0f)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            var col = go.GetComponent<Collider>();
            if (col != null) Object.Destroy(col);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = Mat(c, glow);
            return go;
        }

        public static GameObject Box(Transform parent, string name, Vector3 pos, Vector3 size, Color c, float glow = 0f)
        { return Make(PrimitiveType.Cube, parent, name, pos, size, c, glow); }

        public static GameObject Ball(Transform parent, string name, Vector3 pos, float diameter, Color c, float glow = 0f)
        { return Make(PrimitiveType.Sphere, parent, name, pos, Vector3.one * diameter, c, glow); }

        /// <summary>Unity's cylinder is 2 units tall, so height is halved for the scale.</summary>
        public static GameObject Cyl(Transform parent, string name, Vector3 pos, float diameter, float height, Color c, float glow = 0f)
        { return Make(PrimitiveType.Cylinder, parent, name, pos, new Vector3(diameter, height * 0.5f, diameter), c, glow); }

        /// <summary>Unity's capsule is 2 units tall.</summary>
        public static GameObject Capsule(Transform parent, string name, Vector3 pos, float diameter, float height, Color c, float glow = 0f)
        { return Make(PrimitiveType.Capsule, parent, name, pos, new Vector3(diameter, height * 0.5f, diameter), c, glow); }

        /// <summary>Changes the colour of an existing primitive.</summary>
        public static void Paint(GameObject go, Color c, float glow = 0f)
        {
            if (go != null) go.GetComponent<Renderer>().sharedMaterial = Mat(c, glow);
        }

        /// <summary>Stretches a unit cube between two points (chains, guide lines).</summary>
        public static void Stretch(Transform t, Vector3 a, Vector3 b, float thickness)
        {
            Vector3 d = b - a;
            float len = d.magnitude;
            t.position = (a + b) * 0.5f;
            if (len > 0.0001f) t.rotation = Quaternion.LookRotation(d / len);
            t.localScale = new Vector3(thickness, thickness, Mathf.Max(len, 0.0001f));
        }

        static readonly string[] PersonModels = { "person_a", "person_b", "person_c", "person_d", "person_e", "person_f" };

        /// <summary>Picks a character model for a name, the same one every time. "staff" gets the uniformed one.</summary>
        public static string PersonModel(string name)
        {
            if (name == "staff" && Models.Has("staff")) return "staff";
            int h = 17;
            foreach (char ch in name) h = h * 31 + ch;
            string m = PersonModels[(h & 0x7fffffff) % PersonModels.Length];
            return Models.Has(m) ? m : "person";
        }

        /// <summary>A person: a CC0 character model with the shirt in colour c, or primitives if no model loads.</summary>
        public static Transform Person(Transform parent, string name, Color c, bool luggage)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            if (Models.Spawn(root, PersonModel(name), Vector3.zero, c, 0f, 0.15f) != null)
            {
                if (luggage) Models.Spawn(root, "suitcase", new Vector3(0.45f, 0, -0.15f), Color.Lerp(c, Hex("#8a6b3d"), 0.6f));
                return root;
            }
            Capsule(root, "body", new Vector3(0, 0.75f, 0), 0.6f, 1.5f, c, 0.25f);
            Ball(root, "head", new Vector3(0, 1.72f, 0), 0.42f, Hex("#f1d2b6"));
            if (luggage) Box(root, "bag", new Vector3(0.45f, 0.4f, -0.2f), new Vector3(0.35f, 0.7f, 0.5f), Hex("#8a6b3d"));
            return root;
        }
    }
}
