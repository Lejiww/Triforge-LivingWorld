using System.Collections;
using Triforge.Api;

namespace LivingWorld.Life;

// Those of the water: on it, under it, on its banks.
internal static partial class Lives
{
    // in along the water from past the screen's edge to (x, y); false: a pond shut in on all sides
    private static bool Upstream(double x, double y, out (double X, double Y) from, out List<(double X, double Y)> way)
    {
        var v = Game.World.View;
        way = Ways.Out(x, y, v.X + R(0, v.Width), v.Y + R(0, v.Height), water: true);
        from = default;
        if (way == null)
            return false;
        way.Reverse();
        from = way[0];
        way.RemoveAt(0);
        way.Add((x, y));
        return true;
    }

    private static bool Pool(int half, int away, out double x, out double y) =>
        Ways.Place((px, py) => Ways.Afloat(px, py) && (half <= 8 || Ways.Afloat(px - half + 8, py) && Ways.Afloat(px + half - 8, py)), 36, away, out x, out y);

    // ------------------------------------------------------------------ ducks, swans and their young

    /// <summary>Ducks on the water: they paddle, dabble tail up, preen; those of a shut pond come down on it from the sky.
    /// Link too near, they are off across the water, then up.</summary>
    public static bool Ducks(Stage s)
    {
        s.WaterColor = Spots.WaterColor();
        if (!Pool(16, 48, out double cx, out double cy))
            return false;
        int n = RI(1, 3);
        for (int i = 0; i < n; i++)
        {
            double x = cx + (i == 0 ? 0 : R(-34, 34)), y = cy + (i == 0 ? 0 : R(-16, 16));
            if (!Ways.Afloat(x, y)) (x, y) = (cx, cy);
            string kind = i % 2 == 0 ? "drake" : "duck";
            bool swims = Rng.Next(3) > 0 && Upstream(x, y, out var from, out var way);
            if (!swims) (from, way) = (Ways.Sky(x, y, 30), null);
            else (from, way) = UpstreamAgain(x, y);
            var a = s.Add(kind, from.X, way == null ? y : from.Y);
            if (a.Sheet == null) return false;
            (a.Shy, a.Floats) = (38, way != null);
            a.Lives(Duck(a, way, x, y, i * 50, s.All.Count > 1 ? s.All[0] : null));
        }
        return s.All.Count > 0;
    }

    private static ((double X, double Y), List<(double X, double Y)>) UpstreamAgain(double x, double y) =>
        Upstream(x, y, out var from, out var way) ? (from, way) : (Ways.Sky(x, y, 30), null);

    private static IEnumerator Duck(Actor a, List<(double X, double Y)> way, double hx, double hy, int wait, Actor mate)
    {
        var s = a.Stage;
        bool drake = a.Sheet.Has("dabble");
        a.Set("swim");
        if (way == null)
        {
            a.Shown = 0;
            yield return a.Hold(wait, calm: true);
            a.Shown = 1;
            yield return a.FlyDown(hx, hy, (int)Math.Max(120, Math.Abs(hx - a.X) / 1.7), 70, "fly", 4, null, 1);
            // it lands on its breast, a furrow behind it
            a.Floats = true;
            a.Set("swim");
            s.Splash(a.X, a.Y, 0.3f);
            for (double v = 0.9; v > 0.05; v *= 0.94)
            {
                double nx = a.X + (a.Right ? v : -v);
                if (Ways.Afloat(nx, a.Y)) a.X = nx;
                if (a.T % 9 == 0) s.Ring(a.X, a.Y);
                yield return null;
            }
        }
        else
        {
            yield return a.Hold(wait, calm: true);
            yield return a.Go(way, 0.32, "swim", 20);
        }
        while (!a.Scared && !s.Over)
        {
            double r = Rng.NextDouble();
            if (r < 0.34 && drake)
            {
                yield return a.Do("dabble", 100, 190);
                s.Ring(a.X, a.Y);
                yield return a.Do("shake", 26, 40);
            }
            else if (r < 0.34) yield return a.Do("preen", 100, 180);
            else if (r < 0.5)
            {
                if (!drake) Sounds.At("duck", a.X, a.Y, 0.35f);
                yield return a.Do(drake ? "swim" : "look", 60, 140);
            }
            else
            {
                double nx = (mate != null && !mate.Gone ? mate.X : hx) + R(-36, 36), ny = (mate != null && !mate.Gone ? mate.Y : hy) + R(-18, 18);
                if (Ways.Afloat(nx, ny) && Ways.Way(a.X, a.Y, nx, ny, water: true) is { } w) yield return a.Go(w, 0.26, "swim", 22);
            }
            yield return a.Do("swim", 20, 60);
        }
        bool flees = a.Scared;
        s.Alarm |= flees;
        var (dx, dy) = a.Danger;
        if (!flees && Ways.Out(a.X, a.Y, dx, dy, water: true) is { } off)
        {
            yield return a.Go(off, 0.34, "swim", 18, calm: true);
            yield break;
        }
        // running on the water, wings beating, then up
        a.Right = a.X > dx;
        a.Set("fly", 3);
        if (flees)
        {
            Sounds.At("wings", a.X, a.Y, 0.6f);
            if (!drake) Sounds.At("duck", a.X, a.Y, 0.5f);
        }
        for (int i = 0; i < 26; i++)
        {
            double nx = a.X + (a.Right ? 1 : -1) * (0.5 + i * 0.05);
            if (Ways.Afloat(nx, a.Y) || i > 12) a.X = nx;
            if (i % 6 == 0 && Spots.Wet((int)a.X, (int)a.Y - 2)) s.Ring(a.X, a.Y);
            yield return null;
        }
        a.Floats = false;
        a.Shadow = 11;
        yield return a.FlyOff("fly", 4, 0.8, 2.2, 1, 999);
    }

    /// <summary>A mother and her young in a line behind her; one lags, hurries, dabbles in its turn.</summary>
    public static bool Family(Stage s, string mother, string child, int least, int most, double pace, int gap, string[] acts)
    {
        s.WaterColor = Spots.WaterColor();
        if (!Pool(16, 48, out double cx, out double cy) || !Upstream(cx, cy, out var from, out var way))
            return false;
        var m = s.Add(mother, from.X, from.Y);
        if (m.Sheet == null) return false;
        (m.Shy, m.Floats, m.Right) = (34, true, cx > from.X);
        m.Lives(Lead(m, way, cx, cy, pace, acts));
        var trail = new List<(double X, double Y)>();
        for (int i = RI(least, most), k = 1; i > 0; i--, k++)
        {
            var c = s.Add(child, from.X, from.Y);
            c.Floats = true;
            c.Lives(After(c, m, trail, k, gap));
        }
        return true;

        static IEnumerator Lead(Actor a, List<(double X, double Y)> way, double hx, double hy, double pace, string[] acts)
        {
            yield return a.Go(way, pace, "swim", 22);
            while (!a.Scared && !a.Stage.Over)
            {
                yield return a.Do(Pick(acts), 90, 180);
                if (!a.Scared) yield return a.Do("swim", 20, 40);
                for (int i = 0; i < 8; i++)
                {
                    double nx = hx + R(-60, 60), ny = hy + R(-30, 30);
                    if (Math.Abs(nx - a.X) > 24 && Ways.Afloat(nx, ny) && Ways.Way(a.X, a.Y, nx, ny, water: true) is { } w) { yield return a.Go(w, pace, "swim", 22); break; }
                }
            }
            bool flees = a.Scared;
            yield return Leave(a, w => a.Go(w, flees ? pace * 2.2 : pace, "swim", flees ? 10 : 22, calm: true), water: true);
        }

        // in the mother's wake
        static IEnumerator After(Actor a, Actor m, List<(double X, double Y)> trail, int rank, int gap)
        {
            double at = 0, own = 0, late = 0;
            a.Set("swim", 14);
            for (int i = 0; ; i++)
            {
                if (rank == 1 && !m.Gone && (trail.Count == 0 || Math.Abs(m.X - trail[^1].X) + Math.Abs(m.Y - trail[^1].Y) >= 1))
                    trail.Add((m.X, m.Y));
                double want = Math.Max(0, trail.Count - 1 - gap * (rank + 0.6) - late);
                if (i % 200 == 40 * rank) late = Rng.Next(3) == 0 ? gap * 1.4 : 0;   // one lags behind, then hurries
                own = want - at > 1 ? Math.Min(0.7, own + 0.02) : own * 0.9;
                at += Math.Min(own, Math.Max(0, want - at));
                if (trail.Count > 0)
                {
                    int k = Math.Min(trail.Count - 1, (int)at);
                    double x = trail[k].X, y = trail[k].Y + Math.Sin(i * 0.04 + rank) * 0.8;
                    if (Math.Abs(x - a.X) > 0.4) a.Right = x > a.X;
                    (a.X, a.Y) = (a.X + (x - a.X) * 0.25, a.Y + (y - a.Y) * 0.25);
                    a.Shown = at <= 0 && trail.Count < gap * (rank + 1) && a.OnScreen ? 0 : 1;
                }
                if (own > 0.1) { a.Set("swim", 9); if (i % 36 == rank * 5) a.Stage.Ring(a.X, a.Y); }
                else if (i % 150 == rank * 23) { if (a.Sheet.Has("dabble")) a.Set("dabble"); for (int h = RI(30, 70); h > 0; h--) yield return null; a.Set("swim"); }
                if (m.Gone && at >= trail.Count - 2 - gap * (rank + 0.6))
                {
                    // the rest of the way, after her
                    double dx = trail.Count > 9 ? trail[^1].X - trail[^9].X : 1, dy = trail.Count > 9 ? trail[^1].Y - trail[^9].Y : 0, d = Math.Max(1, Math.Sqrt(dx * dx + dy * dy));
                    while (a.OnScreen) { a.X += dx / d * 0.5; a.Y += dy / d * 0.5; yield return null; }
                    yield break;
                }
                yield return null;
            }
        }
    }

    /// <summary>Swans: slow, tall, their necks bent to the water; alone or two by two.</summary>
    public static bool Swans(Stage s)
    {
        s.WaterColor = Spots.WaterColor();
        if (!Pool(20, 56, out double cx, out double cy) || !Upstream(cx, cy, out var from, out var way))
            return false;
        for (int i = RI(1, 2); i > 0; i--)
        {
            double ox = i == 1 ? 0 : R(-26, 26), oy = i == 1 ? 0 : R(-14, 14);
            var a = s.Add("swan", from.X, from.Y);
            if (a.Sheet == null) return false;
            a.Floats = true;
            a.Lives(Glide(a, way, cx + ox, cy + oy, (i - 1) * 90));
        }
        return true;

        static IEnumerator Glide(Actor a, List<(double X, double Y)> way, double hx, double hy, int wait)
        {
            a.Set("swim");
            yield return a.Hold(wait, calm: true);
            var mine = new List<(double X, double Y)>(way);
            if (Ways.Afloat(hx, hy)) mine[^1] = (hx, hy);
            yield return a.Go(mine, 0.24, "swim", 40, calm: true);
            while (!a.Stage.Over)
            {
                yield return a.Do(Pick(new[] { "dip", "proud", "dip", "sleep", "swim" }), 110, 220, calm: true);
                yield return a.Do("swim", 40, 60, calm: true);
                double nx = hx + R(-70, 70), ny = hy + R(-34, 34);
                if (Ways.Afloat(nx, ny) && Ways.Way(a.X, a.Y, nx, ny, water: true) is { } w) yield return a.Go(w, 0.22, "swim", 40, calm: true);
                if (Near(a, 34))
                {
                    // it opens its wings at whoever comes too near
                    a.Right = Game.Link.X + 8 > a.X;
                    a.Stage.Splash(a.X, a.Y, 0.2f);
                    Sounds.At("wings", a.X, a.Y, 0.5f);
                    yield return a.Do("rise", 50, 80, calm: true);
                    yield return a.Do("proud", 40, 60, calm: true);
                }
            }
            yield return Leave(a, w => a.Go(w, 0.26, "swim", 40, calm: true), water: true);
        }
    }

    // ------------------------------------------------------------------ under the surface

    /// <summary>Fish under the surface, seen through the water: they hang, turn, glide on; a shoal keeps together. At
    /// Link's step they are gone into the deep.</summary>
    public static bool Fish(Stage s, string[] kinds, int least, int most, double pace, bool shoal, double murk = 0.55, int shy = 40)
    {
        uint water = s.WaterColor = Spots.WaterColor();
        if (!Pool(8, 32, out double cx, out double cy))
            return false;
        bool flows = Upstream(cx, cy, out var from, out var way);
        double[] heart = { cx, cy };
        int n = RI(least, most);
        for (int i = 0; i < n; i++)
        {
            double x = flows ? from.X : cx + R(-14, 14), y = flows ? from.Y : cy + R(-8, 8);
            var a = s.Add(Pick(kinds), x, y);
            if (a.Sheet == null) return false;
            (a.Level, a.Shy, a.Skin, a.Shown) = (Level.Under, shy, null, flows ? 1 : 0);
            a.Lives(Swim(a, flows ? way : null, heart, shoal, pace, i, murk, water));
        }
        return true;
    }

    // slowly on, turning as a fish turns: its heading comes round, it does not flip
    private static IEnumerator Swim(Actor a, List<(double X, double Y)> way, double[] heart, bool shoal, double pace, int rank, double murk, uint water)
    {
        var s = a.Stage;
        double ang = way != null && way.Count > 0 ? Math.Atan2(way[0].Y - a.Y, way[0].X - a.X) : R(0, 6), v = pace * 0.5, ox = shoal ? R(-13, 13) : 0, oy = shoal ? R(-8, 8) : 0;
        int leg = 0, rest = 0;
        double tx = a.X, ty = a.Y, depth = way == null ? 0 : 1;
        a.Set("swim", 9);
        int gone = 0;
        for (int i = 0; gone == 0 || a.OnScreen && gone < 400; i++)
        {
            bool off = a.Scared || s.Over;
            if (!off && a.Fear()) { s.Alarm = true; off = true; }
            if (off && gone++ == 0)
            {
                var (dx, dy) = a.Danger;
                way = Ways.Out(a.X, a.Y, dx, dy, water: true);
                leg = 0;
                if (way == null) (tx, ty) = (a.X + (a.X - dx) * 0.6, a.Y + (a.Y - dy) * 0.6);
                if (a.Scared && rank == 0) s.Ring(a.X, a.Y);
            }
            if (way != null && leg < way.Count)
            {
                (tx, ty) = (way[leg].X + ox, way[leg].Y + oy);
                if (Math.Abs(tx - a.X) + Math.Abs(ty - a.Y) < 12) leg++;
            }
            else if (gone == 0)
            {
                if (rank == 0 && i % 220 == 0)
                    for (int k = 0; k < 10; k++)
                    {
                        double nx = a.X + R(-70, 70), ny = a.Y + R(-40, 40);
                        if (Ways.Afloat(nx, ny) && Ways.Way(a.X, a.Y, nx, ny, water: true)?.Count == 1) { (heart[0], heart[1]) = (nx, ny); break; }
                    }
                (tx, ty) = (heart[0] + ox + Math.Sin(i * 0.013 + rank) * 9, heart[1] + oy + Math.Cos(i * 0.017 + rank * 2) * 5);
            }
            double dx0 = tx - a.X, dy0 = ty - a.Y, d = Math.Sqrt(dx0 * dx0 + dy0 * dy0), to = Math.Atan2(dy0, dx0), turn = to - ang;
            while (turn > Math.PI) turn -= Math.Tau;
            while (turn < -Math.PI) turn += Math.Tau;
            bool fleeing = gone > 0 && a.Scared;
            ang += Math.Clamp(turn, -1, 1) * (fleeing ? 0.16 : d < 6 ? 0.01 : 0.045);
            if (rest > 0) rest--;
            else if (gone == 0 && Rng.Next(260) == 0) rest = RI(40, 110);
            double want = fleeing ? pace * 4 : rest > 0 || d < 5 ? 0.03 : pace * (0.7 + Math.Min(0.6, d * 0.012));
            v += (want - v) * (fleeing ? 0.12 : 0.03);
            double fx = a.X + Math.Cos(ang) * v, fy = a.Y + Math.Sin(ang) * v;
            if (Spots.DeepWater((int)fx, (int)fy) || !a.OnScreen) (a.X, a.Y) = (fx, fy);
            else ang += 0.2;   // the bank
            (a.Vx, a.Vy) = (Math.Cos(ang), Math.Sin(ang));
            a.Beat = fleeing ? 3 : v > pace * 0.5 ? 8 : 16;
            // up out of the deep as it comes, down into it as it goes when no way out leads past the screen
            depth = way == null && gone > 0 ? depth - 0.02 : Math.Min(1, depth + 0.012);
            if (depth <= 0 && gone > 0) yield break;
            a.Shown = depth;
            a.Skin = depth > 0.85 ? a.Sheet.Tinted(water, murk) : null;
            if (Rng.Next(520) == 0 && gone == 0) s.Ring(a.X, a.Y);   // its mouth at the surface
            yield return null;
        }
    }

    /// <summary>The great old one, once in a very long while: a shape as long as a boat, passing without a sound under the
    /// lake.</summary>
    public static bool GreatFish(Stage s)
    {
        uint water = s.WaterColor = Spots.WaterColor();
        if (!Pool(40, 24, out double cx, out double cy) || !Upstream(cx, cy, out var from, out var way))
            return false;
        var a = s.Add("greatfish", from.X, from.Y);
        if (a.Sheet == null) return false;
        (a.Level, a.Skin) = (Level.Under, a.Sheet.Tinted(water, 0.5));
        a.Lives(Pass(a, way));
        return true;

        static IEnumerator Pass(Actor a, List<(double X, double Y)> way)
        {
            yield return Cruise(a, way);
            for (int i = 0; i < 3; i++)
            {
                a.Stage.Ring(a.X - a.Vx * 14, a.Y - a.Vy * 10);
                yield return a.Hold(30, calm: true);
            }
            var v = Game.World.View;
            for (int tries = 0; tries < 5; tries++)
                if (Ways.Out(a.X, a.Y, a.X - a.Vx * 60, a.Y - a.Vy * 60, water: true) is { } on)
                {
                    yield return Cruise(a, on);
                    if (!a.OnScreen) yield break;
                }
        }

        static IEnumerator Cruise(Actor a, List<(double X, double Y)> way)
        {
            a.Set("swim", 16);
            double ang = Math.Atan2(way[0].Y - a.Y, way[0].X - a.X);
            foreach (var p in way)
                for (int i = 0; i < 2400; i++)
                {
                    double dx = p.X - a.X, dy = p.Y - a.Y;
                    if (dx * dx + dy * dy < 100) break;
                    double turn = Math.Atan2(dy, dx) - ang;
                    while (turn > Math.PI) turn -= Math.Tau;
                    while (turn < -Math.PI) turn += Math.Tau;
                    ang += Math.Clamp(turn, -0.02, 0.02);
                    a.X += Math.Cos(ang) * 0.34;
                    a.Y += Math.Sin(ang) * 0.34;
                    (a.Vx, a.Vy) = (Math.Cos(ang), Math.Sin(ang));
                    yield return null;
                }
        }
    }

    /// <summary>A trout clean out of the water, once, twice, three times: the ring of its mouth, the leap, the splash.</summary>
    public static bool Leapers(Stage s)
    {
        if (!Pool(16, 32, out double x, out double y))
            return false;
        var a = s.Add("trout", x, y);
        if (a.Sheet == null) return false;
        a.Shown = 0;
        a.Lives(Leaps(a));
        return true;

        static IEnumerator Leaps(Actor a)
        {
            for (int n = RI(3, 6); n > 0; n--)
            {
                // it takes a fly at the surface first
                for (int r = RI(1, 3); r > 0; r--) { a.Stage.Ring(a.X, a.Y); yield return a.Hold(26, 60, calm: true); }
                if (!Pool(16, 32, out double x, out double y)) yield break;
                bool right = Half;
                double to = x + (right ? 1 : -1) * R(18, 26);
                if (!Ways.Afloat(to, y)) { to = x - (right ? 1 : -1) * 20; if (!Ways.Afloat(to, y)) to = x + (right ? 6 : -6); }
                (a.X, a.Y) = (x, y);
                a.Stage.Splash(x, y, 0.35f);
                a.Shown = 1;
                yield return a.Leap(to, y, R(15, 24), 40, "leap");
                a.Shown = 0;
                a.Stage.Splash(a.X, a.Y, 0.4f);
                yield return a.Hold(90, 260, calm: true);
                if (a.Stage.Over) yield break;
            }
        }
    }

    // ------------------------------------------------------------------ otter, snake, turtle

    /// <summary>The otter: a head in the water, a dive, a trail of bubbles, up again farther on, on its back with a fish.</summary>
    public static bool Otter(Stage s)
    {
        s.WaterColor = Spots.WaterColor();
        if (!Pool(16, 44, out double x, out double y))
            return false;
        var a = s.Add("otter", x, y);
        if (a.Sheet == null) return false;
        (a.Floats, a.Shown, a.Shy) = (true, 0, 34);
        a.Lives(Play(a));
        return true;

        static IEnumerator Play(Actor a)
        {
            for (int n = 0; !a.Stage.Over && !a.Scared; n++)
            {
                // it surfaces
                for (int i = 0; i < 3; i++) { a.Stage.Ring(a.X, a.Y); yield return a.Hold(12, calm: true); }
                a.Set("swim", 16);
                a.Shown = 1;
                for (int legs = RI(1, 2); legs > 0 && !a.Scared; legs--)
                    if (Pool(16, 40, out double x, out double y) && Ways.Way(a.X, a.Y, x, y, water: true) is { } w)
                        yield return a.Go(w.Take(2).ToList(), 0.5, "swim", 14);
                if (!a.Scared && n % 2 == 1)
                {
                    yield return a.Do("back", 40, 70);
                    if (!a.Scared) yield return a.Do("eat", 150, 260, 0);
                    if (!a.Scared) yield return a.Do("sleep", 120, 240);
                }
                yield return Under(a);
                if (a.Scared || a.Stage.Over) yield break;
                // a trail of bubbles to where it comes up again
                if (Pool(16, 40, out double nx, out double ny))
                {
                    double sx = a.X, sy = a.Y;
                    int far = (int)Math.Min(160, Math.Sqrt((nx - sx) * (nx - sx) + (ny - sy) * (ny - sy)) / 1.1);
                    for (int i = 0; i <= far; i++)
                    {
                        (a.X, a.Y) = (sx + (nx - sx) * i / Math.Max(1, far), sy + (ny - sy) * i / Math.Max(1, far));
                        if (i % 22 == 10 && Spots.DeepWater((int)a.X, (int)a.Y)) a.Stage.Ring(a.X, a.Y);
                        yield return null;
                    }
                    a.Scared = false;
                }
            }
            yield return Under(a);
        }

        static IEnumerator Under(Actor a)
        {
            if (a.Shown <= 0) yield break;
            a.Set("dive");
            a.Stage.Splash(a.X, a.Y, 0.3f);
            yield return a.Hold(16, calm: true);
            a.Shown = 0;
        }
    }

    /// <summary>A grass snake crossing the water, its head up, its body in waves behind it.</summary>
    public static bool SwimmingSnake(Stage s)
    {
        s.WaterColor = Spots.WaterColor();
        if (!Pool(16, 40, out double x, out double y) || !Upstream(x, y, out var from, out var way))
            return false;
        var a = s.Add("snake", from.X, from.Y);
        if (a.Sheet == null) return false;
        a.Floats = true;
        a.Lives(Cross(a, way));
        return true;

        static IEnumerator Cross(Actor a, List<(double X, double Y)> way)
        {
            yield return a.Go(way, 0.42, "swim", 0, calm: true);
            yield return a.Do("swim", 60, 120, calm: true);
            double sx = a.X, sy = a.Y;
            yield return Leave(a, w => a.Go(w, 0.46, "swim", 0, calm: true), water: true);
        }
    }

    /// <summary>What comes out of the water onto the bank and goes back to it: frogs, a turtle, crabs. Its place on the
    /// bank and the water beside it.</summary>
    private static bool Shore(Stage s, string kind, int least, int most, Func<Actor, double, double, double, double, int, IEnumerator> life, int away = 48, Action<Actor> dress = null)
    {
        s.WaterColor = Spots.WaterColor();
        int n = RI(least, most);
        for (int i = 0; i < n; i++)
            for (int tries = 0; tries < 12; tries++)
            {
                if (!Spots.Bank(away, out double x, out double y, out int dx, out int dy))
                    return s.All.Count > 0;
                if (!Spots.Off(x, y, dx, dy, out double wx, out double wy) || s.All.Any(o => Math.Abs(o.Vx - x) < 14 && Math.Abs(o.Vy - y) < 10))
                    continue;
                var a = s.Add(kind, wx, wy);
                if (a.Sheet == null) return false;
                (a.Vx, a.Vy, a.Shown) = (x, y, 0);
                dress?.Invoke(a);
                a.Lives(life(a, x, y, wx, wy, i));
                break;
            }
        return s.All.Count > 0;
    }

    /// <summary>Frogs: a splash, one on the bank; its throat swells, it blinks, snaps at a fly, moves a hop on. They fall
    /// silent as Link comes, then one after the other into the water.</summary>
    public static bool Frogs(Stage s, string kind, int least, int most, string croak = "frog_croak", Action<Actor> dress = null)
    {
        return Shore(s, kind, least, most, Frog, 48, a => { (a.Shy, a.Shadow) = (34, 10); dress?.Invoke(a); });

        IEnumerator Frog(Actor a, double x, double y, double wx, double wy, int rank)
        {
            yield return a.Hold(rank * RI(20, 110), calm: true);
            a.Stage.Splash(wx, wy, 0.25f);
            a.Shown = 1;
            yield return a.Leap(x, y, 9, 24, "leap");
            a.Set("land");
            yield return a.Hold(7, calm: true);
            while (!a.Scared && !a.Stage.Over)
            {
                yield return a.Do("sit", 40, 130);
                double r = Rng.NextDouble();
                if (r < 0.45)
                {
                    if (croak != null) Sounds.At(croak, a.X, a.Y, 0.4f);
                    for (int i = RI(2, 4); i > 0 && !a.Scared; i--) { yield return a.Do("croak", 11, 15); yield return a.Do("sit", 7, 11); }
                }
                else if (r < 0.75) yield return a.Do("blink", 7, 10);
                else
                {
                    double nx = a.X + R(-18, 18), ny = a.Y + R(-8, 8);
                    if (!Ways.Stand(nx, ny)) continue;
                    a.Right = nx > a.X;
                    yield return a.Do("crouch", 7, 9);
                    yield return a.Leap(nx, ny, 6, 18, "leap");
                    a.Set("land");
                    yield return a.Hold(6, calm: true);
                }
            }
            if (!a.Scared) yield return a.Hold(RI(0, 160), calm: true);
            // back into the water, the nearest of it
            yield return a.Do("crouch", 5, 8, calm: true);
            while (Math.Abs(wx - a.X) + Math.Abs(wy - a.Y) > 34)
            {
                double d = Math.Sqrt((wx - a.X) * (wx - a.X) + (wy - a.Y) * (wy - a.Y));
                yield return a.Leap(a.X + (wx - a.X) / d * 20, a.Y + (wy - a.Y) / d * 20, 8, 17, "leap");
                yield return a.Do("land", 3, 5, calm: true);
            }
            yield return a.Leap(wx, wy, 10, 22, "leap");
            a.Shown = 0;
            a.Stage.Splash(wx, wy, 0.35f);
        }
    }

    /// <summary>A pond turtle hauling itself out to bask, neck stretched to the sun; a sound, and it slides back in.</summary>
    public static bool PondTurtles(Stage s)
    {
        return Shore(s, "pondturtle", 1, 2, Bask, 56, a => a.Shy = 40);

        static IEnumerator Bask(Actor a, double x, double y, double wx, double wy, int rank)
        {
            a.Floats = true;
            yield return a.Hold(rank * 120, calm: true);
            for (int i = 0; i < 2; i++) { a.Stage.Ring(wx, wy); yield return a.Hold(16, calm: true); }
            a.Shown = 1;
            a.Set("swim");
            yield return a.Hold(60, 140);
            a.Floats = false;
            if (!a.Scared)
            {
                yield return a.Go(x, y, 0.16, "slide", 0);
                while (!a.Scared && !a.Stage.Over) yield return a.Do(Half ? "bask" : "stretch", 200, 400);
                if (!a.Scared) yield return a.Hold(60, calm: true);
                yield return a.Go(wx, wy, a.Scared ? 0.9 : 0.3, "slide", 0, calm: true);
            }
            a.Stage.Splash(wx, wy, 0.3f);
            a.Shown = 0;
        }
    }

    /// <summary>Crabs on the shore: sideways, a stop, a claw waved at another, a hole in the sand; back to the water at a
    /// run.</summary>
    public static bool Crabs(Stage s, string kind, int least, int most, Action<Actor> dress = null)
    {
        void Dress(Actor a) { (a.Shy, a.Shadow) = (36, 9); dress?.Invoke(a); }
        if (Shore(s, kind, least, most, (a, x, y, wx, wy, rank) => Crab(a, x, y, wx, wy, rank, false), 44, Dress))
            return true;
        // no bank: on the rocks, right above the water
        for (int i = 0, n = RI(least, most); i < n; i++)
            if (Spots.Rocks(44, out double x, out double y) && !s.All.Any(o => Math.Abs(o.Vx - x) < 16 && Math.Abs(o.Vy - y) < 10))
            {
                var a = s.Add(kind, x, y + 9);
                if (a.Sheet == null) return false;
                (a.Vx, a.Vy, a.Shown) = (x, y, 0);
                Dress(a);
                a.Shadow = 0;
                a.Lives(Crab(a, x, y, x, y + 9, i, true));
            }
        return s.All.Count > 0;

        static IEnumerator Crab(Actor a, double x, double y, double wx, double wy, int rank, bool rocks)
        {
            yield return a.Hold(rank * 50, calm: true);
            a.Stage.Ring(wx, wy);
            a.Shown = 1;
            yield return a.Go(x, y, 0.6, "walk", 4, calm: true);
            while (!a.Scared && !a.Stage.Over)
            {
                double r = Rng.NextDouble();
                if (r < 0.35) yield return a.Do("still", 40, 120);
                else if (r < 0.6)
                    for (int i = RI(2, 4); i > 0 && !a.Scared; i--) { yield return a.Do("wave", 14, 20); yield return a.Do(Half ? "still" : "up", 12, 18); }
                else if (r < 0.7) yield return a.Do("dug", 110, 220);
                else
                {
                    double nx = a.X + R(-34, 34), ny = rocks ? a.Y : a.Y + R(-4, 4);
                    if (rocks ? Spots.OnRocks(a.X, nx, y) : Ways.Stand(nx, ny)) yield return a.Go(nx, ny, 0.9, "walk", 3);
                }
            }
            bool flees = a.Scared;
            if (rocks) wx = a.X;
            else if (Ways.Way(a.X, a.Y, x, y) is { } back) yield return a.Go(back, flees ? 1.6 : 0.7, "walk", flees ? 2 : 4, calm: true);
            yield return a.Go(wx, wy, flees ? 1.5 : 0.7, "walk", flees ? 2 : 4, calm: true);
            a.Stage.Splash(wx, wy, 0.15f);
            a.Shown = 0;
        }
    }

    /// <summary>Water striders on their long legs: a stroke, a glide, dead still; a ring at each stroke.</summary>
    public static bool Striders(Stage s, int least, int most)
    {
        if (!Pool(8, 28, out double cx, out double cy))
            return false;
        for (int i = RI(least, most); i > 0; i--)
        {
            double x = cx + R(-30, 30), y = cy + R(-18, 18);
            if (!Ways.Afloat(x, y)) (x, y) = (cx, cy);
            var from = Ways.Sky(x, y, 16);
            var a = s.Add("strider", from.X, from.Y);
            if (a.Sheet == null) return false;
            a.Lives(Skate(a, x, y, cx, cy, i * 24));
        }
        return true;

        static IEnumerator Skate(Actor a, double x, double y, double cx, double cy, int wait)
        {
            a.Z = 14;
            yield return a.Hold(wait, calm: true);
            yield return Swing(a, x, y, 0, 1.4);
            a.Z = 0;
            a.Stage.Ring(a.X, a.Y);
            a.Shy = 26;
            while (!a.Stage.Over)
            {
                bool quick = a.Scared;
                a.Scared = false;
                if (!quick) { a.Set("still"); yield return a.Hold(20, 90); }
                double ang = quick ? Math.Atan2(a.Y - a.Danger.Y, a.X - a.Danger.X) : R(0, Math.Tau), v = quick ? 2.6 : 1.7;
                if (a.X < cx - 44 || a.X > cx + 44 || a.Y < cy - 28 || a.Y > cy + 28) ang = Math.Atan2(cy - a.Y, cx - a.X);
                a.Right = Math.Cos(ang) > 0;
                a.Set("stroke");
                a.Stage.Ring(a.X, a.Y);
                for (int i = 0; v > 0.08; i++)
                {
                    double nx = a.X + Math.Cos(ang) * v, ny = a.Y + Math.Sin(ang) * v * 0.7;
                    if (Ways.Afloat(nx, ny)) (a.X, a.Y) = (nx, ny);
                    v *= 0.93;
                    if (i == 8) a.Set("still");
                    yield return null;
                }
            }
            a.Set("stroke");
            yield return Away(a, 1.4, 0.4, 0);
        }
    }

    /// <summary>Leaves coming down on the water, turning on it, carried along; they drown one by one.</summary>
    public static bool Adrift(Stage s, string[] kinds, int least, int most)
    {
        if (!Pool(8, 0, out _, out _))
            return false;
        s.WaterColor = Spots.WaterColor();
        for (int i = RI(least, most); i > 0; i--)
        {
            Pool(8, 0, out double x, out double y);
            var v = Game.World.View;
            var a = s.Add(Pick(kinds), x, y);
            if (a.Sheet == null) return false;
            (a.Z, a.Level) = (y - v.Y + 30, Level.Ground);
            a.Lives(Float(a, RI(0, 900), R(0, 6)));
        }
        return true;

        static IEnumerator Float(Actor a, int wait, double ph)
        {
            var v = Game.World.View;
            double x0 = a.X;
            a.Shown = 0;
            yield return a.Hold(wait, calm: true);
            if (!Pool(8, 0, out x0, out double y0)) yield break;
            v = Game.World.View;
            (a.X, a.Y, a.Z, a.Shown) = (x0, y0, y0 - v.Y + 30, 1);
            a.Set("fall", 9);
            for (int i = 0; a.Z > 0; i++)
            {
                a.Z = Math.Max(0, a.Z - 0.45 - 0.2 * Math.Sin(i * 0.07 + ph));
                a.X = x0 + Math.Sin(i * 0.05 + ph) * 9 - Math.Sin(ph) * 9;
                a.Beat = 8 + i % 5;
                yield return null;
            }
            if (!Spots.DeepWater((int)a.X, (int)a.Y)) { a.Shown = 0; yield break; }
            a.Stage.Ring(a.X, a.Y);
            a.Floats = true;
            a.Set("fall");
            double wind = Game.Weather.Wind >= 0 ? 1 : -1;
            for (int i = 0, n = RI(900, 2200); i < n && a.OnScreen; i++)
            {
                double nx = a.X + wind * 0.07 + Math.Sin(i * 0.02 + ph) * 0.05, ny = a.Y + Math.Cos(i * 0.015 + ph) * 0.05;
                if (Spots.DeepWater((int)nx + (wind > 0 ? 4 : -4), (int)ny)) (a.X, a.Y) = (nx, ny);
                if (i % 160 == 60) a.Show(i / 160 % 2);
                if (i % 420 == 200) a.Stage.Ring(a.X, a.Y);
                yield return null;
            }
            a.Floats = false;
            a.Level = Level.Under;
            for (double k = 1; k > 0; k -= 0.012) { a.Shown = k; yield return null; }
        }
    }
}
