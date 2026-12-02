// PROTOTYPE - NOT FOR PRODUCTION
// Question: do the three party-game concepts hold up in 3D with simple modelled art? Date: 2026-11-29
using System.Collections.Generic;
using UnityEngine;

namespace PartyTrio.Core
{
    /// <summary>
    /// Loads the Blender-made models in Assets/Resources/Models (built by tools/make_models.py).
    /// The colour of every surface is carried by its material name, so nothing depends on how
    /// Unity imports the .mtl file: "c_rrggbb" plain, "e_rrggbb" glowing, "tint" per-player colour.
    /// Spawn returns null when a model is missing, and callers fall back to primitives.
    /// </summary>
    public static class Models
    {
        static readonly Dictionary<string, GameObject> loaded = new Dictionary<string, GameObject>();
        static readonly HashSet<string> warned = new HashSet<string>();

        /// <summary>Remembers which material slots of a spawned model take the tint.</summary>
        public sealed class TintSlots : MonoBehaviour
        {
            public readonly List<Renderer> Renderers = new List<Renderer>();
            public readonly List<int> Slots = new List<int>();
        }

        /// <summary>True when the model file exists in Resources.</summary>
        public static bool Has(string name) { return Load(name) != null; }

        static GameObject Load(string name)
        {
            GameObject src;
            if (loaded.TryGetValue(name, out src)) return src;
            src = Resources.Load<GameObject>("Models/" + name);
            if (src == null && warned.Add(name)) Debug.LogWarning("PartyTrio: model '" + name + "' not found, using primitives instead");
            loaded[name] = src;
            return src;
        }

        /// <summary>Instantiates a model under a parent. tint colours the "tint" surfaces, glow makes them emissive.</summary>
        public static GameObject Spawn(Transform parent, string name, Vector3 localPos, Color tint, float yaw = 0f, float glow = 0f)
        {
            var src = Load(name);
            if (src == null) return null;
            var go = Object.Instantiate(src, parent, false);
            go.name = name;
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(0, yaw, 0);
            var slots = go.AddComponent<TintSlots>();
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    string n = mats[i] != null ? mats[i].name : "";
                    Color c;
                    if (n.StartsWith("tint")) { slots.Renderers.Add(r); slots.Slots.Add(i); mats[i] = Prim.Mat(tint, glow); }
                    else if (n.Length >= 8 && (n[0] == 'c' || n[0] == 'e') && n[1] == '_' && ColorUtility.TryParseHtmlString("#" + n.Substring(2, 6), out c))
                        mats[i] = Prim.Mat(c, n[0] == 'e' ? 1f : 0f);
                    else if (mats[i] != null) mats[i] = Prim.Mat(mats[i].color);
                }
                r.sharedMaterials = mats;
            }
            foreach (var col in go.GetComponentsInChildren<Collider>()) Object.Destroy(col);
            return go;
        }

        /// <summary>Recolours the tint surfaces of a spawned model (hit flashes, dead drones).</summary>
        public static void Tint(GameObject go, Color c, float glow = 0f)
        {
            if (go == null) return;
            var slots = go.GetComponent<TintSlots>();
            if (slots == null) { Prim.Paint(go, c, glow); return; }
            var m = Prim.Mat(c, glow);
            for (int i = 0; i < slots.Renderers.Count; i++)
            {
                var mats = slots.Renderers[i].sharedMaterials;
                mats[slots.Slots[i]] = m;
                slots.Renderers[i].sharedMaterials = mats;
            }
        }
    }
}
