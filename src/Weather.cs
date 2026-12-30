using Triforge.Api;

namespace LivingWorld;

/// <summary>
/// The weather of each game file (Game.Weather, saved with the file): at each new hour (Game.Events.Time.HourChanged) it may change, drawn
/// from what the season brings at that hour (fog in the mornings of spring and autumn, storms in summer afternoons,
/// snow in winter) and how often the player wants each weather, staying as it is more or less often. The looks blend
/// over Settings.BlendMinutes. Snow lies on the ground while it snows and melts in the sun (faster in spring). The
/// desert stays dry, the Dark World has no weather.
/// </summary>
internal static class WeatherSystem
{
    /// <summary>The world's weather: Game.Weather's (another mod may set it; it blends in from there).</summary>
    public static WeatherKind Current { get => Game.Weather.Kind; set => Game.Weather.Kind = value; }
    /// <summary>The snow lying on the ground, 0 .. 1: Game.Weather's.</summary>
    public static double SnowCover { get => Game.Weather.SnowCover; set => Game.Weather.SnowCover = value; }
    public static double Blend = 1;            // 0 .. 1 from the previous weather's look to this one's
    public static WeatherKind Previous = WeatherKind.Clear;
    private static WeatherKind s_ours = WeatherKind.Clear;   // the weather we set last: any other is another mod's
    private static readonly Random s_rng = new();

    // What the season brings (Clear, Cloudy, Rain, Storm, Snow, Fog, Blizzard). The seasons off: spring, summer and autumn together (no snow).
    private static double[] Table(Season s, double hour)
    {
        if (Clock.HasSeasons)
            return Of(s, hour);
        double[] spring = Of(Season.Spring, hour), summer = Of(Season.Summer, hour), autumn = Of(Season.Autumn, hour);
        return spring.Select((chance, i) => (chance + summer[i] + autumn[i]) / 3).ToArray();
    }

    // By hour: morning, day, evening, night.
    private static double[] Of(Season s, double hour)
    {
        bool morning = hour >= 4 && hour < 10, afternoon = hour >= 12 && hour < 19;
        return s switch
        {
            Season.Spring => morning ? new[] { .30, .25, .15, .00, .00, .30, .00 } : new[] { .45, .27, .22, .03, .00, .03, .00 },
            Season.Summer => afternoon ? new[] { .55, .17, .08, .20, .00, .00, .00 } : new[] { .65, .20, .08, .05, .00, .02, .00 },
            Season.Autumn => morning ? new[] { .20, .25, .15, .00, .00, .40, .00 } : new[] { .30, .32, .26, .06, .00, .06, .00 },
            _ => morning ? new[] { .25, .30, .00, .00, .22, .20, .03 } : new[] { .30, .30, .00, .00, .28, .05, .07 },
        };
    }

    /// <summary>The weather where Link is: none in the Dark World (always the same night), none over the dry desert.</summary>
    public static WeatherKind Shown => !Parts.Weather ? Game.Weather.Here
        : !Settings.Weather || Clock.DarkInPicture || InDesert ? WeatherKind.Clear : Current;

    /// <summary>There is a weather: the player's choice, or another mod's.</summary>
    public static bool IsOn => !Parts.Weather || Settings.Weather;

    /// <summary>Over the Desert of Mystery or the Dark World's mire (area 0x30 / 0x70), when the player keeps them dry.</summary>
    public static bool InDesert => Parts.Weather && Settings.DryDesert && !Game.World.IsIndoors && Game.World.Area is AreaId.Desert or AreaId.MiseryMire;

    /// <summary>Game.Events.Weather.Changed: a weather another mod set (a rain dance) blends in from the one before, as ours do.</summary>
    public static void Changed(WeatherChangedArgs e)
    {
        if (e.Current == s_ours || !Parts.Weather)
            return;   // ours: already blending
        Previous = e.Previous;
        s_ours = e.Current;
        Blend = 0;
    }

    // ---- The wind: its way (to the right or the left) turns now and then, mostly as the weather changes; its strength
    // is the weather's, with gusts coming and going.

    private static int s_windWay = 1;
    private static double s_windWayNow = 1, s_gust, s_gustPhase;

    /// <summary>The wind now (Game.Weather.Wind): signed by its way, as strong as the weather blows, with its gusts;
    /// calm where no weather comes (the Dark World, the dry desert keep a wind of their own: a steady breeze).</summary>
    public static double WindNow
    {
        get
        {
            double strength = Now.Wind * (1 + s_gust);
            return s_windWayNow * strength;
        }
    }

    private static void WindStep(double perFrame)
    {
        // the way turns slowly through calm when it changes (no sudden flip)
        s_windWayNow += Math.Clamp(s_windWay - s_windWayNow, -0.004, 0.004);
        // gusts: a slow swell and fall, stronger in a storm
        s_gustPhase += 0.004 + s_rng.NextDouble() * 0.004;
        double storm = Current == WeatherKind.Storm ? 0.45 : 0.25;
        s_gust = storm * (0.5 + 0.5 * Math.Sin(s_gustPhase)) * (0.6 + 0.4 * Math.Sin(s_gustPhase * 2.7 + 1));
    }

    /// <summary>Once per game frame while playing (the clock running): the blend goes on, the snow lies or melts.</summary>
    public static void Update()
    {
        if (!Parts.Weather)
            return;
        WindStep(Game.Time.MinutesPerFrame);
        double perFrame = Game.Time.MinutesPerFrame;
        if (Blend < 1)
            Blend = Math.Min(1, Blend + perFrame / Settings.BlendMinutes);
        // snow lies while it snows, melts in the sun
        double perHour = perFrame / 60.0;
        var season = Clock.Season;
        if (Settings.SnowLies && Settings.Weather && Current is WeatherKind.Snow or WeatherKind.Blizzard && Blend > 0.5)
            SnowCover = Math.Min(1, SnowCover + perHour / (Current == WeatherKind.Blizzard ? 2.0 : 5.0));
        else
        {
            double melt = season switch { Season.Winter => 1 / 30.0, Season.Spring => 1 / 3.0, _ => 1.0 };
            melt *= Settings.SnowMelt switch { Rate.Low => 0.4, Rate.High => 2.5, _ => 1.0 };
            if (Game.Time.SunDarkness < 0.5) SnowCover = Math.Max(0, SnowCover - perHour * melt);
        }
        if (!Settings.SnowLies || season != Season.Winter && season != Season.Spring)
            SnowCover = 0;
    }

    /// <summary>Maybe a new weather (always one with <paramref name="force"/>), drawn and blending in at once (the tests, the Try it page).</summary>
    public static void Next(bool force)
    {
        if (Pick(force) is { } next)
            Set(next);
    }

    /// <summary>The server's weather now: blending in (the weather it drew, given to every player).</summary>
    public static void Become(WeatherKind next) => Set(next);

    /// <summary>
    /// Maybe a new weather (always one with <paramref name="force"/>), drawn by the season's chances: once an hour of
    /// the clock running, on the server. Null: it stays.
    /// </summary>
    public static WeatherKind? Pick(bool force)
    {
        if (!Parts.Weather)
            return null;
        double stay = Settings.Changeability switch { Rate.Low => 0.85, Rate.Normal => 0.68, _ => 0.45 };
        if (!force && s_rng.NextDouble() < stay)
            return null;
        var season = Clock.Season;
        var t = Table(season, Game.Time.Hour);
        for (int i = 0; i < t.Length; i++)
            t[i] *= Settings.Frequency((WeatherKind)i) / 100.0;
        // storms come out of rain and clouds, not out of a clear sky: halve them after a clear hour
        if (Current == WeatherKind.Clear) t[3] *= 0.5;
        // winter's rain is snow, the other seasons' snow is rain
        // (a blizzard comes out of snow, never out of a clear sky)
        if (season == Season.Winter) { t[4] += t[2] + t[3]; t[2] = t[3] = 0; if (Current == WeatherKind.Clear) t[6] = 0; }
        else { t[2] += t[4]; t[4] = 0; t[3] += t[6]; t[6] = 0; }
        double sum = t.Sum();
        if (sum <= 0)
            return null;   // every weather this season brings is turned off: the sky stays as it is
        if (force && sum - t[(int)Current] > 0)
        {
            sum -= t[(int)Current];
            t[(int)Current] = 0;   // something else
        }
        double r = s_rng.NextDouble() * sum, acc = 0;
        var next = Current;
        for (int i = 0; i < t.Length; i++)
        {
            acc += t[i];
            if (r < acc) { next = (WeatherKind)i; break; }
        }
        return next == Current ? null : next;
    }

    /// <summary>This weather now, blending in (the Try it page).</summary>
    public static void Force(WeatherKind w)
    {
        Set(w);
        Publish();
    }

    private static void Set(WeatherKind next)
    {
        if (next == Current || !Parts.Weather)
            return;
        if (s_rng.Next(3) == 0)
            s_windWay = -s_windWay;   // a new weather may come with the wind from the other side
        Previous = Current;
        Current = s_ours = next;
        Blend = 0;
    }

    /// <summary>As it is now from the start: no blend (a file loaded, the opening night).</summary>
    public static void Settle(WeatherKind w, double snow)
    {
        if (!Parts.Weather)
            return;
        Current = Previous = s_ours = w;
        Blend = 1;
        SnowCover = snow;
    }

    /// <summary>Each frame: the weather into Game.Weather for every mod.</summary>
    public static void Publish()
    {
        if (!Parts.Weather)
            return;
        var w = Game.Weather;
        w.Wind = WindNow;
        w.Here = Shown;
        w.IsRaining = Now.Rain > 0.08f * Settings.RainAmount / 100f && Now.Rain > 0;   // as long as it falls (the rain's sound with it)
        w.SnowCover = SnowCover;
    }

    /// <summary>How the sky looks for a weather (outdoors): cloud cover, wind, rain, snow, fog, light, color.</summary>
    public readonly record struct Look(float Cover, float Wind, float Rain, float Snow, float Fog, float Light, float Sat);

    public static Look LookOf(WeatherKind w) => w switch
    {
        WeatherKind.Clear => new(0.22f, 1.0f, 0, 0, 0, 1.00f, 1.00f),
        WeatherKind.Cloudy => new(0.72f, 1.4f, 0, 0, 0, 0.92f, 0.90f),
        WeatherKind.Rain => new(1.00f, 1.8f, 0.6f, 0, 0.08f, 0.82f, 0.80f),   // rain and snow: overcast, no sun
        WeatherKind.Storm => new(1.00f, 3.2f, 1.0f, 0, 0.12f, 0.70f, 0.72f),
        WeatherKind.Snow => new(1.00f, 1.2f, 0, 0.7f, 0.10f, 0.92f, 0.85f),
        WeatherKind.Blizzard => new(1.00f, 3.8f, 0, 1.0f, 0.24f, 0.84f, 0.66f),   // thick snow driven by a gale, a white-out
        _ => new(0.55f, 0.5f, 0, 0, 0.55f, 0.93f, 0.85f),
    };

    /// <summary>The look now where Link is (blended, scaled by the player's strengths).</summary>
    public static Look Now
    {
        get
        {
            if (!Parts.Weather)
                return LookOf(Game.Weather.Here);   // another mod's: as it says
            bool none = !Settings.Weather || Clock.DarkInPicture || InDesert;
            var a = LookOf(none ? WeatherKind.Clear : Previous);
            var b = LookOf(none ? WeatherKind.Clear : Current);
            float k = (float)Blend;
            // As in the sky: the clouds gather first and the rain or the snow comes out of them once they cover it; when
            // it stops, it stops first and only then the clouds break and the sun comes back (never a clearing while it
            // still falls). The sky's own (cover, light, color) and what falls each take half of the blend, in that order.
            float fallA = a.Rain + a.Snow, fallB = b.Rain + b.Snow;
            float ks = k, kf = k;
            if (fallB > fallA + 0.01f) { ks = Math.Min(1, k * 2); kf = Math.Max(0, k * 2 - 1); }
            else if (fallA > fallB + 0.01f) { kf = Math.Min(1, k * 2); ks = Math.Max(0, k * 2 - 1); }
            float dull = Settings.DullAmount / 100f;
            return new Look(
                Math.Clamp(Lerp(a.Cover, b.Cover, ks) * Settings.CloudAmount / 100f, 0f, 1f),
                Lerp(a.Wind, b.Wind, k) * Settings.WindAmount / 100f,
                Lerp(a.Rain, b.Rain, kf) * Settings.RainAmount / 100f,
                Lerp(a.Snow, b.Snow, kf) * Settings.SnowAmount / 100f,
                Math.Clamp(Lerp(a.Fog, b.Fog, k) * Settings.FogAmount / 100f, 0f, 1f),
                Math.Max(0.2f, 1 - (1 - Lerp(a.Light, b.Light, ks)) * dull),
                Math.Max(0f, 1 - (1 - Lerp(a.Sat, b.Sat, ks)) * dull));
        }
    }

    private static float Lerp(float a, float b, float k) => a + (b - a) * k;
}
