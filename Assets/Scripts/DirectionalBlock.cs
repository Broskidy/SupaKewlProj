using System.Collections;
using UnityEngine;

public enum BlockSide
{
    Top,
    Bottom,
    Left,
    Right
}

// Beat Saber style block. The player has to cut ALL the way through:
// go in through the safe side (the side with the notch) and come out of
// the opposite side. As the player passes through, the block splits
// open. Going in through any other side, leaving through any side
// other than the opposite one, or not finishing in time, costs a strike.
public class DirectionalBlock : MonoBehaviour
{
    [Header("Safe Side")]
    [Tooltip("The side the player must go IN through. They must then " +
             "come out of the opposite side.")]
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

    [Header("Cut")]
    [Tooltip("Seconds the halves take to fly apart and fade after a cut.")]
    public float finishTime = 0.4f;

    private enum CutState
    {
        NotEntered,   // waiting for the player to go in
        Inside,       // player is inside, having come in the right way
        ExitedFar     // player left through the far side, clearing it
    }

    private float timer;
    private bool resolved;
    private CutState state = CutState.NotEntered;

    private Rigidbody2D rb;
    private OffbeatBlockSplit split;
    private Transform playerTransform;
    private float playerRadius = 0.15f;

    private bool wasInside;
    private Vector2 lastLocal;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
    }

    void Start()
    {
        timer = interactionDuration;

        split = GetComponentInChildren<OffbeatBlockSplit>(true);

        GameObject player = GameObject.FindGameObjectWithTag("Player");

        if (player != null)
        {
            playerTransform = player.transform;

            CircleCollider2D circle = player.GetComponent<CircleCollider2D>();

            if (circle != null)
            {
                float scale = Mathf.Max(
                    Mathf.Abs(player.transform.lossyScale.x),
                    Mathf.Abs(player.transform.lossyScale.y));

                playerRadius = circle.radius * scale;
            }

            lastLocal = ToLocal(playerTransform.position);
            wasInside = IsInside(lastLocal);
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
            return;
        }

        if (playerTransform != null)
            TrackPlayer();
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

    // ------------------------------------------------------- cut logic

    // Player position relative to the block's centre, in world units.
    private Vector2 ToLocal(Vector3 worldPosition)
    {
        return (Vector2)(worldPosition - transform.position);
    }

    private Vector2 HalfExtents()
    {
        return new Vector2(
            Mathf.Abs(transform.localScale.x) * 0.5f,
            Mathf.Abs(transform.localScale.y) * 0.5f);
    }

    private bool IsInside(Vector2 local)
    {
        Vector2 h = HalfExtents();
        return Mathf.Abs(local.x) < h.x && Mathf.Abs(local.y) < h.y;
    }

    // Which side of the block a position is on (or nearest to).
    private BlockSide SideOf(Vector2 local)
    {
        Vector2 h = HalfExtents();

        if (Mathf.Abs(local.x) / h.x > Mathf.Abs(local.y) / h.y)
            return local.x > 0 ? BlockSide.Right : BlockSide.Left;

        return local.y > 0 ? BlockSide.Top : BlockSide.Bottom;
    }

    private static BlockSide Opposite(BlockSide side)
    {
        switch (side)
        {
            case BlockSide.Top: return BlockSide.Bottom;
            case BlockSide.Bottom: return BlockSide.Top;
            case BlockSide.Left: return BlockSide.Right;
            default: return BlockSide.Left;
        }
    }

    // 0 at the side the player comes in through, 1 at the far side.
    private float Progress(Vector2 local)
    {
        Vector2 h = HalfExtents();

        switch (safeSide)
        {
            case BlockSide.Top:
                return (h.y - local.y) / (2f * h.y);
            case BlockSide.Bottom:
                return (local.y + h.y) / (2f * h.y);
            case BlockSide.Right:
                return (h.x - local.x) / (2f * h.x);
            default:
                return (local.x + h.x) / (2f * h.x);
        }
    }

    // How far past the far edge a position is (negative if not yet).
    private float DistancePastFarEdge(Vector2 local)
    {
        Vector2 h = HalfExtents();

        switch (safeSide)
        {
            case BlockSide.Top: return -local.y - h.y;
            case BlockSide.Bottom: return local.y - h.y;
            case BlockSide.Right: return -local.x - h.x;
            default: return local.x - h.x;
        }
    }

    private void TrackPlayer()
    {
        Vector2 local = ToLocal(playerTransform.position);
        bool inside = IsInside(local);

        // Went in.
        if (inside && !wasInside)
        {
            if (state == CutState.NotEntered)
            {
                BlockSide entry = SideOf(lastLocal);

                if (entry == safeSide)
                {
                    state = CutState.Inside;
                }
                else
                {
                    Fail("WRONG SIDE! Went in through the " + entry);
                    return;
                }
            }
            else if (state == CutState.ExitedFar)
            {
                // Stepped back in before fully clearing the block.
                state = CutState.Inside;
            }
        }

        // Came out.
        if (!inside && wasInside)
        {
            if (state == CutState.Inside)
            {
                BlockSide exit = SideOf(local);

                if (exit == Opposite(safeSide))
                    state = CutState.ExitedFar;
                else
                    Fail("CUT CANCELLED! Left through the " + exit);

                if (resolved)
                    return;
            }
        }

        // Open the block as the player moves through it.
        if (split != null)
        {
            if (state == CutState.Inside)
                split.SetOpen(Progress(local));
            else if (state == CutState.ExitedFar)
                split.SetOpen(1f);
        }

        // Fully through: the whole player is past the far edge.
        if (state == CutState.ExitedFar &&
            DistancePastFarEdge(local) >= playerRadius)
        {
            Succeed();
            return;
        }

        wasInside = inside;
        lastLocal = local;
    }

    private void Succeed()
    {
        resolved = true;

        Debug.Log("SLICED! Went all the way through.");

        StartCoroutine(FinishRoutine());
    }

    // Halves swing fully open and fade, then the block is removed.
    private IEnumerator FinishRoutine()
    {
        float start = split != null ? split.Open : 1f;
        float t = 0f;

        while (t < finishTime)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / Mathf.Max(0.01f, finishTime));

            if (split != null)
            {
                split.SetOpen(Mathf.Lerp(start, 1.5f, k));
                split.SetAlpha(1f - k);
            }

            yield return null;
        }

        Destroy(gameObject);
    }

    private void Fail(string message)
    {
        if (resolved)
            return;

        resolved = true;

        Debug.Log(message);

        PlayerHealth health = playerHealth;

        if (health == null && playerTransform != null)
            health = playerTransform.GetComponent<PlayerHealth>();

        if (health != null)
            health.TakeDamage(damage);

        Destroy(gameObject);
    }

    // Kept so the old side hitboxes (now switched off) still compile.
    public void HandleSideContact(
        BlockSide touchedSide,
        PlayerHealth player)
    {
    }

    void MissBlock()
    {
        if (resolved)
            return;

        Fail("MISSED BLOCK!");
    }
}
