
using UnityEngine;

public class PlayerHealth : MonoBehaviour
{
    [Header("Health")]
    public int maxHealth = 20;
    public int currentHealth;

    [Header("Damage Settings")]
    public float invulnerabilityTime = 2f;

    [Tooltip("How many times the player flashes while invulnerable.")]
    public int flashCount = 8;

    [Range(0f, 1f)]
    public float flashAlpha = 0.15f;

    private float invulnerabilityTimer = 0f;
    private SpriteRenderer[] renderers;

    void Start()
    {
        currentHealth = maxHealth;
        renderers = GetComponentsInChildren<SpriteRenderer>();

        Debug.Log("Player HP: " + currentHealth);
    }

    void Update()
    {
        if (invulnerabilityTimer > 0)
        {
            invulnerabilityTimer -= Time.deltaTime;
        }

        UpdateFlash();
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

    public void TakeDamage(int damage)
    {
        if (invulnerabilityTimer > 0)
            return;

        currentHealth -= damage;

        currentHealth = Mathf.Max(0, currentHealth);

        invulnerabilityTimer = invulnerabilityTime;

        Debug.Log("Player HP: " + currentHealth);

        if (currentHealth <= 0)
        {
            Die();
        }
    }

    void Die()
    {
        Debug.Log("PLAYER DEFEATED");
    }

    public void Heal(int amount)
    {
        currentHealth += amount;

        currentHealth = Mathf.Min(
            currentHealth,
            maxHealth
        );

        Debug.Log("Player HP: " + currentHealth);
    }
}
