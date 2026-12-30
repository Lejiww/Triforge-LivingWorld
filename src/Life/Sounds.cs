using Triforge.Api;

namespace LivingWorld.Life;

/// <summary>
/// The world's sounds (Content/Sounds, CC0 recordings made to sit with the game's own sound): ambiences playing on in
/// loops for each land of both worlds and some places of their own (the Lost Woods' hush, Zora's waterfall, Lake
/// Hylia's shore, the mountain's wind, the Dark World's creaking woods and bubbling swamps...), as the hour, the season
/// and the weather bring them, blended smoothly as they change; and the little
/// sounds of the life events (a chirp, wings, a caw, a croak, a splash...), heard on the side of the screen they come
/// from, softer the farther from Link. Outdoors only; set in the Life options. A sound whose file is missing is silent.
/// </summary>
internal static class Sounds
{
    private static readonly Random s_rng = new();
    private static ModContext s_ctx;
    private static readonly Dictionary<string, string[]> s_files = new();
    private static readonly Dictionary<string, SoundLoop> s_loops = new();
    private static readonly Dictionary<string, float> s_levels = new();

    public static void Load(ModContext ctx)
    {
        s_ctx = ctx;
        string dir = ctx.PathOf("Content/Sounds");
        if (!Directory.Exists(dir))
            return;
        // a sound and its variants: name.ogg, name_2.ogg...
        foreach (var f in Directory.GetFiles(dir, "*.ogg"))
        {
            string n = Path.GetFileNameWithoutExtension(f);
            int u = n.LastIndexOf('_');
            string name = u > 0 && int.TryParse(n[(u + 1)..], out _) ? n[..u] : n;
            s_files[name] = (s_files.TryGetValue(name, out var a) ? a : Array.Empty<string>()).Append("Content/Sounds/" + Path.GetFileName(f)).ToArray();
        }
    }

    private static float Volume => Settings.NatureSounds ? Settings.NatureVolume / 100f : 0f;

    /// <summary>A little sound of an event at world x (the side of the screen it comes from), louder near Link.</summary>
    public static void At(string name, double x, double y, float volume = 1)
    {
        if (Volume <= 0 || !s_files.TryGetValue(name, out var files) || !Game.World.IsOutdoorsOnScreen)
            return;
        var v = Game.World.View;
        float pan = (float)Math.Clamp((x - (v.X + v.Width / 2.0)) / (v.Width / 2.0), -1, 1) * 0.8f;
        double d = Math.Sqrt(Math.Pow(x - Game.Link.X - 8, 2) + Math.Pow(y - Game.Link.Y - 8, 2));
        float near = (float)Math.Clamp(1.1 - d / 300, 0.25, 1);
        Game.Sound.PlayEffectFile(s_ctx, files[s_rng.Next(files.Length)], pan, Math.Clamp(volume * near * Volume, 0, 1));
    }

    /// <summary>Each game frame: the ambiences' levels for here and now.</summary>
    public static void Frame()
    {
        bool outdoors = Parts.Life && Game.World.IsOutdoorsOnScreen && Game.World.Here != null && !Clock.Intro;
        var levels = new Dictionary<string, float>();
        if (outdoors)
            Ambience(Director.Here, Game.World.Area, levels);
        // every ambience known: towards its level here (silent where it is not)
        foreach (var name in kAmbiences)
            Level(name, levels.TryGetValue(name, out var l) ? l : 0);
        var w = Director.Here;
        // now and then at night in the woods, an owl somewhere
        if (outdoors && Game.World.IsPlaying && !w.DarkWorld && w.Darkness > 0.55 && w.In(Biome.Forest) && s_rng.Next(1800) == 0)
        {
            var v = Game.World.View;
            At("owl", v.X + s_rng.Next(v.Width), v.Y + s_rng.Next(v.Height), 0.5f);
        }
    }

    private static readonly string[] kAmbiences =
    {
        "forest_birds", "meadow_birds", "crickets", "frogs_chorus", "bees", "wind_mountain", "wind_desert",
        "lake_waves", "river", "waterfall", "marsh", "forest_night", "village", "village_farm", "sanctuary",
        "dark_drone", "dark_forest", "dark_swamp", "dark_wind", "dark_water", "graveyard",
    };

    /// <summary>
    /// The sound of each land, by world, by day and night, by season and weather, and of some places of their own (the
    /// Lost Woods' hush, Zora's waterfall, Lake Hylia's shore, the Pyramid's wind...): the levels of the ambiences here.
    /// </summary>
    private static void Ambience(World w, AreaId? area, Dictionary<string, float> l)
    {
        bool wet = w.Weather is WeatherKind.Rain or WeatherKind.Storm, snow = w.Weather is WeatherKind.Snow or WeatherKind.Blizzard;
        bool warm = w.Season is Season.Spring or Season.Summer, winter = w.Season == Season.Winter;
        bool night = w.Darkness > 0.55, day = w.Darkness < 0.3, dawn = w.Hour < 11;
        float windy = (float)Math.Clamp(Game.Weather.WindSpeed / 2.5, 0.3, 1.3);
        void Set(string name, float v) => l[name] = Math.Max(l.TryGetValue(name, out var o) ? o : 0, v);

        if (!w.DarkWorld && w.Weather == WeatherKind.Blizzard)
            Set("wind_mountain", 0.5f * windy);   // a blizzard's gale howls everywhere
        if (!w.DarkWorld)
        {
            switch (w.Biome)
            {
                case Biome.Plains or Biome.Castle:
                    if (day && !wet && !winter) Set("meadow_birds", dawn ? 0.25f : 0.14f);
                    if (night && !wet && warm) Set("crickets", 0.14f);
                    Set("wind_mountain", 0.06f * windy);   // a breeze
                    break;
                case Biome.Village:
                    // the village going about its day: voices, work, its cuccos
                    if (day && !wet) { Set("village", 0.22f); Set("village_farm", 0.1f); }
                    else if (!night && !wet) Set("village", 0.1f);
                    if (day && !wet && !winter) Set("meadow_birds", 0.12f);
                    if (night && !wet && warm) Set("crickets", 0.1f);
                    break;
                case Biome.Forest:
                    if (day && !wet && !winter) Set("forest_birds", 0.3f);
                    if (night) Set("forest_night", 0.3f);
                    if (night && !wet && warm) Set("crickets", 0.08f);
                    Set("wind_mountain", 0.05f * windy);
                    break;
                case Biome.Water:
                    Set("lake_waves", 0.3f);
                    if (day && !wet && !winter) Set("meadow_birds", 0.1f);
                    if ((night || w.AfterRain) && warm) Set("frogs_chorus", 0.3f);
                    break;
                case Biome.Swamp:
                    // by day the marsh's water and birds; its insects' chorus at night only
                    if (day) { Set("lake_waves", 0.15f); if (!wet && !winter) Set("meadow_birds", 0.1f); }
                    else if (!winter && (night || w.Dusk)) Set("marsh", 0.22f);
                    if ((night || w.AfterRain || wet) && warm) Set("frogs_chorus", 0.4f);
                    break;
                case Biome.Mountain:
                    Set("wind_mountain", 0.28f * windy + (snow ? 0.1f : 0));
                    break;
                case Biome.Desert:
                    Set("wind_desert", 0.25f * windy);
                    break;
                case Biome.Graveyard:
                    Set("graveyard", night ? 0.28f : 0.12f);
                    if (day && !wet && !winter) Set("meadow_birds", 0.08f);
                    break;
            }
            // places of their own
            switch (area)
            {
                case AreaId.LostWoods or AreaId.LostWoodsSW or AreaId.LostWoodsSouth:
                    l.Remove("forest_birds");
                    Set("forest_night", 0.25f);   // the Lost Woods' hush, even by day
                    if (day && !wet) Set("forest_birds", 0.1f);
                    break;
                case AreaId.ZoraWaterfall:
                    Set("waterfall", 0.45f);
                    break;
                case AreaId.Sanctuary:
                    // the sanctuary's peace: its bells far off, the countryside around it
                    l.Remove("meadow_birds");
                    Set("sanctuary", night ? 0.12f : 0.25f);
                    break;
                case AreaId.ZoraRiver or AreaId.RiverBend or AreaId.HyruleBridge or AreaId.KakarikoPond:
                    Set("river", 0.3f);
                    break;
                case AreaId.Dam:
                    // the dam: its water flowing, the lake's shore; none of the marsh's night insects
                    l.Remove("marsh");
                    l.Remove("frogs_chorus");
                    Set("river", 0.32f);
                    Set("lake_waves", 0.15f);
                    break;
                case AreaId.LakeHylia or AreaId.LakeHyliaSW:
                    Set("lake_waves", 0.42f);
                    break;
                case AreaId.TurtleRockPeak or AreaId.DeathMountainEast or AreaId.DeathMountainWest:
                    Set("wind_mountain", 0.38f * windy);
                    break;
            }
        }
        else
        {
            Set("dark_drone", 0.14f);
            switch (w.Biome)
            {
                case Biome.Forest: Set("dark_forest", 0.3f); break;
                case Biome.Swamp: Set("dark_swamp", 0.15f); break;
                case Biome.Mountain: Set("dark_wind", 0.3f * windy); break;
                case Biome.Desert: Set("dark_wind", 0.25f * windy); Set("wind_desert", 0.12f); break;
                case Biome.Water: Set("dark_water", 0.3f); break;
                case Biome.Graveyard: Set("graveyard", 0.3f); break;
                case Biome.Village: Set("dark_wind", 0.1f); break;
                default: Set("dark_wind", 0.12f * windy); break;
            }
            switch (area)
            {
                case AreaId.Pyramid or AreaId.PyramidSW:
                    Set("dark_wind", 0.35f);
                    break;
                case AreaId.CatfishPond or AreaId.DarkZoraRiver:
                    Set("dark_water", 0.35f);
                    break;
                case AreaId.TurtleRock or AreaId.DarkDeathMountainEast:
                    Set("dark_wind", 0.4f);
                    break;
            }
        }
        if (Director.Playing.Any(e => e.Id == "Bees")) Set("bees", 0.25f);
        // under the rain, the land's own sounds quieter (the water's stay)
        if (wet)
            foreach (var k in l.Keys.ToList())
                if (k is not ("frogs_chorus" or "river" or "waterfall" or "lake_waves")) l[k] *= 0.5f;
    }

    // An ambience towards its level: started the first time it is wanted (from silence), kept playing silent after.
    private static void Level(string name, float level)
    {
        level *= Volume;
        if (!s_loops.TryGetValue(name, out var loop) || !loop.IsPlaying)
        {
            if (level <= 0 || !s_files.TryGetValue(name, out var files))
                return;
            s_loops[name] = loop = Game.Sound.PlayLoop(s_ctx, files[0], 0);
            if (loop == null)
                return;
        }
        // a slow blend: about two seconds from silence to full
        float now = s_levels.TryGetValue(name, out var l) ? l : 0;
        now += Math.Clamp(level - now, -0.0018f, 0.0018f);   // (about three seconds: one ambience fades out as the next fades in)
        s_levels[name] = now;
        loop.Volume = now;
    }
}
