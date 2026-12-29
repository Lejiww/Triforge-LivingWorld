using System.Collections;
using Triforge.Api;

namespace LivingWorld.Life;

// The animals of the ground: how each one walks, runs, what it does when left in peace, how it takes fright.
internal static partial class Lives
{
    /// <summary>The ways of an animal that comes, stays about its place doing one thing after another, and goes.</summary>
    internal sealed class Beast
    {
        public string Sheet;
        public int Half = 8, Shadow = 10, Shy = 44;
        /// <summary>Its walk: pace (pixels a frame) and frames of the game each picture of it shows; its run.</summary>
        public double Walk = 0.5, Run = 1.9;
        public int WalkBeat = 9, RunBeat = 4;
        public string WalkPose = "walk", RunPose = "walk";
        /// <summary>It goes in bounds, that high (a hare, a squirrel, a stoat).</summary>
        public double Bounds;
        /// <summary>It gets away in great leaps, that high (a doe, a chamois).</summary>
        public double Leaps;
        /// <summary>What it does when left in peace: the pose, how long, its pictures' beat (0: still), how often.</summary>
        public (string Pose, int Least, int Most, int Beat, int Often)[] Acts;
        /// <summary>The pose it takes a moment when something moves, before it runs.</summary>
        public string Alert;
        /// <summary>How far round its place it wanders (0: it stays).</summary>
        public int Roams = 26;
        /// <summary>It may come out from under the trees.</summary>
        public bool Cover;
        /// <summary>It comes down the cliffs where no path leads, and goes up them again (a chamois).</summary>
        public bool Climbs;
        public Action<Actor> Dress;
    }

    // Away from what frightens it (or simply off, its time up), until past the screen: tries again from where it is as
    // long as it is seen; shut in, back where it came from.
    private static IEnumerator Leave(Actor a, Func<List<(double X, double Y)>, IEnumerator> run, (double X, double Y)? home = null, bool hidden = false, bool water = false)
    {
        for (int tries = 0; tries < 12 && a.OnScreen; tries++)
        {
            List<(double X, double Y)> way = null;
            if (hidden && home is { } h)
                way = Ways.Way(a.X, a.Y, h.X, h.Y, water);
            if (way != null)
            {
                yield return run(way);
                yield break;   // behind its tree again
            }
            var (dx, dy) = a.Danger;
            way = Ways.Out(a.X, a.Y, dx, dy, water);
            if (way == null && home is { } from)
                way = Ways.Way(a.X, a.Y, from.X, from.Y, water);
            if (way == null)
                yield return a.Hold(20, calm: true);
            else
                yield return run(way);
        }
    }

    /// <summary>A few animals of a kind about a place.</summary>
    public static bool Animals(Stage s, Beast b, int least, int most, int spread = 30)
    {
        bool climbs = false;
        if (!Ways.Come(b.Half, 72, b.Cover, out double cx, out double cy, out _, out _, out _) && !(climbs = b.Climbs && Ways.Land(b.Half, 72, out cx, out cy)))
            return false;
        int n = RI(least, most);
        var homes = new List<(double X, double Y)>();
        for (int i = 0; i < n; i++)
            for (int tries = 0; tries < 14; tries++)
            {
                double x = i == 0 && tries == 0 ? cx : cx + R(-spread, spread), y = i == 0 && tries == 0 ? cy : cy + R(-spread * 0.5, spread * 0.5);
                if (!Ways.Room(x, y, b.Half) || homes.Any(h => Math.Abs(h.X - x) < b.Half * 2 + 6 && Math.Abs(h.Y - y) < 14)) continue;
                if (!Ways.In(x, y, b.Cover, out var from, out var way, out bool hidden))
                {
                    if (!climbs) continue;
                    // no path leads there: down the rocks from above the screen, leap by leap
                    from = (x + R(-50, 50), Game.World.View.Y - 40);
                    way = new() { (x, y) };
                }
                var a = s.Add(b.Sheet, from.X, from.Y);
                if (a.Sheet == null) return false;
                (a.Shy, a.Shadow, a.Right) = (b.Shy, b.Shadow, x > from.X);
                homes.Add((x, y));
                b.Dress?.Invoke(a);
                a.Lives(Stay(a, b, way, x, y, from, hidden, i * RI(30, 70), climbs));
                break;
            }
        return s.All.Count > 0;
    }

    private static IEnumerator Travel(Actor a, Beast b, List<(double X, double Y)> way, bool fast, bool calm) =>
        b.Bounds > 0 ? a.Bound(way, fast ? b.Run : b.Walk, fast ? b.Bounds * 1.4 : b.Bounds, calm, b.RunPose) :
        fast && b.Leaps > 0 ? Leaping(a, b, way) :
        a.Go(way, fast ? b.Run : b.Walk, fast ? b.RunPose : b.WalkPose, fast ? b.RunBeat : b.WalkBeat, calm);

    // in great leaps, a touch of the ground between two
    private static IEnumerator Leaping(Actor a, Beast b, List<(double X, double Y)> way)
    {
        foreach (var (px, py) in way)
        {
            double sx = a.X, sy = a.Y, d = Math.Sqrt((px - sx) * (px - sx) + (py - sy) * (py - sy));
            int n = Math.Max(1, (int)Math.Round(d / 30));
            for (int i = 1; i <= n; i++)
            {
                yield return a.Leap(sx + (px - sx) * i / n, sy + (py - sy) * i / n, b.Leaps, 22, "leap");
                a.Set(a.Sheet.Has("landing") ? "landing" : "stand");
                yield return a.Hold(4, calm: true);
            }
        }
    }

    private static IEnumerator Stay(Actor a, Beast b, List<(double X, double Y)> way, double hx, double hy, (double, double) from, bool hidden, int wait, bool climbed)
    {
        var s = a.Stage;
        a.Set(b.Acts[0].Pose);
        yield return a.Hold(wait, calm: true);
        yield return climbed ? Leaping(a, b, way) : Travel(a, b, way, false, false);
        int all = b.Acts.Sum(x => x.Often) + (b.Roams > 0 ? 3 : 0);
        while (!a.Scared && !s.Over)
        {
            int pick = Rng.Next(all);
            foreach (var act in b.Acts)
            {
                if ((pick -= act.Often) >= 0) continue;
                if (Rng.Next(4) == 0) a.Right = !a.Right;
                yield return a.Do(act.Pose, act.Least, act.Most, act.Beat);
                break;
            }
            if (pick >= 0)
            {
                double nx = hx + R(-b.Roams, b.Roams), ny = hy + R(-b.Roams * 0.4, b.Roams * 0.4);
                bool toLink = Math.Abs(nx - Game.Link.X - 8) < b.Shy && Math.Abs(ny - Game.Link.Y - 20) < b.Shy;
                if (!toLink && Ways.Room(nx, ny, b.Half) && Ways.Way(a.X, a.Y, nx, ny) is { } stroll)
                    yield return Travel(a, b, stroll, false, false);
            }
        }
        if (a.Scared && b.Alert != null)
        {
            a.Right = a.Danger.X > a.X;   // it looks at him first
            a.Set(b.Alert);
            yield return a.Hold(b.Bounds > 0 ? 8 : 18, calm: true);
        }
        bool flees = a.Scared;
        if (climbed)
            yield return Leaping(a, b, new() { (a.X + R(-40, 40), Game.World.View.Y - 50) });
        else
            yield return Leave(a, w => Travel(a, b, w, flees, true), from, hidden);
    }

    // ------------------------------------------------------------------ the kinds

    public static readonly Beast Fox = new()
    {
        Sheet = "fox", Half = 12, Shadow = 16, Shy = 50, Walk = 0.62, Run = 2.1, WalkBeat = 8, Alert = "alert", Roams = 50,
        Acts = new[] { ("stand", 30, 70, 0, 3), ("sniff", 40, 90, 0, 4), ("sit", 130, 260, 0, 3), ("alert", 40, 70, 0, 1) },
    };

    public static readonly Beast Fennec = new()
    {
        Sheet = "fennec", Half = 10, Shadow = 13, Shy = 52, Walk = 0.6, Run = 2.2, WalkBeat = 7, Alert = "alert", Roams = 40,
        Acts = new[] { ("stand", 40, 90, 0, 3), ("sit", 110, 220, 0, 2), ("dig", 50, 100, 0, 3), ("alert", 40, 70, 0, 1) },
    };

    public static readonly Beast Badger = new()
    {
        Sheet = "badger", Half = 12, Shadow = 17, Shy = 40, Walk = 0.36, Run = 1.3, WalkBeat = 11, RunBeat = 5, Alert = "stand", Roams = 44,
        Acts = new[] { ("root", 60, 130, 0, 4), ("dig", 60, 120, 0, 3), ("stand", 30, 60, 0, 2), ("sit", 90, 160, 0, 1) },
    };

    private static Beast Stoat(string sheet) => new()
    {
        Sheet = sheet, Shadow = 11, Shy = 46, Walk = 1.3, Run = 2.6, Bounds = 3.4, RunPose = "run", Alert = "up", Roams = 60,
        Acts = new[] { ("up", 60, 120, 0, 4), ("face", 40, 90, 0, 2), ("sniff", 30, 60, 0, 2), ("flat", 30, 70, 0, 1) },
    };
    public static readonly Beast BrownStoat = Stoat("stoat"), Ermine = Stoat("ermine");

    private static Beast Hare(string sheet, int shy = 50) => new()
    {
        Sheet = sheet, Shadow = 12, Shy = shy, Walk = 0.95, Run = 2.6, Bounds = 4, RunPose = "run", Alert = "up", Roams = 30,
        Acts = new[] { ("eat", 60, 140, 0, 6), ("up", 60, 130, 0, 3), ("wash", 50, 90, 0, 2), ("sit", 40, 90, 0, 3) },
    };
    public static readonly Beast BrownHare = Hare("hare"), WhiteHare = Hare("whitehare", 64);
    public static readonly Beast ShadowHare = Hare("shadowhare", 60);

    public static readonly Beast Squirrel = new()
    {
        Sheet = "squirrel", Shadow = 9, Shy = 44, Walk = 1.1, Run = 2.3, Bounds = 3.6, RunPose = "run", Alert = "alert", Roams = 34, Cover = true,
        Acts = new[] { ("eat", 60, 130, 0, 5), ("dig", 40, 80, 0, 4), ("sit", 30, 70, 0, 2), ("alert", 30, 60, 0, 2) },
    };

    public static readonly Beast Mouse = new()
    {
        Sheet = "mouse", Shadow = 7, Shy = 34, Walk = 0.9, Run = 1.8, WalkBeat = 4, RunBeat = 2, WalkPose = "run", RunPose = "run", Roams = 40, Cover = true,
        Acts = new[] { ("eat", 60, 120, 0, 4), ("sniff", 30, 60, 0, 3), ("wash", 40, 80, 0, 2), ("sit", 20, 50, 0, 2) },
    };

    public static readonly Beast Chamois = new()
    {
        Sheet = "chamois", Half = 12, Shadow = 18, Shy = 56, Walk = 0.5, Run = 1.6, WalkBeat = 9, Leaps = 12, Alert = "stand", Roams = 30, Climbs = true,
        Acts = new[] { ("graze", 90, 180, 0, 4), ("stand", 80, 150, 0, 3), ("lie", 220, 340, 0, 1) },
    };

    public static readonly Beast Tortoise = new()
    {
        Sheet = "tortoise", Shadow = 13, Shy = 0, Walk = 0.11, WalkBeat = 16, Roams = 30,
        Acts = new[] { ("eat", 120, 240, 0, 4), ("look", 80, 160, 0, 3) },
    };

    // ------------------------------------------------------------------ those with ways of their own

    /// <summary>A hedgehog trotting about, nose to the ground; at a step too near it rolls up, waits, peeps out, goes on.</summary>
    public static bool Hedgehog(Stage s)
    {
        if (!Ways.Come(8, 60, true, out double x, out double y, out var from, out var way, out bool hidden))
            return false;
        var a = s.Add("hedgehog", from.X, from.Y);
        (a.Shy, a.Shadow) = (34, 12);
        a.Lives(Roam(a, way, x, y, from, hidden));
        return true;

        static IEnumerator Roam(Actor a, List<(double X, double Y)> way, double hx, double hy, (double, double) from, bool hidden)
        {
            while (true)
            {
                yield return a.Go(way, 0.28, "walk", 9);
                if (!a.Scared) yield return a.Do(Half ? "sniff" : "dig", 50, 120);
                if (a.Scared)
                {
                    a.Set("half");
                    yield return a.Hold(7, calm: true);
                    a.Set("ball");
                    a.Scared = false;
                    for (int i = 0; i < 100 || Near(a, 42); i++)
                    {
                        // it breathes, quivers as he comes closer
                        a.Z = i % 40 < 3 ? 1 : 0;
                        yield return null;
                    }
                    a.Z = 0;
                    a.Set("half");
                    yield return a.Hold(30, calm: true);
                    a.Set("sniff");
                    yield return a.Hold(50, calm: true);
                }
                if (a.Stage.Over) break;
                double nx = hx + R(-60, 60), ny = hy + R(-34, 34);
                way = Ways.Stand(nx, ny) ? Ways.Way(a.X, a.Y, nx, ny) ?? new() : new();
            }
            a.Shy = 0;
            yield return Leave(a, w => a.Go(w, 0.34, "walk", 8, calm: true), from, hidden);
        }
    }

    /// <summary>Snails after the rain: they stretch, draw up, stretch again; touched by a shadow they shut themselves in.</summary>
    public static bool Snails(Stage s, int least, int most)
    {
        for (int i = RI(least, most); i > 0; i--)
            if (Ways.Come(8, 36, true, out double x, out double y, out var from, out _, out bool hidden))
            {
                // too slow to be waited for: it is already well on its way, just past the screen's edge or under a tree
                var a = s.Add("snail", from.X, from.Y);
                (a.Shy, a.Right) = (18, x > from.X);
                a.Lives(Crawl(a, x, y, hidden));
            }
        return s.All.Count > 0;

        static IEnumerator Crawl(Actor a, double tx, double ty, bool hidden)
        {
            var way = Ways.Way(a.X, a.Y, tx, ty) ?? new() { (tx, ty) };
            while (!a.Stage.Over)
            {
                foreach (var p in way)
                {
                    while (Math.Abs(p.X - a.X) + Math.Abs(p.Y - a.Y) > 1.5 && !a.Stage.Over)
                    {
                        // it stretches (its head goes on), draws up (its shell follows)
                        double dx = p.X - a.X, dy = p.Y - a.Y, d = Math.Max(0.1, Math.Sqrt(dx * dx + dy * dy));
                        if (Math.Abs(dx) > 1) a.Right = dx > 0;
                        a.Set("crawl");
                        for (int k = 0; k < 64 && !a.Fear(); k++)
                        {
                            a.Show(k / 16);
                            if (k >= 32) { a.X += dx / d * 0.09; a.Y += dy / d * 0.09; }
                            yield return null;
                        }
                        if (!a.Scared) continue;
                        a.Set("hide");
                        a.Scared = false;
                        for (int i = 0; i < 140 || Near(a, 24); i++) yield return null;
                    }
                }
                double nx = a.X + R(-40, 40), ny = a.Y + R(-20, 20);
                way = Ways.Stand(nx, ny) ? Ways.Way(a.X, a.Y, nx, ny) ?? new() : new();
                yield return a.Hold(40, calm: true);
            }
            // no hurry: it stays as long as it is seen
            a.Set("hide");
            while (a.OnScreen) yield return null;
        }
    }

    /// <summary>What scuttles close to the ground seen from above (a lizard, a rat's cousin): a dash, dead still, a dash.</summary>
    public static bool Darters(Stage s, string kind, int least, int most, double pace = 1.7, string still = "still", int shy = 44, Action<Actor> dress = null, Func<double, double, bool> where = null)
    {
        double cx = 0, cy = 0;
        if (!(where != null && Ways.Place((x, y) => Ways.Stand(x, y) && where(x, y), 28, 48, out cx, out cy)) && !Ways.Land(8, 48, out cx, out cy))
            return false;
        for (int i = RI(least, most); i > 0; i--)
        {
            double x = cx + R(-40, 40), y = cy + R(-22, 22);
            if (!Ways.Stand(x, y) || !Ways.In(x, y, true, out var from, out var way, out bool hidden))
                continue;
            var a = s.Add(kind, from.X, from.Y);
            a.Shy = shy;
            dress?.Invoke(a);
            a.Lives(Dart(a, way, x, y, pace, still, from, hidden, i * 40));
        }
        return s.All.Count > 0;

        static IEnumerator Dart(Actor a, List<(double X, double Y)> way, double hx, double hy, double pace, string still, (double, double) from, bool hidden, int wait)
        {
            yield return a.Hold(wait, calm: true);
            yield return a.Go(way, pace * 0.8, "run", 3);
            while (!a.Scared && !a.Stage.Over)
            {
                double r = Rng.NextDouble();
                yield return a.Do(r < 0.4 ? still : r < 0.7 && a.Sheet.Has("bask") ? "bask" : r < 0.85 && a.Sheet.Has("puff") ? "puff" : still, 60, 220);
                double nx = hx + R(-44, 44), ny = hy + R(-24, 24);
                if (!a.Scared && Ways.Stand(nx, ny) && Ways.Way(a.X, a.Y, nx, ny) is { } w)
                    yield return a.Go(w, pace, "run", 3);
            }
            bool flees = a.Scared;
            yield return Leave(a, w => a.Go(w, flees ? pace * 1.5 : pace * 0.7, "run", flees ? 2 : 4, calm: true), from, hidden);
        }
    }

    /// <summary>A snake sliding by; it coils up in the warmth, tastes the air, slides on when Link comes.</summary>
    public static bool Snake(Stage s, string kind, Action<Actor> dress = null, bool sidewinds = false)
    {
        if (!Ways.Come(10, 60, true, out double x, out double y, out var from, out var way, out bool hidden))
            return false;
        var a = s.Add(kind, from.X, from.Y);
        (a.Shy, a.Right) = (42, x > from.X);
        dress?.Invoke(a);
        a.Lives(Slide(a, way, from, hidden));
        return true;

        static IEnumerator Slide(Actor a, List<(double X, double Y)> way, (double, double) from, bool hidden)
        {
            yield return a.Go(way, 0.45, "slide", 7);
            while (!a.Scared && !a.Stage.Over)
            {
                yield return a.Do("coil", 140, 300);
                if (!a.Scared) yield return a.Do("rise", 50, 110);
                for (int i = 0; i < 3 && !a.Scared; i++)
                {
                    yield return a.Do("tongue", 8, 14);
                    yield return a.Do("rise", 12, 30);
                }
            }
            if (a.Scared) { a.Set("rise"); yield return a.Hold(14, calm: true); }
            bool flees = a.Scared;
            yield return Leave(a, w => a.Go(w, flees ? 1.1 : 0.5, "slide", flees ? 4 : 7, calm: true), from, hidden);
        }
    }

    /// <summary>A scorpion out on the sand: it walks, stops, and lifts its claws and its sting at whoever comes near.</summary>
    public static bool Scorpions(Stage s, string kind, int least, int most, Action<Actor> dress = null)
    {
        if (!Ways.Land(8, 56, out double cx, out double cy))
            return false;
        for (int i = RI(least, most); i > 0; i--)
        {
            double x = cx + R(-50, 50), y = cy + R(-26, 26);
            if (!Ways.Stand(x, y) || !Ways.In(x, y, true, out var from, out var way, out bool hidden)) continue;
            var a = s.Add(kind, from.X, from.Y);
            (a.Shy, a.Shadow) = (46, 10);
            dress?.Invoke(a);
            a.Lives(Walk(a, way, x, y, from, hidden));
        }
        return s.All.Count > 0;

        static IEnumerator Walk(Actor a, List<(double X, double Y)> way, double hx, double hy, (double, double) from, bool hidden)
        {
            while (true)
            {
                yield return a.Go(way, 0.34, "walk", 6);
                if (!a.Scared) yield return a.Do("still", 50, 130);
                if (a.Scared)
                {
                    // it faces him, claws up, and backs away
                    a.Scared = false;
                    for (int i = 0; i < 40 || Near(a, 50) && i < 500; i++)
                    {
                        double lx = Game.Link.X + 8;
                        a.Right = lx > a.X;
                        if (i % 46 < 36) a.Set("threat"); else a.Set("snap");
                        if (Near(a, 30) && Ways.Stand(a.X + (a.Right ? -2 : 2), a.Y)) a.X += a.Right ? -0.35 : 0.35;
                        yield return null;
                    }
                }
                if (a.Stage.Over) break;
                double nx = hx + R(-46, 46), ny = hy + R(-24, 24);
                way = Ways.Stand(nx, ny) ? Ways.Way(a.X, a.Y, nx, ny) ?? new() : new();
            }
            a.Shy = 0;
            yield return Leave(a, w => a.Go(w, 0.5, "walk", 5, calm: true), from, hidden);
        }
    }

    /// <summary>The dung beetle rolling its ball: a push, a slip, round it goes, a push again.</summary>
    public static bool DungBeetle(Stage s)
    {
        if (!Ways.Come(10, 48, false, out double x, out double y, out var from, out var way, out _))
            return false;
        var a = s.Add("dungbeetle", from.X, from.Y);
        a.Shadow = 15;
        a.Lives(Roll(a, way));
        return true;

        static IEnumerator Roll(Actor a, List<(double X, double Y)> way)
        {
            while (true)
            {
                foreach (var p in way)
                {
                    while (Math.Abs(p.X - a.X) + Math.Abs(p.Y - a.Y) > 2)
                    {
                        double dx = p.X - a.X, dy = p.Y - a.Y, d = Math.Max(0.1, Math.Sqrt(dx * dx + dy * dy));
                        if (Math.Abs(dx) > 1) a.Right = dx > 0;
                        a.Set("roll", 7);
                        for (int i = 0, n = RI(40, 130); i < n && Math.Abs(p.X - a.X) + Math.Abs(p.Y - a.Y) > 2; i++) { a.X += dx / d * 0.24; a.Y += dy / d * 0.24; yield return null; }
                        a.Beat = 0;
                        if (Rng.Next(3) == 0) yield return a.Hold(30, 80, calm: true);
                    }
                }
                if (a.Stage.Over || !a.OnScreen) break;
                double nx = a.X + (a.Right ? 1 : -1) * R(30, 80), ny = a.Y + R(-24, 24);
                way = Ways.Stand(nx, ny) ? Ways.Way(a.X, a.Y, nx, ny) ?? new() : new() { };
                if (way.Count == 0) { a.Right = !a.Right; yield return a.Hold(20, calm: true); }
            }
            yield return Leave(a, w => a.Go(w, 0.3, "roll", 7, calm: true));
        }
    }

    /// <summary>Caterpillars humping along, alone or nose to tail.</summary>
    public static bool Caterpillars(Stage s, string kind, int least, int most, double pace = 0.13, int beat = 11, int gap = 14, int shy = 0, Action<Actor> dress = null)
    {
        if (!Ways.Come(8, 48, true, out double x, out double y, out var from, out var way, out _))
            return false;
        int n = RI(least, most);
        double dx = way[0].X - from.X, dy = way[0].Y - from.Y, d = Math.Max(1, Math.Sqrt(dx * dx + dy * dy));
        for (int i = 0; i < n; i++)
        {
            var a = s.Add(kind, from.X - dx / d * gap * i, from.Y - dy / d * gap * i);
            a.Shy = shy;
            dress?.Invoke(a);
            var mine = new List<(double X, double Y)>(way);
            if (i > 0) mine.Insert(0, from);
            a.Lives(Crawl(a, mine, pace, beat, n));
        }
        return true;

        static IEnumerator Crawl(Actor a, List<(double X, double Y)> way, double pace, int beat, int many)
        {
            yield return a.Go(way, pace, "walk", beat);
            while (!a.Stage.Over && !a.Scared && many == 1)
            {
                a.Beat = 0;
                yield return a.Hold(40, 160);
                double nx = a.X + R(-50, 50), ny = a.Y + R(-24, 24);
                if (Ways.Stand(nx, ny) && Ways.Way(a.X, a.Y, nx, ny) is { } w) yield return a.Go(w, pace, "walk", beat);
            }
            bool flees = a.Scared;
            yield return Leave(a, w => a.Go(w, flees ? pace * 3 : pace * 1.5, "walk", flees ? beat / 3 + 1 : beat, calm: true));
        }
    }

    /// <summary>The doe and her fawn at the wood's edge: she grazes, lifts her head, he skips about her; at a sound both
    /// bound away, white rumps showing.</summary>
    public static bool Deer(Stage s)
    {
        if (!Ways.Come(14, 84, false, out double x, out double y, out var from, out var way, out _))
            return false;
        var doe = s.Add("doe", from.X, from.Y);
        double side = from.X > x ? 1 : -1;
        var fawn = s.Add("fawn", from.X + side * 20, from.Y);
        if (doe.Sheet == null || fawn.Sheet == null) return false;
        (doe.Shy, doe.Shadow, fawn.Shy, fawn.Shadow) = (62, 20, 54, 12);
        doe.Lives(Doe(doe, way, x, y, from));
        fawn.Lives(Fawn(fawn, doe, way, side, from));
        return true;

        static IEnumerator Doe(Actor a, List<(double X, double Y)> way, double hx, double hy, (double, double) from)
        {
            yield return a.Go(way, 0.44, "walk", 11);
            while (!a.Scared && !a.Stage.Over)
            {
                double r = Rng.NextDouble();
                if (r < 0.5) yield return a.Do("graze", 90, 180);
                else if (r < 0.72) yield return a.Do("chew", 50, 100);
                else if (r < 0.88) yield return a.Do("stand", 50, 100);
                else if (Ways.Room(hx + 12, hy, 14) || Ways.Room(hx - 12, hy, 14))
                {
                    double nx = hx + R(-18, 18), ny = hy + R(-7, 7);
                    if (Ways.Room(nx, ny, 14)) yield return a.Go(nx, ny, 0.36, "walk", 12);
                }
            }
            bool flees = a.Scared;
            if (flees)
            {
                a.Stage.Alarm = true;
                a.Right = a.Danger.X > a.X;
                a.Set("alert");
                yield return a.Hold(18, calm: true);
            }
            yield return Leave(a, w => flees ? Leaping(a, new Beast { Leaps = 9 }, w) : a.Go(w, 0.46, "walk", 11, calm: true), from);
        }

        static IEnumerator Fawn(Actor a, Actor doe, List<(double X, double Y)> way, double side, (double, double) from)
        {
            yield return a.Hold(24, calm: true);
            var mine = way.Select((p, i) => i == way.Count - 1 ? (p.X + side * 20, p.Y + 5) : p).ToList();
            if (!Ways.Stand(mine[^1].Item1, mine[^1].Item2)) mine[^1] = (way[^1].X, way[^1].Y + 6);
            yield return a.Go(mine, 0.46, "walk", 8);
            while (!a.Scared && !a.Stage.Over)
            {
                double r = Rng.NextDouble();
                if (r < 0.45) yield return a.Do("stand", 50, 120);
                else if (r < 0.75)
                {
                    double nx = doe.X + side * R(14, 28), ny = doe.Y + R(-2, 10);
                    if (Ways.Stand(nx, ny)) yield return a.Go(nx, ny, 0.5, "walk", 8);
                }
                else
                {
                    for (int j = 0, n = RI(1, 3); j < n && !a.Fear(); j++)   // skipping for nothing
                    {
                        double nx = a.X + (Half ? 6 : -6);
                        if (Ways.Stand(nx, a.Y)) yield return a.Leap(nx, a.Y, 4, 13);
                    }
                    yield return a.Do("stand", 20, 50);
                }
            }
            bool flees = a.Scared;
            yield return a.Hold(flees ? 6 : 50, calm: true);
            yield return Leave(a, w => flees ? a.Bound(w, 1.9, 6, calm: true, pose: "walk") : a.Go(w, 0.48, "walk", 8, calm: true), from);
        }
    }

    /// <summary>The great stag, once in a long while in the morning mist: he crosses, stops, looks at Link, bells, and goes
    /// his way without haste. He does not run.</summary>
    public static bool Stag(Stage s)
    {
        if (!Ways.Come(16, 72, false, out double x, out double y, out var from, out var way, out _))
            return false;
        var a = s.Add("stag", from.X, from.Y);
        a.Shadow = 26;
        a.Lives(Pass(a, way, from));
        return true;

        static IEnumerator Pass(Actor a, List<(double X, double Y)> way, (double, double) from)
        {
            yield return a.Go(way, 0.34, "walk", 14, calm: true);
            yield return a.Do("stand", 70, 100, calm: true);
            a.Right = Game.Link.X + 8 > a.X;
            yield return a.Do("face", 200, 260, calm: true);
            yield return a.Do("stand", 50, 80, calm: true);
            Sounds.At("stag", a.X, a.Y - 16, 0.75f);
            yield return a.Do("bell", 110, 140, calm: true);
            yield return a.Do("stand", 60, 90, calm: true);
            if (!Near(a, 70)) yield return a.Do("graze", 160, 240, calm: true);
            yield return a.Do("stand", 40, 60, calm: true);
            yield return Leave(a, w => a.Go(w, Near(a, 60) ? 0.6 : 0.36, "walk", Near(a, 60) ? 9 : 14, calm: true), from);
        }
    }

    /// <summary>The village cat asleep by a doorstep: it wakes, stretches, washes, strolls, stalks something in the grass.
    /// It lets Link come near, then goes off a little way, tail up.</summary>
    public static bool Cat(Stage s)
    {
        // beside a door, its back to the wall
        var steps = new List<(double X, double Y)>();
        foreach (var (dx, dy) in Effects.Doors())
            foreach (double ox in new[] { -14.0, 30.0 })
                for (double oy = 18; oy <= 30; oy += 4)
                    if (Ways.Stand(dx + ox, dy + oy) && !Screen.Off(dx + ox, dy + oy, 1, 1, -30)) { steps.Add((dx + ox, dy + oy)); break; }
        if (steps.Count == 0 && !Ways.Land(8, 60, out _, out _))
            return false;
        if (steps.Count == 0) { Ways.Land(8, 60, out double lx, out double ly); steps.Add((lx, ly)); }
        var home = Pick(steps);
        if (!Ways.In(home.X, home.Y, true, out var from, out var way, out bool hidden))
            return false;
        var a = s.Add("cat", from.X, from.Y);
        (a.Shadow, a.Shy) = (12, 22);
        a.Lives(Life(a, way, home, from, hidden));
        return true;

        static IEnumerator Life(Actor a, List<(double X, double Y)> way, (double X, double Y) home, (double, double) from, bool hidden)
        {
            yield return a.Go(way, 0.5, "walk", 8);
            a.Scared = false;
            yield return a.Do("sit", 40, 80);
            int said = 0;
            while (!a.Stage.Over)
            {
                if (a.Scared)
                {
                    a.Scared = false;
                    double nx = a.X + (a.X > a.Danger.X ? 1 : -1) * R(34, 56), ny = a.Y + R(-10, 14);
                    if (Ways.Stand(nx, ny) && Ways.Way(a.X, a.Y, nx, ny) is { } off) yield return a.Go(off, 1.3, "walk", 5, calm: true);
                    a.Right = Game.Link.X + 8 > a.X;
                    yield return a.Do("face", 60, 120, calm: true);
                    continue;
                }
                double r = Rng.NextDouble();
                if (r < 0.3)
                {
                    yield return a.Do("sleep", 260, 480, 44);
                    if (!a.Scared) { yield return a.Do("sit", 30, 50); yield return a.Do("stretch", 50, 70); }
                }
                else if (r < 0.55)
                    for (int j = 0, n = RI(4, 7); j < n && !a.Scared; j++) { yield return a.Do("lick", 14, 20); yield return a.Do("sit", 8, 14); }
                else if (r < 0.7)
                {
                    if (said < 2 && Near(a, 90)) { said++; Sounds.At("cat", a.X, a.Y, 0.5f); }
                    yield return a.Do("face", 70, 130);
                }
                else if (r < 0.85)
                {
                    // something moves in the grass
                    yield return a.Do("ready", 40, 70);
                    double px = a.X + (a.Right ? 20 : -20);
                    if (!a.Scared && Ways.Stand(px, a.Y + 2)) { yield return a.Leap(px, a.Y + 2, 7, 18, "pounce"); yield return a.Do("ready", 24, 40); yield return a.Do("sit", 50, 80); }
                }
                else
                {
                    double nx = home.X + R(-40, 40), ny = home.Y + R(-4, 26);
                    if (Ways.Stand(nx, ny) && Ways.Way(a.X, a.Y, nx, ny) is { } w) yield return a.Go(w, 0.42, "walk", 9);
                }
            }
            a.Shy = 0;
            yield return Leave(a, w => a.Go(w, 0.55, "walk", 8, calm: true), from, hidden);
        }
    }

    /// <summary>The village dog on its round: it trots, sniffs, stops; it comes to meet Link, wagging, goes along with him a
    /// little, then back to its business.</summary>
    public static bool Dog(Stage s)
    {
        if (!Ways.Come(10, 56, false, out double x, out double y, out var from, out var way, out _))
            return false;
        var a = s.Add("dog", from.X, from.Y);
        a.Shadow = 15;
        a.Lives(Round(a, way, from));
        return true;

        static IEnumerator Round(Actor a, List<(double X, double Y)> way, (double, double) from)
        {
            int met = 0;
            bool said = false;
            while (!a.Stage.Over)
            {
                yield return a.Go(way, 0.85, "trot", 7, calm: true);
                double r = Rng.NextDouble();
                if (r < 0.55)
                    for (int j = 0; j < 3; j++) { yield return a.Do("sniff", 22, 36, calm: true); if (Ways.Stand(a.X + (a.Right ? 2 : -2), a.Y)) a.X += a.Right ? 1 : -1; }
                else yield return a.Do("stand", 40, 80, calm: true);
                if (met < 3 && Near(a, 84) && Disturbance.Near(a.X, a.Y) == null)
                {
                    met++;
                    if (!said)
                    {
                        // it has seen Link: a bark, and here it comes
                        said = true;
                        a.Right = Game.Link.X + 8 > a.X;
                        yield return a.Do("stand", 14, 20, calm: true);
                        Sounds.At("dog", a.X, a.Y, 0.55f);
                        yield return a.Do("wag", 30, 40, 6, calm: true);
                    }
                    for (int k = 0; k < 4 && Near(a, 110); k++)
                    {
                        double side = a.X > Game.Link.X + 8 ? 17 : -17, gx = Game.Link.X + 8 + side, gy = Game.Link.Y + 23;
                        if (Ways.Stand(gx, gy) && Ways.Way(a.X, a.Y, gx, gy) is { } to) yield return a.Go(to, 1.15, "trot", 5, calm: true);
                        a.Right = side < 0;
                        yield return a.Do("wag", 80, 140, 6, calm: true);
                    }
                }
                for (int tries = 0; tries < 12; tries++)
                {
                    double nx = a.X + R(-110, 110), ny = a.Y + R(-60, 60);
                    if (Ways.Stand(nx, ny) && Ways.Way(a.X, a.Y, nx, ny) is { } w) { way = w; break; }
                    way = new();
                }
            }
            yield return Leave(a, w => a.Go(w, 0.9, "trot", 7, calm: true), from);
        }
    }

    /// <summary>The village's cuccos (the game's own birds) out for a walk: a few steps, a peck, a look round.</summary>
    public static bool Cuccos(Stage s, int least, int most) => Animals(s, new Beast
    {
        Sheet = "cucco", Shadow = 11, Shy = 30, Walk = 0.45, Run = 1.5, WalkBeat = 8, RunBeat = 4, Roams = 40,
        Acts = new[] { ("peck", 24, 60, 9, 5), ("stand", 30, 90, 0, 4) },
    }, least, most, 48);

    // ------------------------------------------------------------------ the Dark World's

    /// <summary>Jellies: they squash, spring, wobble where they land.</summary>
    public static bool Jellies(Stage s, string kind, int least, int most, Action<Actor> dress)
    {
        if (!Ways.Land(8, 56, out double cx, out double cy))
            return false;
        for (int i = RI(least, most); i > 0; i--)
        {
            double x = cx + R(-46, 46), y = cy + R(-24, 24);
            if (!Ways.Stand(x, y) || !Ways.In(x, y, true, out var from, out var way, out bool hidden)) continue;
            var a = s.Add(kind, from.X, from.Y);
            (a.Shy, a.Shadow) = (38, 12);
            dress?.Invoke(a);
            a.Lives(Bounce(a, way, x, y, from, hidden, i * 26));
        }
        return s.All.Count > 0;

        static IEnumerator Bounce(Actor a, List<(double X, double Y)> way, double hx, double hy, (double, double) from, bool hidden, int wait)
        {
            yield return a.Hold(wait, calm: true);
            yield return Along(a, way, 15, 6, false);
            while (!a.Scared && !a.Stage.Over)
            {
                for (int i = 0, n = RI(2, 5); i < n && !a.Scared; i++) { yield return a.Do("rest", 24, 60); yield return a.Do("flat", 6, 9); }
                double nx = hx + R(-34, 34), ny = hy + R(-16, 16);
                if (!a.Scared && Ways.Stand(nx, ny) && Ways.Way(a.X, a.Y, nx, ny) is { } w) yield return Along(a, w, 13, 6, false);
            }
            bool flees = a.Scared;
            yield return Leave(a, w => Along(a, w, flees ? 24 : 15, flees ? 9 : 6, true), from, hidden);
        }

        static IEnumerator Along(Actor a, List<(double X, double Y)> way, double step, double high, bool calm)
        {
            foreach (var p in way)
            {
                double sx = a.X, sy = a.Y, d = Math.Sqrt((p.X - sx) * (p.X - sx) + (p.Y - sy) * (p.Y - sy));
                int n = Math.Max(1, (int)Math.Round(d / step));
                for (int i = 1; i <= n; i++)
                {
                    if (!calm && a.Fear()) yield break;
                    a.Set("flat");
                    yield return a.Hold(6, calm: true);
                    a.Set("tall");
                    yield return a.Hold(2, calm: true);
                    yield return a.Leap(sx + (p.X - sx) * i / n, sy + (p.Y - sy) * i / n, high, 16, "air");
                    a.Set("flat");
                    yield return a.Hold(5, calm: true);
                    a.Set("rest");
                    yield return a.Hold(5, 14, calm: true);
                }
            }
        }
    }

    /// <summary>Rats one behind the other along the walls, in a hurry.</summary>
    public static bool RatLine(Stage s, int least, int most)
    {
        if (!Ways.Come(8, 44, true, out double x, out double y, out var from, out var way, out _))
            return false;
        int n = RI(least, most);
        for (int i = 0; i < n; i++)
        {
            var a = s.Add("rat", from.X, from.Y);
            (a.Shadow, a.Shy) = (8, 26);
            a.Lives(Run(a, way, i * 13));
        }
        return true;

        static IEnumerator Run(Actor a, List<(double X, double Y)> way, int wait)
        {
            yield return a.Hold(wait, calm: true);
            yield return a.Go(way, 1.15, "run", 3);
            if (!a.Scared) yield return a.Do("run", 20, 40);
            yield return Leave(a, w => a.Go(w, 1.5, "run", 2, calm: true));
        }
    }
}

internal static partial class Lives
{
    /// <summary>A beetle of the Dark World, a cold light under its shell that swells as it walks.</summary>
    public static readonly Beast GlowBeetle = new()
    {
        Sheet = "glowbeetle", Shadow = 11, Shy = 40, Walk = 0.4, Run = 1.3, WalkBeat = 6, RunBeat = 3, Roams = 40, Cover = true,
        Acts = new[] { ("walk", 40, 120, 0, 4), ("open", 60, 110, 0, 1) },
        Dress = a => (a.Glow, a.GlowRadius, a.GlowStrength) = (new LightColor(0.5f, 1.1f, 1.2f), 11, 0.55),
    };

    public static readonly Beast DarkSpider = new()
    {
        Sheet = "darkspider", Shadow = 10, Shy = 46, Walk = 0.8, Run = 1.8, WalkBeat = 4, RunBeat = 2, Roams = 44, Cover = true,
        Acts = new[] { ("walk", 60, 200, 0, 1) },
        Dress = a => (a.Glow, a.GlowRadius, a.GlowStrength) = (new LightColor(1.3f, 0.2f, 0.2f), 7, 0.4),
    };

    private static ModImage s_thread;

    /// <summary>Spiders let down from the trees on their thread: a drop, a stop, a turn in the breeze, up again hand over
    /// hand.</summary>
    public static bool OnThreads(Stage s, string kind, int least, int most)
    {
        if (s_thread == null)
        {
            // one frame a length, up to 40 pixels
            var px = new uint[40 * 40];
            for (int n = 0; n < 40; n++)
                for (int y = 0; y <= n; y++)
                    px[(39 - y) * 40 + n] = y % 5 == 2 ? Art.Rgb(255, 255, 255) : Art.Rgb(192, 208, 216);
            s_thread = new ModImage(40, 40, px, 1, 40);
        }
        // under the edge of a crown, over ground one can walk on
        var edges = Spots.All((x, y) => Spots.UnderCrown(x, y), 24).Where(e => Math.Abs(e.X - Game.Link.X) > 30 || Math.Abs(e.Y - Game.Link.Y) > 30).ToList();
        for (int i = RI(least, most); i > 0 && edges.Count > 0; i--)
        {
            var (ex, ey) = Pick(edges);
            edges.RemoveAll(e => Math.Abs(e.X - ex) < 28);
            var a = s.Add(kind, ex + 8, ey + 14);
            if (a.Sheet == null) return false;
            (a.Level, a.Shown, a.Shy, a.Shadow) = (Level.Air, 0, 30, 5);
            double top = 30;
            a.Z = top;
            a.Behind = () =>
            {
                int len = (int)(top + 4 - a.Z);
                if (len > 1) Game.Graphics.DrawWorldInFront(s_thread, Math.Min(39, len - 1), (int)a.X, (int)(a.Y - top) - 6 + len - 40, 3);
            };
            a.Lives(Hang(a, top, i * 70));
        }
        return s.All.Count > 0;

        static IEnumerator Hang(Actor a, double top, int wait)
        {
            yield return a.Hold(wait, calm: true);
            a.Set("walk");
            a.Shown = 1;
            double x0 = a.X;
            while (!a.Stage.Over)
            {
                double to = a.Scared ? top : R(4, 16);
                bool quick = a.Scared;
                a.Scared = false;
                for (double v = 0; Math.Abs(a.Z - to) > 0.4;)
                {
                    v = Math.Min(to < a.Z ? 0.5 : quick ? 0.9 : 0.24, v + 0.02);
                    a.Z += Math.Sign(to - a.Z) * Math.Min(v, Math.Abs(to - a.Z));
                    a.X = x0 + Math.Sin(a.T * 0.03) * (top - a.Z) * 0.06;
                    if (to > a.Z) a.Set("walk", 5); else a.Set("walk");
                    yield return null;
                }
                a.Set("walk");
                for (int i = 0, n = RI(60, 200); i < n && !a.Fear(); i++) { a.X = x0 + Math.Sin(a.T * 0.03) * (top - a.Z) * 0.06; if (i % 50 == 40) a.Right = !a.Right; yield return null; }
                if (!a.Scared && a.Z < top - 2 && Half) a.Scared = Near(a, 26);
            }
            a.Set("walk", 5);
            while (a.Z < top) { a.Z += 0.3; yield return null; }
            a.Shown = 0;
        }
    }
}
