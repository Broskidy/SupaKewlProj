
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

    // Told when the player touches this arrow (the stage player listens, to
    // give a lane arrow its MISS). Unity sends the touch even when this
    // script is switched off.
    public System.Action<ArrowHazard> Touched;

    // False for an arrow that must stay when touched (a DDR hold).
    public bool removeOnTouch = true;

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

        if (Touched != null)
            Touched(this);

        if (removeOnTouch)
            Destroy(gameObject);
    }
}
