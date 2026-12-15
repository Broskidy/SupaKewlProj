using System.Collections.Generic;
using UnityEngine;

// The picture of a block that can be cut open. The block is built from
// one thin row of pixels at a time, and every row is drawn as a left
// piece and a right piece. Where the two meet is the cut. As the player
// goes through, each row is cut at the spot the player went through it,
// so the cut follows the player's path rather than the exact middle.
//
// Both groups of pieces hang off a hinge at the far end of the block.
// Open (0 to 1) swings them apart like doors, widest where the player
// came in.
//
// This object sits inside the block's "Skin", which is turned so that
// the entry side (the notch) is at the top. Everything here is in that
// turned space.
public class OffbeatBlockSplit : MonoBehaviour
{
    [Tooltip("How far each half swings open when Open = 1, in degrees.")]
    public float maxAngle = 30f;

    [Tooltip("How far each half also slides sideways, as a fraction of " +
             "the block's width, when Open = 1.")]
    public float slide = 0.12f;

    [Tooltip("While the player is still cutting, the block only opens " +
             "this much (0 to 1) so the cut stays a thin line.")]
    public float cuttingOpen = 0.15f;

    [Tooltip("When the cut is finished the halves drift apart this much " +
             "(0 to 1) while they fade.")]
    public float finishOpen = 0.6f;

    private static readonly Dictionary<string, Sprite> pieceCache =
        new Dictionary<string, Sprite>();

    private Sprite whole;
    private int rows;
    private int cols;
    private float ppu;
    private float natural;

    private Transform hingeA;
    private Transform hingeB;
    private Vector3 baseA;
    private Vector3 baseB;

    private SpriteRenderer[] leftPieces;
    private SpriteRenderer[] rightPieces;

    // The column each row is cut at. Rows the player has already passed
    // keep their value; rows still ahead follow the player.
    private int[] cutColumn;
    private int lastSetRow = -1;

    private float open;
    private float alpha = 1f;
    private float tint = 1f;

    public float Open
    {
        get { return open; }
    }

    // How see-through the pieces are now (1 = solid).
    public float Alpha
    {
        get { return alpha; }
    }

    // The block's own colour (red or blue), for the sparks of a slice.
    public Color SparkColour
    {
        get
        {
            string n = whole != null ? whole.name : "";

            if (n.Contains("blue"))
                return new Color(0.2f, 0.4f, 1f);

            return new Color(0.95f, 0.12f, 0.18f);
        }
    }

    // True when the block is only drawn inside the arena.
    public bool ClipsToArena
    {
        get
        {
            SpriteRenderer any = GetComponentInChildren<SpriteRenderer>(true);
            return any != null &&
                   any.maskInteraction == SpriteMaskInteraction.VisibleInsideMask;
        }
    }

    public void Initialize(Sprite sprite)
    {
        whole = sprite;
        rows = Mathf.RoundToInt(sprite.rect.height);
        cols = Mathf.RoundToInt(sprite.rect.width);
        ppu = sprite.pixelsPerUnit;
        natural = cols / ppu;

        // Hinges sit at the far (bottom) end of the block.
        float hingeY = -rows / ppu * 0.5f;

        hingeA = MakeHinge("HingeA", hingeY);
        hingeB = MakeHinge("HingeB", hingeY);

        baseA = hingeA.localPosition;
        baseB = hingeB.localPosition;

        leftPieces = new SpriteRenderer[rows];
        rightPieces = new SpriteRenderer[rows];
        cutColumn = new int[rows];

        for (int row = 0; row < rows; row++)
        {
            leftPieces[row] = MakePiece("L" + row, hingeA);
            rightPieces[row] = MakePiece("R" + row, hingeB);

            // At rest every row is cut in the middle, which looks
            // exactly like the whole block.
            cutColumn[row] = cols / 2;
            Refresh(row);
        }
    }

    private Transform MakeHinge(string name, float hingeY)
    {
        GameObject hinge = new GameObject(name);
        hinge.transform.SetParent(transform, false);
        hinge.transform.localPosition = new Vector3(0f, hingeY, 0f);
        return hinge.transform;
    }

    private SpriteRenderer MakePiece(string name, Transform hinge)
    {
        GameObject piece = new GameObject(name);
        piece.transform.SetParent(hinge, false);
        return piece.AddComponent<SpriteRenderer>();
    }

    // depth: how far along the cut the player is (0 = just entered,
    // 1 = at the far edge). side: where the player is across the block,
    // from -0.5 (left edge) to +0.5 (right edge), in the block's own
    // turned space.
    public void SetCut(float depth, float side)
    {
        if (whole == null)
            return;

        int column = Mathf.Clamp(
            Mathf.RoundToInt((side + 0.5f) * cols), 0, cols);

        int reachedRow = Mathf.Clamp(
            Mathf.FloorToInt(depth * rows), -1, rows - 1);

        // Rows the player has passed are cut where the player was.
        for (int row = lastSetRow + 1; row <= reachedRow; row++)
        {
            cutColumn[row] = column;
            Refresh(row);
        }

        if (reachedRow > lastSetRow)
            lastSetRow = reachedRow;

        // Rows still ahead follow the player, so a straight cut shows
        // up in front of them.
        for (int row = lastSetRow + 1; row < rows; row++)
        {
            if (cutColumn[row] != column)
            {
                cutColumn[row] = column;
                Refresh(row);
            }
        }
    }

    // Puts the block back to a whole, uncut block (every row cut in the
    // middle again, nothing swung open). Used when a cut didn't count.
    public void ResetCut()
    {
        if (whole == null)
            return;

        lastSetRow = -1;

        for (int row = 0; row < rows; row++)
        {
            cutColumn[row] = cols / 2;
            Refresh(row);
        }

        SetOpen(0f);
    }

    public void SetOpen(float amount)
    {
        open = Mathf.Clamp(amount, 0f, 1.6f);

        float angle = open * maxAngle;
        float offset = open * slide * natural;

        // The left half swings anticlockwise, the right half clockwise,
        // so their free ends (the entry side) move apart.
        if (hingeA != null)
        {
            hingeA.localPosition = baseA + new Vector3(-offset, 0f, 0f);
            hingeA.localRotation = Quaternion.Euler(0f, 0f, angle);
        }

        if (hingeB != null)
        {
            hingeB.localPosition = baseB + new Vector3(offset, 0f, 0f);
            hingeB.localRotation = Quaternion.Euler(0f, 0f, -angle);
        }
    }

    // 1 = solid, 0 = gone. Only touches the pieces when the value changes.
    public void SetAlpha(float value)
    {
        value = Mathf.Clamp01(value);

        if (Mathf.Abs(value - alpha) < 0.001f)
            return;

        alpha = value;
        Paint();
    }

    // 1 = the block's own colour, lower = darker grey (a failed cut).
    public void SetGrey(float value)
    {
        value = Mathf.Clamp01(value);

        if (Mathf.Abs(value - tint) < 0.001f)
            return;

        tint = value;
        Paint();
    }

    private void Paint()
    {
        Colour(leftPieces);
        Colour(rightPieces);
    }

    private void Colour(SpriteRenderer[] pieces)
    {
        if (pieces == null)
            return;

        Color c = new Color(tint, tint, tint, alpha);

        foreach (SpriteRenderer sr in pieces)
        {
            if (sr != null)
                sr.color = c;
        }
    }

    // ------------------------------------------------------- the pieces

    private void Refresh(int row)
    {
        int cut = cutColumn[row];

        // Position of the row's centre, measured from the hinge.
        float rowY = natural * 0.5f - (row + 0.5f) / ppu;
        float hingeY = -rows / ppu * 0.5f;
        float y = rowY - hingeY;

        Show(leftPieces[row], row, 0, cut, -natural * 0.5f, y);
        Show(rightPieces[row], row, cut, cols,
             -natural * 0.5f + cut / ppu, y);
    }

    private void Show(
        SpriteRenderer sr, int row, int fromCol, int toCol,
        float x, float y)
    {
        if (toCol - fromCol <= 0)
        {
            sr.enabled = false;
            return;
        }

        sr.enabled = true;
        sr.sprite = GetPiece(row, fromCol, toCol);
        sr.transform.localPosition = new Vector3(x, y, 0f);

        OffbeatAttackSkin.AssignMaterial(sr, whole.texture, whole.name);
    }

    // One row of the sprite, from one column up to another. The sprite's
    // pivot is its left edge, so it can be placed exactly.
    private Sprite GetPiece(int row, int fromCol, int toCol)
    {
        string key = whole.name + "_" + row + "_" + fromCol + "_" + toCol;
        Sprite piece;

        if (pieceCache.TryGetValue(key, out piece) && piece != null)
            return piece;

        Rect r = whole.rect;

        // Texture rows count from the bottom; our rows from the top.
        Rect rect = new Rect(
            r.x + fromCol,
            r.y + (rows - 1 - row),
            toCol - fromCol,
            1f);

        piece = Sprite.Create(
            whole.texture, rect, new Vector2(0f, 0.5f), ppu);
        piece.name = key;

        pieceCache[key] = piece;
        return piece;
    }
}
