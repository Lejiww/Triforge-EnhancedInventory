using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Triforge.Api;
using Triforge.Presentation.Ui;
using Buttons = Triforge.Api.Buttons;

namespace EnhancedInventory;

/// <summary>
/// The ring: Link's items in a circle that comes out of him, always at the same place, drawn straight on the game (paused and evenly
/// darkened, nothing else behind the items or the texts, so it stays part of the game's picture), the chosen one at the top, larger; turn it with left / right (the d-pad, the arrows, L / R, the wheel); A, Y, Start or a click
/// puts the chosen item on Y and closes; B / Escape closes without a change. With the game's option "Items on L and R", A while L, R or X
/// is held puts it on that button (again: takes it off) and the ring stays open. Beside it: the chosen item's name, Link's
/// equipment, pendants, crystals and counters. With the mods' inventory pages (Modding.Inventory), L / R turn from
/// the ring to them and back, sliding, the pagination at the top. On a phone, for the fingers: an item touched goes on Y, a
/// touch on the pagination's sides turns the pages.
/// </summary>
internal sealed class RingScreen : ModHdScreen
{
    // What the ring holds: a game item (a bottle with its number) or a mod's item.
    private sealed record Entry(ItemId Item, int Bottle, ModItemType Mod)
    {
        public ModImage Icon => Mod?.Icon ?? (Item == ItemId.Bottle ? Game.Items.Bottles[Bottle - 1].Icon : Game.Items[Item].Icon);
        public string Name => Mod != null ? Mod.Name.Trim() : Item == ItemId.Bottle ? Game.Items.Bottles[Bottle - 1].Name : Game.Items[Item].Name;
        public string Detail => Mod != null ? Mod.Mod?.Name ?? "Mod item" : Item == ItemId.Bottle ? $"Bottle {Bottle}" : "";
    }

    private readonly List<Entry> _entries = new();
    // where the chosen item can go: Y, and with the option "Items on L and R" X, L and R too
    private static readonly Buttons[] kOnY = { Buttons.Y }, kOnAll = { Buttons.Y, Buttons.L, Buttons.R, Buttons.X };
    private static Buttons[] Places => Game.Items.HaveButtons ? kOnAll : kOnY;

    private bool _tap;            // L or R held and nothing else pressed since: they turn the ring, or the pages, once let go
    private Buttons _target = Buttons.Y;   // a phone: the button an item touched goes on
    private Buttons _holding;     // the button held now whose item A changes (none: Y's)
    private readonly List<(Rectangle Area, Buttons Button)> _targets = new();
    private int _sel;
    private float _turn;          // the ring's turn now, in entries (eases toward _sel)
    private double _lastTime = -1;
    private Buttons _prevHeld;
    private bool _done;
    private double _closeAge;     // Age when it began to close (the ring going back into Link)
    private static float OpenTime => 0.34f * EnhancedInventoryMod.AnimationTime;
    private static float CloseTime => 0.26f * EnhancedInventoryMod.AnimationTime;
    private readonly List<(Vector2 c, float r, int i)> _hits = new();
    private int _page, _fromPage;  // the page shown (0: the ring, else the mods' inventory pages) and the one before
    private int _pageWay = 1;      // the last turn: +1 (R) or -1 (L)
    private double _pageAge = -1;  // Age at the last turn
    private static float PageTime => 0.22f * EnhancedInventoryMod.AnimationTime;

    public override bool ShowsGame => true;
    // (a mod's page that answers to the controller's buttons keeps them beside it)
    public override bool MadeForTouch => Shown is not { } page || !UsesButtons(page);

    private InventoryPage Shown => _page > 0 && Game.Items.Inventory.Pages is var pages && _page <= pages.Count ? pages[_page - 1] : null;

    private static bool UsesButtons(InventoryPage page) =>
        page.GetType().GetMethod(nameof(InventoryPage.Update), new[] { typeof(Buttons), typeof(Buttons) })?.DeclaringType != typeof(InventoryPage);

    public override bool KeepsSound => true;   // the music goes on, as under the game's own item menu

    public RingScreen()
    {
        foreach (var item in Game.Items.YItems)
        {
            if (item.YItem == ItemId.Bottle)
            {
                foreach (var bottle in Game.Items.Bottles.Where(b => b.Content != BottleContent.None))
                    _entries.Add(new Entry(ItemId.Bottle, bottle.Number, null));
            }
            else if (item.Has)
                _entries.Add(new Entry(item.YItem, 0, null));
        }
        foreach (var m in Game.Items.Mods.Owned)
            _entries.Add(new Entry(ItemId.None, 0, m));
        _sel = Math.Max(0, _entries.FindIndex(e => IsOn(e, Buttons.Y)));
        _turn = _sel;
        _prevHeld = Game.Controls.Held;   // Start, still held from opening the ring, is not a press
        Game.Sound.PlayEffect(SoundEffect.MenuClose);
    }

    private static bool IsOn(Entry e, Buttons button)
    {
        if (e.Mod != null)
            return button == Buttons.Y && Game.Items.Mods.Equipped == e.Mod;
        return e.Item != ItemId.Bottle ? Game.Items.EquippedOn(button) == Game.Items[e.Item]
            // (a bottle put there by the game's own menu is the one in use, whichever it is)
            : Game.Items.EquippedBottleOn(button)?.Number == e.Bottle;
    }

    // ---------------------------------------------------------------- input

    public override void Update(UiInput input)
    {
        var held = Game.Controls.Held;
        var (before, pressed) = (_prevHeld, held & ~_prevHeld);
        _prevHeld = held;
        if (_done)
        {
            if (Age - _closeAge >= CloseTime)
                Close();   // back inside Link: the game goes on
            return;
        }
        if (input.Back)
        {
            Leave(false);
            return;
        }
        // With the items on L and R, those two are also held to choose where the item goes: they turn as they are let go, if
        // nothing was done meanwhile.
        bool prev = input.PrevTab, next = input.NextTab;
        const Buttons LR = Buttons.L | Buttons.R;
        _holding = Buttons.None;
        if (Game.Items.HaveButtons)
        {
            if ((pressed & LR) != 0)
                _tap = (held & ~LR) == 0;
            else if (pressed != 0 || input.Click || input.Wheel != 0)
                _tap = false;
            // (the keyboard's Tab and Page keys turn at once, they are no button of the game)
            prev &= (pressed & LR) == 0;
            next &= (pressed & LR) == 0;
            var left = before & ~held & LR;
            if (_tap && left != 0 && (held & LR) == 0)
            {
                _tap = false;
                (prev, next) = (left == Buttons.L, left != Buttons.L);
            }
            _holding = (held & Buttons.L) != 0 ? Buttons.L : (held & Buttons.R) != 0 ? Buttons.R : (held & (Buttons.X | Buttons.FourthItem)) != 0 ? Buttons.X : Buttons.None;
        }
        // L / R: the mods' inventory pages (the ring's turn then by the d-pad and the wheel only)
        var pages = Game.Items.Inventory.Pages;
        if (_page > pages.Count)
            _page = 0;
        bool onPages = input.Touch && input.Click && pages.Count > 0 && _pagination.Contains(input.Mouse);
        if (pages.Count > 0 && (prev || next || onPages))
        {
            int way = next || onPages && input.Mouse.X >= _pagination.Center.X ? 1 : -1, count = pages.Count + 1;
            _fromPage = _page;
            _page = ((_page + way) % count + count) % count;
            _pageWay = way;
            _pageAge = Age;
            Game.Sound.PlayEffect(SoundEffect.MenuCursor);
            return;
        }
        if (_page > 0)
        {
            if ((pressed & Buttons.Start) != 0)
                Leave(false);
            else
                pages[_page - 1].Update(pressed, held);
            return;
        }
        bool tabs = pages.Count == 0;
        int n = _entries.Count;
        if (n > 0)
        {
            int step = (input.Right || input.Down || tabs && next ? 1 : 0) - (input.Left || input.Up || tabs && prev ? 1 : 0) - input.Wheel;
            if (step != 0)
                Turn(step);
            if (input.MouseMoved && !input.Touch)
                foreach (var (c, r, i) in _hits)
                    if (Vector2.Distance(c, input.Mouse.ToVector2()) <= r && i != _sel)
                        Turn(Nearest(i) - _sel);
            if (input.Click)
            {
                if (_targets.Find(t => t.Area.Contains(input.Mouse)) is { Button: not Buttons.None } target)
                {
                    _target = target.Button;
                    Game.Sound.PlayEffect(SoundEffect.MenuCursor);
                    return;
                }
                // the nearest item there (they overlap a little when the ring is small)
                var at = input.Mouse.ToVector2();
                var near = _hits.Where(h => Vector2.Distance(h.c, at) <= h.r).OrderBy(h => Vector2.Distance(h.c, at)).ToList();
                if (near.Count > 0)
                    _sel = near[0].i;
                var goes = _holding != Buttons.None ? _holding : input.Touch ? _target : Buttons.Y;
                if (near.Count > 0 && goes != Buttons.Y)
                    PutOn(goes);
                else
                    Leave(near.Count > 0);   // (a click beside the ring: no change)
                return;
            }
        }
        if (_holding != Buttons.None && (input.Confirm || (pressed & Buttons.Y) != 0))
            PutOn(_holding);
        else if (input.Confirm || (pressed & (Buttons.Y | Buttons.Start)) != 0)
            Leave(n > 0);
    }

    // The chosen item on X, L or R, or off it when it is there; the ring stays open, for the others.
    private void PutOn(Buttons button)
    {
        if (_entries.Count == 0)
            return;
        var e = _entries[Index(_sel)];
        if (e.Mod == null && IsOn(e, button))
            Game.Items.Unequip(button);
        else if (e.Mod != null || !(e.Item == ItemId.Bottle ? Game.Items.Bottles[e.Bottle - 1].Equip(button) : Game.Items[e.Item].Equip(button)))
        {
            Game.Sound.PlayEffect(SoundEffect.Error);   // (a mod's item: the game has a place for it on Y only)
            return;
        }
        Game.Sound.PlayEffect(SoundEffect.MenuCursor);
    }

    // The entry index i as the nearest turn from the current one (the ring has no end).
    private int Nearest(int i)
    {
        int n = _entries.Count, d = ((i - _sel) % n + n) % n;
        return _sel + (d > n / 2 ? d - n : d);
    }

    private void Turn(int step)
    {
        _sel += step;
        Game.Sound.PlayEffect(SoundEffect.MenuCursor);
    }

    private void Leave(bool equip)
    {
        _done = true;
        _closeAge = Age;
        if (equip && _entries.Count > 0)
        {
            var e = _entries[Index(_sel)];
            if (e.Mod != null)
                Game.Items.Mods.Equip(e.Mod);
            else if (e.Item == ItemId.Bottle)
                Game.Items.Bottles[e.Bottle - 1].Equip();
            else
                Game.Items[e.Item].Equip();
        }
        Game.Sound.PlayEffect(SoundEffect.MenuClose);
    }

    private int Index(int k)
    {
        int n = _entries.Count;
        return n == 0 ? 0 : (k % n + n) % n;
    }

    // ---------------------------------------------------------------- drawing

    private static readonly Color Soft = new(200, 200, 210);   // the texts that matter less, still light

    public override void Draw(UiPainter p)
    {
        float S = p.S;
        double dt = _lastTime < 0 ? 0 : Math.Clamp(p.Time - _lastTime, 0, 0.1);
        _lastTime = p.Time;
        _turn += (_sel - _turn) * (float)Math.Min(1, dt * 14);

        // Opening: the ring comes out of Link, growing and spinning; closing: the same backward, into him.
        float t = _done ? 1 - MathF.Min(1, (float)(Age - _closeAge) / CloseTime) : MathF.Min(1, (float)Age / OpenTime);
        float grow = 1 - (1 - t) * (1 - t) * (1 - t);
        float spin = -(1 - grow) * MathF.Tau * 0.75f;   // three quarters of a turn, slowing down as it opens
        float ease = MathF.Min(1, t * 1.6f);            // the items, texts and dark fade in a little faster

        // A wheel: every item on it, always in sight (it grows with their number), the chosen one at the "home" place.
        int n = _entries.Count, shown = Math.Max(n, 1);
        float slot = 30 * S, big = 40 * S;
        float full = MathF.Max(MathF.Max(124 * S, 44 * p.GameScale), shown * (2 * slot + 8 * S) / MathF.Tau);
        float stepAngle = MathF.Tau / shown;

        // The ring is always at the same place, whole, in the middle of the window (past the equipment, always on the left, when the
        // window is narrow); it comes out of Link, and goes back into him.
        var (lx, ly) = Game.Link.PictureCenter;
        var link = p.GamePoint(lx, ly);
        s_top = Game.Items.Inventory.Pages.Count > 0 ? 58 * S : 8 * S;   // the chosen item's name below the pagination
        float words = p.LineHeight(UiTextSize.Large) + p.LineHeight(UiTextSize.Small) + 10 * S, side = big + 8 * S;
        float left = EnhancedInventoryMod.ShowEquipment ? PanelWidth(S) : 0, high = p.Height - 44 * S - s_top - words;
        float radius = MathF.Min(full, MathF.Min(high, p.Width - left) / 2 - side);
        var place = new Vector2(MathF.Max(p.Width / 2f, left + side + radius), s_top + words + high / 2);
        var c = Vector2.Lerp(link, place, grow);
        const float home = -MathF.PI / 2;
        radius *= grow;

        // the game darkened evenly: the white texts stand out on it, nothing else behind the ring or the texts
        p.Fill(new Rectangle(0, 0, p.Width, p.Height), Color.Black * (EnhancedInventoryMod.Darkness / 100f * ease));

        // the pages: the one coming in from the side of the turn, the one before going out the other side
        var pages = Game.Items.Inventory.Pages;
        if (_page > pages.Count)
            _page = 0;
        float slide = _pageAge < 0 ? 1 : MathF.Min(1, (float)(Age - _pageAge) / PageTime);
        slide = 1 - (1 - slide) * (1 - slide) * (1 - slide);
        float inX = _pageWay * (1 - slide) * p.Width, outX = -_pageWay * slide * p.Width;
        bool outgoing = slide < 1 && _fromPage != _page;
        if (outgoing && _fromPage > 0 && _fromPage <= pages.Count)
            DrawPage(p, pages[_fromPage - 1], outX, ease);
        if (_page > 0)
            DrawPage(p, pages[_page - 1], inX, ease);
        if (_page != 0 && !(outgoing && _fromPage == 0))
        {
            DrawPagination(p, pages, ease);
            if (!p.Touching)
                Hints(p, ease, ("Pages", new[] { Buttons.L, Buttons.R }), ("Close", new[] { Buttons.B }));
            return;
        }
        // the ring, sliding as a page (and fading: its texts stay in the window)
        float dx = _page == 0 ? inX : outX;
        c.X += dx;
        float ringAlpha = p.Alpha;
        p.Alpha = ringAlpha * (_page == 0 ? slide : 1 - slide);

        _hits.Clear();
        var dir = new Vector2(MathF.Cos(home), MathF.Sin(home));
        if (n == 0)
        {
            NameAt(p, c + dir * (radius + 12 * S), dir, "No item yet", "", ease);
        }
        else
        {
            // the slots, the one at the top (the chosen one) drawn last, over its neighbours
            var order = new List<(float depth, int k)>();
            int first = (int)MathF.Floor(_turn - n / 2f) + 1;
            for (int k = first; k < first + n; k++)
                order.Add((MathF.Abs(k - _turn), k));
            order.Sort((x, y) => y.depth.CompareTo(x.depth));
            foreach (var (depth, k) in order)
            {
                int i = Index(k);
                float a = home + spin + (k - _turn) * stepAngle * grow;
                var at = c + new Vector2(MathF.Cos(a), MathF.Sin(a)) * radius;
                float near = MathF.Max(0, 1 - depth);       // 1 at the home place
                float r = (slot + (big - slot) * near) * (0.25f + 0.75f * grow);
                bool chosen = Index(_sel) == i && depth < 0.5f && t >= 1;
                _hits.Add((at, r + 4 * S, k));
                DrawSlot(p, at, r, _entries[i], chosen, near, ease);
            }

            // the chosen item's name beyond it (or under it, inside the ring), straight on the darkened game
            var e = _entries[Index(_sel)];
            string on = string.Join(", ", Places.Where(b => IsOn(e, b)));
            string detail = e.Mod != null && _holding != Buttons.None ? "goes on Y only" : e.Detail + (on.Length > 0 ? (e.Detail.Length > 0 ? "  •  " : "") + "on " + on : "");
            NameAt(p, c + dir * (radius + big + 10 * S), dir, e.Name, detail, ease);
        }

        if (EnhancedInventoryMod.ShowEquipment)
            DrawEquipment(p, dx, ease);
        p.Alpha = ringAlpha;

        if (pages.Count > 0)
            DrawPagination(p, pages, ease);
        _targets.Clear();
        if (p.Touching && n > 0 && Game.Items.HaveButtons)
            Targets(p, ease);
        else if (p.Touching)   // (beside the Back button)
            p.Text(n == 0 ? "" : "Touch an item to put it on Y", 80 * S + p.Measure("Back", UiTextSize.Normal).X + 66 * S, p.Height - 32 * S - p.LineHeight(UiTextSize.Small) / 2, Soft * ease, UiTextSize.Small);
        else if (_holding != Buttons.None)
            Hints(p, ease, ("Turn", new[] { Buttons.Left, Buttons.Right }), (n > 0 && IsOn(_entries[Index(_sel)], _holding) ? $"Take it off {_holding}" : $"Put it on {_holding}", new[] { Buttons.A }));
        else
        {
            var hints = new List<(string, Buttons[])> { ("Turn", new[] { Buttons.Left, Buttons.Right }), ("Use on Y", new[] { Buttons.A }), ("Close", new[] { Buttons.B }) };
            if (Game.Items.HaveButtons)
                hints.Insert(2, ("Use on that one", new[] { Buttons.L, Buttons.R, Buttons.X, kWith, Buttons.A }));
            if (pages.Count > 0)
                hints.Add(("Pages", new[] { Buttons.L, Buttons.R }));
            Hints(p, ease, hints.ToArray());
        }
    }

    // A phone, with the items on L and R: the four buttons beside the Back button, the one chosen takes the item touched.
    private void Targets(UiPainter p, float ease)
    {
        float S = p.S, r = 22 * S, y = p.Height - 32 * S, x = 80 * S + p.Measure("Back", UiTextSize.Normal).X + 66 * S;
        const string said = "Touch an item to put it on";
        p.Text(said, x, y - p.LineHeight(UiTextSize.Small) / 2, Soft * ease, UiTextSize.Small);
        x += p.Measure(said, UiTextSize.Small).X + 12 * S + r;
        foreach (var button in Places)
        {
            bool chosen = button == _target;
            if (chosen)
                Circle(p, new Vector2(x, y), r, 2f * S, Color.White * ease);
            Badge(p, new Vector2(x, y), button, 1.5f * S, chosen ? ease : ease * 0.55f);
            _targets.Add((new Rectangle((int)(x - r), (int)(y - r), (int)(2 * r), (int)(2 * r)), button));
            x += 2 * r + 8 * S;
        }
    }

    // A button's own color on the Super Famicom, a darker rim, its letter in white.
    private static void Badge(UiPainter p, Vector2 at, Buttons button, float S, float ease)
    {
        var (rim, color) = button switch
        {
            Buttons.Y => (new Color(14, 60, 30), new Color(46, 154, 78)), Buttons.X => (new Color(18, 36, 92), new Color(52, 96, 200)),
            _ => (new Color(44, 44, 54), new Color(118, 118, 134)),
        };
        p.Disc(at, 11 * S, rim * ease);
        p.Disc(at, 9.5f * S, color * ease);
        p.Disc(at + new Vector2(-2.5f * S, -2.5f * S), 4.5f * S, new Color(255, 255, 255) * (0.18f * ease));   // a shine
        p.TextCentered(button.ToString(), at.X, at.Y - p.LineHeight(UiTextSize.Small) / 2, Color.White * ease, UiTextSize.Small);
    }

    private const Buttons kWith = Buttons.None;   // ("+": the one after it while one of those before is held)

    // What the buttons do, at the window's foot, each one as it is on the player's own controller.
    private static void Hints(UiPainter p, float ease, params (string What, Buttons[] Buttons)[] hints)
    {
        float S = p.S, x = 28 * S, middle = p.Height - 24 * S;
        foreach (var (what, buttons) in hints)
        {
            foreach (var button in buttons)
                if (button == kWith)
                {
                    p.Text("+", x + 2 * S, middle - p.LineHeight(UiTextSize.Small) / 2, Soft * ease, UiTextSize.Small);
                    x += p.Measure("+", UiTextSize.Small).X + 8 * S;
                }
                else
                    x += p.GameButton(button, x, middle) + 4 * S;
            p.Text(what, x + 4 * S, middle - p.LineHeight(UiTextSize.Small) / 2, Soft * ease, UiTextSize.Small);
            x += p.Measure(what, UiTextSize.Small).X + 28 * S;
        }
    }

    // A mod's inventory page, over the game's picture (its place; a phone: over the screen), on a dark ground in a frame.
    private static void DrawPage(UiPainter p, InventoryPage page, float dx, float ease)
    {
        float saved = p.Alpha;
        p.Alpha = saved * ease;
        var v = p.GameView;
        if (p.Touching)   // a phone: the whole screen, whatever the picture's width, from the way back's edge to the other side's
            v = new Rectangle((int)(44 * p.S), v.Y, (int)(p.Width - 88 * p.S), v.Height);
        int top = (int)(56 * p.S);   // under the pagination
        var area = new Rectangle((int)(v.X + dx), top, v.Width, p.Height - top - (int)((p.Touching ? 64 : 48) * p.S));
        p.Fill(area, new Color(8, 8, 16) * 0.92f);
        p.Frame(area, UiTheme.Gold * 0.6f, 1);
        int m = (int)(8 * p.GameScale);
        try { page.Draw(p, new Rectangle(area.X + m, area.Y + m, area.Width - 2 * m, area.Height - 2 * m)); }
        catch (Exception ex) { EnhancedInventoryMod.Log?.LogError($"inventory page {page.Title}", ex); }
        p.Alpha = saved;
    }

    private Rectangle _pagination;   // where a finger turns the pages: its left half back, its right half on

    // The pagination at the top: the ring first, then the mods' pages.
    private void DrawPagination(UiPainter p, IReadOnlyList<InventoryPage> pages, float ease)
    {
        var titles = new List<string> { "Items" };
        foreach (var page in pages)
            titles.Add(page.Title);
        Game.Items.Inventory.DrawPagination(p, p.Width / 2f, 30 * p.S, 2 * p.S, _page, titles, ease);
        _pagination = new Rectangle((int)(p.Width / 2f - 200 * p.S), 0, (int)(400 * p.S), (int)(58 * p.S));
    }

    // The chosen item's name (and its detail under it) from a point on, kept in the window: above it when dir points up,
    // below it when down.
    private static void NameAt(UiPainter p, Vector2 at, Vector2 dir, string name, string detail, float ease)
    {
        float S = p.S, lh = p.LineHeight(UiTextSize.Large), dh = detail.Length > 0 ? p.LineHeight(UiTextSize.Small) : 0;
        float w = MathF.Max(p.Measure(name, UiTextSize.Large).X, detail.Length > 0 ? p.Measure(detail, UiTextSize.Small).X : 0);
        float h = lh + dh;
        float top = dir.Y < 0 ? at.Y - h : at.Y;
        float cx = Math.Clamp(at.X, w / 2 + 12 * S, Math.Max(w / 2 + 12 * S, p.Width - w / 2 - 12 * S));
        top = Math.Clamp(top, s_top, Math.Max(s_top, p.Height - h - 44 * S));
        p.TextCentered(name, cx, top, Color.White * ease, UiTextSize.Large);
        if (detail.Length > 0)
            p.TextCentered(detail, cx, top + lh, Soft * ease, UiTextSize.Small);
    }

    private static void DrawSlot(UiPainter p, Vector2 at, float r, Entry e, bool chosen, float near, float ease)
    {
        float S = p.S;
        // nothing behind the picture: only a thin white circle around the chosen one, beating softly
        if (chosen)
        {
            float pulse = 0.5f + 0.5f * MathF.Sin((float)p.Time * 4);
            Circle(p, at, r, 2f * S, Color.White * ((0.6f + 0.4f * pulse) * ease));
        }

        // the picture, sharp and as large as in the game, one step more for the chosen one
        int unit = Math.Max(1, (int)(p.GameScale + 0.01f)), px = 16 * Math.Max(1, Math.Min(near > 0.5f ? unit + 1 : unit, (int)(r * 1.7f) / 16));
        var icon = e.Icon;
        if (icon != null)
            p.Image(icon, 0, new Rectangle((int)(at.X - px / 2f), (int)(at.Y - px / 2f), px, px));

        // the buttons it is on, one beside the other round its corner
        int badges = 0;
        foreach (var button in Places)
            if (IsOn(e, button))
            {
                float angle = -MathF.PI / 4 + badges++ * MathF.Max(0.6f, 22 * S / r);
                Badge(p, at + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * r * 1.02f, button, S, ease);
            }
    }

    private static float s_top;   // the highest a text may go (under the pagination)

    private static float PanelWidth(float S) => (286 + 28) * S;

    // Link's equipment, pendants, crystals and counters: a column always on the left, dx: the ring's slide.
    private static void DrawEquipment(UiPainter p, float dx, float ease)
    {
        float S = p.S, w = 286 * S;
        float x = 28 * S + dx;
        // (a phone, low for the size of its letters: no titles, the counters three a row; the Back button is under it)
        bool phone = p.Height < 620 * S;
        // no box: the texts straight on the darkened game
        float tx = x + 18 * S, ty = (phone ? 16 : 44) * S;

        p.Text(Game.World.Name.ToUpperInvariant(), tx, ty, Soft * ease, UiTextSize.Small);
        ty += p.LineHeight(UiTextSize.Small) + 10 * S;

        void Title(string text)
        {
            if (phone)
                return;
            p.Text(text, tx, ty, Color.White * ease, UiTextSize.Normal);
            ty += p.LineHeight(UiTextSize.Normal) + 4 * S;
        }
        Title("Equipment");
        foreach (var eq in new[] { Equipment.Sword, Equipment.Shield, Equipment.Armor, Equipment.Gloves, Equipment.Boots,
                                   Equipment.Flippers, Equipment.MoonPearl })
        {
            int level = Game.Items[eq].Level;
            if (level == 0 && eq is not (Equipment.Sword or Equipment.Shield or Equipment.Armor))
                continue;
            int size = Math.Max(16, (int)(34 * S) / 16 * 16);
            if (level > 0 || eq == Equipment.Armor)
                p.Image(Game.Items[eq].Icon, 0, new Rectangle((int)tx, (int)ty, size, size));
            p.Text(Game.Items[eq].Name, tx + size + 12 * S, ty + (size - p.LineHeight(UiTextSize.Normal)) / 2,
                   (level > 0 || eq == Equipment.Armor ? Color.White : Soft * 0.55f) * ease);
            ty += size + 2 * S;
        }

        ty += 8 * S;
        // pendants and crystals: the game's own pictures (in color when owned, else their empty places)
        int k2 = Math.Max(1, (int)(2 * S + 0.25f));   // whole-pixel enlargement
        Title("Pendants");
        var pendants = Game.Items.Pendants.OrderBy(q => q.Bit).ToList();   // the game's box's order
        for (int i = 0; i < 3; i++)
            p.Image(pendants[i].Icon, 0, new Rectangle((int)(tx + i * (16 * k2 + 10 * S)), (int)ty, 16 * k2, 16 * k2));
        ty += 16 * k2 + 12 * S;

        Title("Crystals");
        var crystals = Game.Items.Crystals.OrderBy(q => q.Bit).ToList();   // the game's box's order
        for (int i = 0; i < 7; i++)
        {
            // two rows, as the game's box (4 then 3)
            float cx = tx + (i < 4 ? i : i - 4 + 0.5f) * (16 * k2 + 8 * S), cy = ty + (i < 4 ? 0 : 8 * k2 + 6 * S);
            p.Image(crystals[i].Icon, 0, new Rectangle((int)cx, (int)cy, 16 * k2, 8 * k2));
        }
        ty += 16 * k2 + 6 * S + 8 * S;

        // the counters, side by side, each with the game's own picture of it (the HUD's, the item menu's heart)
        int cols = phone ? 3 : 2;
        float rowH = 16 * k2 + 6 * S, colW = (w - (phone ? 0 : 36) * S) / cols;
        int n = 0;
        void Counter(ModImage icon, int iw, int ih, string value)
        {
            float cx = tx + n % cols * colW, cy = ty + n / cols * rowH;
            p.Image(icon, 0, new Rectangle((int)(cx + (16 - iw) * k2 / 2f), (int)(cy + (16 - ih) * k2 / 2f), iw * k2, ih * k2));
            p.Text(value, cx + 16 * k2 + (phone ? 6 : 10) * S, cy + (16 * k2 - p.LineHeight(UiTextSize.Normal)) / 2, Color.White * ease);
            n++;
        }
        Counter(Game.Items.RupeeIcon, 8, 8, Game.Link.Rupees.ToString());
        Counter(Game.Items.BombIcon, 16, 8, Game.Link.Bombs.ToString());
        Counter(Game.Items.ArrowIcon, 16, 8, Game.Link.Arrows.ToString());
        if (Game.World.CurrentDungeon != null)
            Counter(Game.Items.KeyIcon, 8, 8, Game.Link.Keys.ToString());
        Counter(Game.Items.HeartPieceIcon, 16, 16, $"{Game.Link.HeartPieces} / 4");
    }

    // A thin circle, as short lines.
    private static void Circle(UiPainter p, Vector2 c, float r, float width, Color color)
    {
        int seg = Math.Clamp((int)(r / 3), 24, 160);
        var prev = c + new Vector2(r, 0);
        for (int i = 1; i <= seg; i++)
        {
            float a = i * MathF.Tau / seg;
            var next = c + new Vector2(MathF.Cos(a), MathF.Sin(a)) * r;
            p.Line(prev, next, width, color);
            prev = next;
        }
    }
}
