// PROTOTYPE - NOT FOR PRODUCTION
// Question: does the v6 coin-pusher roguelike hold up with real 3D coin physics? Date: 2026-11-29
using System.Collections.Generic;

namespace CoinPusher
{
    /// <summary>One coin type. v = value, r = radius (world units), m = mass, g = glyph, tag = build family.</summary>
    public class CoinDef
    {
        public string id, n, col, g, tag, d;
        public float v, r, m = 1f;
    }

    /// <summary>A bundle of coins sold in the shop.</summary>
    public class PackDef
    {
        public string n;
        public int p;
        public string[] types;
        public int[] counts;
    }

    /// <summary>A chip (passive). stats are summed per level; keys ending in X are multiplied.</summary>
    public class ChipDef
    {
        public string id, n, tag, d;
        public int p;
        public Dictionary<string, float> stats;
    }

    /// <summary>A one-shot tool.</summary>
    public class PrizeDef { public string id, n, d; public int p; }

    /// <summary>A starting character.</summary>
    public class CharDef
    {
        public string id, n, hook, d, col;
        public string[] bagTypes;
        public int[] bagCounts;
        public Dictionary<string, float> stats;
    }

    /// <summary>A roulette slot.</summary>
    public class WheelDef { public string id, t, s; }

    /// <summary>
    /// Every tuning value and content table. Nothing in the rule or view code holds a gameplay number.
    /// Times are in seconds, lengths in world units (a copper coin is 1 unit across).
    /// </summary>
    public static class Data
    {
        // ----- run structure -----
        public const int Rounds = 8;
        public static readonly double[] Targets = { 300, 800, 4000, 15000, 45000, 100000, 200000, 300000 };
        public const double EndlessX = 3;
        public const int StartCash = 4, ClearCash = 4, OverCashMax = 4;
        public const float OverCashStep = 0.5f;
        public const float PermStep = 0.25f, PermPerRound = 2f;

        // ----- coin flow -----
        public const int BoardFill = 300, RefundEvery = 2, RefundCap = 250, LiveCap = 480, TrayCap = 140;
        /// <summary>Starting pile: how far each layer reaches from the pusher towards the edge (1 = all the way).</summary>
        public static readonly float[] FillReach = { 1f, 0.8f, 0.55f, 0.3f };
        public const int FillShelfLayers = 3, WarmMinSteps = 240, WarmMaxSteps = 1500, WarmFalls = 12;
        public const float DropCd = 0.15f, MaxFrameTime = 1f / 30f;

        // ----- throwing: a few aimed throws per round instead of a stream of drops -----
        /// <summary>Throws per round. Each throw takes the next coin from the shuffled bag (the bag cycles).</summary>
        public const int Throws = 10;
        /// <summary>Pusher strokes after each throw. Between throws the pusher rests at the back.</summary>
        public const int ThrowStrokes = 2;
        /// <summary>Launcher just in front of the coin chute, and the fixed launch pitch in degrees.</summary>
        public const float LaunchY = 3.3f, LaunchZ = 1.3f, LaunchPitch = 32f;
        /// <summary>Power 0..1 maps to a landing distance (on the plane AimPlaneY) between these.</summary>
        public const float AimMinD = 1.2f, AimMaxD = 10.0f, AimPlaneY = 0.5f, AimYawMax = 42f;
        /// <summary>Share of its sideways speed a thrown coin keeps when it lands (it thuds down instead of skidding off the edge).</summary>
        public const float LandKeep = 0.06f;
        /// <summary>Longest the pusher waits for a thrown coin to land before it starts anyway (seconds).</summary>
        public const float HoldMax = 2f;
        /// <summary>Strength of a shake. It used to tip a few hundred coins, far more than a whole round of throws.</summary>
        public const float ShakeForce = 1.1f;
        /// <summary>Landing shock: coins within ImpactRad are shoved forward, scaled by landing speed / ImpactRef.</summary>
        public const float ImpactRad = 2.6f, ImpactForce = 10f, ImpactRef = 18f, PerfectImpact = 2f, PerfectRad = 1.8f;
        /// <summary>Radius of the probe the aim preview sweeps along the path. Close to a coin, so the preview clips what the coin would clip.</summary>
        public const float AimProbe = 0.42f;
        /// <summary>"딱!" spot: a strip this deep right in front of the resting pusher.</summary>
        public const float PerfectZone = 1.1f;
        /// <summary>Side glass bounce used by the trajectory preview (the physics decides the real one).</summary>
        public const float WallBounce = 0.35f;
        /// <summary>A throw is over when the pusher has stopped and nothing has fallen for SettleIdle seconds (SettleMax at most).</summary>
        public const float SettleIdle = 1.0f, SettleMax = 14f;
        /// <summary>How fast the gold catch lane follows the player while coins pour (units per second).</summary>
        public const float LaneMove = 16f;

        // ----- pachinko-style draws while coins pour (GameMini.cs) -----
        /// <summary>Coins into the gold pocket per draw, and how many draws can wait (보류 lamps).</summary>
        public const int CheckerNeed = 10, StockMax = 3;
        /// <summary>The machine runs at this time scale while a mini-game is open.</summary>
        public const float MgSlow = 0.2f, MgTimeout = 7f, MgResultHold = 1.3f;
        /// <summary>Slot reel speed in symbols per second. Flipper: seconds for the first ball to fall, hit window (fraction of the field).</summary>
        public const float ReelSpeed = 9f, FlipFall = 1.1f, FlipWindow = 0.18f, LampSpeed = 11f;
        public const int LampCoast = 3, JpGold = 8, JpCopper = 20;
        /// <summary>Mini-game payouts in coins: a gold, silver or copper result, a miss, and the best ordinary slot line (three coppers).</summary>
        public const int MgGold = 3, MgSilver = 4, MgCopper = 6, MgMiss = 2, MgBig = 12;

        // ----- combo, lane, timing, fever -----
        public const float ComboStep = 0.05f, ComboTime = 1.7f, ComboTimeMin = 0.7f, ComboTimeDecay = 0.008f, ComboTimeFever = 1.9f;
        public const float LaneX = 3f, LaneWidth = 2.1f;
        public const float PerfectX = 2f, PerfectWin = 0.72f;
        public const float FeverX = 2f, FeverTime = 5f, HeatGrow = 1.6f, FeverRainEvery = 0.06f;
        public const int HeatNeed = 60;

        // ----- wheel and tower -----
        public const float WheelSpin = 1.25f, WheelHold = 1.6f, WheelLabelR = 2.5f;
        public const int WheelTurns = 3, WheelAt = 15, TowerAt = 25, TowerMin = 10, TowerCap = 40, TowerEvery = 3;

        // ----- shop -----
        public const int ChipSlots = 5, PrizeSlots = 3, Reroll = 2, Shakes = 2, MaxChipLevel = 3;

        // ----- on-board reactions -----
        public const float BlastRad = 3.2f, BlastForce = 16f, TntFuse = 1.25f, BlastMark = 1.9f;
        public const float CatRange = 7f, CatPull = 9f, RabbitCd = 4f, TouchEvery = 0.2f;
        public const int CatCashCap = 6, RabbitCap = 14;

        // ----- machine geometry (shared with tools/make_models.py) -----
        public const float HalfW = 6f, EdgeZ = 13f, GutZ = 10f, WallZ = 0.5f;
        public const float ShelfTop = 1.2f, ShelfMin = 2.6f, ShelfStroke = 2.2f, ShelfRate = 2.6f, DropZ = 1.45f, DropY = 3.0f;
        public const float CoinThick = 0.17f, Gravity = 38f;
        public const float TrayFloor = -3.4f, TrayFront = 16.6f;

        public static readonly Dictionary<string, CoinDef> Coins = new Dictionary<string, CoinDef>();
        public static readonly List<string> CoinIds = new List<string>();
        public static readonly List<PackDef> Packs = new List<PackDef>();
        public static readonly Dictionary<string, ChipDef> Chips = new Dictionary<string, ChipDef>();
        public static readonly List<string> ChipIds = new List<string>();
        public static readonly Dictionary<string, PrizeDef> Prizes = new Dictionary<string, PrizeDef>();
        public static readonly List<string> PrizeIds = new List<string>();
        public static readonly List<CharDef> Chars = new List<CharDef>();
        public static readonly List<WheelDef> Wheel = new List<WheelDef>();

        public static readonly string[] Tips =
        {
            "마우스로 겨누고 클릭해서 던집니다. 라운드마다 10번뿐이니 떨어질 곳을 잘 고르세요.",
            "동전이 쏟아지는 동안 황금 입상구를 옮기세요. 3배에, 5닢마다 미니게임 추첨 1번.",
            "15콤보에 룰렛, 25콤보에 탑이 무너집니다.",
            "밀대 바로 앞 딱! 자리에 맞히면 충격이 2배, 그 동전도 2배입니다.",
            "목표를 넘긴 만큼 영구 배율이 쌓입니다. 끝까지 미세요.",
            "특수 동전은 떨어져도 다음 라운드에 돌아옵니다.",
            "칩은 같은 것을 또 사면 단계가 오릅니다 (3단계까지).",
            "마지막 라운드입니다. 전부 쏟아부으세요.",
        };

        static void Coin(string id, string n, float v, float r, string col, string g, string tag, string d, float m = 1f)
        {
            Coins[id] = new CoinDef { id = id, n = n, v = v, r = r, col = col, g = g, tag = tag, d = d, m = m };
            CoinIds.Add(id);
        }

        static void Pack(string n, int p, string[] types, int[] counts)
        { Packs.Add(new PackDef { n = n, p = p, types = types, counts = counts }); }

        static void Chip(string id, string n, string tag, int p, string d, params object[] kv)
        {
            var st = new Dictionary<string, float>();
            for (int i = 0; i + 1 < kv.Length; i += 2) st[(string)kv[i]] = System.Convert.ToSingle(kv[i + 1]);
            Chips[id] = new ChipDef { id = id, n = n, tag = tag, p = p, d = d, stats = st };
            ChipIds.Add(id);
        }

        static void Prize(string id, string n, int p, string d)
        { Prizes[id] = new PrizeDef { id = id, n = n, p = p, d = d }; PrizeIds.Add(id); }

        static Data()
        {
            Coin("copper", "구리 동전", 1, 0.50f, "#c98a4b", null, null, "기본 동전.");
            Coin("silver", "은화", 3, 0.50f, "#cfd6e6", null, "귀금속", "3점.");
            Coin("gold", "금화", 8, 0.55f, "#ffd23f", null, "귀금속", "8점.");
            Coin("seed", "씨앗", 2, 0.50f, "#8fd16a", "씨", "농사", "판 위에서 물방울과 닿으면 돈나무가 된다.");
            Coin("water", "물방울", 2, 0.46f, "#6fc3ff", "물", "농사", "씨앗을 돈나무로, 돈나무를 더 크게 키운다.");
            Coin("tree", "돈나무", 25, 0.85f, "#3fae5a", "나무", "농사", "떨어지면 큰 점수와 열매 동전 비. 물을 줄수록 2배씩 커진다.", 3f);
            Coin("rabbit", "토끼", 4, 0.50f, "#f4c6d7", "토", "동물", "판 위에서 토끼끼리 닿으면 새끼를 낳는다.");
            Coin("cat", "고양이", 5, 0.55f, "#ffb347", "냥", "동물", "쥐를 쫓아가 잡는다. 잡을 때마다 티켓 +1, 값 +5.");
            Coin("rat", "쥐", 0, 0.42f, "#8d8fa3", "쥐", "동물", "0점. 고양이의 먹이.");
            Coin("tnt", "폭탄", 2, 0.55f, "#ff6b5e", "폭", "폭발", "놓이고 잠시 뒤 터져 주변 동전을 앞으로 날린다.");
            Coin("multi", "배율 동전", 0, 0.55f, "#c9a0ff", "×", "콤보", "떨어지면 지금 묶음의 배율 +1.");
            Coin("star", "단골 동전", 5, 0.55f, "#ff9de0", "단", "콤보", "떨어질 때마다 값이 영구히 +3.");

            Pack("은화 4닢", 3, new[] { "silver" }, new[] { 4 });
            Pack("금화 2닢", 4, new[] { "gold" }, new[] { 2 });
            Pack("씨앗 1 + 물 2", 4, new[] { "seed", "water" }, new[] { 1, 2 });
            Pack("토끼 2마리", 4, new[] { "rabbit" }, new[] { 2 });
            Pack("고양이 1 + 쥐 2", 4, new[] { "cat", "rat" }, new[] { 1, 2 });
            Pack("폭탄 2개", 4, new[] { "tnt" }, new[] { 2 });
            Pack("배율 동전 1닢", 5, new[] { "multi" }, new[] { 1 });
            Pack("단골 동전 2닢", 5, new[] { "star" }, new[] { 2 });

            Chip("domino", "도미노", "콤보", 5, "콤보당 묶음 배율 +5% 추가.", "comboStep", 0.05f);
            Chip("double", "곱빼기", "콤보", 7, "모든 정산 ×1.5.", "payoutX", 1.5f);
            Chip("snow", "눈덩이", "콤보", 6, "라운드를 통과할 때마다 모든 정산이 영구히 ×1.2.", "snowX", 1.2f);
            Chip("powder", "화약고", "폭발", 5, "폭발에 날린 동전 +1배, 폭발 범위 +25%.", "blastX", 1f, "blastRad", 0.25f);
            Chip("manure", "비료", "농사", 5, "돈나무 값 +1배, 열매 동전 +8닢.", "treeX", 1f, "treeRain", 8f);
            Chip("ranch", "사육장", "동물", 5, "토끼 번식이 빨라지고, 쥐를 잡을 때 티켓 +1 추가.", "breed", 1f, "catCash", 1f);
            Chip("snap", "딱딱이", "손맛", 5, "딱! 배율 +1, 딱! 자리가 넓어진다.", "perfectX", 1f, "perfectWin", 0.14f);
            Chip("pocket", "큰 손", "손맛", 6, "라운드마다 던지기 +1번.", "throws", 1f);
            Chip("heavy", "묵직한 손", "손맛", 5, "떨어질 때 충격 범위 +30%.", "impactRad", 0.3f);
            Chip("lane", "넓은 레인", "손맛", 4, "황금 레인이 40% 넓어진다.", "laneW", 0.4f);
            Chip("spin", "룰렛광", "행운", 5, "룰렛이 3콤보 일찍 돈다.", "wheelCut", 3f);
            Chip("keeper", "탑지기", "행운", 5, "탑이 더 빨리, 더 높이 쌓인다.", "towerCap", 15f, "towerGain", 1f);
            Chip("recycle", "재활용", "손맛", 4, "옆으로 빠진 동전도 50% 점수.", "sidePay", 0.5f);
            Chip("blaze", "열혈", "행운", 5, "피버가 3초 길어진다.", "feverTime", 3f);

            Prize("sack", "동전 자루", 3, "구리 동전 20닢이 쏟아진다.");
            Prize("dyna", "다이너마이트", 3, "판 한가운데가 폭발한다.");
            Prize("token", "룰렛 토큰", 3, "룰렛을 한 번 돌린다.");
            Prize("spray", "도금 스프레이", 3, "판 위 구리 25닢을 은화로 바꾼다.");

            Chars.Add(new CharDef
            {
                id = "farmer", n = "농부", hook = "심고, 키우고, 한 번에 터뜨린다", col = "#8fd16a",
                bagTypes = new[] { "copper", "seed", "water" }, bagCounts = new[] { 6, 2, 2 },
                stats = new Dictionary<string, float> { { "treePerm", 0.1f } }, d = "돈나무가 떨어질 때마다 영구 배율 +0.1.",
            });
            Chars.Add(new CharDef
            {
                id = "keeper", n = "사육사", hook = "판 위에서 저절로 불어나는 동물들", col = "#ffb347",
                bagTypes = new[] { "copper", "rabbit", "cat", "rat" }, bagCounts = new[] { 5, 2, 1, 2 },
                stats = new Dictionary<string, float> { { "ratSpawn", 2f } }, d = "라운드마다 쥐 2마리가 판에 풀린다 (고양이 먹이).",
            });
            Chars.Add(new CharDef
            {
                id = "bomber", n = "폭파공", hook = "쌓아 두고 한 방에 날린다", col = "#ff6b5e",
                bagTypes = new[] { "copper", "tnt", "multi" }, bagCounts = new[] { 6, 3, 1 },
                stats = new Dictionary<string, float> { { "blastX", 1f } }, d = "폭발에 날린 동전이 2배.",
            });

            Wheel.Add(new WheelDef { id = "rain", t = "동전 비 30닢", s = "동전비" });
            Wheel.Add(new WheelDef { id = "gold", t = "금화 비 8닢", s = "금화비" });
            Wheel.Add(new WheelDef { id = "perm", t = "영구 배율 +0.5", s = "배율↑" });
            Wheel.Add(new WheelDef { id = "fever", t = "피버!", s = "피버" });
            Wheel.Add(new WheelDef { id = "cash", t = "티켓 +3", s = "티켓" });
            Wheel.Add(new WheelDef { id = "pot", t = "지금 묶음 ×2", s = "묶음×2" });
            Wheel.Add(new WheelDef { id = "tower", t = "탑 무너뜨리기", s = "탑" });
            Wheel.Add(new WheelDef { id = "shake", t = "흔들기 +1", s = "흔들기" });
        }

        /// <summary>Korean large-number formatting (만, 억, 조 ...).</summary>
        public static string Fmt(double n)
        {
            n = System.Math.Floor(n);
            if (n < 1e4) return n.ToString("#,0");
            string[] u = { "만", "억", "조", "경", "해", "자", "양", "구", "간" };
            int i = -1;
            while (n >= 1e4 && i < u.Length - 1) { n /= 1e4; i++; }
            return (n >= 100 ? n.ToString("0") : n >= 10 ? n.ToString("0.0") : n.ToString("0.00")) + u[i];
        }
    }
}
