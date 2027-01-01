using Triforge.Api;

namespace LivingWorld.Life;

/// <summary>
/// The life events on the server (its world lives around each player, not around itself):
/// every player's part tells it where its Link is (<see cref="Spot"/>), and for each place where players are it draws
/// now and then an event that fits there and sends it to the players of that place, who play it. Two players in the
/// same place see the same moment. A player's part says when an event of its place is over; it is quiet around that player for a
/// while then, wherever he goes: into the next area, a house, a menu.
/// The same with a player hosting and with a dedicated server (no Link of its own).
/// </summary>
internal static class LifeServer
{
    /// <summary>Where a player's Link is, as its part tells the server (Out: playing outdoors, the events may come).</summary>
    public sealed class Spot
    {
        public bool Out { get; set; }
        public int Kind { get; set; }
        public int Place { get; set; }
        public int Biome { get; set; }
        public bool Dark { get; set; }
        public bool Desert { get; set; }
        /// <summary>The events that play there already, come with Link from the area beside (the open world) or going on
        /// after a menu.</summary>
        public string[] Playing { get; set; } = System.Array.Empty<string>();

        public (int, int, bool) Key => (Kind, Place, Dark);
        public bool Same(Spot o) => o != null && o.Out == Out && o.Kind == Kind && o.Place == Place && o.Biome == Biome && o.Dark == Dark && o.Desert == Desert;
    }

    /// <summary>An event of a place over, or (NoRoom) that found no place for itself on a player's screen.</summary>
    public sealed class Over
    {
        public string Id { get; set; }
        public bool NoRoom { get; set; }
        public int Kind { get; set; }
        public int Place { get; set; }
    }

    /// <summary>A place where players are: its next draw, its events playing (and the frame they surely are over by).</summary>
    private sealed class PlaceLife
    {
        public long NextDraw;
        public readonly Dictionary<string, long> Playing = new();
    }

    private const int MaxAtOnce = 2;
    private const long LongestEvent = 4 * 60 * 60;   // an event nobody said was over: over after 4 minutes
    private static readonly Dictionary<int, (Player Player, Spot Spot)> s_spots = new();   // by player (0: this game alone)
    private static readonly Dictionary<(int, int, bool), PlaceLife> s_places = new();
    private static readonly Dictionary<string, long> s_restUntil = new();
    // By player, the quiet left before another event may come: in frames of the usual pace, which go by faster or slower as the settings
    // want the events often (so a change of theirs is felt at once).
    private static readonly Dictionary<int, double> s_quiet = new();
    private static readonly Random s_rng = new();
    private static long s_frame;

    // ------------------------------------------------------------------ the server's part

    public static void Load(ModServer server)
    {
        server.On<Spot>("where", (from, spot) => s_spots[from?.Id ?? 0] = (from, spot));
        server.On<Over>("over", (from, o) => Ended(from?.Id ?? 0, o));
        server.PlayerLeft.Subscribe(p => { s_spots.Remove(p.Id); s_quiet.Remove(p.Id); });
        server.Frame.Subscribe(_ => Frame(server));
    }

    // A player saw the end of an event, or went away from it.
    private static void Ended(int player, Over over)
    {
        if (Director.Find(over.Id) is not { } e)
            return;
        // (where it was drawn, and where he is now: in the open world it comes along with him)
        var at = new List<(int, int, bool)> { (over.Kind, over.Place, false), (over.Kind, over.Place, true) };
        if (s_spots.TryGetValue(player, out var now))
            at.Add(now.Spot.Key);
        foreach (var key in at)
            if (s_places.TryGetValue(key, out var place) && place.Playing.Remove(over.Id) && over.NoRoom)
                place.NextDraw = s_frame + 60;
        if (over.NoRoom)
        {
            // nothing was seen: another one soon, this one a little later (Link may have moved on)
            Rest(over.Id, 45 * 60);
            s_quiet[player] = 0;
            return;
        }
        Rest(e);
        s_quiet[player] = Math.Max(s_quiet.GetValueOrDefault(player), Calm(e));
    }

    private static void Rest(string id, long frames) => s_restUntil[id] = Math.Max(s_restUntil.GetValueOrDefault(id), s_frame + frames);

    // it rests a while before it may come again: the rarer, the longer
    private static void Rest(LifeEvent e) => Rest(e.Id, e.Rarity switch { Rarity.Common => 2 * 60 * 60, Rarity.Uncommon => 4 * 60 * 60, Rarity.Rare => 8 * 60 * 60, _ => 15 * 60 * 60 });

    /// <summary>The quiet between two moments: 20 to 40 seconds of the usual pace, less after a kind the player wants more often.</summary>
    private static double Calm(LifeEvent after) => s_rng.Next(20 * 60, 40 * 60) * 100.0 / Math.Max(100, Settings.LifeShare(after.Family));

    private static void Frame(ModServer server)
    {
        s_frame++;
        if (!server.IsRunning)
            return;
        foreach (int player in s_quiet.Keys.ToList())
            s_quiet[player] = Math.Max(0, s_quiet[player] - Settings.LifeAmount / 100.0);
        // the places where players are now (a place nobody is in forgets its events)
        var groups = s_spots.Values.Where(v => v.Spot.Out).GroupBy(v => v.Spot.Key).ToDictionary(g => g.Key, g => g.ToList());
        foreach (var key in s_places.Keys.Where(k => !groups.ContainsKey(k)).ToList())
            s_places.Remove(key);
        foreach (var (key, here) in groups)
        {
            if (!s_places.TryGetValue(key, out var place))
            {
                s_places[key] = place = new PlaceLife { NextDraw = s_frame + s_rng.Next(180, 420) };   // the first a few seconds after Link comes
                foreach (var id in here.SelectMany(h => h.Spot.Playing).Distinct())
                    place.Playing[id] = s_frame + LongestEvent;
            }
            foreach (var (id, until) in place.Playing.ToList())
                if (s_frame >= until && place.Playing.Remove(id) && Director.Find(id) is { } lost)
                    Rest(lost);
            if (s_frame < place.NextDraw || here.Exists(h => s_quiet.GetValueOrDefault(h.Player?.Id ?? 0) > 0))
                continue;
            place.NextDraw = s_frame + 120;
            if (Draw(place, here[0].Spot) is not { } e)
                continue;
            double calm = Calm(e);
            foreach (var (player, _) in here)
                s_quiet[player?.Id ?? 0] = calm;
            // of a kind the player wants less often: at times it is its turn, and it stays quiet
            if (s_rng.Next(100) >= Settings.LifeShare(e.Family))
                continue;
            place.Playing[e.Id] = s_frame + LongestEvent;
            var drawn = new Director.Drawn { Id = e.Id, Kind = key.Item1, Place = key.Item2 };
            // to the players of that place only (playing alone: to this game)
            foreach (var (player, _) in here)
            {
                if (player == null)
                    server.Send("life", drawn);
                else
                    server.Send(player, "life", drawn);
            }
        }
    }

    /// <summary>An event that fits the place and the moment, by the events' rarity (null: none now).</summary>
    private static LifeEvent Draw(PlaceLife place, Spot spot)
    {
        if (!Parts.Life || !Settings.Life || place.Playing.Count >= MaxAtOnce || Settings.LifeAmount <= 0 || Game.Launch.Get("LW_ALLEVENTS") != null)
            return null;
        var weather = !WeatherSystem.IsOn || spot.Dark || spot.Desert ? WeatherKind.Clear : WeatherSystem.Current;
        var w = new World((Biome)spot.Biome, spot.Dark, weather, Game.Time.Season, Game.Time.Hour,
            Game.Time.Darkness, Game.Time.Twilight, Director.AfterRain);
        var playing = place.Playing.Keys.Select(Director.Find).Where(e => e != null).ToList();
        // never two of a kind at once (birds with birds, insects with insects), so that each moment is its own
        var fit = Director.All.Where(e => !playing.Contains(e) && playing.All(p => p.Family != e.Family)
                                          && Settings.LifeShare(e.Family) > 0 && Settings.LifeRarity(e.Rarity)
                                          && (!s_restUntil.TryGetValue(e.Id, out long r) || s_frame >= r) && e.Fits(w)).ToList();
        if (fit.Count == 0)
            return null;
        double total = fit.Sum(Weight), pick = s_rng.NextDouble() * total;
        foreach (var e in fit)
            if ((pick -= Weight(e)) < 0)
                return e;
        return null;
    }

    // the rarer, the less; of a kind the player wants more often, the more
    private static double Weight(LifeEvent e) => (e.Rarity switch { Rarity.Common => 100, Rarity.Uncommon => 25, Rarity.Rare => 5, _ => 1 })
        * Math.Max(1, Settings.LifeShare(e.Family) / 100.0);

    // ------------------------------------------------------------------ every player's part

    private static ServerLink s_link;
    private static Spot s_told;
    private static long s_toldAt;

    public static void LoadPlayer(ServerLink link)
    {
        s_link = link;
        link.On<Director.Drawn>("life", Director.Play);
        Director.Over = (e, kind, place, noRoom) => link.Send("over", new Over { Id = e.Id, Kind = kind, Place = place, NoRoom = noRoom });
    }

    /// <summary>Each frame: where this Link is, told to the server when it changes (and every 10 seconds, to be sure).</summary>
    public static void Tell()
    {
        if (s_link == null || Game.Players.Me == null && Game.Players.Count > 0)
            return;
        var here = Game.World.Here;
        var spot = here != null && Game.World.IsOutdoorsOnScreen && Game.World.IsPlaying && !Clock.Intro
            ? new Spot { Out = true, Kind = (int)here.Kind, Place = here.Id, Biome = (int)Game.World.Biome, Dark = Game.World.IsDarkWorld, Desert = WeatherSystem.InDesert, Playing = Director.FromServer }
            : new Spot();
        long now = Environment.TickCount64;
        if (spot.Same(s_told) && now - s_toldAt < 10_000)
            return;
        s_told = spot;
        s_toldAt = now;
        s_link.Send("where", spot);
    }
}
