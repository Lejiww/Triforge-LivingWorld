using Triforge.Api;

namespace LivingWorld.Life;

/// <summary>
/// The weather's marks on the land, always there while the weather brings them (each one set in the options): rings
/// of the rain on the water, mist over the water at dawn and in the fog, the wind running over the tall grass, Link's
/// footprints in the snow. Outdoors only; nothing of the game changes.
/// </summary>
internal static partial class Effects
{
    private static readonly Random s_rng = new();
    private static int s_frame;

    // ---- what the screen holds, looked at again every half second: water, open ground, tall grass
    private static readonly List<(int X, int Y)> s_water = new(), s_grass = new(), s_open = new();
    private static int s_scanAt = -1;

    private static void Scan()
    {
        s_water.Clear();
        s_grass.Clear();
        s_open.Clear();
        var v = Game.World.View;
        var t = Game.World.Tiles;
        // 8 x 8 tiles of the world (aligned), a little past the screen's edges
        for (int y = (v.Y & ~7) - 16; y < v.Y + v.Height + 16; y += 8)
            for (int x = (v.X & ~7) - 16; x < v.X + v.Width + 16; x += 8)
                switch (t.BehaviorAt(x + 4, y + 4))
                {
                    case TileBehavior.DeepWater or TileBehavior.ShallowWater: s_water.Add((x, y)); break;
                    case TileBehavior.ThickGrass or (TileBehavior)0x40: s_grass.Add((x, y)); s_open.Add((x, y)); break;
                    case TileBehavior.Floor: s_open.Add((x, y)); break;
                }
    }

    // Drawn on the ground itself: over the land's tiles, under every sprite standing there (a foot far above its own).
    private static void OnGround(ModImage img, int frame, int x, int y) => Art.OnGround(img, frame, x, y);

    /// <param name="walkedOn">Into the next area of the open world: what is on the screen stays.</param>
    public static void AreaEntered(bool walkedOn)
    {
        s_scanAt = -1;
        if (!walkedOn)
        {
            s_prints.Clear();
            s_smoke.Clear();
            s_groundMist.Clear();
            s_glints.Clear();
        }
        if (s_prints.Count < 160)
            OldTrails();
    }

    /// <summary>Each game frame (Living World's): the world outdoors on the screen.</summary>
    public static void Frame()
    {
        if (!Parts.Life || !Game.World.IsOutdoorsOnScreen || Game.World.Here == null || Clock.Intro)
            return;
        bool running = Game.World.IsPlaying;
        if (running)
            s_frame++;
        if (s_scanAt < 0 || s_frame - s_scanAt >= 30)
        {
            s_scanAt = s_frame;
            Scan();
        }
        var look = WeatherSystem.Now;
        if (Settings.Mist) Mist(look);
        if (Settings.WindGrass) WindGrass(Game.Weather.Wind);
        if (Settings.Footprints) Footprints(running);
        if (Settings.Mist) MeadowMist();
        if (Settings.Dew) Dew(running);
        if (Settings.Villages) Villages(running);
        if (Settings.Breath) Breath(running);
    }

    // ---- mist over the water: at dawn, in the fog

    private static ModImage s_mist;
    private static readonly List<(double X, double Y, double Phase, double Life, int Fading)> s_mists = new();

    private static void Mist(WeatherSystem.Look look)
    {
        double hour = Game.Time.Hour, rise = Game.Time.Sunrise;
        double dawn = hour > rise - 1 && hour < rise + 1.5 ? 1 - Math.Abs(hour - (rise + 0.25)) / 1.25 : 0;
        // (the fog of the rain and the snow is the air's, not mist rising off the water)
        double fog = look.Rain > 0.02 || look.Snow > 0.02 ? 0 : look.Fog * 1.5;
        double amount = Math.Clamp(Math.Max(look.Rain > 0.02 ? 0 : dawn, fog), 0, 1) * Math.Min(1, Settings.FogAmount / 100.0 + 0.3);
        if (Game.World.IsDarkWorld || amount < 0.08 || s_water.Count < 6)
            amount = 0;   // the banks there fade away (none taken off at once)
        s_mist ??= MistBlob();
        int want = amount == 0 ? 0 : (int)(4 + amount * 10);
        // a new bank of mist rises from the water, fading in
        if (s_mists.Count(m => m.Fading >= 0) < want && s_water.Count > 0 && s_rng.Next(20) == 0)
        {
            var (x, y) = s_water[s_rng.Next(s_water.Count)];
            s_mists.Add((x, y, s_rng.NextDouble() * 9, 0, 1));
        }
        // too many: one fades out
        if (s_mists.Count(m => m.Fading >= 0) > want)
        {
            int i = s_mists.FindIndex(m => m.Fading >= 0);
            s_mists[i] = s_mists[i] with { Fading = -1 };
        }
        DriftBanks(s_mists, 0.08, amount);
    }

    // Banks of mist drifting with the wind, each fading in (Life up to 1) and, once told to go (Fading -1) or past the
    // screen downwind, fading out before it is taken away.
    private static void DriftBanks(List<(double X, double Y, double Phase, double Life, int Fading)> banks, double speed, double amount)
    {
        double wind = Game.Weather.Wind;
        for (int i = banks.Count - 1; i >= 0; i--)
        {
            var m = banks[i];
            double life = Math.Clamp(m.Life + (m.Fading >= 0 ? 1 : -1) / 180.0, 0, 1);   // three seconds in or out
            m = m with { X = m.X + speed * (Math.Abs(wind) < 0.3 ? 0.3 * Math.Sign(wind + 0.01) : wind), Phase = m.Phase + 0.01, Life = life };
            // past the screen downwind: out of sight, taken away
            if (m.Fading < 0 && life <= 0 || Screen.Off(m.X - 32, m.Y - 10, 64, 20) && Math.Sign(m.X - (Game.World.View.X + Game.World.View.Width / 2)) == Math.Sign(wind + 0.01))
            {
                banks.RemoveAt(i);
                continue;
            }
            banks[i] = m;
            int a = (int)(Math.Max(amount, 0.3) * life * (0.6 + 0.4 * Math.Sin(m.Phase)) * 4);
            if (a > 0)
                Game.Graphics.DrawWorld(s_mist, Math.Min(3, a - 1), (int)m.X - 32, (int)m.Y - 10, 3);
        }
    }

    // a soft white cloud, in four strengths (one frame each)
    private static ModImage MistBlob()
    {
        const int w = 64, h = 20;
        var px = new uint[w * 4 * h];
        for (int f = 0; f < 4; f++)
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    double dx = (x - w / 2.0) / (w / 2.0), dy = (y - h / 2.0) / (h / 2.0), d = dx * dx + dy * dy;
                    if (d >= 1) continue;
                    int a = (int)((1 - d) * (1 - d) * 42 * (f + 1));   // (dithered: a veil; its faint edge left out)
                    px[y * w * 4 + f * w + x] = Art.Rgb(236, 240, 248, a);
                }
        return Art.Soft(w * 4, h, px, w, h);
    }

    // ---- the wind over the tall grass: the game's own grass tiles, bent the way the wind blows, more as it blows
    // harder, gusts running across them in its direction

    private static readonly Dictionary<(int Area, int Tile, int Bend), ModImage> s_bent = new();
    private const int MaxBend = 3;

    // The tile as the area draws it, its blades bent: each row shifted (cyclically, the grass's pattern goes on) the
    // more the higher it is, the bottom row (the roots) not at all.
    private static ModImage Bent(int area, int tile, int bend)
    {
        if (s_bent.TryGetValue((area, tile, bend), out var img))
            return img;
        var src = Game.Graphics.TilePixels((AreaId)area, tile, false);
        var px = new uint[256];
        for (int r = 0; r < 16; r++)
        {
            int shift = (int)Math.Round(bend * Math.Pow((15 - r) / 15.0, 1.5));
            for (int x = 0; x < 16; x++)
                px[r * 16 + x] = src[r * 16 + ((x - shift) % 16 + 16) % 16];
        }
        if (s_bent.Count > 600) s_bent.Clear();
        return s_bent[(area, tile, bend)] = new ModImage(16, 16, px);
    }

    private static readonly Dictionary<(int Area, int Tile, int Reference), bool> s_pure = new();
    private static readonly Dictionary<(int Area, int Tile), int> s_colors = new();

    // How many colours the tile is drawn with (one: no grass on it, no guide).
    private static int Colors(int area, int tile)
    {
        if (s_colors.TryGetValue((area, tile), out int n))
            return n;
        n = Game.Graphics.TilePixels((AreaId)area, tile, false).Distinct().Count();
        if (s_colors.Count > 2000) s_colors.Clear();
        return s_colors[(area, tile)] = n < 2 ? int.MaxValue : n;
    }

    // the tile is drawn with the colours of the reference tile of tall grass only (nothing else on it)
    private static bool PureGrass(int area, int tile, int reference)
    {
        if (tile == reference)
            return true;
        if (s_pure.TryGetValue((area, tile, reference), out bool pure))
            return pure;
        var colors = new HashSet<uint>(Game.Graphics.TilePixels((AreaId)area, reference, false));
        pure = Game.Graphics.TilePixels((AreaId)area, tile, false).All(colors.Contains);
        if (s_pure.Count > 2000) s_pure.Clear();
        return s_pure[(area, tile, reference)] = pure;
    }

    private static double s_sway;
    private static int s_bendNow, s_bendHeld;

    private static void WindGrass(double wind)
    {
        double speed = Math.Abs(wind);
        if (speed < 0.6 || s_grass.Count == 0 || Game.Weather.SnowCover > 0.3 || Game.World.Area is not { } here || (int)here >= 0x80)
        {
            s_bendNow = 0;
            return;
        }
        int area = (int)here;
        int dir = Math.Sign(wind);
        // all the grass sways together (each tile its own bend would break the blades at their edges): leaning with the
        // wind, bending further with each gust and rising a little after, one pixel at a time, never faster than every
        // few frames
        s_sway += 0.02 + 0.01 * Math.Min(speed, 3);
        double lean = Math.Min(2.4, speed * 0.6);
        double target = lean + Math.Max(0, Math.Sin(s_sway)) * Math.Min(1.6, speed * 0.4);
        int want = (int)Math.Round(Math.Clamp(target, 0, MaxBend));
        if (++s_bendHeld >= 8 && want != s_bendNow)
        {
            s_bendNow += Math.Sign(want - s_bendNow);
            s_bendHeld = 0;
        }
        if (s_bendNow == 0)
            return;
        // (which tiles: found once per look at the land - it is a lot of grass in the swamp -, only whether the same tile is
        // still there each frame: cut meanwhile, or another area's come in, nothing is drawn over its place)
        if (s_bendAt != s_scanAt || s_bendArea != area)
        {
            (s_bendAt, s_bendArea) = (s_scanAt, area);
            Bendable(area);
        }
        var land = Game.World.Overworld;
        foreach (var (cx, cy, tile) in s_bendable)
            if (land.TileAt(cx, cy) == tile)
                Art.OverTile(Bent(area, tile, dir * s_bendNow), cx, cy);
    }

    private static readonly List<(int X, int Y, int Tile)> s_bendable = new();
    private static int s_bendAt = -1, s_bendArea = -1;

    // The 16 x 16 tiles of the wind's grass on the screen.
    private static void Bendable(int area)
    {
        s_bendable.Clear();
        var grass = new HashSet<(int, int)>(s_grass);
        // the area's own tall grass: the tile drawn with the fewest colours among those of tall grass on the screen (the
        // most common one is no guide: in a small patch round a bush it changed as Link walked, and was at times the one
        // holding the bush's top); only tiles drawn with its colours alone are bent (a tile of grass holding the top of a
        // bush, a rock, a sign below it keeps it still: bent, it cut the bush's top off)
        var kinds = new HashSet<int>();
        foreach (var (cx, cy) in s_grass.Select(g => (X: g.X & ~15, Y: g.Y & ~15)).Distinct())
        {
            int tile = Ground.Tile(cx, cy);
            if (tile < 0)
                continue;   // (the open world shows the area's neighbours too: not its own)
            kinds.Add(tile);
            // a whole 16 x 16 of tall grass only (its edges with the path or a bush stay as they are)
            if (grass.Contains((cx, cy)) && grass.Contains((cx + 8, cy)) && grass.Contains((cx, cy + 8)) && grass.Contains((cx + 8, cy + 8)))
                s_bendable.Add((cx, cy, tile));
        }
        if (kinds.Count == 0)
            return;
        int reference = kinds.MinBy(k => (Colors(area, k), k));
        s_bendable.RemoveAll(c => !PureGrass(area, c.Tile, reference));
    }

    // ---- Link's footprints in the snow, fading as it falls again

    private static readonly List<(int X, int Y, int T)> s_prints = new();
    private static ModImage[] s_print;
    private static int s_lastX = int.MinValue, s_lastY, s_side;

    private static void Footprints(bool running)
    {
        if (Game.Weather.SnowCover < 0.3 || WeatherSystem.InDesert)
        {
            s_prints.Clear();
            return;
        }
        // a print: a little hollow pressed in the snow, its shadowed side darker; four as it fills again
        s_print ??= Enumerable.Range(0, 4).Select(n =>
        {
            uint dark = Art.Rgb(96, 108, 140, 210 - n * 45), mid = Art.Rgb(140, 152, 184, 170 - n * 38);
            return Art.Soft(4, 3, new[] { 0u, dark, dark, 0u, dark, mid, mid, dark, 0u, mid, mid, 0u });
        }).ToArray();
        if (running)
        {
            int fx = Game.Link.X + 8, fy = Game.Link.Y + 20;
            if (s_lastX == int.MinValue || Math.Abs(fx - s_lastX) + Math.Abs(fy - s_lastY) > 40)
                (s_lastX, s_lastY) = (fx, fy);   // a jump (a door, a fall): no trail across
            // (the ground under his foot only: Ground.Open, the animals' rule, asks room all round and left the prints
            // out near every tree and edge)
            else if (Math.Abs(fx - s_lastX) + Math.Abs(fy - s_lastY) >= 7 && Ground.Walkable(fx, fy - 2))
            {
                bool across = Math.Abs(fx - s_lastX) > Math.Abs(fy - s_lastY);
                s_side ^= 1;
                int o = s_side == 0 ? -3 : 2;
                s_prints.Add((fx + (across ? 0 : o), fy + (across ? o : 0), 0));
                (s_lastX, s_lastY) = (fx, fy);
                if (s_prints.Count > 80) s_prints.RemoveAt(0);
            }
            bool snowing = WeatherSystem.Shown is WeatherKind.Snow or WeatherKind.Blizzard;
            for (int i = s_prints.Count - 1; i >= 0; i--)
            {
                int t = s_prints[i].T + (snowing ? 2 : 1);
                if (t >= 60 * 40) s_prints.RemoveAt(i);
                else s_prints[i] = s_prints[i] with { T = t };
            }
        }
        foreach (var p in s_prints)
            OnGround(s_print[Math.Min(3, p.T / 600)], 0, p.X - 1, p.Y - 1);
    }
}
