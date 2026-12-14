using System.Collections.Generic;
using UnityEngine;

// The Piano Tiles board, drawn as pixel art at the same pixel size as the
// game's sprites (24 pixels per unit): a white board with a faint dither,
// chunky grey grid lines, and a striped "stand here" row along the bottom.
// Tiles are chunky pixel blocks with cut corners and a bevel.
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
        Flash,       // the white flash for the first instant after landing
        BlackHold    // the black head of a long (hold) tile: a yellow diamond in the middle
    }

    // Pixels per world unit: the same as the sprites.
    private const float PixelsPerUnit = 24f;

    // Behind the attacks (which are at -1) and the arena borders.
    private const int PaperOrder = -20;

    // Colours (pixel art, so flat colours and hard edges).
    private static readonly Color32 PaperWhite = new Color32(255, 255, 255, 255);
    private static readonly Color32 PaperDither = new Color32(244, 244, 247, 255);
    private static readonly Color32 StripeGrey = new Color32(226, 226, 232, 255);
    private static readonly Color32 LineGrey = new Color32(150, 150, 162, 255);
    private static readonly Color32 EdgeGrey = new Color32(185, 185, 196, 255);
    private static readonly Color32 HitLine = new Color32(70, 70, 86, 255);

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
                Color32 c = PaperWhite;

                if (ty >= bottomRowTop)
                {
                    // The bottom row (where tiles land): diagonal stripes.
                    if (((x + ty) / 3) % 2 == 0)
                        c = StripeGrey;
                }
                else if (((x / 2) + (ty / 2)) % 2 == 0)
                {
                    // A faint dither everywhere else.
                    c = PaperDither;
                }

                px[(h - 1 - ty) * w + x] = c;
            }
        }

        // Grid: 2 pixel lines between the columns and between the rows.
        for (int col = 1; col < columns; col++)
        {
            int x = Mathf.RoundToInt(col * w / (float)columns);
            VLine(px, w, h, x - 1, LineGrey);
            VLine(px, w, h, x, LineGrey);
        }

        for (int r = 1; r < rows; r++)
        {
            int y = Mathf.RoundToInt(r * h / (float)rows);
            Color32 c = r == rows - 1 ? HitLine : LineGrey;
            HLine(px, w, h, y - 1, c);
            HLine(px, w, h, y, c);
        }

        // Outline round the edge, so the white board doesn't melt into the
        // white arena border.
        for (int i = 0; i < 2; i++)
        {
            VLine(px, w, h, i, EdgeGrey);
            VLine(px, w, h, w - 1 - i, EdgeGrey);
            HLine(px, w, h, i, EdgeGrey);
            HLine(px, w, h, h - 1 - i, EdgeGrey);
        }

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

    // A chunky tile: stepped corners, a 1 pixel outline, a light edge on the
    // top and left, a dark edge on the bottom and right, scanline stripes
    // and a little glint.
    // The body of a long tile, like Music Tiles 2's: the tile fades from pink at
    // the top down to black where it meets the head, with a thin yellow line
    // down the middle. `segment` counts up from the head (1 = just above it);
    // `segments` is how many there are, so the fade runs smoothly across all
    // of them. One segment is one full row high so they join up.
    private readonly Dictionary<string, Sprite> holdBodies =
        new Dictionary<string, Sprite>();

    public Sprite HoldBodySprite(int segment, int segments)
    {
        string key = segment + "/" + segments;
        Sprite cached;

        if (holdBodies.TryGetValue(key, out cached) && cached != null)
            return cached;

        int w = tileW;
        int h = tileH + 4;
        Color32[] px = new Color32[w * h];

        Color32 outline = new Color32(0, 0, 0, 255);
        Color32 black = new Color32(20, 20, 26, 255);
        Color32 pink = new Color32(255, 95, 190, 255);
        Color32 line = new Color32(255, 225, 0, 255);

        for (int y = 0; y < h; y++)               // y = 0 is the bottom
        {
            // 0 at the head, 1 at the very top of the long tile.
            float f = ((segment - 1) + (y + 0.5f) / h) / segments;
            Color32 c = Color32.Lerp(black, pink, f);

            for (int x = 0; x < w; x++)
            {
                Color32 pixel = c;

                if (x == 0 || x == w - 1)
                    pixel = outline;
                else if (x == w / 2)
                    pixel = line;

                px[y * w + x] = pixel;
            }
        }

        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.SetPixels32(px);
        tex.Apply();
        owned.Add(tex);

        Sprite sprite = Sprite.Create(
            tex, new Rect(0, 0, w, h),
            new Vector2(0.5f, 0.5f), PixelsPerUnit);
        owned.Add(sprite);

        holdBodies[key] = sprite;
        return sprite;
    }

    private Sprite MakeTile(TileLook look)
    {
        Color32 outline, fill, fill2, light, dark, glint;

        switch (look)
        {
            case TileLook.Landed:
                outline = new Color32(96, 96, 108, 255);
                fill = new Color32(168, 168, 178, 255);
                fill2 = new Color32(176, 176, 186, 255);
                light = new Color32(214, 214, 222, 255);
                dark = new Color32(128, 128, 140, 255);
                glint = new Color32(236, 236, 242, 255);
                break;

            case TileLook.Flash:
                outline = new Color32(210, 210, 224, 255);
                fill = new Color32(255, 255, 255, 255);
                fill2 = new Color32(246, 246, 252, 255);
                light = new Color32(255, 255, 255, 255);
                dark = new Color32(220, 220, 232, 255);
                glint = new Color32(255, 255, 255, 255);
                break;

            case TileLook.Missed:
                outline = new Color32(70, 8, 8, 255);
                fill = new Color32(200, 28, 28, 255);
                fill2 = new Color32(214, 40, 40, 255);
                light = new Color32(255, 120, 120, 255);
                dark = new Color32(140, 14, 14, 255);
                glint = new Color32(255, 170, 170, 255);
                break;

            default:
                outline = new Color32(0, 0, 0, 255);
                fill = new Color32(20, 20, 26, 255);
                fill2 = new Color32(30, 30, 38, 255);
                light = new Color32(86, 86, 104, 255);
                dark = new Color32(0, 0, 0, 255);
                glint = new Color32(150, 150, 172, 255);
                break;
        }

        int w = tileW;
        int h = tileH;
        Color32[] px = new Color32[w * h];

        for (int ty = 0; ty < h; ty++)
        {
            for (int x = 0; x < w; x++)
            {
                int dx = Mathf.Min(x, w - 1 - x);
                int dy = Mathf.Min(ty, h - 1 - ty);

                Color32 c;

                if (dx + dy < 2)
                {
                    c = new Color32(0, 0, 0, 0);               // stepped corner
                }
                else if (dx == 0 || dy == 0)
                {
                    c = outline;
                }
                else if (x == 1 || ty == 1)
                {
                    c = light;
                }
                else if (x == w - 2 || ty == h - 2)
                {
                    c = dark;
                }
                else
                {
                    c = ((ty / 3) % 2 == 0) ? fill : fill2;     // scanlines
                }

                // The glint: two short bars near the top-left.
                if ((ty == 4 || ty == 5) && x >= 4 && x <= 9)
                    c = glint;
                if (ty >= 6 && ty <= 8 && x >= 4 && x <= 5)
                    c = glint;

                px[(h - 1 - ty) * w + x] = c;
            }
        }

        if (look == TileLook.BlackHold)
        {
            // A hold note's head: a bright yellow diamond in the middle, and
            // the yellow line going up from it (it carries on up the body).
            Color32 yellow = new Color32(255, 225, 0, 255);
            int cx = w / 2;
            int cy = h / 2;
            int r = Mathf.Clamp(w / 4, 4, 8);

            for (int ty = 0; ty < h; ty++)
            {
                for (int x = 0; x < w; x++)
                {
                    int d = Mathf.Abs(x - cx) + Mathf.Abs(ty - cy);

                    bool diamond = d == r || d == r - 1;
                    bool lineUp = x == cx && ty < cy - r;

                    if (diamond || lineUp)
                        px[(h - 1 - ty) * w + x] = yellow;
                }
            }
        }

        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.SetPixels32(px);
        tex.Apply();
        owned.Add(tex);

        Sprite sprite = Sprite.Create(
            tex, new Rect(0, 0, w, h),
            new Vector2(0.5f, 0.5f), PixelsPerUnit);
        owned.Add(sprite);

        return sprite;
    }
}
