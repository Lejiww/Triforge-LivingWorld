using Triforge.Api;

namespace LivingWorld.Life;

/// <summary>
/// The part of the world the player sees: Game.World.View, the screen as the game draws it with the player's own
/// format (the wide sides of the chosen aspect ratio, the extended height). Nothing of the world's life appears or
/// disappears inside it: it comes in from past its edges and is taken away only once wholly past them - its picture,
/// its shadow and the light it casts.
/// </summary>
internal static class Screen
{
    /// <summary>Kept clear of the edges besides the thing's own size: a little more than the game can scroll in a frame.</summary>
    public const int Pad = 24;

    /// <summary>The rectangle (world pixels, from x, y, w by h) is wholly outside the screen, <paramref name="pad"/> past it.</summary>
    public static bool Off(double x, double y, double w, double h, double pad = Pad)
    {
        var v = Game.World.View;
        return x + w < v.X - pad || x > v.X + v.Width + pad || y + h < v.Y - pad || y > v.Y + v.Height + pad;
    }

    /// <summary>A point with something around it of <paramref name="radius"/> (a picture's half size, a light's reach) is
    /// wholly outside the screen.</summary>
    public static bool Off(double x, double y, double radius) => Off(x - radius, y - radius, radius * 2, radius * 2);

    /// <summary>The x just past the screen's edge the wind comes from, <paramref name="by"/> pixels out.</summary>
    public static double Windward(double by)
    {
        var v = Game.World.View;
        return Game.Weather.Wind >= 0 ? v.X - by : v.X + v.Width + by;
    }
}
