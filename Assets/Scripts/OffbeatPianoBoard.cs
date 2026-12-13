using UnityEngine;

// The Piano Tiles board: a white arena with grey lines between the columns
// and between the rows. Black tiles slide down it (see OffbeatStagePlayer),
// and the player has to be standing on a tile when it reaches the bottom.
//
// The stage player shows it when an arena change has "Piano Board" ticked
// and hides it again at the next arena change.
public class OffbeatPianoBoard : MonoBehaviour
{
    private static readonly Color Paper = Color.white;
    private static readonly Color Line = new Color(0.62f, 0.62f, 0.66f, 1f);

    // Thickness of the grey lines, in world units.
    private const float LineThickness = 0.04f;

    // Behind the attacks (which are at -1) and the arena borders.
    private const int PaperOrder = -20;
    private const int LineOrder = -19;

    private static Sprite whiteSprite;

    private SpriteRenderer paper;
    private Transform lineRoot;

    private Vector2 min;
    private Vector2 max;
    private int columns = 4;
    private int rows = 5;
    private bool shown;

    public bool IsShown { get { return shown; } }
    public int Columns { get { return columns; } }
    public Vector2 Min { get { return min; } }
    public Vector2 Max { get { return max; } }
    public float ColumnWidth { get { return (max.x - min.x) / columns; } }
    public float RowHeight { get { return (max.y - min.y) / rows; } }

    // A 1 x 1 unit white square. Tiles and lines are this, stretched.
    public static Sprite White()
    {
        if (whiteSprite == null)
        {
            Texture2D tex = new Texture2D(1, 1);
            tex.SetPixel(0, 0, Color.white);
            tex.Apply();
            tex.filterMode = FilterMode.Point;

            whiteSprite = Sprite.Create(
                tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
        }

        return whiteSprite;
    }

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
        paper.sprite = White();
        paper.color = Paper;
        paper.sortingOrder = PaperOrder;

        GameObject l = new GameObject("Lines");
        l.transform.SetParent(transform, false);
        lineRoot = l.transform;
    }

    // X of the middle of a column (0 = leftmost).
    public float ColumnCentreX(int column)
    {
        return min.x + (column + 0.5f) * ColumnWidth;
    }

    public void Show(Vector2 arenaMin, Vector2 arenaMax, int columnCount, int rowCount)
    {
        min = arenaMin;
        max = arenaMax;
        columns = Mathf.Max(1, columnCount);
        rows = Mathf.Max(1, rowCount);
        shown = true;
        gameObject.SetActive(true);

        Vector2 centre = (min + max) * 0.5f;
        paper.transform.position = new Vector3(centre.x, centre.y, 0f);
        paper.transform.localScale = new Vector3(max.x - min.x, max.y - min.y, 1f);

        // Rebuild the grey lines.
        for (int i = lineRoot.childCount - 1; i >= 0; i--)
            Destroy(lineRoot.GetChild(i).gameObject);

        for (int c = 1; c < columns; c++)
        {
            float x = min.x + c * ColumnWidth;
            AddLine(new Vector2(x, centre.y),
                    new Vector2(LineThickness, max.y - min.y));
        }

        for (int r = 1; r < rows; r++)
        {
            float y = min.y + r * RowHeight;
            AddLine(new Vector2(centre.x, y),
                    new Vector2(max.x - min.x, LineThickness));
        }
    }

    public void Hide()
    {
        shown = false;
        gameObject.SetActive(false);
    }

    private void AddLine(Vector2 centre, Vector2 size)
    {
        GameObject g = new GameObject("Line");
        g.transform.SetParent(lineRoot, false);
        g.transform.position = new Vector3(centre.x, centre.y, 0f);
        g.transform.localScale = new Vector3(size.x, size.y, 1f);

        SpriteRenderer sr = g.AddComponent<SpriteRenderer>();
        sr.sprite = White();
        sr.color = Line;
        sr.sortingOrder = LineOrder;
    }
}
