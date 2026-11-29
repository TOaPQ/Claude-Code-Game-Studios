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
            label.font = font; button.font = font; field.font = font;
            float s = Scale;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(s, s, 1f));
        }

        /// <summary>Filled rectangle.</summary>
        public static void Rect(float x, float y, float w, float h, Color c)
        {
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
            if (on) Rect(x - 3, y - 3, w + 6, h + 6, Warn);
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

        /// <summary>mm:ss for a number of seconds.</summary>
        public static string Clock(float seconds)
        {
            int s = Mathf.Max(0, Mathf.FloorToInt(seconds));
            return (s / 60) + ":" + (s % 60).ToString("00");
        }
    }
}
