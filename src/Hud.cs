using Triforge.Api;

namespace LivingWorld;

/// <summary>
/// The time on the HUD, on one line under the rupees, bombs and arrows, centred between the item box and the hearts:
/// the season's icon and its day, the weather's icon (the moon at night) and the clock, in the game's own digits, each
/// part as the player chooses. Drawn into the game's HUD layer, it shows wherever the game shows its HUD and takes the
/// same effects. In the Dark World's endless night, an eclipse and runes instead.
/// </summary>
internal static class Hud
{
    // 20 icons 16 x 16: 4 seasons, clear, sun+cloud, cloudy, rain, storm, snow, fog, moon (unused), the 8 moon phases
    private static ModImage s_icons;
    private const int MoonIcons = 12;
    private static readonly Dictionary<string, ModImage> s_texts = new();
    private const uint kWhite = 0xfff8f8f8;

    // The free space on the HUD: right of the item box (x 59) up to the hearts (x 165), under the counters' digits.
    private const int SpaceLeft = 60, SpaceRight = 164, LineY = 33;

    public static void Load(ModContext ctx)
    {
        s_icons = ctx.LoadImage("Content/icons.png", 16, 16);
        s_part = Game.Ui.Hud.AddPart("LivingWorld.Time", "Time and weather", SpaceLeft, LineY, SpaceRight - SpaceLeft, 16);
        s_part.Shown = false;
    }

    private static ModHudPart s_part;   // the player can move it (the options' Move the HUD)

    private static uint Pack(int r, int g, int b) =>
        0xff000000u | (uint)Math.Clamp(b, 0, 255) << 16 | (uint)Math.Clamp(g, 0, 255) << 8 | (uint)Math.Clamp(r, 0, 255);

    private static ModImage Digits(string t)
    {
        bool counters = Settings.ClockDigits;
        string key = counters ? "#" + t : t;
        if (!s_texts.TryGetValue(key, out var img))
        {
            if (s_texts.Count > 200) s_texts.Clear();
            s_texts[key] = img = counters ? Game.Ui.Hud.Digits(t) : ModImage.Text(t, kWhite, box: false);   // (the game's letters, an outline instead of black cells)
        }
        return img;
    }

    // The weather's icon; at night under a clear or cloudy sky, the moon as it is tonight.
    private static int WeatherIcon()
    {
        var w = WeatherSystem.Shown;
        if (Game.Time.IsNight && w is WeatherKind.Clear or WeatherKind.Cloudy || w == WeatherKind.Clear && Game.Time.Darkness > 0.3)
            return MoonIcons + Game.Time.MoonPhase;
        return w switch
        {
            WeatherKind.Clear => 4,
            WeatherKind.Cloudy => 6,
            WeatherKind.Rain => 7,
            WeatherKind.Storm => 8,
            WeatherKind.Snow or WeatherKind.Blizzard => 9,
            _ => 10,
        };
    }

    /// <summary>Every frame the game shows its HUD.</summary>
    public static void Draw()
    {
        bool shown = Settings.ShowClock && Parts.Clock && s_icons != null && Game.Graphics.IsHudShown && !Clock.Intro;
        s_part.Shown = shown;
        if (!shown)
            return;
        var (parts, w) = Pieces(Clock.EternalNight);
        // centred in the free space, each part centred on the line's height (16)
        int x = SpaceLeft + Math.Max(0, (SpaceRight - SpaceLeft - w) / 2);
        foreach (var p in parts)
        {
            Game.Graphics.DrawHud(p.img, p.frame, x, LineY + (16 - p.img.FrameHeight) / 2);
            x += p.img.FrameWidth + p.gap;
        }
    }

    /// <summary>The line as it is now, by day, in one picture (the settings show it); empty when it is not shown.</summary>
    public static ModImage Line()
    {
        if (!Settings.ShowClock || s_icons == null)
            return new ModImage(104, 16, new uint[104 * 16]);
        var (parts, w) = Pieces(false);
        var pieces = new List<(ModImage, int, int, int, int, int, int, bool, bool)>();
        int x = Math.Max(0, (104 - w) / 2);
        foreach (var (img, frame, gap) in parts)
        {
            int across = img.Width / img.FrameWidth;
            pieces.Add((img, frame % across * img.FrameWidth, frame / across * img.FrameHeight, img.FrameWidth, img.FrameHeight, x, (16 - img.FrameHeight) / 2, false, false));
            x += img.FrameWidth + gap;
        }
        return ModImage.Compose(Math.Max(104, w), 16, pieces.ToArray());
    }

    // What the line is made of, and how wide it is.
    private static (List<(ModImage img, int frame, int gap)> Parts, int Width) Pieces(bool dark)
    {
        var parts = new List<(ModImage img, int frame, int gap)>();
        if (dark)
            DarkParts(parts);
        else
        {
            if (Settings.ShowDate && Clock.HasSeasons)
            {
                parts.Add((s_icons, (int)Clock.Season, 0));                       // the season's icon says which one
                if (Game.Time.HeldSeason == null)
                    parts.Add((Digits(Game.Time.DayOfSeason.ToString()), 0, 4));   // its day
            }
            if (Settings.ShowWeather)
                parts.Add((s_icons, WeatherIcon(), 0));
            parts.Add((Digits(Clock.TimeText), 0, 0));
        }
        return (parts, parts.Sum(p => p.img.FrameWidth + p.gap));
    }

    // ---- The Dark World: no hours, no seasons, no sky. In their place an eclipse - a black sun ringed with a violet
    // corona that slowly breathes and now and then flares - and a line of runes, a glow running along them like a
    // spell being read, one of them changing shape from time to time: time does not run there as it does in the light.

    private const int Breaths = 8;
    private static ModImage[] s_eclipse;     // 16 x 16, the corona from dim to bright
    private static ModImage[][] s_runes;     // [rune][glow level] 7 x 10 (outlined)

    // Runes, 5 x 8, '#' on: shapes of no alphabet of the light world.
    private static readonly string[] kRunes =
    {
        "#...# ##.## #.#.# ..#.. ..#.. ..#.. ..#.. ..#..",
        "..#.. .###. #.#.# ..#.. .#.#. #...# ..... .....",
        "#.... ##... #.#.. #..#. #...# #.... #.... #....",
        ".###. #...# #.#.# #...# .###. ..#.. ..#.. .###.",
        "..#.. ..#.. ##### ..#.. .#.#. .#.#. #...# #...#",
        "##### #...# .#.#. ..#.. ..#.. .#.#. #...# #####",
        "#...# .#.#. ..#.. .#.#. #...# ..... ..#.. .....",
        "..#.. .#.#. #...# .#.#. ..#.. ..#.. .###. ..#..",
        "#.#.# #.#.# .###. ..#.. ..#.. ..#.. .#.#. #...#",
        ".##.. #..#. #..#. .###. ...#. ..#.. .#... #....",
    };

    private static uint Violet(double k)   // k 0 dim .. 1 bright (0xAABBGGRR)
    {
        k = Math.Clamp(k, 0, 1);
        return Pack((int)(90 + 150 * k), (int)(40 + 120 * k), (int)(150 + 105 * k));
    }

    private static void Build()
    {
        s_eclipse = new ModImage[Breaths];
        for (int n = 0; n < Breaths; n++)
        {
            double k = (double)n / (Breaths - 1);
            var px = new uint[16 * 16];
            for (int y = 0; y < 16; y++)
                for (int x = 0; x < 16; x++)
                {
                    double d = Math.Sqrt((x - 7.5) * (x - 7.5) + (y - 7.5) * (y - 7.5));
                    if (d < 4.6) px[y * 16 + x] = 0xff100808;                      // the black sun
                    else if (d < 5.6) px[y * 16 + x] = Violet(0.6 + 0.4 * k);     // its burning rim
                    else
                    {
                        // the corona: rays of uneven length, longer as it breathes in
                        double a = Math.Atan2(y - 7.5, x - 7.5);
                        double ray = 6.2 + (0.8 + 1.4 * k) * (0.5 + 0.5 * Math.Cos(a * 6));
                        if (d < ray) px[y * 16 + x] = Violet(0.25 + 0.5 * k * (1 - (d - 5.6) / (ray - 5.6)));
                    }
                }
            s_eclipse[n] = new ModImage(16, 16, px);
        }
        s_runes = new ModImage[kRunes.Length][];
        for (int r = 0; r < kRunes.Length; r++)
        {
            var rows = kRunes[r].Split(' ');
            s_runes[r] = new ModImage[Breaths];
            for (int n = 0; n < Breaths; n++)
            {
                uint c = Violet(0.35 + 0.65 * n / (Breaths - 1));
                var px = new uint[7 * 10];
                bool On(int x, int y) => (uint)(x - 1) < 5 && (uint)(y - 1) < 8 && rows[y - 1][x - 1] == '#';
                for (int y = 0; y < 10; y++)
                    for (int x = 0; x < 7; x++)
                    {
                        if (On(x, y)) { px[y * 7 + x] = c; continue; }
                        for (int dy = -1; dy <= 1 && px[y * 7 + x] == 0; dy++)
                            for (int dx = -1; dx <= 1; dx++)
                                if (On(x + dx, y + dy)) { px[y * 7 + x] = 0xff100808; break; }
                    }
                s_runes[r][n] = new ModImage(7, 10, px);
            }
        }
    }

    // Which rune stands at a place now: each place changes now and then, at its own pace.
    private static int RuneAt(int place, int frame)
    {
        int step = frame / (150 + place * 47);
        uint h = (uint)(step * 2654435761u ^ (uint)(place + 1) * 40503u);
        h ^= h >> 13;
        return (int)(h % (uint)kRunes.Length);
    }

    private static void DarkParts(List<(ModImage, int, int)> parts)
    {
        if (s_eclipse == null)
            Build();
        int f = Game.World.FrameCounter;
        double breath = 0.5 + 0.5 * Math.Sin(f * 0.04);
        if (f % 600 < 20) breath = Math.Min(1, breath + 0.5 * Math.Sin(Math.PI * (f % 600) / 20.0));   // a flare now and then
        parts.Add((s_eclipse[(int)Math.Round(breath * (Breaths - 1))], 0, 5));
        const int Count = 6;
        for (int i = 0; i < Count; i++)
        {
            // a glow running along the runes, left to right, like a spell being read
            double glow = 0.5 + 0.5 * Math.Sin(f * 0.07 - i * 0.9);
            parts.Add((s_runes[RuneAt(i, f)][(int)Math.Round(glow * (Breaths - 1))], 0, i == Count - 1 ? 0 : 1));
        }
    }
}
