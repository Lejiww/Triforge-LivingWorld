using Triforge.Api;

namespace LivingWorld;

/// <summary>
/// The time of each game file (Game.Time, saved with the file): minutes since its first morning, running while Link
/// plays (not in menus, texts or cutscenes; indoors as the settings say). A day lasts Settings.DayMinutes real minutes;
/// how much of it is night is the player's choice, a little shorter in summer and longer in winter. Each frame the sun's
/// hours, the night's depth where Link is and the dusk's and dawn's light go into Game.Time for every mod.
/// </summary>
internal static class Clock
{
    /// <summary>The game's rainy night, until Zelda is at the sanctuary: the hour held at 2:00 of day 1 (the night, the
    /// game's storm drawn in HD), no clock on the HUD; then day 1 of spring at 8:00 and time runs.</summary>
    public static bool Intro;
    public const double IntroMinutes = 2 * 60, FirstMorning = 8 * 60;

    /// <summary>The season: the calendar's, or the one the player keeps all year (Game.Time.HeldSeason).</summary>
    public static Season Season => Game.Time.Season;

    /// <summary>There are seasons: the player's choice, or another mod's.</summary>
    public static bool HasSeasons => !Parts.Seasons || Settings.Seasons;

    /// <summary>The Dark World knows no day (when the player keeps it so).</summary>
    public static bool EternalNight => Settings.DarkWorldNight && DarkInPicture;

    // The passage between the worlds (the mirror, a portal of the Light World).
    private static bool Passing => Game.World.Module == GameModule.Overworld && Game.Memory.submodule_index is 34 or 35 or 43 or 44
        && Game.Memory.subsubmodule_index > 0 && !Game.World.IsPlaying;

    /// <summary>The picture shows the Dark World. The passage changes the world at once and its picture only at the white: the light and
    /// the sky wait for the picture.</summary>
    public static bool DarkInPicture => Game.World.IsDarkWorld != (Passing && Game.Memory.overworld_map_state < 9);

    /// <summary>How white the passage's light makes the picture, 0 to 1: it drives the night away, and the night comes back after it.</summary>
    public static double White => !Passing ? 0 : (Game.Memory.darkening_or_lightening_screen & 0xff) switch
    {
        2 => Smooth(Game.Memory.palette_filter_countdown / 31.0),
        0 => Smooth(1 - (Game.Memory.palette_filter_countdown - 31) / 31.0),
        _ => 0,
    };

    /// <summary>Game minutes per game frame (60 frames a second).</summary>
    public static double MinutesPerFrame => Game.Time.DayLength / (Settings.DayMinutes * 60.0 * 60.0);

    /// <summary>Once a frame while Link plays: time runs (outdoors, or everywhere), then the sun into Game.Time.</summary>
    public static void Advance()
    {
        if (!Parts.Time)
            return;
        bool runs = !Intro && (Settings.TimeIndoors || !Game.World.IsIndoors);
        Game.Time.MinutesPerFrame = runs ? MinutesPerFrame : 0;
        if (runs)
            Game.Time.Minutes += MinutesPerFrame;
    }

    /// <summary>Each frame: the sun's hours, the night's depth and the twilight into Game.Time.</summary>
    public static void Publish()
    {
        var t = Game.Time;
        if (Parts.Seasons)
        {
            t.DaysPerSeason = Settings.DaysPerSeason;
            t.HeldSeason = Settings.Seasons ? Settings.HeldSeason : Season.Summer;   // (off: the season that changes the picture least, without its colors)
        }
        if (!Parts.Time)
            return;
        double night = Settings.NightShare / 100.0;
        if (HasSeasons && Settings.LongerDays)
            night += Season switch { Season.Summer => -0.06, Season.Winter => 0.08, _ => 0.0 };
        night = Math.Clamp(night, 0.1, 0.8);
        double half = (1 - night) * 12;
        t.Sunrise = 12 - half;
        t.Sunset = 12 + half;
        t.SunDarkness = SunDarkness(t.Hour, t.Sunrise, t.Sunset);
        t.Darkness = (EternalNight ? 1 : t.SunDarkness) * (1 - White);
        t.Twilight = EternalNight ? 0 : Twilight(t.Hour, t.Sunrise, t.Sunset);
    }

    // The night's depth by the sun: 0 day .. 1 night, an hour and a quarter of dusk and of dawn between.
    private static double SunDarkness(double h, double rise, double set)
    {
        if (h >= rise + 0.5 && h <= set - 0.5) return 0;
        if (h > set - 0.5 && h < set + 0.75) return Smooth((h - (set - 0.5)) / 1.25);
        if (h > rise - 0.75 && h < rise + 0.5) return 1 - Smooth((h - (rise - 0.75)) / 1.25);
        return 1;
    }

    // -1 .. 1: the morning's light after the night (dawn), the evening's before it (dusk), 0 neither.
    private static double Twilight(double h, double rise, double set)
    {
        if (Math.Abs(h - set) < 1.2) return 1 - Math.Abs(h - set) / 1.2;
        if (Math.Abs(h - rise) < 1.2) return -(1 - Math.Abs(h - rise) / 1.2);
        return 0;
    }

    private static double Smooth(double x) { x = Math.Clamp(x, 0, 1); return x * x * (3 - 2 * x); }

    public static string TimeText
    {
        get
        {
            int m = (int)(Game.Time.Minutes % Game.Time.DayLength), hh = m / 60, mm = m % 60;
            if (Settings.Clock24)
                return $"{hh:00}:{mm:00}";
            int h12 = hh % 12 == 0 ? 12 : hh % 12;
            return $"{h12}:{mm:00}{(hh < 12 ? "AM" : "PM")}";
        }
    }
}
