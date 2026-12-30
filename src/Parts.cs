using Triforge.Api;

namespace LivingWorld;

/// <summary>
/// The parts of Living World another mod may take over (<c>Game.Mods.Get</c>, <c>SetPart</c>): each one off writes nothing any more, and
/// the rest reads what the other mod sets in Game.Time and Game.Weather. Never saved: the other mod says them again each time the game
/// starts, and without it Living World is whole. The player's settings stay as they are.
/// </summary>
internal static class Parts
{
    /// <summary>
    /// Time: the clock running, the sun's hours, the stormy opening night. Night: the darkness, the dusk and the dawn, the lamp's light.
    /// Weather: choosing it and drawing it, its sounds, the snow lying, the wind that pushes. Seasons: their colors, the leaves, the frost,
    /// which one it is. Life: the moments of life, what is under the bushes, the marks on the land, the villagers' shelter, nature's
    /// sounds. Clock: the line on the screen.
    /// </summary>
    public static readonly string[] Names = { "Time", "Night", "Weather", "Seasons", "Life", "Clock" };
    private static readonly HashSet<string> s_off = new(StringComparer.OrdinalIgnoreCase);

    public static bool Time { get; private set; } = true;
    public static bool Night { get; private set; } = true;
    public static bool Weather { get; private set; } = true;
    public static bool Seasons { get; private set; } = true;
    public static bool Life { get; private set; } = true;
    public static bool Clock { get; private set; } = true;

    /// <summary>All of the picture's light and sky is ours: no other mod's to be kept beside.</summary>
    public static bool WholePicture => Night && Weather && Seasons;

    /// <summary>Those left to another mod, for the settings' page (null: none).</summary>
    public static string LeftOut => s_off.Count == 0 ? null : string.Join(", ", Names.Where(n => s_off.Contains(n)));

    public static void Offer(ModContext ctx)
    {
        ctx.Offer("Parts", () => Names);
        ctx.Offer("IsOn", (string part) => IsOn(part));
        ctx.Offer("SetPart", (string part, bool on) => Set(part, on));
        // Test switch: these parts left to another mod (LW_PARTSOFF = "Weather,Night").
        foreach (var part in (Game.Launch.Get("LW_PARTSOFF") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries))
            Set(part, false);
    }

    public static bool IsOn(string part) => part != null && !s_off.Contains(part);

    /// <summary>A part left to another mod, or taken back. False: there is no such part.</summary>
    public static bool Set(string part, bool on)
    {
        if (!Names.Contains(part, StringComparer.OrdinalIgnoreCase))
            return false;
        if (!(on ? s_off.Remove(part) : s_off.Add(part)))
            return true;   // as it was
        (Time, Night, Weather, Seasons, Life, Clock) = (IsOn("Time"), IsOn("Night"), IsOn("Weather"), IsOn("Seasons"), IsOn("Life"), IsOn("Clock"));
        Living.Log($"{part}: {(on ? "ours again" : "left to another mod")}");
        Look.Release();
        if (string.Equals(part, "Night", StringComparison.OrdinalIgnoreCase) && on)
            Settings.PushLights();
        if (string.Equals(part, "Weather", StringComparison.OrdinalIgnoreCase) && on)
            WeatherSystem.Settle(WeatherSystem.Current, WeatherSystem.SnowCover);   // from the sky as it is
        if (string.Equals(part, "Life", StringComparison.OrdinalIgnoreCase) && !on)
            LivingWorld.Life.Director.EndAll();
        return true;
    }
}
