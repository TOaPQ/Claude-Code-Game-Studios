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
        internal List<float[]> slots;   // x, z, yaw of each free place against a wall, in random order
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
        /// <summary>Which way the counter or shop faces, in degrees (Unity yaw). Its back is to a wall.</summary>
        public float Yaw;
    }

    /// <summary>
    /// Builds a random airport shaped like a real terminal, from west to east:
    /// a departures hall entered at its west end (check-in first), side rooms off the hall,
    /// one one-way security piece, an airside concourse lined with shops on both sides,
    /// and a gate hub at its far end with gates ahead and to both sides.
    /// Which pieces, their order, the hall and concourse lengths and which side each shop opens on
    /// are random; counters and shops always stand with their back to a wall.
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
        /// <summary>How far from a cell's centre a counter stands towards its wall, and how far apart two counters on one wall are.</summary>
        const float WallIn = 4.2f, WallSpread = 2.8f;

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

            // 1. departures hall along z = 0, entered from the west at the check-in hall
            var land = new List<ChunkTemplate> { pool[Zone.Land][rng.Next(2)], pool[Zone.Land][3] };
            FillPicks(land, pool[Zone.Land], 4 + rng.Next(2), landKinds.Count);
            var checkin = land.Find(t => t.Fixed == "checkin");
            land.Remove(checkin);
            Shuffle(land);
            var hallSide = new List<ChunkTemplate>();
            var hall = new List<ChunkTemplate> { checkin };
            foreach (var t in land)
            {
                // the hall itself is short (check-in, the departure board and maybe one more piece);
                // everything else opens off it to the north and south, so the hall reads wide, not as a tube
                if (t.Fixed == "photo" || (hall.Count < 3 && rng.Next(3) == 0)) hall.Add(t);
                else hallSide.Add(t);
            }
            int x = 0;
            foreach (var t in hall) { int len = Run(t, x, 0); if (len < 0) return false; x += len; }
            int hallEnd = x - 1;
            StartX = 0; StartZ = 0;
            foreach (var t in hallSide) if (!SideRoom(t, 0, hallEnd, 0)) return false;

            // 2. security: one piece across the east end of the hall
            SecX = hallEnd + 1;
            var sec = pool[Zone.Security][rng.Next(2)];
            int secZ = sec.D > 1 ? -rng.Next(2) : 0;
            if (!Place(sec, SecX, secZ, false)) return false;

            // 3. airside concourse along z = 0, shops opening onto it from both sides
            var air = new List<ChunkTemplate>();
            FillPicks(air, pool[Zone.Air], 6 + rng.Next(3), airKinds.Count);
            Shuffle(air);
            var spine = new List<ChunkTemplate>();
            var shops = new List<ChunkTemplate>();
            foreach (var t in air)
            {
                if (t.Bays > 0 && t.W * t.D == 1 && rng.Next(3) > 0) shops.Add(t);
                else spine.Add(t);
            }
            int spineCells = 0;
            foreach (var t in spine) spineCells += Math.Max(t.W, t.D);
            while (spineCells < 4 && shops.Count > 0) { spine.Add(shops[0]); shops.RemoveAt(0); spineCells++; }
            x = SecX + 1;
            foreach (var t in spine) { int len = Run(t, x, 0); if (len < 0) return false; x += len; }
            int spineEnd = x - 1;
            // the last stretch stays clear of shops: it is where the gate hub opens out
            foreach (var t in shops) if (!SideRoom(t, SecX + 1, spineEnd - 1, 0)) return false;

            // 4. gate hub at the far end: one gate straight ahead, one to each side
            var gates = new List<ChunkTemplate>(pool[Zone.Gate]);
            Shuffle(gates);
            if (Run(gates[0], spineEnd + 1, 0) < 0) return false;
            int top = 0, bottom = 0;
            while (At(spineEnd, top + 1) != null) top++;
            while (At(spineEnd, bottom - 1) != null) bottom--;
            if (!Place(gates[1], spineEnd, top + 1, gates[1].W > gates[1].D)) return false;           // reaches north
            int d2 = gates[2].W > gates[2].D ? gates[2].W : gates[2].D;
            if (!Place(gates[2], spineEnd, bottom - d2, gates[2].W > gates[2].D)) return false;      // reaches south

            return PlaceSpots(landKinds, airKinds);
        }

        /// <summary>
        /// Lays a piece along the run at column x, its long side along the run (a deep piece now and then
        /// widens the run to two cells). Returns how many columns it took, or -1.
        /// </summary>
        int Run(ChunkTemplate t, int x, int z)
        {
            bool rot = t.D > t.W;                      // long side along x
            if (Math.Max(t.W, t.D) > 1 && t.W != t.D && rng.Next(4) == 0) rot = !rot;   // sometimes a wide bay instead
            int w = rot ? t.D : t.W, d = rot ? t.W : t.D;
            int z0 = d > 1 ? z - rng.Next(d) : z;
            return Place(t, x, z0, rot) ? w : -1;
        }

        /// <summary>Opens a piece onto the run from the north or the south, somewhere between columns x0 and x1.</summary>
        bool SideRoom(ChunkTemplate t, int x0, int x1, int z)
        {
            if (x1 < x0) return false;
            for (int tries = 0; tries < 40; tries++)
            {
                int x = x0 + rng.Next(x1 - x0 + 1);
                int side = rng.Next(2) == 0 ? 1 : -1;
                int edge = z;
                while (At(x, edge + side) != null && Math.Abs(edge) < 6) edge += side;
                var near = At(x, edge);
                if (near == null || near.T.Zone == Zone.Security) continue;
                bool rot = t.D > t.W;                  // its long side along the run, one cell deep
                if (Place(t, x, side > 0 ? edge + 1 : edge - (rot ? t.W : t.D), rot)) return true;
            }
            return false;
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
            Chunks.Add(c);
            for (int i = 0; i < w; i++)
                for (int j = 0; j < d; j++) CellChunk[Key(x + i, z + j)] = c.Id;
            return true;
        }

        Spot AddSpot(Chunk c, string kind, string name, bool centre, float reach)
        {
            int cx, cz; float ox = 0, oz = 0, yaw = 0;
            if (centre) { cx = c.X; cz = c.Z; }
            else
            {
                if (c.slots == null) c.slots = WallSlots(c);
                if (c.nextSlot >= c.slots.Count) return null;
                var sl = c.slots[c.nextSlot++];
                cx = (int)sl[0]; cz = (int)sl[1]; ox = sl[2]; oz = sl[3]; yaw = sl[4];
            }
            var sp = new Spot { Kind = kind, Name = name, X = Mid(cx) + ox, Z = Mid(cz) + oz, Reach = reach, Chunk = c.Id, CellX = cx, CellZ = cz, Yaw = yaw };
            Spots.Add(sp);
            return sp;
        }

        /// <summary>
        /// Places against the walls of a piece: two per wall, never two in one corner, each facing into the room.
        /// Entries are cell x, cell z, offset x, offset z and yaw (the counter's back points at the wall).
        /// </summary>
        List<float[]> WallSlots(Chunk c)
        {
            var list = new List<float[]>();
            var corners = new HashSet<int>();
            var cells = new List<int[]>();
            for (int i = 0; i < c.W; i++) for (int j = 0; j < c.D; j++) cells.Add(new[] { c.X + i, c.Z + j });
            Shuffle(cells);
            var dirs = new List<int> { 0, 1, 2, 3 };
            foreach (var cell in cells)
            {
                Shuffle(dirs);
                foreach (int d in dirs)
                {
                    if (Linked(cell[0], cell[1], cell[0] + DX[d], cell[1] + DZ[d])) continue;
                    if (c.T.Zone == Zone.Security) continue;
                    for (int k = -1; k <= 1; k += 2)
                    {
                        float ox = DX[d] != 0 ? DX[d] * WallIn : k * WallSpread;
                        float oz = DZ[d] != 0 ? DZ[d] * WallIn : k * WallSpread;
                        int corner = Key(cell[0], cell[1]) * 4 + (ox > 0 ? 1 : 0) + (oz > 0 ? 2 : 0);
                        if (!corners.Add(corner)) continue;
                        // yaw that turns the model's +z (its back) towards this wall
                        float yaw = DX[d] > 0 ? 90f : DX[d] < 0 ? 270f : DZ[d] > 0 ? 0f : 180f;
                        list.Add(new float[] { cell[0], cell[1], ox, oz, yaw });
                    }
                }
            }
            // a piece open on every side: fall back to the middle of each cell, facing north
            foreach (var cell in cells) if (list.Count < 2) list.Add(new float[] { cell[0], cell[1], 0, 0, 0 });
            return list;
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
