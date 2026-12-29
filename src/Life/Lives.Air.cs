using System.Collections;
using Triforge.Api;

namespace LivingWorld.Life;

/// <summary>
/// How each living thing lives: its script, act after act (see <see cref="Actor"/>), and what puts it on the stage.
/// Here, the little ones of the air: butterflies, dragonflies, bees, beetles, moths, gnats.
/// </summary>
internal static partial class Lives
{
    private static readonly Random Rng = new();

    private static double R(double a, double b) => a + Rng.NextDouble() * (b - a);
    private static int RI(int a, int b) => Rng.Next(a, b + 1);
    private static T Pick<T>(IReadOnlyList<T> all) => all[Rng.Next(all.Count)];
    private static bool Half => Rng.Next(2) == 0;

    // off through the air until past the screen, a loose climbing course
    private static IEnumerator Away(Actor a, double speed, double climb, int beat)
    {
        a.Set("fly", beat);
        double vx = (a.X < Game.World.View.X + Game.World.View.Width / 2.0 ? -1 : 1) * speed, vy = -0.1, ph = R(0, 6);
        a.Right = vx > 0;
        while (a.OnScreen)
        {
            a.X += vx + Math.Sin(a.T * 0.09 + ph) * speed * 0.3;
            a.Y += vy;
            a.Z = Math.Min(90, a.Z + climb + Math.Sin(a.T * 0.13 + ph) * 0.4);
            yield return null;
        }
    }

    // ------------------------------------------------------------------ butterflies

    /// <summary>Butterflies loose in the air from flower to flower, a while on each, their wings opening and closing.</summary>
    public static bool Butterflies(Stage s, string[] kinds, int least, int most, double high = 11, double pace = 0.85, Action<Actor> dress = null, bool grass = false, int reach = 90)
    {
        var spots = Spots.Blooms(reach);
        if (spots.Count == 0)
            return false;
        int n = RI(least, most);
        for (int i = 0; i < n; i++)
        {
            var at = Pick(spots);
            var (x, y) = Ways.Sky(at.X, at.Y, 24);
            var a = s.Add(Pick(kinds), x, y);
            (a.Level, a.Z, a.Shadow) = (Level.Ground, high + 4, 6);
            dress?.Invoke(a);
            a.Lives(Butterfly(a, spots, high, pace, i * RI(20, 90)));
        }
        return true;
    }

    private static IEnumerator Butterfly(Actor a, List<(double X, double Y)> spots, double high, double pace, int wait)
    {
        var s = a.Stage;
        double vx = 0, vy = 0, ph = R(0, 6);
        a.Shy = 0;
        for (int i = 0; i < wait; i++) yield return null;
        while (!s.Over)
        {
            var p = Pick(spots);
            double tx = p.X + R(-3, 3), ty = p.Y + R(-1, 1);
            a.Set("fly", 4);
            for (int i = 0; i < 1500; i++)
            {
                double dx = tx - a.X, dy = ty - a.Y, d = Math.Sqrt(dx * dx + dy * dy), q = d > 26 ? 1 : Math.Max(0.12, d / 26);
                if (d < 2.5 && a.Z < 1.2) break;
                if (d > 0.5)
                {
                    vx += (dx / d * pace * Math.Max(0.25, q) - vx) * 0.05 + R(-0.12, 0.12) * q;
                    vy += (dy / d * pace * 0.8 * Math.Max(0.25, q) - vy) * 0.05 + R(-0.1, 0.1) * q;
                }
                a.X += vx;
                a.Y += vy;
                double want = d > 14 ? high + Math.Sin(i * 0.11 + ph) * 5 + Math.Sin(i * 0.31) * 1.6 : 0;
                a.Z = Math.Max(0, a.Z + (want - a.Z) * 0.07);
                if (i % 32 == 0) a.Beat = a.Z < 4 ? 6 : RI(3, 5);
                yield return null;
            }
            a.Z = 0;
            // on the flower: open, half closed, closed, half open... slowly
            int stay = RI(150, 420), beat = RI(70, 100);
            for (int j = 0; j < stay; j++)
            {
                int c = j % beat;
                a.Show(c < beat * 0.55 ? 0 : c < beat * 0.65 ? 1 : c < beat * 0.88 ? 2 : 3);
                yield return null;
                if (Near(a, 24)) break;
            }
        }
        yield return Away(a, 0.9, 0.25, 4);
    }

    private static bool Near(Actor a, double d)
    {
        double dx = a.X - Game.Link.X - 8, dy = a.Y - Game.Link.Y - 18;
        return dx * dx + dy * dy < d * d || Disturbance.Near(a.X, a.Y) != null;
    }

    /// <summary>Butterflies drinking side by side on the wet ground; they rise as one round Link, then settle again.</summary>
    public static bool Puddle(Stage s, string[] kinds, int least, int most)
    {
        if (!Ways.Land(24, 60, out double cx, out double cy))
            return false;
        int n = RI(least, most);
        for (int i = 0; i < n; i++)
        {
            double tx = cx + R(-20, 20), ty = cy + R(-10, 6);
            var (x, y) = Ways.Sky(tx, ty, 24);
            var a = s.Add(Pick(kinds), x, y);
            (a.Z, a.Shadow) = (14, 5);
            a.Lives(Drink(a, tx, ty, i * 14));
        }
        return true;
    }

    private static IEnumerator Drink(Actor a, double tx, double ty, int wait)
    {
        for (int i = 0; i < wait; i++) yield return null;
        while (!a.Stage.Over)
        {
            yield return Butterfly1(a, tx, ty);
            int beat = RI(60, 110);
            for (int j = 0; !a.Stage.Over && !Near(a, 30); j++)
            {
                int c = j % beat;
                a.Show(c < beat * 0.7 ? 2 : c < beat * 0.8 ? 1 : c < beat * 0.9 ? 0 : 3);
                yield return null;
            }
            // up in a cloud, round and round, until he is gone
            a.Set("fly", 3);
            double ph = R(0, 6), r = R(8, 26);
            for (int j = 0; j < 150 || Near(a, 44) && j < 900; j++)
            {
                double u = ph + j * 0.05, gx = tx + Math.Cos(u) * r * 1.4, gy = ty + Math.Sin(u * 1.3) * r * 0.6;
                a.X += (gx - a.X) * 0.05;
                a.Y += (gy - a.Y) * 0.05;
                a.Z += (14 + Math.Sin(u * 2.1) * 7 - a.Z) * 0.06;
                yield return null;
            }
        }
        yield return Away(a, 0.9, 0.25, 4);
    }

    private static IEnumerator Butterfly1(Actor a, double tx, double ty)
    {
        double vx = 0, vy = 0;
        a.Set("fly", 4);
        for (int i = 0; i < 900; i++)
        {
            double dx = tx - a.X, dy = ty - a.Y, d = Math.Sqrt(dx * dx + dy * dy), q = Math.Clamp(d / 26, 0.15, 1);
            if (d < 2 && a.Z < 1.2) break;
            if (d > 0.5)
            {
                vx += (dx / d * 0.9 * q - vx) * 0.06 + R(-0.1, 0.1) * q;
                vy += (dy / d * 0.75 * q - vy) * 0.06 + R(-0.08, 0.08) * q;
            }
            a.X += vx;
            a.Y += vy;
            a.Z = Math.Max(0, a.Z + ((d > 14 ? 13 + Math.Sin(i * 0.12) * 5 : 0) - a.Z) * 0.07);
            yield return null;
        }
        a.Z = 0;
    }

    /// <summary>A great many crossing the land together, all one way, one after the other (a migration).</summary>
    public static bool Migration(Stage s, string kind, int least, int most)
    {
        var v = Game.World.View;
        int dir = Half ? 1 : -1, n = RI(least, most);
        for (int i = 0; i < n; i++)
        {
            var a = s.Add(kind, dir > 0 ? v.X - 24 : v.X + v.Width + 24, v.Y + R(20, v.Height + 10));
            (a.Z, a.Shadow, a.Right) = (R(14, 34), 6, dir > 0);
            a.Lives(Pass(a, dir, i * 22 + RI(0, 60)));
        }
        return true;

        static IEnumerator Pass(Actor a, int dir, int wait)
        {
            a.Shown = 0;
            for (int i = 0; i < wait; i++) yield return null;
            a.Shown = 1;
            double ph = R(0, 6), pace = R(0.55, 0.85), z = a.Z;
            a.Set("fly", RI(4, 5));
            for (int i = 0; i < 60 || a.OnScreen; i++)
            {
                a.X += dir * (pace + Math.Sin(i * 0.05 + ph) * 0.25);
                a.Y += Math.Sin(i * 0.031 + ph) * 0.32;
                a.Z = z + Math.Sin(i * 0.09 + ph) * 5;
                // a glide on open wings now and then
                if (i % 110 < 78) a.Beat = 4;
                else a.Show(0);
                yield return null;
            }
        }
    }

    // ------------------------------------------------------------------ over the water

    /// <summary>Dragonflies: a dash, dead still in the air, a dash again; now and then settled on something.</summary>
    public static bool Dragonflies(Stage s, string[] kinds, int least, int most, bool gentle = false, bool dark = false)
    {
        // over the water where there is some, else over the grass
        bool water = Ways.Place((x, y) => Spots.Wet((int)x, (int)y) && Spots.Wet((int)x + 12, (int)y), 32, 24, out double cx, out double cy);
        if (!water && !Ways.Land(16, 32, out cx, out cy))
            return false;
        var perches = new List<(double, double)>();
        for (int i = 0; i < 60 && perches.Count < 8; i++)
        {
            double px = cx + R(-60, 60), py = cy + R(-40, 40);
            if (Ways.Stand(px, py)) perches.Add((px, py - 2));
        }
        int n = RI(least, most);
        for (int i = 0; i < n; i++)
        {
            var (x, y) = Ways.Sky(cx, cy, 24);
            var a = s.Add(Pick(kinds), x, y);
            (a.Level, a.Z, a.Shadow) = (Level.Ground, 12, 6);
            if (dark) (a.Glow, a.GlowRadius, a.GlowStrength) = (new LightColor(1.2f, 0.3f, 0.3f), 7, 0.5);
            a.Lives(Dragonfly(a, cx, cy, perches, gentle));
        }
        return true;
    }

    private static IEnumerator Dash(Actor a, double x, double y, double z, int frames)
    {
        double sx = a.X, sy = a.Y, sz = a.Z;
        a.Right = x > sx;
        for (int i = 1; i <= frames; i++)
        {
            double u = (double)i / frames, e = u * u * (3 - 2 * u);
            (a.X, a.Y, a.Z) = (sx + (x - sx) * e, sy + (y - sy) * e, sz + (z - sz) * e);
            yield return null;
        }
    }

    private static IEnumerator Dragonfly(Actor a, double cx, double cy, List<(double X, double Y)> perches, bool gentle)
    {
        double span = gentle ? 30 : 60;
        a.Set("fly", gentle ? 3 : 2);
        yield return Dash(a, cx + R(-20, 20), cy + R(-12, 12), 11, 90);
        while (!a.Stage.Over)
        {
            for (int q = RI(2, 5); q > 0; q--)
            {
                yield return Dash(a, cx + R(-span, span), cy + R(-span * 0.6, span * 0.6), R(9, 15), gentle ? RI(40, 70) : RI(16, 28));
                double x = a.X, z = a.Z;
                int still = RI(30, 90);
                for (int i = 0; i < still && !Near(a, 18); i++)
                {
                    a.X = x + Math.Sin(i * 0.3) * 0.5;
                    a.Z = z + Math.Sin(i * 0.17) * 1.1;
                    yield return null;
                }
            }
            if (perches.Count == 0)
                continue;
            var p = Pick(perches);
            yield return Dash(a, p.X, p.Y, 0, 44);
            int sits = RI(110, 260);
            for (int i = 0; i < sits && !Near(a, 20); i++)
            {
                a.Show(i % 80 < 6 ? 1 : 0);
                yield return null;
            }
            a.Beat = 2;
        }
        var (ox, oy) = Ways.Sky(a.X, a.Y, 32);
        yield return Dash(a, ox, oy, 24, 80);
    }

    /// <summary>One that comes up to Link, hangs before him, goes round him to look, and is gone.</summary>
    public static bool Curious(Stage s, string[] kinds)
    {
        double lx = Game.Link.X + 8, ly = Game.Link.Y + 22;
        var (x, y) = Ways.Sky(lx, ly, 24);
        var a = s.Add(Pick(kinds), x, y);
        (a.Z, a.Shadow) = (18, 6);
        a.Set("fly", 2);
        a.Lives(Look(a));
        return true;

        static IEnumerator Look(Actor a)
        {
            for (int q = 0; q < 7; q++)
            {
                double side = q % 2 == 0 ? 1 : -1, far = q == 0 ? 40 : R(20, 30);
                yield return Dash(a, Game.Link.X + 8 + side * far, Game.Link.Y + 22 + R(-10, 8), R(10, 18), q == 0 ? 70 : RI(16, 26));
                a.Right = Game.Link.X + 8 > a.X;
                double gx = a.X - Game.Link.X, gy = a.Y - Game.Link.Y, z = a.Z;
                for (int i = 0, n = RI(40, 80); i < n; i++)
                {
                    // it keeps its distance as he moves
                    a.X += (Game.Link.X + gx - a.X) * 0.08;
                    a.Y += (Game.Link.Y + gy - a.Y) * 0.08;
                    a.Z = z + Math.Sin(i * 0.17) * 1.3;
                    yield return null;
                }
            }
            var (ox, oy) = Ways.Sky(a.X, a.Y, 32);
            yield return Dash(a, ox, oy, 30, 60);
        }
    }

    // ------------------------------------------------------------------ bees and the like

    /// <summary>Bees at work: each goes from one flower to the next, hangs before it, settles, goes on; heavier than a
    /// butterfly's, their way is straight with a little swing.</summary>
    public static bool Bees(Stage s, string[] kinds, int least, int most, string hum = "bees", double stay = 1)
    {
        var spots = Spots.Blooms(70);
        if (spots.Count == 0)
            return false;
        int n = RI(least, most);
        for (int i = 0; i < n; i++)
        {
            var p = Pick(spots);
            var (x, y) = Ways.Sky(p.X, p.Y, 16);
            var a = s.Add(Pick(kinds), x, y);
            (a.Z, a.Shadow) = (10, 3);
            a.Lives(Bee(a, spots, i * RI(10, 60), stay));
        }
        if (hum != null) Sounds.At(hum, spots[0].X, spots[0].Y, 0.25f);
        return true;
    }

    private static IEnumerator Swing(Actor a, double x, double y, double z, double pace)
    {
        double sx = a.X, sy = a.Y, sz = a.Z, d = Math.Max(1, Math.Sqrt((x - sx) * (x - sx) + (y - sy) * (y - sy))), ph = R(0, 6);
        int n = Math.Max(10, (int)(d / pace));
        if (Math.Abs(x - sx) > 2) a.Right = x > sx;
        for (int i = 1; i <= n; i++)
        {
            double u = (double)i / n, e = u * u * (3 - 2 * u), w = Math.Sin(u * Math.PI);
            a.X = sx + (x - sx) * e + Math.Sin(i * 0.21 + ph) * 3 * w;
            a.Y = sy + (y - sy) * e + Math.Cos(i * 0.17 + ph) * 2 * w;
            a.Z = sz + (z - sz) * e + w * Math.Min(8, d * 0.15) + Math.Sin(i * 0.34) * 0.7;
            yield return null;
        }
    }

    private static IEnumerator Bee(Actor a, List<(double X, double Y)> spots, int wait, double stay)
    {
        a.Set("fly", 2);
        for (int i = 0; i < wait; i++) yield return null;
        while (!a.Stage.Over)
        {
            var p = Pick(spots);
            yield return Swing(a, p.X + R(-4, 4), p.Y + R(-3, 2), 5, 1.1);
            for (int i = 0, n = RI(14, 40); i < n; i++)   // before the flower
            {
                a.X += Math.Sin(i * 0.4) * 0.25;
                a.Z = 5 + Math.Sin(i * 0.3);
                yield return null;
            }
            for (; a.Z > 0.4; a.Z -= 0.4) yield return null;
            a.Z = 0;
            a.Show(0);
            for (int i = 0, n = (int)(RI(40, 130) * stay); i < n && !Near(a, 16); i++)
            {
                if (i % 26 == 25) a.X += Half ? 1 : -1;
                yield return null;
            }
            a.Beat = 2;
        }
        yield return Away(a, 1.3, 0.3, 2);
    }

    /// <summary>A swarm on the move: a humming ball that comes in, hangs from a branch, then goes on.</summary>
    public static bool Swarming(Stage s, string kind, int many)
    {
        if (!Spots.Crown(60, out double cx, out double cy) && !Ways.Land(16, 60, out cx, out cy))
            return false;
        var (x, y) = Ways.Sky(cx, cy, 40);
        // one leads, the others turn round it
        double[] c = { x, y + 30, 0 };
        s.Add(kind, x, y).Lives(Lead(s, c, cx, cy + 22));
        for (int i = 1; i < many; i++)
        {
            var a = s.Add(kind, x, y);
            a.Lives(Turn(a, c, R(0, 6), R(4, 20), R(0.05, 0.13) * (Half ? 1 : -1)));
        }
        Sounds.At("bees", cx, cy, 0.5f);
        return true;

        static IEnumerator Lead(Stage s, double[] c, double tx, double ty)
        {
            for (int i = 0; Math.Abs(c[0] - tx) + Math.Abs(c[1] - ty) > 2; i++)
            {
                double dx = tx - c[0], dy = ty - c[1], d = Math.Sqrt(dx * dx + dy * dy), v = Math.Min(0.9, d * 0.03 + 0.1);
                c[0] += dx / d * v + Math.Sin(i * 0.05) * 0.3;
                c[1] += dy / d * v;
                yield return null;
            }
            for (int i = 0; !s.Over; i++)   // drawn together on the branch
            {
                c[2] = Math.Min(1, c[2] + 0.004);
                yield return null;
            }
            int dir = Half ? 1 : -1;
            var v0 = Game.World.View;
            for (int i = 0; c[0] > v0.X - 60 && c[0] < v0.X + v0.Width + 60; i++)
            {
                v0 = Game.World.View;
                c[2] = Math.Max(0, c[2] - 0.02);
                c[0] += dir * Math.Min(1.2, i * 0.01);
                c[1] -= 0.1;
                yield return null;
            }
            s.Alarm = true;
        }

        static IEnumerator Turn(Actor a, double[] c, double ph, double r, double v)
        {
            a.Set("fly", 2);
            double wobble = R(0.7, 1.4);
            while (!a.Stage.Alarm || a.OnScreen)
            {
                ph += v;
                double k = 1 - c[2] * 0.72;
                double x = c[0] + Math.Cos(ph) * r * k, z = 34 + Math.Sin(ph * wobble) * r * 0.8 * k;
                a.Right = x > a.X;
                (a.X, a.Y, a.Z) = (x, c[1] + Math.Sin(ph) * 3, z);
                yield return null;
            }
        }
    }

    /// <summary>The hummingbird moth: it hangs in the air before a flower, darts to the next, back, never settles.</summary>
    public static bool HawkMoth(Stage s)
    {
        var spots = Spots.Blooms(60);
        if (spots.Count == 0)
            return false;
        var p0 = Pick(spots);
        var (x, y) = Ways.Sky(p0.X, p0.Y, 24);
        var a = s.Add("hawkmoth", x, y);
        (a.Z, a.Shadow) = (12, 5);
        a.Lives(Sip(a, spots));
        return true;

        static IEnumerator Sip(Actor a, List<(double X, double Y)> spots)
        {
            a.Set("fly", 1);
            while (!a.Stage.Over)
            {
                var p = Pick(spots);
                bool right = Half;
                yield return Dash(a, p.X + (right ? -7 : 7), p.Y + 1, 6, RI(18, 34));
                a.Right = right;
                double x = a.X;
                for (int i = 0, n = RI(50, 110); i < n && !Near(a, 22); i++)
                {
                    a.X = x + Math.Sin(i * 0.09) * 1.6;   // in to the flower, back a little
                    a.Z = 6 + Math.Sin(i * 0.21) * 0.9;
                    yield return null;
                }
            }
            yield return Away(a, 2.0, 0.4, 1);
        }
    }

    /// <summary>A big beetle on its evening flight: heavy, droning, swaying; it comes down with a bump, folds its wings,
    /// looks about, takes off again.</summary>
    public static bool FlyingBeetles(Stage s, string[] kinds, int least, int most)
    {
        var v = Game.World.View;
        for (int i = RI(least, most); i > 0; i--)
        {
            bool right = Half;
            var a = s.Add(Pick(kinds), right ? v.X - 24 : v.X + v.Width + 24, v.Y + R(50, v.Height - 10));
            (a.Z, a.Shadow, a.Right) = (22, 8, right);
            a.Lives(Drone(a, RI(0, 240)));
        }
        return true;

        static IEnumerator Drone(Actor a, int wait)
        {
            for (int i = 0; i < wait; i++) yield return null;
            int legs = RI(1, 3);
            double ph = R(0, 6);
            for (int leg = 0; ; leg++)
            {
                a.Set("fly", 2);
                double y0 = a.Y, z0 = a.Z;
                for (int i = 0, n = leg < legs ? RI(130, 260) : 100000; i < n && (i < 60 || a.OnScreen); i++)
                {
                    double up = Math.Min(1, i / 50.0);
                    a.X += (a.Right ? 1 : -1) * (0.55 + 0.35 * up);
                    a.Y = y0 + Math.Sin(i * 0.02 + ph) * 12 - Math.Sin(ph) * 12;
                    a.Z = z0 + (22 + Math.Sin(i * 0.07 + ph) * 5 - z0) * up;
                    yield return null;
                }
                if (!a.OnScreen) yield break;
                if (!Ways.Stand(a.X, a.Y)) continue;
                for (double vz = 0; a.Z > 0; vz += 0.06) { a.Z = Math.Max(0, a.Z - vz); a.X += a.Right ? 0.5 : -0.5; yield return null; }
                yield return a.Leap(a.X + (a.Right ? 4 : -4), a.Y, 2, 8);
                a.Set("sit");
                for (int i = 0, n = RI(90, 200); i < n && !Near(a, 26); i++) { if (i % 70 == 60) a.X += a.Right ? 1 : -1; yield return null; }
            }
        }
    }

    /// <summary>Moths come out of the dark round Link's lamp: wide rings, a bump on the light, off again.</summary>
    public static bool LampMoths(Stage s, string[] kinds, int least, int most, Action<Actor> dress = null)
    {
        for (int i = RI(least, most); i > 0; i--)
        {
            var (x, y) = Ways.Sky(Game.Link.X + 8, Game.Link.Y + 20, 24);
            var a = s.Add(Pick(kinds), x, y);
            (a.Level, a.Z) = (Level.Air, 16);
            dress?.Invoke(a);
            a.Lives(Circle(a, R(0, 6), i * 50));
        }
        return true;

        static IEnumerator Circle(Actor a, double ph, int wait)
        {
            a.Set("fly", 3);
            for (int i = 0; i < wait; i++) yield return null;
            double r = 30, want = 20, turn = R(0.045, 0.07) * (Half ? 1 : -1), vx = 0, vy = 0;
            for (int i = 0; !a.Stage.Over; i++)
            {
                ph += turn;
                if (i % 90 == 0) want = Rng.Next(4) == 0 ? 6 : R(14, 34);
                r += (want - r) * 0.05;
                double gx = Game.Link.X + 8 + Math.Cos(ph) * r, gy = Game.Link.Y + 22 + Math.Sin(ph) * r * 0.55, dx = gx - a.X, dy = gy - a.Y, d = Math.Max(1, Math.Sqrt(dx * dx + dy * dy)), v = Math.Min(1.5, d * 0.09);
                vx += (dx / d * v - vx) * 0.12 + R(-0.12, 0.12);
                vy += (dy / d * v - vy) * 0.12 + R(-0.1, 0.1);
                (a.X, a.Y) = (a.X + vx, a.Y + vy);
                a.Z = 14 + Math.Sin(i * 0.09 + ph) * 6;
                yield return null;
            }
            yield return Away(a, 1.1, 0.3, 3);
        }
    }

    // ------------------------------------------------------------------ in the grass

    /// <summary>Ladybirds: they walk up a blade, stop at its top, open their shells and are gone.</summary>
    public static bool Ladybirds(Stage s, int least, int most)
    {
        var spots = Spots.Blooms(50);
        if (spots.Count == 0)
            return false;
        for (int i = RI(least, most); i > 0; i--)
        {
            var p = Pick(spots);
            var (x, y) = Ways.Sky(p.X, p.Y, 16);
            var a = s.Add("ladybird", x, y);
            (a.Z, a.Shadow) = (14, 4);
            a.Lives(Climb(a, spots, i * 40));
        }
        return true;

        static IEnumerator Climb(Actor a, List<(double X, double Y)> spots, int wait)
        {
            for (int i = 0; i < wait; i++) yield return null;
            a.Shy = 14;
            while (!a.Stage.Over)
            {
                var p = Pick(spots);
                a.Set("open", 2);
                yield return Swing(a, p.X + R(-8, 8), p.Y + R(-4, 4), 0, 0.8);
                a.Z = 0;
                a.Set("open");
                yield return a.Hold(20, calm: true);
                for (int q = RI(3, 6); q > 0 && !a.Fear(); q--)
                {
                    double nx = a.X + R(-14, 14), ny = a.Y + R(-6, 6);
                    if (Ways.Stand(nx, ny)) yield return a.Go(nx, ny, 0.16, "walk", 7);
                    a.Set("walk");
                    yield return a.Hold(30, 110);
                }
                a.Scared = false;
                a.Set("open");
                yield return a.Hold(14, calm: true);
            }
            a.Set("open", 2);
            yield return Away2(a);
        }

        static IEnumerator Away2(Actor a)
        {
            while (a.OnScreen) { a.X += a.Right ? 0.9 : -0.9; a.Z = Math.Min(80, a.Z + 0.35); a.Y -= 0.05; yield return null; }
        }
    }

    /// <summary>Grasshoppers in the long grass: still as a stem, then a long leap, wings out, when Link's foot comes near.</summary>
    public static bool Grasshoppers(Stage s, string kind, int least, int most)
    {
        if (!Ways.Place((x, y) => Ways.Stand(x, y) && Spots.Grass((int)x, (int)y - 4), 32, 40, out double cx, out double cy) && !Ways.Land(8, 40, out cx, out cy))
            return false;
        int n = RI(least, most);
        for (int i = 0; i < n; i++)
        {
            double x = cx + R(-50, 50), y = cy + R(-26, 26);
            if (!Ways.Stand(x, y) || !Ways.In(x, y, false, out var from, out var way, out _))
                continue;
            var a = s.Add(kind, from.X, from.Y);
            (a.Shy, a.Shadow, a.Right) = (30, 7, x > from.X);
            a.Lives(Hopper(a, way, i * 30));
        }
        return s.All.Count > 0;

        static IEnumerator Hopper(Actor a, List<(double X, double Y)> way, int wait)
        {
            for (int i = 0; i < wait; i++) yield return null;
            foreach (var p in way) yield return Hops(a, p.X, p.Y, 26);
            while (!a.Stage.Over)
            {
                a.Set("sit");
                yield return a.Hold(50, 170);
                if (a.Scared)
                {
                    var (dx, _) = a.Danger;
                    a.Scared = false;
                    for (int q = 0; q < 2; q++)
                    {
                        double nx = a.X + (a.X > dx ? 1 : -1) * R(26, 42), ny = a.Y + R(-10, 10);
                        if (Ways.Stand(nx, ny)) yield return Jump(a, nx, ny, 11, 20);
                    }
                }
                else
                {
                    double nx = a.X + R(-18, 18), ny = a.Y + R(-8, 8);
                    if (Ways.Stand(nx, ny)) yield return Jump(a, nx, ny, 6, 14);
                }
            }
            yield return Leave(a, w => HopAlong(a, w));
        }

        static IEnumerator HopAlong(Actor a, List<(double X, double Y)> way)
        {
            foreach (var p in way) yield return Hops(a, p.X, p.Y, 32);
        }

        static IEnumerator Hops(Actor a, double x, double y, double step)
        {
            double sx = a.X, sy = a.Y, d = Math.Sqrt((x - sx) * (x - sx) + (y - sy) * (y - sy));
            int n = Math.Max(1, (int)(d / step));
            for (int i = 1; i <= n; i++) yield return Jump(a, sx + (x - sx) * i / n, sy + (y - sy) * i / n, 8, 17);
        }

        static IEnumerator Jump(Actor a, double x, double y, double high, int frames)
        {
            a.Right = x > a.X;
            a.Set("crouch");
            yield return a.Hold(5, calm: true);
            yield return a.Leap(x, y, high, frames, "leap");
            a.Set("land");
            yield return a.Hold(7, calm: true);
            a.Set("sit");
        }
    }
}
