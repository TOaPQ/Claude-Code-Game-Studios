// PROTOTYPE - NOT FOR PRODUCTION
// Question: does the v6 coin-pusher roguelike hold up with real 3D coin physics? Date: 2026-11-29
using System;
using System.Collections.Generic;

namespace CoinPusher
{
    /// <summary>A coin the player owns for the whole run. bonus grows for 단골 coins.</summary>
    public class BagEntry { public string type; public float bonus; }

    /// <summary>A coin waiting in the hand. bag is null for refunded coppers.</summary>
    public class HandCoin { public string type; public BagEntry bag; }

    /// <summary>What the physics side reports when a coin leaves the board.</summary>
    public struct FallInfo
    {
        public string type;
        public int lv, ate;
        public BagEntry bag;
        public bool perfect, blasted, inLane;
        public float x, z;
    }

    public class ShopSlot { public string id; public int pack = -1; public bool sold, locked, fit; }
    public class BonusSlot { public string kind, name, desc, chip; public int pack; }

    public class Shop
    {
        public List<ShopSlot> chips = new List<ShopSlot>();
        public List<ShopSlot> packs = new List<ShopSlot>();
        public ShopSlot prize;
        public List<BonusSlot> bonus = new List<BonusSlot>();
        public bool bonusTaken;
        public int rerolls;
        public string note = "";
    }

    public enum RoundEnd { Shop, Lose, Win }

    public class Tally { public int falls, combo, wheels; public double big, score; }

    /// <summary>Everything the rules ask the 3D side to do. A test can pass a do-nothing version.</summary>
    public interface IWorld
    {
        void Rain(int n, string type);
        void ExplodeCenter();
        void ExplodeFront(float x);
        void SpinWheel();
        void CollapseTower(int n);
        int PlateCoppers(int max);
        void Pop(string title, string sub, int size, string col, float life);
        void Float(string text, float x, float z, string col);
        void Juice(float shake, float slow, float flash);
        void Tone(float freq, float dur, float vol);
        void Log(string line);
    }

    /// <summary>
    /// The roguelike rules of a run: score pipeline, combo, fever, shop. No engine types.
    /// Physics decides WHEN a coin falls; this class decides what that is worth.
    /// </summary>
    public class Rules
    {
        public readonly IWorld world;
        public readonly Random rng;
        public CharDef ch;
        public int round;
        public float perm = 1f;
        public double gx = 1;
        public int cash = Data.StartCash;
        public readonly List<BagEntry> bag = new List<BagEntry>();
        public readonly Dictionary<string, int> chips = new Dictionary<string, int>();
        public readonly List<string> prizes = new List<string>();
        public readonly List<HandCoin> hand = new List<HandCoin>();
        public double score, pot;
        public int combo, nextWheel, tower, fallCnt, refund, heat, heatNeed, shakes, catCash, credit = 1;
        public float comboT, comboTMax, potBonus, fever;
        public bool towerDone, usedCredit, endless;
        public Tally rs = new Tally(), run = new Tally();
        public Shop shop;

        public Rules(IWorld world, CharDef ch, int seed)
        {
            this.world = world; this.ch = ch; rng = new Random(seed);
            for (int i = 0; i < ch.bagTypes.Length; i++)
                for (int k = 0; k < ch.bagCounts[i]; k++) bag.Add(new BagEntry { type = ch.bagTypes[i] });
        }

        public int Lvl(string chip) { int v; return chips.TryGetValue(chip, out v) ? v : 0; }

        /// <summary>Sums a stat over owned chips and the character. payoutX and snowX multiply.</summary>
        public float Stat(string key)
        {
            bool mul = key == "payoutX" || key == "snowX";
            float v = mul ? 1f : 0f, s;
            foreach (var kv in chips)
                if (Data.Chips[kv.Key].stats.TryGetValue(key, out s))
                    v = mul ? v * (float)Math.Pow(s, kv.Value) : v + s * kv.Value;
            if (ch.stats != null && ch.stats.TryGetValue(key, out s)) v = mul ? v * s : v + s;
            return v;
        }

        public double Target()
        {
            return round < Data.Rounds ? Data.Targets[round]
                : Data.Targets[Data.Rounds - 1] * Math.Pow(Data.EndlessX, round - Data.Rounds + 1);
        }

        public float ChainMult() { return 1f + Math.Max(0, combo - 1) * (Data.ComboStep + Stat("comboStep")) + potBonus; }
        public double PermMult() { return perm * gx * Stat("payoutX"); }
        public float LaneWidth() { return Data.LaneWidth * (1f + Stat("laneW")); }
        /// <summary>Depth of the "딱!" strip in front of the resting pusher. The 딱딱이 chip widens it.</summary>
        public float PerfectZone() { return Data.PerfectZone + Stat("perfectWin") * 4f; }
        public int Throws() { return Data.Throws + (int)Stat("throws"); }
        public float BlastRadius() { return Data.BlastRad * (1f + Stat("blastRad")); }
        public float FeverLength() { return Data.FeverTime + Stat("feverTime"); }
        public int TowerMax() { return Data.TowerCap + (int)Stat("towerCap"); }

        public double Val(FallInfo c)
        {
            var d = Data.Coins[c.type];
            double v = d.v + (c.bag != null ? c.bag.bonus : 0);
            if (c.type == "tree") v = d.v * (1 << Math.Max(0, c.lv - 1)) * (1 + Stat("treeX"));
            if (c.type == "cat") v += 5 * c.ate;
            return v;
        }

        void Shuffle<T>(List<T> a)
        {
            for (int i = a.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); T t = a[i]; a[i] = a[j]; a[j] = t; }
        }

        void ResetChain()
        {
            nextWheel = Math.Max(5, Data.WheelAt - (int)Stat("wheelCut"));
            towerDone = false; potBonus = 0;
        }

        /// <summary>Resets the per-round counters and returns every bag coin to the hand.</summary>
        public void StartRound()
        {
            score = 0; pot = 0; potBonus = 0; combo = 0; comboT = 0; fever = 0; heat = 0; heatNeed = Data.HeatNeed;
            fallCnt = 0; refund = 0; usedCredit = false; catCash = 0;
            shakes = Data.Shakes + (int)Stat("shake");
            rs = new Tally(); ResetChain();
            // The hand is this round's throws: deal from the shuffled bag, reshuffling when it runs out.
            hand.Clear();
            var deck = new List<HandCoin>();
            int n = Throws();
            while (hand.Count < n && bag.Count > 0)
            {
                if (deck.Count == 0) { foreach (var e in bag) deck.Add(new HandCoin { type = e.type, bag = e }); Shuffle(deck); }
                hand.Add(deck[deck.Count - 1]); deck.RemoveAt(deck.Count - 1);
            }
            world.Pop((round + 1) + " 라운드", "목표 " + Data.Fmt(Target()) + "점", 44, "#ffffff", 1.5f);
            world.Log(Data.Tips[Math.Min(round, Data.Tips.Length - 1)]);
        }

        /// <summary>Advances combo and fever clocks. Returns true on the frame the pot was cashed.</summary>
        public bool Tick(float dt)
        {
            bool cashed = false;
            if (comboT > 0) { comboT -= dt; if (comboT <= 0) { comboT = 0; CashPot(); cashed = true; } }
            if (fever > 0) { fever -= dt; if (fever <= 0) { fever = 0; world.Pop("피버 끝", "", 24, "#ffffff", 0.75f); } }
            return cashed;
        }

        /// <summary>A coin fell off the front edge: chips go into the pot, the combo grows.</summary>
        public void FrontFall(FallInfo c)
        {
            combo++;
            comboTMax = fever > 0 ? Data.ComboTimeFever : Math.Max(Data.ComboTimeMin, Data.ComboTime - combo * Data.ComboTimeDecay);
            comboT = comboTMax;
            if (combo > rs.combo) rs.combo = combo;
            if (combo > run.combo) run.combo = combo;
            double m = 1;
            if (c.inLane) m *= Data.LaneX;
            if (c.perfect) m *= Data.PerfectX + Stat("perfectX");
            if (c.blasted) m *= 1 + Stat("blastX");
            if (fever > 0) m *= Data.FeverX;
            double got = Val(c) * m;
            pot += got;
            if (c.inLane || got >= 10) world.Float("+" + Data.Fmt(got), c.x, c.z, c.inLane ? "#ffd23f" : "#ffffff");
            switch (c.type)
            {
                case "tree":
                    world.Rain(8 * c.lv + (int)Stat("treeRain"), "copper"); perm += Stat("treePerm");
                    world.Pop("돈나무 수확!", "열매 동전 비", 30, "#8fd16a", 0.9f); world.Juice(8, 0, 0); break;
                case "multi": potBonus += 1; world.Float("묶음 배율 +1", c.x, c.z - 0.8f, "#c9a0ff"); break;
                case "star": if (c.bag != null) { c.bag.bonus += 3; world.Float("단골 +3", c.x, c.z - 0.8f, "#ff9de0"); } break;
                case "tnt": world.ExplodeFront(c.x); break;
            }
            rs.falls++; run.falls++; fallCnt++;
            if (fever <= 0 && ++heat >= heatNeed) StartFever(false);
            if (fallCnt % Math.Max(1, Data.TowerEvery - (int)Stat("towerGain")) == 0) tower = Math.Min(TowerMax(), tower + 1);
            if (combo >= nextWheel) { nextWheel = nextWheel * 2 + 10; QueueWheel(); }
            if (combo >= Data.TowerAt && !towerDone && tower >= Data.TowerMin) { towerDone = true; CollapseTower(); }
            int[] mile = { 10, 25, 50, 100, 200, 400, 800 };
            int mi = Array.IndexOf(mile, combo);
            if (mi >= 0)
            {
                world.Pop(combo + " 콤보!", "묶음 배율 ×" + ChainMult().ToString("0.0") + " · 끊기면 정산", 26 + mi * 5, "#4be0c8", 0.9f);
                world.Juice(4 + mi * 2, mi >= 2 ? 0.3f : 0, 0);
            }
            float f = 392f * (float)Math.Pow(2, Math.Min(combo, 84) / 28.0) * (c.inLane ? 1.5f : 1f);
            world.Tone(f, 0.07f, 0.12f);
        }

        /// <summary>A coin slipped out of a side gap. Worth nothing unless the 재활용 chip is owned.</summary>
        public void SideFall(FallInfo c)
        {
            float pct = Math.Min(1f, Stat("sidePay"));
            if (pct <= 0) return;
            double g = Val(c) * pct * PermMult();
            score += g; run.score += g;
            if (g >= 10) world.Float("+" + Data.Fmt(g), c.x, c.z, "#ffffff");
        }

        /// <summary>The combo broke: pot × chain × permanent multipliers lands on the score.</summary>
        public void CashPot()
        {
            if (pot > 0)
            {
                float cm = ChainMult();
                double mult = cm * PermMult(), gain = pot * mult;
                score += gain; run.score += gain;
                if (gain > run.big) run.big = gain;
                if (gain > rs.big) rs.big = gain;
                double ratio = gain / Target();
                int tier = ratio >= 5 ? 4 : ratio >= 1.5 ? 3 : ratio >= 0.5 ? 2 : ratio >= 0.1 ? 1 : 0;
                if (tier == 0) { world.Float("+" + Data.Fmt(gain), 0, Data.EdgeZ - 1.5f, "#ffd23f"); world.Tone(660, 0.08f, 0.15f); }
                else
                {
                    string[] word = { "", "좋아!", "대박!", "초대박!!", "미쳤다!!!" };
                    string[] col = { "", "#ffffff", "#ffd23f", "#ff9d4b", "#ff5d8f" };
                    int[] size = { 0, 34, 46, 60, 74 };
                    world.Pop("+" + Data.Fmt(gain), word[tier] + " · 배율 ×" + (mult >= 100 ? Data.Fmt(mult) : mult.ToString("0.0")), size[tier], col[tier], 1.2f + tier * 0.25f);
                    world.Juice(4 + tier * 5, tier >= 2 ? 0.25f + tier * 0.15f : 0, 0.1f * tier);
                    for (int i = 0; i < 2 + tier; i++) world.Tone(523f * (float)Math.Pow(1.26, i), 0.14f, 0.2f);
                }
            }
            pot = 0; combo = 0; ResetChain();
        }

        public void StartFever(bool free)
        {
            if (fever > 0) return;
            fever = FeverLength();
            if (!free) { heat = 0; heatNeed = (int)Math.Round(heatNeed * Data.HeatGrow); }
            world.Pop("피버!!", "동전 비 · 전부 " + Data.FeverX.ToString("0") + "배", 60, "#7fd4ff", 1.5f);
            world.Juice(12, 0.6f, 0.3f);
        }

        public void CollapseTower()
        {
            int n = tower;
            if (n <= 0) return;
            tower = 0;
            world.CollapseTower(n);
            world.Pop("탑이 무너졌다!", "동전 " + n + "닢", 38, "#ffd23f", 1f);
            world.Juice(14, 0.5f, 0);
        }

        public void QueueWheel() { run.wheels++; world.SpinWheel(); }

        /// <summary>Applies roulette slot i (called by the view when the wheel stops).</summary>
        public void ApplyWheel(int i)
        {
            var w = Data.Wheel[i];
            switch (w.id)
            {
                case "rain": world.Rain(30, "copper"); break;
                case "gold": world.Rain(8, "gold"); break;
                case "perm": perm += 0.5f; break;
                case "fever": StartFever(true); break;
                case "cash": cash += 3; break;
                case "pot": pot *= 2; break;
                case "tower": tower = Math.Max(tower, 20); CollapseTower(); break;
                case "shake": shakes++; break;
            }
            world.Pop("룰렛: " + w.t, "", 32, "#ffd23f", 1.3f);
            world.Juice(5, 0, 0);
            world.Log("룰렛 결과: " + w.t);
        }

        public bool UsePrize(int i)
        {
            if (i < 0 || i >= prizes.Count) return false;
            string id = prizes[i];
            prizes.RemoveAt(i);
            switch (id)
            {
                case "sack": world.Rain(20, "copper"); break;
                case "dyna": world.ExplodeCenter(); break;
                case "token": QueueWheel(); break;
                case "spray": world.PlateCoppers(25); break;
            }
            world.Log(Data.Prizes[id].n + " 사용!");
            return true;
        }

        /// <summary>Cat ate a rat on the board. Returns the tickets gained (0 past the cap).</summary>
        public int CatAte()
        {
            pot += 15;
            if (catCash >= Data.CatCashCap) return 0;
            int g = 1 + (int)Stat("catCash");
            catCash++; cash += g;
            return g;
        }

        // ---------- round end and shop ----------

        public string endNote = "";

        public RoundEnd EndRound()
        {
            double tg = Target();
            bool ok = score >= tg;
            endNote = "";
            if (!ok)
            {
                if (credit > 0 && round < Data.Rounds - 1 && !endless) { credit--; usedCredit = true; endNote = "목표에 못 미쳤지만 외상으로 넘어갑니다 (한 판에 한 번)."; }
                else return RoundEnd.Lose;
            }
            else
            {
                double over = score / tg - 1;
                float gainPerm = (float)Math.Min(Data.PermPerRound, Math.Floor(over / 0.5) * Data.PermStep);
                perm += gainPerm;
                int got = Data.ClearCash + round / 2 + (int)Math.Min(Data.OverCashMax, Math.Floor(over / Data.OverCashStep));
                cash += got;
                gx *= Stat("snowX");
                endNote = "통과! 티켓 +" + got + (gainPerm > 0 ? " · 영구 배율 +" + gainPerm.ToString("0.00") : "");
            }
            round++;
            if (round == Data.Rounds && !endless) return RoundEnd.Win;
            OpenShop(endNote);
            return RoundEnd.Shop;
        }

        public static string PackTag(PackDef p) { return Data.Coins[p.types[0]].tag; }
        public int ChipPrice(string id) { return Data.Chips[id].p + 2 * Lvl(id); }
        public bool ChipOk(string id) { return Lvl(id) < Data.MaxChipLevel && (Lvl(id) > 0 || chips.Count < Data.ChipSlots); }

        /// <summary>The build family the player has invested in most (null when none).</summary>
        public string TopTag()
        {
            var t = new Dictionary<string, int>();
            foreach (var e in bag)
            {
                string g = Data.Coins[e.type].tag;
                if (g != null && g != "귀금속") { int v; t.TryGetValue(g, out v); t[g] = v + 1; }
            }
            foreach (var kv in chips)
            {
                string g = Data.Chips[kv.Key].tag; int v; t.TryGetValue(g, out v); t[g] = v + 3 * kv.Value;
            }
            string best = null; int bv = 0;
            foreach (var kv in t) if (kv.Value > bv) { bv = kv.Value; best = kv.Key; }
            return best;
        }

        void RollShop()
        {
            var old = shop;
            string tag = TopTag();
            var nc = new List<ShopSlot>(); var np = new List<ShopSlot>();
            if (old != null)
            {
                foreach (var o in old.chips) if (o.locked && !o.sold) nc.Add(o);
                foreach (var o in old.packs) if (o.locked && !o.sold) np.Add(o);
            }
            var cpool = new List<string>();
            foreach (var id in Data.ChipIds) if (Lvl(id) < Data.MaxChipLevel && !nc.Exists(o => o.id == id)) cpool.Add(id);
            Shuffle(cpool);
            // Less luck: one chip slot and one coin slot always match the player's build family.
            string fitC = cpool.Find(id => Data.Chips[id].tag == tag);
            if (fitC != null && nc.Count < 3 && !nc.Exists(o => Data.Chips[o.id].tag == tag)) { nc.Add(new ShopSlot { id = fitC, fit = true }); cpool.Remove(fitC); }
            while (nc.Count < 3 && cpool.Count > 0) { nc.Add(new ShopSlot { id = cpool[0] }); cpool.RemoveAt(0); }
            var ppool = new List<int>();
            for (int i = 0; i < Data.Packs.Count; i++) { int k = i; if (!np.Exists(o => o.pack == k)) ppool.Add(i); }
            Shuffle(ppool);
            int fitP = ppool.FindIndex(i => PackTag(Data.Packs[i]) == tag);
            if (tag != null && fitP >= 0 && np.Count < 3 && !np.Exists(o => PackTag(Data.Packs[o.pack]) == tag))
            { np.Add(new ShopSlot { pack = ppool[fitP], fit = true }); ppool.RemoveAt(fitP); }
            while (np.Count < 3 && ppool.Count > 0) { np.Add(new ShopSlot { pack = ppool[0] }); ppool.RemoveAt(0); }
            var s = new Shop { chips = nc, packs = np, prize = new ShopSlot { id = Data.PrizeIds[rng.Next(Data.PrizeIds.Count)] } };
            if (old != null) { s.bonus = old.bonus; s.bonusTaken = old.bonusTaken; s.rerolls = old.rerolls; s.note = old.note; }
            shop = s;
        }

        public void OpenShop(string note)
        {
            RollShop();
            shop.note = note; shop.rerolls = 0; shop.bonusTaken = false;
            // One of three freebies every round.
            shop.bonus = new List<BonusSlot>();
            shop.bonus.Add(new BonusSlot { kind = "cash", name = "티켓 +3", desc = "바로 쓸 수 있는 티켓." });
            int pi = rng.Next(Data.Packs.Count);
            shop.bonus.Add(new BonusSlot { kind = "pack", pack = pi, name = Data.Packs[pi].n, desc = "동전이 주머니에 영구히 들어갑니다." });
            var ok = Data.ChipIds.FindAll(ChipOk);
            if (ok.Count > 0)
            {
                string id = ok[rng.Next(ok.Count)];
                shop.bonus.Add(new BonusSlot { kind = "chip", chip = id, name = "칩: " + Data.Chips[id].n, desc = Data.Chips[id].d });
            }
        }

        void GivePack(PackDef p)
        {
            for (int i = 0; i < p.types.Length; i++)
                for (int k = 0; k < p.counts[i]; k++) bag.Add(new BagEntry { type = p.types[i] });
        }

        /// <summary>Shop actions: bonus, chip, pack, prize, lockc, lockp, sell (arg = chip id), reroll.</summary>
        public void ShopAct(string a, int i, string arg = null)
        {
            var sh = shop;
            if (sh == null) return;
            if (a == "bonus" && !sh.bonusTaken && i < sh.bonus.Count)
            {
                var b = sh.bonus[i];
                if (b.kind == "cash") cash += 3;
                else if (b.kind == "pack") GivePack(Data.Packs[b.pack]);
                else if (ChipOk(b.chip)) chips[b.chip] = Lvl(b.chip) + 1;
                sh.bonusTaken = true;
            }
            else if (a == "chip")
            {
                var o = sh.chips[i]; int p = ChipPrice(o.id);
                if (!o.sold && cash >= p && ChipOk(o.id)) { cash -= p; chips[o.id] = Lvl(o.id) + 1; o.sold = true; }
            }
            else if (a == "pack")
            {
                var o = sh.packs[i]; var p = Data.Packs[o.pack];
                if (!o.sold && cash >= p.p) { cash -= p.p; GivePack(p); o.sold = true; }
            }
            else if (a == "prize")
            {
                var o = sh.prize; var p = Data.Prizes[o.id];
                if (!o.sold && cash >= p.p && prizes.Count < Data.PrizeSlots) { cash -= p.p; prizes.Add(o.id); o.sold = true; }
            }
            else if (a == "lockc") sh.chips[i].locked = !sh.chips[i].locked;
            else if (a == "lockp") sh.packs[i].locked = !sh.packs[i].locked;
            else if (a == "sell" && arg != null && Lvl(arg) > 0)
            {
                cash += (Data.Chips[arg].p + 2 * (Lvl(arg) - 1)) / 2; chips.Remove(arg);
            }
            else if (a == "reroll")
            {
                int cost = sh.rerolls == 0 ? 0 : Data.Reroll;
                if (cash >= cost) { cash -= cost; sh.rerolls++; RollShop(); }
            }
        }
    }
}
