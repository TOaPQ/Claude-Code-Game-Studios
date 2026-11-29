// PROTOTYPE - NOT FOR PRODUCTION
// Question: do the three party-game concepts hold up in 3D with primitive-only art? Date: 2026-11-29
using System;
using System.Collections.Generic;

namespace PartyTrio.FinalCall
{
    /// <summary>The four zones of every airport, always in this order from the entrance.</summary>
    public enum Zone { Land, Security, Air, Gate }

    /// <summary>One prefab-style piece of airport. The generator picks pieces per zone and joins them.</summary>
    public sealed class ChunkTemplate
    {
        public string Name;
        public Zone Zone;
        /// <summary>Size in cells.</summary>
        public int W, D;
        /// <summary>Empty shop bays that this round's facilities are dropped into.</summary>
        public int Bays;
        /// <summary>Built-in feature: "checkin", "security", "gate", "photo", "walkway" or null.</summary>
        public string Fixed;
        public int FixedCount;
        /// <summary>Facility kind this piece is themed for; it gets that facility first when needed.</summary>
        public string Prefers;

        public ChunkTemplate(string name, Zone zone, int w, int d, int bays, string fixedKind = null, int fixedCount = 0, string prefers = null)
        { Name = name; Zone = zone; W = w; D = d; Bays = bays; Fixed = fixedKind; FixedCount = fixedCount; Prefers = prefers; }

        /// <summary>The 22 pieces: 6 landside, 2 security, 10 airside, 4 gate.</summary>
        public static readonly ChunkTemplate[] All =
        {
            new ChunkTemplate("체크인 홀 A", Zone.Land, 2, 1, 1, "checkin", 3),
            new ChunkTemplate("체크인 홀 B", Zone.Land, 1, 1, 0, "checkin", 2),
            new ChunkTemplate("환전과 통신 코너", Zone.Land, 1, 1, 2, null, 0, "exch"),
            new ChunkTemplate("전광판 광장", Zone.Land, 1, 1, 1, "photo", 1),
            new ChunkTemplate("출국장 복도", Zone.Land, 2, 1, 0),
            new ChunkTemplate("편의 복도", Zone.Land, 1, 1, 1),

            new ChunkTemplate("보안검색 2줄", Zone.Security, 1, 1, 0, "security", 2),
            new ChunkTemplate("보안검색 4줄", Zone.Security, 1, 2, 0, "security", 4),

            new ChunkTemplate("면세점 A", Zone.Air, 1, 1, 2, null, 0, "duty"),
            new ChunkTemplate("면세점 B", Zone.Air, 2, 1, 2, null, 0, "gift"),
            new ChunkTemplate("식당가 A", Zone.Air, 1, 1, 1, null, 0, "eat"),
            new ChunkTemplate("식당가 B", Zone.Air, 2, 1, 2, null, 0, "eat"),
            new ChunkTemplate("충전 라운지", Zone.Air, 1, 1, 1, null, 0, "charge"),
            new ChunkTemplate("화장실 복도", Zone.Air, 1, 1, 1, null, 0, "toilet"),
            new ChunkTemplate("카페", Zone.Air, 1, 1, 1, null, 0, "cafe"),
            new ChunkTemplate("갈림 통로", Zone.Air, 1, 1, 0),
            new ChunkTemplate("무빙워크 복도", Zone.Air, 2, 1, 0, "walkway", 1),
            new ChunkTemplate("편의점 통로", Zone.Air, 1, 1, 1, null, 0, "water"),

            new ChunkTemplate("탑승구 방 A", Zone.Gate, 1, 1, 0, "gate", 1),
            new ChunkTemplate("탑승구 방 B", Zone.Gate, 2, 1, 1, "gate", 1),
            new ChunkTemplate("대기석 복도 A", Zone.Gate, 2, 1, 0, "gate", 1),
            new ChunkTemplate("대기석 복도 B", Zone.Gate, 1, 2, 1, "gate", 1),
        };
    }

    /// <summary>A template placed on the cell grid.</summary>
    public sealed class Chunk
    {
        public int Id;
        public ChunkTemplate T;
        /// <summary>Lowest cell and size in cells (W and D may be swapped by rotation).</summary>
        public int X, Z, W, D;
        internal int nextSlot;
        internal int[] slotOrder;
    }

    /// <summary>A place where something can be done: a counter, a shop bay, a gate.</summary>
    public sealed class Spot
    {
        public string Kind, Name;
        public float X, Z, Reach;
        public int Chunk, CellX, CellZ;
        public bool HasQueue;
        /// <summary>People waiting in line (fractional while the front person is served).</summary>
        public float Queue;
        /// <summary>0..2 for gates, -1 otherwise.</summary>
        public int Gate = -1;
    }

    /// <summary>
    /// Builds a random airport the way Lethal Company builds interiors: fixed zone order,
    /// random pieces per zone joined edge to edge, one one-way security piece between
    /// landside and airside, then a check that every needed place can be reached.
    /// The same seed always gives the same airport.
    /// </summary>
    public sealed class Airport
    {
        public const int Grid = 64, Off = 32;

        public readonly float Cell;
        public readonly int Seed;
        public readonly List<Chunk> Chunks = new List<Chunk>();
        public readonly List<Spot> Spots = new List<Spot>();
        /// <summary>Chunk id per cell, -1 when empty. Index with Key().</summary>
        public readonly int[] CellChunk = new int[Grid * Grid];
        public int StartX, StartZ, SecX;
        /// <summary>Longest walk from the entrance to a gate, in metres.</summary>
        public float LongestWalk;

        static readonly int[] DX = { 1, -1, 0, 0 }, DZ = { 0, 0, 1, -1 };
        static readonly float[] SlotX = { -3.7f, 3.7f, -3.7f, 3.7f }, SlotZ = { 3.7f, 3.7f, -3.7f, -3.7f };

        Random rng;

        Airport(int seed, float cell) { Seed = seed; Cell = cell; }

        public static int Key(int x, int z) { return (x + Off) * Grid + (z + Off); }

        /// <summary>Chunk at a cell, or null.</summary>
        public Chunk At(int x, int z)
        {
            if (x < -Off || x >= Grid - Off || z < -Off || z >= Grid - Off) return null;
            int id = CellChunk[Key(x, z)];
            return id < 0 ? null : Chunks[id];
        }

        /// <summary>Cell index of a world coordinate.</summary>
        public int CellOf(float v) { return (int)Math.Floor(v / Cell); }

        /// <summary>World coordinate of a cell's centre.</summary>
        public float Mid(int c) { return (c + 0.5f) * Cell; }

        /// <summary>Can someone walk straight across the shared edge of these two side-by-side cells?</summary>
        public bool Linked(int ax, int az, int bx, int bz)
        {
            Chunk a = At(ax, az), b = At(bx, bz);
            if (a == null || b == null) return false;
            if (Math.Abs(ax - bx) + Math.Abs(az - bz) != 1) return false;
            if (a.Id == b.Id) return true;
            Zone za = a.T.Zone, zb = b.T.Zone;
            if (za == Zone.Security && zb == Zone.Security) return false;
            if (za == Zone.Security) return SecurityLink(ax, az, bx, bz, zb);
            if (zb == Zone.Security) return SecurityLink(bx, bz, ax, az, za);
            bool aLand = za == Zone.Land, bLand = zb == Zone.Land;
            return aLand == bLand;   // landside only joins landside; airside and gates join each other
        }

        static bool SecurityLink(int sx, int sz, int ox, int oz, Zone other)
        {
            if (sz != oz) return false;
            return (other == Zone.Land && ox == sx - 1) || (other != Zone.Land && ox == sx + 1);
        }

        /// <summary>
        /// Generates an airport that holds every facility kind in landKinds and airKinds.
        /// Tries following seeds until one passes validation; Seed holds the one that worked.
        /// </summary>
        public static Airport Generate(int seed, float cell, List<string> landKinds, List<string> airKinds, out int attempts)
        {
            for (attempts = 1; attempts <= 200; attempts++)
            {
                var a = new Airport(seed + attempts - 1, cell);
                if (a.Build(landKinds, airKinds) && a.Validate(landKinds, airKinds)) return a;
            }
            throw new InvalidOperationException("공항을 만들지 못했습니다 (seed " + seed + ")");
        }

        bool Build(List<string> landKinds, List<string> airKinds)
        {
            rng = new Random(Seed);
            for (int i = 0; i < CellChunk.Length; i++) CellChunk[i] = -1;
            var pool = new Dictionary<Zone, List<ChunkTemplate>>();
            foreach (Zone z in Enum.GetValues(typeof(Zone))) pool[z] = new List<ChunkTemplate>();
            foreach (var t in ChunkTemplate.All) pool[t.Zone].Add(t);

            // 1. landside: a check-in hall and the departure-board plaza are always present
            var land = new List<ChunkTemplate> { pool[Zone.Land][rng.Next(2)], pool[Zone.Land][3] };
            FillPicks(land, pool[Zone.Land], 4 + rng.Next(2), landKinds.Count);
            Shuffle(land);
            if (!Place(land[0], 0, 0, false)) return false;
            StartX = 0; StartZ = 0;
            for (int i = 1; i < land.Count; i++)
                if (!Attach(land[i], Zone.Land, 0, 3, false)) return false;

            // 2. security: exactly one piece, on the east edge of landside
            int maxX = -99;
            foreach (var c in Chunks) maxX = Math.Max(maxX, c.X + c.W - 1);
            SecX = maxX + 1;
            var sec = pool[Zone.Security][rng.Next(2)];
            var edge = new List<int>();
            for (int z = -6; z <= 6; z++) if (At(maxX, z) != null) edge.Add(z);
            int sz = edge[rng.Next(edge.Count)];
            if (!Place(sec, SecX, sz, false) && !Place(sec, SecX, sz - 1, false)) return false;
            var secChunk = Chunks[Chunks.Count - 1];

            // 3. airside: first piece must touch the security exit
            var air = new List<ChunkTemplate>();
            FillPicks(air, pool[Zone.Air], 6 + rng.Next(3), airKinds.Count);
            Shuffle(air);
            bool first = true;
            foreach (var t in air)
            {
                if (first)
                {
                    bool ok = false;
                    for (int tries = 0; tries < 12 && !ok; tries++)
                    {
                        bool rot = rng.Next(2) == 0;
                        int d = rot ? t.W : t.D;
                        int z0 = secChunk.Z - rng.Next(d);
                        ok = Place(t, SecX + 1, z0, rot);
                    }
                    if (!ok) return false;
                    first = false;
                }
                else if (!Attach(t, Zone.Air, SecX + 1, SecX + 5, false)) return false;
            }

            // 4. three gates, pushed towards the far end
            var gates = new List<ChunkTemplate>(pool[Zone.Gate]);
            Shuffle(gates);
            for (int i = 0; i < 3; i++)
                if (!Attach(gates[i], Zone.Gate, SecX + 1, SecX + 7, true)) return false;

            return PlaceSpots(landKinds, airKinds);
        }

        void FillPicks(List<ChunkTemplate> picks, List<ChunkTemplate> from, int count, int baysNeeded)
        {
            int guard = 0;
            while (picks.Count < count && guard++ < 200)
            {
                var t = from[rng.Next(from.Count)];
                if (t.Fixed == "photo" || (t.Fixed == "checkin" && picks.Exists(p => p.Fixed == "checkin"))) continue;
                if (picks.Contains(t)) continue;
                picks.Add(t);
            }
            // make sure there are enough empty bays for this round's facilities
            guard = 0;
            while (Bays(picks) < baysNeeded && guard++ < 50)
            {
                var t = from[rng.Next(from.Count)];
                if (t.Bays == 0 || picks.Contains(t) || t.Fixed == "photo" || t.Fixed == "checkin") continue;
                int swap = picks.FindIndex(p => p.Bays == 0 && p.Fixed == null);
                if (swap >= 0) picks[swap] = t; else picks.Add(t);
            }
        }

        static int Bays(List<ChunkTemplate> list) { int n = 0; foreach (var t in list) n += t.Bays; return n; }

        void Shuffle<T>(List<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                T tmp = list[i]; list[i] = list[j]; list[j] = tmp;
            }
        }

        bool Place(ChunkTemplate t, int x, int z, bool rotate)
        {
            int w = rotate ? t.D : t.W, d = rotate ? t.W : t.D;
            for (int i = 0; i < w; i++)
                for (int j = 0; j < d; j++)
                    if (Math.Abs(z + j) > 6 || At(x + i, z + j) != null) return false;
            var c = new Chunk { Id = Chunks.Count, T = t, X = x, Z = z, W = w, D = d };
            c.slotOrder = new int[w * d * 4];
            for (int i = 0; i < c.slotOrder.Length; i++) c.slotOrder[i] = i;
            for (int i = c.slotOrder.Length - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                int tmp = c.slotOrder[i]; c.slotOrder[i] = c.slotOrder[j]; c.slotOrder[j] = tmp;
            }
            Chunks.Add(c);
            for (int i = 0; i < w; i++)
                for (int j = 0; j < d; j++) CellChunk[Key(x + i, z + j)] = c.Id;
            return true;
        }

        /// <summary>Joins a piece to a random cell of its zone, inside the zone's column band.</summary>
        bool Attach(ChunkTemplate t, Zone zone, int minX, int maxX, bool preferFar)
        {
            var cells = new List<int[]>();
            foreach (var c in Chunks)
            {
                bool ok = zone == Zone.Land ? c.T.Zone == Zone.Land : (c.T.Zone == Zone.Air || (c.T.Zone == Zone.Gate && !preferFar));
                if (!ok) continue;
                for (int i = 0; i < c.W; i++)
                    for (int j = 0; j < c.D; j++) cells.Add(new[] { c.X + i, c.Z + j });
            }
            if (cells.Count == 0) return false;
            if (preferFar)
            {
                cells.Sort((a, b) => (b[0] * 3 + Math.Abs(b[1])).CompareTo(a[0] * 3 + Math.Abs(a[1])));
                cells.RemoveRange(Math.Max(1, cells.Count / 2), cells.Count - Math.Max(1, cells.Count / 2));
            }
            for (int tries = 0; tries < 80; tries++)
            {
                var from = cells[rng.Next(cells.Count)];
                int dir = rng.Next(4);
                bool rot = rng.Next(2) == 0;
                int w = rot ? t.D : t.W, d = rot ? t.W : t.D;
                // position the new piece so one of its cells sits next to the chosen cell
                int x = from[0] + DX[dir], z = from[1] + DZ[dir];
                if (DX[dir] < 0) x -= w - 1; else if (DX[dir] == 0) x -= rng.Next(w);
                if (DZ[dir] < 0) z -= d - 1; else if (DZ[dir] == 0) z -= rng.Next(d);
                if (x < minX || x + w - 1 > maxX) continue;
                if (Place(t, x, z, rot)) return true;
            }
            return false;
        }

        Spot AddSpot(Chunk c, string kind, string name, bool centre, float reach)
        {
            int cx, cz; float ox = 0, oz = 0;
            if (centre) { cx = c.X; cz = c.Z; }
            else
            {
                if (c.nextSlot >= c.slotOrder.Length) return null;
                int s = c.slotOrder[c.nextSlot++];
                int cell = s / 4, corner = s % 4;
                cx = c.X + cell % c.W; cz = c.Z + cell / c.W;
                ox = SlotX[corner]; oz = SlotZ[corner];
            }
            var sp = new Spot { Kind = kind, Name = name, X = Mid(cx) + ox, Z = Mid(cz) + oz, Reach = reach, Chunk = c.Id, CellX = cx, CellZ = cz };
            Spots.Add(sp);
            return sp;
        }

        bool PlaceSpots(List<string> landKinds, List<string> airKinds)
        {
            int gate = 0, counter = 0, lane = 0;
            foreach (var c in Chunks)
            {
                for (int k = 0; k < c.T.FixedCount; k++)
                {
                    if (c.T.Fixed == "checkin") AddSpot(c, "checkin", "체크인 " + (char)('A' + counter++), false, 2.6f).HasQueue = true;
                    else if (c.T.Fixed == "security")
                    {
                        // lanes line up along the east side of the security piece
                        int cz = c.Z + (k * c.D) / c.T.FixedCount;
                        float within = c.D == 1 ? (k == 0 ? -3f : 3f) : (k % 2 == 0 ? -3f : 3f);
                        Spots.Add(new Spot { Kind = "security", Name = "보안검색 " + (++lane), X = Mid(c.X) + 2.5f, Z = Mid(cz) + within, Reach = 2.6f, Chunk = c.Id, CellX = c.X, CellZ = cz, HasQueue = true });
                    }
                    else if (c.T.Fixed == "gate") { var g = AddSpot(c, "gate", "탑승구 A" + (gate + 1), false, 3f); g.Gate = gate++; }
                    else if (c.T.Fixed == "photo") AddSpot(c, "photo", "출발 전광판", true, 4.2f);
                }
            }
            return Assign(landKinds, Zone.Land) && Assign(airKinds, Zone.Air);
        }

        bool Assign(List<string> kinds, Zone zone)
        {
            var left = new Dictionary<int, int>();
            foreach (var c in Chunks)
                if (c.T.Bays > 0 && (zone == Zone.Land ? c.T.Zone == Zone.Land : c.T.Zone != Zone.Land && c.T.Zone != Zone.Security)) left[c.Id] = c.T.Bays;
            foreach (string kind in kinds)
            {
                int pick = -1;
                foreach (var kv in left) if (kv.Value > 0 && Chunks[kv.Key].T.Prefers == kind) { pick = kv.Key; break; }
                if (pick < 0)
                {
                    var open = new List<int>();
                    foreach (var kv in left) if (kv.Value > 0) open.Add(kv.Key);
                    if (open.Count == 0) return false;
                    open.Sort();
                    pick = open[rng.Next(open.Count)];
                }
                left[pick]--;
                if (AddSpot(Chunks[pick], kind, FacilityName(kind), false, 2.6f) == null) return false;
            }
            // bays nobody needs this round stay as closed shops
            foreach (var kv in left)
                for (int i = 0; i < kv.Value; i++) AddSpot(Chunks[kv.Key], "closed", "준비 중", false, 0f);
            return true;
        }

        /// <summary>Display name of a facility kind.</summary>
        public static string FacilityName(string kind)
        {
            switch (kind)
            {
                case "exch": return "환전소";
                case "sim": return "유심 창구";
                case "duty": return "면세품 인도장";
                case "gift": return "기념품점";
                case "water": return "편의점";
                case "charge": return "충전 자리";
                case "eat": return "식당";
                case "toilet": return "화장실";
                case "cafe": return "카페";
                default: return kind;
            }
        }

        /// <summary>May a traveller who has (or has not) passed security stand in this cell?</summary>
        public bool Allowed(int x, int z, bool pastSecurity)
        {
            var c = At(x, z);
            if (c == null) return false;
            if (c.T.Zone == Zone.Security) return true;
            return (c.T.Zone == Zone.Land) != pastSecurity;
        }

        /// <summary>
        /// Shortest walk between two cells for a traveller on one side of security.
        /// Returns the cells to step through (excluding the start), or null when unreachable.
        /// </summary>
        public List<int[]> Path(int fx, int fz, int tx, int tz, bool pastSecurity)
        {
            var prev = new Dictionary<int, int>();
            var queue = new Queue<int[]>();
            int start = Key(fx, fz), goal = Key(tx, tz);
            prev[start] = start;
            queue.Enqueue(new[] { fx, fz });
            while (queue.Count > 0)
            {
                var c = queue.Dequeue();
                if (c[0] == tx && c[1] == tz) break;
                for (int d = 0; d < 4; d++)
                {
                    int nx = c[0] + DX[d], nz = c[1] + DZ[d];
                    if (At(nx, nz) == null) continue;
                    int k = Key(nx, nz);
                    if (prev.ContainsKey(k) || !Linked(c[0], c[1], nx, nz) || !Allowed(nx, nz, pastSecurity)) continue;
                    prev[k] = Key(c[0], c[1]);
                    queue.Enqueue(new[] { nx, nz });
                }
            }
            if (!prev.ContainsKey(goal)) return null;
            var path = new List<int[]>();
            for (int k = goal; k != start; k = prev[k]) path.Add(new[] { k / Grid - Off, k % Grid - Off });
            path.Reverse();
            return path;
        }

        /// <summary>Step 5 of the design: no airport is handed out unless every place can be reached.</summary>
        bool Validate(List<string> landKinds, List<string> airKinds)
        {
            Spot sec = Spots.Find(s => s.Kind == "security");
            if (sec == null || Spots.FindAll(s => s.Kind == "gate").Count != 3) return false;
            if (!Spots.Exists(s => s.Kind == "checkin") || !Spots.Exists(s => s.Kind == "photo")) return false;
            foreach (string k in landKinds) if (!Spots.Exists(s => s.Kind == k)) return false;
            foreach (string k in airKinds) if (!Spots.Exists(s => s.Kind == k)) return false;
            LongestWalk = 0;
            float toSec = 0;
            foreach (var s in Spots)
            {
                if (s.Kind == "closed") continue;
                bool past = At(s.CellX, s.CellZ).T.Zone != Zone.Land && s.Kind != "security";
                var p = past ? Path(sec.CellX, sec.CellZ, s.CellX, s.CellZ, true) : Path(StartX, StartZ, s.CellX, s.CellZ, false);
                if (p == null) return false;
                if (s.Kind == "security") toSec = Math.Max(toSec, p.Count * Cell);
                if (s.Kind == "gate") LongestWalk = Math.Max(LongestWalk, p.Count * Cell);
            }
            LongestWalk += toSec;
            return LongestWalk < 190f;   // keep the worst-case dash to a gate inside the time limit
        }
    }
}
