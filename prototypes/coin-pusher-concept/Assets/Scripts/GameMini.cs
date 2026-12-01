// PROTOTYPE - NOT FOR PRODUCTION
// Question: does the v6 coin-pusher roguelike hold up with real 3D coin physics? Date: 2026-11-29
using UnityEngine;

namespace CoinPusher
{
    /// <summary>
    /// Pachinko-style lottery while coins pour. Coins that fall into the gold pocket (the lane the
    /// player steers) fill a meter; each full meter banks one draw (보류, up to four lamps). A draw
    /// opens a short timing mini-game in the middle of the screen while the machine runs in slow
    /// motion, and pays out in coin showers, special coins or fever. Three kinds take turns:
    /// stop the slot reels, flip the jackpot ball, stop the lamp roulette.
    /// </summary>
    public partial class Game
    {
        enum Mg { None, Slot, Flipper, Lamp }

        Mg mg = Mg.None;
        int mgKind, stock, checkerFill;
        float mgT, mgDone, botMg;
        string mgTitle, mgResult, mgSub;
        Color mgCol;

        // slot: symbols 0 = 7, 1 = gold, 2 = silver, 3 = copper, 4 = bomb, 5 = regular
        static readonly int[][] Strips =
        {
            new[] { 3, 1, 3, 2, 0, 3, 2, 5, 3, 1, 4, 2 },
            new[] { 2, 3, 1, 3, 0, 2, 3, 4, 1, 3, 5, 3 },
            new[] { 3, 2, 0, 3, 1, 3, 2, 5, 3, 4, 1, 2 },
        };
        static readonly string[] SymCoin = { null, "gold", "silver", "copper", "tnt", "star" };
        readonly float[] reel = new float[3];
        readonly float[] reelTo = new float[3];
        int reelsStopped;

        // flipper: three balls fall towards the flipper; the hit quality picks the pocket at the top
        int ball, ballRes;
        float ballT, ballHitT, ballQ;
        readonly int[] ballGot = new int[3];
        bool ballHit;
        static readonly string[] Pockets = { "구리", "은화", "JP", "금화", "구리" };

        // lamp roulette: the light chases round twelve lamps and coasts exactly LampCoast steps after the press
        static readonly string[] Lamps = { "JP", "구리", "은화", "구리", "금화", "꽝", "특수", "구리", "은화", "피버", "금화", "꽝" };
        float lampPos, lampTo; bool lampPressed;

        bool MgActive { get { return mg != Mg.None; } }

        void ResetMini() { mg = Mg.None; stock = 0; checkerFill = 0; }

        /// <summary>A scored coin fell inside the gold pocket.</summary>
        void PocketHit()
        {
            if (++checkerFill < Data.CheckerNeed) return;
            checkerFill = 0;
            if (stock < Data.StockMax) { stock++; Tone(1046, 0.08f, 0.18f); }
        }

        void MiniUpdate(float udt)
        {
            if (!MgActive)
            {
                if (stock > 0 && resolving) StartMini();
                return;
            }
            mgT += udt;
            if (mgDone > 0)
            {
                mgDone -= udt;
                if (mgDone <= 0) mg = Mg.None;
                return;
            }
            bool press = Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.Space);
            if (Auto) press = AutoMini(udt);
            switch (mg)
            {
                case Mg.Slot: SlotTick(udt, press); break;
                case Mg.Flipper: FlipTick(udt, press); break;
                case Mg.Lamp: LampTick(udt, press); break;
            }
        }

        void StartMini()
        {
            stock--;
            mg = (Mg)(1 + mgKind % 3); mgKind++;
            mgT = 0; mgDone = 0; botMg = 0; mgResult = null;
            switch (mg)
            {
                case Mg.Slot:
                    mgTitle = "메달 슬롯";
                    for (int i = 0; i < 3; i++) { reel[i] = Rand(0, 12); reelTo[i] = -1; }
                    reelsStopped = 0;
                    break;
                case Mg.Flipper:
                    mgTitle = "잭팟 볼";
                    ball = 0; ballT = 0; ballHit = false; ballRes = -1;
                    for (int i = 0; i < 3; i++) ballGot[i] = -1;
                    break;
                case Mg.Lamp:
                    mgTitle = "램프 룰렛";
                    lampPos = Rand(0, 12); lampPressed = false;
                    break;
            }
            Sfx.Beep(659, 0.08f); Sfx.Beep(988, 0.12f);
        }

        // ------------------------------------------------------------ slot

        void SlotTick(float udt, bool press)
        {
            for (int i = 0; i < 3; i++)
            {
                if (reelTo[i] < 0) reel[i] += Data.ReelSpeed * udt;
                else reel[i] = Mathf.MoveTowards(reel[i], reelTo[i], Data.ReelSpeed * 1.5f * udt);
            }
            if (press || mgT > Data.MgTimeout) StopReel();
            if (reelsStopped == 3 && Mathf.Abs(reel[2] - reelTo[2]) < 0.001f) SlotPay();
        }

        void StopReel()
        {
            if (reelsStopped >= 3) return;
            int i = reelsStopped++;
            var strip = Strips[i];
            int next = Mathf.CeilToInt(reel[i]);
            // A real medal slot may slide one symbol to land a 7: pressing just before it is enough.
            int land = strip[Mod(next + 1, strip.Length)] == 0 ? next + 1 : next;
            reelTo[i] = land;
            Tone(520 + i * 120, 0.05f, 0.12f);
        }

        int SlotSym(int i) { return Strips[i][Mod(Mathf.RoundToInt(reelTo[i]), Strips[i].Length)]; }

        void SlotPay()
        {
            int a = SlotSym(0), b = SlotSym(1), c = SlotSym(2);
            int sevens = (a == 0 ? 1 : 0) + (b == 0 ? 1 : 0) + (c == 0 ? 1 : 0);
            if (sevens == 3) Jackpot();
            else if (a == b && b == c)
            {
                switch (a)
                {
                    case 1: Pay("금화 셋!", "금화 8닢", "gold", 8); break;
                    case 2: Pay("은화 셋!", "은화 15닢", "silver", 15); break;
                    case 3: Pay("구리 셋!", "구리 30닢", "copper", 30); break;
                    case 4: Pay("폭탄 셋!", "폭탄 3개가 떨어진다", "tnt", 3); break;
                    default: Pay("단골 셋!", "단골 동전 1닢 + 금화 3닢", "star", 1); Rain(3, "gold"); break;
                }
            }
            else if (sevens == 2) Pay("7 두 개", "금화 4닢", "gold", 4);
            else if (a == b || b == c || a == c) Pay("짝", "구리 10닢", "copper", 10);
            else Pay("아깝다", "구리 4닢", "copper", 4);
        }

        // ------------------------------------------------------------ flipper

        void FlipTick(float udt, bool press)
        {
            if (ball >= 3) { if (mgResult == null) FlipPay(); return; }
            ballT += udt;
            float y = BallY();
            if (!ballHit)
            {
                if (press)
                {
                    float err = Mathf.Abs(y - 1f);
                    if (err <= Data.FlipWindow)
                    {
                        ballHit = true; ballHitT = 0; ballQ = 1f - err / Data.FlipWindow;
                        // pockets: 0 copper, 1 silver, 2 JP, 3 gold, 4 copper
                        ballRes = ballQ > 0.85f ? 2 : ballQ > 0.55f ? 3 : ballQ > 0.3f ? 1 : (rnd.Next(2) == 0 ? 0 : 4);
                        Tone(ballQ > 0.85f ? 1568 : 880, 0.06f, 0.2f);
                    }
                    else ballT += 0.15f; // a mistimed flip lets it drop faster
                }
                if (y > 1f + Data.FlipWindow) { ballGot[ball] = -1; NextBall(); }
            }
            else
            {
                ballHitT += udt;
                if (ballHitT > 0.45f) { ballGot[ball] = ballRes; NextBall(); }
            }
        }

        /// <summary>0 = top of the field, 1 = the flipper line. Falls with gravity, each ball a little faster.</summary>
        float BallY() { float k = Data.FlipFall - ball * 0.1f; return (ballT / k) * (ballT / k); }

        void NextBall() { ball++; ballT = 0; ballHit = false; ballRes = -1; }

        void FlipPay()
        {
            int jp = 0, gold = 0, silver = 0, copper = 0;
            foreach (int g in ballGot) { if (g == 2) jp++; else if (g == 3) gold++; else if (g == 1) silver++; else if (g == 0 || g == 4) copper++; }
            if (jp > 0) { Jackpot(); if (gold + silver > 0) { Rain(gold * 4, "gold"); Rain(silver * 6, "silver"); } return; }
            int n = gold * 4 + silver * 6 + copper * 10;
            if (n == 0) { Pay("전부 놓쳤다", "구리 3닢", "copper", 3); return; }
            Rain(gold * 4, "gold"); Rain(silver * 6, "silver"); Rain(copper * 10, "copper");
            Done(gold > 0 ? "금화 포켓!" : "들어갔다", (gold > 0 ? "금화 " + gold * 4 + " " : "") + (silver > 0 ? "은화 " + silver * 6 + " " : "") + (copper > 0 ? "구리 " + copper * 10 : ""), Hud.Gold);
        }

        // ------------------------------------------------------------ lamp roulette

        void LampTick(float udt, bool press)
        {
            if (!lampPressed)
            {
                lampPos += Data.LampSpeed * udt;
                if (press || mgT > Data.MgTimeout)
                {
                    lampPressed = true;
                    lampTo = Mathf.Floor(lampPos) + Data.LampCoast;
                    Tone(700, 0.05f, 0.12f);
                }
            }
            else
            {
                float left = lampTo - lampPos;
                lampPos = Mathf.MoveTowards(lampPos, lampTo, Mathf.Max(1.2f, left * 3f) * udt);
                if (left <= 0.0001f && mgResult == null) LampPay();
            }
            int cur = Mathf.FloorToInt(lampPos);
            if (cur != lampTick) { lampTick = cur; Tone(lampPressed ? 620 : 540, 0.02f, 0.05f); }
        }
        int lampTick;

        void LampPay()
        {
            switch (Lamps[Mod(Mathf.RoundToInt(lampTo), 12)])
            {
                case "JP": Jackpot(); break;
                case "금화": Pay("금화", "금화 5닢", "gold", 5); break;
                case "은화": Pay("은화", "은화 8닢", "silver", 8); break;
                case "구리": Pay("구리", "구리 12닢", "copper", 12); break;
                case "피버": R.StartFever(true); Done("피버!", "동전 비 · 전부 2배", Hud.Sky); break;
                case "특수":
                    string[] sp = { "multi", "star", "tnt" };
                    string t = sp[rnd.Next(sp.Length)];
                    Pay("특수 동전", Data.Coins[t].n + " 1닢", t, 1); break;
                default: Pay("꽝", "구리 3닢", "copper", 3); break;
            }
        }

        // ------------------------------------------------------------ payouts

        void Jackpot()
        {
            Rain(Data.JpGold, "gold"); Rain(Data.JpCopper, "copper");
            R.StartFever(true);
            Juice(16, 0.4f, 0.35f);
            Done("잭팟!!", "금화 " + Data.JpGold + " · 구리 " + Data.JpCopper + " · 피버", Hud.Gold);
            for (int i = 0; i < 5; i++) Sfx.Beep(523f * Mathf.Pow(1.26f, i), 0.14f, 0.2f);
        }

        void Pay(string title, string sub, string type, int n)
        {
            Rain(n, type);
            Done(title, sub, n >= 8 || type == "gold" ? Hud.Gold : Hud.Ink);
        }

        void Done(string title, string sub, Color c)
        {
            mgResult = title; mgSub = sub; mgCol = c; mgDone = Data.MgResultHold;
            idle = 0;
            Tone(784, 0.1f, 0.15f);
        }

        static int Mod(int a, int m) { return ((a % m) + m) % m; }

        /// <summary>Test bot: presses with human-ish timing (sometimes early, sometimes late).</summary>
        bool AutoMini(float udt)
        {
            botMg += udt;
            switch (mg)
            {
                case Mg.Slot: if (botMg > Rand(0.5f, 1.2f)) { botMg = 0; return true; } return false;
                case Mg.Flipper:
                    if (ballHit || ball >= 3) return false;
                    float y = BallY();
                    if (y > 0.82f + Rand(-0.1f, 0.15f)) { botMg = 0; return true; }
                    return false;
                case Mg.Lamp: return !lampPressed && botMg > Rand(1f, 3f);
            }
            return false;
        }

        // ------------------------------------------------------------ drawing

        void DrawMini()
        {
            if (!MgActive) return;
            float pw = 520, ph2 = 300, x = (Hud.W - pw) / 2f, y = 96;
            Hud.Box(x, y, pw, ph2, new Color(0.06f, 0.03f, 0.11f, 0.94f));
            Hud.Outline(x, y, pw, ph2, Hud.Gold);
            Hud.Glow(mgTitle, x, y + 8, pw, 40, 26, Hud.Gold);
            float cy = y + 56;
            switch (mg)
            {
                case Mg.Slot: DrawSlot(x, cy, pw); break;
                case Mg.Flipper: DrawFlipper(x, cy, pw); break;
                case Mg.Lamp: DrawLamps(x, cy, pw); break;
            }
            if (mgResult != null)
            {
                Hud.Box(x + 40, y + ph2 - 76, pw - 80, 62, new Color(0.03f, 0.02f, 0.06f, 0.92f));
                Hud.Glow(mgResult, x + 40, y + ph2 - 76, pw - 80, 36, 26, mgCol);
                Hud.Text(mgSub, x + 40, y + ph2 - 44, pw - 80, 26, 15, Hud.Ink, TextAnchor.MiddleCenter, true);
            }
            else
            {
                string hint = mg == Mg.Slot ? "클릭 또는 Space로 릴을 하나씩 멈추기 (7 바로 앞에서 누르면 7로 미끄러짐)"
                            : mg == Mg.Flipper ? "공이 노란 선에 닿을 때 클릭: 정확할수록 가운데 JP 포켓"
                            : "클릭하면 불빛이 " + Data.LampCoast + "칸 더 가서 멈춥니다";
                Hud.Text(hint, x + 16, y + ph2 - 38, pw - 32, 26, 13, Hud.Dim, TextAnchor.MiddleCenter);
                Hud.Bar(x + 16, y + ph2 - 10, pw - 32, 4, 1f - Mathf.Clamp01(mgT / Data.MgTimeout), Hud.Faint, Hud.Gold);
            }
        }

        void DrawSlot(float x, float y, float pw)
        {
            float rw = 120, rh = 150, gap = 18, rx0 = x + (pw - rw * 3 - gap * 2) / 2f;
            for (int i = 0; i < 3; i++)
            {
                float rx = rx0 + i * (rw + gap);
                Hud.Box(rx, y, rw, rh, new Color(0.96f, 0.93f, 0.85f), false);
                var strip = Strips[i];
                float p = reel[i];
                int baseI = Mathf.FloorToInt(p);
                float frac = p - baseI;
                for (int k = -1; k <= 2; k++)
                {
                    // symbol baseI + k sits at row (k - frac); row 0 = centre, rows run downwards as the reel spins
                    float row = k - frac;
                    float sy = y + rh / 2f - 30 + row * 56;
                    if (sy < y - 30 || sy > y + rh - 30) continue;
                    int s = strip[Mod(baseI + k, strip.Length)];
                    if (s == 0) Hud.Text("7", rx, sy, rw, 60, 54, new Color(0.85f, 0.1f, 0.15f), TextAnchor.MiddleCenter, true);
                    else Hud.CoinIcon(SymCoin[s], rx + rw / 2f - 26, sy + 4, 52);
                }
                Hud.Fade(rx, y, rw, 34, new Color(0.06f, 0.03f, 0.11f, 0.85f), true);
                Hud.Fade(rx, y + rh - 34, rw, 34, new Color(0.06f, 0.03f, 0.11f, 0.85f));
                bool stopped = reelTo[i] >= 0;
                Hud.Outline(rx, y, rw, rh, stopped ? Hud.Gold : (i == reelsStopped ? Hud.Mint : Hud.Faint));
            }
            Hud.Rect(rx0 - 10, y + rh / 2f - 1, rw * 3 + gap * 2 + 20, 2, new Color(1f, 0.3f, 0.3f, 0.6f));
        }

        void DrawFlipper(float x, float y, float pw)
        {
            float fw = 260, fx = x + (pw - fw) / 2f, top = y + 44, bottom = y + 170;
            Hud.Box(fx, y, fw, 196, new Color(0.1f, 0.06f, 0.18f), false);
            float pk = fw / Pockets.Length;
            for (int i = 0; i < Pockets.Length; i++)
            {
                bool jp = i == 2;
                Hud.Box(fx + i * pk + 3, y + 4, pk - 6, 32, jp ? Hud.Gold : new Color(0.22f, 0.16f, 0.32f), false);
                Hud.Text(Pockets[i], fx + i * pk, y + 4, pk, 32, jp ? 15 : 12, jp ? Hud.DarkInk : Hud.Ink, TextAnchor.MiddleCenter, true);
            }
            float line = top + (bottom - top) * 1f;
            Hud.Rect(fx + 10, line - (bottom - top) * Data.FlipWindow, fw - 20, (bottom - top) * Data.FlipWindow * 2, new Color(1f, 0.85f, 0.3f, 0.12f));
            Hud.Rect(fx + 10, line - 1, fw - 20, 3, Hud.Gold);
            // flipper
            bool up = ballHit && ballHitT < 0.15f;
            Hud.Box(fx + fw / 2f - 50, line + (up ? 2 : 10), 100, 10, up ? Hud.Mint : Hud.Ink, false, true);
            // ball
            if (ball < 3)
            {
                float by;
                float bxp = fx + fw / 2f;
                if (!ballHit) by = top + (bottom - top) * BallY();
                else
                {
                    float k = Mathf.Clamp01(ballHitT / 0.4f);
                    float tx = fx + (ballRes + 0.5f) * pk;
                    bxp = Mathf.Lerp(bxp, tx, k);
                    by = Mathf.Lerp(line, y + 20, k);
                }
                Hud.Disc(bxp - 11, by - 11, 22, new Color(0.92f, 0.94f, 1f));
                Hud.Disc(bxp - 6, by - 8, 8, new Color(1, 1, 1, 0.7f));
            }
            // balls left / results
            for (int i = 0; i < 3; i++)
            {
                float dx = x + pw - 74 + i * 20;
                Color c = i < ball ? (ballGot[i] == 2 ? Hud.Gold : ballGot[i] >= 0 ? Hud.Mint : Hud.Bad) : i == ball ? Hud.Ink : Hud.Faint;
                Hud.Disc(dx, y + 8, 14, c);
            }
        }

        void DrawLamps(float x, float y, float pw)
        {
            float cx = x + pw / 2f, cy = y + 92, r = 86;
            int on = Mod(Mathf.FloorToInt(lampPos), 12);
            for (int i = 0; i < 12; i++)
            {
                float a = i * Mathf.PI * 2f / 12f;
                float lx = cx + Mathf.Sin(a) * r, ly = cy - Mathf.Cos(a) * r;
                bool lit = i == on;
                string l = Lamps[i];
                Color baseC = l == "JP" ? Hud.Gold : l == "피버" ? Hud.Sky : l == "특수" ? Hud.Violet : l == "금화" ? new Color(0.85f, 0.65f, 0.2f) : l == "꽝" ? new Color(0.3f, 0.25f, 0.35f) : new Color(0.45f, 0.35f, 0.5f);
                float d = lit ? 52 : 42;
                if (lit) Hud.Disc(lx - 34, ly - 34, 68, new Color(1f, 0.95f, 0.6f, 0.35f));
                Hud.Disc(lx - d / 2f, ly - d / 2f, d, lit ? Color.Lerp(baseC, Color.white, 0.55f) : baseC * 0.75f + new Color(0, 0, 0, 0.25f));
                Hud.Text(l, lx - 30, ly - 12, 60, 24, l.Length > 1 ? 12 : 14, lit ? Hud.DarkInk : Hud.Ink, TextAnchor.MiddleCenter, true);
            }
            Hud.Disc(cx - 30, cy - 30, 60, new Color(0.15f, 0.1f, 0.25f));
            Hud.Text(lampPressed ? "멈추는 중" : "STOP", cx - 40, cy - 12, 80, 24, 13, lampPressed ? Hud.Dim : Hud.Gold, TextAnchor.MiddleCenter, true);
        }

        /// <summary>The four 보류 lamps and the pocket meter, drawn in the bottom bar while coins pour.</summary>
        void DrawStock(float x, float y)
        {
            Hud.Text("보류", x, y, 34, 20, 12, Hud.Dim, TextAnchor.MiddleLeft, true);
            for (int i = 0; i < Data.StockMax; i++)
                Hud.Disc(x + 36 + i * 20, y + 3, 14, i < stock ? Hud.Gold : Hud.Faint);
            Hud.Bar(x + 36 + Data.StockMax * 20 + 6, y + 7, 70, 6, checkerFill / (float)Data.CheckerNeed, Hud.Faint, Hud.Gold);
        }
    }
}
