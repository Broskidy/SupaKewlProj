using UnityEngine;

// The row of four grey arrows near the top of the arena, like the receptors
// in Dance Dance Revolution (left, down, up, right). Lane arrows scroll up
// to these on the beat; the grey arrow flashes as one arrives.
//
// The row fades in when lane arrows start and fades out again once they
// have stopped for a moment.
public class OffbeatReceptorRow : MonoBehaviour
{
    public const int LaneCount = 4;

    // Spacing between lane centres, size of the grey arrows, and how far
    // below the top wall the row sits. They come from the stage, so a tall
    // DDR phase can use bigger arrows than a small one.
    private float lanePitch = 1.2f;
    private float arrowSize = 1.0417f;
    private float topInset = 0.75f;

    // Lane order: left, down, up, right.
    private static readonly float[] LaneRotation = { 90f, 180f, 0f, -90f };

    private const float FadeSpeed = 5f;
    private const float PopDecay = 7f;
    private const float PopSize = 0.35f;

    private readonly SpriteRenderer[] renderers = new SpriteRenderer[LaneCount];
    private readonly float[] pop = new float[LaneCount];

    private float alpha;
    private float visibleUntil;
    private float baseScale = 1f;

    private static readonly Color Rest = new Color(1f, 1f, 1f, 1f);
    private static readonly Color Flashed = new Color(1f, 0.93f, 0.55f, 1f);

    // Builds the row. Returns null if the grey arrow sprite is missing.
    public static OffbeatReceptorRow Create(
        float lanePitch, float arrowSize, float topInset)
    {
        Sprite sprite = Resources.Load<Sprite>("Attacks/arrow_grey");

        if (sprite == null)
        {
            Debug.LogWarning(
                "Offbeat: Resources/Attacks/arrow_grey.png is missing, " +
                "so the DDR arrow row can't be shown.");
            return null;
        }

        GameObject go = new GameObject("Offbeat DDR Receptors");
        OffbeatReceptorRow row = go.AddComponent<OffbeatReceptorRow>();

        if (lanePitch > 0f) row.lanePitch = lanePitch;
        if (arrowSize > 0f) row.arrowSize = arrowSize;
        row.topInset = topInset;

        row.Build(sprite);
        return row;
    }

    private void Build(Sprite sprite)
    {
        baseScale = arrowSize / sprite.bounds.size.x;

        for (int i = 0; i < LaneCount; i++)
        {
            GameObject lane = new GameObject("Receptor " + i);
            lane.transform.SetParent(transform, false);
            lane.transform.rotation = Quaternion.Euler(0f, 0f, LaneRotation[i]);
            lane.transform.localScale = Vector3.one * baseScale;

            SpriteRenderer sr = lane.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = -3;                 // behind the attack arrows
            sr.color = new Color(1f, 1f, 1f, 0f); // starts hidden

            OffbeatAttackSkin.AssignMaterial(sr, sprite.texture, "arrow_grey");

            renderers[i] = sr;
        }

        Place(new Vector2(-6f, -3.5f), new Vector2(6f, 3.5f));
    }

    // X position of a lane's centre, for an arena with the given centre x.
    public float LaneX(float arenaCentreX, int lane)
    {
        return arenaCentreX + (lane - (LaneCount - 1) * 0.5f) * lanePitch;
    }

    // Keeps the row at the top of the arena, wherever the arena is.
    public void Place(Vector2 arenaMin, Vector2 arenaMax)
    {
        float centreX = (arenaMin.x + arenaMax.x) * 0.5f;
        float y = arenaMax.y - topInset;

        for (int i = 0; i < LaneCount; i++)
        {
            if (renderers[i] == null)
                continue;

            renderers[i].transform.position =
                new Vector3(LaneX(centreX, i), y, 0f);
        }
    }

    // Keep the row on screen for at least this many more seconds.
    public void KeepVisibleFor(float seconds)
    {
        visibleUntil = Mathf.Max(visibleUntil, Time.time + seconds);
    }

    // A lane arrow just reached its grey arrow.
    public void Flash(int lane)
    {
        if (lane < 0 || lane >= LaneCount)
            return;

        pop[lane] = 1f;
        KeepVisibleFor(1.2f);
    }

    public void HideNow()
    {
        visibleUntil = 0f;
        alpha = 0f;

        for (int i = 0; i < LaneCount; i++)
        {
            pop[i] = 0f;
            Apply(i);
        }
    }

    private void Update()
    {
        float target = Time.time < visibleUntil ? 1f : 0f;

        alpha = Mathf.MoveTowards(
            alpha, target, FadeSpeed * Time.deltaTime);

        for (int i = 0; i < LaneCount; i++)
        {
            pop[i] = Mathf.MoveTowards(
                pop[i], 0f, PopDecay * Time.deltaTime);

            Apply(i);
        }
    }

    private void Apply(int lane)
    {
        SpriteRenderer sr = renderers[lane];

        if (sr == null)
            return;

        Color c = Color.Lerp(Rest, Flashed, pop[lane]);
        c.a = alpha;
        sr.color = c;

        sr.transform.localScale =
            Vector3.one * baseScale * (1f + PopSize * pop[lane]);
    }
}
