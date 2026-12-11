using UnityEngine;

// The two halves of a block. They sit together until the player cuts
// through, then swing open like a pair of doors that are hinged at the
// far end of the block (the end the player is heading for). The gap
// is widest where the player came in and closes up towards the hinge,
// so it looks like the block is being cut open as the player passes.
// Open goes from 0 (together) to 1 (fully open).
public class OffbeatBlockSplit : MonoBehaviour
{
    [Header("Halves (the sprites, used for fading)")]
    public Transform halfA;
    public Transform halfB;

    [Header("Hinges (what actually rotates)")]
    public Transform hingeA;
    public Transform hingeB;

    [Tooltip("How far each half swings open when Open = 1, in degrees.")]
    public float maxAngle = 40f;

    [Tooltip("How far each half also slides sideways, as a fraction of " +
             "the block's width, when Open = 1.")]
    public float slide = 0.15f;

    [Tooltip("Width of the whole block sprite, in the sprite's own units.")]
    public float width = 1.25f;

    private float open;
    private Vector3 baseA;
    private Vector3 baseB;
    private bool haveBase;

    private void CacheBase()
    {
        if (haveBase)
            return;

        if (hingeA != null) baseA = hingeA.localPosition;
        if (hingeB != null) baseB = hingeB.localPosition;

        haveBase = true;
    }

    public void SetOpen(float amount)
    {
        CacheBase();

        open = Mathf.Clamp(amount, 0f, 1.6f);

        float angle = open * maxAngle;
        float offset = open * slide * width;

        // The left half swings anticlockwise, the right half clockwise,
        // so their free ends (the entry side) move apart.
        if (hingeA != null)
        {
            hingeA.localPosition = baseA + new Vector3(-offset, 0f, 0f);
            hingeA.localRotation = Quaternion.Euler(0f, 0f, angle);
        }

        if (hingeB != null)
        {
            hingeB.localPosition = baseB + new Vector3(offset, 0f, 0f);
            hingeB.localRotation = Quaternion.Euler(0f, 0f, -angle);
        }
    }

    public float Open
    {
        get { return open; }
    }

    public void SetAlpha(float alpha)
    {
        Tint(halfA, alpha);
        Tint(halfB, alpha);
    }

    private static void Tint(Transform half, float alpha)
    {
        if (half == null)
            return;

        SpriteRenderer sr = half.GetComponent<SpriteRenderer>();
        if (sr == null)
            return;

        Color c = sr.color;
        c.a = alpha;
        sr.color = c;
    }
}
