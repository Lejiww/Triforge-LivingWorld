using Triforge.Api;

namespace LivingWorld.Life;

/// <summary>
/// The life events' director, on every player's PC: it plays the events the server draws for the place where this Link
/// is (LifeServer: by the events' rarity, as often as the server's settings want) and puts the first sighting into the
/// journal. Everything ends when Link leaves the area or goes indoors; in the open world he walks on into the next area
/// with nothing stopping, and what plays goes on: it ends in its own time, or once he left it far behind.
/// </summary>
internal static class Director
{
    /// <summary>Every life event, in the journal's order.</summary>
    public static readonly LifeEvent[] All = LightCards.All().Concat(DarkCards.All()).ToArray();

    private static readonly List<LifeEvent> s_playing = new();
    /// <summary>The longest frame of what plays, milliseconds (the tests set it back to 0).</summary>
    public static double Worst;
    private static readonly Dictionary<LifeEvent, (int Kind, int Place)> s_where = new();
    private static double s_rainEnded = double.NegativeInfinity;

    /// <summary>An event begun from the server's draw is over (the last one: true when it found no room here and did not
    /// play): told to the server (LifeServer).</summary>
    public static Action<LifeEvent, int, int, bool> Over;

    /// <summary>The rain stopped less than an hour and a half ago (the events after the rain).</summary>
    public static bool AfterRain => Game.Time.Minutes - s_rainEnded < 90;

    public static void Load()
    {
        // the rain's end, for the events after it
        Game.Events.Weather.Changed.Subscribe(e =>
        {
            if (e.Previous is WeatherKind.Rain or WeatherKind.Storm && e.Current is not (WeatherKind.Rain or WeatherKind.Storm))
                s_rainEnded = Game.Time.Minutes;
        });
        Game.Events.World.AreaEntered.Subscribe(e => { if (e.WalkedOn) WalkedOn(); else EndAll(); });
        Game.Events.Game.FileStarted.Subscribe(_ => { EndAll(); s_rainEnded = double.NegativeInfinity; });
    }

    /// <summary>A life event the server drew: which, and the place it plays in.</summary>
    public sealed class Drawn
    {
        public string Id { get; set; }
        public int Kind { get; set; }
        public int Place { get; set; }
    }

    /// <summary>
    /// The server's event for the place where this Link is (it sends it to the players there only): played here (its
    /// journal page with it). One that finds no room, or this Link gone meanwhile: over at once for the server.
    /// </summary>
    public static void Play(Drawn d)
    {
        if (Find(d.Id) is not { } e)
            return;
        var here = Game.World.Here;
        bool there = here != null && (int)here.Kind == d.Kind && here.Id == d.Place && Parts.Life && Settings.Life && Game.World.IsOutdoorsOnScreen;
        if (there && Start(e))
            s_where[e] = (d.Kind, d.Place);
        else
            Over?.Invoke(e, d.Kind, d.Place, there);
    }

    /// <summary>The world where Link is now.</summary>
    public static World Here => new(Game.World.Biome, Game.World.IsDarkWorld, WeatherSystem.Shown, Game.Time.Season, Game.Time.Hour,
        Game.Time.Darkness, Game.Time.Twilight, Game.Time.Minutes - s_rainEnded < 90);

    public static LifeEvent Find(string id) => All.FirstOrDefault(e => string.Equals(e.Id, id, StringComparison.OrdinalIgnoreCase));

    /// <summary>Each game frame (Living World's frame).</summary>
    public static void Frame()
    {
        if (!Game.World.IsOutdoorsOnScreen || Game.World.Here == null)
        {
            if (Game.World.IsIndoors)
                EndAll();
            return;
        }
        bool running = Game.World.IsPlaying;
        long began = System.Diagnostics.Stopwatch.GetTimestamp();
        for (int i = s_playing.Count - 1; i >= 0; i--)
        {
            bool more;
            try { more = s_playing[i].Step(running); }
            catch (Exception ex)
            {
                // one moment going wrong stops alone, the world's life goes on
                Living.Log($"life: {s_playing[i].Id} stopped: {ex.GetType().Name} {ex.Message}");
                more = false;
            }
            if (!more)
                Stop(s_playing[i]);
        }
        Worst = Math.Max(Worst, System.Diagnostics.Stopwatch.GetElapsedTime(began).TotalMilliseconds);
    }

    /// <summary>Starts it now if it finds its place on the screen (the tests and the Try it page: whatever the conditions).</summary>
    public static bool Start(LifeEvent e)
    {
        bool begun;
        try { begun = !s_playing.Contains(e) && e.Begin(); }
        catch (Exception ex)
        {
            Living.Log($"life: {e.Id} could not begin: {ex}");
            begun = false;
        }
        if (!begun)
            return false;
        s_playing.Add(e);
        var w = Here;
        Living.Log($"life: {e.Id} ({e.Rarity}) in {w.Biome}{(w.DarkWorld ? " (Dark World)" : "")} at {Clock.TimeText}, {w.Season}, {w.Weather}");
        Journal.Saw(e);
        return true;
    }

    private static void Stop(LifeEvent e)
    {
        s_playing.Remove(e);
        if (s_where.Remove(e, out var where))
            Over?.Invoke(e, where.Kind, where.Place, false);   // the server rests it a while and draws again
    }

    // The next area of the open world, its own events coming to those that play: they are that place's now.
    private static void WalkedOn()
    {
        if (Game.World.Here is not { } here)
            return;
        foreach (var e in s_where.Keys.ToList())
            s_where[e] = ((int)here.Kind, here.Id);
        foreach (var e in s_playing)
            if (!e.Fits(Here))
                e.Leave();
    }

    /// <summary>The server's events playing now (it is told, with the place where this Link is).</summary>
    public static string[] FromServer => s_where.Keys.Select(e => e.Id).ToArray();

    public static void EndAll()
    {
        foreach (var e in s_playing)
        {
            e.End();
            if (s_where.Remove(e, out var where))
                Over?.Invoke(e, where.Kind, where.Place, false);
        }
        s_playing.Clear();
    }

    public static IReadOnlyList<LifeEvent> Playing => s_playing;
}
