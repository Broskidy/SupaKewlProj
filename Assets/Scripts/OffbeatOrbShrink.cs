using UnityEngine;

// Osu-style timer: the orb starts big and shrinks down to its real
// size exactly when its timer ends. The player must be inside the
// orb at that moment.
//
// In the last warnSeconds the orb blinks, so you can see it's about to go.
// When the timer ends, Pop() plays the ending: a bright burst if the player
// was inside, or a quick small fade if they missed.
public class OffbeatOrbShrink : MonoBehaviour
{
    public float duration = 1.8f;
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

    void Awake()
    {
        finalScale = transform.localScale;
        sr = GetComponent<SpriteRenderer>();

        if (sr != null)
            baseColour = sr.color;
    }

    void Update()
    {
        if (popping)
            return;

        elapsed += Time.deltaTime;

        float t = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, duration));
        float m = Mathf.Lerp(startMultiplier, 1f, t);

        transform.localScale = finalScale * m;

        // Blink near the end: full brightness, then dim, and so on.
        if (sr != null)
        {
            float left = duration - elapsed;
            Color c = baseColour;

            if (left <= warnSeconds)
            {
                bool bright = Mathf.FloorToInt(left * blinkRate) % 2 == 0;
                c.a = bright ? 1f : baseColour.a * 0.3f;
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
        StartCoroutine(PopRoutine(caught));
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
