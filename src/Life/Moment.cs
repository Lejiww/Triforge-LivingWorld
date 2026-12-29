using Triforge.Api;

namespace LivingWorld.Life;

/// <summary>
/// A moment of the world's life described by its card (Cards.*.cs): its name and words for the journal, where and when it
/// may come (<see cref="LifeEvent.Fits"/>), its picture, and how it plays - living things with their own lives
/// (<see cref="Stage"/>, <see cref="Lives"/>) or things of the wind and the sky (Things.cs).
/// </summary>
internal sealed class Moment : LifeEvent
{
    private IAct _act;

    public override string Id { get; }
    public override string Name { get; }
    public override string Description { get; }
    public override string Hint { get; }
    public override Rarity Rarity { get; }
    public override Family Family { get; }
    /// <summary>The moments of the first journals this one gathers: their pages go into its own (<see cref="Journal"/>).</summary>
    public string[] Was { get; init; } = System.Array.Empty<string>();
    /// <summary>In the Dark World (null: in both).</summary>
    public bool? Dark { get; init; } = false;
    public Func<World, bool> When { get; init; } = _ => true;
    /// <summary>Its picture in the journal's notice and list: its first animal's.</summary>
    public Func<ModImage> Picture { get; init; }
    /// <summary>What its page of the journal shows: the names of its animals' pictures (<see cref="Sheet"/>), each alone or
    /// with the poses it takes there ("cat:sit,lick").</summary>
    public string[] Shows { get; init; } = System.Array.Empty<string>();
    public Func<IAct> Make { get; init; }

    public Moment(string id, string name, Rarity rarity, Family family, string description, string hint) =>
        (Id, Name, Rarity, Family, Description, Hint) = (id, name, rarity, family, description, hint);

    public override ModImage IconImage => Picture?.Invoke();
    public override bool Fits(World w) => (Dark == null || Dark == w.DarkWorld) && When(w);

    public override bool Begin()
    {
        _act = Make();
        return _act.Begin();
    }

    public override bool Step(bool running) => _act != null && _act.Step(running);

    public override void Leave() => _act?.Leave();

    public override void End()
    {
        _act?.End();
        _act = null;
    }
}

/// <summary>What the cards are written with.</summary>
internal static class Card
{
    private static readonly Random s_rng = new();

    public static Moment Light(string id, string name, Rarity rarity, Family family, string description, string hint, string was, string shows, Func<World, bool> when, Func<IAct> make) =>
        new(id, name, rarity, family, description, hint) { Was = was.Split(' ', StringSplitOptions.RemoveEmptyEntries), Shows = shows.Split(' '), Picture = First(shows), When = when, Make = make };

    public static Moment Dark(string id, string name, Rarity rarity, string description, string hint, string was, string shows, Func<World, bool> when, Func<IAct> make) =>
        new(id, name, rarity, Family.DarkWorld, description, hint) { Dark = true, Was = was.Split(' ', StringSplitOptions.RemoveEmptyEntries), Shows = shows.Split(' '), Picture = First(shows), When = when, Make = make };

    private static Func<ModImage> First(string shows)
    {
        string first = shows.Split(' ', ':')[0];
        return () => Sheet.Get(first)?.Icon;
    }

    /// <summary>Living things on a stage.</summary>
    public static IAct Play(Func<Stage, bool> set, int seconds = 50) => new Stage(set, seconds);

    /// <summary>One of these ways to play it.</summary>
    public static IAct One(params Func<IAct>[] ways) => ways[s_rng.Next(ways.Length)]();

    public static World Now => Director.Here;
    public static bool Chance(int oneIn) => s_rng.Next(oneIn) == 0;

    // ---- the hours, the seasons, the weather

    public static bool Warm(World w) => w.Season is Season.Spring or Season.Summer;
    public static bool Fine(World w) => w.Weather is WeatherKind.Clear or WeatherKind.Cloudy;
    public static bool Clear(World w) => w.Weather == WeatherKind.Clear;
    public static bool Night(World w) => w.Darkness > 0.6;
    public static bool Late => Game.Time.DayOfSeason > Game.Time.DaysPerSeason / 2;
    public static bool Early => Game.Time.DayOfSeason <= Game.Time.DaysPerSeason / 2;
    public static bool Windy => Game.Weather.WindSpeed > 1.6;
    public static bool Snowy => Game.Weather.SnowCover > 0.4;
    public static bool Morning(World w) => w.Hour >= Game.Time.Sunrise && w.Hour < 11;
    public static bool Evening(World w) => w.Hour >= 16 && w.Hour < Game.Time.Sunset + 0.5;
    public static bool Twilight(World w) => w.Dawn || w.Dusk;
}
