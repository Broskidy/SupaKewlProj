using UnityEngine;

// The row of four grey arrows near the top of the arena, like the receptors
// in Dance Dance Revolution (left, down, up, right). Lane arrows scroll up
// to these on the beat; the grey arrow flashes in its own colour (the same
// colour as the arrows that climb its lane) as one arrives.
//
// The row fades in when lane arrows start and fades out again once they
// have stopped for a moment.
public class OffbeatReceptorRow : MonoBehaviour
{
    public const int LaneCount = 4;

    // Spacing between lane centres, size of the arrows, and how far below
    // the top wall the row sits. They come from the stage, so a tall DDR
    // phase can use bigger arrows than a small one.
    private float lanePitch = 1.2f;
    private float arrowSize = 1.0417f;
    private float topInset = 0.75f;

    // Lane order: left, down, up, right.
    private static readonly string[] LaneName = { "left", "down", "up", "right" };
    private static readonly float[] GreyRotation = { 90f, 180f, 0f, -90f };

    // The attack arrows are 25 pixels wide and are drawn arrowSize wide, so
    // one pixel is arrowSize / 25. The grey arrow has a bigger canvas
    // (32 pixels), so it is scaled to keep its pixels the same size too.
    // Sprites are imported at 24 pixels per unit.
    private const float AttackArrowPixels = 25f;
    private const float PixelsPerUnit = 24f;

    // The grey arrow and the lane arrows are the same shape, but their pictures
    // are not centred the same way (the grey one is 32 x 32, the others 25 x 25,
    // so their middles are half a pixel apart). Put on top of each other by
    // their middles, a thin line of the grey arrow would show past the edges of
    // an arrow sitting on it. These nudges (in lane-arrow pixels, y up, one per
    // lane: left, down, up, right) move the grey arrow so its outline lies
    // exactly under the outline of the arrow that lands on it, as in DDR.
    // tools/unity_check/check_receptor.py checks them against the pictures.
    private static readonly Vector2[] GreyNudge =
    {
        new Vector2( 0.5f,  0.5f),     // left
        new Vector2(-0.5f,  0.5f),     // down
        new Vector2(-0.5f, -0.5f),     // up
        new Vector2(-0.5f,  0.5f),     // right
    };

    private const float FadeSpeed = 5f;
    private const float PopDecay = 7f;
    private const float PopSize = 0.35f;

    private readonly Transform[] lanes = new Transform[LaneCount];
    private readonly SpriteRenderer[] grey = new SpriteRenderer[LaneCount];
    private readonly SpriteRenderer[] colour = new SpriteRenderer[LaneCount];
    private readonly float[] pop = new float[LaneCount];

    private float alpha;
    private float visibleUntil;
    private float rowY;
    private float pixelScale = 1f;

    // Used only if a coloured arrow sprite is missing.
    private static readonly Color FallbackFlash = new Color(1f, 0.93f, 0.55f, 1f);

    // Builds the row. Returns null if the grey arrow sprite is missing.
    public static OffbeatReceptorRow Create(
        float lanePitch, float arrowSize, float topInset)
    {
        Sprite greySprite = Resources.Load<Sprite>("Attacks/arrow_grey");

        if (greySprite == null)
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

        row.Build(greySprite);
        return row;
    }

    private void Build(Sprite greySprite)
    {
        // World size of one sprite pixel, as a scale on a sprite whose
        // pixels are 1 / 24 of a unit.
        pixelScale = arrowSize / AttackArrowPixels * PixelsPerUnit;

        for (int i = 0; i < LaneCount; i++)
        {
            GameObject lane = new GameObject("Receptor " + LaneName[i]);
            lane.transform.SetParent(transform, false);
            lanes[i] = lane.transform;

            // The grey arrow (the up arrow, turned to face this lane).
            grey[i] = AddSprite(
                lane.transform, "Grey", greySprite, "arrow_grey",
                GreyRotation[i], -3);
            grey[i].transform.localPosition =
                (Vector3)(GreyNudge[i] * (arrowSize / AttackArrowPixels));

            // The same arrow in its own colour, shown only while it flashes.
            Sprite flash = Resources.Load<Sprite>("Attacks/arrow_" + LaneName[i]);

            if (flash != null)
            {
                colour[i] = AddSprite(
                    lane.transform, "Colour", flash, "arrow_" + LaneName[i],
                    0f, -2);
            }
        }

        Place(new Vector2(-6f, -3.5f), new Vector2(6f, 3.5f));
        HideNow();
    }

    private SpriteRenderer AddSprite(
        Transform parent, string objectName, Sprite sprite, string key,
        float rotation, int order)
    {
        GameObject go = new GameObject(objectName);
        go.transform.SetParent(parent, false);
        go.transform.localRotation = Quaternion.Euler(0f, 0f, rotation);
        go.transform.localScale = Vector3.one * pixelScale;

        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingOrder = order;               // behind the attack arrows (-1)
        sr.color = new Color(1f, 1f, 1f, 0f);  // starts hidden

        OffbeatAttackSkin.AssignMaterial(sr, sprite.texture, key);

        return sr;
    }

    // X position of a lane's centre, for an arena with the given centre x.
    public float LaneX(float arenaCentreX, int lane)
    {
        return arenaCentreX + (lane - (LaneCount - 1) * 0.5f) * lanePitch;
    }

    // True while lane arrows are on their way (or just finished).
    public bool IsActive
    {
        get { return Time.time < visibleUntil; }
    }

    // The player can't go above this while the row is active. Lane arrows
    // vanish at the row, so anything above it would be a safe hiding place.
    public float CeilingY
    {
        get { return rowY; }
    }

    // Keeps the row at the top of the arena, wherever the arena is.
    public void Place(Vector2 arenaMin, Vector2 arenaMax)
    {
        float centreX = (arenaMin.x + arenaMax.x) * 0.5f;
        float y = arenaMax.y - topInset;
        rowY = y;

        for (int i = 0; i < LaneCount; i++)
        {
            if (lanes[i] == null)
                continue;

            lanes[i].position = new Vector3(LaneX(centreX, i), y, 0f);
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

        // Show the flash in THIS frame. The arrow that caused it is removed
        // in this same frame, but Update (which normally draws the flash)
        // has already run for it, so without this the grey arrow would show
        // bare for one frame and only then light up.
        Apply(lane);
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
        if (lanes[lane] == null)
            return;

        // The whole lane swells a little as it flashes.
        lanes[lane].localScale = Vector3.one * (1f + PopSize * pop[lane]);

        if (colour[lane] != null)
        {
            // Grey stays grey; the coloured arrow fades in over it.
            grey[lane].color = new Color(1f, 1f, 1f, alpha);
            colour[lane].color = new Color(1f, 1f, 1f, alpha * pop[lane]);
        }
        else
        {
            // No coloured sprite found: tint the grey one instead.
            Color c = Color.Lerp(Color.white, FallbackFlash, pop[lane]);
            c.a = alpha;
            grey[lane].color = c;
        }
    }
}
