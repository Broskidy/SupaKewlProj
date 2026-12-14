using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// An Undertale-style dialogue box: a white-bordered black box above the
// arena, with the text typed out one letter at a time in the pixel font.
// Space, Enter or Z finishes the line that is being typed, and then moves
// on to the next page.
//
// It runs on unscaled time, so it works while the game is paused.
public class OffbeatDialogue : MonoBehaviour
{
    private const int TextScale = 2;           // font pixel = 2 texture pixels
    private const int CharsPerLine = 21;
    private const int LinesPerPage = 3;
    private const float LetterSeconds = 0.035f;

    // The box, in world units, centred this far above the camera centre.
    private const float BoxWidth = 11.2f;
    private const float BoxHeight = 2.3f;
    private const float Border = 0.1f;
    private const float AboveCamera = 3.6f;

    private GameObject root;
    private Sprite whiteSprite;
    private Texture2D whiteTex;
    private SpriteRenderer[] lineRenderers = new SpriteRenderer[LinesPerPage];
    private Sprite[] lineSprites = new Sprite[LinesPerPage];

    public bool IsOpen { get; private set; }

    public static OffbeatDialogue Create()
    {
        GameObject g = new GameObject("Offbeat Dialogue");
        return g.AddComponent<OffbeatDialogue>();
    }

    private void Awake()
    {
        whiteTex = new Texture2D(1, 1);
        whiteTex.SetPixel(0, 0, Color.white);
        whiteTex.Apply();
        whiteTex.filterMode = FilterMode.Point;
        whiteSprite = Sprite.Create(whiteTex, new Rect(0, 0, 1, 1),
                                    new Vector2(0.5f, 0.5f), 1f);
    }

    private void OnDestroy()
    {
        FreeLines();

        if (whiteSprite != null) Destroy(whiteSprite);
        if (whiteTex != null) Destroy(whiteTex);
    }

    private void FreeLines()
    {
        for (int i = 0; i < lineSprites.Length; i++)
        {
            if (lineSprites[i] == null)
                continue;

            Destroy(lineSprites[i].texture);
            Destroy(lineSprites[i]);
            lineSprites[i] = null;
        }
    }

    private SpriteRenderer Quad(string name, Color colour, Vector2 size,
                                int order)
    {
        GameObject g = new GameObject(name);
        g.transform.SetParent(root.transform, false);
        SpriteRenderer sr = g.AddComponent<SpriteRenderer>();
        sr.sprite = whiteSprite;
        sr.color = colour;
        sr.sortingOrder = order;
        g.transform.localScale = new Vector3(size.x, size.y, 1f);
        return sr;
    }

    private void Build(Vector2 centre)
    {
        root = new GameObject("Dialogue Box");
        root.transform.SetParent(transform, false);
        root.transform.position = new Vector3(centre.x, centre.y, 0f);

        Quad("Border", Color.white, new Vector2(BoxWidth, BoxHeight), 200);
        Quad("Fill", Color.black,
             new Vector2(BoxWidth - Border * 2f, BoxHeight - Border * 2f), 201);

        for (int i = 0; i < LinesPerPage; i++)
        {
            GameObject g = new GameObject("Line " + i);
            g.transform.SetParent(root.transform, false);
            lineRenderers[i] = g.AddComponent<SpriteRenderer>();
            lineRenderers[i].sortingOrder = 202;
        }
    }

    // Shows every page of text, one after the other, then closes the box.
    // Each string is one page; it is word-wrapped to fit.
    public IEnumerator Run(IList<string> pages)
    {
        Camera cam = Camera.main;
        Vector2 centre = cam != null
            ? new Vector2(cam.transform.position.x,
                          cam.transform.position.y + AboveCamera)
            : new Vector2(0f, 4.8f);

        if (root != null)
            Destroy(root);

        Build(centre);
        IsOpen = true;

        foreach (string page in pages)
        {
            List<string> lines = Wrap(page.ToUpperInvariant());
            int total = 0;

            foreach (string l in lines)
                total += l.Length;

            // Type the page out.
            int shown = 0;
            float timer = 0f;
            bool done = false;

            // Ignore the key press that was already down when the box opened.
            yield return null;

            while (!done)
            {
                timer += Time.unscaledDeltaTime;

                while (timer >= LetterSeconds && shown < total)
                {
                    timer -= LetterSeconds;
                    shown++;
                }

                Draw(lines, shown);

                if (AdvancePressed())
                {
                    if (shown < total)
                        shown = total;      // finish the line first
                    else
                        done = true;
                }

                yield return null;
            }
        }

        IsOpen = false;
        FreeLines();

        if (root != null)
            Destroy(root);
    }

    private static bool AdvancePressed()
    {
        return Input.GetKeyDown(KeyCode.Space) ||
               Input.GetKeyDown(KeyCode.Return) ||
               Input.GetKeyDown(KeyCode.KeypadEnter) ||
               Input.GetKeyDown(KeyCode.Z);
    }

    // Word-wraps to CharsPerLine; the first line gets the "* " dot.
    private static List<string> Wrap(string text)
    {
        List<string> lines = new List<string>();
        string current = "* ";

        foreach (string word in text.Split(' '))
        {
            if (word.Length == 0)
                continue;

            if (current.Length + word.Length > CharsPerLine &&
                current.Trim().Length > 1)
            {
                lines.Add(current.TrimEnd());
                current = "  ";
            }

            current += word + " ";
        }

        lines.Add(current.TrimEnd());

        while (lines.Count > LinesPerPage)
            lines.RemoveAt(lines.Count - 1);

        return lines;
    }

    private void Draw(List<string> lines, int shown)
    {
        FreeLines();

        float lineStep = 0.7f;
        float top = BoxHeight * 0.5f - Border - 0.55f;
        float left = -BoxWidth * 0.5f + Border + 0.45f;
        int remaining = shown;

        for (int i = 0; i < LinesPerPage; i++)
        {
            lineRenderers[i].sprite = null;

            if (i >= lines.Count || remaining <= 0)
                continue;

            string part = lines[i].Substring(
                0, Mathf.Min(remaining, lines[i].Length));
            remaining -= lines[i].Length;

            // (Spaces are not in the font; they just leave a gap.)
            Sprite s = OffbeatPixelFont.Make(
                part, Color.white, new Color32(60, 60, 60, 255), TextScale);

            lineSprites[i] = s;
            lineRenderers[i].sprite = s;

            float width = s.rect.width / OffbeatPixelFont.PixelsPerUnit;

            lineRenderers[i].transform.localPosition =
                new Vector3(left + width * 0.5f, top - i * lineStep, 0f);
        }
    }
}
