using Triforge.Api;

namespace LivingWorld.Life;

/// <summary>What startles the animals besides Link coming near: his sword swung close by, a bomb on the ground or its
/// blast. The birds take off, the animals run, the frogs dive.</summary>
internal static class Disturbance
{
    private static readonly List<(int X, int Y, int R)> s_now = new();
    private static int s_frame = -1, s_lx, s_ly, s_still;

    /// <summary>How near Link may come before he frightens, of what it is when he walks: standing quite still, they forget
    /// him little by little and come much nearer.</summary>
    public static double Shyness
    {
        get
        {
            Update();
            return 1 - 0.6 * Math.Clamp((s_still - 45) / 90.0, 0, 1);
        }
    }

    private static void Update()
    {
        if (s_frame == Game.World.FrameCounter)
            return;
        s_frame = Game.World.FrameCounter;
        s_now.Clear();
        s_still = Math.Abs(Game.Link.X - s_lx) + Math.Abs(Game.Link.Y - s_ly) > 0 || Game.Link.IsSwingingSword ? 0 : s_still + 1;
        (s_lx, s_ly) = (Game.Link.X, Game.Link.Y);
        if (Game.Link.IsSwingingSword)
            s_now.Add((Game.Link.X + 8, Game.Link.Y + 12, 110));
        foreach (var id in new[] { AncillaId.Bomb, AncillaId.BigBombExplosion })
            foreach (var a in Game.Ancillas[id].Instances)
                s_now.Add((a.X + 8, a.Y + 8, id == AncillaId.Bomb ? 90 : 180));
    }

    /// <summary>Something frightening near (x, y) this frame: where it is, else null.</summary>
    public static (int X, int Y)? Near(double x, double y)
    {
        Update();
        foreach (var (dx, dy, r) in s_now)
            if (Math.Abs(dx - x) < r && Math.Abs(dy - y) < r * 0.75)
                return (dx, dy);
        return null;
    }
}
