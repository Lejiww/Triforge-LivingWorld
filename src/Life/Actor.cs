using System.Collections;
using Triforge.Api;

namespace LivingWorld.Life;

/// <summary>How a living thing stands to the scenery and to Link.</summary>
internal enum Level
{
    /// <summary>Under the water's surface: seen through it, beneath everything.</summary>
    Under,
    /// <summary>On the ground (or on the water): before what stands higher up, behind what stands lower down; in front of
    /// everybody as soon as it is well off the ground.</summary>
    Ground,
    /// <summary>In the air, in front of everybody.</summary>
    Air,
    /// <summary>On top of the scenery: a roof, a tree's crown.</summary>
    Top,
}

/// <summary>
/// One living thing of a moment: where it is, the pose it holds, and the script it lives by - what it does one act
/// after the other (<see cref="Hold"/>, <see cref="Go"/>, <see cref="Leap"/>...), written straight on as a story, a
/// "yield return" for each act. An act ends early when something frightens it: <see cref="Scared"/> then says so, and its
/// script goes on with what it does about it.
/// </summary>
internal sealed class Actor
{
    public static readonly Random Rng = new();

    public readonly Stage Stage;
    public readonly Sheet Sheet;
    /// <summary>Its feet's middle on the ground (world pixels) and how high above it.</summary>
    public double X, Y, Z;
    /// <summary>It faces right.</summary>
    public bool Right;
    public Level Level = Level.Ground;
    /// <summary>Its shadow's width (0: none).</summary>
    public int Shadow;
    /// <summary>How near Link may come before it is frightened (pixels, 0: it fears nothing).</summary>
    public int Shy;
    /// <summary>It floats on the water: its image in it, no shadow.</summary>
    public bool Floats;
    /// <summary>How much of it shows (1: all of it).</summary>
    public double Shown = 1;
    /// <summary>The light it casts and how far, from its middle.</summary>
    public LightColor? Glow;
    public double GlowRadius = 12, GlowStrength = 0.7;
    /// <summary>The way it goes, for what is seen from above.</summary>
    public double Vx = -1, Vy;
    /// <summary>Something frightened it (its script takes it back to false once it has dealt with it).</summary>
    public bool Scared;
    /// <summary>Something of its own drawn behind it (a spider's thread).</summary>
    public Action Behind;
    /// <summary>Drawn instead of its sheet's own pictures (the water's tint...).</summary>
    public ModImage Skin;

    private int[] _pose;
    private string _poseName;
    private int _every, _frame;
    /// <summary>Frames of the game it has lived.</summary>
    public int T;
    private int _poseT;
    private readonly Stack<IEnumerator> _run = new();
    public bool Gone { get; private set; }

    public Actor(Stage stage, string sheet, double x, double y)
    {
        (Stage, Sheet, X, Y) = (stage, Sheet.Get(sheet), x, y);
        _pose = Sheet?.Pose("") ?? new[] { 0 };
    }

    public Actor Lives(IEnumerator script)
    {
        _run.Push(script);
        return this;
    }

    // ------------------------------------------------------------------ its pose

    /// <summary>Takes a pose; its frames in turn, one every <paramref name="every"/> game frames (0: its first one).</summary>
    public void Set(string pose, int every = 0)
    {
        if (_poseName != pose)
        {
            (_poseName, _pose, _poseT, _frame) = (pose, Sheet.Pose(pose), 0, 0);
        }
        _every = every;
    }

    /// <summary>Holds one frame of its pose.</summary>
    public void Show(int frame) => (_every, _frame) = (0, frame);

    public string Pose => _poseName;
    public int Beat { get => _every; set => _every = value; }

    // ------------------------------------------------------------------ its acts

    private bool Alarmed
    {
        get
        {
            if (Stage.Alarm)
                return true;
            if (Shy <= 0)
                return false;
            double dx = X - Game.Link.X - 8, dy = (Y - Z * 0.5 - Game.Link.Y - 20) * 1.2;
            double shy = Shy * Disturbance.Shyness;
            return dx * dx + dy * dy < shy * shy || Disturbance.Near(X, Y - 6) != null;
        }
    }

    /// <summary>Whether something frightens it now (then <see cref="Scared"/> stays true).</summary>
    public bool Fear()
    {
        if (!Scared && Alarmed)
            Scared = true;
        return Scared;
    }

    /// <summary>What frightens it: where it comes from.</summary>
    public (double X, double Y) Danger => Disturbance.Near(X, Y - 6) is { } d ? (d.X, d.Y) : (Game.Link.X + 8, Game.Link.Y + 20);

    /// <summary>Keeps still that many frames.</summary>
    public IEnumerator Hold(int frames, bool calm = false)
    {
        if (!calm && Fear())
            yield break;
        for (int i = 0; i < frames; i++)
        {
            yield return null;
            if (!calm && Fear())
                yield break;
        }
    }

    public IEnumerator Hold(int least, int most, bool calm = false) => Hold(Rng.Next(least, most + 1), calm);

    /// <summary>Takes a pose and holds it.</summary>
    public IEnumerator Do(string pose, int least, int most, int every = 0, bool calm = false)
    {
        Set(pose, every);
        return Hold(Rng.Next(least, most + 1), calm);
    }

    /// <summary>Goes along a way (its points, feet), its pace eased at both ends, its steps in time with the ground.</summary>
    public IEnumerator Go(List<(double X, double Y)> way, double speed, string pose, int every, bool calm = false)
    {
        if (way == null || way.Count == 0 || !calm && Fear())
            yield break;
        Set(pose, every);
        double left = Math.Sqrt((way[0].X - X) * (way[0].X - X) + (way[0].Y - Y) * (way[0].Y - Y)), pace = speed * 0.3;
        for (int i = 1; i < way.Count; i++)
            left += Math.Sqrt((way[i].X - way[i - 1].X) * (way[i].X - way[i - 1].X) + (way[i].Y - way[i - 1].Y) * (way[i].Y - way[i - 1].Y));
        int at = 0;
        while (at < way.Count)
        {
            double dx = way[at].X - X, dy = way[at].Y - Y, d = Math.Sqrt(dx * dx + dy * dy);
            if (d < 0.75)
            {
                at++;
                continue;
            }
            pace = Math.Min(Math.Min(speed, pace + speed * 0.05), speed * 0.25 + left * 0.1);
            double step = Math.Min(d, Math.Max(0.06, pace));
            if (Math.Abs(dx) > 1.5) Right = dx > 0;
            (Vx, Vy) = (dx / d, dy / d);
            X += Vx * step;
            Y += Vy * step;
            left -= step;
            if (Floats && T % 26 == 0) Stage.Ring(X + (Right ? -1 : 1) * Sheet.W * 0.3, Y);
            if (!Floats && Level == Level.Ground && T % Math.Max(8, every * 2) == 0)
                Effects.Print(X, Y - 1, small: Sheet.W < 20);
            yield return null;
            if (!calm && Fear())
                yield break;
        }
        yield break;
    }

    public IEnumerator Go(double x, double y, double speed, string pose, int every, bool calm = false) =>
        Go(new List<(double, double)> { (x, y) }, speed, pose, every, calm);

    /// <summary>One jump to (x, y), <paramref name="high"/> pixels up, in that many frames; the pose's frames follow it.</summary>
    public IEnumerator Leap(double x, double y, double high, int frames, string pose = null)
    {
        double sx = X, sy = Y;
        if (Math.Abs(x - X) > 1) Right = x > X;
        if (pose != null) Set(pose);
        for (int i = 1; i <= frames; i++)
        {
            double u = (double)i / frames;
            (X, Y, Z) = (sx + (x - sx) * u, sy + (y - sy) * u, 4 * high * u * (1 - u));
            if (pose != null) _frame = Math.Min(_pose.Length - 1, (int)(u * _pose.Length));
            yield return null;
        }
        Z = 0;
        if (!Floats) Effects.Print(X, Y - 1, small: Sheet.W < 20);
    }

    /// <summary>Goes along a way in bounds (a hare, a squirrel): gathered, stretched in the air, down again.</summary>
    public IEnumerator Bound(List<(double X, double Y)> way, double speed, double high, bool calm = false, string pose = "run", int rest = 3)
    {
        if (way == null || !calm && Fear())
            yield break;
        foreach (var (px, py) in way)
        {
            double sx = X, sy = Y, d = Math.Sqrt((px - sx) * (px - sx) + (py - sy) * (py - sy));
            if (d < 1) continue;
            int frames = 13 + (high > 5 ? 2 : 4), hops = Math.Max(1, (int)Math.Round(d / (speed * 13)));
            if (Math.Abs(px - sx) > 1.5) Right = px > sx;
            Set(pose);
            for (int h = 1; h <= hops; h++)
            {
                double ax = X, ay = Y, bx = sx + (px - sx) * h / hops, by = sy + (py - sy) * h / hops;
                for (int j = 1; j <= frames; j++)
                {
                    double u = (double)j / frames;
                    (X, Y, Z) = (ax + (bx - ax) * u, ay + (by - ay) * u, 4 * high * u * (1 - u));
                    _frame = u < 0.12 ? 0 : u < 0.3 ? 1 : u < 0.78 ? 2 : 3;
                    yield return null;
                    if (!calm && Fear())
                    {
                        Z = 0;
                        yield break;
                    }
                }
                Z = 0;
                _frame = 0;
                Effects.Print(X, Y - 1, small: Sheet.W < 20);
                for (int j = 0; j < (calm ? 1 : rest); j++) yield return null;
            }
        }
    }

    /// <summary>Comes down gliding from the sky, from outside the screen, onto (x, y).</summary>
    public IEnumerator FlyDown(double x, double y, int frames, double high, string wings, int beat, string landing = null, int glide = 1)
    {
        double sx = X, sy = Y;
        Right = x > X;
        Set(wings, beat);
        for (int i = 0; i <= frames; i++)
        {
            double u = (double)i / frames, e = 1 - Math.Pow(1 - u, 1.7);
            X = sx + (x - sx) * e;
            Y = sy + (y - sy) * e;
            Z = high * (1 - e) * (1 - e * 0.15) + Math.Sin(i * 0.18) * 1.2 * (1 - u);
            if (landing != null && u > 0.88) Set(landing);
            else if (u is > 0.4 and < 0.64) Show(glide);
            else _every = beat;
            yield return null;
        }
        (X, Y, Z) = (x, y, 0);
    }

    /// <summary>Takes off, away from what frightened it (or the way it looks), and flies until past the screen.</summary>
    public IEnumerator FlyOff(string wings, int beat, double climb = 1.0, double speed = 2.0, int glide = 1, int beats = 30)
    {
        Set(wings, beat);
        double vx = 0.4, vz = climb * 2.2, drift = (Rng.NextDouble() - 0.6) * 0.5;
        while (OnScreen)
        {
            X += Right ? vx : -vx;
            Y += drift;
            Z += vz;
            vx = Math.Min(speed, vx + 0.045);
            vz = Math.Max(climb, vz - 0.05);
            if (T % 46 < beats) _every = beat;
            else Show(glide);
            yield return null;
        }
    }

    /// <summary>Its picture, its shadow or its light may still be seen on the screen.</summary>
    public bool OnScreen
    {
        get
        {
            double r = Math.Max(Sheet.W, Sheet.H) / 2.0 + (Glow != null ? GlowRadius : 0);
            return !Screen.Off(X, Y - Z - (Level == Level.Under || Sheet.Turns > 1 ? 0 : Sheet.H / 2.0), r) || Shadow > 0 && Z < 120 && !Screen.Off(X, Y, Shadow / 2.0);
        }
    }

    // ------------------------------------------------------------------ each frame

    public void Step()
    {
        T++;
        _poseT++;
        while (_run.Count > 0)
        {
            var act = _run.Peek();
            if (!act.MoveNext())
                _run.Pop();
            else if (act.Current is IEnumerator inner)
                _run.Push(inner);
            else
                return;
        }
        Gone = true;
    }

    // in the dark, just enough of the moon on it to be seen
    private void Moonlit(double high)
    {
        if (Glow == null)
            Moon(X, Y - Z - high, Sheet.W * 0.45 + 5, Shown);
    }

    /// <summary>A little moonlight there when the world is dark (nothing drawn shows in the night but by a light).</summary>
    public static void Moon(double x, double y, double radius, double strength = 1)
    {
        if (s_darkFrame != Game.World.FrameCounter)
            (s_darkFrame, s_dark) = (Game.World.FrameCounter, Director.Here.Darkness);
        if (s_dark > 0.4)
            Game.World.Lights.Glow((int)x, (int)y, (float)radius, kMoon, 0.05f, (float)((s_dark - 0.4) * 0.95 * strength));
    }

    private static int s_darkFrame = -1;
    private static double s_dark;
    private static readonly LightColor kMoon = new(0.75f, 0.85f, 1.1f);

    public void Draw()
    {
        if (Shown <= 0.12 || Sheet == null)
            return;
        Behind?.Invoke();
        if (Sheet.Turns > 1)
        {
            DrawTurned();
            return;
        }
        int f = _pose[(_every > 0 ? _poseT / _every : _frame) % _pose.Length];
        int x = (int)Math.Floor(X) - Sheet.W / 2, y = (int)Math.Floor(Y - Z) - Sheet.H + 1, foot = (int)Math.Floor(Y) + 1;
        var img = Skin ?? (Shown > 0.85 ? Sheet.Image : Sheet.Faded(Shown > 0.6 ? 3 : Shown > 0.35 ? 2 : 1));
        if (Floats)
            Art.OnGround(Sheet.Mirror(Stage.WaterColor), f, x + (int)Math.Round(Math.Sin(T * 0.05) * 0.6), (int)Math.Floor(Y) + 1, Right);
        else if (Shadow > 0 && Level != Level.Top)
            Art.Shade((int)Math.Floor(X), (int)Math.Floor(Y), Z, Shadow);
        if (Glow is { } g)
            Game.World.Lights.Glow((int)X, (int)(Y - Z - Sheet.H * 0.45), (float)GlowRadius, g, 0.1f, (float)(GlowStrength * Shown));
        Moonlit(Sheet.H * 0.45);
        if (Level == Level.Under)
            Art.OnGround(img, f, x, y, Right);
        else if (Level == Level.Air || Level == Level.Ground && Z > 6)
            Game.Graphics.DrawWorldInFront(img, f, x, y, 3, Right);
        else
            Game.Graphics.DrawWorldStanding(img, f, x, y, foot, Level == Level.Top ? 3 : 2, Right);
    }

    // seen from above: turned the way it goes, its middle at its place
    private void DrawTurned()
    {
        var (turn, flip) = Sheet.Toward(Vx, Vy);
        int f = _pose[(_every > 0 ? _poseT / _every : _frame) % _pose.Length] * Sheet.Turns + turn;
        int x = (int)Math.Floor(X) - Sheet.W / 2, y = (int)Math.Floor(Y - Z) - Sheet.H / 2;
        var img = Skin ?? (Shown > 0.85 ? Sheet.Image : Sheet.Faded(Shown > 0.6 ? 3 : Shown > 0.35 ? 2 : 1));
        if (Shadow > 0)
            Art.Shade((int)Math.Floor(X), (int)Math.Floor(Y), Z, Shadow);
        if (Glow is { } g)
            Game.World.Lights.Glow((int)X, (int)(Y - Z), (float)GlowRadius, g, 0.1f, (float)(GlowStrength * Shown));
        Moonlit(0);
        if (Level == Level.Air)
            Game.Graphics.DrawWorldInFront(img, f, x, y, 3, flip);
        else if (Level == Level.Under)
            Art.OnGround(img, f, x, y, flip);
        else
            Game.Graphics.DrawWorldStanding(img, f, x, y, (int)Y + 1, 2, flip);
    }
}
