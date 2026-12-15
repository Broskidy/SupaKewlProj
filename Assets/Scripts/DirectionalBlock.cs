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

    [Header("Tilt")]
    [Tooltip("Turns the whole block anticlockwise by this many degrees " +
             "(any angle). The safe side, the cut and the picture all turn " +
             "with it. 0 = upright.")]
    public float tilt = 0f;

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

    [Header("Look")]
    [Tooltip("Seconds the block takes to fade in when it appears.")]
    public float appearSeconds = 0.25f;

    [Tooltip("The block blinks during its last this many seconds if it " +
             "has not been cut, so you can see its time is nearly up.")]
    public float warnSeconds = 0.4f;

    [Tooltip("Blinks per second while its time is nearly up.")]
    public float blinkRate = 12f;

    [Tooltip("Seconds a block that was failed takes to go grey and fade.")]
    public float fizzleSeconds = 0.3f;

    private enum CutState
    {
        NotEntered,   // waiting for the player to go in
        Cutting       // player is cutting through, the right way
    }

    private const int sliceSparks = 16;

    private float timer;
    private float age;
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

    // Where the player was while cutting, for grading: for normal blocks
    // x = how far along the cut and y = sideways from the middle; for
    // any-direction blocks the position relative to the block's centre.
    private readonly System.Collections.Generic.List<Vector2> cutPath =
        new System.Collections.Generic.List<Vector2>();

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

        age += Time.deltaTime;
        timer -= Time.deltaTime;

        if (timer <= 0)
        {
            MissBlock();
            return;
        }

        if (playerTransform != null)
            TrackPlayer();

        // After tracking, so a block the player has just gone into stops
        // blinking in the same frame.
        if (!resolved)
            UpdateLook();
    }

    // The block fades in when it appears, and blinks when its time is nearly
    // up (as long as nobody is cutting it).
    private void UpdateLook()
    {
        if (split == null)
            return;

        float alpha = appearSeconds <= 0.001f
            ? 1f
            : Mathf.Clamp01(age / appearSeconds);

        if (state == CutState.NotEntered && timer <= warnSeconds)
        {
            bool bright = Mathf.FloorToInt(timer * blinkRate) % 2 == 0;
            alpha *= bright ? 1f : 0.35f;
        }

        split.SetAlpha(alpha);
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

    // Turns the block (and everything about how it is cut) anticlockwise.
    public void SetTilt(float degrees)
    {
        tilt = degrees;
        transform.rotation = Quaternion.Euler(0f, 0f, degrees);
    }

    // Turns a vector anticlockwise by some degrees.
    private static Vector2 Turn(Vector2 v, float degrees)
    {
        if (Mathf.Abs(degrees) < 0.0001f)
            return v;

        float r = degrees * Mathf.Deg2Rad;
        float c = Mathf.Cos(r);
        float s = Mathf.Sin(r);

        return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
    }

    // Player position relative to the block's centre, in the block's own
    // (untilted) directions, in world units.
    private Vector2 ToLocal(Vector3 worldPosition)
    {
        return Turn((Vector2)(worldPosition - transform.position), -tilt);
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
            cutPath.Add(new Vector2(axial, lateral));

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
            cutPath.Clear();
            cutPath.Add(local);

            if (split != null)
                split.transform.localRotation =
                    Quaternion.Euler(0f, 0f, SkinAngle(entrySide));

            return;
        }

        if (inside)
        {
            insideDistance += Vector2.Distance(local, lastLocal);
            lastLocal = local;
            cutPath.Add(local);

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
        cutPath.Clear();

        if (split != null)
            split.ResetCut();
    }

    private void Succeed()
    {
        resolved = true;

        Debug.Log("SLICED! Went all the way through.");

        // Graded by how straight and central the cut was.
        OffbeatScore.Judge(
            OffbeatScore.GradeFromDistance(CutRatio()), transform.position);

        SliceBurst();
        StartCoroutine(FinishRoutine());
    }

    // The way the player went through the block: from the safe side to the
    // far side (for an any-direction block, from where they went in to where
    // they came out).
    private Vector2 CutDirection()
    {
        if (anyDirection && cutPath.Count >= 2)
        {
            Vector2 d = cutPath[cutPath.Count - 1] - cutPath[0];

            if (d.sqrMagnitude > 0.0001f)
                return Turn(d.normalized, tilt);
        }

        Vector2 local;

        switch (safeSide)
        {
            case BlockSide.Top: local = Vector2.down; break;
            case BlockSide.Bottom: local = Vector2.up; break;
            case BlockSide.Left: local = Vector2.right; break;
            default: local = Vector2.left; break;
        }

        return Turn(local, tilt);
    }

    // Sparks fly off sideways along the whole cut, in the block's colour with
    // some white, like the sparks of a Beat Saber slice.
    private void SliceBurst()
    {
        Vector2 centre = transform.position;
        Vector2 along = CutDirection();
        Vector2 across = new Vector2(-along.y, along.x);

        Vector2 h = HalfExtents();
        Vector2 alongLocal = Turn(along, -tilt);
        float reach = Mathf.Abs(alongLocal.x) * h.x +
                      Mathf.Abs(alongLocal.y) * h.y;

        Color body = split != null ? split.SparkColour : Color.white;
        bool clip = split == null || split.ClipsToArena;

        for (int i = 0; i < sliceSparks; i++)
        {
            float where = Random.Range(-0.9f, 0.9f) * reach;
            float side = Random.value < 0.5f ? -1f : 1f;

            Vector2 at = centre + along * where;
            Vector2 vel = across * side * Random.Range(1.5f, 5f) +
                          along * Random.Range(0.3f, 2.5f);

            Color c = Random.value < 0.35f ? Color.white : body;

            OffbeatSparkBit.Spawn(
                at, vel, Random.Range(0.3f, 0.55f), c,
                Random.value < 0.5f ? 1f : 2f, 2, clip);
        }
    }

    // Halves swing fully open and fade, then the block is removed.
    private IEnumerator FinishRoutine()
    {
        float start = split != null ? split.Open : 0f;
        float solid = split != null ? split.Alpha : 1f;
        float t = 0f;

        while (t < finishTime)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / Mathf.Max(0.01f, finishTime));

            if (split != null)
            {
                split.SetOpen(Mathf.Lerp(start, split.finishOpen, k));
                split.SetAlpha(solid * (1f - k));
            }

            yield return null;
        }

        Destroy(gameObject);
    }

    // A block that was failed goes grey and fades, instead of vanishing.
    private IEnumerator FizzleRoutine()
    {
        float solid = split.Alpha;
        float t = 0f;

        while (t < fizzleSeconds)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / Mathf.Max(0.01f, fizzleSeconds));

            split.SetGrey(Mathf.Lerp(1f, 0.4f, Mathf.Min(1f, k * 3f)));
            split.SetAlpha(solid * (1f - k));

            yield return null;
        }

        Destroy(gameObject);
    }

    // 0 = straight through the exact middle without turning, bigger = more
    // off-centre or more wandering around inside the block.
    private float CutRatio()
    {
        if (cutPath.Count < 2)
            return 0f;

        if (!anyDirection)
        {
            // x = along the cut, y = sideways from the middle.
            float axial, lateral, length, halfWidth;
            Axes(Vector2.zero, out axial, out lateral, out length, out halfWidth);

            float corridor = Mathf.Max(0.05f, halfWidth - playerRadius);
            float sumOff = 0f, sideways = 0f, backwards = 0f;

            for (int i = 0; i < cutPath.Count; i++)
            {
                sumOff += Mathf.Abs(cutPath[i].y);

                if (i > 0)
                {
                    sideways += Mathf.Abs(cutPath[i].y - cutPath[i - 1].y);
                    backwards += Mathf.Max(0f, cutPath[i - 1].x - cutPath[i].x);
                }
            }

            float meanOff = sumOff / cutPath.Count / corridor;
            float turning = sideways / Mathf.Max(0.05f, length) * 0.5f;
            float retreat = backwards / Mathf.Max(0.05f, length);

            return meanOff + turning + retreat;
        }

        // Any direction: the ideal is a straight line from where you went in
        // to where you came out, passing through the block's centre.
        Vector2 a = cutPath[0];
        Vector2 b = cutPath[cutPath.Count - 1];
        Vector2 dir = b - a;
        float len = dir.magnitude;

        if (len < 0.01f)
            return 1f;

        dir /= len;
        Vector2 normal = new Vector2(-dir.y, dir.x);

        Vector2 h = HalfExtents();
        float room = Mathf.Max(0.1f, Mathf.Min(h.x, h.y) - playerRadius);

        // How far the straight line misses the centre.
        float centreMiss = Mathf.Abs(Vector2.Dot(-a, normal));

        // How far the real path wandered from that line.
        float wander = 0f, turned = 0f;

        for (int i = 0; i < cutPath.Count; i++)
        {
            wander += Mathf.Abs(Vector2.Dot(cutPath[i] - a, normal));

            if (i > 0)
                turned += Mathf.Abs(Vector2.Dot(cutPath[i] - cutPath[i - 1], normal));
        }

        wander /= cutPath.Count;

        return (centreMiss + wander) / room + turned / Mathf.Max(0.05f, len) * 0.5f;
    }

    private void Fail(string message)
    {
        if (resolved)
            return;

        resolved = true;

        OffbeatScore.Judge(OffbeatGrade.Miss, transform.position);

        Debug.Log(message);

        PlayerHealth health = playerHealth;

        if (health == null && playerTransform != null)
            health = playerTransform.GetComponent<PlayerHealth>();

        if (health != null)
            health.TakeDamage(damage);

        // Goes grey and fades (the stage clears it later if it can't).
        if (split != null)
            StartCoroutine(FizzleRoutine());
        else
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
