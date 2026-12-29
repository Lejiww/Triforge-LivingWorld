using System.Collections;
using Triforge.Api;

namespace LivingWorld.Life;

/// <summary>Fireflies over the grass and the water: tens of them, each rising as it lights up and drifting dark between
/// two flashes; from time to time those of a hedge flash together. Nothing of them shows unlit, so they come and go with
/// their own light.</summary>
internal sealed class Sparks : IAct
{
    private static readonly Random s_rng = new();
    private static readonly Dictionary<uint, ModImage[]> s_pics = new();
    public uint Core = Art.Rgb(255, 255, 200), Halo = Art.Rgb(184, 240, 72);
    public LightColor Light = new(0.9f, 1.25f, 0.55f);
    public int Least = 18, Most = 30, Seconds = 100, Reach = 13;
    /// <summary>They stay down in the grass, a steady small light (glow worms).</summary>
    public bool Still;
    private sealed class One { public double X, Y, Z, Hx, Hy, P; public int T, Dark, Lit; }
    private readonly List<One> _all = new();
    private List<(double X, double Y)> _homes;
    private int _t, _want;

    private ModImage[] Pics()
    {
        if (!s_pics.TryGetValue(Halo, out var p))
            s_pics[Halo] = p = new[]
            {
                Art.Make(new[] { "h" }, new() { ['h'] = Halo }),
                Art.Make(new[] { ".h.", "hch", ".h." }, new() { ['h'] = Halo, ['c'] = Core }),
                Art.Make(new[] { ".hh.", "hcch", "hcch", ".hh." }, new() { ['h'] = Halo, ['c'] = Core }),
            };
        return p;
    }

    private (double X, double Y) Home()
    {
        var v = Game.World.View;
        return _homes.Count == 0 ? (v.X + s_rng.Next(v.Width), v.Y + s_rng.Next(v.Height)) : _homes[s_rng.Next(_homes.Count)];
    }

    private void Look()
    {
        // over open ground, tall grass and water, never over a roof or a rock face
        var v = Game.World.View;
        _homes = new();
        for (int y = v.Y + 12; y < v.Y + v.Height; y += 16)
            for (int x = v.X + 8; x < v.X + v.Width; x += 16)
                if (Ground.Walkable(x, y) || !Still && Spots.Wet(x, y))
                    _homes.Add((x, y));
    }

    public bool Begin()
    {
        _all.Clear();
        _t = 0;
        _want = s_rng.Next(Least, Most + 1);
        Look();
        return _homes.Count > 12;
    }

    public bool Step(bool running)
    {
        if (running)
        {
            _t++;
            if (_t % 120 == 0) Look();
            if (_t < Seconds * 60 && _all.Count < _want && s_rng.Next(14) == 0)
            {
                var (x, y) = Home();
                _all.Add(new One { X = x, Y = y, Hx = x, Hy = y, Z = Still ? 1 : s_rng.Next(3, 9), P = s_rng.NextDouble() * Math.Tau, Dark = s_rng.Next(20, 90) });
            }
            for (int i = _all.Count - 1; i >= 0; i--)
            {
                var f = _all[i];
                f.T++;
                if (f.Lit > 0)
                {
                    f.Lit--;
                    if (!Still) f.Z += 0.13;
                }
                else if (--f.Dark <= 0)
                {
                    if (_t >= Seconds * 60) { _all.RemoveAt(i); continue; }   // it does not light up again
                    f.Lit = Still ? 400 : 62;
                    f.Dark = Still ? s_rng.Next(60, 160) : s_rng.Next(60, 190);
                    // the others near it answer, half a second later
                    if (!Still && s_rng.Next(4) == 0)
                        foreach (var o in _all.Where(o => o.Lit == 0 && Math.Abs(o.X - f.X) < 44 && Math.Abs(o.Y - f.Y) < 34)) o.Dark = Math.Min(o.Dark, s_rng.Next(22, 34));
                }
                else if (!Still && f.Z > 6) f.Z -= 0.07;
                if (Still) continue;
                f.X += Math.Sin(f.T * 0.019 + f.P) * 0.22 + (f.Hx - f.X) * 0.002;
                f.Y += Math.Cos(f.T * 0.014 + f.P * 2) * 0.15 + (f.Hy - f.Y) * 0.002;
                double dx = f.X - Game.Link.X - 8, dy = f.Y - Game.Link.Y - 18;
                if (dx * dx + dy * dy < 500) { f.X += Math.Sign(dx) * 0.6; f.Z += 0.2; }
                if (Screen.Off(f.X, f.Y, 60)) _all.RemoveAt(i);
            }
        }
        var pics = Pics();
        foreach (var f in _all)
        {
            if (f.Lit <= 0) continue;
            // on at once, fading slowly
            double b = Still ? Math.Min(1, Math.Min(f.Lit, 400 - f.Lit) / 40.0) * (0.8 + 0.2 * Math.Sin(f.T * 0.05)) : f.Lit > 54 ? (62 - f.Lit) / 8.0 : f.Lit / 54.0;
            if (b < 0.12) continue;
            int x = (int)f.X, y = (int)(f.Y - f.Z);
            Game.World.Lights.Glow(x, y, Reach, Light, 0f, (float)(b * 0.85));
            var img = pics[Still ? (b > 0.5 ? 1 : 0) : b > 0.72 ? 2 : b > 0.35 ? 1 : 0];
            Game.Graphics.DrawWorldInFront(img, 0, x - img.Width / 2, y - img.Height / 2, 3);
            // its light on the water under it
            if (b > 0.4 && Spots.DeepWater(x, (int)f.Y)) Art.OnGround(pics[0], 0, x + (f.T / 9 % 3) - 1, (int)f.Y + 3 + (int)(f.Z * 0.4));
        }
        return _t < Seconds * 60 || _all.Count > 0;
    }

    public void Leave() => _t = Math.Max(_t, Seconds * 60);

    public void End() => _all.Clear();
}

/// <summary>Points of light rising from the ground into the dark, swaying (spores, embers off the burnt stone).</summary>
internal sealed class Rising : IAct
{
    private static readonly Random s_rng = new();
    public uint[] Colors;
    public LightColor[] Lights;
    public int Most = 34, Rate = 5, Seconds = 35, Lit = 5;
    public double Climb = 0.35, Sway = 0.25;
    /// <summary>They flicker and die out as they climb (embers).</summary>
    public bool Burns;
    private ModImage[][] _pics;
    private readonly List<(double X, double Y, double P, double S, int Kind, bool Lit, int T)> _all = new();
    private int _left;

    public bool Begin()
    {
        _all.Clear();
        _left = Seconds * 60;
        _pics ??= Colors.Select(c => new[]
        {
            Art.Make(new[] { "c" }, new() { ['c'] = c }),
            Art.Make(new[] { ".c.", "cwc", ".c." }, new() { ['c'] = c, ['w'] = Pale(c) }),
            Art.Make(new[] { "cw", "wc" }, new() { ['c'] = c, ['w'] = Pale(c) }),
        }).ToArray();
        return true;
    }

    private static uint Pale(uint c) => Art.Rgb((int)((c & 255) + 510) / 3, (int)((c >> 8 & 255) + 510) / 3, (int)((c >> 16 & 255) + 510) / 3);

    public bool Step(bool running)
    {
        var v = Game.World.View;
        if (running)
        {
            if (--_left > 0 && _all.Count < Most && s_rng.Next(Rate) == 0)
                _all.Add((v.X + s_rng.Next(-20, v.Width + 20), v.Y + v.Height + 8 + s_rng.Next(30), s_rng.NextDouble() * 9, 0.7 + s_rng.NextDouble() * 0.7, s_rng.Next(Colors.Length), _all.Count(s => s.Lit) < Lit, 0));
            double wind = Math.Clamp(Game.Weather.Wind, -3, 3);
            for (int i = _all.Count - 1; i >= 0; i--)
            {
                var s = _all[i];
                s = s with { X = s.X + Math.Sin(s.P) * Sway + wind * 0.08, Y = s.Y - Climb * s.S, P = s.P + 0.04, T = s.T + 1 };
                if (Screen.Off(s.X, s.Y, 14) && s.Y < v.Y || Burns && s.T > 420) _all.RemoveAt(i);
                else _all[i] = s;
            }
        }
        foreach (var s in _all)
        {
            double b = Burns ? (1 - s.T / 420.0) * (0.7 + 0.3 * Math.Sin(s.P * 7)) : 0.5 + 0.5 * Math.Sin(s.P * 2);
            if (s.Lit && b > 0.1)
                Game.World.Lights.Glow((int)s.X, (int)s.Y, 12, Lights[s.Kind], 0.1f, (float)(0.6 * b));
            var img = _pics[s.Kind][b > 0.66 ? 1 : b > 0.33 ? 2 : 0];
            Game.Graphics.DrawWorldInFront(img, 0, (int)s.X - 1, (int)s.Y - 1, 3);
        }
        return _left > 0 || _all.Count > 0;
    }

    public void Leave() => _left = Math.Min(_left, 1);

    public void End() => _all.Clear();
}

internal static partial class Lives
{
    /// <summary>Cold flames over the ground: they hang, sway, draw away from whoever follows them, always just out of
    /// reach.</summary>
    public static bool Wisps(Stage s, string kind, int least, int most, LightColor light, double radius, bool overWater = false, Action<Actor> dress = null)
    {
        for (int i = RI(least, most); i > 0; i--)
        {
            double x, y;
            if (overWater ? !Ways.Place((px, py) => Spots.Wet((int)px, (int)py), 32, 60, out x, out y) : !Ways.Land(8, 60, out x, out y))
                return s.All.Count > 0;
            var from = Ways.Sky(x, y, (int)radius + 10);
            var a = s.Add(kind, from.X, from.Y);
            if (a.Sheet == null) return false;
            (a.Level, a.Z, a.Glow, a.GlowRadius, a.GlowStrength) = (Level.Air, 14, light, radius, 0.95);
            dress?.Invoke(a);
            a.Lives(Drift(a, x, y, i));
        }
        return s.All.Count > 0;

        static IEnumerator Drift(Actor a, double x, double y, int rank)
        {
            double vx = 0, vy = 0, ph = R(0, 6), tx = x, ty = y;
            a.Set("fly", 9);
            for (int i = 0; !a.Stage.Over || a.OnScreen && i < 60 * 100; i++)
            {
                double lx = a.X - Game.Link.X - 8, ly = a.Y - Game.Link.Y - 18, d = Math.Sqrt(lx * lx + ly * ly);
                if (a.Stage.Over) (tx, ty) = (a.X + (a.X < Game.World.View.X + Game.World.View.Width / 2 ? -80 : 80), a.Y);
                else if (d < 52) (tx, ty) = (a.X + lx / Math.Max(1, d) * 46, a.Y + ly / Math.Max(1, d) * 34);   // out of reach
                else if (i % 260 == 200) (tx, ty) = (x + R(-46, 46), y + R(-28, 28));
                double dx = tx - a.X, dy = ty - a.Y, l = Math.Sqrt(dx * dx + dy * dy), v = d < 52 || a.Stage.Over ? 1.15 : 0.42;
                if (l > 1) { vx += (dx / l * Math.Min(v, l * 0.05) - vx) * 0.04; vy += (dy / l * Math.Min(v, l * 0.05) - vy) * 0.04; }
                (a.X, a.Y) = (a.X + vx, a.Y + vy);
                a.Z = 14 + Math.Sin(i * 0.045 + ph) * 4;
                a.Right = vx > 0;
                a.GlowStrength = 0.8 + 0.2 * Math.Sin(i * 0.11 + ph) * Math.Sin(i * 0.047);
                yield return null;
            }
        }
    }

    /// <summary>Something tall and pale in the mist: it takes shape, floats across, looks at Link, thins out into nothing.</summary>
    public static bool Wraith(Stage s)
    {
        if (!Ways.Land(12, 84, out double x, out double y))
            return false;
        var from = Ways.Sky(x, y, 40);
        var a = s.Add("wraith", from.X, from.Y);
        if (a.Sheet == null) return false;
        (a.Z, a.Glow, a.GlowRadius, a.GlowStrength, a.Shown) = (5, new LightColor(0.7f, 0.8f, 1.3f), 26, 0.6, 0.5);
        a.Lives(Haunt(a, x, y));
        return true;

        static IEnumerator Haunt(Actor a, double x, double y)
        {
            a.Set("fly", 13);
            Sounds.At("whisper", x, y, 0.5f);
            for (int leg = 0; leg < 4; leg++)
            {
                double sx = a.X, sy = a.Y, d = Math.Sqrt((x - sx) * (x - sx) + (y - sy) * (y - sy));
                int n = Math.Max(60, (int)(d / 0.55));
                a.Right = x > sx;
                for (int i = 1; i <= n; i++)
                {
                    double u = (double)i / n, e = u * u * (3 - 2 * u);
                    (a.X, a.Y) = (sx + (x - sx) * e, sy + (y - sy) * e + Math.Sin(i * 0.03) * 3);
                    a.Z = 5 + Math.Sin(a.T * 0.05) * 2;
                    a.Shown = 0.62 + 0.38 * Math.Sin(a.T * 0.021);
                    if (Near(a, 40)) break;
                    yield return null;
                }
                a.Right = Game.Link.X + 8 > a.X;
                for (int i = 0, h = RI(90, 180); i < h && !Near(a, 40); i++) { a.Z = 5 + Math.Sin(a.T * 0.05) * 2; a.Shown = Math.Min(1, a.Shown + 0.02); yield return null; }
                if (Near(a, 40)) break;
                if (!Ways.Land(12, 60, out x, out y)) break;
            }
            Sounds.At("whisper", a.X, a.Y, 0.35f);
            for (double k = a.Shown; k > 0; k -= 0.012) { a.Shown = k; a.Z += 0.12; yield return null; }
        }
    }

    /// <summary>Birds with one red eye, on the ground, turned to Link, waiting; all up at once.</summary>
    public static bool Watchers(Stage s, string kind, int least, int most)
    {
        if (!Ways.Land(8, 64, out double cx, out double cy))
            return false;
        var v = Game.World.View;
        bool right = Half;
        for (int i = RI(least, most); i > 0; i--)
        {
            double x = cx + R(-42, 42), y = cy + R(-24, 24);
            if (!Ways.Stand(x, y) || s.All.Any(b => Math.Abs(b.Vx - x) < 13 && Math.Abs(b.Vy - y) < 8)) continue;
            var a = s.Add(kind, right ? v.X - 40 : v.X + v.Width + 40, y + R(-20, 20));
            if (a.Sheet == null) return false;
            (a.Vx, a.Vy, a.Shy, a.Shadow, a.Z) = (x, y, 42, 11, 80);
            (a.Glow, a.GlowRadius, a.GlowStrength) = (new LightColor(1.3f, 0.2f, 0.2f), 7, 0.55);
            a.Lives(Watch(a, x, y, i * 22));
        }
        return s.All.Count > 0;

        static IEnumerator Watch(Actor a, double x, double y, int wait)
        {
            a.Shown = 0;
            yield return a.Hold(wait, calm: true);
            a.Shown = 1;
            yield return a.FlyDown(x, y, (int)Math.Max(100, Math.Abs(x - a.X) / 1.8), R(70, 90), "fly", 6, null, 1);
            while (!a.Scared && !a.Stage.Over)
            {
                a.Right = Game.Link.X + 8 > a.X;   // they all turn as he goes by
                yield return a.Do("stand", 40, 110);
                if (!a.Scared && Rng.Next(3) == 0) yield return a.Do("tilt", 40, 90);
                if (!a.Scared && Rng.Next(5) == 0) Sounds.At("crow", a.X, a.Y, 0.35f);
                if (!a.Scared && Rng.Next(4) == 0 && Ways.Stand(a.X + (a.Right ? 7 : -7), a.Y)) yield return a.Leap(a.X + (a.Right ? 7 : -7), a.Y, 3, 13);
            }
            bool first = !a.Stage.Alarm;
            a.Stage.Alarm = true;
            yield return a.Hold(first ? 0 : RI(2, 16), calm: true);
            if (first) { Sounds.At("crow", a.X, a.Y, 0.6f); Sounds.At("wings", a.X, a.Y, 0.6f); }
            a.Right = a.X > Game.Link.X + 8;
            yield return a.FlyOff("fly", 5, 0.9, 1.9);
        }
    }

    /// <summary>A light of the other world lost among the dead trees, sparks behind it.</summary>
    public static bool LostLight(Stage s)
    {
        if (!Ways.Land(8, 90, out double x, out double y))
            return false;
        var from = Ways.Sky(x, y, 56);
        var a = s.Add("lostlight", from.X, from.Y);
        if (a.Sheet == null) return false;
        (a.Level, a.Z, a.Glow, a.GlowRadius, a.GlowStrength) = (Level.Air, 18, LightColor.White, 46, 1);
        Sounds.At("chime", x, y, 0.7f);
        a.Lives(Wander(a, x, y));
        return true;

        static IEnumerator Wander(Actor a, double x, double y)
        {
            a.Set("fly", 10);
            double vx = 0, vy = 0, tx = x, ty = y;
            for (int i = 0; !a.Stage.Over || a.OnScreen; i++)
            {
                double lx = a.X - Game.Link.X - 8, ly = a.Y - Game.Link.Y - 18, d = Math.Max(1, Math.Sqrt(lx * lx + ly * ly));
                if (a.Stage.Over) (tx, ty) = (a.X + (lx > 0 ? 70 : -70), a.Y - 20);
                else if (d < 64) (tx, ty) = (a.X + lx / d * 40, a.Y + ly / d * 30);
                else if (i % 200 == 150) (tx, ty) = (x + R(-60, 60), y + R(-34, 34));
                double dx = tx - a.X, dy = ty - a.Y, l = Math.Max(1, Math.Sqrt(dx * dx + dy * dy));
                vx += (dx / l * Math.Min(0.9, l * 0.03) - vx) * 0.03;
                vy += (dy / l * Math.Min(0.9, l * 0.03) - vy) * 0.03;
                (a.X, a.Y, a.Z) = (a.X + vx, a.Y + vy, 18 + Math.Sin(i * 0.04) * 5);
                if (i % 5 == 0) a.Stage.Spark(a.X + R(-3, 3), a.Y, a.Z + R(-3, 3));
                yield return null;
            }
        }
    }

    /// <summary>A fairy of the game alone in the night; it never lets anyone near.</summary>
    public static bool Fairy(Stage s)
    {
        if (!Ways.Land(8, 84, out double x, out double y))
            return false;
        var from = Ways.Sky(x, y, 44);
        var a = s.Add("fairy", from.X, from.Y);
        if (a.Sheet == null) return false;
        (a.Level, a.Z, a.Glow, a.GlowRadius, a.GlowStrength) = (Level.Air, 14, LightColor.Magic, 36, 1);
        Sounds.At("chime", x, y, 0.5f);
        a.Lives(Dance(a, x, y));
        return true;

        static IEnumerator Dance(Actor a, double x, double y)
        {
            a.Set("fly", 4);
            double vx = 0, vy = 0, tx = x, ty = y;
            for (int i = 0; !a.Stage.Over && !Near(a, 42); i++)
            {
                if (i % 150 == 149) (tx, ty) = (x + R(-56, 56), y + R(-32, 32));
                double dx = tx - a.X, dy = ty - a.Y, l = Math.Max(1, Math.Sqrt(dx * dx + dy * dy));
                vx += (dx / l * Math.Min(1.1, l * 0.04) - vx) * 0.05;
                vy += (dy / l * Math.Min(1.1, l * 0.04) - vy) * 0.05;
                (a.X, a.Y, a.Z) = (a.X + vx, a.Y + vy, 14 + Math.Sin(i * 0.07) * 5);
                if (Math.Abs(vx) > 0.15) a.Right = vx > 0;
                if (i % 9 == 0) a.Stage.Spark(a.X + R(-2, 2), a.Y, a.Z - 3);
                yield return null;
            }
            // up in a spiral, sparks falling
            double ph = 0, up = 0.2;
            for (int i = 0; a.OnScreen; i++)
            {
                ph += 0.14;
                up = Math.Min(2.2, up + 0.03);
                a.X += Math.Cos(ph) * 1.6;
                a.Z += up;
                a.Right = Math.Cos(ph) > 0;
                if (i % 4 == 0) a.Stage.Spark(a.X, a.Y, a.Z - 3);
                yield return null;
            }
        }
    }
}
