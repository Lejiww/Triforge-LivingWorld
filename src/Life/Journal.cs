using Triforge.Api;

namespace LivingWorld.Life;

/// <summary>
/// The player's journal of the world's life, kept with each game file: every life event seen, how often, and when it
/// was first seen. A new page shows a notice; the rare and very rare ones, and how full the journal is, are
/// achievements. Read in its own screen (<see cref="JournalScreen"/>): Options > Mods > Living World > Journal.
/// </summary>
internal static class Journal
{
    /// <summary>A page of the journal: how many times it was seen, and the first time (day of the file, season, hour).</summary>
    public sealed class Page
    {
        public int Count { get; set; }
        public int FirstDay { get; set; }
        public Season FirstSeason { get; set; }
        public double FirstHour { get; set; }
    }

    private static Dictionary<string, Page> s_pages = new();
    private static ModContext s_ctx;
    private const int Naturalist = 5;

    public static void Load(ModContext ctx)
    {
        s_ctx = ctx;
        var a = ctx.Achievements;
        a.Add("JournalFirst", "A first page", "Saw a moment of the world's life and wrote it in the journal.");
        a.Add("Naturalist", "Naturalist", $"Saw {Naturalist} different moments of the world's life.", goal: Naturalist);
        a.Add("JournalFull", "The whole journal", "Saw every moment of the world's life the journal knows.", goal: Director.All.Length);
        foreach (var e in Director.All.Where(e => e.Rarity >= Rarity.Rare))
            a.Add("Saw" + e.Id, e.Name, e.Description, hidden: true);   // (not told before it is seen, as in the journal)
    }

    /// <summary>The file's journal (a game file started or a save state loaded).</summary>
    public static void LoadFile(ModFileData data)
    {
        s_pages = data.Get("Journal", new Dictionary<string, Page>()) ?? new();
        // a journal of the mod's first versions, with a page for each little thing: into the moments that gather them now
        foreach (var m in Director.All.OfType<Moment>())
            foreach (string was in m.Was)
                if (s_pages.Remove(was, out var old))
                {
                    if (!s_pages.TryGetValue(m.Id, out var page))
                        s_pages[m.Id] = page = new Page { FirstDay = old.FirstDay, FirstSeason = old.FirstSeason, FirstHour = old.FirstHour };
                    page.Count += old.Count;
                }
    }

    /// <summary>Into the file's data (the game saves it).</summary>
    public static void Save(ModFileData data) => data.Set("Journal", s_pages);

    public static int Seen => Director.All.Count(e => s_pages.ContainsKey(e.Id));

    public static Page Of(LifeEvent e) => s_pages.TryGetValue(e.Id, out var p) ? p : null;

    /// <summary>The event plays: one more time seen; the first time a new page, its notice and achievements.</summary>
    public static void Saw(LifeEvent e)
    {
        if (s_pages.TryGetValue(e.Id, out var page))
        {
            page.Count++;
            // (a page gathered from an older journal: its achievement, the next time it is seen)
            if (e.Rarity >= Rarity.Rare)
                s_ctx.Achievements["Saw" + e.Id]?.Unlock();
            return;
        }
        Latest = e;
        s_pages[e.Id] = new Page { Count = 1, FirstDay = Game.Time.DayOfSeason, FirstSeason = Game.Time.Season, FirstHour = Game.Time.Hour };
        if (Settings.JournalNotices)
        {
            Game.Ui.Notifications.Show(e.IconImage, 0, "New in the journal", e.Name);
        }
        var a = s_ctx.Achievements;
        a["JournalFirst"]?.Unlock();
        if (a["Naturalist"] is { } n) n.Progress = Math.Min(Naturalist, Seen);
        if (a["JournalFull"] is { } f) f.Progress = Seen;
        if (e.Rarity >= Rarity.Rare)
            a["Saw" + e.Id]?.Unlock();
    }

    /// <summary>The last moment written for the first time since the game was started (its page opens first).</summary>
    public static LifeEvent Latest { get; private set; }
}
