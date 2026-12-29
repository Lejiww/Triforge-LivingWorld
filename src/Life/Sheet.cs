using System.Text.Json;
using Triforge.Api;

namespace LivingWorld.Life;

/// <summary>
/// The pictures of one animal (Content/Life/NAME.png): its frames side by side, all of one size, its feet on their
/// bottom line and its middle in theirs, facing left. Content/Life/poses.json names them: which frames each pose shows
/// in turn (walk, sit, sniff...). What is seen from above (a fish, a lizard, an eagle) has every frame drawn in
/// <see cref="Turns"/> ways, from straight up to straight down, and its middle in the middle of the frame.
/// </summary>
internal sealed class Sheet
{
    private sealed class Entry
    {
        public int W { get; set; }
        public int H { get; set; }
        public int Turns { get; set; } = 1;
        public Dictionary<string, int[]> Poses { get; set; } = new();
    }

    private static readonly Dictionary<string, Sheet> s_all = new();

    public readonly string Name;
    public readonly ModImage Image;
    public readonly int W, H;
    /// <summary>In how many ways its frames are turned (1: it is seen from the side).</summary>
    public readonly int Turns;
    private readonly Dictionary<string, int[]> _poses;
    private readonly int[] _first;
    private ModImage _icon, _mirror, _shape;
    private uint _mirrorOf;
    private ModImage[] _faded;
    private readonly Dictionary<uint, ModImage> _tinted = new();

    private Sheet(string name, ModImage image, Entry e)
    {
        (Name, Image, W, H, Turns, _poses) = (name, image, e.W, e.H, Math.Max(1, e.Turns), e.Poses);
        _first = _poses.Values.First();
    }

    /// <summary>Every animal's pictures, read as the mod loads (one missing or broken: its moments do not come).</summary>
    public static void LoadAll(ModContext ctx)
    {
        s_all.Clear();
        string list = ctx.PathOf("Content/Life/poses.json");
        if (!File.Exists(list))
            return;
        var entries = JsonSerializer.Deserialize<Dictionary<string, Entry>>(File.ReadAllText(list), new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        int n = 0;
        foreach (var (name, e) in entries)
        {
            ctx.Progress("Animals", n++, entries.Count);
            try { s_all[name] = new Sheet(name, ctx.LoadImage($"Content/Life/{name}.png", e.W, e.H), e); }
            catch (Exception ex) { ctx.LogError($"Content/Life/{name}.png could not be read", ex); }
        }
    }

    /// <summary>The game's own pictures of one of its sprites, under the poses given (each a list of its frames): a village's
    /// cuccos, a fairy, drawn as the player's own game data has them. None without them.</summary>
    public static void FromGame(string name, SpriteId id, Dictionary<string, int[]> poses)
    {
        var frames = poses.Values.SelectMany(p => p).Distinct().ToDictionary(g => g, g => Game.Sprites[id].Pictures.Frame(g));
        if (frames.Values.Any(f => f == null))
            return;
        // the sprites' place is 8 pixels left of their middle, their feet 16 below it
        int left = frames.Values.Max(f => f.OriginX + 8), right = frames.Values.Max(f => f.Image.Width - f.OriginX - 8), up = frames.Values.Max(f => f.OriginY + 16);
        int w = Math.Max(left, right) * 2, h = up;
        var order = frames.Keys.ToList();
        var img = ModImage.Compose(w * order.Count, h, order.Select((g, i) =>
        {
            var f = frames[g];
            return (f.Image, 0, 0, f.Image.Width, Math.Min(f.Image.Height, h - (up - 16 - f.OriginY)), i * w + w / 2 - 8 - f.OriginX, up - 16 - f.OriginY, false, false);
        }).ToArray());
        s_all[name] = new Sheet(name, new ModImage(img.Width, img.Height, img.GetPixels(), w, h),
            new Entry { W = w, H = h, Poses = poses.ToDictionary(p => p.Key, p => p.Value.Select(v => order.IndexOf(v)).ToArray()) });
    }

    public static Sheet Get(string name)
    {
        if (s_all.TryGetValue(name, out var sheet))
            return sheet;
        // the game's own cuccos and fairies, the first time they are wanted (its pictures are read from its data)
        if (name == "cucco") FromGame(name, SpriteId.Cucco, new() { ["stand"] = new[] { 0 }, ["walk"] = new[] { 0, 1 }, ["peck"] = new[] { 0 } });
        else if (name == "fairy") FromGame(name, SpriteId.Fairy, new() { ["fly"] = new[] { 0, 1 } });
        return s_all.GetValueOrDefault(name);
    }

    public static IEnumerable<string> Names => s_all.Keys;

    /// <summary>The names of its poses, its first one first.</summary>
    public IEnumerable<string> Poses => _poses.Keys;

    public bool Has(string pose) => _poses.ContainsKey(pose);

    /// <summary>The frames of a pose (its first pose's when it has none of that name).</summary>
    public int[] Pose(string pose) => _poses.TryGetValue(pose, out var p) ? p : _first;

    private int Columns => Image.Width / W;

    /// <summary>Its picture alone, cut to what is drawn (the journal's notice).</summary>
    public ModImage Icon => _icon ??= Math.Max(W, H) < 7 ? Handful() : Turns == 1 ? Cut(_first[0]) : Wider(Cut(_first[0] * Turns), Cut(_first[0] * Turns + Turns / 2));

    /// <summary>Things too small to be a picture alone (petals, seeds): a few of them, scattered.</summary>
    private ModImage Handful()
    {
        const int side = 14;
        var from = Image.GetPixels();
        var to = new uint[side * side];
        int frames = Columns * (Image.Height / H);
        foreach (var (f, x, y) in new[] { (0, 1, 8), (1, 7, 1), (0, 8, 9), (3, 2, 2) })
            for (int py = 0; py < H; py++)
                for (int px = 0; px < W; px++)
                {
                    int at = f % frames, tx = x + px, ty = y + py;
                    uint c = from[(at / Columns * H + py) * Image.Width + at % Columns * W + px];
                    if (c >> 24 != 0 && tx < side && ty < side) to[ty * side + tx] = c;
                }
        return new ModImage(side, side, to);
    }

    private static ModImage Wider(ModImage a, ModImage b) => a.Width > b.Width ? a : b;

    /// <summary>One frame alone without its <paramref name="rows"/> lowest rows (gone down into the ground).</summary>
    public ModImage Without(int frame, int rows) => Image.Crop(frame % Columns * W, frame / Columns * H, W, H - rows);

    /// <summary>One frame alone, cut to what is drawn.</summary>
    public ModImage Cut(int frame)
    {
        var px = Image.GetPixels();
        int fx = frame % Columns * W, fy = frame / Columns * H, x0 = W, y0 = H, x1 = -1, y1 = -1;
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
                if (px[(fy + y) * Image.Width + fx + x] >> 24 != 0)
                    (x0, y0, x1, y1) = (Math.Min(x0, x), Math.Min(y0, y), Math.Max(x1, x), Math.Max(y1, y));
        return x1 < 0 ? Image.Crop(fx, fy, W, H) : Image.Crop(fx + x0, fy + y0, x1 - x0 + 1, y1 - y0 + 1);
    }

    /// <summary>Its image in the water: each frame upside down, broken into the ripples' lines - whole just under it, then
    /// every other row, then a few strokes -, more and more of the water's own color (<paramref name="water"/>).</summary>
    public ModImage Mirror(uint water)
    {
        if (_mirror != null && _mirrorOf == water)
            return _mirror;
        _mirrorOf = water;
        var px = Image.GetPixels();
        var o = new uint[px.Length];
        for (int y = 0; y < Image.Height; y++)
            for (int x = 0; x < Image.Width; x++)
            {
                int row = y % H, from = y - row + (H - 1 - row);
                uint c = px[from * Image.Width + x];
                if (c >> 24 == 0 || row > 9 || row > 2 && row % 2 == 1 || row > 6 && (x >> 1) % 3 == 0)
                    continue;
                o[y * Image.Width + x] = Mix(c, water, 0.5 + row * 0.035);
            }
        return _mirror = new ModImage(Image.Width, Image.Height, o, W, H);
    }

    /// <summary>The same pictures seen through something of that color (a fish under the water's surface).</summary>
    public ModImage Tinted(uint color, double much)
    {
        uint key = color & 0xffffff | (uint)(much * 100) << 24;
        if (!_tinted.TryGetValue(key, out var img))
            _tinted[key] = img = Image.Recolor(c => Mix(c, color, much));
        return img;
    }

    /// <summary>The same pictures fading away: of four parts of their pixels, <paramref name="parts"/> left (1 to 3).</summary>
    public ModImage Faded(int parts)
    {
        _faded ??= new ModImage[4];
        if (_faded[parts] is { } done)
            return done;
        var px = Image.GetPixels();
        var o = new uint[px.Length];
        for (int y = 0; y < Image.Height; y++)
            for (int x = 0; x < Image.Width; x++)
            {
                int cell = (x & 1) + (y & 1) * 2;   // in turn: one corner, the opposite one, the two others
                if ((cell switch { 0 => 0, 3 => 1, 1 => 2, _ => 3 }) < parts)
                    o[y * Image.Width + x] = px[y * Image.Width + x];
            }
        return _faded[parts] = new ModImage(Image.Width, Image.Height, o, W, H);
    }

    /// <summary>Its shadow on the ground, of its own shape: every other pixel of it, dark.</summary>
    public ModImage Shape
    {
        get
        {
            if (_shape != null)
                return _shape;
            var px = Image.GetPixels();
            for (int i = 0; i < px.Length; i++)
                px[i] = px[i] >> 24 != 0 && (i % Image.Width + i / Image.Width & 1) == 0 ? 0xff303030 : 0;
            return _shape = new ModImage(Image.Width, Image.Height, px, W, H);
        }
    }

    private static uint Mix(uint a, uint b, double k)
    {
        if (a >> 24 == 0)
            return a;
        uint o = a & 0xff000000u;
        for (int s = 0; s < 24; s += 8)
            o |= (uint)((a >> s & 0xff) * (1 - k) + (b >> s & 0xff) * k) << s;
        return o;
    }

    /// <summary>Which of its turned frames shows it going the way (<paramref name="vx"/>, <paramref name="vy"/>), and
    /// whether that frame is mirrored (its pictures face left).</summary>
    public (int Turn, bool Flip) Toward(double vx, double vy)
    {
        double down = Math.Atan2(vy, Math.Abs(vx));   // -90 degrees: straight up, 90: straight down
        int half = Turns / 2;
        return (Math.Clamp((int)Math.Round(down / (Math.PI / 2) * half) + half, 0, Turns - 1), vx > 0);
    }
}
