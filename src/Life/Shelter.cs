using Triforge.Api;

namespace LivingWorld.Life;

/// <summary>
/// Bad weather in the villages and on the road. When the rain or the snow really comes down (a downpour, a storm, a
/// blizzard), the villagers out in the streets hurry to the nearest door and go in; none comes out again until it has
/// passed (Game.Events.Sprites.Loading: they come back as their places near the view, off screen, as the game brings
/// its people in). In a storm or a blizzard the gusts push Link along the way the wind blows (Game.Weather.Wind),
/// never into what blocks him, nor while his hands are at something.
/// </summary>
internal static class Shelter
{
    // the village's people out in the streets: the chickens, the man in the street, the sweeping lady, the young and
    // the old snitch ladies, the running man
    private static readonly HashSet<int> s_people = new() { 0x0B, 0x29, 0x2A, 0x34, 0x3D, 0x74 };
    private static readonly Dictionary<int, (List<(int X, int Y)> Way, (int X, int Y) Door, double X, double Y)> s_going = new();
    private static double s_push;
    // the houses' doors (world place of the door's left 16 x 16: the game's closed door, map16 0x0FB / 0x0FC) and how
    // many frames more each stays open (the game's open doorway drawn over it: 0xDA4 / 0xDA6)
    private static List<(int X, int Y)> s_doors;
    private static int s_doorsArea = -1;
    private static readonly Dictionary<(int X, int Y), int> s_open = new();
    private static ModImage s_openLeft, s_openRight;

    /// <summary>It pours or it snows hard where Link is now.</summary>
    public static bool Foul
    {
        get
        {
            var now = WeatherSystem.Now;
            return WeatherSystem.Shown switch
            {
                WeatherKind.Rain or WeatherKind.Storm => now.Rain > 0.25f,
                WeatherKind.Snow or WeatherKind.Blizzard => now.Snow > 0.5f,
                _ => false,
            };
        }
    }

    private static bool Village => !Game.World.IsIndoors && Game.World.ModWorld == null && Game.World.Biome == Biome.Village;

    public static void Load()
    {
        Game.Events.Sprites.Loading.Subscribe(a =>
        {
            if (Parts.Life && Settings.Shelter && WeatherSystem.IsOn && !Clock.Intro && a.Area.Biome == Biome.Village && s_people.Contains((int)a.Type) && Foul)
                a.Cancel = true;
        });
        Game.Events.World.AreaEntered.Subscribe(e =>
        {
            s_doors = null;
            if (e.WalkedOn)   // (the open world: those on their way go on, the village beside is still in sight)
                return;
            s_going.Clear();
            s_open.Clear();
            s_openLeft = s_openRight = null;
        });
    }

    /// <summary>Each frame while the game runs outdoors.</summary>
    public static void Frame()
    {
        if (!Game.World.IsPlaying || Clock.Intro || Game.World.IsIndoors)
            return;
        People();
        DrawDoors();
        Wind();
    }

    private static void People()
    {
        bool village = Village;
        if (!Parts.Life || !Settings.Shelter || !WeatherSystem.IsOn || !Foul || !village && (s_going.Count == 0 || Game.World.IsDarkWorld || Game.World.ModWorld != null))
        {
            s_going.Clear();
            return;
        }
        var doors = village ? Doors() : new();
        foreach (var s in Game.Actors.Sprites.ToList())
        {
            if (s.ModType != null || s.State == 0 || !s_people.Contains((int)s.GameType))
                continue;
            // out of sight: gone in already
            if (!Game.World.IsOnScreen(s.X - 8, s.Y - 16, 32, 40))
            {
                s_going.Remove(s.Slot);
                s.Unload();
                continue;
            }
            // (its slot may have gone to another one in the area Link walked into)
            if (s_going.TryGetValue(s.Slot, out var g) && Math.Abs(g.X - s.X) + Math.Abs(g.Y - s.Y) > 24)
            {
                s_going.Remove(s.Slot);
                g.Way = null;
            }
            if (g.Way == null)
            {
                if (doors.Count == 0)
                    continue;
                // the nearest door, and the way there round what blocks (straight on when there is none)
                var door = doors.OrderBy(d => Math.Abs(d.X + 8 - s.X) + Math.Abs(d.Y + 16 - s.Y)).First();
                // to the step before the door, then into its doorway (its middle: the door is two tiles wide)
                var way = Ground.Path(s.X, s.Y, door.X + 8, door.Y + 18) ?? new List<(int X, int Y)>();
                way.Add((door.X + 8, door.Y + 18));
                way.Add((door.X + 8, door.Y + 8));
                g = (way, door, s.X, s.Y);
            }
            // hurrying along it, a little quicker for a chicken
            double speed = s.GameType == SpriteId.Cucco ? 1.3 : 1.0;
            while (g.Way.Count > 1 && Math.Abs(g.Way[0].X - g.X) + Math.Abs(g.Way[0].Y - g.Y) < 6)
                g.Way.RemoveAt(0);
            var (tx, ty) = g.Way[0];
            double dx = tx - g.X, dy = ty - g.Y, d = Math.Sqrt(dx * dx + dy * dy);
            // the door opens as they come up to it, stays open while they go in, then shuts behind them
            if (Math.Abs(g.Door.X + 8 - g.X) < 14 && g.Y - g.Door.Y < 34)
                s_open[g.Door] = Math.Max(s_open.TryGetValue(g.Door, out int o) ? o : 0, 20);
            if (g.Way.Count == 1 && d < 3)
            {
                s_going.Remove(s.Slot);
                s_open[g.Door] = 22;
                s.Unload();   // in through the door
                continue;
            }
            g.X += dx / Math.Max(d, 1) * Math.Min(speed, d);
            g.Y += dy / Math.Max(d, 1) * Math.Min(speed, d);
            s.X = (int)g.X;
            s.Y = (int)g.Y;
            s.Facing = Math.Abs(dx) > Math.Abs(dy) ? (dx > 0 ? Facing.Right : Facing.Left) : (dy > 0 ? Facing.Down : Facing.Up);
            s_going[s.Slot] = g;
        }
    }

    // Kakariko's house doors: the game's closed door (0x0FB left, 0x0FC right) found in the area's tiles
    private static List<(int X, int Y)> Doors()
    {
        int here = Game.World.Area is { } a ? (int)a : -1;
        if (s_doors != null && here == s_doorsArea)
            return s_doors;
        s_doorsArea = here;
        s_doors = new();
        if (here < 0 || here >= 0x80)
            return s_doors;
        int ox = (here & 7) * 512, oy = (here >> 3 & 7) * 512;
        var tiles = Game.World.Overworld.Snapshot();
        for (int y = 0; y < tiles.GetLength(0); y++)
            for (int x = 0; x + 1 < tiles.GetLength(1); x++)
                if (tiles[y, x] == 0x0FB && tiles[y, x + 1] == 0x0FC)
                    s_doors.Add((ox + x * 16, oy + y * 16));
        return s_doors;
    }

    // the open doors drawn over the closed ones (on the ground's layer: whoever goes in shows in front)
    private static void DrawDoors()
    {
        if (s_open.Count == 0)
            return;
        s_openLeft ??= Game.World.Overworld.Map16Picture(0xDA4);
        s_openRight ??= Game.World.Overworld.Map16Picture(0xDA6);
        foreach (var k in s_open.Keys.ToList())
        {
            Art.OverTile(s_openLeft, k.X, k.Y);
            Art.OverTile(s_openRight, k.X + 16, k.Y);
            if (--s_open[k] <= 0)
                s_open.Remove(k);
        }
    }

    // Link lifts, throws or pulls at something: the game looks again, halfway through, at the ground before him, and moved
    // off a big rock he held up nothing and could not move any more.
    private static bool HandsAtWork => Game.Memory.link_picking_throw_state != 0 || Game.Memory.link_grabbing_wall != 0;

    // The gusts pushing Link the wind's way in a storm or a blizzard: a little while he stands, less as he walks
    // against it, never into what blocks.
    private static void Wind()
    {
        var shown = WeatherSystem.Shown;
        var link = Game.Link;
        if (!Settings.WindPush || !Parts.Weather || !Settings.Weather || shown is not (WeatherKind.Storm or WeatherKind.Blizzard)
            || link.State != LinkState.Ground || !link.CanOpenMenu || link.Z != 0 || Game.World.ModWorld != null || HandsAtWork)
        {
            s_push = 0;
            return;
        }
        double wind = Game.Weather.Wind;
        if (Math.Abs(wind) < 2)
            return;
        s_push += (Math.Abs(wind) - 1.6) * 0.06 * Math.Sign(wind) * WeatherSystem.Blend;
        if (Math.Abs(s_push) < 1)
            return;
        int step = Math.Sign(s_push);
        s_push -= step;
        // his feet on free ground there (the game's own box for him: x + 0 .. 15, y + 8 .. 23, his feet its lower half)
        int nx = link.X + step, y = link.Y;
        if (Ground.Walkable(nx + 1, y + 16) && Ground.Walkable(nx + 14, y + 16) && Ground.Walkable(nx + 1, y + 23) && Ground.Walkable(nx + 14, y + 23))
            link.X += step;
        else
            s_push = 0;
    }
}
