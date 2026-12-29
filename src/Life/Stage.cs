using Triforge.Api;

namespace LivingWorld.Life;

/// <summary>How one of the catalogue's moments plays: started where Link is, stepped each frame, ended.</summary>
internal interface IAct
{
    /// <summary>Starts it on the screen: false when there is no place for it here.</summary>
    bool Begin();
    /// <summary>Moves on while the game runs, always draws; false once it is over.</summary>
    bool Step(bool running);
    /// <summary>Link walked on into a land where this does not come (the open world): nothing new of it comes, what is
    /// there already ends as it does.</summary>
    void Leave() { }
    void End();
}

/// <summary>
/// A moment played by living things (<see cref="Actor"/>), each with its own script: the time it lasts, the fright they
/// share, the rings and the splashes they leave on the water. It is over once the last one has gone.
/// </summary>
internal sealed class Stage : IAct
{
    private readonly Func<Stage, bool> _set;
    private readonly int _lasts;
    private readonly List<Actor> _all = new();
    private readonly List<(double X, double Y, int T)> _rings = new(), _splashes = new();
    private readonly List<(ModImage Img, double X, double Y, double Z, double Vx, double Vz, int T)> _bits = new();
    private int _t, _unseen;

    /// <param name="set">Puts its living things on; false when there is no place for them here.</param>
    /// <param name="seconds">How long it lasts before they go their way.</param>
    public Stage(Func<Stage, bool> set, int seconds = 45) => (_set, _lasts) = (set, seconds * 60);

    /// <summary>Its time is up: each one goes its way once done with what it does.</summary>
    public bool Over => _t > _lasts;
    /// <summary>One of them took fright: all of them do (a flock).</summary>
    public bool Alarm;
    /// <summary>What the water is like here (for what swims in it).</summary>
    public uint WaterColor = Art.Rgb(56, 112, 200);
    public int T => _t;
    public IReadOnlyList<Actor> All => _all;

    public Actor Add(string sheet, double x, double y)
    {
        var a = new Actor(this, sheet, x, y);
        if (a.Sheet != null)
            _all.Add(a);
        return a;
    }

    /// <summary>A ring spreading on the water.</summary>
    public void Ring(double x, double y, int late = 0) => _rings.Add((x, y, -late));

    /// <summary>Water thrown up.</summary>
    public void Splash(double x, double y, float sound = 0.4f)
    {
        _splashes.Add((x, y, 0));
        Ring(x, y);
        Ring(x, y, 9);
        if (sound > 0) Sounds.At("splash", x, y, sound);
    }

    private static ModImage[] s_spark;
    private readonly List<(double X, double Y, double Z, int T)> _sparks = new();

    /// <summary>A spark of light falling slowly, going out.</summary>
    public void Spark(double x, double y, double z) => _sparks.Add((x, y, z, 0));

    /// <summary>A little thing thrown up from the ground (a leaf turned over, earth, sand).</summary>
    public void Toss(ModImage img, double x, double y, double vx, double vz) => _bits.Add((img, x, y, 1, vx, vz, 0));

    public bool Begin()
    {
        _all.Clear();
        _rings.Clear();
        _splashes.Clear();
        _bits.Clear();
        _sparks.Clear();
        (_t, _unseen, Alarm) = (0, 0, false);
        return _set(this) && _all.Count > 0;
    }

    public bool Step(bool running)
    {
        if (running)
        {
            _t++;
            // (one more may join as they are stepped: a chick, a splinter)
            for (int i = 0; i < _all.Count; i++) _all[i].Step();
            _all.RemoveAll(a => a.Gone);
            Age(_rings, 36);
            Age(_splashes, 24);
            for (int i = _bits.Count - 1; i >= 0; i--)
            {
                var b = _bits[i];
                b = b with { X = b.X + b.Vx, Z = Math.Max(0, b.Z + b.Vz), Vz = b.Vz - 0.14, T = b.T + 1 };
                if (b.Z <= 0) b = b with { Vx = 0, Vz = 0 };
                if (b.T > 70) _bits.RemoveAt(i);
                else _bits[i] = b;
            }
            for (int i = _sparks.Count - 1; i >= 0; i--)
                if (_sparks[i].T > 46) _sparks.RemoveAt(i);
                else _sparks[i] = _sparks[i] with { Z = _sparks[i].Z - 0.16, T = _sparks[i].T + 1 };
            // Link went on and left them behind: the moment is over
            _unseen = _t > 600 && !_all.Any(a => a.OnScreen) ? _unseen + 1 : 0;
            if (_unseen > 300) _all.Clear();
        }
        foreach (var r in _rings) if (r.T >= 0) Art.Ring((int)r.X, (int)r.Y, r.T);
        foreach (var b in _bits) Game.Graphics.DrawWorldStanding(b.Img, 0, (int)b.X, (int)(b.Y - b.Z), (int)b.Y);
        foreach (var a in _all) a.Draw();
        s_spark ??= new[] { new[] { ".c.", "cwc", ".c." }, new[] { "cw", "wc" }, new[] { "c" } }.Select(r => Art.Make(r, new() { ['w'] = Art.Rgb(255, 255, 255), ['c'] = Art.Rgb(255, 240, 184) })).ToArray();
        foreach (var s in _sparks) Game.Graphics.DrawWorldInFront(s_spark[s.T / 16], 0, (int)s.X - 1, (int)(s.Y - s.Z) - 1, 3);
        foreach (var s in _splashes) Art.SplashAt((int)s.X, (int)s.Y, s.T);
        return _all.Count > 0 || _rings.Count > 0 || _splashes.Count > 0;
    }

    private static void Age(List<(double X, double Y, int T)> marks, int last)
    {
        for (int i = marks.Count - 1; i >= 0; i--)
            if (marks[i].T + 1 >= last) marks.RemoveAt(i);
            else marks[i] = marks[i] with { T = marks[i].T + 1 };
    }

    public void End()
    {
        _all.Clear();
        _rings.Clear();
        _splashes.Clear();
        _bits.Clear();
    }
}
