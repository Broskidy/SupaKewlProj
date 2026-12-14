using System.Collections.Generic;
using UnityEngine;

// The Piano Tiles board, drawn as pixel art at the same pixel size as the
// game's sprites (24 pixels per unit), copied from the Piskel drawing
// "piano tile offbeat": a pink board with thin white lines between the
// columns, and black tiles with a white outline and one cut pixel at each
// corner. A long (hold) tile is one tall black tile with a yellow diamond
// in its head and a dotted yellow line going up.
//
// The stage player shows it when an arena change has "Piano Board" ticked
// and hides it again at the next arena change.
public class OffbeatPianoBoard : MonoBehaviour
{
    public enum TileLook
    {
        Black,
        Landed,
        Missed,
        Flash        // the white flash for the first instant after landing
    }

    // Pixels per world unit: the same as the sprites.
    private const float PixelsPerUnit = 24f;

    // Behind the attacks (which are at -1) and the arena borders.
    private const int PaperOrder = -20;

    // Colours, taken from the drawing.
    private static readonly Color32 BoardPink = new Color32(220, 107, 224, 255);
    private static readonly Color32 StripePink = new Color32(228, 130, 232, 255);
    private static readonly Color32 LineWhite = new Color32(255, 255, 255, 255);
    private static readonly Color32 TileBlack = new Color32(0, 0, 0, 255);
    private static readonly Color32 HoldYellow = new Color32(230, 239, 0, 255);

    private SpriteRenderer paper;
    private Texture2D paperTexture;
    private Sprite paperSprite;

    private readonly Dictionary<TileLook, Sprite> tileSprites =
        new Dictionary<TileLook, Sprite>();
    private readonly List<Object> owned = new List<Object>();
    private readonly Dictionary<string, Sprite> sparkSprites =
        new Dictionary<string, Sprite>();
    private Sprite beamSprite;

    private Vector2 min;
    private Vector2 max;
    private int columns = 4;
    private int rows = 4;
    private bool shown;
    private int tileW;
    private int tileH;

    public bool IsShown { get { return shown; } }
    public int Columns { get { return columns; } }
    public Vector2 Min { get { return min; } }
    public Vector2 Max { get { return max; } }
    public float ColumnWidth { get { return (max.x - min.x) / columns; } }
    public float RowHeight { get { return (max.y - min.y) / rows; } }

    public static OffbeatPianoBoard Create()
    {
        GameObject go = new GameObject("Offbeat Piano Board");
        OffbeatPianoBoard board = go.AddComponent<OffbeatPianoBoard>();
        board.Build();
        board.Hide();
        return board;
    }

    private void Build()
    {
        GameObject p = new GameObject("Paper");
        p.transform.SetParent(transform, false);
        paper = p.AddComponent<SpriteRenderer>();
        paper.sortingOrder = PaperOrder;
    }

    void OnDestroy()
    {
        foreach (Object o in owned)
            if (o != null) Destroy(o);
    }

    // X of the middle of a column (0 = leftmost).
    public float ColumnCentreX(int column)
    {
        return min.x + (column + 0.5f) * ColumnWidth;
    }

    // The size a tile is drawn at: the cell, less a 2 pixel gap all round so
    // the grey lines stay visible.
    public Vector2 TileWorldSize
    {
        get { return new Vector2(tileW / PixelsPerUnit, tileH / PixelsPerUnit); }
    }

    public Sprite TileSprite(TileLook look)
    {
        Sprite s;

        if (tileSprites.TryGetValue(look, out s) && s != null)
            return s;

        s = MakeTile(look);
        tileSprites[look] = s;
        return s;
    }

    public enum SparkColour
    {
        Pink,
        White,
        Red,
        Ember
    }

    // Pixel-art sparkles for the landing burst: plus-shaped stars (7, 5 and 3
    // pixels across) and little square dots. Drawn with hard pixels, and
    // they get smaller by swapping to the next size down, never by scaling.
    public Sprite Spark(int size, SparkColour colour, bool dot)
    {
        string key = (dot ? "dot" : "star") + size + "_" + colour;
        Sprite s;

        if (sparkSprites.TryGetValue(key, out s) && s != null)
            return s;

        Color32 main, core;

        switch (colour)
        {
            case SparkColour.White:
                main = new Color32(255, 255, 255, 255);
                core = new Color32(255, 190, 238, 255);
                break;

            case SparkColour.Red:
                main = new Color32(240, 50, 50, 255);
                core = new Color32(255, 200, 150, 255);
                break;

            case SparkColour.Ember:
                main = new Color32(150, 20, 20, 255);
                core = new Color32(240, 50, 50, 255);
                break;

            default:
                main = new Color32(255, 26, 184, 255);
                core = new Color32(255, 255, 255, 255);
                break;
        }

        Color32[] px = new Color32[size * size];
        int mid = size / 2;

        for (int ty = 0; ty < size; ty++)
        {
            for (int x = 0; x < size; x++)
            {
                int dx = Mathf.Abs(x - mid);
                int dy = Mathf.Abs(ty - mid);

                bool on;

                if (dot)
                {
                    on = true;
                }
                else
                {
                    // A plus, thickened round the middle:
                    // the arms are 1 pixel thick, the middle 3 x 3.
                    on = (dx == 0 || dy == 0) || (dx <= 1 && dy <= 1 && size >= 5);
                }

                Color32 c = new Color32(0, 0, 0, 0);

                if (on)
                {
                    bool centre = dot ? false : (size >= 7 ? (dx <= 1 && dy <= 1) : (dx == 0 && dy == 0));
                    c = centre ? core : main;
                }

                px[(size - 1 - ty) * size + x] = c;
            }
        }

        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.SetPixels32(px);
        tex.Apply();
        owned.Add(tex);

        s = Sprite.Create(tex, new Rect(0, 0, size, size),
                          new Vector2(0.5f, 0.5f), PixelsPerUnit);
        owned.Add(s);
        sparkSprites[key] = s;
        return s;
    }

    // A column of light that is brightest at the bottom and fades upwards in
    // chunky steps (1 unit wide, 1 unit tall, pivot at the bottom).
    // Number of steps in the beam. The beam sprite is 1 / BeamBands wide.
    public const int BeamBands = 10;

    public Sprite BeamSprite()
    {
        if (beamSprite != null)
            return beamSprite;

        float[] bands = { 1f, 0.92f, 0.8f, 0.68f, 0.56f, 0.44f, 0.33f, 0.22f, 0.13f, 0.06f };
        Color32[] px = new Color32[bands.Length];

        for (int i = 0; i < bands.Length; i++)
            px[i] = new Color32(255, 255, 255, (byte)(bands[i] * 255f));

        Texture2D tex = new Texture2D(1, bands.Length, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.SetPixels32(px);
        tex.Apply();
        owned.Add(tex);

        // PPU the same as the pixel height makes it exactly 1 unit tall.
        beamSprite = Sprite.Create(
            tex, new Rect(0, 0, 1, bands.Length), new Vector2(0.5f, 0f), bands.Length);
        owned.Add(beamSprite);
        return beamSprite;
    }

    public void Show(Vector2 arenaMin, Vector2 arenaMax, int columnCount, int rowCount)
    {
        min = arenaMin;
        max = arenaMax;
        columns = Mathf.Max(1, columnCount);
        rows = Mathf.Max(1, rowCount);
        shown = true;
        gameObject.SetActive(true);

        // New board size means new tile sprites.
        tileSprites.Clear();
        longTiles.Clear();
        sparkSprites.Clear();
        tileW = Mathf.Max(8, Mathf.RoundToInt(ColumnWidth * PixelsPerUnit) - 4);
        tileH = Mathf.Max(8, Mathf.RoundToInt(RowHeight * PixelsPerUnit) - 4);

        BuildPaper();
    }

    public void Hide()
    {
        shown = false;
        gameObject.SetActive(false);
    }

    // ------------------------------------------------------------ drawing

    private void BuildPaper()
    {
        int w = Mathf.RoundToInt((max.x - min.x) * PixelsPerUnit);
        int h = Mathf.RoundToInt((max.y - min.y) * PixelsPerUnit);

        Color32[] px = new Color32[w * h];

        // Row boundaries, in pixels from the TOP of the board.
        int bottomRowTop = Mathf.RoundToInt(h * (rows - 1) / (float)rows);

        for (int ty = 0; ty < h; ty++)
        {
            for (int x = 0; x < w; x++)
            {
                Color32 c = BoardPink;

                // The bottom row (where tiles land): faint lighter stripes.
                if (ty >= bottomRowTop && ((x + ty) / 3) % 2 == 0)
                    c = StripePink;

                px[(h - 1 - ty) * w + x] = c;
            }
        }

        // 1 pixel white lines between the columns and round the edge.
        for (int col = 1; col < columns; col++)
            VLine(px, w, h, Mathf.RoundToInt(col * w / (float)columns), LineWhite);

        VLine(px, w, h, 0, LineWhite);
        VLine(px, w, h, w - 1, LineWhite);
        HLine(px, w, h, 0, LineWhite);
        HLine(px, w, h, h - 1, LineWhite);

        if (paperTexture != null) Destroy(paperTexture);
        if (paperSprite != null) Destroy(paperSprite);

        paperTexture = new Texture2D(w, h, TextureFormat.RGBA32, false);
        paperTexture.filterMode = FilterMode.Point;
        paperTexture.wrapMode = TextureWrapMode.Clamp;
        paperTexture.SetPixels32(px);
        paperTexture.Apply();

        paperSprite = Sprite.Create(
            paperTexture, new Rect(0, 0, w, h),
            new Vector2(0.5f, 0.5f), PixelsPerUnit);

        paper.sprite = paperSprite;

        // Stretch the (whole pixels) texture to the exact arena size.
        Vector2 centre = (min + max) * 0.5f;
        paper.transform.position = new Vector3(centre.x, centre.y, 0f);
        paper.transform.localScale = new Vector3(
            (max.x - min.x) / (w / PixelsPerUnit),
            (max.y - min.y) / (h / PixelsPerUnit), 1f);
    }

    // Lines are in "pixels from the top" so the code above reads naturally.
    private static void VLine(Color32[] px, int w, int h, int x, Color32 c)
    {
        if (x < 0 || x >= w) return;
        for (int y = 0; y < h; y++) px[y * w + x] = c;
    }

    private static void HLine(Color32[] px, int w, int h, int fromTop, Color32 c)
    {
        if (fromTop < 0 || fromTop >= h) return;
        int row = h - 1 - fromTop;
        for (int x = 0; x < w; x++) px[row * w + x] = c;
    }

    // One pixel of a tile: a white outline round a flat fill, with the very
    // corner pixel cut off. y counts up from the bottom of the sprite.
    private static Color32 TilePixel(int x, int y, int w, int h, Color32 fill)
    {
        int dx = Mathf.Min(x, w - 1 - x);
        int dy = Mathf.Min(y, h - 1 - y);

        if (dx == 0 && dy == 0)
            return new Color32(0, 0, 0, 0);

        if (dx == 0 || dy == 0)
            return LineWhite;

        return fill;
    }

    private Sprite MakeSprite(Color32[] px, int w, int h, float pivotY)
    {
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.SetPixels32(px);
        tex.Apply();
        owned.Add(tex);

        Sprite sprite = Sprite.Create(
            tex, new Rect(0, 0, w, h),
            new Vector2(0.5f, pivotY), PixelsPerUnit);
        owned.Add(sprite);
        return sprite;
    }

    private Sprite MakeTile(TileLook look)
    {
        Color32 fill;

        switch (look)
        {
            case TileLook.Landed: fill = new Color32(150, 150, 160, 255); break;
            case TileLook.Flash:  fill = new Color32(255, 255, 255, 255); break;
            case TileLook.Missed: fill = new Color32(200, 28, 28, 255);   break;
            default:              fill = TileBlack;                       break;
        }

        int w = tileW;
        int h = tileH;
        Color32[] px = new Color32[w * h];

        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                px[y * w + x] = TilePixel(x, y, w, h, fill);

        return MakeSprite(px, w, h, 0.5f);
    }

    // A long (hold) tile of `rows` rows: one tall black tile. The yellow
    // diamond sits in the head (the bottom row); a dotted line goes up from
    // it, zigzagging between the two middle columns, and stops 9 pixels short
    // of the top. The sprite's pivot is the middle of the head, so the tile
    // is positioned exactly like a normal one.
    private readonly Dictionary<int, Sprite> longTiles =
        new Dictionary<int, Sprite>();

    public Sprite LongTileSprite(int rows)
    {
        rows = Mathf.Max(2, rows);

        Sprite cached;
        if (longTiles.TryGetValue(rows, out cached) && cached != null)
            return cached;

        int w = tileW;
        int rowPx = tileH + 4;                       // one board row in pixels
        int h = tileH + (rows - 1) * rowPx;
        Color32[] px = new Color32[w * h];

        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                px[y * w + x] = TilePixel(x, y, w, h, TileBlack);

        int left = w / 2 - 1;                        // the two middle columns
        int right = w / 2;
        int cy = tileH / 2 + 1;                      // middle of the diamond

        // The diamond: 8 wide, 7 tall, one pixel thick.
        for (int dy = -3; dy <= 3; dy++)
        {
            int k = 3 - Mathf.Abs(dy);
            px[(cy + dy) * w + (left - k)] = HoldYellow;
            px[(cy + dy) * w + (right + k)] = HoldYellow;
        }

        // The dotted line up from the diamond.
        for (int y = cy + 4; y <= h - 10; y++)
            px[y * w + ((y % 2 == 0) ? left : right)] = HoldYellow;

        Sprite sprite = MakeSprite(px, w, h, (tileH * 0.5f) / h);
        longTiles[rows] = sprite;
        return sprite;
    }
}
