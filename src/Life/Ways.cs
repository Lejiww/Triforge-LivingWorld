using Triforge.Api;

namespace LivingWorld.Life;

/// <summary>
/// The ways the living things take, by their feet (<see cref="Ground"/> knows the land by 16 x 16 places): in from
/// outside the screen, from one spot to another, out again away from what frightens them; round what blocks, in straight
/// lines wherever nothing is in between.
/// </summary>
internal static class Ways
{
    private static readonly Random s_rng = new();

    /// <summary>Open ground under and round what stands with its feet at (x, y).</summary>
    public static bool Stand(double x, double y) => Ground.Open((int)Math.Floor(x) - 8, (int)Math.Floor(y) - 15);

    /// <summary>Open ground all along a wider body (<paramref name="half"/>: half its width).</summary>
    public static bool Room(double x, double y, int half)
    {
        if (!Stand(x, y))
            return false;
        for (int d = 8; d < half; d += 8)
            if (!Stand(x - d, y) || !Stand(x + d, y))
                return false;
        return half <= 8 || Stand(x - half + 8, y) && Stand(x + half - 8, y);
    }

    public static bool Afloat(double x, double y) => Ground.Water((int)Math.Floor(x) - 8, (int)Math.Floor(y) - 15);

    /// <summary>A place on the screen, one at random among those where <paramref name="fits"/> says so, at least
    /// <paramref name="away"/> pixels from Link.</summary>
    public static bool Place(Func<double, double, bool> fits, int margin, int away, out double x, out double y)
    {
        var all = Places(fits, margin, away);
        if (all.Count == 0)
        {
            x = y = 0;
            return false;
        }
        (x, y) = all[s_rng.Next(all.Count)];
        return true;
    }

    private static List<(int X, int Y)> Places(Func<double, double, bool> fits, int margin, int away)
    {
        var v = Game.World.View;
        double lx = Game.Link.X + 8, ly = Game.Link.Y + 20;
        var all = new List<(int X, int Y)>();
        for (int yy = v.Y + margin; yy < v.Y + v.Height - margin / 2; yy += 8)
            for (int xx = v.X + margin; xx < v.X + v.Width - margin; xx += 8)
                if ((Math.Abs(xx - lx) >= away || Math.Abs(yy - ly) >= away * 0.8) && fits(xx, yy))
                    all.Add((xx, yy));
        return all;
    }

    /// <summary>Open ground on the screen for something that wide, that it can walk to from outside (or from behind a
    /// tree, <paramref name="cover"/>): a garden shut in by its hedges is none.</summary>
    public static bool Come(int half, int away, bool cover, out double x, out double y, out (double X, double Y) from, out List<(double X, double Y)> way, out bool hidden)
    {
        var all = Places((px, py) => Room(px, py, half), 32, away);
        for (int tries = 0; tries < 9 && all.Count > 0; tries++)
        {
            (x, y) = all[s_rng.Next(all.Count)];
            if (In(x, y, cover, out from, out way, out hidden))
                return true;
            // the places round one that cannot be reached cannot either, most often
            double nx = x, ny = y;
            all.RemoveAll(p => Math.Abs(p.X - nx) < 40 && Math.Abs(p.Y - ny) < 32);
        }
        (x, y, from, way, hidden) = (0, 0, default, null, false);
        return false;
    }

    /// <summary>Open ground on the screen for something that wide.</summary>
    public static bool Land(int half, int away, out double x, out double y) => Place((px, py) => Room(px, py, half), 32, away, out x, out y);

    /// <summary>The way from one place to another, on open ground (or on the water); null when none leads there.</summary>
    public static List<(double X, double Y)> Way(double ax, double ay, double bx, double by, bool water = false)
    {
        Func<double, double, bool> free = water ? Afloat : Stand;
        if (Clear(ax, ay, bx, by, free))
            return new() { (bx, by) };
        var tiles = Ground.Path((int)ax - 8, (int)ay - 15, (int)bx - 8, (int)by - 15, 2500, water);
        if (tiles == null)
            return null;
        // straight on to the furthest point of it nothing stands before, again and again
        var pts = tiles.Select(p => ((double)p.X + 8, (double)p.Y + 15)).ToList();
        pts[^1] = (bx, by);
        var way = new List<(double, double)>();
        double x = ax, y = ay;
        for (int i = 0; i < pts.Count;)
        {
            int far = i;
            for (int k = Math.Min(pts.Count - 1, i + 24); k > i; k--)
                if (Clear(x, y, pts[k].Item1, pts[k].Item2, free)) { far = k; break; }
            way.Add(pts[far]);
            (x, y) = pts[far];
            i = far + 1;
        }
        return way;
    }

    private static bool Clear(double ax, double ay, double bx, double by, Func<double, double, bool> free)
    {
        double d = Math.Sqrt((bx - ax) * (bx - ax) + (by - ay) * (by - ay));
        int n = Math.Max(1, (int)(d / 5));
        for (int i = 1; i <= n; i++)
            if (!free(ax + (bx - ax) * i / n, ay + (by - ay) * i / n))
                return false;
        return true;
    }

    /// <summary>Where something comes in from to reach (x, y): just outside the screen, else (<paramref name="cover"/>)
    /// from behind a tree; with the way there.</summary>
    public static bool In(double x, double y, bool cover, out (double X, double Y) from, out List<(double X, double Y)> way, out bool hidden)
    {
        int px = (int)x - 8, py = (int)y - 15;
        hidden = false;
        way = null;
        from = default;
        int fx, fy;
        if (cover && s_rng.Next(2) == 0 && Ground.FindCover(px, py, out fx, out fy)) hidden = true;
        else if (!Ground.FindOutside(px, py, out fx, out fy))
        {
            if (!cover || !Ground.FindCover(px, py, out fx, out fy)) return false;
            hidden = true;
        }
        from = (fx + 8, fy + 15);
        way = Way(from.X, from.Y, x, y);
        // (nothing wild walks in right past Link)
        return way != null && !Grazes(from, way, 40);
    }

    // the way passes that close to Link
    private static bool Grazes((double X, double Y) from, List<(double X, double Y)> way, double near)
    {
        double lx = Game.Link.X + 8, ly = Game.Link.Y + 20;
        var (ax, ay) = from;
        foreach (var (bx, by) in way)
        {
            double dx = bx - ax, dy = by - ay, d = dx * dx + dy * dy;
            double t = d == 0 ? 0 : Math.Clamp(((lx - ax) * dx + (ly - ay) * dy) / d, 0, 1);
            double ox = ax + dx * t - lx, oy = ay + dy * t - ly;
            if (ox * ox + oy * oy < near * near)
                return true;
            (ax, ay) = (bx, by);
        }
        return false;
    }

    /// <summary>The way out of the screen for something at (x, y), away from what frightens it at (fx, fy); null when it
    /// is shut in.</summary>
    public static List<(double X, double Y)> Out(double x, double y, double fx, double fy, bool water = false)
    {
        var v = Game.World.View;
        var found = new List<(double X, double Y, double D)>();
        int near = Screen.Pad + 16, far = Screen.Pad + 48;
        double ax = x - fx, ay = y - fy, al = Math.Max(1, Math.Sqrt(ax * ax + ay * ay));
        for (int yy = v.Y - far; yy <= v.Y + v.Height + far + 16; yy += 8)
            for (int xx = v.X - far; xx <= v.X + v.Width + far; xx += 8)
            {
                if (xx > v.X - near && xx < v.X + v.Width + near && yy > v.Y - near && yy < v.Y + v.Height + near + 16)
                    continue;
                if (!(water ? Afloat(xx, yy) : Stand(xx, yy)))
                    continue;
                double dx = xx - x, dy = yy - y, d = Math.Sqrt(dx * dx + dy * dy);
                double toward = (dx * ax + dy * ay) / (al * Math.Max(1, d));   // 1: straight away from it, -1: right at it
                found.Add((xx, yy, d * (1.6 - toward)));
            }
        foreach (var f in found.OrderBy(f => f.D).Where((f, i) => i % 3 == 0 && Ground.Linked((int)x - 8, (int)y - 15, (int)f.X - 8, (int)f.Y - 15, water)).Take(5))
            if (Way(x, y, f.X, f.Y, water) is { } way)
                return way;
        return null;
    }

    /// <summary>A point in the air just outside the screen, where a flier bound for (x, y) comes in.</summary>
    public static (double X, double Y) Sky(double x, double y, int reach = 16) => Ground.Entry(x, y, reach);
}
