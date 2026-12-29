using Triforge.Api;

namespace LivingWorld.Life;

// What the wind, the seasons and the sky bring: no creature, things that fall, fly, roll, glitter.

/// <summary>Light things carried by the air (leaves, petals, seeds, feathers, ash): each falls swaying to its own place on
/// the ground, its little shadow coming to meet it, lies there a while, and a gust takes it off again.</summary>
internal sealed class Carried : IAct
{
    private static readonly Random s_rng = new();
    /// <summary>The sheets of what falls (their pose "fall": tumbling).</summary>
    public string[] Kinds;
    public int Most = 22, Rate = 9, Seconds = 40;
    /// <summary>How fast it comes down, how much the wind pushes it, how wide it sways.</summary>
    public double Fall = 0.45, Push = 0.35, Sway = 0.7;
    /// <summary>It comes in from the side the wind blows from, low, and never lies down (a gust).</summary>
    public bool Gust;
    private sealed class Bit { public Sheet Sheet; public double X, Y, Z, P, S, Vz; public int Lie, T; public bool Up, Wet; }
    private readonly List<Bit> _all = new();
    private int _left, _swell;

    public bool Begin()
    {
        _all.Clear();
        _left = Seconds * 60;
        return Kinds.All(k => Sheet.Get(k) != null);
    }

    public bool Step(bool running)
    {
        if (running)
        {
            var v = Game.World.View;
            double wind = Game.Weather.Wind;
            wind = (wind < 0 ? -1 : 1) * Math.Clamp(Math.Abs(wind), 0.35, 3.5);
            _swell++;
            double gust = 1 + 0.7 * Math.Sin(_swell * 0.011) * Math.Sin(_swell * 0.029);   // the wind breathes
            if (--_left > 0 && _all.Count < Most && s_rng.Next(Math.Max(1, (int)(Rate / Math.Max(0.4, gust)))) == 0)
            {
                double y = v.Y + s_rng.Next(20, v.Height + 30), x, z;
                if (Gust || s_rng.Next(3) == 0) (x, z) = (Screen.Windward(10), Gust ? s_rng.Next(2, 46) : s_rng.Next(20, 110));
                else (x, z) = (v.X + s_rng.Next(v.Width) - 50 * wind, y - v.Y + 10);
                _all.Add(new Bit { Sheet = Sheet.Get(Kinds[s_rng.Next(Kinds.Length)]), X = x, Y = y, Z = z, P = s_rng.NextDouble() * 9, S = 0.75 + s_rng.NextDouble() * 0.5 });
            }
            for (int i = _all.Count - 1; i >= 0; i--)
            {
                var b = _all[i];
                b.T++;
                b.P += 0.05 * b.S;
                if (b.Up)
                {
                    // off again, skipping over the ground
                    b.X += wind * Push * 2.4 * gust;
                    b.Vz = Math.Min(0.5, b.Vz + 0.02);
                    b.Z += b.Vz * 0.7 + Math.Sin(b.P * 3) * 0.6;
                    if (b.Z < 0) b.Z = 0;
                }
                else if (b.Lie > 0)
                {
                    if (b.Wet) b.X += wind * 0.05;
                    if (--b.Lie == 0 || _left <= 0 && s_rng.Next(70) == 0) (b.Up, b.Vz) = (true, 0.3);
                }
                else
                {
                    b.X += (wind * Push * gust + Math.Cos(b.P) * Sway) * b.S;
                    b.Z -= Gust ? Math.Sin(b.P) * 0.35 + 0.02 : Fall * b.S * (1 - 0.55 * Math.Abs(Math.Cos(b.P)));
                    if (b.Z <= 0)
                    {
                        b.Z = 0;
                        if (Gust) (b.Up, b.Vz) = (true, 0.4);
                        else
                        {
                            b.Wet = Spots.DeepWater((int)b.X, (int)b.Y);
                            b.Lie = s_rng.Next(260, 900);
                        }
                    }
                }
                double r = b.Sheet.W;
                if (Screen.Off(b.X, b.Y - b.Z, r) && (b.T > 700 || b.Up || (wind > 0 ? b.X > v.X + v.Width : b.X < v.X) || b.Y - b.Z > v.Y + v.Height)) _all.RemoveAt(i);
            }
        }
        int lit = 0;   // (few lights: the engine shows fifteen at once)
        foreach (var b in _all)
        {
            var fall = b.Sheet.Pose("fall");
            int n = fall.Length, w = b.Sheet.W, h = b.Sheet.H;
            // edge on in the middle of a swing, flat at its ends
            int f = b.Lie > 0 ? fall[0] : fall[(int)(b.P * 1.27 % n + n) % n];
            int x = (int)b.X - w / 2, y = (int)(b.Y - b.Z) - h + 1;
            if (lit < 7 && !Screen.Off(b.X, b.Y - b.Z, 4)) { lit++; Actor.Moon(b.X, b.Y - b.Z, 11, 0.5); }
            if (b.Z > 5)
            {
                if (b.Z < 34) Art.Shade((int)b.X, (int)b.Y, b.Z, 4);
                Game.Graphics.DrawWorldInFront(b.Sheet.Image, f, x, y, 3, Math.Cos(b.P) > 0);
            }
            else Game.Graphics.DrawWorldStanding(b.Sheet.Image, f, x, y, (int)b.Y - 3, 2, Math.Cos(b.P) > 0);
        }
        return _left > 0 || _all.Count > 0;
    }

    public void Leave() => _left = Math.Min(_left, 1);

    public void End() => _all.Clear();
}

/// <summary>Things that drop from the trees: a rustle, a fall, a bounce, they roll a little and lie there. Snow slides off
/// a branch in a cloud of powder; drops follow one another off the leaves.</summary>
internal sealed class Drops : IAct
{
    private static readonly Random s_rng = new();
    public string[] Kinds;
    /// <summary>Not a fruit: snow sliding off in powder, or the rain's last drops.</summary>
    public bool Snow, Rain;
    public int Most = 5, Rate = 110, Seconds = 45;
    private sealed class Bit { public Sheet Sheet; public double X, Y, Z, Vx, Vz, Turn; public int T, Lie = -1, Bounces; public ModImage Dot; }
    private readonly List<Bit> _all = new();
    private readonly List<(double X, double Y, int T)> _marks = new();
    private List<(int X, int Y)> _places;
    private static ModImage[] s_snow;
    private static ModImage s_drop, s_crown;
    private int _left;

    // open ground right below a tree, never on its crown
    private static List<(int X, int Y)> Below() =>
        Spots.All((x, y) => Ground.Open(x - 8, y - 12) && (Spots.UnderCrown(x, y - 8) || Spots.UnderCrown(x, y - 16) || Spots.UnderCrown(x, y)), 16);

    public bool Begin()
    {
        s_snow ??= new[] { new[] { "ww", "wl" }, new[] { "w" }, new[] { ".w", "wl" } }.Select(r => Art.Make(r, new() { ['w'] = Art.Rgb(255, 255, 255), ['l'] = Art.Rgb(200, 216, 240) })).ToArray();
        s_drop ??= Art.Make(new[] { "l", "w" }, new() { ['w'] = Art.Rgb(232, 244, 255), ['l'] = Art.Rgb(152, 192, 232) });
        s_crown ??= Art.Make(new[] { "w..w", ".ll." }, new() { ['w'] = Art.Rgb(232, 244, 255), ['l'] = Art.Rgb(152, 192, 232) });
        _all.Clear();
        _marks.Clear();
        _places = Below();
        _left = Seconds * 60;
        return _places.Count > 0 && (Snow || Rain || Kinds.All(k => Sheet.Get(k) != null));
    }

    public bool Step(bool running)
    {
        if (running)
        {
            if (_left % 90 == 0) _places = Below();
            if (--_left > 0 && _places.Count > 0 && s_rng.Next(Rate) == 0 && (Snow || Rain || _all.Count < Most))
            {
                var (px, py) = _places[s_rng.Next(_places.Count)];
                double x = px + s_rng.Next(8), y = py + 8, z = 20 + s_rng.Next(12);
                if (Snow)
                    for (int i = s_rng.Next(16, 30); i > 0; i--)
                        _all.Add(new Bit { Dot = s_snow[s_rng.Next(3)], X = x + s_rng.Next(-7, 8), Y = y + s_rng.Next(-3, 5), Z = z + s_rng.NextDouble() * 9, Vx = (s_rng.NextDouble() - 0.5) * 0.3, Vz = -0.1 - s_rng.NextDouble() * 0.5, T = -s_rng.Next(0, 26) });
                else
                {
                    var sheet = Rain ? null : Sheet.Get(Kinds[s_rng.Next(Kinds.Length)]);
                    _all.Add(new Bit { Sheet = sheet, Dot = Rain ? s_drop : null, X = x, Y = y, Z = z });
                }
            }
            for (int i = _all.Count - 1; i >= 0; i--)
            {
                var b = _all[i];
                if (++b.T < 0) continue;
                if (b.Lie >= 0)
                {
                    if (b.Lie < 24) { b.X += b.Vx; b.Vx *= 0.9; b.Turn += b.Vx * 0.3; }
                    if (++b.Lie > 60 * 30 || Screen.Off(b.X, b.Y, 10)) _all.RemoveAt(i);
                    continue;
                }
                b.X += b.Vx;
                b.Z += b.Vz;
                b.Turn += 0.12 + Math.Abs(b.Vx) * 0.3;
                b.Vz = Snow ? Math.Max(-1.1, b.Vz - 0.03) : b.Vz - 0.17;
                if (b.Z > 0) continue;
                b.Z = 0;
                if (Snow) { _all.RemoveAt(i); continue; }
                if (Rain) { _marks.Add((b.X, b.Y, 0)); _all.RemoveAt(i); continue; }
                if (b.Bounces++ >= 2) b.Lie = 0;
                else (b.Vz, b.Vx) = (b.Bounces == 1 ? 1.5 : 0.7, b.Vx + (s_rng.NextDouble() - 0.5) * 0.9);
            }
            for (int i = _marks.Count - 1; i >= 0; i--)
                if (_marks[i].T > 9) _marks.RemoveAt(i);
                else _marks[i] = _marks[i] with { T = _marks[i].T + 1 };
        }
        foreach (var (x, y, _) in _marks) Game.Graphics.DrawWorldStanding(s_crown, 0, (int)x - 2, (int)y - 1, (int)y);
        foreach (var b in _all)
        {
            if (b.T < 0) continue;
            if (b.Dot != null)
            {
                Game.Graphics.DrawWorldInFront(b.Dot, 0, (int)b.X, (int)(b.Y - b.Z), 3);
                continue;
            }
            var p = b.Sheet.Pose("fall");
            int f = p[(int)b.Turn % p.Length], left = 60 * 30 - b.Lie;
            var img = b.Lie >= 0 && left < 60 ? b.Sheet.Faded(Math.Max(1, left / 20)) : b.Sheet.Image;
            Art.Shade((int)b.X, (int)b.Y, b.Z, b.Sheet.W);
            Game.Graphics.DrawWorldStanding(img, f, (int)b.X - b.Sheet.W / 2, (int)(b.Y - b.Z) - b.Sheet.H + 1, (int)b.Y + 1);
        }
        // (what lies on the ground stays there as long as it is seen, the moment over or not)
        return _left > 0 || _all.Count > 0;
    }

    public void Leave() => _left = Math.Min(_left, 1);

    public void End() { _all.Clear(); _marks.Clear(); }
}

/// <summary>A whirl of the wind crossing the land: its turning column (sand, snow, ash), what it has picked up spinning
/// round it, dust at its foot.</summary>
internal sealed class Whirl : IAct
{
    private static readonly Random s_rng = new();
    /// <summary>The column's sheet (null: only what it carries, leaves).</summary>
    public string Column;
    public string[] Carries = System.Array.Empty<string>();
    public uint[] Dust;
    public int Bits = 22;
    public double Speed = 0.7;
    private double _x, _y, _vx, _lean;
    private readonly List<(double A, double R, double H, double S, Sheet Sheet, ModImage Dot)> _bits = new();
    private readonly List<(double X, double Y, double Vx, int T)> _dust = new();
    private ModImage[] _dots;
    private int _t;

    public bool Begin()
    {
        if (Column != null && Sheet.Get(Column) == null || Carries.Any(c => Sheet.Get(c) == null))
            return false;
        _dots ??= Dust.SelectMany(c => new[] { Art.Make(new[] { "d" }, new() { ['d'] = c }), Art.Make(new[] { "dd", ".d" }, new() { ['d'] = c }) }).ToArray();
        // over open ground, along a line of it
        if (!Ways.Land(8, 24, out _, out _y))
            return false;
        var v = Game.World.View;
        bool right = Game.Weather.Wind >= 0;
        _x = right ? v.X - 44 : v.X + v.Width + 44;
        _vx = (right ? 1 : -1) * Speed;
        _bits.Clear();
        _dust.Clear();
        for (int i = 0; i < Bits; i++)
            _bits.Add((s_rng.NextDouble() * Math.Tau, 0.6 + s_rng.NextDouble() * 0.7, s_rng.NextDouble() * 30, 0.13 + s_rng.NextDouble() * 0.09,
                Carries.Length > 0 && (Column == null || i % 3 == 0) ? Sheet.Get(Carries[s_rng.Next(Carries.Length)]) : null, _dots[s_rng.Next(_dots.Length)]));
        _t = 0;
        return true;
    }

    public bool Step(bool running)
    {
        if (running)
        {
            _t++;
            double pace = 0.6 + 0.6 * Math.Sin(_t * 0.013) * Math.Sin(_t * 0.007);   // it stops, dances on the spot, goes on
            _x += _vx * Math.Max(0.15, pace + 0.4);
            _y += Math.Sin(_t * 0.021) * 0.22;
            _lean = Math.Sin(_t * 0.03) * 2.2;
            for (int i = 0; i < _bits.Count; i++)
                _bits[i] = _bits[i] with { A = _bits[i].A + _bits[i].S, H = _bits[i].H >= 32 ? 0 : _bits[i].H + 0.09 };
            if (_t % 5 == 0) _dust.Add((_x + s_rng.Next(-5, 6), _y + s_rng.Next(-1, 3), -Math.Sign(_vx) * (0.1 + s_rng.NextDouble() * 0.3), 0));
            for (int i = _dust.Count - 1; i >= 0; i--)
                if (_dust[i].T > 26) _dust.RemoveAt(i);
                else _dust[i] = _dust[i] with { X = _dust[i].X + _dust[i].Vx, T = _dust[i].T + 1 };
        }
        foreach (var d in _dust)
            Game.Graphics.DrawWorldStanding(_dots[d.T < 12 ? 1 : 0], 0, (int)d.X, (int)(d.Y - d.T * 0.14), (int)d.Y);
        Art.Shade((int)_x, (int)_y, 0, 12);
        foreach (bool front in new[] { false, true })
        {
            foreach (var b in _bits)
            {
                if (Math.Sin(b.A) > 0 != front) continue;
                double r = (3 + b.H * 0.26) * b.R, x = _x + Math.Cos(b.A) * r + _lean * b.H / 24, y = _y + Math.Sin(b.A) * r * 0.35;
                var img = b.Sheet?.Image ?? b.Dot;
                int f = b.Sheet == null ? 0 : b.Sheet.Pose("fall")[(int)(b.A * 2) % 4];
                Game.Graphics.DrawWorldStanding(img, f, (int)x - (b.Sheet?.W ?? 0) / 2, (int)(y - b.H), (int)_y + (front ? 2 : 0));
            }
            if (front || Column == null) continue;
            var c = Sheet.Get(Column);
            Game.Graphics.DrawWorldStanding(c.Image, c.Pose("turn")[_t / 4 % c.Pose("turn").Length], (int)(_x + _lean * 0.4) - c.W / 2, (int)_y - c.H + 1, (int)_y + 1);
        }
        return _t < 200 || !Screen.Off(_x - 20, _y - 40, 40, 48);
    }

    public void End() { _bits.Clear(); _dust.Clear(); }
}

/// <summary>Things rolling over the land: tumbleweeds bounding with the wind, a stone come loose from the slope with its
/// gravel. They go round what blocks.</summary>
internal sealed class Rolling : IAct
{
    private static readonly Random s_rng = new();
    public string Kind;
    public int Least = 1, Most = 3;
    public uint Dust = Art.Rgb(200, 176, 128);
    private ModImage _dot;
    private sealed class One { public double X, Y, Z, Vz, V, Turn; public List<(double X, double Y)> Way; public int At, Wait; }
    private readonly List<One> _all = new();
    private readonly List<(double X, double Y, double Z, double Vx, double Vz, int T)> _dust = new();

    public bool Begin()
    {
        if (Sheet.Get(Kind) == null)
            return false;
        _dot ??= Art.Make(new[] { "dd", "d." }, new() { ['d'] = Dust });
        _all.Clear();
        _dust.Clear();
        var v = Game.World.View;
        int n = s_rng.Next(Least, Most + 1);
        for (int i = 0; i < n; i++)
            for (int tries = 0; tries < 8; tries++)
            {
                if (!Ways.Land(8, 16, out double mx, out double my)) return false;
                // in from the windward side, across, out of the other
                double dir = Game.Weather.Wind >= 0 ? 1 : -1;
                var a = Ways.Out(mx, my, mx + dir * 60, my);
                var b = Ways.Out(mx, my, mx - dir * 60, my);
                if (a == null || b == null || (b[^1].X - a[^1].X) * dir < v.Width * 0.5) continue;
                a.Reverse();
                a.Add((mx, my));
                a.AddRange(b);
                _all.Add(new One { X = a[0].X, Y = a[0].Y, Way = a, At = 1, V = 0.9 + s_rng.NextDouble() * 0.5, Wait = i * s_rng.Next(40, 120) });
                break;
            }
        return _all.Count > 0;
    }

    public bool Step(bool running)
    {
        var sheet = Sheet.Get(Kind);
        if (running)
        {
            for (int i = _all.Count - 1; i >= 0; i--)
            {
                var b = _all[i];
                if (b.Wait-- > 0) continue;
                double gust = 1 + 0.45 * Math.Sin(b.X * 0.02 + i) + Math.Min(0.8, Game.Weather.WindSpeed * 0.15), left = b.V * gust;
                while (left > 0 && b.At < b.Way.Count)
                {
                    double dx = b.Way[b.At].X - b.X, dy = b.Way[b.At].Y - b.Y, d = Math.Sqrt(dx * dx + dy * dy);
                    if (d <= left) { (b.X, b.Y) = b.Way[b.At++]; left -= d; }
                    else { b.X += dx / d * left; b.Y += dy / d * left; left = 0; }
                }
                b.Turn += b.V * gust * 0.16;
                b.Vz -= 0.13;
                b.Z += b.Vz;
                if (b.Z <= 0)
                {
                    b.Z = 0;
                    b.Vz = 0.7 + s_rng.NextDouble() * 1.6;
                    _dust.Add((b.X + s_rng.Next(-4, 5), b.Y, 1, (s_rng.NextDouble() - 0.5) * 0.8, 0.5 + s_rng.NextDouble() * 0.6, 0));
                }
                if (b.At >= b.Way.Count) _all.RemoveAt(i);
            }
            for (int i = _dust.Count - 1; i >= 0; i--)
            {
                var d = _dust[i];
                d = d with { X = d.X + d.Vx, Z = Math.Max(0, d.Z + d.Vz), Vz = d.Vz - 0.08, T = d.T + 1 };
                if (d.T > 24) _dust.RemoveAt(i);
                else _dust[i] = d;
            }
        }
        foreach (var d in _dust) Game.Graphics.DrawWorldStanding(_dot, 0, (int)d.X, (int)(d.Y - d.Z), (int)d.Y);
        foreach (var b in _all)
        {
            if (b.Wait > 0) continue;
            var p = sheet.Pose("roll");
            Art.Shade((int)b.X, (int)b.Y, b.Z, sheet.W * 7 / 10);
            Game.Graphics.DrawWorldStanding(sheet.Image, p[(int)b.Turn % p.Length], (int)b.X - sheet.W / 2, (int)(b.Y - b.Z) - sheet.H + 1, (int)b.Y + 1, 2, Game.Weather.Wind > 0);
        }
        return _all.Count > 0 || _dust.Count > 0;
    }

    public void End() { _all.Clear(); _dust.Clear(); }
}

/// <summary>Stones that come loose on the mountain: from above the screen, faster and higher down a cliff's face, slower on
/// the flat, where they roll to a stop.</summary>
internal sealed class Slide : IAct
{
    private static readonly Random s_rng = new();
    public int Least = 2, Most = 4;
    private ModImage _dot;
    private sealed class One { public double X, Y, Z, Vx, V, Vz, Turn; public int Wait, Lie = -1; }
    private readonly List<One> _all = new();
    private readonly List<(double X, double Y, double Z, double Vx, double Vz, int T)> _dust = new();
    private const int kLies = 60 * 30;
    private bool _heard;

    // what a stone may go over: the ground and the cliffs' faces - no water, no pit, no rock lying there
    private static bool Falls(double x, double y) =>
        Game.World.Tiles.BehaviorAt((int)x, (int)y) is not { } b || !Spots.Wet((int)x, (int)y) && !Spots.Rock((int)x, (int)y) && (int)b is not 0x20;

    public bool Begin()
    {
        if (Sheet.Get("stone") == null)
            return false;
        _dot ??= Art.Make(new[] { "dd", "d." }, new() { ['d'] = Art.Rgb(168, 152, 136) });
        _all.Clear();
        _dust.Clear();
        _heard = false;
        var v = Game.World.View;
        for (int tries = 0; tries < 60; tries++)
        {
            // a cliff to come down in the upper two thirds of the picture, nothing in the way under it
            int x = v.X + s_rng.Next(24, v.Width - 24), faces = 0, y = v.Y - 8;
            if (Math.Abs(x - Game.Link.X - 8) < 28) continue;
            for (; y < v.Y + v.Height && Falls(x - 5, y) && Falls(x + 5, y); y += 8)
                if (y < v.Y + v.Height * 2 / 3 && !Ground.Walkable(x, y)) faces++;
            if (y < v.Y + v.Height * 0.6 || faces < 4) continue;
            for (int i = s_rng.Next(Least, Most + 1); i > 0; i--)
                _all.Add(new One { X = x + s_rng.Next(-6, 7), Y = v.Y - 14, V = 0.8 + s_rng.NextDouble() * 0.6, Vx = (s_rng.NextDouble() - 0.5) * 0.3, Wait = (i - 1) * s_rng.Next(14, 50) });
            return true;
        }
        return false;
    }

    public bool Step(bool running)
    {
        var sheet = Sheet.Get("stone");
        if (running)
        {
            for (int i = _all.Count - 1; i >= 0; i--)
            {
                var b = _all[i];
                if (b.Wait-- > 0) continue;
                if (b.Lie >= 0)
                {
                    if (++b.Lie > kLies || Screen.Off(b.X, b.Y, 10)) _all.RemoveAt(i);
                    continue;
                }
                bool steep = !Ground.Walkable((int)b.X, (int)b.Y) || b.Y < Game.World.View.Y;
                b.V = steep ? Math.Min(2.6, b.V + 0.05) : b.V * 0.975;
                double nx = b.X + b.Vx * b.V, ny = b.Y + b.V;
                if (!Falls(nx, ny + 2)) (b.Vx, b.V, nx, ny) = (-b.Vx, b.V * 0.4, b.X, b.Y);   // against something: it stops there
                (b.X, b.Y) = (nx, ny);
                b.Turn += b.V * 0.17;
                b.Vz -= 0.15;
                b.Z += b.Vz;
                if (b.Z <= 0)
                {
                    if (!_heard && !Screen.Off(b.X, b.Y, 1)) { _heard = true; Sounds.At("stones", b.X, b.Y, 0.8f); }
                    double hit = b.V;
                    b.Z = 0;
                    b.Vz = steep ? 0.6 + s_rng.NextDouble() * 1.2 : b.V * 0.55;
                    if (hit > 0.7)
                        for (int k = steep ? 3 : 2; k > 0; k--) _dust.Add((b.X + s_rng.Next(-4, 5), b.Y, 1, (s_rng.NextDouble() - 0.5) * 0.8, 0.5 + s_rng.NextDouble() * 0.6, 0));
                    if (!steep) b.Vx = Math.Clamp(b.Vx + (s_rng.NextDouble() - 0.5) * 0.5, -0.8, 0.8);
                    if (b.V < 0.16) b.Lie = 0;
                }
                if (b.Y > Game.World.View.Y + Game.World.View.Height + 30) _all.RemoveAt(i);
            }
            for (int i = _dust.Count - 1; i >= 0; i--)
            {
                var d = _dust[i];
                d = d with { X = d.X + d.Vx, Z = Math.Max(0, d.Z + d.Vz), Vz = d.Vz - 0.08, T = d.T + 1 };
                if (d.T > 24) _dust.RemoveAt(i);
                else _dust[i] = d;
            }
        }
        foreach (var d in _dust) Game.Graphics.DrawWorldStanding(_dot, 0, (int)d.X, (int)(d.Y - d.Z), (int)d.Y);
        foreach (var b in _all)
        {
            if (b.Wait > 0) continue;
            var p = sheet.Pose("roll");
            var img = b.Lie > kLies - 60 ? sheet.Faded(Math.Max(1, (kLies - b.Lie) / 20)) : sheet.Image;
            Art.Shade((int)b.X, (int)b.Y, b.Z, sheet.W * 7 / 10);
            Game.Graphics.DrawWorldStanding(img, p[(int)b.Turn % p.Length], (int)b.X - sheet.W / 2, (int)(b.Y - b.Z) - sheet.H + 1, (int)b.Y + 1);
        }
        return _all.Count > 0 || _dust.Count > 0;
    }

    public void End() { _all.Clear(); _dust.Clear(); }
}

/// <summary>Little lights that come and go in places of a kind: the sun on the water, frost glittering, crystals, bubbles
/// rising through the marsh.</summary>
internal sealed class Glitter : IAct
{
    private static readonly Random s_rng = new();
    public Func<int, int, bool> Kind;
    public uint Color = Art.Rgb(255, 255, 255), Rim = Art.Rgb(200, 232, 255);
    public LightColor? Light;
    public int Most = 14, Rate = 6, Seconds = 40;
    /// <summary>In waves crossing the water (the sun on it), not anywhere.</summary>
    public bool Waves;
    /// <summary>They hang in the air and fall slowly (diamond dust).</summary>
    public bool Falls;
    private ModImage[] _pics;
    private readonly List<(double X, double Y, int T, int Size)> _now = new();
    private List<(int X, int Y)> _places;
    private int _left;

    public bool Begin()
    {
        Dictionary<char, uint> ink = new() { ['c'] = Color, ['r'] = Rim };
        _pics ??= new[] { new[] { "r" }, new[] { ".r.", "rcr", ".r." }, new[] { "..r..", "..c..", "rcccr", "..c..", "..r.." }, new[] { "...r...", "...c...", "..rcr..", "rcccccr", "..rcr..", "...c...", "...r..." } }.Select(r => Art.Make(r, ink)).ToArray();
        _now.Clear();
        _places = Spots.All(Kind, 4);
        _left = Seconds * 60;
        return _places.Count > 4;
    }

    public bool Step(bool running)
    {
        if (running)
        {
            if (--_left % 60 == 0) _places = Spots.All(Kind, 4);
            if (_left > 0 && _places.Count > 0 && _now.Count < Most && s_rng.Next(Rate) == 0)
            {
                var p = _places[s_rng.Next(_places.Count)];
                if (Waves)
                {
                    // where the wave is now: a slanting band sliding over the water
                    var band = _places.Where(q => Math.Abs(((q.X * 0.6 + q.Y * 1.3 - _left * 0.35) % 90 + 90) % 90 - 45) < 9).ToList();
                    if (band.Count > 0) p = band[s_rng.Next(band.Count)];
                }
                _now.Add((p.X + s_rng.Next(8), p.Y + s_rng.Next(8), 0, s_rng.Next(2) == 0 ? 2 : 1));
            }
            for (int i = _now.Count - 1; i >= 0; i--)
                if (_now[i].T > 34) _now.RemoveAt(i);
                else _now[i] = _now[i] with { T = _now[i].T + 1, Y = _now[i].Y + (Falls ? 0.2 : 0) };
        }
        foreach (var p in _now)
        {
            int k = p.T < 5 || p.T > 29 ? 0 : p.T is < 10 or > 24 ? 1 : p.Size == 2 ? (p.T is > 14 and < 20 ? 3 : 2) : p.T is > 13 and < 21 ? 2 : 1;
            if (Light is { } g && p.Size == 2) Game.World.Lights.Glow((int)p.X, (int)p.Y, 8, g, 0f, (float)Math.Sin(Math.PI * p.T / 35));
            var img = _pics[k];
            if (Falls) Game.Graphics.DrawWorldInFront(img, 0, (int)p.X - img.Width / 2, (int)p.Y - img.Height / 2, 3);
            else Art.OnGround(img, 0, (int)p.X - img.Width / 2, (int)p.Y - img.Height / 2);
        }
        return _left > 0 || _now.Count > 0;
    }

    public void Leave() => _left = Math.Min(_left, 1);

    public void End() => _now.Clear();
}

/// <summary>Bubbles coming up through still water: one swells, bursts, a ring; in the Dark World a puff of gas climbs out
/// of it.</summary>
internal sealed class Bubbles : IAct
{
    private static readonly Random s_rng = new();
    public uint Color = Art.Rgb(216, 240, 232), Shade = Art.Rgb(112, 152, 136);
    public uint? Gas;
    public LightColor? Light;
    public int Most = 7, Rate = 18, Seconds = 40;
    private ModImage[] _bubble, _gas;
    private readonly List<(int X, int Y, int T, int Last)> _all = new();
    private readonly List<(double X, double Y, int T)> _puffs = new();
    private readonly List<(int X, int Y, int T)> _rings = new();
    private List<(int X, int Y)> _places;
    private int _left;

    private static bool Still(int x, int y) => Spots.Wet(x, y) && Spots.Wet(x, y + 8);

    public bool Begin()
    {
        Dictionary<char, uint> ink = new() { ['w'] = Art.Rgb(255, 255, 255), ['c'] = Color, ['s'] = Shade };
        _bubble ??= new[] { new[] { "c" }, new[] { "cc", "cs" }, new[] { ".cc.", "cw.s", "c..s", ".ss." }, new[] { ".ccc.", "cw..s", "c...s", "c...s", ".sss." }, new[] { "c.c.c", ".....", "s...s" } }.Select(r => Art.Make(r, ink)).ToArray();
        if (Gas is { } g)
            _gas ??= Enumerable.Range(0, 4).Select(k => Puff(6 + k * 3, g, 190 - k * 45)).ToArray();
        _all.Clear();
        _puffs.Clear();
        _rings.Clear();
        _places = Spots.All(Still, 12);
        _left = Seconds * 60;
        return _places.Count > 2;
    }

    // a soft round cloud (dithered)
    private static ModImage Puff(int d, uint c, int alpha)
    {
        var px = new uint[d * d];
        for (int y = 0; y < d; y++)
            for (int x = 0; x < d; x++)
            {
                double dx = (x - (d - 1) / 2.0) / (d / 2.0), dy = (y - (d - 1) / 2.0) / (d / 2.0), r = dx * dx + dy * dy;
                if (r < 1) px[y * d + x] = c & 0xffffffu | (uint)(alpha * (1 - r * 0.7)) << 24;
            }
        return Art.Soft(d, d, px);
    }

    public bool Step(bool running)
    {
        if (running)
        {
            if (--_left % 60 == 0) _places = Spots.All(Still, 12);
            if (_left > 0 && _places.Count > 0 && _all.Count < Most && s_rng.Next(Rate) == 0)
            {
                // a few together from the same spot of mud
                var (x, y) = _places[s_rng.Next(_places.Count)];
                for (int i = s_rng.Next(1, 4), k = 0; k < i; k++) _all.Add((x + s_rng.Next(10), y + s_rng.Next(8), -k * s_rng.Next(8, 22), s_rng.Next(34, 70)));
            }
            for (int i = _all.Count - 1; i >= 0; i--)
            {
                var b = _all[i];
                if (b.T + 1 > b.Last + 6)
                {
                    _all.RemoveAt(i);
                    _rings.Add((b.X, b.Y, 0));
                    if (Gas != null) _puffs.Add((b.X, b.Y - 2, 0));
                }
                else _all[i] = b with { T = b.T + 1 };
            }
            for (int i = _puffs.Count - 1; i >= 0; i--)
                if (_puffs[i].T > 110) _puffs.RemoveAt(i);
                else _puffs[i] = (_puffs[i].X + Math.Sin(_puffs[i].T * 0.07) * 0.15 + Math.Clamp(Game.Weather.Wind, -2, 2) * 0.08, _puffs[i].Y - 0.22, _puffs[i].T + 1);
            for (int i = _rings.Count - 1; i >= 0; i--)
                if (_rings[i].T > 34) _rings.RemoveAt(i);
                else _rings[i] = _rings[i] with { T = _rings[i].T + 1 };
        }
        foreach (var r in _rings) Art.Ring(r.X, r.Y, r.T);
        foreach (var b in _all)
        {
            if (b.T < 0) continue;
            int k = b.T > b.Last ? 4 : Math.Min(3, b.T * 5 / b.Last);
            Art.OnGround(_bubble[k], 0, b.X - _bubble[k].Width / 2, b.Y - _bubble[k].Height / 2);
        }
        foreach (var p in _puffs)
        {
            var img = _gas[Math.Min(3, p.T / 28)];
            if (Light is { } g) Game.World.Lights.Glow((int)p.X, (int)p.Y, 12, g, 0.1f, 0.5f * (1 - p.T / 111f));
            Game.Graphics.DrawWorldInFront(img, 0, (int)p.X - img.Width / 2, (int)p.Y - img.Height / 2, 3);
        }
        return _left > 0 || _all.Count > 0 || _puffs.Count > 0 || _rings.Count > 0;
    }

    public void Leave() => _left = Math.Min(_left, 1);

    public void End() { _all.Clear(); _puffs.Clear(); _rings.Clear(); }
}

/// <summary>The ants' road: out along one side of it, back along the other with a crumb or a bit of leaf, round what
/// blocks, from past one edge of the screen to past another.</summary>
internal sealed class AntRoad : IAct
{
    private static readonly Random s_rng = new();
    private static ModImage[] s_black, s_red;
    private static ModImage s_leaf, s_crumb;
    private List<(double X, double Y)> _way;
    private double _length;
    private ModImage[] _ant;
    private bool _hill;
    private int _heap;
    private const int kGrain = 200;   // frames for the hill to grow a step
    private readonly List<(double D, bool Back, double V, int P)> _ants = new();
    private int _t;

    private static ModImage[] Ant(uint body, uint light) => new[] { new[] { "kbk" }, new[] { "kk" } }.Select(r => Art.Make(r, new() { ['k'] = body, ['b'] = light })).ToArray();

    public bool Begin()
    {
        s_black ??= Ant(Art.Rgb(32, 24, 32), Art.Rgb(88, 72, 88));
        s_red ??= Ant(Art.Rgb(136, 40, 24), Art.Rgb(216, 96, 56));
        s_leaf ??= Art.Make(new[] { ".g", "gg" }, new() { ['g'] = Art.Rgb(136, 208, 72) });
        s_crumb ??= Art.Make(new[] { "ww" }, new() { ['w'] = Art.Rgb(248, 240, 208) });
        _ant = Game.World.Biome is Biome.Mountain or Biome.Desert ? s_red : s_black;
        _hill = false;
        List<(double X, double Y)> a = null;
        double mx = 0, my = 0;
        for (int tries = 0; a == null && tries < 6; tries++)
            if (Ways.Land(8, 32, out mx, out my))
                a = Ways.Out(mx, my, mx + s_rng.Next(-60, 61), my + 40);
        if (a == null)
            return false;
        // the other way out, across from the first; none: their hill is here
        var b = Ways.Out(mx, my, a[^1].X, a[^1].Y);
        a.Reverse();
        a.Add((mx, my));
        if (b != null && Math.Abs(b[^1].X - a[0].X) + Math.Abs(b[^1].Y - a[0].Y) >= 160) a.AddRange(b);
        else _hill = true;
        _way = a;
        _length = 0;
        for (int i = 1; i < a.Count; i++) _length += Dist(a[i - 1], a[i]);
        _ants.Clear();
        _t = _heap = 0;
        return true;
    }

    private static double Dist((double X, double Y) a, (double X, double Y) b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

    // a point of the road, a little winding, and which way it runs there
    private (double X, double Y, double Dx, double Dy) At(double d)
    {
        double at = d;
        for (int i = 1; i < _way.Count; i++)
        {
            double l = Dist(_way[i - 1], _way[i]);
            if (d <= l && l > 0)
            {
                double k = d / l, dx = (_way[i].X - _way[i - 1].X) / l, dy = (_way[i].Y - _way[i - 1].Y) / l, w = Math.Sin(at * 0.045) * 3 + Math.Sin(at * 0.11) * 1.2;
                return (_way[i - 1].X + (_way[i].X - _way[i - 1].X) * k - dy * w, _way[i - 1].Y + (_way[i].Y - _way[i - 1].Y) * k + dx * w, dx, dy);
            }
            d -= l;
        }
        return (_way[^1].X, _way[^1].Y, 1, 0);
    }

    public bool Step(bool running)
    {
        if (running)
        {
            _t++;
            if (_t < 60 * 50 && _t % 11 == 0 && s_rng.Next(5) > 0)
                _ants.Add((0, _t % 22 == 0 && _t > 500, 0.3 + s_rng.NextDouble() * 0.12, s_rng.Next(100)));
            for (int i = _ants.Count - 1; i >= 0; i--)
            {
                var a = _ants[i];
                double pause = (_t + a.P * 7) % 260 < 14 ? 0 : 1;   // feelers meet, on again
                a = a with { D = a.D + a.V * pause };
                if (a.D > _length) _ants.RemoveAt(i);
                else _ants[i] = a;
            }
        }
        // the hill: grain by grain as they work, and back into the ground once they are gone
        if (_hill && Sheet.Get("anthill") is { } hill)
        {
            _heap = Math.Clamp(_heap + (!running ? 0 : _t < 60 * 50 || _ants.Count > 0 ? 1 : -1), 0, 5 * kGrain - 1);
            if (_heap > 0)
                Art.OnGround(hill.Image, hill.Pose("grow")[_heap / kGrain], (int)_way[^1].X - hill.W / 2, (int)_way[^1].Y - hill.H + 1);
        }
        foreach (var a in _ants)
        {
            var (x, y, dx, dy) = At(a.Back ? _length - a.D : a.D);
            int side = a.Back ? 2 : -2;
            x += -dy * side + Math.Sin(_t * 0.2 + a.P) * 0.5;
            y += dx * side;
            Art.OnGround(_ant[Math.Abs(dx) > 0.4 ? 0 : 1], 0, (int)x - 1, (int)y);
            if (a.Back && a.P % 3 > 0) Art.OnGround(a.P % 3 == 1 ? s_leaf : s_crumb, 0, (int)x - 1, (int)y - 2);
        }
        return _t < 60 * 50 || _ants.Count > 0 || _heap > 0;
    }

    public void End() => _ants.Clear();
}

/// <summary>A column of gnats dancing up and down in the last light, over the water or the path; it opens round Link and
/// closes behind him. In the Dark World, flies: round something, or round Link himself.</summary>
internal sealed class Column : IAct
{
    private static readonly Random s_rng = new();
    public int Many = 46, Seconds = 45, Columns = 2;
    public uint Color = Art.Rgb(56, 40, 40), Glint = Art.Rgb(248, 232, 184);
    public double Wide = 9, High = 26;
    public bool OverWater, OnLink;
    public string Hum;
    private ModImage _dot, _shine;
    private readonly List<(double Px, double Py, double P, double V)> _bits = new();
    private readonly List<double[]> _at = new();
    private int _t;
    private double _out;

    public bool Begin()
    {
        _dot ??= Art.Make(new[] { "k" }, new() { ['k'] = Color });
        _shine ??= Art.Make(new[] { "k" }, new() { ['k'] = Glint });
        _at.Clear();
        _bits.Clear();
        for (int c = 0; c < (OnLink ? 1 : Columns); c++)
        {
            double x, y;
            if (OnLink) (x, y) = (Game.Link.X + 8, Game.Link.Y + 20);
            else if (!(OverWater && Ways.Place((px, py) => Spots.Wet((int)px, (int)py), 30, 30, out x, out y)) && !Ways.Land(8, 40, out x, out y)) return false;
            var (fx, fy) = Ways.Sky(x, y, 40);
            _at.Add(new[] { fx, fy, x, y });
        }
        for (int i = 0; i < Many; i++) _bits.Add((s_rng.NextDouble() * 2 - 1, s_rng.NextDouble(), s_rng.NextDouble() * Math.Tau, 0.05 + s_rng.NextDouble() * 0.06));
        (_t, _out) = (0, 0);
        if (Hum != null) Sounds.At(Hum, _at[0][2], _at[0][3], 0.3f);
        return true;
    }

    public bool Step(bool running)
    {
        bool over = _t > Seconds * 60, seen = false;
        if (running)
        {
            _t++;
            if (over) _out = Math.Min(1.4, _out + 0.02);
        }
        double lx = Game.Link.X + 8, ly = Game.Link.Y + 14;
        for (int c = 0; c < _at.Count; c++)
        {
            var a = _at[c];
            if (running)
            {
                if (OnLink && !over) (a[2], a[3]) = (lx + Math.Sin(_t * 0.02) * 10, ly + 8);
                if (over) { a[0] += (a[0] < Game.World.View.X + Game.World.View.Width / 2.0 ? -1 : 1) * _out; a[1] -= _out * 0.2; }
                else
                {
                    double dx = a[2] - a[0], dy = a[3] - a[1], d = Math.Sqrt(dx * dx + dy * dy), v = Math.Min(OnLink ? 1.3 : 0.9, d * 0.04);
                    if (d > 0.5) { a[0] += dx / d * v; a[1] += dy / d * v; }
                }
            }
            double sway = Math.Sin(_t * 0.017 + c * 2) * 4;
            Actor.Moon(a[0], a[1] - 8 - High * 0.5, High * 0.6 + 8);
            foreach (var b in _bits)
            {
                double up = 0.5 + 0.5 * Math.Sin(_t * b.V + b.P), x = a[0] + sway * up + b.Px * Wide * (0.5 + 0.5 * Math.Cos(_t * b.V * 0.7 + b.P * 3)), y = a[1] - 8 - (b.Py * 0.4 + up * 0.6) * High;
                double dx = x - lx, dy = y - ly;
                if (!OnLink && dx * dx + dy * dy < 220) x += Math.Sign(dx == 0 ? 1 : dx) * (15 - Math.Sqrt(dx * dx + dy * dy));
                Game.Graphics.DrawWorldInFront(Math.Sin(_t * b.V * 2 + b.P * 5) > 0.75 ? _shine : _dot, 0, (int)x, (int)y, 3);
            }
            if (!Screen.Off(a[0] - Wide - 5, a[1] - High - 10, Wide * 2 + 10, High + 12)) seen = true;
        }
        return !over || seen;
    }

    public void Leave() => _t = Math.Max(_t, Seconds * 60);

    public void End() => _bits.Clear();
}

/// <summary>Threads of gossamer adrift in the morning light, a spider the size of a pinhead at the end of some.</summary>
internal sealed class Gossamer : IAct
{
    private static readonly Random s_rng = new();
    private static ModImage s_lit, s_dim, s_spider;
    public int Most = 9, Seconds = 40;
    private readonly List<(double X, double Y, double P, double L, bool Rider)> _all = new();
    private int _left, _t;

    public bool Begin()
    {
        s_lit ??= Art.Make(new[] { "w" }, new() { ['w'] = Art.Rgb(255, 255, 255) });
        s_dim ??= Art.Make(new[] { "w" }, new() { ['w'] = Art.Rgb(200, 216, 224) });
        s_spider ??= Art.Make(new[] { "k.k", ".k.", "k.k" }, new() { ['k'] = Art.Rgb(56, 40, 32) });
        _all.Clear();
        (_left, _t) = (Seconds * 60, 0);
        return true;
    }

    public bool Step(bool running)
    {
        var v = Game.World.View;
        double wind = (Game.Weather.Wind < 0 ? -1 : 1) * Math.Clamp(Math.Abs(Game.Weather.Wind), 0.4, 2);
        if (running)
        {
            _t++;
            if (--_left > 0 && _all.Count < Most && s_rng.Next(70) == 0)
                _all.Add((Screen.Windward(34), v.Y + s_rng.Next(v.Height), s_rng.NextDouble() * 9, 14 + s_rng.Next(16), s_rng.Next(3) == 0));
            for (int i = _all.Count - 1; i >= 0; i--)
            {
                var g = _all[i];
                g = g with { X = g.X + wind * 0.45, Y = g.Y + Math.Sin(_t * 0.013 + g.P) * 0.25, P = g.P + 0.01 };
                if (wind > 0 ? g.X > v.X + v.Width + 40 : g.X < v.X - 40) _all.RemoveAt(i);
                else _all[i] = g;
            }
        }
        foreach (var g in _all)
        {
            // a long thin curve, a gleam sliding along it
            for (int k = 0; k < g.L; k++)
            {
                double u = k / g.L, x = g.X - Math.Sign(wind) * k * 0.9, y = g.Y + Math.Sin(u * 4 + g.P * 3 + _t * 0.03) * 3 * u + k * 0.25;
                double shine = Math.Abs(((_t * 0.012 + g.P) % 1.6) - u);
                if (shine < 0.22) Game.Graphics.DrawWorldInFront(s_lit, 0, (int)x, (int)y, 3);
                else if (k % 3 == 0) Game.Graphics.DrawWorldInFront(s_dim, 0, (int)x, (int)y, 3);
            }
            if (g.Rider) Game.Graphics.DrawWorldInFront(s_spider, 0, (int)g.X - 1, (int)g.Y - 1, 3);
        }
        return _left > 0 || _all.Count > 0;
    }

    public void Leave() => _left = Math.Min(_left, 1);

    public void End() => _all.Clear();
}

/// <summary>Stars falling: one, or a rain of them all from the same point of the sky; each a white head and a long trail
/// thinning out behind it.</summary>
internal sealed class FallingStars : IAct
{
    private static readonly Random s_rng = new();
    public int Many = 1, Seconds = 2;
    public uint Color = Art.Rgb(255, 255, 240), Tail = Art.Rgb(152, 192, 255);
    public LightColor Light = LightColor.White;
    private ModImage _head, _dot, _dim;
    private sealed class Star { public double X, Y, Vx, Vy; public int T, Wait; }
    private readonly List<Star> _all = new();
    private static readonly (double Away, float Radius, float Strength)[] kTrail = { (10, 12, 0.95f), (19, 10, 0.8f), (27, 8.5f, 0.6f), (34, 7, 0.4f) };

    public bool Begin()
    {
        _head ??= Art.Make(new[] { "..t..", ".www.", "twwwt", ".www.", "..t.." }, new() { ['w'] = Color, ['t'] = Tail });
        _dot ??= Art.Make(new[] { "ww", "ww" }, new() { ['w'] = Color });
        _dim ??= Art.Make(new[] { "t" }, new() { ['t'] = Tail });
        _all.Clear();
        var v = Game.World.View;
        double dir = s_rng.Next(2) * 2 - 1;
        for (int i = 0; i < Many; i++)
        {
            double sp = 3.6 + s_rng.NextDouble() * 2.4, x = v.X + v.Width * (0.5 - dir * (0.2 + s_rng.NextDouble() * 0.55)), fall = 0.42 + s_rng.NextDouble() * 0.18;
            _all.Add(new Star { X = x, Y = v.Y - 14, Vx = dir * sp, Vy = sp * fall, Wait = Many == 1 ? 0 : s_rng.Next(Seconds * 60) });
        }
        if (Many == 1) Sounds.At("chime", _all[0].X, v.Y, 0.25f);
        return true;
    }

    public bool Step(bool running)
    {
        var v = Game.World.View;
        foreach (var s in _all.ToList())
        {
            if (running)
            {
                if (s.Wait > 0)
                {
                    if (--s.Wait == 0 && _all.Count(o => o.Wait == 0) > 3) s.Wait = 20;
                    if (s.Wait == 0) s.Y = v.Y - 14;
                    continue;
                }
                s.T++;
                s.X += s.Vx;
                s.Y += s.Vy;
                double tail = 26 * Math.Abs(s.Vx);
                if (s.Y - 26 * s.Vy > v.Y + v.Height + 30 || (s.Vx > 0 ? s.X - tail > v.X + v.Width + 30 : s.X + tail < v.X - 30)) { _all.Remove(s); continue; }
            }
            if (s.Wait > 0) continue;
            // (few lights: the engine shows fifteen at once) - the head's, then four closer and closer along the trail
            double pace = Math.Sqrt(s.Vx * s.Vx + s.Vy * s.Vy);
            Game.World.Lights.Glow((int)s.X, (int)s.Y, 15, Light, 0f, 1f);
            for (int k = 0; k < kTrail.Length; k++)
            {
                double back = kTrail[k].Away / pace;
                if (back < s.T)
                    Game.World.Lights.Glow((int)(s.X - s.Vx * back), (int)(s.Y - s.Vy * back), kTrail[k].Radius, Light, 0f, kTrail[k].Strength);
            }
            for (int k = 1; k < 26 && k <= s.T; k++)
            {
                double x = s.X - s.Vx * k, y = s.Y - s.Vy * k;
                // close dots near the head, farther and farther apart along the trail
                if (k < 9 || k % 2 == 0)
                    for (int j = 0; j < (k < 9 ? 3 : 1); j++)
                        Game.Graphics.DrawWorldInFront(k < 5 ? _dot : _dim, 0, (int)(x + s.Vx * j / 3), (int)(y + s.Vy * j / 3), 3);
            }
            Game.Graphics.DrawWorldInFront(_head, 0, (int)s.X - 2, (int)s.Y - 2, 3);
        }
        return _all.Count > 0;
    }

    public void End() => _all.Clear();
}

/// <summary>Flashes far off on the horizon, no thunder.</summary>
internal sealed class FarFlashes : IAct
{
    private static readonly Random s_rng = new();
    public int Seconds = 40;
    private int _left, _echo;

    public bool Begin()
    {
        _left = Seconds * 60;
        _echo = 0;
        return true;
    }

    public bool Step(bool running)
    {
        if (!running) return true;
        if (_echo > 0 && --_echo == 0) Game.Graphics.Sky.Flash(0.12f);
        if (--_left > 60 && s_rng.Next(200) == 0)
        {
            Game.Graphics.Sky.Flash(0.16f + (float)s_rng.NextDouble() * 0.14f);
            if (s_rng.Next(2) == 0) _echo = s_rng.Next(8, 18);
        }
        return _left > 0;
    }

    public void End() { }
}

/// <summary>A great winged shadow sweeping over the ground, wings beating slowly; whatever casts it is never seen.</summary>
internal sealed class GreatShadow : IAct
{
    private static readonly Random s_rng = new();
    private double _x, _y, _vx, _vy;
    private int _t;

    public bool Begin()
    {
        if (Sheet.Get("greatshadow") is not { } sheet)
            return false;
        var v = Game.World.View;
        bool right = s_rng.Next(2) == 0;
        (_x, _y) = (right ? v.X - sheet.W / 2 - 30 : v.X + v.Width + sheet.W / 2 + 30, v.Y + v.Height * (0.1 + s_rng.NextDouble() * 0.4));
        (_vx, _vy) = ((right ? 1 : -1) * 2.1, 0.5 + s_rng.NextDouble() * 0.5);
        _t = 0;
        Sounds.At("wings", v.X + v.Width / 2.0, v.Y + v.Height / 2.0, 0.9f);
        return true;
    }

    public bool Step(bool running)
    {
        var sheet = Sheet.Get("greatshadow");
        if (running)
        {
            _t++;
            _x += _vx;
            _y += _vy;
            if (_t == 60) Sounds.At("wings", _x, _y, 0.7f);
        }
        var fly = sheet.Pose("fly");
        // where the night is black, the ground pales round it: the shape shows against that
        for (int i = -1; i <= 1; i++)
            Actor.Moon(_x + i * sheet.W * 0.3, _y, sheet.H * (i == 0 ? 0.8 : 0.65), 0.5);
        Art.OnGround(sheet.Shape, fly[_t / 15 % fly.Length], (int)_x - sheet.W / 2, (int)_y - sheet.H / 2, _vx > 0);
        return _t < 90 || !Screen.Off(_x - sheet.W / 2.0, _y - sheet.H / 2.0, sheet.W, sheet.H);
    }

    public void End() { }
}

/// <summary>A rainbow far away over the land when the sun comes out after the rain (the engine's own, Sky.SetRainbow):
/// it moves less than the land as Link goes, grows, stays a while, fades.</summary>
internal sealed class RainbowAct : IAct
{
    private static readonly Random s_rng = new();
    private const int In = 60 * 6, Hold = 60 * 45, Out = 60 * 12;
    private int _t;
    private double _ax, _ay;

    public bool Begin()
    {
        var v = Game.World.View;
        (_ax, _ay, _t) = (v.X + v.Width / 2.0 + s_rng.Next(-40, 41), v.Y + v.Height / 2.0, 0);
        return true;
    }

    public bool Step(bool running)
    {
        if (running) _t++;
        double k = Math.Clamp(_t < In ? (double)_t / In : _t < In + Hold ? 1 : 1 - (double)(_t - In - Hold) / Out, 0, 1);
        k = k * k * (3 - 2 * k);
        var v = Game.World.View;
        double cx = v.X + v.Width / 2.0, cy = v.Y + v.Height / 2.0;
        Game.Graphics.Sky.SetRainbow((float)(cx + (_ax - cx) * 0.3), (float)(cy + (_ay - cy) * 0.3 + v.Height * 0.62), (float)(v.Height * 1.02), (float)(0.9 * k));
        if (_t < In + Hold + Out) return true;
        End();
        return false;
    }

    public void End() => Game.Graphics.Sky.SetRainbow(0, 0, 1, 0);
}

/// <summary>Mushrooms opening out of the dark ground, their glow swelling and fading together; near Link the puffballs
/// swell and burst in a cloud of spores, the others draw back into the earth.</summary>
internal sealed class Growing : IAct
{
    private static readonly Random s_rng = new();
    private static ModImage[] s_spore;
    public int Least = 4, Most = 8, Seconds = 50;
    public LightColor Light = new(0.5f, 1.1f, 1.2f);
    private sealed class One { public Sheet Sheet; public double X, Y, Up, P; public int T, Burst = -1; public bool Ball; }
    private readonly List<One> _all = new();
    private readonly List<(double X, double Y, double Z, double Vx, double Vz, int T)> _dust = new();
    private int _t;

    public bool Begin()
    {
        s_spore ??= new[] { new[] { "c" }, new[] { "cw", "wc" } }.Select(r => Art.Make(r, new() { ['c'] = Art.Rgb(176, 112, 240), ['w'] = Art.Rgb(232, 200, 255) })).ToArray();
        if (Sheet.Get("mushrooms") == null || Sheet.Get("puffball") == null)
            return false;
        _all.Clear();
        _dust.Clear();
        _t = 0;
        for (int i = s_rng.Next(Least, Most + 1); i > 0; i--)
            if (Ways.Place((x, y) => Ways.Stand(x, y) && _all.All(o => Math.Abs(o.X - x) > 20 || Math.Abs(o.Y - y) > 14), 20, 40, out double px, out double py))
            {
                bool ball = s_rng.Next(3) == 0;
                _all.Add(new One { Sheet = Sheet.Get(ball ? "puffball" : "mushrooms"), Ball = ball, X = px, Y = py, P = s_rng.NextDouble() * 6, T = -s_rng.Next(0, 160) });
            }
        return _all.Count > 0;
    }

    public bool Step(bool running)
    {
        bool over = _t > Seconds * 60;
        if (running)
        {
            _t++;
            foreach (var m in _all)
            {
                if (++m.T < 0) continue;
                double dx = m.X - Game.Link.X - 8, dy = m.Y - Game.Link.Y - 20;
                bool near = dx * dx + dy * dy < 900;
                if (m.Ball)
                {
                    if (near && m.Burst < 0 && m.Up >= 1) m.Burst = 0;
                    if (m.Burst >= 0 && ++m.Burst == 22)
                        for (int k = 0; k < 16; k++) _dust.Add((m.X, m.Y, 7, (s_rng.NextDouble() - 0.5) * 1.1, 0.4 + s_rng.NextDouble() * 0.7, 0));
                }
                bool back = over || m.Burst > 150 || near && !m.Ball;
                m.Up = Math.Clamp(m.Up + (back ? -0.03 : 0.012), 0, 1);
            }
            for (int i = _dust.Count - 1; i >= 0; i--)
            {
                var d = _dust[i];
                if (d.T > 120) _dust.RemoveAt(i);
                else _dust[i] = d with { X = d.X + d.Vx, Z = d.Z + d.Vz, Vx = d.Vx * 0.96, Vz = Math.Max(0.06, d.Vz * 0.95), T = d.T + 1 };
            }
        }
        bool any = false;
        foreach (var m in _all)
        {
            if (m.T < 0) { any |= !over; continue; }
            if (m.Up <= 0) continue;
            any = true;
            double glow = 0.5 + 0.5 * Math.Sin(_t * 0.03 + m.P);
            int[] p = m.Ball ? m.Sheet.Pose(m.Burst < 0 ? "closed" : m.Burst < 22 ? "swell" : m.Burst < 40 ? "burst" : "empty") : m.Sheet.Pose("glow");
            int f = m.Ball ? p[0] : p[glow < 0.3 ? 0 : glow < 0.7 ? 1 : 2];
            var img = m.Up > 0.95 ? m.Sheet.Image : m.Sheet.Faded(m.Up > 0.66 ? 3 : m.Up > 0.33 ? 2 : 1);
            int rise = (int)((1 - m.Up) * 5);   // pushing up out of the earth
            Game.Graphics.DrawWorldStanding(img, f, (int)m.X - m.Sheet.W / 2, (int)m.Y - m.Sheet.H + 1 + rise, (int)m.Y + 1);
            Game.World.Lights.Glow((int)m.X, (int)m.Y - 6, m.Ball ? 9 : 17, Light, 0.1f, (float)(m.Up * (m.Ball ? 0.3 : 0.35 + 0.55 * glow)));
        }
        foreach (var d in _dust)
        {
            if (d.T % 3 == 0) Game.World.Lights.Glow((int)d.X, (int)(d.Y - d.Z), 6, LightColor.Magic, 0.05f, 0.4f * (1 - d.T / 121f));
            Game.Graphics.DrawWorldInFront(s_spore[d.T < 60 ? 1 : 0], 0, (int)d.X, (int)(d.Y - d.Z), 3);
        }
        return !over || any || _dust.Count > 0;
    }

    public void End() { _all.Clear(); _dust.Clear(); }
}

/// <summary>
/// Eyes in the dark, two by two, only where something could hide and watch - in a bush, in the black mouth of a cave, in
/// the deep shade under the trees -, never out in the open. They open slowly, blink, follow Link, and close when he comes
/// near. In the wild places of the Light World at night (an owl, a cat), in the Dark World's gloom (worse things).
/// </summary>
internal sealed class Eyes : IAct
{
    private static readonly Random s_rng = new();
    private static readonly LightColor kRed = new(1.5f, 0.25f, 0.25f), kGreen = new(0.7f, 1.4f, 0.4f), kAmber = new(1.4f, 1.0f, 0.3f);
    private static readonly Dictionary<(int, int), bool> s_darkTile = new();
    /// <summary>In the water too (the Dark World's swamps).</summary>
    public bool InWater;
    // a pair: shut, half open, open; the pupil on the left, in the middle, on the right
    private static ModImage[] Pair(uint c, uint shine, bool slit) => new[]
    {
        new[] { ".......", "cc...cc", "......." }, slit ? new[] { ".......", "csc.csc", ".c...c." } : new[] { ".......", "scs.scs", ".c...c." },
        new[] { ".c...c.", "ksc.ksc", ".c...c." }, new[] { ".c...c.", "cks.cks", ".c...c." }, new[] { ".c...c.", "csk.csk", ".c...c." },
    }.Select(r => Art.Make(r, new() { ['c'] = c, ['s'] = shine, ['k'] = Art.Rgb(16, 8, 16) })).ToArray();
    private static (ModImage[] Pics, LightColor Light)[] s_light, s_dark;
    private readonly List<(int X, int Y, int T, int Open, int Kind)> _eyes = new();
    private int _left, _wait;

    public static ModImage Icon => Pair(Art.Rgb(208, 24, 24), Art.Rgb(255, 144, 104), false)[3];

    // Where eyes may be on the screen now (each the top left of a 16 x 16), away from Link: the bushes, and the tiles of
    // the land that are almost black (a cave's mouth, the shade between the trees' trunks, a dark hole).
    public static List<(int X, int Y)> Hideouts(bool water = false)
    {
        var all = new List<(int, int)>();
        if (Game.World.Area is not { } here || (int)here >= 0x80)
            return all;
        var v = Game.World.View;
        int lx = Game.Link.X, ly = Game.Link.Y;
        bool woods = Game.World.Biome is Biome.Forest or Biome.Graveyard;
        for (int y = (v.Y + 16) & ~15; y < v.Y + v.Height - 24; y += 8)
            for (int x = (v.X + 16) & ~15; x < v.X + v.Width - 24; x += 8)
            {
                if (Math.Abs(x - lx) < 64 && Math.Abs(y - ly) < 56)
                    continue;
                bool whole = (x & 15) == 0 && (y & 15) == 0;   // (the land's own places are 16 x 16)
                if (whole && (Spots.Bush(x + 8, y + 8) || water && Ground.Water(x, y)))
                    all.Add((x, y));
                else if (Ground.Walkable(x + 8, y + 8))
                {
                    // a black mouth one walks into (a cave's, a hole's), not a crack in a cliff
                    if (whole && Ground.Tile(x, y) is >= 0 and var tile && Dark((int)here, tile))
                        all.Add((x, y));
                    // under a tree's crown, in the woods: walkable ground with the tree right above, hidden by its leaves
                    else if (woods && !Ground.Open(x, y) && Ground.Loose(x, y) && Spots.UnderCrown(x + 8, y + 4))
                        all.Add((x, y));
                }
            }
        return all;
    }

    // a map16 tile nearly all black
    private static bool Dark(int area, int tile)
    {
        if (s_darkTile.TryGetValue((area, tile), out bool d))
            return d;
        int dark = 0;
        foreach (uint c in Game.Graphics.TilePixels((AreaId)area, tile, false))
            if ((c & 0xff) + (c >> 8 & 0xff) + (c >> 16 & 0xff) < 90) dark++;
        if (s_darkTile.Count > 2000) s_darkTile.Clear();
        return s_darkTile[(area, tile)] = dark > 200;
    }

    public bool Begin()
    {
        s_light ??= new[] { (Pair(Art.Rgb(120, 200, 40), Art.Rgb(230, 255, 160), true), kGreen), (Pair(Art.Rgb(232, 160, 24), Art.Rgb(255, 240, 152), false), kAmber) };
        s_dark ??= new[] { (Pair(Art.Rgb(208, 24, 24), Art.Rgb(255, 144, 104), false), kRed), (Pair(Art.Rgb(168, 48, 200), Art.Rgb(248, 176, 255), true), LightColor.Magic) };
        _eyes.Clear();
        (_left, _wait) = (60 * 45, 20);
        return Hideouts(InWater).Count > 0;
    }

    public bool Step(bool running)
    {
        bool dark = Game.World.IsDarkWorld;
        if (running)
        {
            int lx = Game.Link.X + 8, ly = Game.Link.Y + 8;
            // a pair now and then in one of the hiding places on the screen, never two in the same one
            if (--_left > 0 && _eyes.Count < 3 && --_wait <= 0)
            {
                _wait = s_rng.Next(160, 420);
                var spots = Hideouts(InWater).Where(h => _eyes.All(e => Math.Abs(e.X - h.X - 5) > 24 || Math.Abs(e.Y - h.Y - 6) > 24)).ToList();
                if (spots.Count > 0)
                {
                    var (x, y) = spots[s_rng.Next(spots.Count)];
                    _eyes.Add((x + 5, y + 6, 0, s_rng.Next(300, 560), s_rng.Next(2)));
                    if (dark) Sounds.At("whisper", x, y, 0.4f);
                }
            }
            for (int i = _eyes.Count - 1; i >= 0; i--)
            {
                var e = _eyes[i];
                bool near = Math.Abs(e.X - lx) < 56 && Math.Abs(e.Y - ly) < 44;
                e = e with { T = e.T + 1, Open = near ? Math.Min(e.Open, 10) : e.Open - 1 };
                if (e.Open <= 0) _eyes.RemoveAt(i);
                else _eyes[i] = e;
            }
        }
        foreach (var e in _eyes)
        {
            var (pics, light) = (dark ? s_dark : s_light)[e.Kind];
            int blink = e.T % 190, lid = Math.Min(Math.Min(e.T / 9, e.Open / 4), blink > 182 ? Math.Abs(blink - 186) / 2 : 2);   // 0 shut, 1 half, 2 open
            int look = Game.Link.X + 8 < e.X - 24 ? 2 : Game.Link.X + 8 > e.X + 30 ? 4 : 3;
            if (lid > 0) Game.World.Lights.Glow(e.X + 3, e.Y + 1, 6, light, 0.1f, lid * 0.42f);
            Game.Graphics.DrawWorldInFront(pics[lid == 2 ? look : lid], 0, e.X, e.Y, 3);
        }
        return _left > 0 || _eyes.Count > 0;
    }

    public void Leave() => _left = Math.Min(_left, 1);

    public void End() => _eyes.Clear();
}
