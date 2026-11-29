// PROTOTYPE - NOT FOR PRODUCTION
// Question: does the v6 coin-pusher roguelike hold up with real 3D coin physics? Date: 2026-11-29
using System.Collections.Generic;
using UnityEngine;

namespace CoinPusher
{
    /// <summary>Tiny generated beeps so the prototypes need no audio files.</summary>
    public static class Sfx
    {
        static AudioSource src;
        static readonly Dictionary<int, AudioClip> clips = new Dictionary<int, AudioClip>();

        /// <summary>Master switch (M key in the launcher).</summary>
        public static bool Muted;

        /// <summary>Plays a short decaying tone.</summary>
        public static void Beep(float freq, float dur = 0.1f, float vol = 0.25f)
        {
            if (Muted) return;
            if (src == null)
            {
                var go = new GameObject("Sfx");
                Object.DontDestroyOnLoad(go);
                src = go.AddComponent<AudioSource>();
                src.playOnAwake = false;
            }
            int key = Mathf.RoundToInt(freq) * 1000 + Mathf.RoundToInt(dur * 100f);
            AudioClip clip;
            if (!clips.TryGetValue(key, out clip))
            {
                const int rate = 22050;
                int n = Mathf.Max(64, Mathf.RoundToInt(rate * dur));
                var data = new float[n];
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)rate;
                    float env = Mathf.Exp(-4f * i / n);
                    data[i] = Mathf.Sign(Mathf.Sin(2f * Mathf.PI * freq * t)) * 0.35f * env;
                }
                clip = AudioClip.Create("beep" + key, n, 1, rate, false);
                clip.SetData(data, 0);
                clips[key] = clip;
            }
            src.PlayOneShot(clip, vol);
        }

        static AudioClip noise;
        /// <summary>A short burst of decaying noise (explosions, shakes, payouts).</summary>
        public static void Noise(float vol = 0.3f)
        {
            if (Muted) return;
            if (src == null) Beep(1f, 0.01f, 0f);
            if (noise == null)
            {
                const int rate = 22050; int n = rate / 3;
                var data = new float[n];
                var rnd = new System.Random(3);
                for (int i = 0; i < n; i++) data[i] = ((float)rnd.NextDouble() * 2f - 1f) * (1f - i / (float)n) * 0.5f;
                noise = AudioClip.Create("noise", n, 1, rate, false);
                noise.SetData(data, 0);
            }
            if (src != null) src.PlayOneShot(noise, vol);
        }
    }
}
