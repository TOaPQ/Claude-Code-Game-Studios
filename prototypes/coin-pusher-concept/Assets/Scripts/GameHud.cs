// PROTOTYPE - NOT FOR PRODUCTION
// Question: does the v6 coin-pusher roguelike hold up with real 3D coin physics? Date: 2026-11-29
using System.Collections.Generic;
using UnityEngine;

namespace CoinPusher
{
    /// <summary>
    /// Screens and HUD. Layout rule: the machine owns the middle of the screen, so everything
    /// lives in two 280-wide columns (left = what you have scored, right = what you can do)
    /// and only short-lived alerts are drawn over the board.
    /// </summary>
    public partial class Game
    {
        const float M = 16f, LW = 280f;

        /// <summary>Width of the HUD columns, used by the input code to ignore clicks on them.</summary>
        public const float HudColumn = M + LW + 8f;

        static Color TagCol(string tag)
        {
            switch (tag)
            {
                case "콤보": return Hud.Mint;
                case "폭발": return Hud.Bad;
                case "농사": return Hud.Good;
                case "동물": return Hud.Warn;
                case "손맛": return Hud.Sky;
                case "행운": return Hud.Violet;
                case "귀금속": return Hud.Gold;
                default: return Hud.Dim;
            }
        }

        static string Roman(int n) { return n <= 1 ? "I" : n == 2 ? "II" : "III"; } // plain letters: the bundled font has no Roman numeral glyphs

        void OnGUI()
        {
            Hud.Begin();
            if (phase == Phase.Title) { DrawTitle(); return; }
            if (R == null) return;
            if (!(phase == Phase.End && won)) DrawPlayHud(); // after a win the round counter has already moved on
            if (phase == Phase.Shop) DrawShop();
            else if (phase == Phase.End) DrawEnd();
            else if (paused) DrawPause();
            if (phase == Phase.Play && !paused) DrawMini();
            if (flashA > 0) Hud.Rect(0, 0, Hud.W, Hud.H, new Color(1, 1, 1, Mathf.Min(0.6f, flashA)));
        }

        // ------------------------------------------------------------------ title

        void DrawTitle()
        {
            float w = Hud.W;
            Hud.Rect(0, 0, w, Hud.H, new Color(0.03f, 0.02f, 0.06f, 0.38f));
            Hud.Fade(0, 0, w, 300, new Color(0.03f, 0.02f, 0.06f, 0.96f), true);
            Hud.Fade(0, 260, w, 460, new Color(0.03f, 0.02f, 0.06f, 0.92f));
            Hud.Glow("와르르", 0, 22, w, 110, 88, Hud.Gold);
            Hud.Text("동전 밀기 로그라이크", 0, 132, w, 30, 22, Hud.Ink, TextAnchor.MiddleCenter, true);
            Hud.Text("진짜 물리로 쌓이고, 밀리고, 쏟아지는 동전", 0, 162, w, 26, 16, Hud.Dim, TextAnchor.MiddleCenter);

            float cw = 330, gap = 22, x0 = (w - (cw * 3 + gap * 2)) / 2, y = 322, h = 300;
            for (int i = 0; i < Data.Chars.Count; i++)
            {
                var ch = Data.Chars[i]; float x = x0 + i * (cw + gap); Color col = Art.Hex(ch.col);
                bool over = Hud.Hover(x, y, cw, h);
                Hud.Box(x, over ? y - 4 : y, cw, h, Hud.Panel);
                float yy = over ? y - 4 : y;
                if (over) Hud.Outline(x, yy, cw, h, col);
                Hud.Disc(x + 22, yy + 24, 14, col);
                Hud.Text(ch.n, x + 46, yy + 12, cw - 68, 40, 30, col, TextAnchor.MiddleLeft, true);
                Hud.Text(ch.hook, x + 22, yy + 60, cw - 44, 46, 17, Hud.Ink, TextAnchor.UpperLeft, true);
                Hud.Text(ch.d, x + 22, yy + 110, cw - 44, 44, 14, Hud.Dim);
                Hud.Text("시작 주머니", x + 22, yy + 160, 120, 18, 12, Hud.Dim);
                float cx = x + 22;
                for (int k = 0; k < ch.bagTypes.Length; k++)
                {
                    Hud.CoinIcon(ch.bagTypes[k], cx, yy + 182, 30);
                    Hud.Text("×" + ch.bagCounts[k], cx + 34, yy + 182, 44, 30, 15, Hud.Ink, TextAnchor.MiddleLeft, true);
                    cx += 76;
                }
                if (Hud.Btn(x + 22, yy + 234, cw - 44, 46, ch.n + "로 시작", Hud.Kind.Primary, 19)) startReq = i;
            }
            string[] keys = { "마우스 조준 · 클릭 던지기", "쏟아질 때 레인 옮기기", "S 흔들기", "1~3 경품", "Tab 속도", "P 일시정지", "M 소리" };
            float tw = 0;
            foreach (var k in keys) tw += Hud.Width(k, 12, true) + 18 + 8;
            float kx = (w - tw) / 2;
            foreach (var k in keys) kx += Hud.Tag(kx, 646, k, Hud.Faint, Hud.Ink) + 8;
            Hud.Text("역대 최고 " + Data.Fmt(best) + "점 · 완주 " + wins + "회", 0, 678, w, 26, 14, Hud.Dim, TextAnchor.MiddleCenter);
        }

        // ------------------------------------------------------------------ play

        void StatTile(float x, float y, float w, string name, string value, Color c)
        {
            Hud.Box(x, y, w, 50, Hud.Panel);
            Hud.Text(name, x + 12, y + 6, w - 24, 16, 12, Hud.Dim);
            Hud.Text(value, x + 12, y + 20, w - 24, 26, 20, c, TextAnchor.MiddleLeft, true);
        }

        void DrawPlayHud()
        {
            float w = Hud.W; double tg = R.Target();
            bool play = phase == Phase.Play;
            bool done = R.score >= tg;
            Color sc = done ? Hud.Good : Hud.Gold;

            // ---- left column: what you have scored
            float x = M, y = M;
            Hud.Box(x, y, LW, 142, Hud.Panel);
            Hud.Tag(x + 14, y + 12, R.round < Data.Rounds ? (R.round + 1) + " / " + Data.Rounds + " 라운드" : "무한 " + (R.round + 1) + " 라운드", Hud.Faint, Hud.Ink);
            if (done) Hud.Tag(x + LW - 14 - (Hud.Width("목표 달성", 12, true) + 18), y + 12, "목표 달성", Hud.Good, Hud.DarkInk);
            Hud.Text(Data.Fmt(R.score), x + 14, y + 38, LW - 28, 50, 42, sc, TextAnchor.MiddleLeft, true);
            Hud.Bar(x + 14, y + 94, LW - 28, 12, (float)(R.score / tg), Hud.Faint, sc);
            Hud.Text("목표 " + Data.Fmt(tg), x + 14, y + 112, LW - 28, 22, 14, Hud.Dim, TextAnchor.MiddleLeft);
            Hud.Text(System.Math.Floor(R.score / tg * 100) + "%", x + 14, y + 112, LW - 28, 22, 14, sc, TextAnchor.MiddleRight, true);
            y += 152;

            float half = (LW - 10) / 2;
            StatTile(x, y, half, "티켓", R.cash.ToString(), Hud.Gold);
            StatTile(x + half + 10, y, half, "영구 배율", "×" + R.PermMult().ToString("0.00"), Hud.Violet);
            y += 60;

            // the pot: always here so the eye knows where to look when a chain starts
            bool chain = play && (R.combo > 0 || R.pot > 0);
            Hud.Box(x, y, LW, 116, Hud.Panel);
            if (chain)
            {
                double mult = R.ChainMult() * R.PermMult();
                Hud.Text(R.combo.ToString(), x + 14, y + 6, 110, 44, 36, Hud.Mint, TextAnchor.MiddleLeft, true);
                Hud.Text("콤보", x + 18 + Hud.Width(R.combo.ToString(), 36, true), y + 22, 60, 22, 14, Hud.Mint, TextAnchor.MiddleLeft, true);
                Hud.Text("×" + (mult >= 100 ? Data.Fmt(mult) : mult.ToString("0.0")), x + 120, y + 6, LW - 134, 44, 28, Hud.Gold, TextAnchor.MiddleRight, true);
                Hud.Text("묶음 " + Data.Fmt(R.pot), x + 14, y + 52, LW - 28, 22, 15, Hud.Ink, TextAnchor.MiddleLeft);
                Hud.Text("= " + Data.Fmt(R.pot * mult) + "점", x + 14, y + 52, LW - 28, 22, 15, Hud.Gold, TextAnchor.MiddleRight, true);
                Hud.Bar(x + 14, y + 82, LW - 28, 10, R.comboTMax > 0 ? R.comboT / R.comboTMax : 0, Hud.Faint, R.comboT < 0.4f ? Hud.Bad : Hud.Mint);
                Hud.Text("끊기는 순간 한 번에 정산", x + 14, y + 94, LW - 28, 18, 11, Hud.Dim, TextAnchor.MiddleLeft);
            }
            else
            {
                Hud.Text("묶음", x + 14, y + 10, 100, 18, 12, Hud.Dim);
                Hud.Text("연달아 떨어뜨리면 묶음이 커지고\n끊기는 순간 한 번에 정산됩니다", x + 14, y + 34, LW - 28, 60, 14, Hud.Dim);
            }
            y += 126;

            if (R.chips.Count > 0)
            {
                float ch = 34 + R.chips.Count * 28;
                Hud.Box(x, y, LW, ch, Hud.Panel);
                Hud.Text("칩 " + R.chips.Count + " / " + Data.ChipSlots, x + 14, y + 8, 120, 18, 12, Hud.Dim);
                float cy = y + 30;
                foreach (var kv in R.chips)
                {
                    var cd = Data.Chips[kv.Key];
                    Hud.Disc(x + 14, cy + 6, 10, TagCol(cd.tag));
                    Hud.Text(cd.n, x + 32, cy, 150, 22, 15, Hud.Ink, TextAnchor.MiddleLeft, true);
                    Hud.Text(Roman(kv.Value), x + LW - 54, cy, 40, 22, 15, TagCol(cd.tag), TextAnchor.MiddleRight, true);
                    cy += 28;
                }
            }
            if (log.Count > 0)
            {
                Hud.Box(x, Hud.H - M - 56, LW, 56, Hud.Panel);
                Hud.Disc(x + 14, Hud.H - M - 56 + 12, 8, Hud.Sky);
                Hud.Text(log[log.Count - 1], x + 30, Hud.H - M - 52, LW - 44, 48, 13, Hud.Ink, TextAnchor.MiddleLeft);
            }

            // ---- right column: what you can do
            float rx = w - LW - M; y = M;
            Hud.Box(rx, y, LW, 132, Hud.Panel);
            Hud.Text("남은 던지기", rx + 14, y + 10, 140, 18, 12, Hud.Dim);
            Hud.Text(R.hand.Count + " / " + R.Throws() + "번", rx + 120, y + 4, LW - 134, 30, 22, Hud.Ink, TextAnchor.MiddleRight, true);
            if (R.hand.Count > 0)
            {
                Hud.CoinIcon(R.hand[0].type, rx + 14, y + 44, 56);
                Hud.Text("다음", rx + 14, y + 102, 56, 18, 12, Hud.Dim, TextAnchor.MiddleCenter);
                for (int i = 1; i < Mathf.Min(R.hand.Count, 15); i++)
                    Hud.CoinIcon(R.hand[i].type, rx + 84 + ((i - 1) % 7) * 26, y + 46 + ((i - 1) / 7) * 28, 23);
                if (R.hand.Count > 15) Hud.Text("+" + (R.hand.Count - 15), rx + 84, y + 102, LW - 98, 18, 12, Hud.Dim, TextAnchor.MiddleRight);
            }
            else Hud.Text("다 던졌습니다. 판이 멎으면 라운드가 끝납니다.", rx + 14, y + 50, LW - 28, 60, 14, Hud.Dim);
            y += 142;

            if (play)
            {
                Hud.Box(rx, y, LW, 206, Hud.Panel);
                if (Hud.Btn(rx + 14, y + 14, LW - 28, 44, "흔들기  ·  " + R.shakes + "번 남음   (S)", Hud.Kind.Secondary, 15, R.shakes > 0)) DoShake(false);
                Hud.Text("경품", rx + 14, y + 66, 100, 16, 12, Hud.Dim);
                float tw = (LW - 28 - 16) / 3f;
                for (int i = 0; i < Data.PrizeSlots; i++)
                {
                    bool has = i < R.prizes.Count;
                    float tx = rx + 14 + i * (tw + 8);
                    if (Hud.Btn(tx, y + 86, tw, 56, has ? Data.Prizes[R.prizes[i]].n : "빈 칸", has ? Hud.Kind.Secondary : Hud.Kind.Ghost, 12, has)) UsePrize(i);
                    Hud.Text((i + 1).ToString(), tx + 10, y + 91, 20, 14, 11, has ? Hud.Gold : Hud.Dim, TextAnchor.UpperLeft, true);
                }
                int[] sp = { 1, 2, 4 };
                for (int i = 0; i < 3; i++)
                    if (Hud.Btn(rx + 14 + i * 48, y + 154, 44, 36, "×" + sp[i], speed == sp[i] ? Hud.Kind.Primary : Hud.Kind.Ghost, 14)) speed = sp[i];
                if (Hud.Btn(rx + 14 + 3 * 48 + 4, y + 154, LW - 28 - 3 * 48 - 4, 36, paused ? "계속" : "일시정지 (P)", Hud.Kind.Ghost, 13)) paused = !paused;
                y += 216;
            }

            Hud.Box(rx, y, LW, 96, Hud.Panel);
            bool fv = R.fever > 0;
            Hud.Text(fv ? "피버!  " + R.fever.ToString("0.0") + "초" : "피버까지", rx + 14, y + 8, LW - 28, 22, fv ? 18 : 13, fv ? Hud.Sky : Hud.Dim, TextAnchor.MiddleLeft, fv);
            if (!fv) Hud.Text(Mathf.Max(0, R.heatNeed - R.heat) + "닢", rx + 14, y + 8, LW - 28, 22, 13, Hud.Sky, TextAnchor.MiddleRight, true);
            Hud.Bar(rx + 14, y + 36, LW - 28, 12, fv ? R.fever / R.FeverLength() : R.heat / (float)R.heatNeed, Hud.Faint, Hud.Sky);
            Hud.Text("탑", rx + 14, y + 60, 30, 22, 12, Hud.Dim, TextAnchor.MiddleLeft);
            Hud.Text(R.tower + "닢", rx + 36, y + 60, 70, 22, 15, Hud.Gold, TextAnchor.MiddleLeft, true);
            Hud.Text("다음 룰렛", rx + 112, y + 60, 70, 22, 12, Hud.Dim, TextAnchor.MiddleLeft);
            Hud.Text(Mathf.Max(0, R.nextWheel - R.combo) + "콤보", rx + 176, y + 60, LW - 190, 22, 15, Hud.Violet, TextAnchor.MiddleRight, true);

            if (!play) return;

            // ---- over the board: only things that are happening right now
            DrawTurnBar();
            Hud.WorldLabel(Cam, new Vector3(laneX, 0.1f, Data.EdgeZ + 0.55f), "입상 ×" + Data.LaneX.ToString("0"), 17, Hud.Gold);
            if (labels)
            {
                int shown = 0;
                foreach (var c in specials)
                {
                    if (c == null || c.state != 1 || shown++ > 50) continue;
                    var d = Data.Coins[c.type];
                    if (d.g != null) Hud.WorldLabel(Cam, c.transform.position + Vector3.up * 0.25f, d.g, 11, Color.white);
                }
            }
            foreach (var f in floats)
            {
                Color c = f.c; c.a = Mathf.Clamp01(1.4f - f.age * 1.3f);
                Hud.WorldLabel(Cam, f.p, f.t, 17, c);
            }
            float py = MgActive ? MgY + MgH + 8 : 318; // alerts drop below the mini-game panel while one is open
            float cxl = HudColumn, cww = w - HudColumn * 2;
            for (int i = pops.Count - 1; i >= 0; i--)
            {
                var p = pops[i];
                float k = Mathf.Clamp01(p.age / 0.14f), fade = Mathf.Clamp01((p.life - p.age) / 0.3f);
                float punch = 1f + 0.25f * Mathf.Sin(Mathf.Clamp01(p.age / 0.22f) * Mathf.PI);
                int size = Mathf.RoundToInt(p.size * (0.6f + 0.4f * k) * punch);
                Color c = p.c; c.a = fade;
                float pw = Hud.Width(p.t, size, true) + size * 1.2f; // dark plate: the board behind is bright and busy
                Hud.Box(w / 2 - pw / 2, py + size * 0.08f, pw, size * 1.25f, new Color(0.05f, 0.03f, 0.1f, 0.62f * fade), false, size * 1.25f >= 36);
                Hud.Glow(p.t, cxl, py, cww, size * 1.35f, size, c);
                py += size * 1.3f;
                if (!string.IsNullOrEmpty(p.sub))
                {
                    float sw = Hud.Width(p.sub, 15, true) + 24;
                    Hud.Box(w / 2 - sw / 2, py, sw, 26, new Color(0.05f, 0.03f, 0.1f, 0.8f * fade), false, false);
                    Hud.Text(p.sub, w / 2 - sw / 2, py, sw, 26, 15, new Color(1, 1, 1, fade), TextAnchor.MiddleCenter, true);
                    py += 32;
                }
                py += 6;
            }
        }

        /// <summary>Bottom-centre strip: what the player does right now (aim and throw, or catch with the lane).</summary>
        void DrawTurnBar()
        {
            float bw = 520, bx = (Hud.W - bw) / 2f, by = Hud.H - M - 58;
            if (CanThrow)
            {
                Hud.Box(bx, by, bw, 58, Hud.Panel);
                Hud.Text("조준", bx + 16, by + 8, 60, 20, 12, Hud.Dim, TextAnchor.MiddleLeft, true);
                Hud.Text("각도 " + (-aimYaw).ToString("+0;-0;0") + "°   힘 " + Mathf.RoundToInt(aimPow * 100) + "%", bx + 16, by + 26, 220, 26, 18, Hud.Ink, TextAnchor.MiddleLeft, true);
                if (aimPerfect) Hud.Tag(bx + 236, by + 28, "딱! 자리", Hud.Violet, Hud.DarkInk);
                Hud.Text("클릭 또는 Space로 던지기", bx + 250, by + 8, bw - 266, 44, 14, Hud.Gold, TextAnchor.MiddleRight, true);
            }
            else if (resolving)
            {
                Hud.Box(bx, by, bw, 58, Hud.Panel);
                Hud.Text("쏟아지는 중", bx + 16, by + 8, 120, 20, 12, Hud.Dim, TextAnchor.MiddleLeft, true);
                DrawStock(bx + bw - 236, by + 8);
                Hud.Text("마우스로 황금 입상구를 옮기세요  ×" + Data.LaneX.ToString("0") + " · " + Data.CheckerNeed + "닢마다 미니게임", bx + 16, by + 26, bw - 32, 26, 16, Hud.Gold, TextAnchor.MiddleLeft, true);
            }
        }

        void DrawPause()
        {
            float w = Hud.W, pw = 460, x = (w - pw) / 2, y = 240;
            Hud.Rect(0, 0, w, Hud.H, new Color(0.02f, 0.01f, 0.05f, 0.6f));
            Hud.Box(x, y, pw, 190, Hud.Panel);
            Hud.Text("일시정지", x, y + 22, pw, 50, 36, Hud.Ink, TextAnchor.MiddleCenter, true);
            Hud.Text("L 동전 글자 표시 · M 소리 " + (Sfx.Muted ? "켜기" : "끄기"), x, y + 76, pw, 22, 13, Hud.Dim, TextAnchor.MiddleCenter);
            if (Hud.Btn(x + 24, y + 118, (pw - 60) / 2, 48, "계속 (P)", Hud.Kind.Primary, 18)) paused = false;
            if (Hud.Btn(x + 36 + (pw - 60) / 2, y + 118, (pw - 60) / 2, 48, "처음 화면으로", Hud.Kind.Ghost, 16)) titleReq = true;
        }

        // ------------------------------------------------------------------ shop

        /// <summary>One shop card. Returns 1 when bought, 2 when the hold toggle was pressed.</summary>
        int Card(float x, float y, float w, float h, string title, string tag, string desc, string buy, bool canBuy, bool sold, bool fit,
            string[] icons = null, int[] counts = null, int hold = -1)
        {
            bool over = !sold && buy != null && Hud.Hover(x, y, w, h);
            Hud.Box(x, y, w, h, sold ? Hud.CardOff : over ? Color.Lerp(Hud.Card, Color.white, 0.06f) : Hud.Card, false);
            if (fit && !sold) Hud.Outline(x, y, w, h, Hud.Good);
            Color ink = sold ? Hud.Dim : Hud.Ink;
            float tx = x + 14;
            if (icons != null)
            {
                for (int i = 0; i < icons.Length; i++)
                {
                    Hud.CoinIcon(icons[i], tx, y + 10, 28);
                    if (counts != null) Hud.Text("×" + counts[i], tx + 30, y + 10, 30, 28, 13, ink, TextAnchor.MiddleLeft, true);
                    tx += counts != null ? 62 : 32;
                }
            }
            // Coin cards put the name beside the icons, so two lines of description fit above the buttons.
            float ty = icons != null ? y + 14 : y + 10;
            if (icons != null) Hud.Text(title, tx + 4, y + 10, x + w - 84 - tx, 28, 17, ink, TextAnchor.MiddleLeft, true);
            else Hud.Text(title, tx, ty, w - 28 - (tag != null ? 70 : 0), 24, 17, ink, TextAnchor.MiddleLeft, true);
            tx = x + 14;
            if (tag != null)
            {
                float tgw = Hud.Width(tag, 12, true) + 18;
                Hud.Tag(x + w - 12 - tgw, y + 11, tag, TagCol(tag) * new Color(1, 1, 1, sold ? 0.3f : 0.9f), Hud.DarkInk);
            }
            bool side = h < 100 && buy != null; // short cards put the button beside the text instead of under it
            Hud.Text(desc, tx, ty + 26, side ? w - 150 : w - 28, buy == null ? h - (ty - y) - 30 : side ? h - 40 : h - (ty - y) - 66, 13, Hud.Dim);
            if (buy == null) return 0;
            float bw = 112, bx = x + w - 12 - bw, by = y + h - 44;
            if (sold) { Hud.Text("받았습니다", bx, by, bw, 34, 13, Hud.Dim, TextAnchor.MiddleCenter, true); return 0; }
            int r = 0;
            if (Hud.Btn(bx, by, bw, 34, buy, Hud.Kind.Primary, 15, canBuy)) r = 1;
            if (hold >= 0 && Hud.Btn(bx - 70, by, 62, 34, hold == 1 ? "찜함" : "찜", hold == 1 ? Hud.Kind.Secondary : Hud.Kind.Ghost, 13)) r = 2;
            return r;
        }

        void Section(float x, float y, string s, Color c)
        {
            Hud.Disc(x, y + 6, 8, c);
            Hud.Text(s, x + 14, y, 700, 20, 13, Hud.Ink, TextAnchor.MiddleLeft, true);
        }

        void DrawShop()
        {
            var sh = R.shop; float w = Hud.W;
            Hud.Rect(0, 0, w, Hud.H, new Color(0.02f, 0.01f, 0.05f, 0.74f));
            float pw = 1140, x0 = (w - pw) / 2, y = 10, cw = (pw - 60) / 3;
            Hud.Box(x0, y, pw, Hud.H - 20, Hud.Panel);
            Hud.Text("상점", x0 + 22, y + 10, 100, 40, 30, Hud.Gold, TextAnchor.MiddleLeft, true);
            float hx = x0 + 100;
            hx += Hud.Tag(hx, y + 19, "다음 " + (R.round + 1) + " 라운드", Hud.Faint, Hud.Ink, 13, 24) + 8;
            Hud.Tag(hx, y + 19, "목표 " + Data.Fmt(R.Target()) + "점", Hud.Faint, Hud.Ink, 13, 24);
            float tkw = Hud.Width("티켓 " + R.cash, 20, true) + 36;
            Hud.Box(x0 + pw - 22 - tkw, y + 12, tkw, 38, new Color(0.25f, 0.19f, 0.05f, 0.95f), false, true);
            Hud.Text("티켓 " + R.cash, x0 + pw - 22 - tkw, y + 12, tkw, 38, 20, Hud.Gold, TextAnchor.MiddleCenter, true);
            string tag = R.TopTag();
            Hud.Text(sh.note + (tag != null ? "  ·  내 빌드: " + tag + " (초록 테두리는 내 빌드 맞춤 보장 칸)" : ""), x0 + 22, y + 52, pw - 44, 20, 13, Hud.Dim, TextAnchor.MiddleLeft);

            float ry = y + 78;
            Section(x0 + 22, ry, "덤 · 하나만 무료", Hud.Good);
            for (int i = 0; i < sh.bonus.Count; i++)
            {
                var b = sh.bonus[i];
                if (Card(x0 + 20 + i * (cw + 10), ry + 22, cw, 92, b.name, null, b.desc, "받기", !sh.bonusTaken, sh.bonusTaken, false) == 1) R.ShopAct("bonus", i);
            }

            ry += 120;
            Section(x0 + 22, ry, "칩 · " + R.chips.Count + " / " + Data.ChipSlots + "칸 · 같은 칩은 3단계까지", Hud.Violet);
            for (int i = 0; i < sh.chips.Count; i++)
            {
                var o = sh.chips[i]; var c = Data.Chips[o.id]; int p = R.ChipPrice(o.id);
                string title = c.n + (R.Lvl(o.id) > 0 && !o.sold ? "  →  " + Roman(R.Lvl(o.id) + 1) + "단계" : "");
                int r = Card(x0 + 20 + i * (cw + 10), ry + 22, cw, 112, title, c.tag, c.d, "티켓 " + p, R.cash >= p && R.ChipOk(o.id), o.sold, o.fit, null, null, o.locked ? 1 : 0);
                if (r == 1) R.ShopAct("chip", i); else if (r == 2) R.ShopAct("lockc", i);
            }

            ry += 140;
            Section(x0 + 22, ry, "동전 · 주머니에 영구히 들어가고 매 라운드 돌아옵니다", Hud.Gold);
            for (int i = 0; i < sh.packs.Count; i++)
            {
                var o = sh.packs[i]; var p = Data.Packs[o.pack];
                string desc = "";
                foreach (var t in p.types) desc += Data.Coins[t].d + " ";
                int r = Card(x0 + 20 + i * (cw + 10), ry + 22, cw, 132, p.n, Rules.PackTag(p), desc, "티켓 " + p.p, R.cash >= p.p, o.sold, o.fit, p.types, p.counts, o.locked ? 1 : 0);
                if (r == 1) R.ShopAct("pack", i); else if (r == 2) R.ShopAct("lockp", i);
            }

            ry += 160;
            var pz = Data.Prizes[sh.prize.id];
            Section(x0 + 22, ry, "경품 " + R.prizes.Count + " / " + Data.PrizeSlots + " · 한 번 쓰고 사라집니다", Hud.Sky);
            if (Card(x0 + 20, ry + 22, cw, 96, pz.n, null, pz.d, "티켓 " + pz.p, R.cash >= pz.p && R.prizes.Count < Data.PrizeSlots, sh.prize.sold, false) == 1) R.ShopAct("prize", 0);
            float mx = x0 + 30 + cw;
            Hud.Box(mx, ry + 22, cw, 96, Hud.CardOff, false);
            Hud.Text("내 칩 (누르면 절반 값에 팝니다)", mx + 14, ry + 30, cw - 28, 20, 13, Hud.Dim, TextAnchor.MiddleLeft, true);
            if (R.chips.Count == 0) Hud.Text("아직 없음", mx + 14, ry + 56, cw - 28, 20, 13, Hud.Dim);
            int ci = 0; string sell = null;
            foreach (var kv in R.chips)
            {
                if (Hud.Btn(mx + 12 + (ci % 3) * 114, ry + 54 + (ci / 3) * 30, 108, 26, Data.Chips[kv.Key].n + " " + Roman(kv.Value), Hud.Kind.Ghost, 12)) sell = kv.Key;
                ci++;
            }
            if (sell != null) R.ShopAct("sell", 0, sell);
            float gx = mx + cw + 10;
            Hud.Box(gx, ry + 22, cw, 96, Hud.CardOff, false);
            Hud.Text("앞으로의 목표", gx + 14, ry + 30, cw - 28, 20, 13, Hud.Dim, TextAnchor.MiddleLeft, true);
            string goals = "";
            for (int i = R.round; i < Data.Rounds; i++) goals += (i + 1) + "R " + Data.Fmt(Data.Targets[i]) + (i < Data.Rounds - 1 ? "  ·  " : "");
            if (goals == "") goals = "무한 모드: 매 라운드 ×" + Data.EndlessX.ToString("0");
            Hud.Text(goals, gx + 14, ry + 52, cw - 28, 62, 13, Hud.Ink);

            float by = Hud.H - 66;
            if (Hud.Btn(x0 + 20, by, 280, 44, sh.rerolls > 0 ? "새로고침 · 티켓 " + Data.Reroll : "새로고침 (첫 번째 무료)", Hud.Kind.Secondary, 15, R.cash >= (sh.rerolls > 0 ? Data.Reroll : 0))) R.ShopAct("reroll", 0);
            if (Hud.Btn(x0 + pw - 340, by, 320, 44, (R.round + 1) + " 라운드 시작", Hud.Kind.Primary, 20)) StartRound();
        }

        // ------------------------------------------------------------------ end

        void DrawEnd()
        {
            float w = Hud.W, pw = 760, x = (w - pw) / 2, y = 130;
            Color acc = won ? Hud.Good : Hud.Bad;
            Hud.Rect(0, 0, w, Hud.H, new Color(0.02f, 0.01f, 0.05f, 0.72f));
            Hud.Box(x, y, pw, 440, Hud.Panel);
            Hud.Glow(won ? "완주!" : "여기까지", x, y + 20, pw, 80, 60, won ? Hud.Gold : Hud.Ink);
            Hud.Text(R.ch.n + "  ·  " + (won ? R.round + " 라운드 전부 통과" : (R.round + 1) + " 라운드에서 멈춤"), x, y + 104, pw, 26, 16, acc, TextAnchor.MiddleCenter, true);
            string[] names = { "총점", "최고 정산", "최고 콤보", "떨어뜨린 동전", "룰렛" };
            string[] vals = { Data.Fmt(R.run.score), Data.Fmt(R.run.big), R.run.combo.ToString(), Data.Fmt(R.run.falls), R.run.wheels + "회" };
            float tw = (pw - 48 - 4 * 10) / 5f;
            for (int i = 0; i < 5; i++)
            {
                float tx = x + 24 + i * (tw + 10);
                Hud.Box(tx, y + 156, tw, 96, Hud.Card, false);
                Hud.Text(names[i], tx, y + 168, tw, 20, 13, Hud.Dim, TextAnchor.MiddleCenter);
                Hud.Text(vals[i], tx, y + 194, tw, 44, i == 0 ? 28 : 24, i == 0 ? Hud.Gold : Hud.Ink, TextAnchor.MiddleCenter, true);
            }
            Hud.Text("역대 최고 " + Data.Fmt(best) + "점  ·  완주 " + wins + "회", x, y + 270, pw, 26, 14, Hud.Dim, TextAnchor.MiddleCenter);
            int n = won ? 3 : 2;
            float bw = (pw - 48 - (n - 1) * 12) / n, bx = x + 24;
            if (Hud.Btn(bx, y + 344, bw, 56, "한 판 더 (R)", Hud.Kind.Primary, 20)) startReq = charSel;
            if (Hud.Btn(bx + bw + 12, y + 344, bw, 56, "처음 화면", Hud.Kind.Secondary, 18)) titleReq = true;
            if (won && Hud.Btn(bx + (bw + 12) * 2, y + 344, bw, 56, "무한 모드로 계속", Hud.Kind.Secondary, 18))
            {
                R.endless = true;
                R.OpenShop("무한 모드: 목표가 라운드마다 " + Data.EndlessX.ToString("0") + "배.");
                phase = Phase.Shop;
            }
        }
    }
}
