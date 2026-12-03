
using UnityEngine;

[RequireComponent(typeof(Rigidbody2D))]
public class PlayerMovement : MonoBehaviour
{
    [Header("Movement")]
    public float moveSpeed = 5f;

    [Header("Arena Boundaries")]
    public Vector2 minBounds = new Vector2(-5.85f, -3.35f);
    public Vector2 maxBounds = new Vector2(5.85f, 3.35f);

    private Rigidbody2D rb;
    private Vector2 movementInput;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
    }

    void Update()
    {
        float horizontal = Input.GetAxisRaw("Horizontal");
        float vertical = Input.GetAxisRaw("Vertical");

        movementInput = new Vector2(horizontal, vertical);

        // Prevent diagonal movement being faster
        movementInput = movementInput.normalized;
    }

    void FixedUpdate()
    {
        Vector2 newPosition = rb.position +
            movementInput * moveSpeed * Time.fixedDeltaTime;

        // Keep player inside the battle arena
        newPosition.x = Mathf.Clamp(
            newPosition.x,
            minBounds.x,
            maxBounds.x
        );

        newPosition.y = Mathf.Clamp(
            newPosition.y,
            minBounds.y,
            maxBounds.y
        );

        rb.MovePosition(newPosition);
    }
}

