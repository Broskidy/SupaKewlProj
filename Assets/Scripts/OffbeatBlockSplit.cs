using UnityEngine;

// The two halves of a block. They sit together until the player cuts
// through, then slide apart. Open goes from 0 (together) to 1 (fully
// apart). The halves are split down the middle of the sprite, so they
// move sideways relative to the way the player is travelling.
public class OffbeatBlockSplit : MonoBehaviour
{
    public Transform halfA;
    public Transform halfB;

    [Tooltip("Width of the whole block sprite, in the sprite's own units.")]
    public float width = 1.25f;

    [Tooltip("How far each half slides, as a fraction of the width.")]
    public float maxSlide = 0.45f;

    private float open;

    public void SetOpen(float amount)
    {
        open = Mathf.Clamp01(amount);

        float offset = open * maxSlide * width;

        if (halfA != null)
            halfA.localPosition = new Vector3(-offset, 0f, 0f);

        if (halfB != null)
            halfB.localPosition = new Vector3(offset, 0f, 0f);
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
