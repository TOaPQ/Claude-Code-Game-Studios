// PROTOTYPE - NOT FOR PRODUCTION
// Question: do the three party-game concepts hold up in 3D with primitive-only art? Date: 2026-11-29
using UnityEngine;

namespace PartyTrio.Core
{
    /// <summary>
    /// Immediate-mode HUD helpers on a virtual canvas that is at least 1280 wide and 720 high.
    /// IMGUI is used on purpose: it needs no canvas, prefab, sprite or font asset.
    /// </summary>
    public static class Hud
    {
        const float BaseW = 1280f, BaseH = 720f;

        /// <summary>Virtual canvas height: 720 on 16:9 and wider windows, taller on narrower ones.</summary>
        public static float H { get { return Screen.height / Scale; } }

        /// <summary>Virtual canvas width: never below 1280, so the layouts made for 16:9 do not overlap in a narrow window.</summary>
        public static float W { get { return Screen.width / Scale; } }

        static float Scale { get { return Mathf.Max(0.01f, Mathf.Min(Screen.height / BaseH, Screen.width / BaseW)); } }

        static Font font;
        static GUIStyle label;
        static GUIStyle button;
        static GUIStyle field;
        static GUIStyle round, soft;
        static Texture2D roundTex, softTex;
        const int Corner = 12, Blur = 20;

        // White rounded square, stretched as a 9-slice and tinted with GUI.color.
        static Texture2D RoundTex(int size, int radius, Color32 fill)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float cx = Mathf.Clamp(x + 0.5f, radius, size - radius), cy = Mathf.Clamp(y + 0.5f, radius, size - radius);
                    float d = Mathf.Sqrt((x + 0.5f - cx) * (x + 0.5f - cx) + (y + 0.5f - cy) * (y + 0.5f - cy));
                    var c = fill;
                    c.a = (byte)(fill.a * Mathf.Clamp01(radius - d + 0.5f));
                    px[y * size + x] = c;
                }
            t.SetPixels32(px);
            t.wrapMode = TextureWrapMode.Clamp;
            t.hideFlags = HideFlags.HideAndDontSave;
            t.Apply(false);
            return t;
        }

        // Soft dark blob used as a drop shadow under cards.
        static Texture2D SoftTex(int size, int blur)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float cx = Mathf.Clamp(x + 0.5f, blur, size - blur), cy = Mathf.Clamp(y + 0.5f, blur, size - blur);
                    float d = Mathf.Sqrt((x + 0.5f - cx) * (x + 0.5f - cx) + (y + 0.5f - cy) * (y + 0.5f - cy)) / blur;
                    float a = Mathf.Clamp01(1f - d);
                    px[y * size + x] = new Color32(0, 0, 0, (byte)(a * a * 150f));
                }
            t.SetPixels32(px);
            t.wrapMode = TextureWrapMode.Clamp;
            t.hideFlags = HideFlags.HideAndDontSave;
            t.Apply(false);
            return t;
        }

        static GUIStyle Sliced(Texture2D t, int border)
        {
            var st = new GUIStyle();
            st.normal.background = t;
            st.border = new RectOffset(border, border, border, border);
            return st;
        }

        static void Skin(GUIStyle st, Color32 normal, Color32 hover, Color32 active)
        {
            st.normal.background = RoundTex(32, 10, normal);
            st.hover.background = RoundTex(32, 10, hover);
            st.active.background = RoundTex(32, 10, active);
            st.focused.background = st.hover.background;
            st.onNormal.background = st.normal.background;
            st.border = new RectOffset(10, 10, 10, 10);
            st.normal.textColor = st.hover.textColor = st.active.textColor = st.focused.textColor = Color.white;
        }

        public static readonly Color Ink = new Color(0.93f, 0.92f, 0.96f);
        public static readonly Color Dim = new Color(0.60f, 0.63f, 0.72f);
        public static readonly Color Panel = new Color(0.04f, 0.05f, 0.10f, 0.88f);
        public static readonly Color Good = new Color(0.30f, 0.88f, 0.48f);
        public static readonly Color Warn = new Color(1.00f, 0.76f, 0.27f);
        public static readonly Color Bad = new Color(1.00f, 0.36f, 0.45f);

        /// <summary>Call first in OnGUI. Sets the scale matrix and a font that can draw Korean.</summary>
        public static void Begin()
        {
            if (font == null)
            {
                font = Font.CreateDynamicFontFromOSFont(
                    new[] { "Malgun Gothic", "Apple SD Gothic Neo", "Noto Sans CJK KR", "NanumGothic", "Arial" }, 18);
            }
            if (label == null)
            {
                label = new GUIStyle(GUI.skin.label) { wordWrap = true, richText = false };
                button = new GUIStyle(GUI.skin.button) { wordWrap = true };
                field = new GUIStyle(GUI.skin.textField);
            }
            if (roundTex == null)
            {
                // textures are lost when the editor reloads scripts, so everything built from them is rebuilt together
                roundTex = RoundTex(32, Corner, new Color32(255, 255, 255, 255));
                softTex = SoftTex(64, Blur);
                round = Sliced(roundTex, Corner);
                soft = Sliced(softTex, Blur);
                Skin(button, new Color32(52, 64, 118, 255), new Color32(74, 92, 168, 255), new Color32(96, 120, 210, 255));
                button.fontStyle = FontStyle.Bold;
                button.alignment = TextAnchor.MiddleCenter;
                Skin(field, new Color32(18, 22, 42, 255), new Color32(26, 32, 60, 255), new Color32(26, 32, 60, 255));
                field.alignment = TextAnchor.MiddleLeft;
                field.padding = new RectOffset(12, 12, 4, 4);
            }
            label.font = font; button.font = font; field.font = font;
            float s = Scale;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(s, s, 1f));
        }

        /// <summary>Rounded panel with a soft shadow. Use for anything that holds text.</summary>
        public static void Card(float x, float y, float w, float h, Color c, bool shadow = true)
        {
            if (Event.current.type != EventType.Repaint || round == null) return;
            var old = GUI.color;
            if (w < Corner * 2 || h < Corner * 2)
            {
                GUI.color = c;
                GUI.DrawTexture(new Rect(x, y, w, h), Texture2D.whiteTexture);
                GUI.color = old;
                return;
            }
            if (shadow)
            {
                GUI.color = new Color(1, 1, 1, c.a);
                soft.Draw(new Rect(x - 12, y - 6, w + 24, h + 30), false, false, false, false);
            }
            GUI.color = c;
            round.Draw(new Rect(x, y, w, h), false, false, false, false);
            GUI.color = old;
        }

        /// <summary>Card with a coloured strip along its left edge.</summary>
        public static void Card(float x, float y, float w, float h, Color c, Color accent)
        {
            Card(x, y, w, h, c);
            Card(x + 8, y + 10, 5, h - 20, accent, false);
        }

        /// <summary>Small rounded tag with centred text (key hints, counters).</summary>
        public static void Chip(float x, float y, float w, float h, string s, Color bg, Color ink, int size = 13)
        {
            Card(x, y, w, h, bg, false);
            Text(s, x, y, w, h, size, ink, TextAnchor.MiddleCenter, true);
        }

        /// <summary>Filled rectangle. Translucent panels big enough to hold text are drawn as rounded cards.</summary>
        public static void Rect(float x, float y, float w, float h, Color c)
        {
            if (c.a > 0.7f && c.a < 0.995f && w >= 48f && h >= 28f && w < W - 1f) { Card(x, y, w, h, c); return; }
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(new Rect(x, y, w, h), Texture2D.whiteTexture);
            GUI.color = old;
        }

        /// <summary>Horizontal progress bar. frac is clamped to 0..1.</summary>
        public static void Bar(float x, float y, float w, float h, float frac, Color bg, Color fg)
        {
            Rect(x, y, w, h, bg);
            Rect(x, y, w * Mathf.Clamp01(frac), h, fg);
        }

        /// <summary>Text in a box. The box is the layout area, not a background.</summary>
        public static void Text(string s, float x, float y, float w, float h, int size, Color c,
            TextAnchor anchor = TextAnchor.UpperLeft, bool bold = false)
        {
            label.fontSize = size;
            label.alignment = anchor;
            label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            label.normal.textColor = c;
            GUI.Label(new Rect(x, y, w, h), s, label);
        }

        /// <summary>Clickable button.</summary>
        public static bool Button(float x, float y, float w, float h, string s, int size = 18)
        {
            button.fontSize = size;
            return GUI.Button(new Rect(x, y, w, h), s, button);
        }

        /// <summary>Button that looks pressed when selected (for option rows).</summary>
        public static bool Toggle(float x, float y, float w, float h, string s, bool on, int size = 16)
        {
            if (on) Card(x - 3, y - 3, w + 6, h + 6, Warn, false);
            return Button(x, y, w, h, s, size);
        }

        /// <summary>Single-line text input.</summary>
        public static string Field(float x, float y, float w, float h, string value, int maxLen)
        {
            field.fontSize = 18;
            return GUI.TextField(new Rect(x, y, w, h), value, maxLen, field);
        }

        /// <summary>Text centred above a world position. Skipped when the point is behind the camera.</summary>
        public static void WorldLabel(Camera cam, Vector3 world, string s, int size, Color c, bool backdrop = false)
        {
            if (cam == null) return;
            Vector3 sp = cam.WorldToScreenPoint(world);
            if (sp.z <= 0.1f) return;
            float sc = Scale;
            float x = sp.x / sc, y = (Screen.height - sp.y) / sc;
            float w = Mathf.Max(60f, s.Length * size * 1.05f + 16f);
            if (backdrop) Rect(x - w / 2, y - size * 0.8f, w, size * 1.6f, Panel);
            Text(s, x - w / 2, y - size, w, size * 2f, size, c, TextAnchor.MiddleCenter, true);
        }

        /// <summary>
        /// Marker for a place in the world: sits on it while it is on screen, slides to the screen
        /// edge with an arrow-like tag when it is off screen or behind the camera.
        /// </summary>
        public static void Waypoint(Camera cam, Vector3 world, string s, Color c, float clearLeftW = 0f, float clearLeftH = 0f, float clearRightW = 0f, float clearBottomH = 0f)
        {
            if (cam == null) return;
            Vector3 sp = cam.WorldToScreenPoint(world);
            float sc = Scale, w = W, h = H;
            float x = sp.x / sc, y = (Screen.height - sp.y) / sc;
            if (sp.z < 0.1f) { x = w - x; y = h + 400f; }      // behind: mirror and push to the bottom edge
            bool off = x < 70 || x > w - 70 || y < 110 || y > h - 70 || sp.z < 0.1f;
            x = Mathf.Clamp(x, 70, w - 70); y = Mathf.Clamp(y, 110, h - 70);
            // keep the marker off the cards in the top-left and bottom-right corners
            if (x < clearLeftW + 40 && y < clearLeftH + 56) y = clearLeftH + 56;
            if (x > w - clearRightW - 40 && y > h - clearBottomH - 12) y = h - clearBottomH - 12;
            float tw = Mathf.Max(64f, s.Length * 15f + 26f);
            Card(x - tw / 2, y - 44, tw, 28, new Color(0.04f, 0.05f, 0.1f, off ? 0.95f : 0.8f), false);
            Text(s, x - tw / 2, y - 44, tw, 28, 14, c, TextAnchor.MiddleCenter, true);
            Rect(x - 6, y - 12, 12, 12, c);
        }

        /// <summary>mm:ss for a number of seconds.</summary>
        public static string Clock(float seconds)
        {
            int s = Mathf.Max(0, Mathf.FloorToInt(seconds));
            return (s / 60) + ":" + (s % 60).ToString("00");
        }
    }
}
