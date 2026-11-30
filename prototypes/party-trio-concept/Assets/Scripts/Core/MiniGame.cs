// PROTOTYPE - NOT FOR PRODUCTION
// Question: do the three party-game concepts hold up in 3D with primitive-only art? Date: 2026-11-29
using UnityEngine;

namespace PartyTrio.Core
{
    /// <summary>
    /// Base for the three games. A game builds its world under its own transform,
    /// so destroying the GameObject returns cleanly to the launcher menu.
    /// </summary>
    public abstract class MiniGame : MonoBehaviour
    {
        /// <summary>Set by the launcher right after the component is added.</summary>
        public Launcher Host;

        /// <summary>The shared camera owned by the launcher.</summary>
        protected Camera Cam { get { return Host.Cam; } }

        /// <summary>The shared directional light owned by the launcher.</summary>
        protected Light Sun { get { return Host.Sun; } }

        /// <summary>Draw the HUD. Called from the launcher's OnGUI after Hud.Begin().</summary>
        public abstract void DrawHud();

        /// <summary>Removes every child object (used when a round restarts).</summary>
        protected void ClearWorld()
        {
            for (int i = transform.childCount - 1; i >= 0; i--) Destroy(transform.GetChild(i).gameObject);
        }

        /// <summary>Shared end-of-round panel. Returns 1 for "again", 2 for "setup", 0 otherwise.</summary>
        protected int EndPanel(string title, string sub, string[] rows, Color accent)
        {
            float w = 760, h = 250 + rows.Length * 30, x = (Hud.W - w) / 2, y = (Hud.H - h) / 2;
            Hud.Rect(0, 0, Hud.W, Hud.H, new Color(0, 0, 0, 0.6f));
            Hud.Rect(x, y, w, h, Hud.Panel);
            Hud.Rect(x + 16, y, w - 32, 5, accent);
            Hud.Text(title, x, y + 24, w, 50, 38, accent, TextAnchor.MiddleCenter, true);
            Hud.Text(sub, x + 30, y + 84, w - 60, 60, 18, Hud.Ink, TextAnchor.UpperCenter);
            for (int i = 0; i < rows.Length; i++)
                Hud.Text(rows[i], x + 60, y + 150 + i * 30, w - 120, 28, 18, i == 0 ? Hud.Dim : Hud.Ink);
            float by = y + h - 70;
            int r = 0;
            if (Hud.Button(x + w / 2 - 250, by, 240, 48, "다시 하기 (R)")) r = 1;
            if (Hud.Button(x + w / 2 + 10, by, 240, 48, "설정 화면으로")) r = 2;
            return r;
        }
    }
}
