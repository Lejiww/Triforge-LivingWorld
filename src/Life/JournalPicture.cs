using Microsoft.Xna.Framework;
using Triforge.Api;
using Triforge.Presentation.Ui;

namespace LivingWorld.Life;

/// <summary>
/// The picture of a page of the journal (<see cref="JournalScreen"/>): the moment's animals side by side on the ground of
/// their land, all at the same scale, each taking its poses one after the other (a cat walks, sits, licks itself...).
/// </summary>
internal static class JournalPicture
{
    // poses on the way from one to another: alone, they look like a mistake
    private static readonly HashSet<string> kPassing = new() { "crouch", "land", "landing", "burst", "half", "dive", "takeoff", "leap", "hop", "ready", "pounce", "flat", "dug", "lean" };

    /// <summary>The moment's animals in <paramref name="box"/>, that many seconds after its page was opened.</summary>
    public static void Draw(UiPainter p, LifeEvent e, Rectangle box, double t)
    {
        float S = p.S;
        var shows = (e as Moment)?.Shows ?? System.Array.Empty<string>();
        var all = shows.Select(s => (Sheet: Sheet.Get(s.Split(':')[0]), Poses: s.Contains(':') ? s.Split(':')[1].Split(',') : null)).Where(a => a.Sheet is { Name: not "shadowicon" }).ToList();   // (that one: the list's little picture of the great shadow)
        bool flock = all.Count > 2 && all.All(a => a.Sheet == all[0].Sheet);   // (several of the same)
        bool alone = all.Count == 0;   // (drawn for the mod itself: a rainbow, two eyes)
        var icon = alone ? e.IconImage : null;

        // the rows and the scale: whole pixels, the biggest where all of them have their place
        int n = Math.Max(1, all.Count), w = alone ? icon?.FrameWidth ?? 8 : all.Max(a => a.Sheet.W), h = alone ? icon?.FrameHeight ?? 8 : all.Max(a => a.Sheet.H);
        int rows = 1, k = 1;
        for (int r = 1; r <= 3 && r <= n; r++)
        {
            int columns = (n + r - 1) / r;
            int fits = (int)Math.Min(box.Width * 0.92f / (columns * (w + 4)), box.Height * 0.9f / (r * (h + 3)));
            if (fits > k) (rows, k) = (r, fits);
        }
        k = Math.Min(k, Math.Max(2, (int)(9 * S)));

        var land = LandOf(e);
        Ground(p, land, box, Math.Max(1, Math.Min(k, (int)(4 * S))));
        bool shadows = !land.Water && e.Family is Family.Birds or Family.Animals;
        int cols = (n + rows - 1) / rows, cellW = box.Width / Math.Max(1, cols), cellH = box.Height / rows;
        for (int i = 0; i < n; i++)
        {
            int row = i / cols, inRow = Math.Min(cols, n - row * cols);
            int cx = box.X + (box.Width - inRow * cellW) / 2 + i % cols * cellW + cellW / 2, cy = box.Y + row * cellH + cellH / 2;
            if (flock)   // (not in line)
                (cx, cy) = (cx + (i * 5 % 7 - 3) * k * 2, cy + (i * 3 % 5 - 2) * Math.Max(0, cellH - h * k) / 5);
            var at = new Rectangle(cx - w * k / 2, cy - h * k / 2, w * k, h * k);
            if (alone)
                p.Image(icon, 0, at);
            else
                Animal(p, all[i].Sheet, all[i].Poses, t + i * 0.37, k, cx, cy, shadows);
        }
    }

    private static void Animal(UiPainter p, Sheet sheet, string[] poses, double t, int k, int cx, int cy, bool shadow)
    {
        poses ??= sheet.Poses.Where(n => !kPassing.Contains(n)).DefaultIfEmpty(sheet.Poses.First()).ToArray();
        // each pose its time: a walk goes on for a while, a look lasts a second
        double Long(string pose) => sheet.Pose(pose).Length > 1 ? 2.4 : 1.2;
        double at = t % poses.Sum(Long);
        int i = 0;
        while (at >= Long(poses[i]) && i < poses.Length - 1)
            at -= Long(poses[i++]);
        var frames = sheet.Pose(poses[i]);
        int frame = frames[(int)(at / Beat(poses[i])) % frames.Length];
        if (sheet.Turns > 1)
            frame = frame * sheet.Turns + sheet.Turns / 2;   // (seen from above: going left, as the others)
        if (shadow && sheet.Turns == 1 && poses[i] != "fly")
            Shadow(p, cx, cy + sheet.H * k / 2, sheet.W * 6 / 10, k);
        // (of the great shadow, only the shadow)
        p.Image(sheet.Name == "greatshadow" ? sheet.Shape : sheet.Image, frame, new Rectangle(cx - sheet.W * k / 2, cy - sheet.H * k / 2, sheet.W * k, sheet.H * k));
    }

    // On the ground under its feet: three rows of dark pixels.
    private static void Shadow(UiPainter p, int cx, int feet, int w, int k)
    {
        for (int row = -2; row <= 0; row++)
        {
            int half = (w - (row == -1 ? 0 : 4)) / 2;
            p.Fill(new Rectangle(cx - half * k, feet + row * k, half * 2 * k, k), Color.Black * 0.28f);
        }
    }

    private static double Beat(string pose) => pose switch
    {
        "fly" or "run" or "trot" => 0.09, "sleep" or "glow" or "bask" => 0.6, "wag" or "wave" => 0.16, "croak" => 0.3, _ => 0.15,
    };

    // ---- the ground of its land, as the player's own game draws it

    /// <summary>A ground: an area whose colors it has, its plain tile, another strewn here and there (0: none), and the
    /// light on it (each color, out of 256).</summary>
    private sealed record Land(AreaId Area, int Tile, int Strewn = 0, int R = 256, int G = 256, int B = 256)
    {
        public ModImage Plain, Other;
        public bool Water, Snow;
    }

    private static readonly Land
        Meadow = new((AreaId)0x2c, 0x34, 0x35), Lake = new((AreaId)0x35, 0x2cd) { Water = true }, Sand = new((AreaId)0x30, 0xc6),
        Rock = new((AreaId)0x43, 0x34, 0, 300, 290, 270), Snowy = new((AreaId)0x2c, 0x34) { Snow = true },
        Night = new((AreaId)0x2c, 0x34, 0x35, 104, 122, 170), NightMarsh = new((AreaId)0x35, 0x2cd, 0, 110, 122, 150) { Water = true },
        DarkLand = new((AreaId)0x6c, 0x34, 0x35, 220, 210, 230), DarkLake = new((AreaId)0x75, 0x2cd) { Water = true };

    private static Land LandOf(LifeEvent e) => e.Id switch
    {
        "DesertVultures" or "DesertFox" or "Scorpions" or "DustDevil" or "Gulls" or "ShoreCrabs" => Sand,
        "Chamois" or "MountainEagle" or "Apollos" or "LooseStones" => Rock,
        "SnowHare" or "RobinInWinter" => Snowy,
        "Frogs" or "PondTurtle" => Meadow,
        "MarshLights" => NightMarsh,
        "BlackFish" or "SwampGas" => DarkLake,
        "SnowFromTrees" or "FrostGlitter" => Night,
        _ => e.Family switch { Family.Water => Lake, Family.Night => Night, Family.DarkWorld => DarkLand, _ => Meadow },
    };

    private static void Ground(UiPainter p, Land land, Rectangle box, int k)
    {
        land.Plain ??= Lit(land, land.Tile);
        if (land.Strewn != 0)
            land.Other ??= Lit(land, land.Strewn);
        int side = 16 * k;
        p.Clip(box);
        for (int y = 0; y * side < box.Height; y++)
            for (int x = 0; x * side < box.Width; x++)
                p.Image(land.Other != null && (x * 7 + y * 13 + x * y * 5) % 11 == 3 ? land.Other : land.Plain, 0, new Rectangle(box.X + x * side, box.Y + y * side, side, side));
        p.Clip(null);
    }

    private static ModImage Lit(Land land, int tile)
    {
        var px = (uint[])Game.Graphics.TilePixels(land.Area, tile, false).Clone();   // (the game keeps its own)
        for (int i = 0; i < px.Length; i++)
        {
            uint c = px[i];
            int r = (int)(c & 255) * land.R >> 8, g = (int)(c >> 8 & 255) * land.G >> 8, b = (int)(c >> 16 & 255) * land.B >> 8;
            if (land.Snow)   // (the grass under it: a few cold specks)
                (r, g, b) = i % 37 == 5 || i % 53 == 11 ? (176, 200, 224) : (208, 224, 240);
            px[i] = Art.Rgb(Math.Min(r, 255), Math.Min(g, 255), Math.Min(b, 255));
        }
        return new ModImage(16, 16, px);
    }
}
