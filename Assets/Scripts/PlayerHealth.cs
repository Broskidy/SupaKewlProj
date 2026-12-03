
using UnityEngine;

public class PlayerHealth : MonoBehaviour
{
    [Header("Health")]
    public int maxHealth = 20;
    public int currentHealth;

    [Header("Damage Settings")]
    public float invulnerabilityTime = 0.5f;

    private float invulnerabilityTimer = 0f;

    void Start()
    {
        currentHealth = maxHealth;

        Debug.Log("Player HP: " + currentHealth);
    }

    void Update()
    {
        if (invulnerabilityTimer > 0)
        {
            invulnerabilityTimer -= Time.deltaTime;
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
