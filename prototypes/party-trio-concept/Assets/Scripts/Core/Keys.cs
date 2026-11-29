// PROTOTYPE - NOT FOR PRODUCTION
// Question: do the three party-game concepts hold up in 3D with primitive-only art? Date: 2026-11-29
using System.Collections.Generic;
using UnityEngine;

namespace PartyTrio.Core
{
    /// <summary>
    /// Keyboard state built from IMGUI events only, so it works whether the project
    /// uses the legacy Input Manager or the new Input System package.
    /// Launcher feeds it from OnGUI and clears the one-frame set in LateUpdate.
    /// </summary>
    public static class Keys
    {
        static readonly HashSet<KeyCode> held = new HashSet<KeyCode>();
        static readonly HashSet<KeyCode> pressed = new HashSet<KeyCode>();
        static readonly HashSet<KeyCode> pending = new HashSet<KeyCode>();

        /// <summary>True while either Shift key is down (read from event modifiers).</summary>
        public static bool Shift { get; private set; }

        /// <summary>True while the key is held.</summary>
        public static bool Held(KeyCode k) { return held.Contains(k); }

        /// <summary>True for exactly one Update after the key went down.</summary>
        public static bool Down(KeyCode k) { return pressed.Contains(k); }

        /// <summary>-1, 0 or +1 from a negative and a positive key.</summary>
        public static float Axis(KeyCode neg, KeyCode pos) { return (Held(pos) ? 1f : 0f) - (Held(neg) ? 1f : 0f); }

        /// <summary>Call once per IMGUI event (from OnGUI).</summary>
        public static void Feed(Event e)
        {
            if (e == null) return;
            Shift = e.shift;
            if (e.type == EventType.KeyDown && e.keyCode != KeyCode.None)
            {
                if (held.Add(e.keyCode)) pending.Add(e.keyCode);
            }
            else if (e.type == EventType.KeyUp && e.keyCode != KeyCode.None)
            {
                held.Remove(e.keyCode);
            }
        }

        /// <summary>Call at the start of Update: promotes keys pressed since the last frame.</summary>
        public static void BeginFrame()
        {
            pressed.Clear();
            foreach (var k in pending) pressed.Add(k);
            pending.Clear();
        }

        /// <summary>Drops everything, e.g. when the window loses focus.</summary>
        public static void Reset()
        {
            held.Clear(); pressed.Clear(); pending.Clear(); Shift = false;
        }
    }
}
