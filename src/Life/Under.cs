using Triforge.Api;

namespace LivingWorld.Life;

/// <summary>
/// What lives under a bush or a rock (Game.Events.World.TerrainBroken): now and then, as Link cuts or lifts a bush,
/// an earthworm wriggles off to the left or the right and digs itself back into the earth (more of them after the
/// rain, hardly any in winter); under a rock, a beetle scurries off and slips into a crack; from cut grass, a cricket
/// hops away into the grass. Small, quick, on the ground among the sprites.
/// </summary>
internal static class Under
{
    private static readonly Random s_rng = new();
    private enum Kind { Worm, Beetle, Cricket }
    private sealed class Thing
    {
        public Kind Kind;
        public double X, Y, Z, Vz;
        public int Dir, T, Life, Digging = -1, Hops;
    }
    private static readonly List<Thing> s_all = new();

    public static void Load()
    {
        Game.Events.World.TerrainBroken.Subscribe(e =>
        {
            double share = Settings.UnderBushes / 100.0;
            if (share <= 0 || !Parts.Life || !Settings.Life || Game.World.IsIndoors || s_all.Count > 4)
                return;
            var w = Director.Here;
            bool cold = w.Season == Season.Winter || Game.Weather.SnowCover > 0.3;
            double odds = share * (e.Kind switch
            {
                Terrain.Bush or Terrain.DarkBush => cold ? 0.2 : w.AfterRain || Game.Weather.IsRaining ? 2 : 1,
                Terrain.Rock or Terrain.BigRock => cold ? 0.3 : 1,
                Terrain.Grass => cold || w.Darkness > 0.6 ? 0 : 0.4,
                _ => 0,
            });
            if (s_rng.NextDouble() >= odds)
                return;
            var kind = e.Kind switch { Terrain.Rock or Terrain.BigRock => Kind.Beetle, Terrain.Grass => Kind.Cricket, _ => Kind.Worm };
            // off the way Link does not come from (away from him), or either way when he is right above it
            int dir = Math.Abs(e.X + 8 - (Game.Link.X + 8)) < 4 ? (s_rng.Next(2) * 2 - 1) : Math.Sign(e.X + 8 - (Game.Link.X + 8));
            s_all.Add(new Thing
            {
                Kind = kind, X = e.X + 4, Y = e.Y + 6, Dir = dir,
                Life = kind switch { Kind.Worm => s_rng.Next(160, 300), Kind.Beetle => s_rng.Next(70, 120), _ => 16 },
                Hops = s_rng.Next(3, 6),
            });
        });
        Game.Events.World.AreaEntered.Subscribe(e => { if (!e.WalkedOn) s_all.Clear(); });
    }

    public static void Frame()
    {
        if (!Game.World.IsOutdoorsOnScreen)
        {
            if (Game.World.IsIndoors) s_all.Clear();
            return;
        }
        bool running = Game.World.IsPlaying;
        for (int i = s_all.Count - 1; i >= 0; i--)
        {
            var t = s_all[i];
            if (running && Step(t))
            {
                s_all.RemoveAt(i);
                continue;
            }
            Draw(t);
        }
    }

    // a frame of it; true once it is gone into the earth, the grass or a crack
    private static bool Step(Thing t)
    {
        t.T++;
        if (t.Digging >= 0)
            return ++t.Digging > 40;
        switch (t.Kind)
        {
            case Kind.Worm:
                // a wriggle: it stretches forward, then pulls its tail after it
                if ((t.T & 15) < 8 && Ground.Walkable((int)t.X + 4 + t.Dir * 5, (int)t.Y + 2))
                    t.X += t.Dir * 0.22;
                break;
            case Kind.Beetle:
                if (Ground.Walkable((int)t.X + 2 + t.Dir * 4, (int)t.Y + 2)) t.X += t.Dir * 0.9;
                else t.Dir = -t.Dir;
                t.Y += Math.Sin(t.T * 0.3) * 0.3;
                break;
            case Kind.Cricket:
                if (t.Z > 0 || t.Vz > 0)
                {
                    t.Z += t.Vz;
                    t.Vz -= 0.18;
                    if (Ground.Walkable((int)t.X + 4 + t.Dir * 8, (int)t.Y + 2)) t.X += t.Dir * 1.1;
                    if (t.Z <= 0) { t.Z = 0; t.Vz = 0; t.Life = t.T + s_rng.Next(20, 50); }
                }
                else if (t.T >= t.Life)
                {
                    // a few hops, then more until it is in the tall grass (gone in it) or out of the picture
                    if (--t.Hops < 0 && (Spots.Tall((int)t.X + 4, (int)t.Y + 4) || !Game.World.IsOnScreen((int)t.X, (int)t.Y, 8, 8))) return true;
                    if (!Ground.Walkable((int)t.X + 3 + t.Dir * 12, (int)t.Y + 2)) t.Dir = -t.Dir;
                    t.Vz = 1.6 + s_rng.NextDouble() * 0.6;
                }
                return false;
        }
        if (t.T >= t.Life)
            t.Digging = 0;
        return false;
    }

    private static void Draw(Thing t)
    {
        var (name, pose, every) = t.Kind switch
        {
            Kind.Worm => ("worm", "crawl", 8),
            Kind.Beetle => ("groundbeetle", "run", 4),
            _ => ("cricket", t.Z > 0 ? "hop" : "sit", 8),
        };
        if (Sheet.Get(name) is not { } s)
            return;
        int x = (int)t.X + 4, y = (int)t.Y + 5;
        var frames = s.Pose(pose);
        // (into the earth, it stops where it is and goes down behind the earth it throws up)
        int down = t.Digging < 0 ? 0 : Math.Min(s.H, t.Digging / 5);
        if (down < s.H)
            Game.Graphics.DrawWorldStanding(down == 0 ? s.Image : Sunk(s, frames[0], down), down == 0 ? frames[t.T / every % frames.Length] : 0,
                x - s.W / 2, y - s.H + down - (int)t.Z, y, 2, t.Dir > 0);
        if (t.Digging >= 0 && Sheet.Get("anthill") is { } earth)
            Art.OnGround(earth.Image, earth.Pose("grow")[t.Digging is > 6 and < 34 ? 1 : 0], x - earth.W / 2, y - earth.H + 1);
        if (t.Z > 1)
            Art.Shade(x, y, t.Z, 6);
    }

    private static readonly Dictionary<(string, int), ModImage> s_sunk = new();

    // the frame without its lowest rows, gone into the ground
    private static ModImage Sunk(Sheet s, int frame, int down)
    {
        if (s_sunk.TryGetValue((s.Name, down), out var img))
            return img;
        return s_sunk[(s.Name, down)] = s.Without(frame, down);
    }
}
