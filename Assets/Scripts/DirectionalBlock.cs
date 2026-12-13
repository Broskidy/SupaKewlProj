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

    [Header("Colour")]
    [Tooltip("The colour the player must be to cut this block. Purple " +
             "means any colour works (the colour system is off).")]
    public PlayerPaint requiredPaint = PlayerPaint.Purple;

    [Tooltip("The block can be cut from any side. The side the player " +
             "first touches becomes the side they cut in from.")]
    public bool anyDirection = false;

    [Tooltip("Any-direction blocks only: how far the player has to travel " +
             "inside the block for it to count, as a fraction of the " +
             "block's size. 0.6 on a 1.5 block is 0.9 units.")]
    [Range(0.1f, 2f)] public float minCutFraction = 0.6f;

    [Header("Player Reference")]
    public PlayerHealth playerHealth;

    [Header("Movement")]
    public bool moves = false;
    public Vector2 moveDirection = Vector2.left;
    public float moveSpeed = 3f;

    [Header("Cut")]
    [Tooltip("Seconds the halves take to fly apart and fade after a cut.")]
    public float finishTime = 0.5f;

    private enum CutState
    {
        NotEntered,   // waiting for the player to go in
        Cutting       // player is cutting through, the right way
    }

    private float timer;
    private bool resolved;
    private CutState state = CutState.NotEntered;

    private Rigidbody2D rb;
    private OffbeatBlockSplit split;
    private Transform playerTransform;
    private PlayerColour playerColour;
    private float playerRadius = 0.15f;

    // Any-direction blocks: where the player came in, how far they have
    // travelled inside, and where they were last frame.
    private BlockSide entrySide;
    private float insideDistance;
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
            playerColour = player.GetComponent<PlayerColour>();

            CircleCollider2D circle = player.GetComponent<CircleCollider2D>();

            if (circle != null)
            {
                float scale = Mathf.Max(
                    Mathf.Abs(player.transform.lossyScale.x),
                    Mathf.Abs(player.transform.lossyScale.y));

                playerRadius = circle.radius * scale;
            }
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

    // Splits a position into how far along the cut it is (axial) and
    // how far off to the side (lateral). Axial 0 is the safe side's
    // edge and axial = length is the far edge. All in world units.
    private void Axes(
        Vector2 local,
        out float axial,
        out float lateral,
        out float length,
        out float halfWidth)
    {
        Vector2 h = HalfExtents();

        switch (safeSide)
        {
            case BlockSide.Top:
                axial = h.y - local.y;
                lateral = local.x;
                length = 2f * h.y;
                halfWidth = h.x;
                break;

            case BlockSide.Bottom:
                axial = local.y + h.y;
                lateral = local.x;
                length = 2f * h.y;
                halfWidth = h.x;
                break;

            case BlockSide.Right:
                axial = h.x - local.x;
                lateral = local.y;
                length = 2f * h.x;
                halfWidth = h.y;
                break;

            default:
                axial = local.x + h.x;
                lateral = local.y;
                length = 2f * h.x;
                halfWidth = h.y;
                break;
        }
    }

    // How far the block's picture is turned so the safe side is at the top.
    public static float SkinAngle(BlockSide side)
    {
        switch (side)
        {
            case BlockSide.Right: return -90f;
            case BlockSide.Bottom: return 180f;
            case BlockSide.Left: return 90f;
            default: return 0f;
        }
    }

    // The block's picture is turned so the safe side is at the top. This
    // turns a sideways position into the picture's own left/right.
    private float SkinSide(float lateral)
    {
        switch (safeSide)
        {
            case BlockSide.Bottom:
            case BlockSide.Right:
                return -lateral;
            default:
                return lateral;
        }
    }

    // Strict rules. The player is a circle, so the circle itself must
    // go in through the middle of the safe side, stay clear of the
    // block's walls the whole way, and come fully out of the far side.
    private void TrackPlayer()
    {
        Vector2 local = ToLocal(playerTransform.position);

        if (anyDirection)
        {
            TrackAnyDirection(local);
            return;
        }

        float axial, lateral, length, halfWidth;
        Axes(local, out axial, out lateral, out length, out halfWidth);

        // Room for the player's body between the block's two walls.
        float corridor = halfWidth - playerRadius;

        // Is the player's body touching the block at all?
        bool touching =
            axial > -playerRadius &&
            axial < length + playerRadius &&
            Mathf.Abs(lateral) < halfWidth + playerRadius;

        if (state == CutState.NotEntered)
        {
            if (!touching)
                return;

            // A coloured block can only be cut by a player of its colour.
            if (requiredPaint != PlayerPaint.Purple)
            {
                PlayerPaint now = playerColour != null
                    ? playerColour.Current
                    : PlayerPaint.Purple;

                if (now != requiredPaint)
                {
                    Fail("WRONG COLOUR! Needed " + requiredPaint +
                         ", was " + now);
                    return;
                }
            }

            // First contact. It has to be on the safe side, with the
            // whole body inside the width of the block.
            BlockSide contact = SideOf(local);

            if (contact != safeSide)
            {
                Fail("WRONG SIDE! Touched the " + contact);
                return;
            }

            if (Mathf.Abs(lateral) > corridor)
            {
                Fail("CLIPPED THE CORNER! Go through the middle.");
                return;
            }

            state = CutState.Cutting;
        }

        if (state == CutState.Cutting)
        {
            // Fully through: the whole body is past the far edge.
            if (axial >= length + playerRadius)
            {
                Succeed();
                return;
            }

            // Backed out of the safe side.
            if (axial <= -playerRadius)
            {
                Fail("CUT CANCELLED! Backed out.");
                return;
            }

            // Scraped a wall while inside.
            if (Mathf.Abs(lateral) > corridor)
            {
                Fail("HIT THE WALL! Stay in the middle.");
                return;
            }

            // The block is cut where the player is going through it, and
            // opens as the player moves along.
            if (split != null)
            {
                split.SetCut(
                    Mathf.Clamp01(axial / length),
                    SkinSide(lateral) / (2f * halfWidth));

                split.SetOpen(
                    Mathf.Clamp01(axial / length) * split.cuttingOpen);
            }
        }
    }

    // Any-direction blocks. The player's centre goes in through one side,
    // travels at least minCutFraction of the block's size inside it, and
    // comes out of a different side. Coming out too soon, or out of the
    // same side, doesn't count (and isn't a strike): the block stays and
    // can be tried again until its time runs out.
    private void TrackAnyDirection(Vector2 local)
    {
        bool inside = IsInside(local);

        if (state == CutState.NotEntered)
        {
            Vector2 h = HalfExtents();
            bool touching =
                Mathf.Abs(local.x) < h.x + playerRadius &&
                Mathf.Abs(local.y) < h.y + playerRadius;

            if (!touching)
                return;

            // A coloured block can only be touched by a player of its colour.
            if (requiredPaint != PlayerPaint.Purple)
            {
                PlayerPaint now = playerColour != null
                    ? playerColour.Current
                    : PlayerPaint.Purple;

                if (now != requiredPaint)
                {
                    Fail("WRONG COLOUR! Needed " + requiredPaint +
                         ", was " + now);
                    return;
                }
            }

            if (!inside)
                return;

            // Centre is in: this is the way in.
            entrySide = SideOf(local);
            safeSide = entrySide;
            insideDistance = 0f;
            lastLocal = local;
            state = CutState.Cutting;

            if (split != null)
                split.transform.localRotation =
                    Quaternion.Euler(0f, 0f, SkinAngle(entrySide));

            return;
        }

        if (inside)
        {
            insideDistance += Vector2.Distance(local, lastLocal);
            lastLocal = local;

            // Show the cut following the player along the way in.
            if (split != null)
            {
                float axial, lateral, length, halfWidth;
                Axes(local, out axial, out lateral, out length,
                     out halfWidth);

                split.SetCut(
                    Mathf.Clamp01(axial / length),
                    SkinSide(lateral) / (2f * halfWidth));

                split.SetOpen(
                    Mathf.Clamp01(axial / length) * split.cuttingOpen);
            }

            return;
        }

        // The player's centre has just come out.
        float needed = minCutFraction *
            Mathf.Max(HalfExtents().x, HalfExtents().y) * 2f;

        BlockSide exitSide = SideOf(local);

        if (insideDistance >= needed && exitSide != entrySide)
        {
            Succeed();
            return;
        }

        Debug.Log("Cut didn't count (travelled " +
                  insideDistance.ToString("0.00") + " of " +
                  needed.ToString("0.00") + ", out of the " + exitSide +
                  ", came in the " + entrySide + ")");

        // Start again: the block is still there.
        state = CutState.NotEntered;
        insideDistance = 0f;

        if (split != null)
            split.ResetCut();
    }

    private void Succeed()
    {
        resolved = true;

        Debug.Log("SLICED! Went all the way through.");

        OffbeatScore.Success();

        StartCoroutine(FinishRoutine());
    }

    // Halves swing fully open and fade, then the block is removed.
    private IEnumerator FinishRoutine()
    {
        float start = split != null ? split.Open : 0f;
        float t = 0f;

        while (t < finishTime)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / Mathf.Max(0.01f, finishTime));

            if (split != null)
            {
                split.SetOpen(Mathf.Lerp(start, split.finishOpen, k));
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
