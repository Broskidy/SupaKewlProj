using UnityEngine;

// The Piano Tiles combo counter: "COMBO" and a big number in pixel text,
// to the right of the board. It pops when the number goes up, goes gold on
// every 10th hit, and shakes red and fades when a tile is missed.
public class OffbeatPianoCombo : MonoBehaviour
{
    private static readonly Color32 White = new Color32(255, 255, 255, 255);
    private static readonly Color32 Gold = new Color32(255, 214, 64, 255);
    private static readonly Color32 Red = new Color32(240, 60, 60, 255);
    private static readonly Color32 Shadow = new Color32(70, 40, 120, 255);

    private SpriteRenderer label;
    private SpriteRenderer number;
    private Sprite labelSprite;
    private Sprite numberSprite;

    private Vector3 home;
    private int count;
    private float pop;           // 0..1, how much extra size is left from the last pop
    private float popSize = 0.35f;
    private float goldTimer;
    private float breakTimer;    // counts down while the miss animation plays
    private float alpha = 0f;

    public int Count { get { return count; } }

    public static OffbeatPianoCombo Create()
    {
        GameObject go = new GameObject("Offbeat Piano Combo");
        OffbeatPianoCombo c = go.AddComponent<OffbeatPianoCombo>();
        c.Build();
        return c;
    }

    private void Build()
    {
        label = MakeRenderer("Label");
        number = MakeRenderer("Number");

        labelSprite = OffbeatPixelFont.Make("COMBO", White, Shadow, 3);
        label.sprite = labelSprite;

        gameObject.SetActive(false);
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
        Free(labelSprite);
        Free(numberSprite);
    }

    private static void Free(Sprite s)
    {
        if (s == null) return;
        Destroy(s.texture);
        Destroy(s);
    }

    // Put the counter to the right of the board.
    public void Place(Vector2 boardMin, Vector2 boardMax)
    {
        home = new Vector3(boardMax.x + 2.2f, boardMax.y - 2.2f, 0f);
        transform.position = home;
        label.transform.localPosition = new Vector3(0f, 0.75f, 0f);
        number.transform.localPosition = new Vector3(0f, -0.15f, 0f);
    }

    public void ResetAndHide()
    {
        count = 0;
        gameObject.SetActive(false);
    }

    public void Hit()
    {
        count++;
        breakTimer = 0f;
        transform.position = home;

        bool milestone = count % 10 == 0;
        pop = 1f;
        popSize = milestone ? 0.8f : 0.35f;

        if (milestone)
            goldTimer = 0.9f;

        Redraw();
    }

    public void Miss()
    {
        if (count < 2)
        {
            count = 0;
            return;
        }

        // Show the old number shaking in red, then it fades away.
        breakTimer = 0.55f;
        goldTimer = 0f;
        count = 0;
        Redraw(Red, numberOverride: true);
    }

    private int shownNumber;

    private void Redraw()
    {
        Redraw(goldTimer > 0f ? Gold : White, false);
    }

    private void Redraw(Color32 colour, bool numberOverride)
    {
        // For a miss the old number stays on screen, so it isn't redrawn.
        if (!numberOverride)
        {
            shownNumber = count;
        }

        if (count < 2 && !numberOverride)
        {
            // One hit isn't a combo yet.
            gameObject.SetActive(false);
            return;
        }

        gameObject.SetActive(true);

        Free(numberSprite);
        numberSprite = OffbeatPixelFont.Make(
            shownNumber.ToString(), colour, Shadow, 5);
        number.sprite = numberSprite;

        label.color = new Color(1f, 1f, 1f, 1f);
        number.color = Color.white;
        alpha = 1f;
    }

    void Update()
    {
        if (pop > 0f)
            pop = Mathf.Max(0f, pop - Time.deltaTime * 7f);

        float scale = 1f + popSize * pop;
        number.transform.localScale = Vector3.one * scale;

        if (goldTimer > 0f)
        {
            goldTimer -= Time.deltaTime;

            if (goldTimer <= 0f && breakTimer <= 0f && count >= 2)
                Redraw(White, false);
        }

        if (breakTimer > 0f)
        {
            breakTimer -= Time.deltaTime;

            // Shake, then fade out.
            float shake = Mathf.Sin(Time.time * 70f) * 0.08f * (breakTimer / 0.55f);
            transform.position = home + new Vector3(shake, 0f, 0f);

            float a = Mathf.Clamp01(breakTimer / 0.3f);
            label.color = new Color(1f, 1f, 1f, a);
            number.color = new Color(1f, 1f, 1f, a);

            if (breakTimer <= 0f)
            {
                transform.position = home;
                gameObject.SetActive(false);
            }
        }
    }
}
