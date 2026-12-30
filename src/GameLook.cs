using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Triforge.Api;
using Triforge.Presentation.Ui;

namespace EnhancedInventory;

/// <summary>
/// The look of the game's own item menu, for the ring's screen: its boxes, its blinking cursor and its letters, made
/// from the player's game data (the menu's tiles in the colors on the screen now), nothing of them in the mod.
/// Everything is measured in the game's pixels, each drawn as <see cref="Unit"/> x Unit window pixels: always a whole
/// number, so that the pixels stay square and sharp.
/// </summary>
internal static class GameLook
{
    // The colors of the menu's boxes: the HUD palettes the game draws them with.
    public const int ItemBox = 3, EquipmentBox = 2;
    private const int InsideColors = 1;

    // The menu's tiles, by their number in the HUD's graphics.
    private const int Corner = 0xfb, Edge = 0xf9, Side = 0xfc, Inside = 0xf5;
    private const int CursorCorner = 0x60, CursorEdge = 0x61, CursorSide = 0x70;

    // The three sheets of the HUD's graphics: tiles 0-0x7F, 0x80-0xFF, 0x100-0x17F.
    private static readonly int[] kSheets = { 0x6a, 0x6b, 0x69 };
    private static readonly byte[][] s_sheets = new byte[3][];

    private static readonly Dictionary<(int, int, int, int), ModImage> s_boxes = new();
    private static readonly Dictionary<(string, bool), ModImage> s_texts = new();
    private const int MostKept = 200;

    /// <summary>The window pixels of one of the game's pixels, a whole number.</summary>
    public static int Unit(UiPainter p) => Math.Max(1, (int)(p.GameScale + 0.01f));

    /// <summary>A box of the item menu (its frame, black inside), in tiles of 8 x 8; x, y in window pixels.</summary>
    public static void Box(UiPainter p, float x, float y, int tilesWide, int tilesHigh, int palette)
    {
        var key = (tilesWide, tilesHigh, palette, ColorsKey(palette));
        if (!s_boxes.TryGetValue(key, out var box))
        {
            Trim(s_boxes);
            s_boxes[key] = box = MakeBox(tilesWide, tilesHigh, palette);
        }
        Draw(p, box, x, y);
    }

    /// <summary>The cursor of the item menu, a circle of 32 x 32 around a picture of 16 x 16 centered on (cx, cy).</summary>
    public static void Cursor(UiPainter p, float cx, float cy)
    {
        var key = (0, 0, ItemBox, ColorsKey(ItemBox));
        if (!s_boxes.TryGetValue(key, out var cursor))
        {
            Trim(s_boxes);
            s_boxes[key] = cursor = MakeCursor();
        }
        int u = Unit(p);
        Draw(p, cursor, cx - 16 * u, cy - 16 * u);
    }

    /// <summary>A word in the menu's capitals (8 x 8, on black): the boxes' titles, the counters.</summary>
    public static ModImage Capitals(string text) => Kept(text, capitals: true);

    /// <summary>A line in the letters of the game's text box (16 high).</summary>
    public static ModImage Letters(string text) => Kept(text, capitals: false);

    /// <summary>
    /// A line in the text box's letters, centered on cx (window pixels). A text in letters the game's font has not is
    /// written in the engine's.
    /// </summary>
    public static void LettersCentered(UiPainter p, string text, float cx, float y)
    {
        int u = Unit(p);
        var picture = Letters(text);
        if (picture.Width >= text.Length * 2)
            Draw(p, picture, cx - picture.Width * u / 2f, y);
        else
            p.TextCentered(text, cx, y + (16 * u - p.LineHeight(UiTextSize.Normal)) / 2, Color.White, UiTextSize.Normal);
    }

    /// <summary>A picture at the game's size, its top left at x, y (window pixels).</summary>
    public static void Draw(UiPainter p, ModImage image, float x, float y)
    {
        if (image == null)
            return;
        int u = Unit(p);
        p.Image(image, 0, new Rectangle((int)MathF.Round(x), (int)MathF.Round(y), image.FrameWidth * u, image.FrameHeight * u));
    }

    // ---------------------------------------------------------------- made from the game's tiles

    private static ModImage MakeBox(int w, int h, int palette)
    {
        var px = new uint[w * 8 * h * 8];
        for (int ty = 0; ty < h; ty++)
            for (int tx = 0; tx < w; tx++)
            {
                bool left = tx == 0, right = tx == w - 1, top = ty == 0, bottom = ty == h - 1;
                bool side = left || right, edge = top || bottom;
                int tile = side && edge ? Corner : edge ? Edge : side ? Side : Inside;
                Tile(px, w * 8, tx * 8, ty * 8, tile, side || edge ? palette : InsideColors, right, bottom);
            }
        return new ModImage(w * 8, h * 8, px);
    }

    private static ModImage MakeCursor()
    {
        var px = new uint[32 * 32];
        for (int ty = 0; ty < 4; ty++)
            for (int tx = 0; tx < 4; tx++)
            {
                bool side = tx is 0 or 3, edge = ty is 0 or 3;
                if (side || edge)
                    Tile(px, 32, tx * 8, ty * 8, side && edge ? CursorCorner : edge ? CursorEdge : CursorSide, ItemBox, tx >= 2, ty >= 2);
            }
        // (its tiles are black around the circle, for the menu's black: over the game only the circle's own outline stays)
        var circle = new uint[px.Length];
        for (int y = 0; y < 32; y++)
            for (int x = 0; x < 32; x++)
                if (px[y * 32 + x] != 0 && (!IsBlack(px[y * 32 + x]) || Touches(px, x, y)))
                    circle[y * 32 + x] = px[y * 32 + x];
        return new ModImage(32, 32, circle);
    }

    private static bool IsBlack(uint c) => (c & 0xffffff) == 0;

    // A colored pixel beside (x, y).
    private static bool Touches(uint[] px, int x, int y)
    {
        for (int j = Math.Max(0, y - 1); j <= Math.Min(31, y + 1); j++)
            for (int i = Math.Max(0, x - 1); i <= Math.Min(31, x + 1); i++)
                if (px[j * 32 + i] != 0 && !IsBlack(px[j * 32 + i]))
                    return true;
        return false;
    }

    private static void Tile(uint[] px, int width, int x0, int y0, int tile, int palette, bool flipX, bool flipY)
    {
        int part = tile >> 7, n = tile & 0x7f;
        var sheet = s_sheets[part] ??= Game.Graphics.SpriteSheets[(SpriteSheetId)kSheets[part]].Indexes;
        for (int y = 0; y < 8; y++)
            for (int x = 0; x < 8; x++)
            {
                int c = sheet[((n >> 4) * 8 + (flipY ? 7 - y : y)) * 128 + (n & 15) * 8 + (flipX ? 7 - x : x)];
                if (c != 0)
                    px[(y0 + y) * width + x0 + x] = Game.Graphics.ScreenColors[palette * 4 + c];
            }
    }

    private static int ColorsKey(int palette)
    {
        var colors = Game.Graphics.ScreenColors;
        var hash = new HashCode();
        for (int c = 1; c < 4; c++)
        {
            hash.Add(colors[palette * 4 + c]);
            hash.Add(colors[InsideColors * 4 + c]);
        }
        return hash.ToHashCode();
    }

    private static ModImage Kept(string text, bool capitals)
    {
        text ??= "";
        if (!s_texts.TryGetValue((text, capitals), out var picture))
        {
            Trim(s_texts);
            s_texts[(text, capitals)] = picture = capitals ? ModImage.Text(text) : Game.Graphics.Font.Picture(text);
        }
        return picture;
    }

    private static void Trim<TKey>(Dictionary<TKey, ModImage> kept)
    {
        if (kept.Count >= MostKept)
            kept.Clear();
    }
}
