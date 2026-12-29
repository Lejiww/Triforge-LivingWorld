using Triforge.Api;

namespace LivingWorld.Life;

/// <summary>How seldom a life event comes: the director draws the common ones far more often than the very rare ones,
/// which also ask for more of the world (an hour, a season, a weather, a land).</summary>
internal enum Rarity { Common, Uncommon, Rare, VeryRare }

/// <summary>The kinds of life events, each one switched on or off in the settings.</summary>
internal enum Family { Birds, Animals, Insects, Water, Night, Plants, DarkWorld }

/// <summary>
/// One of the world's moments of life: a few birds in the grass, a flock overhead... It may happen only where and when
/// <see cref="Fits"/> says (the land, the hour, the season, the weather), plays for a while (<see cref="Step"/>), then is
/// over; the director (<see cref="Director"/>) picks them at random by their <see cref="Rarity"/>. Pure scenery: nothing
/// of the game changes, Link meets nothing. The first time one is seen it goes into the player's journal.
/// </summary>
internal abstract class LifeEvent
{
    /// <summary>Its own name in the journal's data and the tests (LW_EVENT): never change it once published.</summary>
    public abstract string Id { get; }
    /// <summary>Its name in the journal.</summary>
    public abstract string Name { get; }
    /// <summary>What the journal says once it was seen.</summary>
    public abstract string Description { get; }
    /// <summary>What the journal says before it was seen: where and when to look.</summary>
    public abstract string Hint { get; }
    public abstract Rarity Rarity { get; }
    public abstract Family Family { get; }

    /// <summary>The picture beside its journal notice (a game sprite's frame).</summary>
    public virtual SpriteFrame Icon => null;

    /// <summary>The notice's picture: <see cref="Icon"/>'s, or one of the event's own.</summary>
    public virtual ModImage IconImage => Icon?.Image;

    /// <summary>It may happen here and now.</summary>
    public abstract bool Fits(World w);

    /// <summary>Starts it where Link is: false when there is no place for it on the screen (it does not happen).</summary>
    public abstract bool Begin();

    /// <summary>Each game frame while it lasts, the world outdoors on the screen: moves on while the game runs
    /// (<paramref name="running"/>), always draws; false once it is over.</summary>
    public abstract bool Step(bool running);

    /// <summary>Link walked on into a land where it does not come (the open world): it ends of itself.</summary>
    public virtual void Leave() { }

    /// <summary>Over at once (Link left the area, went indoors).</summary>
    public virtual void End() { }
}

/// <summary>What the world is like where Link is now, for the events' conditions.</summary>
internal readonly record struct World(Biome Biome, bool DarkWorld, WeatherKind Weather, Season Season, double Hour,
    double Darkness, double Twilight, bool AfterRain)
{
    /// <summary>Full daylight.</summary>
    public bool Day => Darkness < 0.3;
    /// <summary>The evening's light before the night.</summary>
    public bool Dusk => Twilight > 0.15;
    /// <summary>The morning's light after the night.</summary>
    public bool Dawn => Twilight < -0.15;
    /// <summary>Nothing falling from the sky.</summary>
    public bool Dry => Weather is WeatherKind.Clear or WeatherKind.Cloudy or WeatherKind.Fog;
    public bool In(params Biome[] biomes) => System.Array.IndexOf(biomes, Biome) >= 0;
}
