using UnityEngine;

// What colour the player is. Purple is the normal colour. Landing a red or
// blue Osu circle turns the player red or blue for a while, and blocks of
// that colour can then be cut. When the time runs out the player fades back
// to purple. Landing another coloured circle refreshes (or swaps) the colour.
public enum PlayerPaint
{
    Purple,
    Red,
    Blue
}

public class PlayerColour : MonoBehaviour
{
    [Tooltip("The player's red.")]
    public Color redColour = new Color(0.9f, 0.12f, 0.12f);

    [Tooltip("The player's blue.")]
    public Color blueColour = new Color(0.12f, 0.3f, 0.95f);

    [Tooltip("Seconds a colour lasts if the circle doesn't say.")]
    public float defaultSeconds = 6f;

    [Tooltip("The colour fades back to purple during this many seconds " +
             "at the end, so you can see it running out.")]
    public float fadeSeconds = 2f;

    private SpriteRenderer sr;
    private Color purple;
    private PlayerPaint paint = PlayerPaint.Purple;
    private float timer;

    // The colour right now (Purple once the fade has finished).
    public PlayerPaint Current
    {
        get { return paint; }
    }

    // Seconds left on the current colour (0 when purple).
    public float SecondsLeft
    {
        get { return paint == PlayerPaint.Purple ? 0f : timer; }
    }

    void Awake()
    {
        sr = GetComponent<SpriteRenderer>();

        if (sr != null)
            purple = sr.color;
    }

    // Turns the player this colour for this many seconds.
    // seconds <= 0 uses defaultSeconds.
    public void Absorb(PlayerPaint newPaint, float seconds)
    {
        if (newPaint == PlayerPaint.Purple)
        {
            Clear();
            return;
        }

        paint = newPaint;
        timer = seconds > 0f ? seconds : defaultSeconds;

        Debug.Log("Player is now " + paint + " for " + timer + " s");
    }

    // Back to purple straight away.
    public void Clear()
    {
        paint = PlayerPaint.Purple;
        timer = 0f;
    }

    void Update()
    {
        if (paint == PlayerPaint.Purple)
            return;

        timer -= Time.deltaTime;

        if (timer <= 0f)
        {
            Debug.Log("Colour wore off");
            Clear();
        }
    }

    // After PlayerHealth's flash (which only touches alpha), set the
    // colour and keep whatever alpha the flash chose.
    void LateUpdate()
    {
        if (sr == null)
            return;

        Color target = purple;

        if (paint != PlayerPaint.Purple)
        {
            Color full = paint == PlayerPaint.Red ? redColour : blueColour;

            float k = fadeSeconds <= 0f
                ? 1f
                : Mathf.Clamp01(timer / fadeSeconds);

            target = Color.Lerp(purple, full, k);
        }

        target.a = sr.color.a;
        sr.color = target;
    }
}
