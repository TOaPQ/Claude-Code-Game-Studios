// PROTOTYPE - NOT FOR PRODUCTION
// Question: do the three party-game concepts hold up in 3D with simple modelled art? Date: 2026-11-30
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PartyTrio.Core
{
    /// <summary>
    /// Shared look: surface textures painted in code (no image files), sky, fog and the glow pass.
    /// Every texture is close to white so the material colour still decides the hue.
    /// </summary>
    public static class Look
    {
        static readonly Dictionary<string, Texture2D> tex = new Dictionary<string, Texture2D>();
        static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
        static Material sky;

        static float Hash(int x, int y)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xffff) / 65535f;
            }
        }

        static Texture2D Bake(string key, int size, System.Func<int, int, float> shade)
        {
            Texture2D t;
            if (tex.TryGetValue(key, out t) && t != null) return t;
            t = new Texture2D(size, size, TextureFormat.RGB24, true);
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    byte v = (byte)Mathf.Clamp(Mathf.RoundToInt(shade(x, y) * 255f), 0, 255);
                    px[y * size + x] = new Color32(v, v, v, 255);
                }
            t.SetPixels32(px);
            t.wrapMode = TextureWrapMode.Repeat;
            t.filterMode = FilterMode.Trilinear;
            t.anisoLevel = 4;
            t.Apply(true);
            tex[key] = t;
            return t;
        }

        /// <summary>Polished floor tiles: 4 x 4 slabs with thin joints and a little shade variation.</summary>
        public static Texture2D Tiles
        {
            get
            {
                return Bake("tiles", 256, (x, y) =>
                {
                    int tx = x / 64, ty = y / 64, lx = x % 64, ly = y % 64;
                    if (lx < 2 || ly < 2) return 0.55f;
                    return 0.86f + Hash(tx, ty) * 0.12f + (Hash(x, y) - 0.5f) * 0.03f;
                });
            }
        }

        /// <summary>Wall cladding: skirting at the bottom, a rail line and vertical panel seams.</summary>
        public static Texture2D Panels
        {
            get
            {
                return Bake("panels", 256, (x, y) =>
                {
                    if (y < 10) return 0.45f;
                    if (y > 84 && y < 90) return 0.62f;
                    if (x % 128 < 2) return 0.66f;
                    return (y < 84 ? 0.80f : 0.95f) + (Hash(x / 128, 7) - 0.5f) * 0.05f;
                });
            }
        }

        /// <summary>Asphalt grain.</summary>
        public static Texture2D Asphalt
        {
            get { return Bake("asphalt", 128, (x, y) => 0.78f + Hash(x, y) * 0.16f + Hash(x / 4, y / 4) * 0.06f); }
        }

        /// <summary>Ceiling grid of square acoustic tiles.</summary>
        public static Texture2D Ceiling
        {
            get { return Bake("ceiling", 128, (x, y) => (x % 64 < 2 || y % 64 < 2) ? 0.6f : 0.9f + (Hash(x, y) - 0.5f) * 0.04f); }
        }

        /// <summary>Concrete with faint horizontal pour lines (tower walls).</summary>
        public static Texture2D Concrete
        {
            get { return Bake("concrete", 128, (x, y) => (y % 32 < 1 ? 0.7f : 0.86f) + Hash(x, y) * 0.1f); }
        }

        /// <summary>Material with a colour, one of the textures above and a repeat count.</summary>
        public static Material Mat(Color c, Texture2D t, float tileX, float tileY)
        {
            string key = ColorUtility.ToHtmlStringRGBA(c) + t.GetInstanceID() + "_" + tileX.ToString("0.0") + "_" + tileY.ToString("0.0");
            Material m;
            if (mats.TryGetValue(key, out m) && m != null) return m;
            m = new Material(Prim.Mat(c));
            m.mainTexture = t;
            m.mainTextureScale = new Vector2(tileX, tileY);
            mats[key] = m;
            return m;
        }

        /// <summary>Applies a textured material to a primitive made by Prim.</summary>
        public static GameObject Skin(GameObject go, Color c, Texture2D t, float tileX, float tileY)
        {
            go.GetComponent<Renderer>().sharedMaterial = Mat(c, t, tileX, tileY);
            return go;
        }

        /// <summary>Stops an object from casting shadows (ceilings must let the sun light the room).</summary>
        public static GameObject NoShadow(GameObject go)
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        /// <summary>Evening sky gradient behind the scene, with matching fog and ambient light.</summary>
        public static void Sky(Camera cam, Light sun, Color zenith, Color horizon, Color ground, float fogStart, float fogEnd)
        {
            var sh = Shader.Find("Skybox/Procedural");
            if (sh != null)
            {
                if (sky == null) sky = new Material(sh);
                if (sky.HasProperty("_SkyTint")) sky.SetColor("_SkyTint", zenith);
                if (sky.HasProperty("_GroundColor")) sky.SetColor("_GroundColor", ground);
                if (sky.HasProperty("_AtmosphereThickness")) sky.SetFloat("_AtmosphereThickness", 0.75f);
                if (sky.HasProperty("_Exposure")) sky.SetFloat("_Exposure", 0.55f);
                if (sky.HasProperty("_SunSize")) sky.SetFloat("_SunSize", 0.03f);
                RenderSettings.skybox = sky;
                RenderSettings.sun = sun;
                cam.clearFlags = CameraClearFlags.Skybox;
            }
            else
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = horizon;
            }
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = horizon;
            RenderSettings.fogStartDistance = fogStart;
            RenderSettings.fogEndDistance = fogEnd;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Color.Lerp(zenith, Color.white, 0.25f) * 0.75f;
            RenderSettings.ambientEquatorColor = horizon * 0.9f;
            RenderSettings.ambientGroundColor = ground * 0.8f;
        }

        /// <summary>Indoor or menu look: flat backdrop colour, optional fog, three-tone ambient light.</summary>
        public static void Room(Camera cam, Color backdrop, Color ambientTop, Color ambientSide, Color ambientFloor, float fogStart = 0f, float fogEnd = 0f)
        {
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = backdrop;
            RenderSettings.fog = fogEnd > 0f;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = backdrop;
            RenderSettings.fogStartDistance = fogStart;
            RenderSettings.fogEndDistance = fogEnd;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = ambientTop;
            RenderSettings.ambientEquatorColor = ambientSide;
            RenderSettings.ambientGroundColor = ambientFloor;
        }
    }

    /// <summary>
    /// Glow, vignette and contrast on the shared camera. Switches itself off when the shader
    /// is missing or unsupported, so the games still run without it.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class PostFx : MonoBehaviour
    {
        /// <summary>Brightness above which a pixel starts to glow (0..1).</summary>
        public float Threshold = 0.78f;
        /// <summary>Strength of the glow added back to the picture.</summary>
        public float Intensity = 0.65f;
        /// <summary>Darkening toward the screen corners.</summary>
        public float Vignette = 0.45f;

        Material mat;

        void Awake()
        {
            var sh = Resources.Load<Shader>("Shaders/PartyPost");
            if (sh == null || !sh.isSupported) { Debug.LogWarning("PartyTrio: glow shader unavailable, drawing without it"); enabled = false; return; }
            mat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
        }

        void OnRenderImage(RenderTexture src, RenderTexture dst)
        {
            if (mat == null) { Graphics.Blit(src, dst); return; }
            int w = Mathf.Max(8, src.width / 4), h = Mathf.Max(8, src.height / 4);
            var a = RenderTexture.GetTemporary(w, h, 0, src.format);
            var b = RenderTexture.GetTemporary(w, h, 0, src.format);
            a.filterMode = FilterMode.Bilinear; b.filterMode = FilterMode.Bilinear;
            mat.SetFloat("_Threshold", Threshold);
            Graphics.Blit(src, a, mat, 0);
            for (int i = 0; i < 3; i++)
            {
                float spread = 1f + i;
                mat.SetVector("_Dir", new Vector4(spread, 0, 0, 0));
                Graphics.Blit(a, b, mat, 1);
                mat.SetVector("_Dir", new Vector4(0, spread, 0, 0));
                Graphics.Blit(b, a, mat, 1);
            }
            mat.SetTexture("_Bloom", a);
            mat.SetFloat("_Intensity", Intensity);
            mat.SetFloat("_Vignette", Vignette);
            Graphics.Blit(src, dst, mat, 2);
            RenderTexture.ReleaseTemporary(a);
            RenderTexture.ReleaseTemporary(b);
        }
    }
}
