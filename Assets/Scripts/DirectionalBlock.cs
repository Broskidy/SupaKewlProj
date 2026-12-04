
using UnityEngine;

public enum BlockSide
{
    Top,
    Bottom,
    Left,
    Right
}

public class DirectionalBlock : MonoBehaviour
{
    [Header("Safe Side")]
    public BlockSide safeSide = BlockSide.Top;

    [Header("Interaction")]
    public float interactionDuration = 3f;
    public int damage = 1;

    [Header("Player Reference")]
    public PlayerHealth playerHealth;

    [Header("Movement")]
    public bool moves = false;
    public Vector2 moveDirection = Vector2.left;
    public float moveSpeed = 3f;

    private float timer;
    private bool resolved;

    private Rigidbody2D rb;
    private SideHitbox[] sides;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();

        sides = GetComponentsInChildren<SideHitbox>();
    }

    void Start()
    {
        timer = interactionDuration;

        foreach (SideHitbox side in sides)
        {
            side.SetAppearance(side.side == safeSide);
        }
    }

    void Update()
    {
        if (resolved)
            return;

        timer -= Time.deltaTime;

        if (timer <= 0)
        {
            MissBlock();
        }
    }

    void FixedUpdate()
    {
        if (resolved || !moves)
            return;

        Vector2 direction = moveDirection.normalized;

        rb.MovePosition(
            rb.position +
            direction * moveSpeed * Time.fixedDeltaTime
        );
    }

    public void HandleSideContact(
        BlockSide touchedSide,
        PlayerHealth player)
    {
        if (resolved)
            return;

        resolved = true;

        if (touchedSide == safeSide)
        {
            Debug.Log("PERFECT! Correct side!");

            Destroy(gameObject);
        }
        else
        {
            Debug.Log("WRONG SIDE!");

            player.TakeDamage(damage);

            Destroy(gameObject);
        }
    }

    void MissBlock()
    {
        if (resolved)
            return;

        resolved = true;

        Debug.Log("MISSED BLOCK!");

        if (playerHealth != null)
        {
            playerHealth.TakeDamage(damage);
        }

        Destroy(gameObject);
    }
}
