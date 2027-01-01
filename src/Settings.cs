using Triforge.Api;

namespace LivingWorld;

/// <summary>How much of something, in three steps (how often the weather changes, how fast the snow melts, how often
/// the lightning strikes).</summary>
internal enum Rate { Low, Normal, High }

/// <summary>The player's choices (Options > Mods > Living World > Settings), kept in the mod's settings.json.</summary>
internal static class Settings
{
    private static ModContext s_ctx;
    public static void Init(ModContext ctx)
    {
        s_ctx = ctx;
        PushLights();
    }

    // Read every frame: kept here once read (the mod's settings file is only read again when a value is set).
    private static readonly Dictionary<string, object> s_cache = new();
    private static T Get<T>(string key, T fallback)
    {
        // a game played together: the host's choices (its own screen's and sound's stay the player's)
        if (s_host != null && !Personal.Contains(key))
        {
            if (s_hostCache.TryGetValue(key, out var h))
                return (T)h;
            if (s_host.TryGetValue(key, out var je))
            {
                try
                {
                    var value = System.Text.Json.JsonSerializer.Deserialize<T>(je);
                    s_hostCache[key] = value;
                    return value;
                }
                catch (System.Text.Json.JsonException) { }
            }
        }
        if (!s_cache.TryGetValue(key, out var v))
            s_cache[key] = v = s_ctx.Settings.Get(key, fallback);
        return (T)v;
    }
    private static void Set<T>(string key, T v) { s_ctx.Settings.Set(key, v); s_cache[key] = v; }

    // ---- In a game played together: the host decides (its choices given to the others)

    /// <summary>The player's own whatever the host's: what the screen shows and how loud.</summary>
    private static readonly HashSet<string> Personal = new() { "ShowClock", "ShowDate", "ShowWeather", "Clock24", "ClockDigits", "JournalNotices", "NatureVolume" };
    private static Dictionary<string, System.Text.Json.JsonElement> s_host;
    private static readonly Dictionary<string, object> s_hostCache = new();

    /// <summary>The server's choices, as sent to the players: all of them (a dedicated server never reads those of the picture itself).</summary>
    public static Dictionary<string, System.Text.Json.JsonElement> Shared()
    {
        if (!s_allRead)
        {
            s_allRead = true;
            foreach (var p in typeof(Settings).GetProperties())
                if (p.CanWrite && p.Name != nameof(Server))
                    p.GetValue(null);
            foreach (var w in Enum.GetValues<WeatherKind>()) Frequency(w);
            foreach (var f in Enum.GetValues<LivingWorld.Life.Family>()) LifeShare(f);
            foreach (var r in Enum.GetValues<LivingWorld.Life.Rarity>()) LifeRarity(r);
        }
        return s_cache.Where(kv => !Personal.Contains(kv.Key)).ToDictionary(kv => kv.Key, kv => System.Text.Json.JsonSerializer.SerializeToElement(kv.Value));
    }
    private static bool s_allRead;

    /// <summary>The way to the server.</summary>
    public static ServerLink Server { get; set; }

    /// <summary>Each frame: somebody's game was left, and the player's own choices are back.</summary>
    public static void Frame()
    {
        if (s_host != null && !Server.IsRemote)
            FromServer(null);
    }

    /// <summary>The server's choices came (they take the player's place while the server is another game; null: the player's own).</summary>
    public static void FromServer(Dictionary<string, System.Text.Json.JsonElement> values)
    {
        s_host = values;
        s_hostCache.Clear();
        PushLights();
    }
    private static Rate Clamp(Rate r) => Enum.IsDefined(r) ? r : Rate.Normal;

    // ---- Time
    /// <summary>Real minutes a whole day lasts.</summary>
    public static int DayMinutes { get => Math.Clamp(Get("DayMinutes", 20), 6, 60); set => Set("DayMinutes", value); }
    /// <summary>Of the day, how much is night, in % (the summer's shorter, the winter's longer when the seasons pass).</summary>
    public static int NightShare { get => Math.Clamp(Get("NightShare", 36), 15, 70); set => Set("NightShare", value); }
    public static bool TimeIndoors { get => Get("TimeIndoors", false); set => Set("TimeIndoors", value); }
    public static bool IntroNight { get => Get("IntroNight", true); set => Set("IntroNight", value); }
    public static bool MapFollows { get => Get("MapFollows", true); set => Set("MapFollows", value); }

    // ---- The clock on the screen
    public static bool ShowClock { get => Get("ShowClock", true); set => Set("ShowClock", value); }
    public static bool ShowDate { get => Get("ShowDate", true); set => Set("ShowDate", value); }
    public static bool ShowWeather { get => Get("ShowWeather", true); set => Set("ShowWeather", value); }
    public static bool Clock24 { get => Get("Clock24", true); set => Set("Clock24", value); }
    /// <summary>The clock and the season's day written as the game's counters.</summary>
    public static bool ClockDigits { get => Get("ClockDigits", false); set => Set("ClockDigits", value); }

    // ---- Night
    public static int NightDarkness { get => Math.Clamp(Get("NightDarkness", 300), 30, 500); set { Set("NightDarkness", value); PushLights(); } }
    public static int LampRadius { get => Math.Clamp(Get("LampRadius", 60), 0, 144); set { Set("LampRadius", value); PushLights(); } }
    public static int LightWarmth { get => Math.Clamp(Get("LightWarmth", 60), 0, 100); set { Set("LightWarmth", value); PushLights(); } }
    public static bool TwilightColors { get => Get("TwilightColors", true); set => Set("TwilightColors", value); }
    public static bool DarkWorldNight { get => Get("DarkWorldNight", true); set => Set("DarkWorldNight", value); }

    // ---- Seasons
    /// <summary>The seasons: their colors, their weather, their days. Off: the game's own look all year long (a summer without its colors).</summary>
    public static bool Seasons { get => Get("Seasons", true); set => Set("Seasons", value); }
    /// <summary>The season kept all year long, null when the seasons pass (kept as 0 they pass, 1-4 spring .. winter).</summary>
    public static Season? HeldSeason
    {
        get => Math.Clamp(Get("SeasonMode", 0), 0, 4) is int m and > 0 ? (Season)(m - 1) : null;
        set => Set("SeasonMode", value is { } s ? (int)s + 1 : 0);
    }
    public static int DaysPerSeason { get => Math.Clamp(Get("DaysPerSeason", 7), 2, 30); set => Set("DaysPerSeason", value); }
    public static bool SeasonColors { get => Get("SeasonColors", true); set => Set("SeasonColors", value); }
    public static int SeasonStrength { get => Math.Clamp(Get("SeasonStrength", 100), 0, 200); set => Set("SeasonStrength", value); }
    public static bool AutumnLeaves { get => Get("AutumnLeaves", true); set => Set("AutumnLeaves", value); }
    public static bool Frost { get => Get("Frost", true); set => Set("Frost", value); }
    public static bool SnowLies { get => Get("SnowLies", true); set => Set("SnowLies", value); }
    /// <summary>How fast the snow melts in the sun.</summary>
    public static Rate SnowMelt { get => Clamp(Get("SnowMelt", Rate.Normal)); set => Set("SnowMelt", value); }
    public static bool LongerDays { get => Get("LongerDays", true); set => Set("LongerDays", value); }

    // ---- Weather
    public static bool Weather { get => Get("Weather", true); set => Set("Weather", value); }
    /// <summary>How often the weather changes.</summary>
    public static Rate Changeability { get => Clamp(Get("Changeability", Rate.Normal)); set => Set("Changeability", value); }
    /// <summary>Game minutes one weather takes to turn into the next.</summary>
    public static int BlendMinutes { get => Math.Clamp(Get("BlendMinutes", 15), 1, 60); set => Set("BlendMinutes", value); }
    /// <summary>How often each weather comes, in % of its usual (0: never), by WeatherKind.</summary>
    public static int Frequency(WeatherKind w) => Math.Clamp(Get("Often" + w, 100), 0, 300);
    public static void SetFrequency(WeatherKind w, int v) => Set("Often" + w, v);
    public static int CloudAmount { get => Math.Clamp(Get("CloudAmount", 100), 0, 200); set => Set("CloudAmount", value); }
    public static int RainAmount { get => Math.Clamp(Get("RainAmount", 100), 0, 200); set => Set("RainAmount", value); }
    public static int SnowAmount { get => Math.Clamp(Get("SnowAmount", 100), 0, 200); set => Set("SnowAmount", value); }
    public static int FogAmount { get => Math.Clamp(Get("FogAmount", 100), 0, 200); set => Set("FogAmount", value); }
    public static int WindAmount { get => Math.Clamp(Get("WindAmount", 100), 0, 300); set => Set("WindAmount", value); }
    public static int DullAmount { get => Math.Clamp(Get("DullAmount", 100), 0, 200); set => Set("DullAmount", value); }
    public static bool Lightning { get => Get("Lightning", true); set => Set("Lightning", value); }
    /// <summary>How often the lightning strikes.</summary>
    public static Rate LightningRate { get => Clamp(Get("LightningRate", Rate.Normal)); set => Set("LightningRate", value); }
    public static bool Thunder { get => Get("Thunder", true); set => Set("Thunder", value); }
    public static bool RainSound { get => Get("RainSound", true); set => Set("RainSound", value); }
    public static bool DryDesert { get => Get("DryDesert", true); set => Set("DryDesert", value); }

    // ---- The weather's marks on the land
    public static bool Mist { get => Get("Mist", true); set => Set("Mist", value); }
    public static bool WindGrass { get => Get("WindGrass", true); set => Set("WindGrass", value); }
    public static bool Footprints { get => Get("Footprints", true); set => Set("Footprints", value); }
    public static bool Dew { get => Get("Dew", true); set => Set("Dew", value); }
    public static bool Villages { get => Get("Villages", true); set => Set("Villages", value); }
    public static bool Breath { get => Get("Breath", true); set => Set("Breath", value); }
    public static bool Shelter { get => Get("Shelter", true); set => Set("Shelter", value); }
    public static bool WindPush { get => Get("WindPush", true); set => Set("WindPush", value); }

    // ---- Life
    public static bool Life { get => Get("Life", true); set => Set("Life", value); }
    /// <summary>How often the life events come, in % of their usual.</summary>
    public static int LifeAmount { get => Math.Clamp(Get("LifeAmount", 100), 0, 300); set => Set("LifeAmount", value); }
    /// <summary>How often a kind of moment comes, in % of its usual (0: never). Before 2.1 a kind was on or off: off stays never.</summary>
    public static int LifeShare(LivingWorld.Life.Family f) => Math.Clamp(Get("LifeOften" + f, Get("Life" + f, true) ? 100 : 0), 0, 300);
    public static void SetLifeShare(LivingWorld.Life.Family f, int v) => Set("LifeOften" + f, v);
    /// <summary>Of a hundred bushes or rocks Link cuts or lifts, how many have something under them (before 2.1: on or off).</summary>
    public static int UnderBushes { get => Math.Clamp(Get("UnderShare", Get("UnderBushes", true) ? 5 : 0), 0, 100); set => Set("UnderShare", value); }
    public static bool LifeRarity(LivingWorld.Life.Rarity r) => Get("Life" + r, true);
    public static void SetLifeRarity(LivingWorld.Life.Rarity r, bool on) => Set("Life" + r, on);
    public static bool JournalNotices { get => Get("JournalNotices", true); set => Set("JournalNotices", value); }
    public static bool NatureSounds { get => Get("NatureSounds", true); set => Set("NatureSounds", value); }
    public static int NatureVolume { get => Math.Clamp(Get("NatureVolume", 100), 0, 200); set => Set("NatureVolume", value); }

    // The night's lights into the API (Game.Time.Lights), where other mods may change them while they need.
    internal static void PushLights()
    {
        if (!Parts.Night)
            return;
        var l = Game.Time.Lights;
        l.Darkness = NightDarkness;
        l.LampRadius = LampRadius;
        l.Warmth = LightWarmth / 100f;
    }

    private static void Defaults()
    {
        foreach (var key in new[] { "DayMinutes", "NightShare", "TimeIndoors", "IntroNight", "MapFollows", "ShowClock", "ShowDate", "ShowWeather",
                     "Clock24", "ClockDigits", "NightDarkness", "LampRadius", "LightWarmth", "TwilightColors", "DarkWorldNight",
                     "Seasons", "SeasonMode", "DaysPerSeason", "SeasonColors", "SeasonStrength", "AutumnLeaves", "Frost", "SnowLies", "SnowMelt",
                     "LongerDays", "Weather", "Changeability", "BlendMinutes", "CloudAmount", "RainAmount", "SnowAmount", "FogAmount",
                     "WindAmount", "DullAmount", "Lightning", "LightningRate", "Thunder", "RainSound", "DryDesert",
                     "Life", "LifeAmount", "JournalNotices", "NatureSounds", "NatureVolume", "Mist", "WindGrass", "Footprints", "Dew", "Villages", "Breath", "Shelter", "WindPush", "UnderBushes", "UnderShare" })
            s_ctx.Settings.Remove(key);
        foreach (var f in Enum.GetValues<LivingWorld.Life.Family>())
        {
            s_ctx.Settings.Remove("Life" + f);
            s_ctx.Settings.Remove("LifeOften" + f);
        }
        foreach (var r in Enum.GetValues<LivingWorld.Life.Rarity>())
            s_ctx.Settings.Remove("Life" + r);
        foreach (WeatherKind w in Enum.GetValues<WeatherKind>())
            s_ctx.Settings.Remove("Often" + w);
        s_cache.Clear();
        s_allRead = false;
        PushLights();
    }

    private static string Percent(int v) => $"{v} %";

    // ---- The settings' pages: the main one (the time, then a page for each subject), each line explained.

    /// <summary>A page by name (the tests): Clock, Night, Seasons, Weather, Try; anything else the main one.</summary>
    public static ModMenu Page(string name) => name switch
    {
        "Clock" => ClockMenu(), "Night" => NightMenu(), "Seasons" => SeasonsMenu(), "Weather" => WeatherMenu(), "Try" => TryMenu(),
        "Life" => LifeMenu(),
        _ => Menu(),
    };

    public static ModMenu Menu()
    {
        var m = new ModMenu("Living World", "Time, night, seasons and weather");
        if (Parts.LeftOut is { } parts)
            m.Text($"Left to another mod: {parts}.");
        return Lines(m);
    }

    private static ModMenu Lines(ModMenu menu) => menu
        .Header("Time")
        .Slider("Day length", 6, 60, () => DayMinutes, v => DayMinutes = v, step: 2, format: v => $"{v} min",
            help: "How many real minutes a whole day lasts: morning, day, dusk, night and dawn.")
        .Slider("Night length", 15, 70, () => NightShare, v => NightShare = v, step: 1, format: Percent,
            help: "How much of each day is night. When the seasons pass, summer nights are a little shorter and winter nights a little longer.")
        .Toggle("Time passes indoors", () => TimeIndoors, v => TimeIndoors = v,
            help: "Off: the hours stand still in houses, caves and dungeons, and go on outdoors. On: they go on everywhere.")
        .Toggle("Rainy opening night", () => IntroNight, v => IntroNight = v,
            help: "The game's opening storm is a night at 2:00 until Zelda is safe at the sanctuary; the first morning comes after it. Off: time runs from the start.")
        .Header("World map")
        .Toggle("Map follows the time", () => MapFollows, v => MapFollows = v,
            help: "The world map (X, the flute) as the world is now: dark at night with the windows lit, the season's colors and snow, the weather's clouds and rain. With the Real world map (Options > HD effects > World map); the Parchment is a drawing, always the same. Off: always a clear day.")
        .Header("Pages")
        .Submenu("Clock on the screen", ClockMenu, help: "What the clock's line shows: the date, the weather and the time.")
        .Submenu("Night", NightMenu, help: "How dark the night gets, the light Link carries, the dusk and the dawn.")
        .Submenu("Seasons", SeasonsMenu, help: "Whether the seasons pass, how long they last, and how each one looks.")
        .Submenu("Weather", WeatherMenu, help: "Which weathers come and how often, how strong each one is, lightning and sounds.")
        .Submenu("Life", LifeMenu, help: "The world's moments of life: birds and more, as the land, the hour, the season and the weather bring them.")
        .Button("Journal", () => Game.Ui.Screens.Open(new LivingWorld.Life.JournalScreen()), help: "Every moment of the world's life you have seen in this adventure, and hints of the others.")
        .Submenu("Try it", TryMenu, help: "Jump to the night, the morning, the next season or another weather, to see your settings at once.")
        .Header("All the settings")
        .Button("Back to the defaults", Defaults, help: "Every setting of Living World as it first was.");

    // (its picture on top: the line as it is now, made again at each change)
    private static ModMenu ClockMenu() => new ModMenu("Clock on the screen", "Living World")
        .RemadeWhen(() => (ShowClock, ShowDate, ShowWeather, Clock24, ClockDigits, Clock.TimeText), ClockMenu)
        .Image(Hud.Line(), 0, 64)
        .Toggle("Show the clock", () => ShowClock, v => ShowClock = v,
            help: "A line under the rupees, the bombs and the arrows, in the game's own digits (Options > Video > Move the HUD puts it elsewhere). In the Dark World's endless night, an eclipse and runes instead.")
        .Toggle("Show the date", () => ShowDate, v => ShowDate = v, enabled: () => ShowClock,
            help: "The season's icon and its day, before the time.")
        .Toggle("Show the weather", () => ShowWeather, v => ShowWeather = v, enabled: () => ShowClock,
            help: "The weather's icon before the time; at night, the moon as it is tonight.")
        .Choice("Clock", new[] { (true, "24 hours"), (false, "12 hours") }, () => Clock24, v => Clock24 = v, enabled: () => ShowClock,
            help: "20:30 or 8:30PM.")
        .Choice("Digits", new[] { (false, "Clock's own"), (true, "Counters'") }, () => ClockDigits, v => ClockDigits = v, enabled: () => ShowClock,
            help: "Counters': the time and the season's day written as the rupees, the bombs and the arrows are, in the same digits and colors.");

    private static ModMenu NightMenu() => new ModMenu("Night", "Living World")
        .Header("Darkness")
        .Slider("Night darkness", 30, 500, () => NightDarkness, v => NightDarkness = v, step: 10, format: Percent,
            help: "How dark the deepest night gets: 100 % a dim blue world, 300 % a deep night, 500 % nearly black.")
        .Toggle("Dusk and dawn colors", () => TwilightColors, v => TwilightColors = v,
            help: "The warm gold of the evening before the night, the cool pink of the morning after it.")
        .Toggle("Endless night in the Dark World", () => DarkWorldNight, v => DarkWorldNight = v,
            help: "The Dark World knows no day: always a deep night there, whatever the hour. Off: it has the same hours as the Light World.")
        .Header("The lamp's light")
        .Slider("Lamp's light", 0, 144, () => LampRadius, v => LampRadius = v, step: 4, format: v => v == 0 ? "None" : $"{v} px",
            help: "At night Link sees only by his lamp, once he has it: its radius in game pixels.")
        .Slider("Light warmth", 0, 100, () => LightWarmth, v => LightWarmth = v, step: 5, format: Percent,
            help: "0 % a white light, 100 % the orange of a flame.");

    private static ModMenu SeasonsMenu() => new ModMenu("Seasons", "Living World")
        .Header("The year")
        .Toggle("Seasons", () => Seasons, v => Seasons = v,
            help: "Spring, summer, autumn and winter, each with its colors, its weather and its length of day. Off: the game's own colors all year long, and no snow.")
        .Choice("Which ones", new (Season?, string)[] { (null, "All four in turn"), (Season.Spring, "Always spring"), (Season.Summer, "Always summer"),
                (Season.Autumn, "Always autumn"), (Season.Winter, "Always winter") },
            () => HeldSeason, v => HeldSeason = v, enabled: () => Seasons,
            help: "The four seasons one after the other, or one of them all year long.")
        .Slider("Days per season", 2, 30, () => DaysPerSeason, v => DaysPerSeason = v, step: 1, format: v => $"{v} days",
            enabled: () => Seasons && HeldSeason == null, help: "A year is four seasons.")
        .Toggle("Longer summer days", () => LongerDays, v => LongerDays = v, enabled: () => Seasons,
            help: "Summer nights shorter and winter nights longer than the night length you chose.")
        .Header("Colors")
        .Toggle("Season colors", () => SeasonColors, v => SeasonColors = v, enabled: () => Seasons,
            help: "Spring fresh and vivid, summer warm and bright, autumn golden, winter cold and pale.")
        .Slider("Color strength", 0, 200, () => SeasonStrength, v => SeasonStrength = v, step: 10, format: Percent,
            enabled: () => Seasons && SeasonColors, help: "How strongly each season colors the world.")
        .Toggle("Autumn leaves", () => AutumnLeaves, v => AutumnLeaves = v, enabled: () => Seasons,
            help: "The greens turn yellow and red in autumn, most of all in its middle.")
        .Toggle("Winter frost", () => Frost, v => Frost = v, enabled: () => Seasons, help: "The grass whitened by frost all winter.")
        .Header("Snow")
        .Toggle("Snow lies on the ground", () => SnowLies, v => SnowLies = v, enabled: () => Seasons,
            help: "While it snows the ground slowly turns white; the sun melts it again.")
        .Choice("Snow melts", new[] { (Rate.Low, "Slowly"), (Rate.Normal, "Normally"), (Rate.High, "Quickly") }, () => SnowMelt, v => SnowMelt = v, enabled: () => Seasons && SnowLies,
            help: "How fast the snow on the ground melts in the sun (always faster in spring).");

    private static ModMenu WeatherMenu()
    {
        var m = new ModMenu("Weather", "Living World")
            .Header("The sky")
            .Toggle("Weather", () => Weather, v => Weather = v,
                help: "Clear skies, clouds, rain, storms, snow and fog as each season brings them. Off: always clear.")
            .Choice("Weather changes", new[] { (Rate.Low, "Seldom"), (Rate.Normal, "Normally"), (Rate.High, "Often") }, () => Changeability, v => Changeability = v,
                enabled: () => Weather, help: "Each hour the weather may change: how likely it is to.")
            .Slider("Change takes", 1, 60, () => BlendMinutes, v => BlendMinutes = v, step: 1, format: v => $"{v} min",
                enabled: () => Weather, help: "Minutes of the game's time one weather takes to turn into the next.")
            .Toggle("Dry desert", () => DryDesert, v => DryDesert = v,
                help: "No rain, snow or fog over the Desert of Mystery and the mire: its sky stays clear.")
            .Header("How often each comes");
        foreach (var (w, name, what) in new[]
                 {
                     (WeatherKind.Clear, "Clear sky", "A blue sky with a few clouds."),
                     (WeatherKind.Cloudy, "Clouds", "A grey, cloudy sky."),
                     (WeatherKind.Rain, "Rain", "Rain falls (snow instead in winter)."),
                     (WeatherKind.Storm, "Storms", "Heavy rain, wind and lightning, mostly on summer afternoons."),
                     (WeatherKind.Snow, "Snow", "Snow falls, in winter only."),
                     (WeatherKind.Fog, "Fog", "Banks of fog, mostly on spring and autumn mornings."),
                     (WeatherKind.Blizzard, "Blizzards", "Thick snow driven by a gale, the land white and blurred, in winter only."),
                 })
            m.Slider(name, 0, 300, () => Frequency(w), v => SetFrequency(w, v), step: 10, format: v => v == 0 ? "Never" : Percent(v),
                enabled: () => Weather, help: what + " 100 % as the season brings it; 0 % never.");
        return m
            .Header("How strong")
            .Slider("Clouds", 0, 200, () => CloudAmount, v => CloudAmount = v, step: 10, format: Percent,
                help: "How much of the sky the clouds cover, and their shadows on the ground.")
            .Slider("Rain", 0, 200, () => RainAmount, v => RainAmount = v, step: 10, format: Percent, help: "How hard the rain falls.")
            .Slider("Snowfall", 0, 200, () => SnowAmount, v => SnowAmount = v, step: 10, format: Percent, help: "How thick the snow falls.")
            .Slider("Fog", 0, 200, () => FogAmount, v => FogAmount = v, step: 10, format: Percent, help: "How thick the fog is.")
            .Slider("Wind", 0, 300, () => WindAmount, v => WindAmount = v, step: 10, format: Percent,
                help: "How fast the clouds, the rain and the snow are blown along.")
            .Slider("Grey light", 0, 200, () => DullAmount, v => DullAmount = v, step: 10, format: Percent,
                help: "How much a covered sky dims and greys the world (0 %: as bright and colorful as on a clear day).")
            .Header("Storms")
            .Toggle("Lightning", () => Lightning, v => Lightning = v, help: "Flashes of lightning during storms.")
            .Choice("Lightning strikes", new[] { (Rate.Low, "Rarely"), (Rate.Normal, "Normally"), (Rate.High, "Often") }, () => LightningRate, v => LightningRate = v,
                enabled: () => Lightning, help: "How often the lightning flashes.")
            .Toggle("Thunder", () => Thunder, v => Thunder = v, enabled: () => Lightning,
                help: "The thunder after each flash, later the farther the strike.")
            .Header("On the land")
            .Toggle("Mist over the water", () => Mist, v => Mist = v, help: "Mist drifting over the water and the meadows at dawn, and over the water in the fog.")
            .Toggle("Wind in the grass", () => WindGrass, v => WindGrass = v, help: "When the wind blows, waves running over the tall grass.")
            .Toggle("Footprints in the snow", () => Footprints, v => Footprints = v,
                help: "Link's and the animals' tracks left in the snow lying on the ground, slowly covered again, faster while it snows.")
            .Toggle("Morning dew", () => Dew, v => Dew = v, help: "The dew sparkling on the grass as the sun rises.")
            .Toggle("Village life", () => Villages, v => Villages = v,
                help: "Smoke from the chimneys in the morning and the evening, the doorways lit at night.")
            .Toggle("Breath in the cold", () => Breath, v => Breath = v,
                help: "Link's breath showing in the cold of winter mornings and nights, and up on the mountain.")
            .Toggle("Shelter from the storm", () => Shelter, v => Shelter = v,
                help: "When a storm, heavy rain or snow comes, the villagers hurry home; they come out again once it has passed.")
            .Toggle("Pushed by the wind", () => WindPush, v => WindPush = v,
                help: "In a storm or a blizzard, the gusts push Link along the way the wind blows.")
            .Header("Sounds")
            .Toggle("Rain sound", () => RainSound, v => RainSound = v, help: "The rain heard outdoors, muffled under a bridge.");
    }

    private static ModMenu LifeMenu()
    {
        var m = new ModMenu("Life", "Living World")
            .Toggle("Life events", () => Life, v => Life = v,
                help: "Now and then, a moment of the world's life where you are: birds in the grass, a flock overhead... Only scenery: nothing changes in the game.")
            .Slider("How often", 0, 300, () => LifeAmount, v => LifeAmount = v, step: 10, format: v => v == 0 ? "Never" : Percent(v),
                enabled: () => Life, help: "All the moments together. 100 % as the world brings them, 50 % twice as few.")
            .Toggle("Journal notices", () => JournalNotices, v => JournalNotices = v,
                help: "A notice when a moment goes into your journal for the first time.")
            .Header("Sounds")
            .Toggle("Sounds of nature", () => NatureSounds, v => NatureSounds = v,
                help: "Birds singing by day, crickets and frogs on summer nights, the Dark World's low breath, and the little sounds of each moment of life.")
            .Slider("Their volume", 0, 200, () => NatureVolume, v => NatureVolume = v, step: 10, format: Percent, enabled: () => NatureSounds,
                help: "How loud the sounds of nature are, beside the game's own.")
            .Header("How often each kind comes");
        foreach (var (f, name, what) in new[]
                 {
                     (LivingWorld.Life.Family.Birds, "Birds", "Small birds in the grass, herons, owls, eagles, wild geese..."),
                     (LivingWorld.Life.Family.Animals, "Animals", "Foxes, hares, squirrels, deer, the village's cat and dog..."),
                     (LivingWorld.Life.Family.Insects, "Insects", "Butterflies, bees, dragonflies, ladybirds, ants..."),
                     (LivingWorld.Life.Family.Water, "By the water", "Ducks, swans, otters, fish under the surface..."),
                     (LivingWorld.Life.Family.Night, "The night", "Fireflies, bats at nightfall, a fairy's light, shooting stars..."),
                     (LivingWorld.Life.Family.Plants, "Wind and seasons", "Petals in spring, leaves in autumn, snow sliding off the branches, a rainbow..."),
                     (LivingWorld.Life.Family.DarkWorld, "The Dark World", "What lives in its endless night: wisps, jellies, butterflies of bone, birds with a red eye..."),
                 })
            m.Slider(name, 0, 300, () => LifeShare(f), v => SetLifeShare(f, v), step: 10, format: v => v == 0 ? "Never" : Percent(v),
                enabled: () => Life, help: what + " 100 % as the world brings them; 0 % never.");
        m.Slider("Under the bushes", 0, 100, () => UnderBushes, v => UnderBushes = v, step: 1, format: v => v == 0 ? "Never" : Percent(v),
            enabled: () => Life, help: "Of a hundred bushes or rocks Link cuts or lifts, how many have a worm, a beetle or a cricket under them. More after the rain, fewer in winter.");
        m.Header("Rarity");
        foreach (var (r, name, what) in new[]
                 {
                     (LivingWorld.Life.Rarity.Common, "Common", "Moments you will often see."),
                     (LivingWorld.Life.Rarity.Uncommon, "Uncommon", "Moments you will see from time to time."),
                     (LivingWorld.Life.Rarity.Rare, "Rare", "Moments that ask for the right place and time."),
                     (LivingWorld.Life.Rarity.VeryRare, "Very rare", "Moments that may come only once in a long while, when everything is just right."),
                 })
            m.Toggle(name, () => LifeRarity(r), v => SetLifeRarity(r, v), enabled: () => Life, help: what);
        return m;
    }

    private static ModMenu TryMenu()
    {
        var m = new ModMenu("Try it", "Living World")
            .Button("Skip to the night", () => Game.Time.SetHour(Game.Time.Sunset + 1.2), enabled: () => Game.World.IsPlaying && Parts.Time)
            .Button("Skip to the morning", () => Game.Time.SetHour(Game.Time.Sunrise + 0.8), enabled: () => Game.World.IsPlaying && Parts.Time)
            .Button("Next season", () => Game.Time.Minutes += Game.Time.DayLength * Game.Time.DaysPerSeason,
                enabled: () => Game.World.IsPlaying && Parts.Time && Parts.Seasons && Seasons && HeldSeason == null)
            .Header("Weather now");
        foreach (WeatherKind w in Enum.GetValues<WeatherKind>())
            m.Button(w.ToString(), () => WeatherSystem.Force(w), enabled: () => Game.World.IsPlaying && Weather && Parts.Weather);
        m.Header("Life now");
        foreach (var e in LivingWorld.Life.Director.All)
        {
            var ev = e;
            m.Button(ev.Name, () => LivingWorld.Life.Director.Start(ev), enabled: () => Game.World.IsPlaying && Game.World.IsOutdoorsOnScreen && Parts.Life,
                help: "This moment of life now, where you are, whatever the place and the hour.");
        }
        return m
            .Header("Now")
            .Text(() => $"{Game.Time.Season}, day {Game.Time.DayOfSeason}, year {Game.Time.Year}, {Clock.TimeText}, {Game.Weather.Kind}");
    }
}
