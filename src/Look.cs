using Triforge.Api;

namespace LivingWorld;

/// <summary>
/// The look of the hour, the weather and the season over the game (the engine's Sky and ScreenGrade): outdoors the
/// night's darkness with Link's light (Game.Time.Lights, which other mods may change), the warm dusk and the pink dawn,
/// clouds, rain, snow, fog, lightning, autumn leaves, frost and snow lying; indoors nothing (the rooms have their own
/// light). The rain is heard outdoors.
/// </summary>
internal static class Look
{
    private static readonly Random s_rng = new();
    private static AmbientSound s_ambient = AmbientSound.None;   // our rain heard now (None: none of ours)
    private static AmbientSound s_heard = AmbientSound.None;     // what that channel plays, ours or the game's, and since how many frames
    private static int s_heardFor;
    private static int s_thunderIn;   // frames until the thunder of the last flash

    // The world map (X, or the flute's): seen from above the clouds, nothing falls on it.
    private static bool OnMap => Game.World.Map.IsShown;

    public static void Update()
    {
        var grade = Game.Graphics.Grade;
        Begin(grade);
        Draw(grade, Game.Graphics.Sky);
        s_left = Colors.Of(grade);
    }

    private static void Draw(ScreenGrade grade, Sky sky)
    {
        if (Parts.Weather)
        {
            sky.CloudCover = null;   // (not Sky.Reset: a flash of lightning fades by itself)
            sky.Wind = 1;
            sky.SetFall(Precipitation.None, 0);
        }
        if (!Game.World.IsOutdoorsOnScreen)   // indoors: the rooms have their own light
        {
            SetAmbient(AmbientSound.None);
            s_thunderIn = 0;   // no thunder heard indoors
            return;
        }
        var look = !Parts.Weather ? new WeatherSystem.Look { Light = 1, Sat = 1 }   // (another mod draws it)
            : Clock.Intro ? WeatherSystem.LookOf(WeatherKind.Storm) : WeatherSystem.Now;   // the rainy night: always its storm
        var lights = Game.Time.Lights;
        double tw = Settings.TwilightColors && Parts.Night ? Game.Time.Twilight : 0;

        // Light of the hour and of the weather.
        grade.Red *= look.Light; grade.Green *= look.Light; grade.Blue *= look.Light;
        if (tw > 0)   // dusk: warm, golden
        {
            grade.Red *= (float)(1 + 0.10 * tw); grade.Green *= (float)(1 - 0.06 * tw); grade.Blue *= (float)(1 - 0.18 * tw);
        }
        else if (tw < 0)   // dawn: pink and cool
        {
            grade.Red *= (float)(1 + 0.05 * -tw); grade.Green *= (float)(1 - 0.04 * -tw); grade.Blue *= (float)(1 + 0.04 * -tw);
        }
        grade.Saturation *= look.Sat;
        if (Parts.Night)
        {
            grade.Darkness = (float)(Game.Time.Darkness * lights.Darkness / 100.0);
            grade.LightRadius = Game.Items[ItemId.Lamp].Has ? lights.LampRadius : 0;   // Link's light: his lamp's only
            grade.LightWarmth = lights.Warmth;
        }
        if (Parts.Weather)
            grade.Fog = look.Fog;
        if (Clock.EternalNight)
        {
            Map(look, grade);
            // The Dark World: its endless night and Link's light only - no weather, no seasons (its own haze stays
            // the engine's).
            if (Parts.Weather)
                sky.CloudCover = 0f;   // no clouds over it, nor their shadows
            SetAmbient(AmbientSound.None);
            s_thunderIn = 0;
            return;
        }

        Seasons(grade);
        Map(look, grade);
        if (!Parts.Weather)
        {
            SetAmbient(AmbientSound.None);
            s_thunderIn = 0;
            return;
        }

        sky.CloudCover = look.Cover * (float)(1 - Clock.White);
        sky.Wind = (float)WeatherSystem.WindNow;   // its way and its strength (Game.Weather.Wind)
        bool sheltered = Game.World.IsSheltered;   // under the bridge: nothing falls, the rain is heard muffled
        if (!sheltered && !OnMap && look.Rain > 0.01f) sky.SetFall(Precipitation.Rain, look.Rain);
        else if (!sheltered && !OnMap && look.Snow > 0.01f) sky.SetFall(Precipitation.Snow, look.Snow);
        if (Clock.Intro)
        {
            // The game's lightning, when its overlay flashes (OverworldOverlay_HandleRain); its thunder and its rain
            // are heard as the game plays them.
            if (Game.World.FrameCounter is 3 or 88) sky.Flash(0.7f);
            else if (Game.World.FrameCounter == 36) sky.Flash(1.1f);
            return;
        }
        int odds = Settings.LightningRate switch { Rate.Low => 2400, Rate.High => 400, _ => 900 };
        if (Settings.Lightning && WeatherSystem.Shown == WeatherKind.Storm && WeatherSystem.Blend > 0.6 && s_rng.Next(odds) == 0)
        {
            float f = 0.6f + (float)s_rng.NextDouble() * 0.6f;
            sky.Flash(f);
            // the thunder after the flash, later the farther the strike (a bright flash is a near one)
            if (Settings.Thunder)
                s_thunderIn = (int)(25 + (1.2f - f) * 110 + s_rng.Next(30));
        }
        if (s_thunderIn > 0 && --s_thunderIn == 0)
            Game.Sound.PlayEffect(SoundEffect.Thunder);   // the game's thunder (the rainy night's, overworld.c)
        SetAmbient(!Settings.RainSound || !Game.Weather.IsRaining ? AmbientSound.None
            : sheltered ? AmbientSound.LightRain : AmbientSound.HeavyRain);   // under cover: the game's rain heard indoors
    }

    // ---- Beside another mod's part of the picture (Parts): what it set is kept, and ours added to it.

    private readonly record struct Colors(float Red, float Green, float Blue, float Saturation, float Darkness, float LightRadius, float LightWarmth, float Fog, float Autumn, float Snow)
    {
        public static Colors Of(ScreenGrade g) => new(g.Red, g.Green, g.Blue, g.Saturation, g.Darkness, g.LightRadius, g.LightWarmth, g.Fog, g.Autumn, g.Snow);
    }

    private static Colors s_found, s_left;   // the other mod's, before ours; as we left it

    // The picture's light before ours: the game's own, or the other mod's. A value still as we left it was not set again since: it is
    // what we had found.
    private static void Begin(ScreenGrade g)
    {
        if (Parts.WholePicture)
        {
            g.Reset();
            return;
        }
        static float Was(float now, float left, float found) => now == left ? found : now;
        g.Red = Was(g.Red, s_left.Red, s_found.Red);
        g.Green = Was(g.Green, s_left.Green, s_found.Green);
        g.Blue = Was(g.Blue, s_left.Blue, s_found.Blue);
        g.Saturation = Was(g.Saturation, s_left.Saturation, s_found.Saturation);
        g.Darkness = Was(g.Darkness, s_left.Darkness, s_found.Darkness);
        g.LightRadius = Was(g.LightRadius, s_left.LightRadius, s_found.LightRadius);
        g.LightWarmth = Was(g.LightWarmth, s_left.LightWarmth, s_found.LightWarmth);
        g.Fog = Was(g.Fog, s_left.Fog, s_found.Fog);
        g.Autumn = Was(g.Autumn, s_left.Autumn, s_found.Autumn);
        g.Snow = Was(g.Snow, s_left.Snow, s_found.Snow);
        s_found = Colors.Of(g);
    }

    /// <summary>No game file played (the title, the file select, the credits): our light and our sky away.</summary>
    public static void Clear()
    {
        Begin(Game.Graphics.Grade);
        s_left = Colors.Of(Game.Graphics.Grade);
        if (!Parts.Weather)
            return;
        Game.Graphics.Sky.Reset();
        Game.Graphics.Sky.HideGameRain = false;
    }

    /// <summary>A part left to another mod or taken back: the picture as the game has it, for each to set its own again.</summary>
    public static void Release()
    {
        Game.Graphics.Grade.Reset();
        Game.Graphics.Sky.Reset();
        Game.Graphics.Sky.HideGameRain = false;
        s_found = s_left = Colors.Of(Game.Graphics.Grade);
    }

    // Each season plainly its own: spring fresh and vivid, summer warm and bright, autumn's leaves turning (most in
    // mid-autumn, never green again before winter), winter cold, pale, the grass frosted, white under the snow. Scenery
    // only: the engine keeps them off the characters.
    private static void Seasons(ScreenGrade grade)
    {
        float k = Parts.Seasons && Settings.Seasons && Settings.SeasonColors ? Settings.SeasonStrength / 100f : 0f;
        float frost = 0;
        switch (Clock.Season)
        {
            case Season.Spring:
                grade.Saturation *= 1 + 0.18f * k; grade.Green *= 1 + 0.05f * k; grade.Blue *= 1 + 0.02f * k;
                break;
            case Season.Summer:
                grade.Saturation *= 1 + 0.10f * k; grade.Red *= 1 + 0.07f * k; grade.Green *= 1 + 0.02f * k; grade.Blue *= 1 - 0.10f * k;
                break;
            case Season.Autumn:
                if (Parts.Seasons && Settings.AutumnLeaves)
                {
                    double p = Game.Time.SeasonProgress;
                    grade.Autumn = (float)(0.55 + 0.40 * Math.Sin(Math.PI * Math.Clamp(p * 1.1, 0, 1)));
                }
                grade.Red *= 1 + 0.03f * k; grade.Blue *= 1 - 0.05f * k;
                break;
            case Season.Winter:
                grade.Saturation *= 1 - 0.22f * k; grade.Red *= 1 - 0.05f * k; grade.Blue *= 1 + 0.10f * k;
                if (Parts.Seasons && Settings.Frost) frost = 0.30f;
                break;
        }
        if (!WeatherSystem.InDesert && !Game.World.IsSheltered)   // no snow lies under the bridge
            grade.Snow = Math.Max(grade.Snow, (float)Math.Min(1.0, frost + (Parts.Weather ? WeatherSystem.SnowCover * 0.85 : 0)));
    }

    // The world map (X, the flute's) as the hour, the season and the weather have it (Game.World.Map.Look), when the
    // player wants it so; else the engine's clear day.
    private static void Map(WeatherSystem.Look look, ScreenGrade grade)
    {
        var m = Game.World.Map.Look;

        if (!OnMap || !Parts.Night && !Parts.Weather && !Parts.Seasons)
            return;
        if (!Settings.MapFollows)
        {
            m.Reset();
            return;
        }
        if (Parts.Night)
            m.Night = (float)Math.Min(0.9, Game.Time.Darkness * Math.Min(1.0, Game.Time.Lights.Darkness / 300.0));
        if (Parts.Weather)
        {
            m.Clouds = look.Cover;
            m.Overcast = Math.Clamp((1 - look.Light) * 3, 0f, 1f);
            m.Rain = Math.Max(look.Rain, look.Snow * 0.6f);
        }
        m.Snow = grade.Snow;
        m.Autumn = grade.Autumn;
        float light = Math.Max(0.2f, look.Light);   // (the grey sky is the map's own Overcast)
        m.Red = grade.Red / light;
        m.Green = grade.Green / light;
        m.Blue = grade.Blue / light;
        m.Saturation = grade.Saturation;
    }

    // The rain heard outdoors (the game's own rain loop), stopped when it ends (None).
    private static void SetAmbient(AmbientSound a)
    {
        AmbientSound now = Game.Sound.Ambient;
        s_heardFor = now == s_heard ? s_heardFor + 1 : 0;
        s_heard = now;
        // the game put a loop of its own in place of ours (a change of place: the Lost Woods' none, an area's own...):
        // ours is to be played again
        if (s_ambient != AmbientSound.None && now != s_ambient)
            s_ambient = AmbientSound.None;
        if (a == s_ambient || s_ambient == AmbientSound.None && IsGamesOwn(now)) return;
        Game.Sound.PlayAmbient(a == AmbientSound.None ? AmbientSound.Stop : a);
        s_ambient = a;
    }

    // What the game plays on the rain's channel is heard to its end, then the rain again: the flute boy's song, the rumble
    // of an entrance that opens, a chime. (The wind gives way to the rain.)
    private static bool IsGamesOwn(AmbientSound heard) => heard switch
    {
        AmbientSound.None or AmbientSound.Stop or AmbientSound.Wind or AmbientSound.HeavyRain or AmbientSound.LightRain => false,
        AmbientSound.FluteBoysSong or AmbientSound.Earthquake or AmbientSound.BossRumble => true,   // until the game stops it
        >= (AmbientSound)0x80 => s_heardFor < 90,   // a song that fades out
        _ => s_heardFor < 300,
    };

    // The game sets its own loop on a change of place: ours again.
    public static void AreaEntered() => s_ambient = AmbientSound.None;
}
