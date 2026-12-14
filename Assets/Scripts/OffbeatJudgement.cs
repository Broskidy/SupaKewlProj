using System.Collections.Generic;
using UnityEngine;

// Shows how well each hit was done (PERFECT, EXCELLENT, NICE, GOOD, BAD, MISS)
// as pixel text that pops up where it happened, and keeps the SCORE counter
// under the combo on the right of the arena.
public class OffbeatJudgement : MonoBehaviour
{
    private static readonly Color32 Shadow = new Color32(40, 20, 70, 255);
    private static readonly Color32 White = new Color32(255, 255, 255, 255);

    private static readonly Color32[] GradeColours =
    {
        new Color32(255, 26, 184, 255),   // Perfect: bright pink
        new Color32(255, 225, 40, 255),   // Excellent: yellow
        new Color32(60, 220, 255, 255),   // Nice: cyan
        new Color32(70, 235, 100, 255),   // Good: green
        new Color32(255, 140, 40, 255),   // Bad: orange
        new Color32(240, 50, 50, 255)     // Miss: red
    };

    private static readonly string[] Words =
        { "PERFECT", "EXCELLENT", "NICE", "GOOD", "BAD", "MISS" };

    private class Popup
    {
        public GameObject go;
        public SpriteRenderer sr;
        public Vector3 start;
        public float age, life, size;
    }

    private readonly Sprite[] gradeSprites = new Sprite[6];
    private readonly List<Popup> popups = new List<Popup>();

    // Score counter.
    private SpriteRenderer scoreLabel, scoreNumber;
    private Sprite scoreLabelSprite, scoreNumberSprite;
    private float availableWidth = 3f;
    private float shown;
    private int shownDrawn = -1;
    private float scorePop;

    public static OffbeatJudgement Create()
    {
        GameObject go = new GameObject("Offbeat Judgement");
        OffbeatJudgement j = go.AddComponent<OffbeatJudgement>();
        j.Build();
        return j;
    }

    private void Build()
    {
        for (int i = 0; i < 6; i++)
            gradeSprites[i] = OffbeatPixelFont.Make(Words[i], GradeColours[i], Shadow, 2);

        scoreLabel = MakeRenderer("Score Label");
        scoreNumber = MakeRenderer("Score Number");

        OffbeatScore.OnJudge += OnJudge;
        OffbeatScore.OnPoints += OnPoints;
    }

    private void OnPoints()
    {
        scorePop = 1f;
    }

    private SpriteRenderer MakeRenderer(string name)
    {
        GameObject g = new GameObject(name);
        g.transform.SetParent(transform, false);
        SpriteRenderer sr = g.AddComponent<SpriteRenderer>();
        sr.sortingOrder = 10;
        return sr;
    }

    void OnDestroy()
    {
        OffbeatScore.OnJudge -= OnJudge;
        OffbeatScore.OnPoints -= OnPoints;

        foreach (Sprite s in gradeSprites)
            Free(s);

        Free(scoreLabelSprite);
        Free(scoreNumberSprite);

        foreach (Popup p in popups)
            if (p.go != null) Destroy(p.go);
    }

    private static void Free(Sprite s)
    {
        if (s == null) return;
        Destroy(s.texture);
        Destroy(s);
    }

    // Puts SCORE below the combo, in the space to the right of the arena.
    public void Place(Vector2 arenaMin, Vector2 arenaMax)
    {
        float rightEdge = arenaMax.x + 4f;
        float centreY = (arenaMin.y + arenaMax.y) * 0.5f;

        Camera cam = Camera.main;

        if (cam != null)
        {
            rightEdge = cam.transform.position.x + cam.orthographicSize * cam.aspect;
            centreY = cam.transform.position.y;
        }

        availableWidth = Mathf.Max(1.2f, rightEdge - arenaMax.x - 0.4f);
        float centreX = arenaMax.x + 0.2f + availableWidth * 0.5f;

        // The combo's top is the same formula; SCORE sits well below it.
        float comboTop = Mathf.Min(arenaMax.y - 2.2f, centreY + 1.6f);
        float y = comboTop - 2.9f;

        scoreLabel.transform.position = new Vector3(centreX, y + 0.25f, 0f);
        scoreNumber.transform.position = new Vector3(centreX, y - 0.95f, 0f);

        Free(scoreLabelSprite);
        scoreLabelSprite = OffbeatPixelFont.Make(
            "SCORE", White, Shadow, FitScale(5, new[] { 2, 1 }));
        scoreLabel.sprite = scoreLabelSprite;

        shownDrawn = -1;       // redraw the number at the right size
    }

    private int FitScale(int letters, int[] scales)
    {
        foreach (int scale in scales)
        {
            float width = ((letters * 6 - 1) * scale + scale / 2) /
                          OffbeatPixelFont.PixelsPerUnit;

            if (width <= availableWidth)
                return scale;
        }

        return scales[scales.Length - 1];
    }

    public void ResetAll()
    {
        shown = 0f;
        shownDrawn = -1;

        foreach (Popup p in popups)
            if (p.go != null) Destroy(p.go);

        popups.Clear();
    }

    private void OnJudge(OffbeatGrade grade, Vector2 where, int points)
    {
        Popup p = new Popup();
        p.go = new GameObject("Grade " + grade);
        p.sr = p.go.AddComponent<SpriteRenderer>();
        p.sr.sprite = gradeSprites[(int)grade];
        p.sr.sortingOrder = 12;

        // Keep the word on screen.
        Vector3 pos = new Vector3(where.x, where.y + 0.9f, 0f);
        Camera cam = Camera.main;

        if (cam != null)
        {
            float halfW = p.sr.sprite.bounds.size.x * 0.5f + 0.1f;
            float camHalfW = cam.orthographicSize * cam.aspect;
            float cx = cam.transform.position.x;
            pos.x = Mathf.Clamp(pos.x, cx - camHalfW + halfW, cx + camHalfW - halfW);
            pos.y = Mathf.Min(pos.y, cam.transform.position.y + cam.orthographicSize - 0.6f);
        }

        p.start = pos;
        p.go.transform.position = pos;
        p.life = grade == OffbeatGrade.Miss ? 0.7f : 0.75f;
        p.size = grade == OffbeatGrade.Perfect ? 0.55f : 0.35f;
        popups.Add(p);

        if (points > 0)
            scorePop = 1f;
    }

    void Update()
    {
        // Popups: pop in, float up, fade out.
        for (int i = popups.Count - 1; i >= 0; i--)
        {
            Popup p = popups[i];
            p.age += Time.deltaTime;

            if (p.go == null || p.age >= p.life)
            {
                if (p.go != null) Destroy(p.go);
                popups.RemoveAt(i);
                continue;
            }

            float k = p.age / p.life;
            float pop = Mathf.Max(0f, 1f - p.age * 9f);

            p.go.transform.localScale = Vector3.one * (1f + p.size * pop);

            Vector3 pos = p.start + new Vector3(0f, k * 0.55f, 0f);
            pos.x = Mathf.Round(pos.x * 24f) / 24f;
            pos.y = Mathf.Round(pos.y * 24f) / 24f;
            p.go.transform.position = pos;

            p.sr.color = new Color(1f, 1f, 1f, Mathf.Clamp01((1f - k) * 3f));
        }

        // Score counter counts up towards the real total.
        float target = OffbeatScore.Total;

        if (shown < target)
            shown = Mathf.Min(target, shown + Mathf.Max(30f, (target - shown) * 8f) * Time.deltaTime);
        else
            shown = target;

        int whole = Mathf.RoundToInt(shown);

        if (whole != shownDrawn)
        {
            shownDrawn = whole;
            Free(scoreNumberSprite);
            string digits = whole.ToString();
            scoreNumberSprite = OffbeatPixelFont.Make(
                digits, White, Shadow, FitScale(digits.Length, new[] { 3, 2, 1 }));
            scoreNumber.sprite = scoreNumberSprite;
        }

        if (scorePop > 0f)
            scorePop = Mathf.Max(0f, scorePop - Time.deltaTime * 6f);

        scoreNumber.transform.localScale = Vector3.one * (1f + 0.25f * scorePop);
    }
}
