using Triforge.Api;

namespace LivingWorld;

/// <summary>
/// Living World: the world lives with time. Hours and days, dawn, day, dusk and night, the seasons and their colors, a
/// weather true to each season, the clock on the HUD - everything set by the player. It drives Game.Time and Game.Weather
/// so every other mod (Extended+'s night monsters, its quests...) reads the same hour, season and sky, and hears of a new
/// hour, day, season or weather through Game.Events.Time and Game.Events.Weather. Everything through the modding API only.
/// </summary>
public sealed class LivingWorldMod : Mod
{
    public override string Id => "LivingWorld";
    public override string Name => "Living World";
    public override Version Version => new(2, 3, 0);
    public override string Author => "Triforge";
    public override string Website => "https://github.com/Lejiww/Triforge-LivingWorld";
    public override string Description =>
        "Time passes: dawn, day, dusk and night, the days and the seasons with their colors. A weather true to each " +
        "season: clouds, rain, storms, snow, fog. Moments of the world's life as the land, the hour and the weather bring " +
        "them, kept in a journal. A clock on the screen. Everything can be set in its options. Other mods see the same hour, " +
        "season and weather.";

    private bool _introPlayed;   // the rainy night played this time (its end then starts the first morning)
    private int _introFrames;
    private bool _menuShown, _eventShown;
    private int _eventWait, _weatherFrame, _allWait, _eventAtFrame;

    /// <summary>
    /// Its part on the server (alone or hosting: this game): the server decides the world for every player - once an
    /// hour of the clock running the weather may change (not when the time jumps: a file loaded, a skip), now and then
    /// a life event is drawn for each place where players are (sent to the players there), and its choices are
    /// everyone's. The time itself is the game's (Game.Time, given by the server with the weather).
    /// </summary>
    public override void LoadServer(ModServer server)
    {
        // a dedicated server has no Link of its own: its clock runs by itself (every player's follows it), its weather
        // is its own (no player part there to apply it)
        server.Frame.Subscribe(_ =>
        {
            if (!server.IsDedicated)
                return;
            Clock.Intro = false;
            Game.Time.MinutesPerFrame = Clock.MinutesPerFrame;
            Game.Time.Minutes += Clock.MinutesPerFrame;
            Clock.Publish();
            WeatherSystem.Update();
        });
        Game.Events.Time.HourChanged.Subscribe(e =>
        {
            if (server.IsRunning && !e.Jumped && !Clock.Intro && WeatherSystem.Pick(false) is { } next)
            {
                if (server.IsDedicated)
                    WeatherSystem.Become(next);
                server.Send("weather", next);
            }
        });
        // the life events: drawn for every place where players are, sent to the players there
        Life.LifeServer.Load(server);
        server.Share("settings", Settings.Shared, perSecond: 1);
    }

    public override void Load(ModContext ctx)
    {
        Living.Mod = this;
        Settings.Init(ctx);
        Life.Director.Load();
        Life.Shelter.Load();
        Life.Under.Load();
        Life.Journal.Load(ctx);
        Parts.Offer(ctx);
        ctx.AddMenu("Settings", Settings.Menu);
        ctx.AddMenu("Journal", () => new Life.JournalScreen());
        Game.Events.Game.FileStarted.Subscribe(_ => LoadFile());
        Game.Events.Game.StateLoaded.Subscribe(_ => LoadFile());
        Game.Events.World.AreaEntered.Subscribe(e => { Look.AreaEntered(); Life.Effects.AreaEntered(e.WalkedOn); });
        Game.Events.Frame.Ended.Subscribe(_ => Frame());
        // (beside another mod's part of the picture: ours added once it has set its own)
        Game.Events.Frame.Ended.Subscribe(_ => { if (!Parts.WholePicture) Picture(); }, HandlerOrder.Last);
        Game.Events.Frame.Ended.Subscribe(_ => Life.LifeServer.Tell());   // where this Link is, for the server's life events
        // The server's decisions (its part: LoadServer), applied here as on every player's PC: the weather it draws
        // (blending in), the life events it draws for this Link's place (LifeServer: told where this Link is), its
        // choices (taking the player's place while the server is another game).
        ctx.Server.On<WeatherKind>("weather", WeatherSystem.Become);
        Life.LifeServer.LoadPlayer(ctx.Server);
        ctx.Server.OnShared<Dictionary<string, System.Text.Json.JsonElement>>("settings",
            v => Settings.FromServer(ctx.Server.IsRemote ? v : null));
        Settings.Server = ctx.Server;
        // Another mod's weather (a rain dance) blends in like ours.
        Game.Events.Weather.Changed.Subscribe(WeatherSystem.Changed);
        Game.Events.Weather.Changed.Subscribe(e => Log($"weather: {e.Previous} -> {e.Current} at {Clock.TimeText}"));
        Game.Events.Time.DayChanged.Subscribe(e => Log($"day {e.Day}: day {Game.Time.DayOfSeason} of {Game.Time.Season}"));
        Game.Events.Time.SeasonChanged.Subscribe(e => Log($"season: {e.Previous} -> {e.Current}"));
    }

    // The pictures: the HUD's icons (the loading screen shows it).
    public override void LoadContent(ModContext ctx)
    {
        ctx.Progress("Icons");
        Hud.Load(ctx);
        ctx.Progress("Sounds");
        Life.Sounds.Load(ctx);
        // the animals' pictures, and the game's own for its cuccos and its fairies
        Life.Sheet.LoadAll(ctx);
    }

    // The light and the sky of the picture (no game file played: the title, the file select, the story's demo, the credits: none).
    private static void Picture()
    {
        if (Game.World.Here == null)
            Look.Clear();
        else
            Look.Update();
    }

    private void Frame()
    {
        Settings.Frame();
        if (Game.World.Here == null)
        {
            if (Parts.WholePicture)
                Picture();
            return;
        }
        if (Clock.Intro && (Game.Story.WorldStep >= StoryProgress.ZeldaRescued || !Settings.IntroNight))
        {
            if (_introPlayed) EndIntro();
            else Clock.Intro = false;   // a file past it after all: its own hour kept
            Log($"intro over: day {Game.Time.DayOfSeason} of {Game.Time.Season}, {Clock.TimeText}");
        }
        // Test switch: Zelda put at the sanctuary (step 2) after LW_ENDINTRO frames of the rainy night.
        if (Clock.Intro && Game.World.IsPlaying && Game.Launch.TryGet("LW_ENDINTRO", out int endIntro) && ++_introFrames == endIntro)
            Game.Story.Progress = StoryProgress.ZeldaRescued;
        if (Parts.Weather)
            Game.Graphics.Sky.HideGameRain = Clock.Intro;
        if (Parts.Time)
            Game.Time.MinutesPerFrame = 0;
        if (Game.World.IsPlaying)
        {
            if (Clock.Intro)
            {
                IntroNight();
                _introPlayed = true;
            }
            else
            {
                Clock.Advance();
                WeatherSystem.Update();
            }
        }
        Clock.Publish();
        WeatherSystem.Publish();
        if (Parts.WholePicture)
            Picture();
        Life.Effects.Frame();
        Life.Sounds.Frame();
        Life.Director.Frame();
        Life.Under.Frame();
        Life.Shelter.Frame();
        Hud.Draw();
        // Test switch: the weather changed during play (LW_WEATHERAT = "FRAMES:Kind;...", frames of play outdoors), blending in.
        if (Game.World.IsPlaying && Game.World.IsOutdoorsOnScreen && Game.Launch.Get("LW_WEATHERAT") is { Length: > 0 } wat)
        {
            _weatherFrame++;
            foreach (var part in wat.Split(';'))
                if (part.Split(':') is [var at, var kind] && int.TryParse(at, out int f) && f == _weatherFrame
                    && Enum.TryParse(kind, out WeatherKind k))
                {
                    WeatherSystem.Force(k);
                    Log($"test: weather {k}");
                }
        }
        // Test switch: life events started on given frames of play outdoors (LW_EVENTAT = "FRAME:Id;..."), whatever the
        // conditions (the birds landing once the rainbow is up).
        if (Game.World.IsPlaying && Game.World.IsOutdoorsOnScreen && Game.Launch.Get("LW_EVENTAT") is { Length: > 0 } eat)
        {
            _eventAtFrame++;
            foreach (var part in eat.Split(';'))
                if (part.Split(':') is [var at, var id] && int.TryParse(at, out int f) && f == _eventAtFrame && Life.Director.Find(id) is { } e)
                    Log($"test: {id} at {f} {(Life.Director.Start(e) ? "started" : "found no place")}");
        }
        // Test switch: life events in turn (LW_ALLEVENTS = FIRST:COUNT[:FRAMES], their order in the journal, or
        // Id,Id,Id[:FRAMES]), each started where Link is whatever the conditions, played 150 frames (or FRAMES) then ended;
        // logged "test all:".
        if (Game.World.IsPlaying && Game.World.IsOutdoorsOnScreen && Game.Launch.Get("LW_ALLEVENTS") is { Length: > 0 } all)
        {
            var parts = all.Split(':');
            bool named = char.IsLetter(all[0]);
            var list = named ? parts[0].Split(',').Select(Life.Director.Find) : Life.Director.All.Skip(int.Parse(parts[0])).Take(int.Parse(parts[1]));
            int each = parts.Length > (named ? 1 : 2) ? int.Parse(parts[^1]) : 150;
            if (++_allWait % each == 0)
            {
                Life.Director.EndAll();
                string worst = $"; the one before took {Life.Director.Worst:F1} ms at worst a frame";
                if (list.ElementAtOrDefault(_allWait / each - 1) is { } e)
                {
                    var watch = System.Diagnostics.Stopwatch.StartNew();
                    bool begun = Life.Director.Start(e);
                    Log($"test all: {e.Id} {(begun ? "started" : "no place")} (frame {_allWait}) in {watch.Elapsed.TotalMilliseconds:F1} ms{worst}");
                }
                else if (_allWait / each == list.Count() + 1) Log($"test all: done{worst}");
                Life.Director.Worst = 0;
            }
        }
        // Test switch: a life event started once Link plays outdoors (LW_EVENT = its id: Bluebirds, PassingFlock...), tried
        // again every 2 seconds while it finds no place (a warp first...), 10 times at most.
        if (!_eventShown && Game.World.IsPlaying && Game.World.IsOutdoorsOnScreen && Game.Launch.Get("LW_EVENT") is { Length: > 0 } ev
            && ++_eventWait % 120 == 0)
        {
            bool started = Life.Director.Find(ev) is { } e && Life.Director.Start(e);
            _eventShown = started || _eventWait >= 1200;
            Log($"test: {ev} {(started ? "started" : "found no place")}");
            if (started) _eventWait = 0;
        }
        // Test switch: a settings page opened once Link plays (LW_MENU = main, Clock, Night, Seasons, Weather, Life, Journal, Try).
        // With LW_EVENT, once that event has played a few seconds (its page in the journal).
        if (!_menuShown && Game.World.IsPlaying && Game.Launch.Get("LW_MENU") is { Length: > 0 } page
            && (!Game.Launch.Has("LW_EVENT") || _eventShown && ++_eventWait > 400))
        {
            _menuShown = true;
            if (page == "Journal") Game.Ui.Screens.Open(new Life.JournalScreen());
            else Game.Ui.Screens.Open(Settings.Page(page));
        }
    }

    // The game's rainy night (Clock.Intro): the hour held at 2:00, the storm's look, the game's rain drawn by ours.
    private static void IntroNight()
    {
        Game.Time.Minutes = Clock.IntroMinutes;
        WeatherSystem.Settle(WeatherKind.Storm, 0);
    }

    // Zelda is at the sanctuary: day 1 of spring, 8:00, a clear morning, and time runs from there.
    private static void EndIntro()
    {
        Clock.Intro = false;
        Game.Time.Minutes = Clock.FirstMorning;
        WeatherSystem.Settle(WeatherKind.Clear, 0);
    }

    // A game file starts (or a save state is loaded): its hour, its weather and its snow as it was saved with them.
    private void LoadFile()
    {
        var d = Context.FileData;
        if (Parts.Time)
            Game.Time.Minutes = d.Get("Minutes", Clock.FirstMorning);
        Life.Journal.LoadFile(d);
        WeatherSystem.Settle(d.Get("Weather", WeatherKind.Clear), d.Get("Snow", 0.0));
        // The rainy night: a file before Zelda is at the sanctuary (a file saved past it keeps its hour)
        Clock.Intro = Parts.Time && Settings.IntroNight && Game.Story.WorldStep < StoryProgress.ZeldaRescued;
        _introPlayed = false;
        // Test switches (automated tests only): the hour, the season and the weather by name, the snow a file starts with.
        if (Game.Launch.TryGet("LW_HOUR", out double hour)) Game.Time.SetHour(hour);
        if (Game.Launch.TryGet("LW_SEASON", out Season season))
            Game.Time.Minutes += Game.Time.DayLength * Settings.DaysPerSeason * (((season - Game.Time.Season) % 4 + 4) % 4);
        if (Game.Launch.TryGet("LW_WEATHER", out WeatherKind weather)) WeatherSystem.Settle(weather, WeatherSystem.SnowCover);
        if (Game.Launch.TryGet("LW_SNOW", out double snow)) WeatherSystem.SnowCover = snow;
        Clock.Publish();
        WeatherSystem.Publish();
    }

    // The game saves the file (or a save state is taken): the hour, the weather, the snow as they are now.
    // (a part left to another mod: ours stays in the file as it was)
    public override void OnSaving(ModFileData data)
    {
        if (Parts.Time)
            data.Set("Minutes", Game.Time.Minutes);
        if (Parts.Weather)
        {
            data.Set("Weather", WeatherSystem.Current);
            data.Set("Snow", WeatherSystem.SnowCover);
        }
        Life.Journal.Save(data);
    }
}

/// <summary>The mod itself, for its parts' log lines.</summary>
internal static class Living
{
    public static LivingWorldMod Mod;
    public static void Log(string message) => Mod?.Log(message);
}
