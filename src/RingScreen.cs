using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Triforge.Api;
using Triforge.Presentation.Ui;
using Buttons = Triforge.Api.Buttons;

namespace EnhancedInventory;

/// <summary>
/// The ring: Link's items in a circle around him, over the paused and darkened game, in the look of the game's own item
/// menu (<see cref="GameLook"/>: its boxes, its blinking cursor, its letters, its pixels). The chosen item is at the top,
/// its name in a box above it; turn the ring with left / right (the d-pad, the arrows, L / R, the wheel); A, Y, Start or a
/// click puts the chosen item on Y and closes; B / Escape closes without a change. Beside it, in boxes of their own: Link's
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
        public string Name => Mod != null ? Mod.Name.Trim() : Words.NameOf(Item == ItemId.Bottle ? Game.Items.Bottles[Bottle - 1].Name : Game.Items[Item].Name);
        // the title of the name's box: a mod's item says which mod it is of, a bottle its number
        public string Title => Mod != null ? Mod.Mod?.Name ?? Words.Item : Item == ItemId.Bottle ? $"{Words.Bottle} {Bottle}" : Words.Item;
    }

    private readonly List<Entry> _entries = new();
    private readonly int _equipped = -1;
    private int _sel;
    private float _turn;          // the ring's turn now, in entries (eases toward _sel)
    private double _lastTime = -1;
    private Buttons _prevHeld;
    private bool _done;
    private double _movedAt;      // Age at the ring's last turn: the cursor shows at once, then blinks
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
        var on = Game.Items.Equipped;   // the game's item on Y (null while a mod's is)
        var onBottle = Game.Items.EquippedBottle;
        var onMod = Game.Items.Mods.Equipped;
        foreach (var item in Game.Items.YItems)
        {
            if (item.YItem == ItemId.Bottle)
            {
                foreach (var bottle in Game.Items.Bottles.Where(b => b.Content != BottleContent.None))
                {
                    if (onMod == null && onBottle == bottle)
                        _equipped = _entries.Count;
                    _entries.Add(new Entry(ItemId.Bottle, bottle.Number, null));
                }
            }
            else if (item.Has)
            {
                if (onMod == null && on == item)
                    _equipped = _entries.Count;
                _entries.Add(new Entry(item.YItem, 0, null));
            }
        }
        foreach (var m in Game.Items.Mods.Owned)
        {
            if (onMod == m)
                _equipped = _entries.Count;
            _entries.Add(new Entry(ItemId.None, 0, m));
        }
        _sel = Math.Max(0, _equipped);
        _turn = _sel;
        _prevHeld = Game.Controls.Held;   // Start, still held from opening the ring, is not a press
        Game.Sound.PlayEffect(SoundEffect.MenuClose);
    }

    // ---------------------------------------------------------------- input

    public override void Update(UiInput input)
    {
        var held = Game.Controls.Held;
        var pressed = held & ~_prevHeld;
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
        // L / R: the mods' inventory pages (the ring's turn then by the d-pad and the wheel only)
        var pages = Game.Items.Inventory.Pages;
        if (_page > pages.Count)
            _page = 0;
        bool onPages = input.Touch && input.Click && pages.Count > 0 && _pagination.Contains(input.Mouse);
        if (pages.Count > 0 && (input.PrevTab || input.NextTab || onPages))
        {
            int way = input.NextTab || onPages && input.Mouse.X >= _pagination.Center.X ? 1 : -1, count = pages.Count + 1;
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
            int step = (input.Right || input.Down || tabs && input.NextTab ? 1 : 0) - (input.Left || input.Up || tabs && input.PrevTab ? 1 : 0) - input.Wheel;
            if (step != 0)
                Turn(step);
            if (input.MouseMoved && !input.Touch)
                foreach (var (c, r, i) in _hits)
                    if (Vector2.Distance(c, input.Mouse.ToVector2()) <= r && i != _sel)
                        Turn(Nearest(i) - _sel);
            if (input.Click)
            {
                // the nearest item there (they overlap a little when the ring is small)
                var at = input.Mouse.ToVector2();
                var near = _hits.Where(h => Vector2.Distance(h.c, at) <= h.r).OrderBy(h => Vector2.Distance(h.c, at)).ToList();
                if (near.Count > 0)
                    _sel = near[0].i;
                Leave(near.Count > 0);   // (a click beside the ring: no change)
                return;
            }
        }
        if (input.Confirm || (pressed & (Buttons.Y | Buttons.Start)) != 0)
            Leave(n > 0);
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
        _movedAt = Age;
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

    // All of it in the game's pixels: u window pixels each.
    private const int Margin = 6;                         // between the window's edge and the boxes
    private const int NameTilesWide = 18, NameTilesHigh = 4;
    private const int PanelTilesWide = 12;
    private const float Spacing = 23;                     // from an item to the next, along the ring
    private const float LeastRadius = 42;

    private Rectangle _pagination;   // where a finger turns the pages: its left half back, its right half on

    public override void Draw(UiPainter p)
    {
        int u = GameLook.Unit(p);
        double dt = _lastTime < 0 ? 0 : Math.Clamp(p.Time - _lastTime, 0, 0.1);
        _lastTime = p.Time;
        _turn += (_sel - _turn) * (float)Math.Min(1, dt * 14);

        // Opening: the ring comes out of Link, growing and spinning, the boxes from the window's edges; closing: backward.
        float t = _done ? 1 - MathF.Min(1, (float)(Age - _closeAge) / CloseTime) : MathF.Min(1, (float)Age / OpenTime);
        float grow = 1 - (1 - t) * (1 - t) * (1 - t);
        float ease = MathF.Min(1, t * 1.6f);            // the pictures and the dark come a little faster

        p.Fill(new Rectangle(0, 0, p.Width, p.Height), Color.Black * (EnhancedInventoryMod.Darkness / 100f * ease));
        float alpha = p.Alpha;
        p.Alpha = alpha * ease;

        // the pages: the one coming in from the side of the turn, the one before going out the other side
        var pages = Game.Items.Inventory.Pages;
        if (_page > pages.Count)
            _page = 0;
        float slide = _pageAge < 0 ? 1 : MathF.Min(1, (float)(Age - _pageAge) / PageTime);
        slide = 1 - (1 - slide) * (1 - slide) * (1 - slide);
        float inX = _pageWay * (1 - slide) * p.Width, outX = -_pageWay * slide * p.Width;
        bool outgoing = slide < 1 && _fromPage != _page;
        if (outgoing && _fromPage > 0 && _fromPage <= pages.Count)
            DrawPage(p, pages[_fromPage - 1], outX);
        if (_page > 0)
            DrawPage(p, pages[_page - 1], inX);
        if (_page == 0 || outgoing && _fromPage == 0)
            DrawRing(p, _page == 0 ? inX : outX, grow, t >= 1, pages.Count > 0);
        if (pages.Count > 0)
            DrawPagination(p, pages);
        DrawHints(p, pages.Count > 0);
        p.Alpha = alpha;
    }

    // The height the line of the buttons takes at the window's foot (a phone: the Back button's), in window pixels.
    private static float Foot(UiPainter p) => p.Touching ? 64 * p.S : 20 * GameLook.Unit(p);

    // The height the pagination takes at the window's top.
    private static float Head(UiPainter p) => 26 * GameLook.Unit(p);

    // The ring's page: the name's box, the items, the boxes beside them; dx: its slide.
    private void DrawRing(UiPainter p, float dx, float grow, bool open, bool paged)
    {
        int u = GameLook.Unit(p), n = _entries.Count;
        float top = paged ? Head(p) : Margin * u, foot = p.Height - Foot(p);
        float nameHigh = NameTilesHigh * 8 * u, panelWide = (PanelTilesWide * 8 + 2 * Margin) * u;
        bool panel = EnhancedInventoryMod.ShowEquipment;

        // The ring stays whole in the window, under the name's box and clear of the boxes beside it: as near to Link as
        // that lets it be. The boxes are on the side away from him.
        var (lx, ly) = Game.Link.PictureCenter;
        var link = p.GamePoint(lx, ly);
        bool panelRight = link.X < p.Width / 2f;
        float left = panel && !panelRight ? panelWide : 0, right = p.Width - (panel && panelRight ? panelWide : 0);
        float ringTop = top + nameHigh + 2 * u;
        float reach = 17 * u;   // an item with the cursor around it
        float room = MathF.Min(right - left, foot - ringTop) / 2 - reach;
        float full = MathF.Min(MathF.Max(LeastRadius, n * Spacing / MathF.Tau) * u, MathF.Max(room, 16 * u));
        var c = new Vector2(Between(link.X, left + full + reach, right - full - reach),
                            Between(link.Y, ringTop + full + reach, foot - full - reach));

        // the items, the chosen one at the top
        _hits.Clear();
        float spin = -(1 - grow) * MathF.Tau * 0.75f, radius = full * grow;
        Vector2? onY = null;
        int first = (int)MathF.Floor(_turn - n / 2f) + 1;
        for (int k = first; k < first + n; k++)
        {
            int i = Index(k);
            float a = -MathF.PI / 2 + spin + (k - _turn) * MathF.Tau / n * grow;
            var at = c + new Vector2(MathF.Cos(a), MathF.Sin(a)) * radius;
            at.X += dx;
            _hits.Add((at, 11 * u, k));
            GameLook.Draw(p, _entries[i].Icon, at.X - 8 * u, at.Y - 8 * u);
            if (i == _equipped)
                onY = at;
        }
        // the menu's cursor, blinking as the menu's does: 16 frames on, 16 off
        if (n > 0 && open && MathF.Abs(_turn - _sel) < 0.5f && ((int)((Age - _movedAt) * 60) & 16) == 0)
            GameLook.Cursor(p, c.X + dx, c.Y - radius);
        if (onY is { } mark)
            DrawYButton(p, mark.X + 10 * u, mark.Y - 10 * u);

        // the chosen item's name, in its box coming down from the top
        string name = n == 0 ? Words.NoItem : _entries[Index(_sel)].Name;
        string title = n == 0 ? Words.Item : _entries[Index(_sel)].Title;
        int wide = Math.Max(NameTilesWide, (GameLook.Letters(name).Width + 24 + 7) / 8);
        float half = wide * 4 * u;
        float nx = Between(c.X, left + half + 2 * u, right - half - 2 * u) + dx, ny = top - (1 - grow) * (top + nameHigh);
        TitledBox(p, nx - half, ny, wide, NameTilesHigh, GameLook.ItemBox, title);
        GameLook.LettersCentered(p, name, nx, ny + 9 * u);

        if (panel)
        {
            float away = (1 - grow) * panelWide;
            DrawPanel(p, (panelRight ? right + Margin * u + away : Margin * u - away) + dx, top, foot);
        }
    }

    // v kept between two bounds; the middle of them when there is no room between.
    private static float Between(float v, float low, float high) => low > high ? (low + high) / 2 : Math.Clamp(v, low, high);

    // The Y button on the item that is on Y, centered on (x, y).
    private static void DrawYButton(UiPainter p, float x, float y)
    {
        int u = GameLook.Unit(p);
        var button = Game.Graphics.Buttons[Buttons.Y].Picture;
        GameLook.Draw(p, button, x - button.FrameWidth * u / 2f, y - button.FrameHeight * u / 2f);
    }

    // A box of the menu with its title on the frame, as the game's "ITEM".
    private static void TitledBox(UiPainter p, float x, float y, int wide, int high, int palette, string title)
    {
        GameLook.Box(p, x, y, wide, high, palette);
        if (title.Length > wide - 2)
            title = title[..(wide - 2)].TrimEnd();
        GameLook.Draw(p, GameLook.Capitals(title), x + 8 * GameLook.Unit(p), y);
    }

    // Link's equipment, pendants, crystals and counters: a box each, one under the other, from x on.
    private static void DrawPanel(UiPainter p, float x, float top, float foot)
    {
        const int EquipmentHigh = 7, PendantsHigh = 4, CrystalsHigh = 5;
        bool inDungeon = Game.World.CurrentDungeon != null;   // (a row more, for its keys)
        int CountersHigh = inDungeon ? 6 : 5, u = GameLook.Unit(p);
        float high = (EquipmentHigh + PendantsHigh + CrystalsHigh + CountersHigh) * 8 * u;
        float gap = Math.Clamp((foot - top - high) / 3, 0, 4 * u), y = top;
        void Picture(ModImage image, float px, float py) => GameLook.Draw(p, image, x + px * u, y + py * u);

        TitledBox(p, x, y, PanelTilesWide, EquipmentHigh, GameLook.EquipmentBox, Words.Equipment);
        var worn = new[] { Equipment.Sword, Equipment.Shield, Equipment.Armor };
        for (int i = 0; i < worn.Length; i++)
            if (Game.Items[worn[i]].Level > 0 || worn[i] == Equipment.Armor)
                Picture(Game.Items[worn[i]].Icon, 12 + i * 28, 10);
        var owned = new[] { Equipment.Gloves, Equipment.Boots, Equipment.Flippers, Equipment.MoonPearl };
        for (int i = 0; i < owned.Length; i++)
            if (Game.Items[owned[i]].Level > 0)
                Picture(Game.Items[owned[i]].Icon, 10 + i * 20, 30);
        y += EquipmentHigh * 8 * u + gap;

        // (the game's own pictures: in color when Link has them, else their empty places)
        TitledBox(p, x, y, PanelTilesWide, PendantsHigh, GameLook.EquipmentBox, Words.Pendants);
        int at = 0;
        foreach (var pendant in Game.Items.Pendants.OrderBy(q => q.Bit))
            Picture(pendant.Icon, 12 + at++ * 28, 8);
        y += PendantsHigh * 8 * u + gap;

        TitledBox(p, x, y, PanelTilesWide, CrystalsHigh, GameLook.EquipmentBox, Words.Crystals);
        at = 0;
        foreach (var crystal in Game.Items.Crystals.OrderBy(q => q.Bit))
        {
            // two rows, as the game's box (4 then 3)
            Picture(crystal.Icon, at < 4 ? 10 + at * 20 : 20 + (at - 4) * 20, at < 4 ? 10 : 22);
            at++;
        }
        y += CrystalsHigh * 8 * u + gap;

        // the counters, each with the game's own picture of it
        GameLook.Box(p, x, y, PanelTilesWide, CountersHigh, GameLook.EquipmentBox);
        void Counter(ModImage icon, string value, int px, int py)
        {
            Picture(icon, px + (16 - icon.FrameWidth) / 2, py - icon.FrameHeight / 2);
            Picture(GameLook.Capitals(value), px + 17, py - 4);
        }
        Counter(Game.Items.RupeeIcon, Game.Link.Rupees.ToString(), 6, 13);
        Counter(Game.Items.ArrowIcon, Game.Link.Arrows.ToString(), 6, 26);
        if (inDungeon)
            Counter(Game.Items.KeyIcon, Game.Link.Keys.ToString(), 6, 37);
        Counter(Game.Items.BombIcon, Game.Link.Bombs.ToString(), 48, 13);
        Counter(Game.Items.HeartPieceIcon, $"{Game.Link.HeartPieces}/4", 48, 26);
    }

    // A mod's inventory page in a box of the menu's.
    private static void DrawPage(UiPainter p, InventoryPage page, float dx)
    {
        int u = GameLook.Unit(p), tile = 8 * u;
        var view = p.GameView;
        if (p.Touching)   // a phone: the whole screen, whatever the picture's width, from the way back's edge to the other side's
            view = new Rectangle((int)(44 * p.S), view.Y, (int)(p.Width - 88 * p.S), view.Height);
        float top = Head(p), foot = p.Height - Foot(p);
        int wide = Math.Max(3, view.Width / tile), high = Math.Max(3, (int)(foot - top) / tile);
        float x = view.X + (view.Width - wide * tile) / 2 + dx;
        GameLook.Box(p, x, top, wide, high, GameLook.ItemBox);
        try { page.Draw(p, new Rectangle((int)x + tile, (int)top + tile, (wide - 2) * tile, (high - 2) * tile)); }
        catch (Exception ex) { EnhancedInventoryMod.Log?.LogError($"inventory page {page.Title}", ex); }
    }

    // The pagination at the top: the ring first, then the mods' pages; the page's title between the L and R buttons, a mark a page under it.
    private void DrawPagination(UiPainter p, IReadOnlyList<InventoryPage> pages)
    {
        int u = GameLook.Unit(p), count = pages.Count + 1;
        float cx = p.Width / 2f;
        string title = _page == 0 ? Words.ItemsPage : pages[_page - 1].Title;
        float half = MathF.Max(GameLook.Letters(title).Width / 2f + 8, 36) * u;
        GameLook.LettersCentered(p, title, cx, 1 * u);
        GameLook.Draw(p, Game.Items.Inventory.ShoulderButton(Buttons.L), cx - half - 16 * u, 5 * u);
        GameLook.Draw(p, Game.Items.Inventory.ShoulderButton(Buttons.R), cx + half, 5 * u);
        for (int i = 0; i < count; i++)
        {
            float x = MathF.Round(cx + ((i - (count - 1) / 2f) * 8 - 2) * u);
            p.Fill(new Rectangle((int)x - u, 18 * u, 6 * u, 6 * u), Color.Black);
            p.Fill(new Rectangle((int)x, 19 * u, 4 * u, 4 * u), i == _page ? Canvas.Gold : Canvas.Grey);
        }
        _pagination = new Rectangle((int)(cx - half - 24 * u), 0, (int)(2 * half + 48 * u), (int)MathF.Max(26 * u, 44 * p.S));
    }

    // What the buttons do, at the window's foot.
    private void DrawHints(UiPainter p, bool paged)
    {
        int u = GameLook.Unit(p);
        float y = p.Height - Foot(p) + 2 * u, middle = y + 8 * u;
        if (p.Touching)   // (beside the Back button)
        {
            if (_page == 0 && _entries.Count > 0)
                GameLook.LettersCentered(p, Words.Touch, p.Width / 2f, p.Height - 40 * p.S);
            return;
        }
        float x = Margin * u;
        void Hint(string what, params Buttons[] buttons)
        {
            foreach (var button in buttons)
                x += p.GameButton(button, x, middle) + 2 * u;
            var words = GameLook.Letters(what);
            GameLook.Draw(p, words, x + u, y);
            x += (words.Width + 12) * u;
        }
        if (_page == 0 && _entries.Count > 0)
        {
            Hint(Words.Turn, Buttons.Left, Buttons.Right);
            Hint(Words.Take, Buttons.A);
        }
        Hint(Words.Close, Buttons.B);
        if (paged)
            Hint(Words.Pages, Buttons.L, Buttons.R);
    }
}
