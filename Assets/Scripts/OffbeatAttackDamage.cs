
using UnityEngine;

public class OffbeatAttackDamage : MonoBehaviour
{
    [SerializeField] private int damage = 1;

    // Told whenever the player touches this, whether or not it hurts (the
    // player can be invulnerable for a moment after a strike).
    public System.Action Touched;

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.CompareTag("Player"))
            return;

        if (Touched != null)
            Touched();

        PlayerHealth health =
            other.GetComponent<PlayerHealth>();

        if (health == null)
            health = other.GetComponentInParent<PlayerHealth>();

        if (health != null)
        {
            health.TakeDamage(damage);
        }
    }
}
