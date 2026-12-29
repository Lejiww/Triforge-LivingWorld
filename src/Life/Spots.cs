using Triforge.Api;

namespace LivingWorld.Life;

/// <summary>Places on the screen of one kind (deep water, tall grass, flowers, the bank, a tree's crown or its trunk, a
/// roof's chimney, a doorstep...) for the moments that play in a spot.</summary>
internal static class Spots
{
    private static readonly Random s_rng = new();

    private static int At(int x, int y) => Game.World.Tiles.BehaviorAt(x, y) is { } b ? (int)b : -1;
    public static bool DeepWater(int x, int y) => Game.World.Tiles.BehaviorAt(x, y) == TileBehavior.DeepWater;
    public static bool Shallow(int x, int y) => Game.World.Tiles.BehaviorAt(x, y) == TileBehavior.ShallowWater;
    public static bool Wet(int x, int y) => DeepWater(x, y) || Shallow(x, y);
    public static bool Grass(int x, int y) => At(x, y) is 0x40 or 0x48;
    /// <summary>Tall grass still standing.</summary>
    public static bool Tall(int x, int y) => At(x, y) == 0x40;
    public static bool Bush(int x, int y) => At(x, y) is 0x50 or 0x51;
    public static bool Rock(int x, int y) => At(x, y) is >= 0x52 and <= 0x57 and not 0x54;
    private static bool Blocks(int x, int y) => At(x, y) is >= 0x01 and <= 0x03;
    /// <summary>Walkable ground right under a tree's crown (or the foot of what blocks).</summary>
    public static bool UnderCrown(int x, int y) => Ground.Walkable(x, y) && Blocks(x, y - 8);

    /// <summary>A place of that kind on the screen (an 8 x 8 tile's top left, with the next one right of it of the same
    /// kind), <paramref name="margin"/> inside its edges, at random among all.</summary>
    public static bool Find(Func<int, int, bool> kind, int margin, out int x, out int y)
    {
        var all = All(kind, margin);
        if (all.Count == 0) { x = y = 0; return false; }
        (x, y) = all[s_rng.Next(all.Count)];
        return true;
    }

    public static List<(int X, int Y)> All(Func<int, int, bool> kind, int margin)
    {
        var v = Game.World.View;
        var all = new List<(int, int)>();
        for (int yy = (v.Y + margin) & ~7; yy < v.Y + v.Height - margin; yy += 8)
            for (int xx = (v.X + margin) & ~7; xx < v.X + v.Width - margin; xx += 8)
                if (kind(xx + 4, yy + 4) && kind(xx + 12, yy + 4))
                    all.Add((xx, yy));
        return all;
    }

    // ------------------------------------------------------------------ what the land's pictures show

    // what a map16 tile looks like, from its pixels: the share of each sort of color
    private readonly record struct Look(double Green, double Petals, double Bark, double Dark, uint Mean);
    private static readonly Dictionary<(int, int), Look> s_looks = new();

    private static Look LookOf(int area, int tile)
    {
        if (s_looks.TryGetValue((area, tile), out var known))
            return known;
        int green = 0, petals = 0, bark = 0, dark = 0;
        long sr = 0, sg = 0, sb = 0;
        var px = Game.Graphics.TilePixels((AreaId)area, tile, false);
        foreach (uint c in px)
        {
            int r = (int)(c & 0xff), g = (int)(c >> 8 & 0xff), b = (int)(c >> 16 & 0xff), max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b));
            (sr, sg, sb) = (sr + r, sg + g, sb + b);
            if (max < 60) dark++;
            if (g > r + 16 && g > b + 16) green++;
            else if (max > 190 && (max - min > 90 && g < max || min > 200)) petals++;   // red, pink, yellow, blue... or white
            else if (r > g && g > b && r is > 60 and < 190 && r - b > 30) bark++;
        }
        double n = px.Length;
        if (s_looks.Count > 4000) s_looks.Clear();
        return s_looks[(area, tile)] = new Look(green / n, petals / n, bark / n, dark / n, Art.Rgb((int)(sr / n), (int)(sg / n), (int)(sb / n)));
    }

    // every 16 x 16 tile of the land on the screen, with its look
    private static IEnumerable<(int X, int Y, Look Look)> Tiles(int margin)
    {
        if (Game.World.Area is not { } here || (int)here >= 0x80 || Game.World.ModWorld != null)
            yield break;
        var tiles = Game.World.Overworld.Snapshot();
        int ox = ((int)here & 7) * 512, oy = ((int)here >> 3 & 7) * 512;
        var v = Game.World.View;
        for (int y = (v.Y + margin) & ~15; y < v.Y + v.Height - margin; y += 16)
            for (int x = (v.X + margin) & ~15; x < v.X + v.Width - margin; x += 16)
            {
                int tx = (x - ox) / 16, ty = (y - oy) / 16;
                if (x >= ox && y >= oy && ty < tiles.GetLength(0) && tx < tiles.GetLength(1))
                    yield return (x, y, LookOf((int)here, tiles[ty, tx]));
            }
    }

    /// <summary>The flowers on the screen (the middle of each patch): small spots of bright color on the green ground.</summary>
    public static List<(double X, double Y)> Flowers(int margin = 8) =>
        Tiles(margin).Where(t => t.Look.Green > 0.4 && t.Look.Petals is > 0.04 and < 0.45 && Ground.Walkable(t.X + 8, t.Y + 8))
            .Select(t => (t.X + 8.0, t.Y + 9.0)).ToList();

    /// <summary>Flowers, else tufts of the ground here and there: where butterflies and bees settle, within
    /// <paramref name="reach"/> pixels of one another.</summary>
    public static List<(double X, double Y)> Blooms(int reach = 90, Func<double, double, bool> or = null)
    {
        var all = Flowers();
        if (all.Count < 3)
        {
            or ??= Ways.Stand;
            var v = Game.World.View;
            for (int tries = 0; tries < 160 && all.Count < 24; tries++)
            {
                double x = v.X + 24 + s_rng.Next(Math.Max(1, v.Width - 48)), y = v.Y + 24 + s_rng.Next(Math.Max(1, v.Height - 40));
                if (or(x, y)) all.Add((x, y));
            }
        }
        if (all.Count == 0)
            return all;
        var c = all[s_rng.Next(all.Count)];
        return all.Where(p => Math.Abs(p.X - c.X) < reach && Math.Abs(p.Y - c.Y) < reach * 0.7).ToList();
    }

    /// <summary>The water's own color where it is deepest on the screen.</summary>
    public static uint WaterColor()
    {
        foreach (var t in Tiles(0))
            if (DeepWater(t.X + 4, t.Y + 4) && DeepWater(t.X + 12, t.Y + 12) && !Blocks(t.X + 4, t.Y - 4))
                return t.Look.Mean;
        return Art.Rgb(56, 112, 200);
    }

    /// <summary>Open ground with water near it (up to 32 pixels away): a place at random, with the way to its water.</summary>
    public static bool Bank(int away, out double x, out double y, out int dx, out int dy)
    {
        var v = Game.World.View;
        var all = new List<(double, double, int, int)>();
        for (int yy = v.Y + 32; yy < v.Y + v.Height - 16; yy += 8)
            for (int xx = v.X + 24; xx < v.X + v.Width - 24; xx += 8)
            {
                if (!Ways.Stand(xx, yy) || Math.Abs(xx - Game.Link.X - 8) < away && Math.Abs(yy - Game.Link.Y - 20) < away)
                    continue;
                foreach (var (ox, oy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                    if (Enumerable.Range(1, 4).Any(d => DeepWater(xx + ox * (8 * d + 4), yy - 3 + oy * (8 * d + 4))))
                    {
                        all.Add((xx, yy, ox, oy));
                        break;
                    }
            }
        if (all.Count == 0)
        {
            (x, y, dx, dy) = (0, 0, 0, 0);
            return false;
        }
        (x, y, dx, dy) = all[s_rng.Next(all.Count)];
        return true;
    }

    /// <summary>A place on the rocks at the foot of a cliff, right above deep water, with room to go sideways.</summary>
    public static bool Rocks(int away, out double x, out double y)
    {
        var v = Game.World.View;
        var all = new List<(int, int)>();
        for (int yy = (v.Y + 40) / 8 * 8; yy < v.Y + v.Height - 16; yy += 8)
            for (int xx = v.X + 24; xx < v.X + v.Width - 24; xx += 8)
                if ((Math.Abs(xx - Game.Link.X - 8) >= away || Math.Abs(yy - Game.Link.Y - 20) >= away) && OnRocks(xx - 12, xx + 12, yy - 2))
                    all.Add((xx, yy - 2));
        (x, y) = all.Count == 0 ? (0, 0) : all[s_rng.Next(all.Count)];
        return all.Count > 0;
    }

    /// <summary>All along from one x to the other, rock under what stands at y and the deep water right below.</summary>
    public static bool OnRocks(double from, double to, double y)
    {
        for (double x = Math.Min(from, to) - 4; x <= Math.Max(from, to) + 4; x += 4)
            if (Wet((int)x, (int)y) || Ground.Walkable((int)x, (int)y) || !DeepWater((int)x, (int)y + 8))
                return false;
        return true;
    }

    /// <summary>The nearest deep water from (x, y) that way, a little out from the bank.</summary>
    public static bool Off(double x, double y, int dx, int dy, out double wx, out double wy)
    {
        for (int d = 8; d < 60; d += 4)
            if (Ways.Afloat(x + dx * d, y + dy * d))
            {
                (wx, wy) = (x + dx * d, y + dy * d);
                return true;
            }
        (wx, wy) = (x + dx * 24, y + dy * 24);
        return DeepWater((int)wx, (int)wy - 4);
    }

    /// <summary>The top of a tree or a tall bush where a bird can sit: leaves all round.</summary>
    public static bool Crown(int away, out double x, out double y)
    {
        var all = Tiles(24).Where(t => t.Look.Green > 0.55 && Blocks(t.X + 4, t.Y + 4) && Blocks(t.X + 12, t.Y + 12) && Blocks(t.X + 8, t.Y + 20)
                                       && (Math.Abs(t.X - Game.Link.X) > away || Math.Abs(t.Y - Game.Link.Y) > away)).ToList();
        if (all.Count == 0)
        {
            x = y = 0;
            return false;
        }
        var p = all[s_rng.Next(all.Count)];
        (x, y) = (p.X + 8, p.Y + 10);
        return true;
    }

    /// <summary>A tree's trunk: bark that blocks, with open ground at its foot; its side at (x, y), <paramref name="right"/>:
    /// the trunk is on the right of it.</summary>
    public static bool Trunk(out double x, out double y, out bool right)
    {
        var all = new List<(double, double, bool)>();
        foreach (var t in Tiles(24))
        {
            if (t.Look.Bark < 0.3 || t.Look.Dark > 0.5 || !Blocks(t.X + 8, t.Y + 8) || !Ground.Walkable(t.X + 8, t.Y + 22) || !Blocks(t.X + 8, t.Y - 8))
                continue;
            all.Add((t.X + 2, t.Y + 13, true));
            all.Add((t.X + 14, t.Y + 13, false));
        }
        if (all.Count == 0)
        {
            (x, y, right) = (0, 0, false);
            return false;
        }
        (x, y, right) = all[s_rng.Next(all.Count)];
        return true;
    }
}
