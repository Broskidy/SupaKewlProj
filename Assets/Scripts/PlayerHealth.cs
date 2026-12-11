using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

// Three strikes and you're out. Every hit adds a strike. A strike
// wears off by itself after strikeRecoveryTime seconds, and green
// Osu circles remove one strike when you land them.
public class PlayerHealth : MonoBehaviour
{
    [Header("Strikes")]
    public int maxStrikes = 3;

    [Tooltip("Seconds until a strike wears off on its own.")]
    public float strikeRecoveryTime = 10f;

    [Header("Damage Settings")]
    public float invulnerabilityTime = 2f;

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

    [Tooltip("Middle of the strike squares, in world units. " +
             "The arena's bottom edge is at y = -3.5.")]
    public Vector2 displayWorldPosition = new Vector2(0f, -4.25f);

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

    // Seconds left on each strike that is currently counting.
    private readonly List<float> strikeTimers = new List<float>();

    private float invulnerabilityTimer = 0f;
    private SpriteRenderer[] renderers;
    private bool dead;
    private Texture2D pixel;

    public int Strikes
    {
        get { return strikeTimers.Count; }
    }

    public bool IsDead
    {
        get { return dead; }
    }

    void Start()
    {
        renderers = GetComponentsInChildren<SpriteRenderer>();

        if (strikeTexture == null)
            strikeTexture = Resources.Load<Texture2D>("UI/strike");

        pixel = new Texture2D(1, 1);
        pixel.SetPixel(0, 0, Color.white);
        pixel.Apply();

        Debug.Log("Strikes: 0 / " + maxStrikes);
    }

    void Update()
    {
        if (invulnerabilityTimer > 0)
            invulnerabilityTimer -= Time.deltaTime;

        if (!dead)
            UpdateStrikeTimers();

        UpdateFlash();
    }

    private void UpdateStrikeTimers()
    {
        for (int i = strikeTimers.Count - 1; i >= 0; i--)
        {
            strikeTimers[i] -= Time.deltaTime;

            if (strikeTimers[i] <= 0f)
            {
                strikeTimers.RemoveAt(i);
                Debug.Log("A strike wore off. Strikes: " +
                          Strikes + " / " + maxStrikes);
            }
        }
    }

    // Every hit is one strike, whatever its damage number says.
    public void TakeDamage(int damage)
    {
        if (dead || invulnerabilityTimer > 0)
            return;

        strikeTimers.Add(strikeRecoveryTime);
        invulnerabilityTimer = invulnerabilityTime;

        Debug.Log("STRIKE! Strikes: " + Strikes + " / " + maxStrikes);

        if (Strikes >= maxStrikes)
            Die();
    }

    // Removes strikes, oldest first.
    public void Heal(int amount)
    {
        if (dead)
            return;

        for (int i = 0; i < amount && strikeTimers.Count > 0; i++)
            strikeTimers.RemoveAt(0);

        Debug.Log("Strike removed. Strikes: " +
                  Strikes + " / " + maxStrikes);
    }

    void Die()
    {
        dead = true;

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

        if (invulnerabilityTimer > 0 && flashCount > 0)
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

    // Simple placeholder display: one square per strike, in slots
    // centred under the bottom middle of the arena.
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

        float total = maxStrikes * size + (maxStrikes - 1) * gap;
        // Slots stay in place so strikes fill in from the left.
        int strikes = Mathf.Min(Strikes, maxStrikes);

        for (int i = 0; i < strikes; i++)
        {
            Rect r = new Rect(
                centreX - total * 0.5f + i * (size + gap),
                centreY - size * 0.5f,
                size, size);

            // Slowly fades as the strike is about to wear off.
            float alpha = fadeOutTime <= 0f
                ? 1f
                : Mathf.Clamp01(strikeTimers[i] / fadeOutTime);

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
