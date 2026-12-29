using Triforge.Api;

namespace LivingWorld.Life;

// More of the world's everyday marks: the morning dew, the meadows' mist at dawn, the villages' chimneys and lit
// doorways, Link's breath in the cold, the animals' tracks in the snow.
internal static partial class Effects
{
    // ---- the dew sparkling on the grass as the sun rises

    private static ModImage[] s_glint;
    private static readonly List<(int X, int Y, int T)> s_glints = new();

    private static void Dew(bool running)
    {
        var w = Director.Here;
        bool dawn = w.Hour >= Game.Time.Sunrise - 0.2 && w.Hour < Game.Time.Sunrise + 1.8;
        bool fits = !w.DarkWorld && dawn && w.Dry && w.Season != Season.Winter && s_open.Count > 0
            && w.In(Biome.Plains, Biome.Forest, Biome.Village, Biome.Castle, Biome.Swamp);
        s_glint ??= new[]
        {
            Art.Make(new[] { "..w..", "..l..", "wlWlw", "..l..", "..w.." }, new() { ['W'] = Art.Rgb(255, 255, 255), ['l'] = Art.Rgb(240, 248, 255), ['w'] = Art.Rgb(200, 232, 255) }),
            Art.Make(new[] { ".....", "..w..", ".wWw.", "..w..", "....." }, new() { ['W'] = Art.Rgb(255, 255, 255), ['w'] = Art.Rgb(200, 232, 255) }),
        };
        if (running)
        {
            if (fits && s_glints.Count < 40 && s_rng.Next(2) == 0)
            {
                var (x, y) = s_open[s_rng.Next(s_open.Count)];
                s_glints.Add((x + s_rng.Next(8), y + s_rng.Next(8), 0));
            }
            for (int i = s_glints.Count - 1; i >= 0; i--)
                if (s_glints[i].T >= 30) s_glints.RemoveAt(i);
                else s_glints[i] = s_glints[i] with { T = s_glints[i].T + 1 };
        }
        foreach (var g in s_glints)
            Art.OnGround(s_glint[g.T is > 6 and < 22 ? 0 : 1], 0, g.X - 2, g.Y - 2);
    }

    // ---- the meadows' mist at dawn, drifting in over the open ground

    private static readonly List<(double X, double Y, double Phase, double Life, int Fading)> s_groundMist = new();

    private static void MeadowMist()
    {
        var w = Director.Here;
        double hour = w.Hour, rise = Game.Time.Sunrise;
        double dawn = hour > rise - 1 && hour < rise + 2 ? 1 - Math.Abs(hour - (rise + 0.5)) / 1.5 : 0;
        bool fits = !w.DarkWorld && w.Dry && w.Weather is not (WeatherKind.Snow or WeatherKind.Blizzard) && w.In(Biome.Plains, Biome.Swamp, Biome.Forest, Biome.Castle);
        double amount = fits ? Math.Clamp(dawn, 0, 1) : 0;
        int want = (int)(amount * 9);
        // new banks of mist come in from the windward side, fading in; past the other side, they are taken away
        if (s_groundMist.Count(m => m.Fading >= 0) < want && s_open.Count > 0 && s_rng.Next(30) == 0)
        {
            var (_, y) = s_open[s_rng.Next(s_open.Count)];
            s_groundMist.Add((Screen.Windward(40), y, s_rng.NextDouble() * 9, 0, 1));
        }
        if (amount <= 0)
            for (int i = 0; i < s_groundMist.Count; i++)
                s_groundMist[i] = s_groundMist[i] with { Fading = -1 };   // the dawn is over: they fade away
        s_mist ??= MistBlob();
        DriftBanks(s_groundMist, 0.12, amount);
    }

    // ---- the villages: smoke from the chimneys morning and evening, the doorways lit at night

    private static readonly List<(double X, double Y, double Size, int T)> s_smoke = new();
    private static List<(int X, int Y)> s_doors;
    private static ModImage[] s_smokePuff, s_breathPuff;
    private static readonly LightColor kHearth = new(1.25f, 0.85f, 0.5f);

    // The chimneys on the roofs: the map16 tiles that have one (the round pots of the red and the blue roofs, their top
    // row; the square stacks of the blue roofs), with the place of its mouth in the tile.
    private static readonly Dictionary<int, (int X, int Y)> kChimneyTiles = new()
    {
        [0x3f8] = (12, 10), [0x3fa] = (4, 10),   // red roofs
        [0x5ad] = (12, 11), [0x5af] = (4, 11),   // blue roofs
        [0x5d0] = (0, 9), [0x5d2] = (0, 9),      // square stacks
    };
    private static List<(int X, int Y)> s_chimneys;
    private static int s_chimneysAge;
    private static string s_chimneysOf, s_doorsOf;

    // (the other cells of a large area are no areas of their own)
    private static bool Inside(int a) =>
        new[] { (1, 0), (0, 1), (1, 1) }.Any(d => (a & 7) >= d.Item1 && (a >> 3) >= d.Item2 && a - d.Item1 - d.Item2 * 8 is var head
                                                  && Ground.Large((AreaId)head) && !Inside(head));

    // The villages and Link's house, with their place in the world (pixels).
    private static List<(int Id, int X, int Y, int Size)> s_villages;

    private static List<(int Id, int X, int Y, int Size)> Homes()
    {
        s_villages ??= Enumerable.Range(0, 0x40).Where(a => (AreaId)a == AreaId.LinksHouse || Game.World.Areas[(AreaId)a].Biome == Biome.Village)
            .Select(a => (Id: a, X: (a & 7) * 512, Y: (a >> 3) * 512, Size: Ground.Large((AreaId)a) ? 1024 : 512))
            .Where((h, _) => !Inside(h.Id)).ToList();
        if (Game.World.IsDarkWorld || Game.World.ModWorld != null || Game.World.Area is not { } here)
            return new();
        if (!Game.World.IsOpenWorld)
            return s_villages.Where(h => h.Id == (int)here).ToList();
        // (the open world shows the areas beside: a village comes into sight before Link is in it)
        var v = Game.World.View;
        return s_villages.Where(h => h.X < v.X + v.Width + 64 && h.X + h.Size > v.X - 64 && h.Y < v.Y + v.Height + 128 && h.Y + h.Size > v.Y - 64).ToList();
    }

    // The chimneys of the villages in sight, as world places (their tiles read once they are loaded).
    internal static List<(int X, int Y)> Chimneys()
    {
        var homes = Homes();
        string of = string.Join(",", homes.Select(h => h.Id));
        if (s_chimneys != null && of == s_chimneysOf && ++s_chimneysAge < 120)
            return s_chimneys;   // read again now and then: the area's tiles may still have been loading
        s_chimneysAge = 0;
        s_chimneysOf = of;
        s_chimneys = new();
        foreach (var h in homes)
            for (int y = h.Y; y < h.Y + h.Size; y += 16)
                for (int x = h.X; x < h.X + h.Size; x += 16)
                    if (kChimneyTiles.TryGetValue(Game.World.Overworld.TileAt(x, y), out var m))
                        s_chimneys.Add((x + m.X, y + m.Y));
        return s_chimneys;
    }

    // The game's doors of the area Link is in and of the villages in sight (the overworld's door table), as world places.
    internal static List<(int X, int Y)> Doors()
    {
        int here = Game.World.Area is { } a ? (int)a : -1;
        var areas = Homes().Select(h => h.Id).Append(here).Where(i => i is >= 0 and < 0x80).ToHashSet();
        string of = string.Join(",", areas);
        if (s_doors != null && of == s_doorsOf)
            return s_doors;
        s_doorsOf = of;
        s_doors = new();
        var at = Game.Data.Assets.Get("kOverworld_Entrance_Area");
        var pos = Game.Data.Assets.Get("kOverworld_Entrance_Pos");
        for (int i = 0; i + 1 < at.Length && i + 1 < pos.Length; i += 2)
        {
            int area = BitConverter.ToUInt16(at, i);
            if (!areas.Contains(area))
                continue;
            int p = BitConverter.ToUInt16(pos, i);
            s_doors.Add(((area & 7) * 512 + ((p & 0x7f) >> 1) * 16, (area >> 3 & 7) * 512 + (p >> 7) * 16));
        }
        return s_doors;
    }

    private static void Villages(bool running)
    {
        var w = Director.Here;
        if (w.DarkWorld)
        {
            s_smoke.Clear();
            return;
        }
        var chimneys = Chimneys();
        if (chimneys.Count == 0 && s_smoke.Count == 0)
            return;
        // a warm light in the doorway of each house at night (a door with a chimney on the roof above it)
        var doors = Doors().Where(d => chimneys.Any(c => Math.Abs(c.X - d.X - 8) < 72 && d.Y - c.Y > 0 && d.Y - c.Y < 96)).ToList();
        if (w.Darkness > 0.5)
            foreach (var (x, y) in doors)
                Game.World.Lights.Glow(x + 16, y + 18, 22, kHearth, 0.25f, (float)Math.Min(1, (w.Darkness - 0.5) * 2));
        // the smoke of the morning's and the evening's fires, from the chimneys
        bool fires = (w.Hour >= Game.Time.Sunrise - 1 && w.Hour < Game.Time.Sunrise + 3 || w.Hour >= Game.Time.Sunset - 3 && w.Hour < Game.Time.Sunset + 3
                      || w.Season == Season.Winter && w.Hour >= 7 && w.Hour < 21) && w.Weather is not (WeatherKind.Storm or WeatherKind.Blizzard);
        s_smokePuff ??= Enumerable.Range(0, 4).Select(n => Puff(6 + n * 3, 200 - n * 40, 190)).ToArray();
        if (running)
        {
            if (fires)
                foreach (var (x, y) in chimneys)
                    if (s_rng.Next(12) == 0)
                        s_smoke.Add((x + s_rng.Next(-1, 2), y - 2, 0, 0));
            double wind = Game.Graphics.Sky.Wind;
            for (int i = s_smoke.Count - 1; i >= 0; i--)
            {
                var s = s_smoke[i];
                s = s with { X = s.X + 0.12 * wind + Math.Sin(s.T * 0.05) * 0.1, Y = s.Y - 0.3, T = s.T + 1 };
                if (s.T > 150) s_smoke.RemoveAt(i);
                else s_smoke[i] = s;
            }
        }
        foreach (var s in s_smoke)
        {
            var img = s_smokePuff[Math.Min(3, s.T / 40)];
            Game.Graphics.DrawWorld(img, 0, (int)s.X - img.Width / 2, (int)s.Y - img.Height / 2, 3);
        }
    }

    // a soft puff, d pixels across, of grey g (200: breath, darker: smoke)
    private static ModImage Puff(int d, int alpha, int g = 200)
    {
        var px = new uint[d * d];
        double r = d / 2.0;
        for (int y = 0; y < d; y++)
            for (int x = 0; x < d; x++)
            {
                double k = 1 - Math.Sqrt((x + 0.5 - r) * (x + 0.5 - r) + (y + 0.5 - r) * (y + 0.5 - r)) / r;
                if (k > 0) px[y * d + x] = Art.Rgb(g, g, g + 8, (int)(alpha * Math.Min(1, k * 2)));
            }
        return Art.Soft(d, d, px);
    }

    // ---- Link's breath in the cold

    private static readonly List<(double X, double Y, int T)> s_breath = new();
    private static int s_breathIn = 60, s_breathDir;

    private static void Breath(bool running)
    {
        var w = Director.Here;
        bool cold = (w.Season == Season.Winter || w.In(Biome.Mountain) && w.Darkness > 0.4 || Game.Weather.SnowCover > 0.5)
                    && (w.Darkness > 0.3 || w.Hour < 10 || w.Weather is WeatherKind.Snow or WeatherKind.Blizzard) && !w.In(Biome.Desert);
        // a little blue-grey, to show over the snow too
        s_breathPuff ??= Enumerable.Range(0, 4).Select(n => Puff(6 + n * 2, 235 - n * 45, 196)).ToArray();
        if (running)
        {
            if (cold && Game.Link.State == LinkState.Ground && --s_breathIn <= 0)
            {
                s_breathIn = 90 + s_rng.Next(50);
                // before his mouth (none seen from behind, facing up)
                var f = Game.Link.Facing;
                if (f != Facing.Up)
                {
                    // (his mouth: facing down, under his chin - Link.Y is his head's top -; sideways, before his face)
                    int dx = f == Facing.Left ? -4 : f == Facing.Right ? 20 : 8, dy = f == Facing.Down ? 14 : 8;
                    s_breath.Add((Game.Link.X + dx, Game.Link.Y + dy, 0));
                    s_breathDir = f == Facing.Left ? -1 : f == Facing.Right ? 1 : 0;
                }
            }
            for (int i = s_breath.Count - 1; i >= 0; i--)
            {
                var b = s_breath[i];
                b = b with { Y = b.Y - 0.12 + (s_breathDir == 0 ? 0.1 : 0), X = b.X + 0.05 * Game.Graphics.Sky.Wind + s_breathDir * 0.15, T = b.T + 1 };
                if (b.T > 40) s_breath.RemoveAt(i);
                else s_breath[i] = b;
            }
        }
        foreach (var b in s_breath)
        {
            var img = s_breathPuff[Math.Min(3, b.T / 10)];
            Game.Graphics.DrawWorldInFront(img, 0, (int)b.X - img.Width / 2, (int)b.Y - img.Height / 2, 3);
        }
    }

    // ---- the animals' own tracks in the snow (a hare, a crow, a fox long gone: some already there when Link comes)

    /// <summary>A track left in the snow at (x, y) by an animal (small: a bird's).</summary>
    public static void Print(double x, double y, bool small = false)
    {
        if (Game.Weather.SnowCover < 0.3 || !Settings.Footprints)
            return;
        s_prints.Add(((int)x, (int)y, small ? 300 : 0));
        if (s_prints.Count > 160) s_prints.RemoveAt(0);
    }

    // The area just entered in the snow: a trail or two crossing it where Link cannot see yet (past the screen).
    private static void OldTrails()
    {
        if (Game.Weather.SnowCover < 0.5 || Game.World.Area is not { } area || (int)area >= 0x80 || !Settings.Footprints)
            return;
        var v = Game.World.View;
        int ox = ((int)area & 7) * 512, oy = ((int)area >> 3 & 7) * 512, size = Ground.Large(area) ? 1024 : 512;
        for (int trail = s_rng.Next(1, 4); trail > 0; trail--)
        {
            double x = ox + s_rng.Next(size), y = oy + s_rng.Next(size), a = s_rng.NextDouble() * Math.Tau;
            for (int step = 0; step < 40; step++)
            {
                a += (s_rng.NextDouble() - 0.5) * 0.5;
                x += Math.Cos(a) * 9;
                y += Math.Sin(a) * 7;
                bool seen = x > v.X - 8 && x < v.X + v.Width + 8 && y > v.Y - 8 && y < v.Y + v.Height + 8;
                if (!seen && Ground.Open((int)x - 8, (int)y - 14))
                {
                    s_prints.Add(((int)x, (int)y, 200));
                    s_prints.Add(((int)(x + Math.Sin(a) * 3), (int)(y - Math.Cos(a) * 3), 200));
                }
            }
        }
    }
}
