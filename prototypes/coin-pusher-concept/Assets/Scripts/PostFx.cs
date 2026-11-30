// PROTOTYPE - NOT FOR PRODUCTION
// Question: does the v6 coin-pusher roguelike hold up with real 3D coin physics? Date: 2026-11-29
using UnityEngine;

namespace CoinPusher
{
    /// <summary>
    /// Camera finish: bright things bleed light (bloom), the corners darken a little, and the
    /// picture is tone-mapped so highlights roll off instead of clipping to white.
    /// Does nothing if the shader is missing, so the game still runs without it.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class PostFx : MonoBehaviour
    {
        public float threshold = 1.05f, intensity = 0.85f, vignette = 0.85f, saturation = 1.12f, exposure = 1.2f;
        public int iterations = 3;

        /// <summary>Extra bloom for big moments (fever, payouts); fades back on its own.</summary>
        public float kick;

        Material mat;

        void OnEnable()
        {
            var sh = Resources.Load<Shader>("Shaders/CoinPusherPost");
            if (sh != null && sh.isSupported) mat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
            else Debug.LogWarning("[CP] post shader missing or unsupported; running without bloom");
        }

        void Update() { if (kick > 0) kick = Mathf.Max(0, kick - Time.unscaledDeltaTime * 1.5f); }

        void OnRenderImage(RenderTexture src, RenderTexture dst)
        {
            if (mat == null) { Graphics.Blit(src, dst); return; }
            int w = Mathf.Max(8, src.width / 4), h = Mathf.Max(8, src.height / 4);
            var a = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.DefaultHDR);
            var b = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.DefaultHDR);
            a.filterMode = FilterMode.Bilinear; b.filterMode = FilterMode.Bilinear;
            mat.SetVector("_Params", new Vector4(threshold, intensity + kick, vignette, saturation));
            mat.SetFloat("_Exposure", exposure);
            Graphics.Blit(src, a, mat, 0);
            for (int i = 0; i < iterations; i++)
            {
                float s = 1f + i * 1.25f;
                mat.SetVector("_Dir", new Vector4(s, 0, 0, 0)); Graphics.Blit(a, b, mat, 1);
                mat.SetVector("_Dir", new Vector4(0, s, 0, 0)); Graphics.Blit(b, a, mat, 1);
            }
            mat.SetTexture("_BloomTex", a);
            Graphics.Blit(src, dst, mat, 2);
            RenderTexture.ReleaseTemporary(a); RenderTexture.ReleaseTemporary(b);
        }
    }
}
