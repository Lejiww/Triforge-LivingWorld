using System.Collections;
using Triforge.Api;

namespace LivingWorld.Life;

// The birds: those of the grass and the hedges, the perched ones, the fishers, those that cross the sky.
internal static partial class Lives
{
    private static ModImage[] s_litter;
    private static ModImage[] Litter => s_litter ??= new[]
    {
        Art.Make(new[] { ".aa", "ab." }, new() { ['a'] = Art.Rgb(176, 104, 48), ['b'] = Art.Rgb(112, 64, 32) }),
        Art.Make(new[] { "aa.", ".ba" }, new() { ['a'] = Art.Rgb(208, 152, 64), ['b'] = Art.Rgb(144, 88, 40) }),
    };

    /// <summary>
    /// Small birds in the grass: they glide down one after the other, hop, peck, look round, puff up, sing; when Link
    /// comes too near the whole flock is up at once.
    /// </summary>
    /// <param name="litter">They turn the dead leaves over as they peck (a blackbird).</param>
    public static bool Flock(Stage s, string[] kinds, int least, int most, int shy = 38, int spread = 30, string song = "bird_chirp", bool litter = false, bool caws = false)
    {
        if (!Ways.Land(8, 64, out double cx, out double cy))
            return false;
        var v = Game.World.View;
        bool right = cx - v.X < v.Width / 2.0;   // they come in over the nearest side
        if (Rng.Next(4) == 0) right = !right;
        int n = RI(least, most);
        for (int i = 0; i < n; i++)
            for (int tries = 0; tries < 10; tries++)
            {
                double x = tries == 0 && i == 0 ? cx : cx + R(-spread, spread), y = tries == 0 && i == 0 ? cy : cy + R(-spread * 0.6, spread * 0.6);
                if (!Ways.Stand(x, y) || s.All.Any(b => Math.Abs(b.Vx - x) < 9 && Math.Abs(b.Vy - y) < 6)) continue;
                var a = s.Add(Pick(kinds), right ? v.X - 40 : v.X + v.Width + 40, y + R(-20, 20));
                if (a.Sheet == null) return false;
                (a.Vx, a.Vy, a.Shy, a.Shadow, a.Z) = (x, y, shy, a.Sheet.W < 18 ? 8 : 11, 80);
                a.Lives(Bird(a, x, y, i * 26 + RI(0, 30), song, litter, caws));
                break;
            }
        return s.All.Count > 0;
    }

    private static IEnumerator Bird(Actor a, double x, double y, int wait, string song, bool litter, bool caws)
    {
        var s = a.Stage;
        a.Shown = 0;
        yield return a.Hold(wait, calm: true);
        a.Shown = 1;
        yield return a.FlyDown(x, y, (int)Math.Max(95, Math.Abs(x - a.X) / 1.9), R(70, 96), "fly", a.Sheet.W < 18 ? 3 : 5, "land");
        a.Set("crouch");
        yield return a.Hold(8);
        double hx = x, hop = a.Sheet.W < 18 ? 5.5 : 8;
        while (!a.Scared && !s.Over)
        {
            double r = Rng.NextDouble();
            if (r < 0.42)
            {
                if (Rng.Next(5) < 2) a.Right = !a.Right;
                for (int h = RI(1, 4); h > 0 && !a.Scared; h--)
                {
                    double nx = a.X + (a.Right ? 1 : -1) * R(hop * 0.7, hop * 1.3), ny = a.Y + R(-1.5, 1.5);
                    if (Math.Abs(nx - hx) > 34 || !Ways.Stand(nx, ny)) { a.Right = !a.Right; continue; }
                    a.Set("crouch");
                    yield return a.Hold(3, calm: true);
                    yield return a.Leap(nx, ny, 3.2, 11, "hop");
                    a.Set("stand");
                    yield return a.Hold(4, 14);
                }
            }
            else if (r < 0.74)
                for (int h = RI(2, 4); h > 0 && !a.Scared; h--)
                {
                    yield return a.Do("peck", 6, 9);
                    if (litter && Rng.Next(2) == 0) s.Toss(Pick(Litter), a.X + (a.Right ? 6 : -6), a.Y, (a.Right ? -1 : 1) * R(0.2, 0.7), R(1.0, 1.7));
                    if (!a.Scared) yield return a.Do("stand", 5, 11);
                }
            else if (r < 0.9 || song == null) yield return a.Do(Rng.Next(3) == 0 ? "puff" : "look", 40, 90);
            else
            {
                Sounds.At(song, a.X, a.Y, caws ? 0.45f : 0.3f);
                for (int h = 0; h < 3 && !a.Scared; h++) { yield return a.Do("sing", 14, 18); yield return a.Do("look", 7, 11); }
            }
            if (!a.Scared) yield return a.Do("stand", 16, 50);
        }
        // one is off: they all are
        bool first = !s.Alarm;
        s.Alarm = true;
        yield return a.Hold(first ? 0 : RI(0, 9), calm: true);
        a.Right = a.Scared && Near(a, 90) ? a.X > a.Danger.X : a.X > Game.World.View.X + Game.World.View.Width / 2.0;
        a.Set("crouch");
        yield return a.Hold(4, calm: true);
        if (first || Rng.Next(3) == 0) Sounds.At("wings", a.X, a.Y, 0.6f);
        yield return a.FlyOff("fly", a.Sheet.W < 18 ? 3 : 4);
    }

    /// <summary>A woodpecker on a trunk: it drums, listens, goes a little higher, drums again; it goes round the trunk
    /// and away when Link comes.</summary>
    public static bool Woodpecker(Stage s)
    {
        if (!Spots.Trunk(out double x, out double y, out bool right))
            return false;
        var v = Game.World.View;
        var a = s.Add("woodpecker", right ? v.X - 40 : v.X + v.Width + 40, y);
        (a.Shy, a.Level, a.Z) = (44, Level.Top, 60);
        a.Lives(Drum(a, x, y, right));
        return true;

        static IEnumerator Drum(Actor a, double x, double y, bool right)
        {
            yield return a.FlyDown(x, y, (int)Math.Max(110, Math.Abs(x - a.X) / 1.9), 60, "fly", 4, null, 3);
            // clinging: its pictures have the trunk on their left
            a.Right = right;
            while (!a.Scared && !a.Stage.Over)
            {
                yield return a.Do("cling", 40, 90);
                for (int q = RI(1, 3); q > 0 && !a.Scared; q--)
                {
                    a.Set("back");
                    yield return a.Hold(12);
                    if (!a.Scared) Sounds.At("woodpecker", a.X, a.Y, 0.6f);
                    for (int i = 0; i < 13 && !a.Scared; i++) { a.Set("hit"); yield return a.Hold(2); a.Set("cling"); yield return a.Hold(2); }
                    yield return a.Do("cling", 30, 60);
                }
                if (!a.Scared) yield return a.Do("look", 50, 110);
                if (!a.Scared && Rng.Next(2) == 0)
                {
                    double up = a.Y < y - 1 ? 3 : -3;
                    for (int i = 0; i < 6; i++) { a.Y += up / 6; yield return null; }
                }
            }
            a.Right = !right;
            yield return a.FlyOff("fly", 4, 0.8, 2.0, 3, 24);
        }
    }

    /// <summary>The barn owl on a tree: it looks, turns its head, sleeps with one eye; then opens its wings without a
    /// sound.</summary>
    public static bool Owl(Stage s)
    {
        if (!Spots.Crown(50, out double x, out double y))
            return false;
        var v = Game.World.View;
        bool right = Half;
        var a = s.Add("owl", right ? v.X - 50 : v.X + v.Width + 50, y);
        (a.Shy, a.Level, a.Z) = (56, Level.Top, 40);
        a.Lives(Watch(a, x, y));
        return true;

        static IEnumerator Watch(Actor a, double x, double y)
        {
            yield return a.FlyDown(x, y, (int)Math.Max(130, Math.Abs(x - a.X) / 1.5), 40, "fly", 7, null, 1);
            a.Right = false;
            if (Rng.Next(2) == 0) Sounds.At("owl", x, y, 0.5f);
            while (!a.Scared && !a.Stage.Over)
            {
                yield return a.Do("perch", 60, 140);
                if (a.Scared) break;
                double r = Rng.NextDouble();
                if (r < 0.5) { a.Right = Half; yield return a.Do("turn", 60, 140); a.Right = false; }
                else if (r < 0.8) yield return a.Do("sleep", 80, 160);
                else Sounds.At("owl", a.X, a.Y, 0.5f);
            }
            a.Right = a.Scared ? a.X > a.Danger.X : Half;
            a.Set("lean");
            yield return a.Hold(16, calm: true);
            // down off its tree on wide wings, then away low
            a.Level = Level.Air;
            a.Set("fly", 7);
            double v0 = 0.5, dz = -0.4;
            while (a.OnScreen)
            {
                a.X += a.Right ? v0 : -v0;
                a.Y += 0.1;
                a.Z = Math.Max(4, a.Z + dz);
                dz = Math.Min(0.25, dz + 0.02);
                v0 = Math.Min(1.5, v0 + 0.02);
                if (a.T % 90 < 52) a.Beat = 7; else a.Show(1);
                yield return null;
            }
        }
    }

    /// <summary>A stork on a chimney: it claps its beak, stands on one leg, sees to its nest, and sails off.</summary>
    public static bool Stork(Stage s)
    {
        var tops = Effects.Chimneys().Where(c => !Screen.Off(c.X, c.Y, 1, 1, -40)).ToList();
        if (tops.Count == 0)
            return false;
        var (cx, cy) = Pick(tops);
        var v = Game.World.View;
        bool right = Half;
        var a = s.Add("stork", right ? v.X - 50 : v.X + v.Width + 50, cy + 2);
        (a.Level, a.Z) = (Level.Top, 60);
        a.Lives(Nest(a, cx, cy + 2));
        return true;

        static IEnumerator Nest(Actor a, double x, double y)
        {
            yield return a.FlyDown(x, y, (int)Math.Max(170, Math.Abs(x - a.X) / 1.3), 60, "fly", 9, null, 1);
            while (!a.Stage.Over)
            {
                yield return a.Do("stand", 60, 120, calm: true);
                double r = Rng.NextDouble();
                if (r < 0.4)
                {
                    Sounds.At("stork", a.X, a.Y, 0.7f);
                    for (int j = 0; j < 10; j++) { a.Set("clap"); yield return a.Hold(5, calm: true); a.Set("stand"); yield return a.Hold(3, calm: true); }
                }
                else if (r < 0.7) yield return a.Do("one", 180, 320, calm: true);
                else yield return a.Do("nest", 80, 150, calm: true);
            }
            a.Right = Half;
            yield return a.FlyOff("fly", 8, 0.6, 1.5);
        }
    }

    // ------------------------------------------------------------------ by the water

    /// <summary>The heron: it comes in on slow wings, wades, freezes, strikes; one step too near and it lifts off, legs
    /// trailing.</summary>
    public static bool Heron(Stage s)
    {
        s.WaterColor = Spots.WaterColor();
        bool wades = Spots.Find(Spots.Shallow, 32, out int sx, out int sy) && !(Math.Abs(sx - Game.Link.X) < 60 && Math.Abs(sy - Game.Link.Y) < 60);
        double x = sx + 8, y = sy + 6;
        int dx = 0;
        if (!wades && !Spots.Bank(70, out x, out y, out dx, out _))
            return false;
        var v = Game.World.View;
        bool right = dx != 0 ? dx > 0 : x - v.X < v.Width / 2.0;
        var a = s.Add("heron", right ? v.X - 50 : v.X + v.Width + 50, y);
        (a.Shy, a.Z, a.Floats, a.Shadow) = (54, 74, wades, wades ? 0 : 12);
        a.Lives(Fish(a, x, y, right, wades));
        return true;

        static IEnumerator Fish(Actor a, double x, double y, bool right, bool wades)
        {
            bool water = a.Floats;
            a.Floats = false;
            yield return a.FlyDown(x, y, (int)Math.Max(150, Math.Abs(x - a.X) / 1.4), 74, "fly", 9, null, 1);
            a.Floats = water;
            a.Right = right;
            if (wades) a.Stage.Ring(a.X, a.Y);
            for (int q = 0; !a.Scared && !a.Stage.Over; q++)
            {
                yield return a.Do("stand", 60, 130);
                if (a.Scared) break;
                if (q % 3 == 1) { yield return a.Do("hunch", 110, 200); continue; }
                a.Set("stalk");
                for (int j = 0; j < 3 && !a.Scared; j++)
                {
                    double step = a.Right ? 0.22 : -0.22;
                    for (int k = 0; k < 12; k++)
                    {
                        if (wades ? Spots.Shallow((int)(a.X + step * 8), (int)a.Y - 3) : Ways.Stand(a.X + step * 4, a.Y)) a.X += step;
                        yield return null;
                    }
                    if (wades) a.Stage.Ring(a.X, a.Y);
                    yield return a.Hold(22, 44);
                }
                if (a.Scared) break;
                a.Set("strike");
                a.Stage.Splash(a.X + (a.Right ? 9 : -9), a.Y, 0.25f);
                yield return a.Hold(15, calm: true);
                yield return a.Do("stand", 60, 90);
                if (Rng.Next(2) == 0 && wades) a.Right = !a.Right;
            }
            a.Right = a.Scared ? a.X > a.Danger.X : right;
            if (wades) a.Stage.Splash(a.X, a.Y, 0.2f);
            a.Floats = false;
            Sounds.At("wings", a.X, a.Y, 0.5f);
            yield return a.FlyOff("fly", 7, 0.6, 1.4);
        }
    }

    /// <summary>The kingfisher: a blue flash along the bank, still above the water, down like a stone, up with a fish.</summary>
    public static bool Kingfisher(Stage s)
    {
        double x = 0, y = 0, wx = 0, wy = 0;
        bool found = false;
        for (int tries = 0; tries < 12 && !found; tries++)
            found = Spots.Bank(60, out x, out y, out int dx, out int dy) && Spots.Off(x, y, dx, dy, out wx, out wy);
        if (!found)
            return false;
        var v = Game.World.View;
        bool right = x - v.X < v.Width / 2.0;
        var a = s.Add("kingfisher", right ? v.X - 40 : v.X + v.Width + 40, y);
        (a.Shy, a.Z, a.Shadow) = (50, 20, 6);
        a.Lives(Dive(a, x, y, wx, wy));
        return true;

        static IEnumerator Dive(Actor a, double x, double y, double wx, double wy)
        {
            yield return a.FlyDown(x, y, (int)Math.Max(70, Math.Abs(x - a.X) / 2.8), 18, "fly", 2, null, 0);
            while (!a.Scared && !a.Stage.Over)
            {
                a.Right = wx > a.X;
                yield return a.Do("sit", 70, 160);
                if (a.Scared) break;
                yield return a.Do("watch", 50, 100);
                if (a.Scared) break;
                // up over the water, hanging there on its wings, then straight down
                double sx = a.X, sy = a.Y;
                a.Set("fly", 2);
                for (int i = 1; i <= 24; i++) { double u = i / 24.0; (a.X, a.Y, a.Z) = (sx + (wx - sx) * u, sy + (wy - sy) * u, 26 * Math.Sin(u * 1.57)); yield return null; }
                for (int i = 0, n = RI(24, 50); i < n; i++) { a.Z = 26 + Math.Sin(i * 0.3); yield return null; }
                a.Set("dive");
                for (double vz = 0.6; a.Z > 0; vz += 0.35) { a.Z = Math.Max(0, a.Z - vz); yield return null; }
                a.Stage.Splash(a.X, a.Y, 0.5f);
                a.Shown = 0;
                int shadow = a.Shadow;
                a.Shadow = 0;
                yield return a.Hold(20, calm: true);
                (a.Shown, a.Shadow) = (1, shadow);
                a.Stage.Splash(a.X, a.Y, 0.2f);
                a.Right = sx > a.X;
                a.Set("rise");
                bool caught = Rng.Next(3) > 0;
                for (int i = 1; i <= 34; i++)
                {
                    double u = i / 34.0;
                    if (i == 10) a.Set("fly", 2);
                    (a.X, a.Y, a.Z) = (wx + (sx - wx) * u, wy + (sy - wy) * u, 20 * Math.Sin(u * Math.PI));
                    yield return null;
                }
                a.Z = 0;
                yield return a.Do(caught ? "fish" : "shake", 60, 110);
                if (!a.Scared) yield return a.Do("shake", 20, 34);
            }
            a.Right = a.Scared ? a.X > a.Danger.X : Half;
            yield return a.FlyOff("fly", 2, 0.12, 3.0, 0, 46);
        }
    }

    /// <summary>Gulls: some come down on the water and bob there, others on the bank, crying and preening.</summary>
    public static bool Gulls(Stage s, int least, int most)
    {
        s.WaterColor = Spots.WaterColor();
        var v = Game.World.View;
        for (int i = RI(least, most); i > 0; i--)
        {
            bool swims = i % 3 != 0 && Ways.Place((px, py) => Ways.Afloat(px, py), 36, 40, out _, out _);
            double x, y;
            if (swims) Ways.Place(Ways.Afloat, 36, 40, out x, out y);
            else if (!Spots.Bank(56, out x, out y, out _, out _)) continue;
            bool right = Half;
            var a = s.Add("gull", right ? v.X - 40 : v.X + v.Width + 40, y);
            (a.Shy, a.Z, a.Shadow) = (46, 60, 11);
            a.Lives(Sit(a, x, y, swims, i * 60));
        }
        return s.All.Count > 0;

        static IEnumerator Sit(Actor a, double x, double y, bool swims, int wait)
        {
            a.Shown = 0;
            yield return a.Hold(wait, calm: true);
            a.Shown = 1;
            // a wide turn over the water before coming down
            double sx = a.X, cx = x, cy = y, z0 = 60;
            a.Set("fly", 7);
            double dir = x > sx ? 1 : -1;
            for (int i = 0; Math.Abs(a.X - (cx + dir * 70)) > 3 && i < 900; i++)
            {
                a.X += dir * 1.3;
                a.Y = cy + Math.Sin(i * 0.02) * 16;
                a.Z = z0 + Math.Sin(i * 0.04) * 6;
                a.Right = dir > 0;
                if (i % 100 < 40) a.Beat = 7; else a.Show(1);
                yield return null;
            }
            yield return a.FlyDown(x, y, 100, a.Z, "fly", 7, null, 1);
            if (swims) { (a.Floats, a.Shadow) = (true, 0); a.Stage.Splash(x, y, 0.15f); }
            while (!a.Scared && !a.Stage.Over)
            {
                double r = Rng.NextDouble();
                if (swims)
                {
                    if (r >= 0.7) Sounds.At("gull", a.X, a.Y, 0.3f);
                    yield return a.Do(r < 0.7 ? "float" : "floatlook", 80, 200);
                    double nx = a.X + R(-16, 16);
                    if (!a.Scared && Ways.Afloat(nx, a.Y)) { yield return a.Go(nx, a.Y, 0.14, "float", 0); a.Stage.Ring(a.X, a.Y); }
                }
                else if (r < 0.35) yield return a.Do("stand", 60, 140);
                else if (r < 0.55)
                {
                    Sounds.At("gull", a.X, a.Y, 0.3f);
                    yield return a.Do("cry", 40, 70);
                }
                else if (r < 0.8) yield return a.Do("preen", 70, 130);
                else
                {
                    double nx = a.X + R(-20, 20), ny = a.Y + R(-6, 6);
                    if (Ways.Stand(nx, ny)) yield return a.Go(nx, ny, 0.35, "walk", 9);
                }
            }
            a.Right = a.Scared ? a.X > a.Danger.X : Half;
            (a.Floats, a.Shadow) = (false, 11);
            if (swims) a.Stage.Splash(a.X, a.Y, 0.15f);
            a.Set("takeoff");
            yield return a.Hold(6, calm: true);
            yield return a.FlyOff("fly", 6, 0.8, 1.7);
        }
    }

    // ------------------------------------------------------------------ the fields

    /// <summary>The skylark: straight up out of the grass, singing, a dot in the sky; then it drops like a stone.</summary>
    public static bool Skylark(Stage s)
    {
        if (!Ways.Come(8, 56, false, out double x, out double y, out var from, out var way, out _))
            return false;
        var a = s.Add("lark", from.X, from.Y);
        a.Shadow = 8;
        a.Lives(Rise(a, way));
        return true;

        static IEnumerator Rise(Actor a, List<(double X, double Y)> way)
        {
            foreach (var p in way)
                while (Math.Abs(p.X - a.X) + Math.Abs(p.Y - a.Y) > 6)
                {
                    double dx = p.X - a.X, dy = p.Y - a.Y, d = Math.Sqrt(dx * dx + dy * dy);
                    yield return a.Leap(a.X + dx / d * 6, a.Y + dy / d * 6, 2.6, 9, "hop");
                    a.Set("stand");
                    yield return a.Hold(3, 8, calm: true);
                }
            for (int turn = 0; turn < 3 && !a.Stage.Over; turn++)
            {
                a.Shy = 40;
                a.Scared = false;
                yield return a.Do("look", 60, 160);
                a.Shy = 0;
                a.Set("crouch");
                yield return a.Hold(8, calm: true);
                double x0 = a.X, top = R(100, 128);
                a.Set("fly", 2);
                for (int i = 0; a.Z < top; i++)
                {
                    a.Z += Math.Min(0.55, 0.1 + i * 0.01);
                    a.X = x0 + Math.Sin(i * 0.03) * 5;
                    if (i == 20) Sounds.At("lark", a.X, a.Y - a.Z, 0.35f);   // (it sings all the way up, and up there)
                    yield return null;
                }
                for (int i = 0; i < 260; i++) { a.Z = top + Math.Sin(i * 0.06) * 4; a.X += Math.Sin(i * 0.021) * 0.12; if (i == 40) Sounds.At("lark", a.X, a.Y - a.Z, 0.35f); yield return null; }
                a.Show(3);
                for (double vz = 0.4; a.Z > 10; vz = Math.Min(3.2, vz + 0.05)) { a.Z -= vz; yield return null; }
                a.Set("land");
                for (; a.Z > 0; a.Z = Math.Max(0, a.Z - 0.6)) yield return null;
                a.Z = 0;
            }
            a.Right = Half;
            yield return a.FlyOff("fly", 3);
        }
    }

    /// <summary>Birds of the ground that would rather run than fly (partridges in a covey, a pheasant): off through the
    /// grass, heads down; hard pressed, they burst into the air with a great noise of wings.</summary>
    public static bool Runners(Stage s, string kind, int least, int most, double walk, int walkBeat, int half = 8)
    {
        if (!Ways.Come(half, 72, false, out double cx, out double cy, out var from, out var way, out _))
            return false;
        int n = RI(least, most);
        for (int i = 0; i < n; i++)
        {
            var a = s.Add(kind, from.X, from.Y);
            if (a.Sheet == null) return false;
            (a.Shy, a.Shadow) = (52, a.Sheet.W < 22 ? 10 : 15);
            double ox = i == 0 ? 0 : R(-20, 20), oy = i == 0 ? 0 : R(-10, 10);
            if (!Ways.Stand(way[^1].X + ox, way[^1].Y + oy)) (ox, oy) = (0, 0);
            var mine = way.Select((p, k) => k == way.Count - 1 ? (p.X + ox, p.Y + oy) : p).ToList();
            a.Lives(Peck(a, mine, i * 22, walk, walkBeat));
        }
        return true;

        static IEnumerator Peck(Actor a, List<(double X, double Y)> way, int wait, double walk, int beat)
        {
            yield return a.Hold(wait, calm: true);
            yield return a.Go(way, walk, "walk", beat);
            while (!a.Scared && !a.Stage.Over)
            {
                double r = Rng.NextDouble();
                if (r < 0.5) for (int j = RI(2, 4); j > 0 && !a.Scared; j--) { yield return a.Do("peck", 10, 18); yield return a.Do("stand", 10, 24); }
                else if (r < 0.75) yield return a.Do("stand", 50, 110);
                else
                {
                    double nx = a.X + R(-26, 26), ny = a.Y + R(-10, 10);
                    if (Ways.Stand(nx, ny)) yield return a.Go(nx, ny, walk, "walk", beat);
                }
            }
            if (!a.Scared)
            {
                yield return Leave(a, w => a.Go(w, walk, "walk", beat, calm: true));
                yield break;
            }
            a.Stage.Alarm = true;
            yield return a.Do("crouch", 6, 26, calm: true);
            var (dx, dy) = a.Danger;
            var off = Ways.Out(a.X, a.Y, dx, dy);
            a.Right = a.X > dx;
            if (off != null)
            {
                // a run first; close on their heels, up they go
                Actor me = a;
                var run = a.Go(off, 1.5, a.Sheet.Has("run") ? "run" : "walk", 2, calm: true);
                while (run.MoveNext())
                {
                    if (Near(me, 34)) break;
                    yield return null;
                }
                if (!a.OnScreen) yield break;
            }
            Sounds.At("wings", a.X, a.Y, 0.9f);
            a.Set("burst");
            double vx = 0.8, vz = 1.4;
            while (a.OnScreen)
            {
                a.X += a.Right ? vx : -vx;
                a.Z += vz;
                vx = Math.Min(2.4, vx + 0.06);
                vz = Math.Max(0.35, vz - 0.03);
                a.Show(a.T / 2 % 2 == 0 ? 0 : 1);
                yield return null;
            }
        }
    }
}

// ---------------------------------------------------------------------- the sky

/// <summary>Birds crossing the sky, one alone, a few, a band: in a V, a slanting line, side by side, one after the other
/// or loose; on a straight way, a wide curve or rising and falling; beating their wings or gliding between two beats,
/// each in its own time; their shadows run over the ground.</summary>
internal sealed class Passing : IAct
{
    private static readonly Random s_rng = new();
    public string[] Kinds;
    public int Least = 1, Most = 3;
    public double Speed = 1.2;
    public int Height = 50, Flap = 5;
    /// <summary>Low and quick, swooping over the land (swallows).</summary>
    public bool Swoops;
    /// <summary>Only in a V or a slanting line (geese, cranes).</summary>
    public bool Skein;
    /// <summary>The way they go is not regular (bats).</summary>
    public bool Erratic;
    public bool Glides = true;
    /// <summary>High up at night: no shadow.</summary>
    public bool NoShadow;
    public string Sound;
    public float Volume = 0.35f;
    /// <summary>How many bands in turn, and the frames between two.</summary>
    public int Bands = 1, Between = 260;
    private sealed class One { public Sheet Sheet; public double Ahead, Side, Z, Phase, X, Y; public int Beat; public bool Right, Shown; }
    private readonly List<One> _birds = new();
    private double _x, _y, _heading, _turn, _speed, _height, _wave, _wavePhase, _waveRate;
    private int _t, _band, _wait;

    public bool Begin()
    {
        if (Kinds.Any(k => Sheet.Get(k) == null))
            return false;
        _band = 0;
        Band();
        return true;
    }

    private void Band()
    {
        _birds.Clear();
        var v = Game.World.View;
        int n = s_rng.Next(Least, Most + 1);
        int shape = Skein ? (s_rng.Next(3) == 0 ? 2 : 1) : n == 1 || Erratic ? 0 : s_rng.Next(5);   // 0 loose, 1 V, 2 slanting, 3 abreast, 4 one after the other
        double angle = s_rng.Next(10) switch
        {
            < 6 => (s_rng.NextDouble() - 0.5) * 0.4,
            _ => (s_rng.Next(2) * 2 - 1) * (0.3 + s_rng.NextDouble() * 0.4),   // (their pictures are side views: never straight up or down)
        };
        if (s_rng.Next(2) == 0) angle = Math.PI - angle;
        _heading = angle;
        _speed = Speed * (0.85 + s_rng.NextDouble() * 0.3);
        _turn = Swoops || Erratic ? 0 : s_rng.Next(3) == 0 ? (s_rng.NextDouble() - 0.5) * 0.002 : 0;
        _wave = Swoops ? 9 : s_rng.Next(3) == 0 ? 4 + s_rng.NextDouble() * 6 : 0;
        _wavePhase = s_rng.NextDouble() * Math.Tau;
        _waveRate = Swoops ? 0.05 : 0.015 + s_rng.NextDouble() * 0.02;
        _height = Height * (0.8 + s_rng.NextDouble() * 0.4);
        _t = 0;
        double cx = v.X + v.Width * (0.3 + s_rng.NextDouble() * 0.4), cy = v.Y + v.Height * (0.25 + s_rng.NextDouble() * 0.5);
        double back = Math.Sqrt(v.Width * v.Width + v.Height * v.Height) / 2 + 50;
        _x = cx - Math.Cos(_heading) * back;
        _y = cy - Math.Sin(_heading) * back + _height;
        double size = Sheet.Get(Kinds[0]).W, gap = size * (0.85 + s_rng.NextDouble() * 0.35), open = 0.45 + s_rng.NextDouble() * 0.3;
        for (int i = 0; i < n; i++)
        {
            int rank = (i + 1) / 2, side = i % 2 == 0 ? 1 : -1;
            (double ahead, double across) = shape switch
            {
                1 => (-rank * gap, side * rank * gap * open),
                2 => (-i * gap * 0.85, i * gap * 0.5),
                3 => (s_rng.NextDouble() * 6, (i - (n - 1) / 2.0) * gap * 0.9),
                4 => (-i * gap * 1.25, (s_rng.NextDouble() - 0.5) * 6),
                _ => (-s_rng.NextDouble() * gap * (1 + n * 0.8), (s_rng.NextDouble() - 0.5) * gap * (1 + n * 0.5)),
            };
            _birds.Add(new One { Sheet = Sheet.Get(Kinds[s_rng.Next(Kinds.Length)]), Ahead = ahead, Side = across, Z = s_rng.Next(-4, 5), Phase = s_rng.NextDouble() * Math.Tau, Beat = s_rng.Next(80), Right = Math.Cos(angle) > 0 });
        }
    }

    public bool Step(bool running)
    {
        if (_wait > 0)
        {
            if (running && --_wait == 0) Band();
            return true;
        }
        if (running)
        {
            _t++;
            _heading += _turn;
            _wavePhase += _waveRate;
            _x += Math.Cos(_heading) * _speed;
            _y += Math.Sin(_heading) * _speed;
            if (Sound != null && _t % 190 == 100 && s_rng.Next(3) > 0)
                Sounds.At(Sound, _x, _y - _height, Volume);
        }
        double c = Math.Cos(_heading), s = Math.Sin(_heading);
        bool any = false;
        foreach (var b in _birds)
        {
            // each a little loose in its place, the swoops running down the line
            double lag = Swoops ? b.Ahead * 0.05 : 0;
            double ahead = b.Ahead + Math.Sin(_t * 0.03 + b.Phase) * 2, across = b.Side + Math.Cos(_t * 0.023 + b.Phase) * 2;
            double x = _x + c * ahead - s * across, y = _y + s * ahead + c * across + (Swoops ? Math.Sin(x * 0.017 + b.Phase) * 12 : 0);
            double z = Math.Max(6, _height + Math.Sin(_wavePhase + lag) * _wave + b.Z);
            if (Erratic)
            {
                // a bat: a jerk aside, a drop, a hook back, never the same line twice
                x += Math.Sin(_t * 0.061 + b.Phase * 3) * 22 + Math.Sin(_t * 0.17 + b.Phase) * 6;
                y += Math.Sin(_t * 0.083 + b.Phase * 2) * 18;
                z += Math.Sin(_t * 0.13 + b.Phase) * 8;
            }
            if (Math.Abs(x - b.X) > 0.25 && _t > 1) b.Right = x > b.X;
            (b.X, b.Y) = (x, y);
            int cycle = _t + b.Beat, w = b.Sheet.W;
            bool glide = Glides && cycle % 96 >= 56;
            int f = glide ? b.Sheet.Pose("fly")[Swoops ? 3 : 1] : b.Sheet.Pose("fly")[cycle / Flap % 4];
            double by = glide ? 0 : cycle / Flap % 4 == 2 ? -1 : 0;   // the body lifts as the wings beat down
            bool off = Screen.Off(x - w / 2.0, y - z - w / 2.0, w, w) && (NoShadow || Screen.Off(x - 8, y - 4, 16, 8));
            if (!off) b.Shown = true;
            if (!off || !b.Shown && _t < 60 * 40) any = true;
            if (!NoShadow) Art.Shade((int)x, (int)y, z, w * 6 / 10);
            if (Erratic && !off) Actor.Moon(x, y - z, w * 0.8, 0.5);
            Game.Graphics.DrawWorldInFront(b.Sheet.Image, f, (int)x - w / 2, (int)(y - z + by) - b.Sheet.H / 2, 3, b.Right);
        }
        if (any && _t < 60 * 60)
            return true;
        if (++_band >= Bands)
            return false;
        _wait = s_rng.Next(Between / 2, Between * 3 / 2);
        return true;
    }

    public void End() => _birds.Clear();
}

/// <summary>A bird of prey seen from above on its wide rings, leaning into the turn, hardly a beat of its wings; its
/// shadow, its own shape, wheeling over the ground.</summary>
internal sealed class Soaring : IAct
{
    private static readonly Random s_rng = new();
    public string Kind;
    public int Least = 1, Most = 1, Height = 80, Radius = 58, Seconds = 26;
    /// <summary>What it cries now and then from up there (null: silent).</summary>
    public string Cry;
    private sealed class One { public double A, R, Z, V, Drift; public int Beat; }
    private readonly List<One> _birds = new();
    private double _cx, _cy, _vx, _vy;
    private int _t, _phase;   // 0 coming, 1 on its rings, 2 going

    public bool Begin()
    {
        if (Sheet.Get(Kind) == null)
            return false;
        _birds.Clear();
        var v = Game.World.View;
        double tx = v.X + v.Width * (0.35 + s_rng.NextDouble() * 0.3), ty = v.Y + v.Height * (0.35 + s_rng.NextDouble() * 0.3) + Height;
        bool right = s_rng.Next(2) == 0;
        _cx = right ? v.X - Radius - 60 : v.X + v.Width + Radius + 60;
        _cy = ty + s_rng.Next(-30, 31);
        double d = Math.Max(1, Math.Abs(tx - _cx));
        (_vx, _vy) = ((tx - _cx) / d * 0.6, (ty - _cy) / d * 0.6);
        int n = s_rng.Next(Least, Most + 1);
        for (int i = 0; i < n; i++)
            _birds.Add(new One
            {
                A = s_rng.NextDouble() * Math.Tau, R = Radius * (0.75 + s_rng.NextDouble() * 0.45), Z = Height + i * 14 + s_rng.Next(-4, 5),
                V = (0.012 + s_rng.NextDouble() * 0.004) * (s_rng.Next(2) * 2 - 1), Drift = s_rng.NextDouble() * Math.Tau, Beat = s_rng.Next(300),
            });
        (_t, _phase) = (0, 0);
        return true;
    }

    public bool Step(bool running)
    {
        var v = Game.World.View;
        if (running)
        {
            _t++;
            if (_phase == 0 && Math.Abs(_cx - (v.X + v.Width / 2.0)) < v.Width * 0.22) (_phase, _t) = (1, 0);
            if (_phase == 1 && _t > Seconds * 60) (_phase, _vx, _vy) = (2, (s_rng.Next(2) * 2 - 1) * 0.8, (s_rng.NextDouble() - 0.5) * 0.4);
            if (_phase != 1) (_cx, _cy) = (_cx + _vx, _cy + _vy);
            else (_cx, _cy) = (_cx + Math.Sin(_t * 0.004) * 0.12, _cy + Math.Cos(_t * 0.003) * 0.08);
            foreach (var b in _birds) b.A += b.V;
            if (Cry != null && _phase == 1 && _t % 560 == 90)
                Sounds.At(Cry, _cx, _cy - Height, 0.3f);
        }
        bool seen = false;
        var sheet = Sheet.Get(Kind);
        foreach (var b in _birds)
        {
            double r = b.R * (1 + 0.12 * Math.Sin(_t * 0.007 + b.Drift));
            double x = _cx + Math.Cos(b.A) * r, y = _cy + Math.Sin(b.A) * r * 0.62;
            double vx = -Math.Sin(b.A) * r * b.V + (_phase == 1 ? 0 : _vx), vy = Math.Cos(b.A) * r * 0.62 * b.V + (_phase == 1 ? 0 : _vy);
            var (turn, flip) = sheet.Toward(vx, vy);
            // it leans to the inside of its ring; one slow beat now and then
            bool inner = b.V > 0 != flip;
            string pose = (_t + b.Beat) % 340 < 14 ? "beat" : inner ? "leanright" : "leanleft";
            int f = sheet.Pose(pose)[0] * sheet.Turns + turn, w = sheet.W;
            Art.OnGround(sheet.Shape, f, (int)x - w / 2, (int)y - w / 2, flip);
            Game.Graphics.DrawWorldInFront(sheet.Image, f, (int)x - w / 2, (int)(y - b.Z) - w / 2, 3, flip);
            if (!Screen.Off(x, y - b.Z, w / 2.0) || !Screen.Off(x, y, w / 2.0)) seen = true;
        }
        return _phase < 2 || seen;
    }

    public void End() => _birds.Clear();
}

/// <summary>Starlings at dusk: a hundred of them as one body, folding, stretching, turning dark and thin, over the land
/// and away.</summary>
internal sealed class Murmuration : IAct
{
    private static readonly Random s_rng = new();
    private ModImage _bird;
    public int Many = 110;
    public uint Color = Art.Rgb(40, 32, 48);
    /// <summary>Insects, not birds: smaller, quicker, lower (a cloud of locusts).</summary>
    public bool Tiny;
    private readonly List<(double U, double V, double W, int Beat)> _birds = new();
    private double _dir;
    private int _t;
    private int Lasts => Tiny ? 60 * 15 : 60 * 26;

    public bool Begin()
    {
        Dictionary<char, uint> ink = new() { ['k'] = Color };
        _bird ??= Tiny ? ModImage.Strip(Art.Make(new[] { "k..", ".kk" }, ink), Art.Make(new[] { "...", "kkk" }, ink), Art.Make(new[] { "...", ".kk" }, ink))
            : ModImage.Strip(Art.Make(new[] { "k...k", ".kkk.", "..k.." }, ink), Art.Make(new[] { ".....", "kkkkk", "..k.." }, ink), Art.Make(new[] { ".....", ".kkk.", "k.k.k" }, ink));
        _birds.Clear();
        for (int i = 0; i < Many; i++)
        {
            // a ball of them, thicker at its heart
            double r = Math.Pow(s_rng.NextDouble(), 0.7), a = s_rng.NextDouble() * Math.Tau, h = s_rng.NextDouble() * 2 - 1;
            _birds.Add((Math.Cos(a) * r, Math.Sin(a) * r, h, s_rng.Next(12)));
        }
        _dir = s_rng.Next(2) * 2 - 1;
        _t = 0;
        return true;
    }

    public bool Step(bool running)
    {
        if (running) _t++;
        var v = Game.World.View;
        double u = (double)_t / Lasts, reach = v.Width / 2.0 + 190;
        // in from one side, a long dance over the middle, out of the other
        double ease = u < 0.25 ? u / 0.25 * 0.42 : u > 0.75 ? 0.58 + (u - 0.75) / 0.25 * 0.42 : 0.42 + (u - 0.25) / 0.5 * 0.16;
        double cx = v.X + v.Width / 2.0 + _dir * (ease * 2 - 1) * reach + Math.Sin(_t * 0.011) * 46, cy = v.Y + v.Height * 0.4 + Math.Sin(_t * 0.017) * 30;
        foreach (var b in _birds)
        {
            // the wave that runs through them: each a moment after the one before it
            double t = _t - b.U * 26 - b.W * 8, a = t * 0.021, thin = 0.55 + 0.45 * Math.Sin(t * 0.027), wide = 1.5 - thin * 0.6;
            double x = b.U * 74 * wide * Math.Cos(a * 0.6) - b.V * 40 * Math.Sin(a * 0.6), y = b.V * 40 * thin + b.U * 26 * Math.Sin(a) + b.W * 11 * thin;
            int f = (_t + b.Beat) / 3 % 4;
            Game.Graphics.DrawWorldInFront(_bird, f == 3 ? 1 : f, (int)(cx + x), (int)(cy + y), 3);
        }
        return _t < Lasts;
    }

    public void End() => _birds.Clear();
}
