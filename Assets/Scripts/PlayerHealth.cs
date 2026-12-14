using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

// Three strikes, and the next hit defeats you. Every hit adds a strike. A strike
// wears off by itself after strikeRecoverySeconds seconds. (The old green
// circle recovery boost is no longer used.)
public class PlayerHealth : MonoBehaviour
{
    [Header("Strikes")]
    [Tooltip("How many strikes can show at once. Getting hit while " +
             "all of them are showing is a defeat.")]
    public int strikeSlots = 3;

    [Tooltip("Seconds until a strike wears off on its own.")]
    public float strikeRecoverySeconds = 10f;

    [Tooltip("While a recovery boost is running, strikes wear off " +
             "this many times faster.")]
    public float recoveryBoostMultiplier = 3f;

    [Tooltip("While a boost is running, the fade-out is this many " +
             "times faster. 2 means a 3 second fade takes 1.5 seconds.")]
    public float fadeBoostMultiplier = 2f;

    [Header("Damage Settings")]
    public float invulnerabilityTime = 1.5f;

    [Tooltip("How many times the player flashes while invulnerable.")]
    public int flashCount = 8;

    [Range(0f, 1f)]
    public float flashAlpha = 0.15f;

    [Header("Strike display")]
    public bool showStrikeDisplay = true;
    [Tooltip("Only used if the strike picture is missing. Strikes " +
             "only appear once you have been hit, and disappear as " +
             "they wear off.")]
    public Color strikeColor = new Color(0.9f, 0.1f, 0.1f);

    [Tooltip("Middle of the strike column, in world units. The arena " +
             "spans x from -6 to 6, so this is just left of it, at " +
             "the middle of its height.")]
    public Vector2 displayWorldPosition = new Vector2(-7.4f, 0f);

    [Tooltip("A strike fades out slowly during its last few seconds.")]
    public float fadeOutTime = 3f;

    [Tooltip("Strike picture. Left empty, it loads Resources/UI/strike.")]
    public Texture2D strikeTexture;

    [Tooltip("Size of each strike, in world units. The sprite is " +
             "32 pixels, which is 1.33 units at 24 pixels per unit.")]
    public float displaySize = 1.3333f;

    public float displayGap = 0.1f;

    [Header("Events")]
    public UnityEvent onDeath;

    // Raised every time a strike is taken (and on defeat). The combo
    // counter listens to this to break the combo.
    public event System.Action StrikeTaken;

    // One slot per possible strike. A slot holds the seconds left on
    // its strike, or 0 when empty. Slots never move, so a strike keeps
    // its place on screen while the others come and go.
    private float[] slotTimers;
    private int[] slotStamp;       // order the strikes were taken in
    private int strikeCounter;

    // Seconds of recovery boost left (from landing green circles).
    private float recoveryBoostTimer;

    private float invulnerabilityTimer = 0f;
    private float safeTimer = 0f;

    // Set by Geometry Dash while the cube is ghosting after a hit.
    public bool ExtraFlashing { get; set; }
    private SpriteRenderer[] renderers;
    private bool dead;
    private Texture2D pixel;

    public int Strikes
    {
        get
        {
            int count = 0;

            if (slotTimers == null)
                return 0;

            foreach (float t in slotTimers)
                if (t > 0f) count++;

            return count;
        }
    }

    public bool IsDead
    {
        get { return dead; }
    }

    void Awake()
    {
        slotTimers = new float[Mathf.Max(1, strikeSlots)];
        slotStamp = new int[slotTimers.Length];
    }

    // Call after adding or removing a sprite on the player so it flashes too.
    public void RefreshRenderers()
    {
        renderers = GetComponentsInChildren<SpriteRenderer>();
    }

    void Start()
    {
        renderers = GetComponentsInChildren<SpriteRenderer>();

        if (strikeTexture == null)
            strikeTexture = Resources.Load<Texture2D>("UI/strike");

        pixel = new Texture2D(1, 1);
        pixel.SetPixel(0, 0, Color.white);
        pixel.Apply();

        Debug.Log("Strikes: 0 / " + strikeSlots);
    }

    void Update()
    {
        if (invulnerabilityTimer > 0)
            invulnerabilityTimer -= Time.deltaTime;

        if (safeTimer > 0)
            safeTimer -= Time.deltaTime;

        // Strikes only start wearing off once the player is vulnerable again.
        if (!dead && invulnerabilityTimer <= 0f && safeTimer <= 0f)
            UpdateStrikeTimers();

        UpdateFlash();
    }

    private void UpdateStrikeTimers()
    {
        float speed = 1f;
        float fadeSpeed = 1f;

        if (recoveryBoostTimer > 0f)
        {
            speed = recoveryBoostMultiplier;
            fadeSpeed = fadeBoostMultiplier;
            recoveryBoostTimer -= Time.deltaTime;
        }

        // Only the newest strike wears off; older ones wait their turn.
        int newest = -1;

        for (int i = 0; i < slotTimers.Length; i++)
            if (slotTimers[i] > 0f && (newest < 0 || slotStamp[i] > slotStamp[newest]))
                newest = i;

        for (int i = 0; i < slotTimers.Length; i++)
        {
            if (i != newest)
                continue;

            // Before the fade the boost runs at full speed. The fade
            // itself only speeds up a little, so it is quick but still
            // visible instead of popping out.
            float before = slotTimers[i];
            float after;

            if (before > fadeOutTime)
                after = Mathf.Max(fadeOutTime, before - Time.deltaTime * speed);
            else
                after = before - Time.deltaTime * fadeSpeed;

            slotTimers[i] = after;

            if (slotTimers[i] <= 0f)
            {
                slotTimers[i] = 0f;

                Debug.Log("A strike wore off. Strikes: " +
                          Strikes + " / " + strikeSlots);
            }
        }
    }

    // Every hit is one strike, whatever its damage number says. It
    // goes into the first empty slot. A hit while every slot is full
    // is a defeat.
    public void TakeDamage(int damage)
    {
        if (dead || invulnerabilityTimer > 0 || safeTimer > 0)
            return;

        for (int i = 0; i < slotTimers.Length; i++)
        {
            if (slotTimers[i] <= 0f)
            {
                // A new strike restarts the countdown from scratch: every
                // older strike goes back to full and waits.
                for (int j = 0; j < slotTimers.Length; j++)
                    if (slotTimers[j] > 0f)
                        slotTimers[j] = strikeRecoverySeconds;

                slotTimers[i] = strikeRecoverySeconds;
                slotStamp[i] = ++strikeCounter;
                invulnerabilityTimer = invulnerabilityTime;

                Debug.Log("STRIKE! Strikes: " +
                          Strikes + " / " + strikeSlots);

                if (StrikeTaken != null)
                    StrikeTaken();

                return;
            }
        }

        Die();
    }

    // Nothing can hurt the player for this many seconds (no flashing, no
    // strike). Used while the screen is black between arena changes.
    public void MakeSafeFor(float seconds)
    {
        safeTimer = Mathf.Max(safeTimer, seconds);
    }

    // Makes strikes wear off faster for a while: their timers run
    // recoveryBoostMultiplier times faster until the boost runs out.
    public void StartRecoveryBoost(float seconds)
    {
        if (dead || seconds <= 0f)
            return;

        recoveryBoostTimer += seconds;

        Debug.Log("Recovery boost for " + recoveryBoostTimer + " s");
    }

    // Removes strikes, the ones closest to wearing off first.
    public void Heal(int amount)
    {
        if (dead)
            return;

        for (int n = 0; n < amount; n++)
        {
            int oldest = -1;

            for (int i = 0; i < slotTimers.Length; i++)
            {
                if (slotTimers[i] <= 0f)
                    continue;

                if (oldest < 0 || slotTimers[i] < slotTimers[oldest])
                    oldest = i;
            }

            if (oldest < 0)
                break;

            slotTimers[oldest] = 0f;
        }

        Debug.Log("Strike removed. Strikes: " +
                  Strikes + " / " + strikeSlots);
    }

    void Die()
    {
        dead = true;

        if (StrikeTaken != null)
            StrikeTaken();

        Debug.Log("PLAYER DEFEATED");

        if (onDeath != null)
            onDeath.Invoke();
    }

    // Blinks the player: each flash is one dim period then one
    // normal period, spread evenly over the invulnerable time.
    private void UpdateFlash()
    {
        if (renderers == null)
            return;

        bool dim = false;

        if (ExtraFlashing && flashCount > 0)
        {
            // Keeps blinking at the normal rate for as long as it is set.
            float period = invulnerabilityTime / flashCount;
            dim = (Time.time % period) < period * 0.5f;
        }
        else if (invulnerabilityTimer > 0 && flashCount > 0)
        {
            float elapsed = invulnerabilityTime - invulnerabilityTimer;
            float period = invulnerabilityTime / flashCount;

            dim = (elapsed % period) < period * 0.5f;
        }

        float alpha = dim ? flashAlpha : 1f;

        foreach (SpriteRenderer r in renderers)
        {
            if (r == null)
                continue;

            Color c = r.color;
            c.a = alpha;
            r.color = c;
        }
    }

    // Strike display: a column of slots to the left of the arena,
    // centred on its height.
    void OnGUI()
    {
        if (!showStrikeDisplay || pixel == null)
            return;

        Camera cam = Camera.main;
        if (cam == null)
            return;

        // World units to screen pixels, so it scales with the window.
        float pxPerUnit = Screen.height / (cam.orthographicSize * 2f);
        float size = displaySize * pxPerUnit;
        float gap = displayGap * pxPerUnit;

        Vector3 centre = cam.WorldToScreenPoint(displayWorldPosition);
        float centreX = centre.x;
        float centreY = Screen.height - centre.y; // GUI y points down

        // A column: the first strike is at the top.
        float total = slotTimers.Length * size + (slotTimers.Length - 1) * gap;

        // Each strike keeps its own slot, so nothing shifts when
        // another strike wears off.
        for (int i = 0; i < slotTimers.Length; i++)
        {
            if (slotTimers[i] <= 0f)
                continue;

            Rect r = new Rect(
                centreX - size * 0.5f,
                centreY - total * 0.5f + i * (size + gap),
                size, size);

            // Slowly fades as the strike is about to wear off.
            float alpha = fadeOutTime <= 0f
                ? 1f
                : Mathf.Clamp01(slotTimers[i] / fadeOutTime);

            if (strikeTexture != null)
            {
                GUI.color = new Color(1f, 1f, 1f, alpha);
                GUI.DrawTexture(r, strikeTexture,
                                ScaleMode.StretchToFill, true);
            }
            else
            {
                Color c = strikeColor;
                c.a = alpha;
                GUI.color = c;
                GUI.DrawTexture(r, pixel);
            }
        }

        GUI.color = Color.white;
    }
}
