
using UnityEngine;

[RequireComponent(typeof(Rigidbody2D))]
public class PlayerMovement : MonoBehaviour
{
    [Header("Movement")]
    public float moveSpeed = 5f;

    [Tooltip("Holding Shift multiplies the speed by this (a slower, " +
             "more careful move).")]
    [Range(0.1f, 1f)] public float slowMultiplier = 0.75f;

    [Header("Arena Boundaries")]
    public Vector2 minBounds = new Vector2(-5.85f, -3.35f);
    public Vector2 maxBounds = new Vector2(5.85f, 3.35f);

    private Rigidbody2D rb;
    private Vector2 movementInput;
    private bool slow;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();

        // The player moves in physics steps (50 a second) but the screen is
        // drawn 60 or more times a second. Without this the pixel stands
        // still for one frame in every six and then jumps, which looks like
        // a stutter. Interpolation draws it smoothly between the steps.
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;
    }

    void Update()
    {
        float horizontal = Input.GetAxisRaw("Horizontal");
        float vertical = Input.GetAxisRaw("Vertical");

        movementInput = new Vector2(horizontal, vertical);

        // Prevent diagonal movement being faster
        movementInput = movementInput.normalized;

        slow = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
    }

    void FixedUpdate()
    {
        Vector2 newPosition = rb.position +
            movementInput * moveSpeed * (slow ? slowMultiplier : 1f) *
            Time.fixedDeltaTime;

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

