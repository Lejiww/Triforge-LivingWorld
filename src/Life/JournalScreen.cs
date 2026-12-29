using Microsoft.Xna.Framework;
using Triforge.Api;
using Triforge.Presentation.Ui;

namespace LivingWorld.Life;

/// <summary>
/// The journal's screen: on the left every moment of the world's life, by kind, those seen with their picture and how
/// many times, the others as a line to fill; on the right the page of the one chosen - its animals on their own ground,
/// moving as they do in the world, its words, when it was first seen -, or a hint of where to look. Up / down: choose.
/// Left / right (or L / R): the kind before, the next one. Page up / down (Y / X): a page. A click or a finger on a line
/// chooses it. On a phone everything is bigger and the list goes under the finger.
/// </summary>
internal sealed class JournalScreen : ModHdScreen
{
    private sealed record Line(Family Family, LifeEvent Event);   // (no event: the kind's own line)

    private readonly List<Line> _lines = new();
    private readonly List<(int Line, Rectangle Rect)> _rows = new();
    private readonly int _seen = Journal.Seen;
    private int _cursor;
    private float _top, _visible = 10, _rowH = 1;
    private Rectangle _list;
    private double _since = -1;   // when the page shown was opened: its animals begin with their first pose
    private int _page = -1;

    public JournalScreen()
    {
        foreach (var family in Enum.GetValues<Family>())
        {
            _lines.Add(new(family, null));
            _lines.AddRange(Director.All.Where(e => e.Family == family).Select(e => new Line(family, e)));
        }
        _cursor = Math.Max(1, _lines.FindIndex(l => l.Event != null && l.Event == Journal.Latest));
        _top = Math.Max(0, _cursor - 4);
    }

    public override bool MadeForTouch => true;

    // ---- the keys, the controller, the mouse, the fingers

    public override void Update(UiInput input)
    {
        if (input.Back)
        {
            Close();
            return;
        }
        int before = _cursor;
        if (input.Up) Go(_cursor - 1, -1);
        if (input.Down) Go(_cursor + 1, 1);
        if (input.PageUp) Go(Math.Max(1, _cursor - (int)_visible), -1);
        if (input.PageDown) Go(Math.Min(_lines.Count - 1, _cursor + (int)_visible), 1);
        if (input.Left || input.PrevTab) Kind(-1);
        if (input.Right || input.NextTab) Kind(1);
        if (_cursor != before)
        {
            // (its kind's own line with the first one of it)
            int first = _lines[_cursor - 1].Event == null ? _cursor - 1 : _cursor;
            if (first < _top) _top = first;
            if (_cursor > _top + _visible - 1) _top = _cursor - _visible + 1;
        }
        if (input.Wheel != 0 || input.Drag != 0)
            _top = Math.Clamp(_top - input.Wheel * 3 - input.Drag / _rowH, 0, Math.Max(0, _lines.Count - _visible));
        if (input.Click && _list.Contains(input.Mouse))
            foreach (var (line, rect) in _rows)
                if (rect.Contains(input.Mouse) && _lines[line].Event != null)
                {
                    _cursor = line;
                    break;
                }
    }

    // To that line, the next one that is a moment in that direction (round from the last to the first).
    private void Go(int to, int step)
    {
        int n = _lines.Count;
        to = (to % n + n) % n;
        while (_lines[to].Event == null)
            to = ((to + step) % n + n) % n;
        _cursor = to;
    }

    // To the first moment of the kind before or after (back: this kind's first one, when it is not there yet).
    private void Kind(int step)
    {
        int at = _lines.FindLastIndex(_cursor, l => l.Event == null);
        if (step > 0)
            at = _lines.FindIndex(_cursor, l => l.Event == null) is var next and >= 0 ? next : 0;
        else if (_cursor == at + 1)
            at = _lines.FindLastIndex(at == 0 ? _lines.Count - 1 : at - 1, l => l.Event == null);
        Go(at + 1, 1);
        _top = Math.Min(at, Math.Max(0, _lines.Count - _visible));
    }

    // ---- the drawing

    public override void Draw(UiPainter p)
    {
        float S = p.S, M = 44 * S;
        bool low = p.Height < 620 * S;   // (a phone, a Steam Deck's zoomed letters)
        p.Background();
        p.Glow(new Vector2(p.Width * 0.72f, p.Height * 0.4f), 420 * S, 300 * S, new Color(150, 200, 90) * 0.10f);
        float lw = p.Logo(M, low ? 9 * S : 22 * S, low ? 40 * S : 46 * S);
        float titleY = low ? 10 * S : 26 * S;
        p.Text("Journal", M + lw + 22 * S, titleY, UiTheme.Text, UiTextSize.Title);
        p.TextRight($"{_seen} of {Director.All.Length} moments seen", p.Width - M, titleY + 10 * S, UiTheme.Dim);

        float top = (low ? 58 : 100) * S, bottom = p.Height - 64 * S;
        var list = new Rectangle((int)M, (int)top, (int)((p.Width - 2 * M) * 0.42f), (int)(bottom - top));
        var page = new Rectangle(list.Right + (int)(24 * S), (int)top, (int)(p.Width - M - list.Right - 24 * S), (int)(bottom - top));
        p.Panel(list);
        p.Panel(page, UiTheme.Gold);
        DrawList(p, list, S);
        if (_page != _cursor)
            (_page, _since) = (_cursor, p.Time);
        DrawPage(p, page, _lines[_cursor].Event, S, low);

        p.Hints(M, p.Height - 42 * S, ("↑ ↓", "Choose"), ("← →", "Next kind"), ("Page / X Y", "Page"), ("Esc / B", "Back"));
    }

    private void DrawList(UiPainter p, Rectangle panel, float S)
    {
        float pad = 10 * S, rowH = _rowH = 46 * S;
        _list = new Rectangle(panel.X, (int)(panel.Y + pad), panel.Width, (int)(panel.Height - 2 * pad));
        _visible = Math.Max(1, p.Touching ? _list.Height / rowH : (int)(_list.Height / rowH));
        _top = Math.Clamp(p.Touching ? _top : MathF.Ceiling(_top), 0, Math.Max(0, _lines.Count - _visible));
        _rows.Clear();
        if (p.Touching)
            p.Clip(_list);
        for (int i = (int)_top; i < _top + _visible && i < _lines.Count; i++)
        {
            var (family, e) = _lines[i];
            var r = new Rectangle(panel.X + (int)pad, (int)(_list.Y + (i - _top) * rowH), panel.Width - (int)(2 * pad + 12 * S), (int)(rowH - 4 * S));
            float ty = r.Y + (r.Height - p.LineHeight(UiTextSize.Normal)) / 2;
            if (e == null)
            {
                var own = Director.All.Where(x => x.Family == family).ToList();
                float hy = r.Bottom - p.LineHeight(UiTextSize.Large) - 4 * S;
                p.Text(NameOf(family), r.X + 6 * S, hy, UiTheme.Section, UiTextSize.Large);
                p.TextRight($"{own.Count(x => Journal.Of(x) != null)} / {own.Count}", r.Right - 10 * S, hy + 4 * S, UiTheme.Dim);
                p.Fill(new Rectangle(r.X, r.Bottom - 1, r.Width, 1), UiTheme.SectionLine);
                continue;
            }
            _rows.Add((i, r));
            var seen = Journal.Of(e);
            bool here = i == _cursor;
            if (here)
            {
                p.Fill(r, UiTheme.Selection);
                p.Fill(new Rectangle(r.X, r.Y, (int)(3 * S), r.Height), UiTheme.Gold);
            }
            var box = new Rectangle(r.X + (int)(10 * S), r.Y + (int)(2 * S), (int)(46 * S), r.Height - (int)(4 * S));
            if (seen != null)
                Fit(p, e.IconImage, box, 3 * S);
            else
                p.TextCentered("?", box.X + box.Width / 2f, ty, UiTheme.Faint);
            float x = box.Right + 10 * S;
            string right = seen != null ? $"x{seen.Count}" : RarityName(e.Rarity);
            p.Text(p.Ellipsis(seen != null ? e.Name : "? ? ?", r.Right - x - 16 * S - p.Measure(right, UiTextSize.Normal).X, UiTextSize.Normal), x, ty,
                here ? UiTheme.Gold : seen != null ? UiTheme.Text : UiTheme.Faint);
            p.TextRight(right, r.Right - 10 * S, ty, seen != null ? UiTheme.Dim : UiTheme.Faint);
        }
        if (p.Touching)
            p.Clip(null);
        if (_lines.Count > _visible)
        {
            float thumbH = Math.Max(24 * S, _list.Height * _visible / _lines.Count);
            float thumbY = _list.Y + (_list.Height - thumbH) * _top / Math.Max(1, _lines.Count - _visible);
            p.Fill(new Rectangle(panel.Right - (int)(12 * S), _list.Y, (int)(4 * S), _list.Height), UiTheme.BarBack);
            p.Fill(new Rectangle(panel.Right - (int)(12 * S), (int)thumbY, (int)(4 * S), (int)thumbH), UiTheme.Gold * 0.8f);
        }
    }

    private void DrawPage(UiPainter p, Rectangle panel, LifeEvent e, float S, bool low)
    {
        var seen = Journal.Of(e);
        float pad = (low ? 16 : 24) * S, x = panel.X + pad, w = panel.Width - 2 * pad;
        var scene = new Rectangle((int)x, (int)(panel.Y + pad), (int)w, (int)(panel.Height * (low ? 0.4f : 0.54f)));
        if (seen != null)
            JournalPicture.Draw(p, e, scene, p.Time - _since);
        else
        {
            p.Fill(scene, UiTheme.BarBack);
            p.TextCentered("?", scene.X + scene.Width / 2f, scene.Y + scene.Height / 2f - p.LineHeight(UiTextSize.Title), UiTheme.Faint, UiTextSize.Title, 2);
        }

        int edge = Math.Max(1, (int)(2 * S));
        p.Frame(new Rectangle(scene.X - edge, scene.Y - edge, scene.Width + 2 * edge, scene.Height + 2 * edge), UiTheme.GoldDark, edge);

        float y = scene.Bottom + (low ? 8 : 18) * S;
        p.Text(p.Ellipsis(seen != null ? e.Name : "Not seen yet", w, UiTextSize.Title), x, y, seen != null ? UiTheme.Gold : UiTheme.Dim, UiTextSize.Title);
        y += p.LineHeight(UiTextSize.Title) + (low ? 0 : 2 * S);
        float rx = x + p.Text(RarityName(e.Rarity), x, y, RarityColor(e.Rarity)) + 18 * S;
        if (seen != null)
            p.Text(seen.Count == 1 ? "Seen once" : seen.Count == 2 ? "Seen twice" : $"Seen {seen.Count} times", rx, y, UiTheme.Dim);
        y += p.LineHeight(UiTextSize.Normal) + (low ? 6 : 14) * S;
        int lines = Math.Max(1, (int)((panel.Bottom - pad / 2 - y) / p.LineHeight(UiTextSize.Normal)) - (seen != null ? 1 : 0));
        y += p.Paragraph(seen != null ? e.Description : e.Hint, x, y, w, UiTheme.Text, UiTextSize.Normal, lines) + (low ? 2 : 12) * S;
        if (seen != null)
            p.Text(p.Ellipsis($"First seen on day {seen.FirstDay} of {seen.FirstSeason}, at {Time(seen.FirstHour)}", w, UiTextSize.Normal), x, y, UiTheme.Dim);
    }

    /// <summary>A picture in the middle of a box, in whole pixels (at most <paramref name="most"/> times its size).</summary>
    private static void Fit(UiPainter p, ModImage img, Rectangle box, float most)
    {
        if (img == null)
            return;
        float k = Math.Min(most, Math.Min(box.Width / (float)img.FrameWidth, box.Height / (float)img.FrameHeight));
        k = k >= 1 ? MathF.Floor(k) : k;
        int w = (int)(img.FrameWidth * k), h = (int)(img.FrameHeight * k);
        p.Image(img, 0, new Rectangle(box.X + (box.Width - w) / 2, box.Y + (box.Height - h) / 2, w, h));
    }

    private static string NameOf(Family family) => family switch
    {
        Family.Birds => "Birds", Family.Animals => "Animals", Family.Insects => "Insects", Family.Water => "By the water",
        Family.Night => "The night", Family.Plants => "Wind and seasons", _ => "The Dark World",
    };

    private static string RarityName(Rarity r) => r switch
    {
        Rarity.Common => "Common", Rarity.Uncommon => "Uncommon", Rarity.Rare => "Rare", _ => "Very rare",
    };

    private static Color RarityColor(Rarity r) => r switch
    {
        Rarity.Common => UiTheme.Teal, Rarity.Uncommon => UiTheme.Ok, Rarity.Rare => UiTheme.Gold, _ => new Color(0xD6, 0xA8, 0xFF),
    };

    private static string Time(double hour)
    {
        int m = (int)(hour * 60) % (24 * 60);
        return Settings.Clock24 ? $"{m / 60:00}:{m % 60:00}" : $"{(m / 60 % 12 == 0 ? 12 : m / 60 % 12)}:{m % 60:00} {(m < 720 ? "AM" : "PM")}";
    }
}
