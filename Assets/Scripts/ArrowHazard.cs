
using UnityEngine;

public class ArrowHazard : MonoBehaviour
{
    [Header("Movement")]
    public Vector2 direction = Vector2.left;
    public float speed = 4f;
    public float lifetime = 5f;

    [Header("Damage")]
    public int damage = 1;
    public PlayerHealth playerHealth;

    private Rigidbody2D rb;
    private float timer;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
    }

    void Start()
    {
        timer = lifetime;
        transform.right = direction.normalized;
    }

    void FixedUpdate()
    {
        rb.MovePosition(
            rb.position + direction.normalized * speed * Time.fixedDeltaTime
        );
    }

    void Update()
    {
        timer -= Time.deltaTime;

        if (timer <= 0)
        {
            Destroy(gameObject);
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.CompareTag("Player"))
            return;

        if (playerHealth != null)
        {
            playerHealth.TakeDamage(damage);
        }

        Destroy(gameObject);
    }
}
