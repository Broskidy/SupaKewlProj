using UnityEngine;

// Osu-style timer: the orb starts big and shrinks down to its real
// size exactly when its timer ends. The player must be inside the
// orb at that moment.
public class OffbeatOrbShrink : MonoBehaviour
{
    public float duration = 1.8f;
    public float startMultiplier = 2.2f;

    private Vector3 finalScale;
    private float elapsed;

    void Awake()
    {
        finalScale = transform.localScale;
    }

    void Update()
    {
        elapsed += Time.deltaTime;

        float t = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, duration));
        float m = Mathf.Lerp(startMultiplier, 1f, t);

        transform.localScale = finalScale * m;
    }
}
