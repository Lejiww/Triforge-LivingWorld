using Triforge.Api;

namespace LivingWorld.Life;

/// <summary>Where on the screen a little scene can be: open ground (no water, wall, bush or cliff), away from Link.</summary>
internal static class Ground
{
    private static readonly Random s_rng = new();

    /// <summary>
    /// The 16 x 16 at (x, y) is open ground, with room round it: every 8 x 8 tile under its body and the ring of tiles
    /// round them are ground Link walks on freely. (The ring keeps it off the walkable edges of what blocks: the rim
    /// round a tree's crown, the foot and the top of a cliff, where its picture would stand over the tree or the hill.)
    /// </summary>
    public static bool Open(int x, int y)
    {
        for (int ty = (y + 4 >> 3) - 1; ty <= (y + 15 >> 3) + 1; ty++)
            for (int tx = (x + 2 >> 3) - 1; tx <= (x + 13 >> 3) + 1; tx++)
                if (!Walkable(tx * 8 + 4, ty * 8 + 4))
                    return false;
        return true;
    }

    /// <summary>The 8 x 8 tile at (x, y) is ground Link walks on freely: the overworld's plain ground (0x00), tall grass
    /// (0x40), the grass and earth a shovel digs (0x48, 0x4a) - not a wall, a slope, a ledge, water, a bush, a rock.
    /// Past the area's edges (the next area, not loaded: unknown) it counts as open: what walks in comes from there,
    /// stopped by the area's own edge where that blocks; unknown inside the area (still loading) it blocks.</summary>
    public static bool Walkable(int x, int y) => Look(x >> 3, y >> 3) is kLand or kPast;

    // ---- the land round the screen, remembered: a way looked for asks the same tiles again and again. Read again a few
    // times a second (a bush cut, a rock lifted), and in a new area at once.

    private const byte kLand = 1, kWater = 2, kNo = 3, kPast = 4;
    private const int kSide = 256;   // (tiles of 8 pixels, going round: much more than a screen)
    private static readonly byte[] s_tiles = new byte[kSide * kSide];
    private static readonly int[] s_tileOf = new int[kSide * kSide];   // the reading it is of
    private static int s_reading = 1, s_age, s_frame = -1;
    private static AreaId? s_area;

    private static int At(int tx, int ty) => (ty & kSide - 1) * kSide + (tx & kSide - 1);

    private static void Fresh()
    {
        int f = Game.World.FrameCounter;
        if (f == s_frame)
            return;
        s_frame = f;
        if (++s_age < 12 && Game.World.Area == s_area)
            return;
        (s_age, s_area) = (0, Game.World.Area);
        s_reading++;
    }

    private static byte Look(int tx, int ty)
    {
        Fresh();
        int i = At(tx, ty);
        if (s_tileOf[i] == s_reading)
            return s_tiles[i];
        s_tileOf[i] = s_reading;
        int x = tx * 8 + 4, y = ty * 8 + 4;
        return s_tiles[i] = Game.World.Tiles.BehaviorAt(x, y) is { } b
            ? (int)b is 0x00 or 0x40 or 0x48 or 0x4a ? kLand : b == TileBehavior.DeepWater ? kWater : kNo
            // (past the area's edge, unknown: taken as open, to walkers and to swimmers)
            : Edge(x, y) ? kPast : kNo;
    }

    // just past the area's edges (a band of 64 pixels): the way in from the next area
    private static bool Edge(int x, int y)
    {
        if (Game.World.Area is not { } a || (int)a >= 0x80)
            return false;
        int ox = ((int)a & 7) * 512, oy = ((int)a >> 3 & 7) * 512, size = Large(a) ? 1024 : 512;
        bool inside = x >= ox && x < ox + size && y >= oy && y < oy + size;
        return !inside && x >= ox - 64 && x < ox + size + 64 && y >= oy - 64 && y < oy + size + 64;
    }

    // ---- which places hang together: every place of the grid the ways go by (one each 8 pixels), round the screen, with
    // the number of the open stretch it belongs to; one map for the land, one for the water

    private sealed class Stretches
    {
        public Func<int, int, bool> Open;
        private readonly int[] _of = new int[kSide * kSide], _todo = new int[kSide * kSide];
        private readonly HashSet<int> _outside = new();
        private int _reading, _x0, _y0, _x1, _y1;

        // (a reading old, or the screen moved on: made again)
        private void Make()
        {
            var v = Game.World.View;
            int past = Screen.Pad + 72, x0 = v.X - past >> 3, y0 = v.Y - past >> 3, x1 = v.X + v.Width + past >> 3, y1 = v.Y + v.Height + past >> 3;
            Fresh();
            if (_reading == s_reading && Math.Abs(x0 - _x0) <= 2 && Math.Abs(y0 - _y0) <= 2)
                return;
            (_reading, _x0, _y0, _x1, _y1) = (s_reading, x0, y0, x1, y1);
            Array.Clear(_of);
            _outside.Clear();
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                    _of[At(x, y)] = Open(x * 8 - 8, y * 8 - 12) ? -1 : 0;
            int n = 0;
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    if (_of[At(x, y)] != -1) continue;
                    int count = 0;
                    _of[At(x, y)] = ++n;
                    _todo[count++] = y - y0 << 10 | x - x0;
                    while (count > 0)
                    {
                        int c = _todo[--count], cx = (c & 1023) + x0, cy = (c >> 10) + y0;
                        if (cx * 8 + 8 < v.X - Screen.Pad || cx * 8 - 8 > v.X + v.Width + Screen.Pad || cy * 8 + 4 < v.Y - Screen.Pad || cy * 8 - 12 > v.Y + v.Height + Screen.Pad)
                            _outside.Add(n);
                        for (int d = 0; d < 4; d++)
                        {
                            int nx = cx + kDx[d], ny = cy + kDy[d];
                            if (nx < x0 || nx > x1 || ny < y0 || ny > y1 || _of[At(nx, ny)] != -1) continue;
                            _of[At(nx, ny)] = n;
                            _todo[count++] = ny - y0 << 10 | nx - x0;
                        }
                    }
                }
        }

        private int Number(int x, int y) => x < _x0 || x > _x1 || y < _y0 || y > _y1 ? 0 : _of[At(x, y)];

        /// <summary>A way may lead from one place to the other: the same stretch near both (no way can when false).</summary>
        public bool Linked(int ax, int ay, int bx, int by, int around)
        {
            Make();
            int sx = ax + 8 >> 3, sy = ay + 12 >> 3, gx = bx + 8 >> 3, gy = by + 12 >> 3;
            // (out of the map: not known here, the way itself will tell)
            if (sx < _x0 || sx > _x1 || sy < _y0 || sy > _y1 || gx < _x0 || gx > _x1 || gy < _y0 || gy > _y1)
                return true;
            if (Math.Abs(sx - gx) <= 1 && Math.Abs(sy - gy) <= 1)
                return true;
            for (int y = gy - 1; y <= gy + 1; y++)
                for (int x = gx - 1; x <= gx + 1; x++)
                    if (Number(x, y) is > 0 and var n)
                        for (int dy = -around; dy <= around; dy++)
                            for (int dx = -(around - Math.Abs(dy)); dx <= around - Math.Abs(dy); dx++)
                                if (Number(sx + dx, sy + dy) == n)
                                    return true;
            return false;
        }

        /// <summary>The open stretch at a place goes on past the screen's edge.</summary>
        public bool GoesOut(int ax, int ay)
        {
            Make();
            int sx = ax + 8 >> 3, sy = ay + 12 >> 3;
            for (int y = sy - 1; y <= sy + 1; y++)
                for (int x = sx - 1; x <= sx + 1; x++)
                    if (_outside.Contains(Number(x, y)))
                        return true;
            return false;
        }
    }

    private static readonly int[] kDx = { 1, -1, 0, 0 }, kDy = { 0, 0, 1, -1 };
    private static readonly Stretches s_land = new() { Open = Open }, s_sea = new() { Open = Water };

    /// <summary>A way may lead there (false: none does), told without looking for it.</summary>
    public static bool Linked(int ax, int ay, int bx, int by, bool water = false) => (water ? s_sea : s_land).Linked(ax, ay, bx, by, 5);

    /// <summary>What stands at (x, y) can walk out of the screen (and in, there).</summary>
    public static bool GoesOut(int x, int y) => s_land.GoesOut(x, y);

    /// <summary>A walk on open ground leads from (ax, ay) to (bx, by) (16 x 16 places): what comes from there gets
    /// there round what blocks.</summary>
    public static bool Reaches(int ax, int ay, int bx, int by) => Path(ax, ay, bx, by) != null;

    private static readonly int[] s_from = new int[kSide * kSide], s_seen = new int[kSide * kSide];
    private static readonly PriorityQueue<int, int> s_todo = new();
    private static int s_search;

    /// <summary>The way on open ground (or on the water) from (ax, ay) to (bx, by) (16 x 16 places, their top left), a
    /// point every 8 pixels or so, the last one (bx, by); null when there is none (not further than
    /// <paramref name="most"/> tiles looked at).</summary>
    public static List<(int X, int Y)> Path(int ax, int ay, int bx, int by, int most = 1500, bool water = false)
    {
        if (!Linked(ax, ay, bx, by, water))
            return null;
        // best first: the tiles nearest the goal looked at first (straight there in the open, round what blocks)
        int sx = ax + 8 >> 3, sy = ay + 12 >> 3, gx = (bx + 8 >> 3) - sx, gy = (by + 12 >> 3) - sy;
        const int half = kSide / 2 - 2;
        // (a tile: how far it is from the start, both ways, in one number)
        static int Key(int dx, int dy) => (dy + kSide / 2) * kSide + dx + kSide / 2;
        s_search++;
        s_todo.Clear();
        int start = Key(0, 0), count = 1;
        s_seen[start] = s_search;
        s_todo.Enqueue(start, 0);
        while (s_todo.Count > 0 && count < most)
        {
            int c = s_todo.Dequeue(), cx = c % kSide - kSide / 2, cy = c / kSide - kSide / 2;
            if (Math.Abs(cx - gx) <= 1 && Math.Abs(cy - gy) <= 1)
            {
                var way = new List<(int X, int Y)> { (bx, by) };
                for (int p = c; p != start; p = s_from[p])
                    way.Add(((p % kSide - kSide / 2 + sx) * 8 - 8, (p / kSide - kSide / 2 + sy) * 8 - 12));
                way.Reverse();
                return way;
            }
            for (int d = 0; d < 4; d++)
            {
                int nx = cx + kDx[d], ny = cy + kDy[d];
                if (Math.Abs(nx) > half || Math.Abs(ny) > half) continue;
                int n = Key(nx, ny), x = (nx + sx) * 8 - 8, y = (ny + sy) * 8 - 12;
                if (s_seen[n] == s_search) continue;
                if (water ? !Water(x, y) : !Open(x, y)
                    // its first steps out of cover (from behind a tree's crown): on walkable ground, close to what blocks
                    && !(Math.Abs(nx) + Math.Abs(ny) <= 4 && Loose(x, y)))
                    continue;
                s_seen[n] = s_search;
                s_from[n] = c;
                count++;
                s_todo.Enqueue(n, Math.Abs(nx - gx) + Math.Abs(ny - gy));
            }
        }
        return null;
    }

    /// <summary>The 16 x 16 at (x, y) stands on walkable ground, however close to what blocks.</summary>
    public static bool Loose(int x, int y)
    {
        for (int ty = y + 4 >> 3; ty <= y + 15 >> 3; ty++)
            for (int tx = x + 2 >> 3; tx <= x + 13 >> 3; tx++)
                if (!Walkable(tx * 8 + 4, ty * 8 + 4))
                    return false;
        return true;
    }

    /// <summary>The 16 x 16 at (x, y) floats on deep water, with water all round it (a swimmer's place).</summary>
    public static bool Water(int x, int y)
    {
        for (int ty = (y + 4 >> 3) - 1; ty <= (y + 15 >> 3) + 1; ty++)
            for (int tx = (x + 2 >> 3) - 1; tx <= (x + 13 >> 3) + 1; tx++)
                if (Look(tx, ty) is not (kWater or kPast))
                    return false;
        return true;
    }

    // The land's tiles one walks on and that are drawn over who stands there (a tree's crown, an arch), by which of
    // their quarters are (1 top left, 2 top right, 4 bottom left, 8 bottom right): numbers of the land's 16 x 16 tiles.
    private static readonly Dictionary<int, string> kOver = new()
    {
        [1] = "27 77 256 3a3 447 44a 5d6 5e6 7d4 803 81b 9a6 a62 ad7 c9d d0f",
        [2] = "5a 75 255 3a2 3de 41d 446 5d5 5e1 7b4 7e5 a60 cc1",
        [3] = "23 26 45 62 78 7e af b1 b6 e9-eb 242-243 366-367 386 3f7-3fb 439 55a-55c 5ac-5b0 5cb-5ce 5e2-5e5 "
            + "5ed-5ee 5f8 608 644-646 66d 675 67b-67c 736-73b 782 7dc 810 81c 824 841 844 955 9af-9b0 9cf 9e4 "
            + "a0a-a0b a61 a78-a7a ae2 cdc ce9 d22 dc1-dc3 e24",
        [4] = "22 38 53 79 94 a2 cb 32c 353 3b4 448 5e0 62a 647 664 7b9 7bf 7ce 7d9 7e1 7f2 81d 831 8dc 934 a52 a57 "
            + "ab1 adb c77 caf",
        [5] = "29 2c 7b-7c 89 b0 369 36f 3b2 3b6 437 630 64c 651 6bc 81f-820 82b 843 8ea 951 9c3 9e5 9e7 a5a a5e "
            + "a6b ab6 ac4 ad8 ae8 ca9 cce d26",
        [6] = "ae 365 840",
        [7] = "5d4 c9c",
        [8] = "10 17 46 b5 de 32b 340 34e 3b3 449 5db 625 643 658 663 7a4 7ab 7cc 7d7 7e2 7f1 8db 937 954 962 a50 "
            + "a55 add c76 cc8",
        [9] = "7f 368 825",
        [10] = "54 60 76 a8 b9 be 36c 372 3b5 3b9 41a 62b 648 64d 6bd 81a 83d 8e9 957 959 9c2 9ce 9d1 a58 a5c a69 "
            + "abc ac3 ad9 ae0 ae7 c84 c86 d0d",
        [11] = "5d3 ac0 cc2",
        [12] = "51 3a9-3ac 626-629 a51 a56 afb cdd ce3 ce7 cf7-cf8",
        [13] = "c79",
        [14] = "c78",
        [15] = "49 56 3ae-3b1 436 5dc-5df 601 604 62c-62f 72f 7cd 7d8 9aa-9ab a59 a5d a6a a6e a71-a72 a75-a76 "
            + "abe-abf ae3-ae5 c8e c94 ca2 cc4 cd5 cef cf6 cf9 d0e d17 ea4-ea7",
    };

    private static Dictionary<int, int> s_over;

    /// <summary>What stands at (x, y) is behind the land's own picture there: under a crown's leaves.</summary>
    public static bool Hides(int x, int y)
    {
        if (s_over == null)
        {
            s_over = new();
            foreach (var (quarters, tiles) in kOver)
                foreach (string run in tiles.Split(' '))
                {
                    var ends = run.Split('-').Select(e => Convert.ToInt32(e, 16)).ToArray();
                    for (int t = ends[0]; t <= ends[^1]; t++) s_over[t] = quarters;
                }
        }
        if (!Walkable(x, y))
            return false;
        int i = At(x >> 3, y >> 3);
        if (s_hiddenOf[i] != s_reading)
            (s_hiddenOf[i], s_hidden[i]) = (s_reading, Under(x, y));
        return s_hidden[i];
    }

    private static readonly int[] s_hiddenOf = new int[kSide * kSide];
    private static readonly bool[] s_hidden = new bool[kSide * kSide];

    private static bool Under(int x, int y) =>
        s_over.TryGetValue(Tile(x, y), out int q) && (q >> ((x >> 3 & 1) + (y >> 3 & 1) * 2) & 1) != 0;

    // ---- the area's 16 x 16 tiles as they are now, copied once a reading

    private static int[,] s_map;
    private static int s_mapOf;
    private static readonly Dictionary<AreaId, bool> s_large = new();

    /// <summary>The area is four screens large.</summary>
    public static bool Large(AreaId a)
    {
        if (!s_large.TryGetValue(a, out bool large))
            s_large[a] = large = Game.World.Areas[a].IsLarge;
        return large;
    }

    /// <summary>The number of the land's 16 x 16 tile at (x, y), as it is now; -1 out of the area, or in a mod's world.</summary>
    public static int Tile(int x, int y)
    {
        Fresh();
        if (s_mapOf != s_reading)
            (s_mapOf, s_map) = (s_reading, s_area is { } here && (int)here < 0x80 && Game.World.ModWorld == null ? Game.World.Overworld.Snapshot() : null);
        if (s_map == null)
            return -1;
        int tx = x - ((int)s_area.Value & 7) * 512 >> 4, ty = y - ((int)s_area.Value >> 3 & 7) * 512 >> 4, size = Large(s_area.Value) ? 64 : 32;
        return tx >= 0 && ty >= 0 && tx < size && ty < size ? s_map[ty, tx] : -1;
    }

    /// <summary>
    /// A place under cover near (tx, ty) for an animal to come out of, when none can walk in from outside the screen
    /// (a small area all on the screen, closed by woods and cliffs): walkable ground behind a tree's crown, whose leaves
    /// are drawn over it, from where a way leads to (tx, ty). The nearest such place; none where nothing hides.
    /// </summary>
    public static bool FindCover(int tx, int ty, out int x, out int y)
    {
        var v = Game.World.View;
        var found = new List<(int X, int Y, double D)>();
        for (int yy = (v.Y & ~7) - 16; yy < v.Y + v.Height; yy += 8)
            for (int xx = (v.X & ~7) - 16; xx < v.X + v.Width; xx += 8)
                if ((Math.Abs(xx - Game.Link.X) >= 88 || Math.Abs(yy - Game.Link.Y) >= 72)
                    && Hides(xx + 4, yy + 4) && Hides(xx + 12, yy + 4) && Hides(xx + 4, yy + 12) && Hides(xx + 12, yy + 12))
                    found.Add((xx, yy, Math.Abs(xx - tx) + Math.Abs(yy - ty)));
        foreach (var f in found.Where(f => f.D > 40).OrderBy(f => f.D).Where(f => Linked(f.X, f.Y, tx, ty)).Take(4))
            if (Reaches(f.X, f.Y, tx, ty))
            {
                (x, y) = (f.X, f.Y);
                return true;
            }
        (x, y) = (0, 0);
        return false;
    }

    /// <summary>A place of open ground just outside the screen (16 to 64 pixels past its edge), the nearest one to
    /// (<paramref name="tx"/>, <paramref name="ty"/>) found: where an animal comes from to reach it.</summary>
    public static bool FindOutside(int tx, int ty, out int x, out int y)
    {
        (x, y) = (0, 0);
        if (!GoesOut(tx, ty))
            return false;
        // every place of the band round the screen (8 pixels apart), the open ones
        var v = Game.World.View;
        var found = new List<(int X, int Y, double D)>();
        int near = Screen.Pad + 8, far = Screen.Pad + 48;
        for (int yy = (v.Y - far - 16) & ~7; yy <= v.Y + v.Height + far; yy += 8)
            for (int xx = (v.X - far - 16) & ~7; xx <= v.X + v.Width + far; xx += 8)
            {
                bool outside = xx + 16 < v.X - near + 8 || xx > v.X + v.Width + near - 8 || yy + 16 < v.Y - near + 8 || yy > v.Y + v.Height + near - 8;
                if (outside && Open(xx, yy))
                    found.Add((xx, yy, Math.Abs(xx - tx) + Math.Abs(yy - ty) + s_rng.Next(80)));
            }
        // one of the nearest from where a walk leads there (not over a cliff, a wall, a river)
        foreach (var f in found.OrderBy(f => f.D).Where(f => Linked(f.X, f.Y, tx, ty)).Take(4))
            if (Reaches(f.X, f.Y, tx, ty))
            {
                (x, y) = (f.X, f.Y);
                return true;
            }
        (x, y) = (0, 0);
        return false;
    }

    /// <summary>A point in the air just outside the screen, on a side near (<paramref name="tx"/>, <paramref name="ty"/>):
    /// where a flier comes in from.</summary>
    public static (double X, double Y) Entry(double tx, double ty, int reach = 32)
    {
        // (reach: how far it shows round its centre - its light -, kept past the edge with the screen's pad)
        var v = Game.World.View;
        double left = tx - v.X, right = v.X + v.Width - tx;
        int out_ = reach + Screen.Pad + s_rng.Next(24);
        return s_rng.Next(3) switch
        {
            0 or 1 => left <= right ? (v.X - out_, ty + s_rng.Next(-40, 41)) : (v.X + v.Width + out_, ty + s_rng.Next(-40, 41)),
            _ => (tx + s_rng.Next(-60, 61), v.Y - out_),
        };
    }

    /// <summary>A place of open ground on the screen, at least <paramref name="awayFromLink"/> pixels from Link.</summary>
    public static bool Find(int margin, int awayFromLink, out int x, out int y)
    {
        // every place on the screen looked at (8 pixels apart), one of the open ones at random
        var v = Game.World.View;
        int lx = Game.Link.X, ly = Game.Link.Y + 8;
        var all = new List<(int, int)>();
        for (int yy = (v.Y + margin) & ~7; yy < v.Y + v.Height - margin; yy += 8)
            for (int xx = (v.X + margin) & ~7; xx < v.X + v.Width - margin; xx += 8)
                if (!(Math.Abs(xx - lx) < awayFromLink && Math.Abs(yy - ly) < awayFromLink) && Open(xx, yy))
                    all.Add((xx, yy));
        if (all.Count == 0)
        {
            x = y = 0;
            return false;
        }
        (x, y) = all[s_rng.Next(all.Count)];
        return true;
    }
}
