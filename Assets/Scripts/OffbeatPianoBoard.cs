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
        Flash        // the white flash for the first instant after landing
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
    private readonly Dictionary<TileLook, Sprite> shardSprites =
        new Dictionary<TileLook, Sprite>();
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

    // A chunk of a broken tile (10 x 10 pixels, so a tile breaks into about 15).
    public Sprite ShardSprite(TileLook look)
    {
        Sprite s;

        if (shardSprites.TryGetValue(look, out s) && s != null)
            return s;

        Color32 outline, fill, light;

        switch (look)
        {
            case TileLook.Missed:
                outline = new Color32(70, 8, 8, 255);
                fill = new Color32(214, 40, 40, 255);
                light = new Color32(255, 130, 130, 255);
                break;

            default:
                outline = new Color32(96, 96, 108, 255);
                fill = new Color32(190, 190, 200, 255);
                light = new Color32(250, 250, 255, 255);
                break;
        }

        const int n = 10;
        Color32[] px = new Color32[n * n];

        for (int ty = 0; ty < n; ty++)
        {
            for (int x = 0; x < n; x++)
            {
                Color32 c = fill;

                if (x == 0 || ty == 0 || x == n - 1 || ty == n - 1)
                    c = outline;
                else if (x == 1 || ty == 1)
                    c = light;

                px[(n - 1 - ty) * n + x] = c;
            }
        }

        Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.SetPixels32(px);
        tex.Apply();
        owned.Add(tex);

        s = Sprite.Create(tex, new Rect(0, 0, n, n),
                          new Vector2(0.5f, 0.5f), PixelsPerUnit);
        owned.Add(s);
        shardSprites[look] = s;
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
        shardSprites.Clear();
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
