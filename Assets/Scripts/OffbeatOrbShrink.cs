using UnityEngine;

// Osu-style timer: the orb starts big and shrinks down to its real
// size exactly when its timer ends. The player must be inside the
// orb at that moment.
//
// Like an osu circle it fades in when it appears (the orb and its ring come up
// together), and in the last warnSeconds the orb blinks, so you can see it's
// about to go. When the timer ends, Pop() plays the ending: a bright burst if
// the player was inside, or a quick small fade if they missed.
public class OffbeatOrbShrink : MonoBehaviour
{
    public float duration = 1.8f;

    [Tooltip("The orb and its ring fade in over this many seconds when " +
             "they appear (never longer than a third of the orb's time).")]
    public float fadeInSeconds = 0.3f;

    [Tooltip("The ring starts this many times wider than the orb and " +
             "closes in on its outline.")]
    public float startMultiplier = 2.2f;

    [Tooltip("The orb blinks during its last this many seconds.")]
    public float warnSeconds = 0.45f;

    [Tooltip("Blinks per second while it is about to disappear.")]
    public float blinkRate = 14f;

    [Tooltip("How long the ending takes.")]
    public float popSeconds = 0.25f;

    private Vector3 finalScale;
    private float elapsed;
    private SpriteRenderer sr;
    private Color baseColour;
    private bool popping;
    private float sparkTimer;
    private Transform playerTransform;
    private Transform ring;
    private SpriteRenderer ringSr;
    private float ringNatural = 2f;
    private float orbNatural = 2f;
    private static Sprite ringSprite;

    void Awake()
    {
        finalScale = transform.localScale;
        sr = GetComponent<SpriteRenderer>();

        if (sr != null)
        {
            baseColour = sr.color;

            // It fades in, so not even its first frame is at full strength.
            Color c = baseColour;
            c.a = 0f;
            sr.color = c;
        }
    }

    void Start()
    {
        BuildRing();
    }

    // A thin white ring that starts outside the orb and closes in on it.
    private void BuildRing()
    {
        if (sr == null || sr.sprite == null)
            return;

        if (ringSprite == null)
        {
            Texture2D tex = new Texture2D(48, 48, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            Color32[] px = new Color32[48 * 48];

            for (int y = 0; y < 48; y++)
                for (int x = 0; x < 48; x++)
                {
                    float dx = x - 23.5f, dy = y - 23.5f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    px[y * 48 + x] = (d <= 23.6f && d >= 21.0f)
                        ? new Color32(255, 255, 255, 255)
                        : new Color32(0, 0, 0, 0);
                }

            tex.SetPixels32(px);
            tex.Apply();

            ringSprite = Sprite.Create(
                tex, new Rect(0, 0, 48, 48), new Vector2(0.5f, 0.5f), 24f);
            ringSprite.name = "approachring";
        }

        GameObject g = new GameObject("Approach Ring");
        g.transform.SetParent(transform, false);

        ring = g.transform;
        ringNatural = ringSprite.bounds.size.x;
        orbNatural = sr.sprite.bounds.size.x;

        ringSr = g.AddComponent<SpriteRenderer>();
        ringSr.sprite = ringSprite;
        ringSr.color = new Color(1f, 1f, 1f, FadeAmount());
        ringSr.sortingLayerID = sr.sortingLayerID;
        ringSr.sortingOrder = sr.sortingOrder + 1;
        ringSr.maskInteraction = sr.maskInteraction;
        OffbeatAttackSkin.AssignMaterial(ringSr, ringSprite.texture, "approachring");

        SetRingScale(startMultiplier);
    }

    // While the player is inside the orb it throws off little pixel stars.
    private void EmitWhileInside()
    {
        if (sr == null || sr.sprite == null)
            return;

        if (playerTransform == null)
        {
            PlayerMovement pm = Object.FindFirstObjectByType<PlayerMovement>();

            if (pm == null)
                return;

            playerTransform = pm.transform;
        }

        float radius = finalScale.x * sr.sprite.bounds.size.x * 0.5f;

        if (Vector2.Distance(playerTransform.position, transform.position) > radius)
        {
            sparkTimer = 0f;
            return;
        }

        sparkTimer += Time.deltaTime;

        while (sparkTimer >= 0.035f)
        {
            sparkTimer -= 0.035f;

            float a = Random.value * Mathf.PI * 2f;
            float r = Random.Range(0.1f, 0.9f) * radius;
            Vector2 origin = (Vector2)transform.position + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
            Vector2 vel = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Random.Range(0.4f, 1.2f)
                          + new Vector2(0f, Random.Range(0.3f, 1.0f));

            // Mostly the orb's own colour, with a few white sparkles.
            Color c = Random.value < 0.75f ? OrbColour() : Color.white;

            OffbeatSparkBit.Spawn(origin, vel, Random.Range(0.35f, 0.6f), c,
                                  Random.value < 0.5f ? 1f : 2f,
                                  sr.sortingOrder + 1,
                                  sr.maskInteraction == SpriteMaskInteraction.VisibleInsideMask);
        }
    }

    // The colour of the orb picture (green, red, blue or yellow).
    private Color OrbColour()
    {
        string n = sr != null && sr.sprite != null ? sr.sprite.name : "";

        if (n.Contains("red")) return new Color(0.95f, 0.12f, 0.18f);
        if (n.Contains("blue")) return new Color(0.2f, 0.4f, 1f);
        if (n.Contains("yellow")) return new Color(1f, 0.85f, 0.15f);
        return new Color(0.04f, 0.9f, 0.2f);
    }

    // The ring's width = mult x the orb's width (the parent's scale
    // already carries the orb's own size).
    private void SetRingScale(float mult)
    {
        if (ring == null)
            return;

        float k = mult * orbNatural / ringNatural;
        ring.localScale = new Vector3(k, k, 1f);
    }

    // 0 when it has just appeared, 1 once it has faded in.
    private float FadeAmount()
    {
        float length = Mathf.Min(fadeInSeconds, duration * 0.35f);

        if (length <= 0.001f)
            return 1f;

        return Mathf.Clamp01(elapsed / length);
    }

    void Update()
    {
        if (popping)
            return;

        elapsed += Time.deltaTime;

        float t = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, duration));
        float m = Mathf.Lerp(startMultiplier, 1f, t);

        float fade = FadeAmount();

        // The orb stays put; only the ring closes in.
        SetRingScale(m);

        if (ringSr != null)
            ringSr.color = new Color(1f, 1f, 1f, fade);

        EmitWhileInside();

        // Keep the ring on top of whatever sorting the stage gave the orb.
        if (ringSr != null && sr != null)
        {
            ringSr.sortingOrder = sr.sortingOrder + 1;
            ringSr.maskInteraction = sr.maskInteraction;
        }

        // Blink near the end: full brightness, then dim, and so on.
        if (sr != null)
        {
            float left = duration - elapsed;
            Color c = baseColour;
            c.a = baseColour.a * fade;

            if (left <= warnSeconds)
            {
                bool bright = Mathf.FloorToInt(left * blinkRate) % 2 == 0;
                c.a = (bright ? 1f : baseColour.a * 0.3f) * fade;
            }

            sr.color = c;
        }
    }

    // The ending. caught = the player was inside when the timer ran out.
    public void Pop(bool caught)
    {
        if (popping)
            return;

        popping = true;
        StartCoroutine(RingPop());
        StartCoroutine(PopRoutine(caught));
    }

    // The ring reaches the orb's outline and pops: it flashes, swells a little
    // and fades.
    private System.Collections.IEnumerator RingPop()
    {
        if (ring == null)
            yield break;

        ring.SetParent(null, true);

        Vector3 from = ring.localScale;
        float t = 0f;
        const float life = 0.2f;

        while (t < life && ring != null)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / life);

            ring.localScale = from * Mathf.Lerp(1f, 1.35f, k);

            if (ringSr != null)
            {
                Color c = Color.white;
                c.a = 1f - k;
                ringSr.color = c;
            }

            yield return null;
        }

        if (ring != null)
            Destroy(ring.gameObject);
    }

    void OnDestroy()
    {
        if (ring != null)
            Destroy(ring.gameObject);
    }

    private System.Collections.IEnumerator PopRoutine(bool caught)
    {
        float grow = caught ? 1.7f : 0.7f;
        float t = 0f;
        Vector3 from = transform.localScale;

        // Caught: a bright, fully visible burst that grows and fades.
        // Missed: it shrinks away and fades.
        Color start = baseColour;
        start.a = caught ? 1f : baseColour.a;

        while (t < popSeconds)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / Mathf.Max(0.01f, popSeconds));

            transform.localScale = from * Mathf.Lerp(1f, grow, k);

            if (sr != null)
            {
                Color c = start;
                c.a = start.a * (1f - k);
                sr.color = c;
            }

            yield return null;
        }

        Destroy(gameObject);
    }
}
