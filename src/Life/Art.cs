using Triforge.Api;

namespace LivingWorld.Life;

/// <summary>
/// The small things made here rather than read from a picture (<see cref="Sheet"/>): the rings and the splashes on the
/// water, the shadows on the ground, a few pixels drawn from rows of letters.
/// </summary>
internal static partial class Art
{
    // 0xAABBGGRR
    public static uint Rgb(int r, int g, int b, int a = 255) => (uint)a << 24 | (uint)b << 16 | (uint)g << 8 | (uint)r;
    public static readonly uint Outline = Rgb(24, 16, 16);

    // A 4 x 4 ordered dither (Bayer): the thresholds a pixel's opacity is held against.
    private static readonly int[] kBayer = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };

    /// <summary>
    /// A picture whose see-through pixels are dithered, as the Super Nintendo's own pictures do it: the game's sprite
    /// layer has no half-transparent pixels (a pixel is drawn or not), so a pixel of opacity a is drawn whole in about
    /// a out of 255 places of a fixed pattern (mist, smoke, a rainbow, a faint wing).
    /// </summary>
    public static ModImage Soft(int w, int h, uint[] px, int frameWidth = 0, int frameHeight = 0)
    {
        var o = new uint[px.Length];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                uint c = px[y * w + x];
                int a = (int)(c >> 24);
                // too faint for a pattern to read as a veil: one pixel in sixteen only shows as rows of dots
                if (a < 48)
                    continue;
                if (a >= 250 || a * 16 > (kBayer[(y & 3) * 4 + (x & 3)] * 2 + 1) * 255 / 2)
                    o[y * w + x] = a == 0 ? 0 : c | 0xff000000u;
            }
        return new ModImage(w, h, o, frameWidth, frameHeight);
    }

    /// <summary>A picture from rows of letters, each letter a color ('.' nothing).</summary>
    public static ModImage Make(string[] rows, Dictionary<char, uint> colors)
    {
        int h = rows.Length, w = rows.Max(r => r.Length);
        var px = new uint[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < rows[y].Length; x++)
                if (colors.TryGetValue(rows[y][x], out uint c))
                    px[y * w + x] = c;
        return Soft(w, h, px);
    }

    private static ModImage[] s_rings;

    public static ModImage[] Rings()
    {
        if (s_rings != null)
            return s_rings;
        s_rings = new ModImage[4];
        for (int n = 0; n < 4; n++)
        {
            int w = 8 + n * 5, h = 4 + n * 2;
            // solid (the sprite layer draws a pixel or not): pale, then the water's own blue as it spreads
            uint col = n < 2 ? Rgb(232, 240, 248) : Rgb(176, 200, 232);
            var px = new uint[w * h];
            double rx = (w - 1) / 2.0, ry = (h - 1) / 2.0;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    double d = Math.Sqrt((x - rx) * (x - rx) / (rx * rx) + (y - ry) * (y - ry) / (ry * ry));
                    if (d > 0.72 && d <= 1.05 && (n < 3 || (x + y) % 2 == 0))
                        px[y * w + x] = col;
                }
            s_rings[n] = new ModImage(w, h, px);
        }
        return s_rings;
    }

    /// <summary>Drawn on the ground itself: over the land's tiles, under every sprite standing there (a foot far above
    /// its own; priority 1 would hide under the overworld's ground tiles).</summary>
    public static void OnGround(ModImage img, int frame, int x, int y, bool flipX = false) =>
        Game.Graphics.DrawWorldStanding(img, frame, x, y, y - 256, 2, flipX);

    /// <summary>A 16 x 16 tile of the land drawn over the one at (x, y), exactly in its place: the SNES shows the land one
    /// line higher than what is drawn as the sprites are (at the same y, it covered the first line of the tile below).</summary>
    public static void OverTile(ModImage img, int x, int y) => OnGround(img, 0, x, y - 1);

    private static readonly Dictionary<(int W, bool Thin), ModImage> s_shades = new();

    /// <summary>The shadow of something <paramref name="wide"/> pixels wide, its feet at (x, y), <paramref name="z"/> pixels
    /// above the ground: every other pixel of a flat oval on the ground, narrower and thinner the higher it is, none past
    /// 150 pixels up.</summary>
    public static void Shade(int x, int y, double z, int wide)
    {
        if (z > 150 || wide <= 0)
            return;
        int w = Math.Max(2, (int)Math.Round(wide * (1 - Math.Min(0.5, z / 180)) / 2) * 2);
        bool thin = z > 60;
        if (!s_shades.TryGetValue((w, thin), out var img))
        {
            int h = Math.Max(2, (int)Math.Round(w * 0.3));
            var px = new uint[w * h];
            for (int yy = 0; yy < h; yy++)
                for (int xx = 0; xx < w; xx++)
                {
                    double dx = (xx - (w - 1) / 2.0) / (w / 2.0), dy = (yy - (h - 1) / 2.0) / (h / 2.0);
                    if (dx * dx + dy * dy <= 1.05 && (thin ? (xx & 1) == 0 && (yy & 1) == 0 : (xx + yy & 1) == 0))
                        px[yy * w + xx] = 0xff303030;
                }
            s_shades[(w, thin)] = img = new ModImage(w, h, px);
        }
        OnGround(img, 0, x - img.Width / 2, y - img.Height / 2);
    }

    private static ModImage[] s_splash;

    /// <summary>Water thrown up where something leaves or goes into it: drops rising and falling, 4 frames.</summary>
    public static ModImage[] Splash() => s_splash ??= new[]
    {
        Make(new[] { "...........", "....w.w....", "..w.www.w..", "...wwwww...", "..lwwwwwl.." }, kSplash),
        Make(new[] { "..w.....w..", ".w..w.w..w.", "...w...w...", "..l.www.l..", ".l.lwwwl.l." }, kSplash),
        Make(new[] { ".w.......w.", "...........", "w..w...w..w", "...........", "l.l.lll.l.l" }, kSplash),
        Make(new[] { "...........", "...........", ".w.......w.", "...........", ".l.l...l.l." }, kSplash),
    };

    private static readonly Dictionary<char, uint> kSplash = new() { ['w'] = Rgb(240, 248, 255, 230), ['l'] = Rgb(184, 216, 240, 170) };

    /// <summary>A splash <paramref name="t"/> frames after something left or went into the water at (x, y) (24 frames in all).</summary>
    public static void SplashAt(int x, int y, int t)
    {
        var img = Splash()[Math.Min(3, t / 6)];
        Game.Graphics.DrawWorld(img, 0, x - img.Width / 2, y - img.Height + 1, 2);
    }

    /// <summary>A ring <paramref name="t"/> frames after something touched the water at (x, y) (36 frames in all).</summary>
    public static void Ring(int x, int y, int t)
    {
        var img = Rings()[Math.Min(3, t / 9)];
        Game.Graphics.DrawWorld(img, 0, x - img.Width / 2, y - img.Height / 2, 1);
    }
}
