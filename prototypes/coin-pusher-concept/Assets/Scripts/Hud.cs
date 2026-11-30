// PROTOTYPE - NOT FOR PRODUCTION
// Question: does the v6 coin-pusher roguelike hold up with real 3D coin physics? Date: 2026-11-29
using UnityEngine;

namespace CoinPusher
{
    /// <summary>
    /// Immediate-mode HUD kit on a virtual 720-pixel-high canvas: rounded panels with soft shadows,
    /// pill bars, styled buttons and round coin icons. Every texture is generated here, and the
    /// font is the bundled NanumSquareRound (falls back to an OS font), so there are no UI assets to author.
    /// </summary>
    public static class Hud
    {
        /// <summary>Virtual canvas height. Width follows the window's aspect ratio.</summary>
        public const float H = 720f;

        /// <summary>Virtual canvas width for the current window.</summary>
        public static float W { get { return Screen.width / Scale; } }

        static float Scale { get { return Mathf.Max(0.01f, Screen.height / H); } }

        static Font fontR, fontB;
        static GUIStyle label, round5, round10, round18, ring10, ring18, shadow, disc, hit;
        static Texture2D texRound5, texRound10, texRound18, texRing10, texRing18, texShadow, texDisc, texGrad;

        public static readonly Color Ink = new Color(0.96f, 0.95f, 0.98f);
        public static readonly Color Dim = new Color(0.66f, 0.66f, 0.78f);
        public static readonly Color Faint = new Color(1f, 1f, 1f, 0.10f);
        public static readonly Color Panel = new Color(0.075f, 0.06f, 0.13f, 0.90f);
        public static readonly Color Card = new Color(0.13f, 0.11f, 0.22f, 0.97f);
        public static readonly Color CardOff = new Color(0.09f, 0.08f, 0.14f, 0.92f);
        public static readonly Color Stroke = new Color(1f, 1f, 1f, 0.14f);
        public static readonly Color Gold = new Color(1.00f, 0.82f, 0.25f);
        public static readonly Color Mint = new Color(0.29f, 0.88f, 0.78f);
        public static readonly Color Sky = new Color(0.50f, 0.83f, 1.00f);
        public static readonly Color Violet = new Color(0.79f, 0.63f, 1.00f);
        public static readonly Color Good = new Color(0.36f, 0.90f, 0.52f);
        public static readonly Color Warn = new Color(1.00f, 0.76f, 0.27f);
        public static readonly Color Bad = new Color(1.00f, 0.36f, 0.45f);
        public static readonly Color DarkInk = new Color(0.10f, 0.07f, 0.03f);

        /// <summary>Button looks.</summary>
        public enum Kind { Primary, Secondary, Ghost, Danger }

        // ------------------------------------------------------------ generated textures

        static float RoundAlpha(float px, float py, float size, float rad)
        {
            float cx = Mathf.Clamp(px, rad, size - rad), cy = Mathf.Clamp(py, rad, size - rad);
            float d = Mathf.Sqrt((px - cx) * (px - cx) + (py - cy) * (py - cy));
            return Mathf.Clamp01(rad - d + 0.5f);
        }

        static Texture2D MakeRound(int size, float rad, float ringWidth)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float a = RoundAlpha(x + 0.5f, y + 0.5f, size, rad);
                    if (ringWidth > 0)
                    {
                        float inner = RoundAlpha(x + 0.5f - ringWidth, y + 0.5f - ringWidth, size - ringWidth * 2f, Mathf.Max(0.5f, rad - ringWidth));
                        bool inside = x + 0.5f > ringWidth && y + 0.5f > ringWidth && x + 0.5f < size - ringWidth && y + 0.5f < size - ringWidth;
                        a *= 1f - (inside ? inner : 0f);
                    }
                    px[y * size + x] = new Color(1, 1, 1, a);
                }
            t.SetPixels(px); t.Apply(false);
            t.wrapMode = TextureWrapMode.Clamp; t.filterMode = FilterMode.Bilinear;
            t.hideFlags = HideFlags.HideAndDontSave;
            return t;
        }

        static Texture2D MakeShadow(int size, float rad, float blur)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float fx = x + 0.5f, fy = y + 0.5f, lo = blur + rad, hi = size - blur - rad;
                    float cx = Mathf.Clamp(fx, lo, hi), cy = Mathf.Clamp(fy, lo, hi);
                    float d = Mathf.Sqrt((fx - cx) * (fx - cx) + (fy - cy) * (fy - cy)) - rad;
                    float a = Mathf.Clamp01(1f - d / blur);
                    px[y * size + x] = new Color(0, 0, 0, a * a * 0.55f);
                }
            t.SetPixels(px); t.Apply(false);
            t.wrapMode = TextureWrapMode.Clamp; t.hideFlags = HideFlags.HideAndDontSave;
            return t;
        }

        static Texture2D MakeDisc(int size)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var px = new Color[size * size];
            float r = size / 2f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Mathf.Sqrt((x + 0.5f - r) * (x + 0.5f - r) + (y + 0.5f - r) * (y + 0.5f - r));
                    px[y * size + x] = new Color(1, 1, 1, Mathf.Clamp01(r - d));
                }
            t.SetPixels(px); t.Apply(false);
            t.wrapMode = TextureWrapMode.Clamp; t.hideFlags = HideFlags.HideAndDontSave;
            return t;
        }

        static Texture2D MakeGrad()
        {
            var t = new Texture2D(1, 64, TextureFormat.RGBA32, false);
            for (int y = 0; y < 64; y++) t.SetPixel(0, y, new Color(1, 1, 1, y / 63f));
            t.Apply(false); t.wrapMode = TextureWrapMode.Clamp; t.hideFlags = HideFlags.HideAndDontSave;
            return t;
        }

        static GUIStyle Sliced(Texture2D tex, int border)
        {
            var s = new GUIStyle();
            s.normal.background = tex;
            s.border = new RectOffset(border, border, border, border);
            return s;
        }

        /// <summary>Call first in OnGUI. Sets the scale matrix and builds the kit on first use.</summary>
        public static void Begin()
        {
            if (fontR == null)
            {
                fontR = Resources.Load<Font>("Fonts/NanumSquareRoundR");
                fontB = Resources.Load<Font>("Fonts/NanumSquareRoundB");
                if (fontR == null) fontR = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "Apple SD Gothic Neo", "Noto Sans CJK KR", "NanumGothic", "Arial" }, 18);
                if (fontB == null) fontB = fontR;
            }
            if (label == null || texRound10 == null)
            {
                texRound5 = MakeRound(16, 5, 0); texRound10 = MakeRound(48, 10, 0); texRound18 = MakeRound(48, 18, 0);
                texRing10 = MakeRound(48, 10, 1.5f); texRing18 = MakeRound(48, 18, 1.5f);
                texShadow = MakeShadow(64, 8, 14); texDisc = MakeDisc(64); texGrad = MakeGrad();
                round5 = Sliced(texRound5, 5); round10 = Sliced(texRound10, 12); round18 = Sliced(texRound18, 20);
                ring10 = Sliced(texRing10, 12); ring18 = Sliced(texRing18, 20);
                shadow = Sliced(texShadow, 24); disc = new GUIStyle();
                hit = new GUIStyle();
                label = new GUIStyle { wordWrap = true, richText = false };
            }
            float s = Scale;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(s, s, 1f));
        }

        static void Draw(GUIStyle style, float x, float y, float w, float h, Color c)
        {
            if (Event.current.type != EventType.Repaint) return;
            var old = GUI.color;
            GUI.color = c;
            style.Draw(new Rect(x, y, w, h), GUIContent.none, false, false, false, false);
            GUI.color = old;
        }

        // ------------------------------------------------------------ shapes

        /// <summary>Plain filled rectangle (full-screen dims and thin rules).</summary>
        public static void Rect(float x, float y, float w, float h, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(new Rect(x, y, w, h), Texture2D.whiteTexture);
            GUI.color = old;
        }

        /// <summary>Vertical fade from clear (top) to the colour (bottom); flip puts the colour on top.</summary>
        public static void Fade(float x, float y, float w, float h, Color c, bool flip = false)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTextureWithTexCoords(new Rect(x, y, w, h), texGrad, flip ? new Rect(0, 0, 1, 1) : new Rect(0, 1, 1, -1));
            GUI.color = old;
        }

        /// <summary>Rounded card with a drop shadow and a hairline edge.</summary>
        public static void Box(float x, float y, float w, float h, Color c, bool withShadow = true, bool pill = false)
        {
            if (withShadow) Draw(shadow, x - 12, y - 8, w + 24, h + 28, Color.white);
            Draw(pill ? round18 : round10, x, y, w, h, c);
            Draw(pill ? ring18 : ring10, x, y, w, h, Stroke);
        }

        /// <summary>Rounded outline only (selection, "fits my build").</summary>
        public static void Outline(float x, float y, float w, float h, Color c, bool pill = false)
        { Draw(pill ? ring18 : ring10, x, y, w, h, c); }

        /// <summary>Small rounded tag with text. Returns its width so tags can be laid out in a row.</summary>
        public static float Tag(float x, float y, string s, Color fill, Color ink, int size = 12, float h = 22)
        {
            float w = Width(s, size, true) + 18;
            Draw(h < 26 ? round5 : round10, x, y, w, h, fill); // a 9-slice taller than the box overlaps itself and shows a seam
            Text(s, x, y, w, h, size, ink, TextAnchor.MiddleCenter, true);
            return w;
        }

        /// <summary>Pill-shaped progress bar. frac is clamped to 0..1.</summary>
        public static void Bar(float x, float y, float w, float h, float frac, Color bg, Color fg)
        {
            var st = h >= 36 ? round18 : h < 26 ? round5 : round10;
            Draw(st, x, y, w, h, bg);
            frac = Mathf.Clamp01(frac);
            if (frac > 0.001f) Draw(st, x, y, Mathf.Max(h, w * frac), h, fg);
        }

        /// <summary>Filled circle.</summary>
        public static void Disc(float x, float y, float d, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(new Rect(x, y, d, d), texDisc);
            GUI.color = old;
        }

        /// <summary>A coin as a flat icon: dark rim, coloured face, glyph.</summary>
        public static void CoinIcon(string type, float x, float y, float d)
        {
            var def = Data.Coins[type];
            Color c = Art.Hex(def.col);
            bool plain = def.tag == null || def.tag == "귀금속";
            Disc(x, y, d, plain ? c * 0.55f + new Color(0, 0, 0, 1) * 0.45f : new Color(0.93f, 0.74f, 0.28f));
            float m = Mathf.Max(1.5f, d * 0.11f);
            Disc(x + m, y + m, d - m * 2, c);
            Disc(x + d * 0.24f, y + d * 0.16f, d * 0.26f, new Color(1, 1, 1, 0.28f));
            if (def.g != null && d >= 18) Text(def.g.Substring(0, 1), x, y, d, d, Mathf.RoundToInt(d * 0.5f), new Color(0.07f, 0.05f, 0.1f), TextAnchor.MiddleCenter, true);
        }

        // ------------------------------------------------------------ text

        /// <summary>Text in a box. The box is the layout area, not a background.</summary>
        public static void Text(string s, float x, float y, float w, float h, int size, Color c,
            TextAnchor anchor = TextAnchor.UpperLeft, bool bold = false)
        {
            label.font = bold ? fontB : fontR;
            label.fontSize = size;
            label.alignment = anchor;
            label.normal.textColor = c;
            GUI.Label(new Rect(x, y, w, h), s, label);
        }

        /// <summary>Text with a soft dark copy behind it, for words drawn straight over the 3D view.</summary>
        public static void Glow(string s, float x, float y, float w, float h, int size, Color c, TextAnchor anchor = TextAnchor.MiddleCenter)
        {
            var sh = new Color(0.05f, 0.02f, 0.08f, 0.85f * c.a);
            float o = Mathf.Max(1.5f, size * 0.05f);
            Text(s, x - o, y, w, h, size, sh, anchor, true); Text(s, x + o, y, w, h, size, sh, anchor, true);
            Text(s, x, y - o, w, h, size, sh, anchor, true); Text(s, x, y + o * 1.6f, w, h, size, sh, anchor, true);
            Text(s, x, y, w, h, size, c, anchor, true);
        }

        /// <summary>Width of a single line of text.</summary>
        public static float Width(string s, int size, bool bold = false)
        {
            label.font = bold ? fontB : fontR;
            label.fontSize = size;
            bool ww = label.wordWrap; label.wordWrap = false;
            float w = label.CalcSize(new GUIContent(s)).x;
            label.wordWrap = ww;
            return w;
        }

        // ------------------------------------------------------------ buttons

        /// <summary>True while the pointer is inside the rectangle.</summary>
        public static bool Hover(float x, float y, float w, float h)
        { return new Rect(x, y, w, h).Contains(Event.current.mousePosition); }

        /// <summary>Styled button. Disabled buttons are drawn faded and do not click.</summary>
        public static bool Btn(float x, float y, float w, float h, string s, Kind kind = Kind.Secondary, int size = 16, bool enabled = true)
        {
            bool over = enabled && Hover(x, y, w, h);
            bool down = over && Input.GetMouseButton(0);
            Color fill, ink;
            switch (kind)
            {
                case Kind.Primary: fill = Gold; ink = DarkInk; break;
                case Kind.Danger: fill = new Color(0.75f, 0.2f, 0.3f); ink = Ink; break;
                case Kind.Ghost: fill = new Color(1, 1, 1, 0.06f); ink = Ink; break;
                default: fill = new Color(0.22f, 0.19f, 0.36f, 0.98f); ink = Ink; break;
            }
            if (!enabled) { fill.a *= 0.35f; ink.a = 0.45f; }
            else if (down) fill = Color.Lerp(fill, Color.black, 0.2f);
            else if (over) fill = Color.Lerp(fill, Color.white, 0.18f);
            bool pill = h >= 40;
            float dy = down ? 1f : 0f;
            if (enabled && kind != Kind.Ghost) Draw(shadow, x - 8, y - 4 + dy, w + 16, h + 18, new Color(1, 1, 1, 0.7f));
            Draw(pill ? round18 : round10, x, y + dy, w, h, fill);
            Draw(pill ? ring18 : ring10, x, y + dy, w, h, kind == Kind.Primary ? new Color(1, 1, 1, 0.45f) : Stroke);
            Text(s, x + 6, y + dy, w - 12, h, size, ink, TextAnchor.MiddleCenter, true);
            if (!enabled) return false;
            return GUI.Button(new Rect(x, y, w, h), GUIContent.none, hit);
        }

        /// <summary>Old-style call kept for simple cases.</summary>
        public static bool Button(float x, float y, float w, float h, string s, int size = 18)
        { return Btn(x, y, w, h, s, Kind.Secondary, size, GUI.enabled); }

        // ------------------------------------------------------------ world

        /// <summary>Screen position (virtual canvas) of a world point. False when it is behind the camera.</summary>
        public static bool Project(Camera cam, Vector3 world, out float x, out float y)
        {
            x = y = 0;
            if (cam == null) return false;
            Vector3 sp = cam.WorldToScreenPoint(world);
            if (sp.z <= 0.1f) return false;
            float sc = Scale;
            x = sp.x / sc; y = (Screen.height - sp.y) / sc;
            return true;
        }

        /// <summary>Text centred on a world position, with an outline so it reads over anything.</summary>
        public static void WorldLabel(Camera cam, Vector3 world, string s, int size, Color c, bool backdrop = false)
        {
            float x, y;
            if (!Project(cam, world, out x, out y)) return;
            float w = Mathf.Max(60f, Width(s, size, true) + 20f);
            if (backdrop) Draw(round10, x - w / 2, y - size * 0.85f, w, size * 1.7f, Panel);
            Glow(s, x - w / 2, y - size, w, size * 2f, size, c);
        }

        /// <summary>mm:ss for a number of seconds.</summary>
        public static string Clock(float seconds)
        {
            int s = Mathf.Max(0, Mathf.FloorToInt(seconds));
            return (s / 60) + ":" + (s % 60).ToString("00");
        }
    }
}
