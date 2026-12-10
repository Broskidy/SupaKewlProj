using UnityEngine;

// The Osu-style approach ring: starts large and shrinks onto the orb
// exactly when the orb's timer ends.
public class OffbeatOrbRing : MonoBehaviour
{
    public float duration = 1.8f;
    public float startScale = 2.4f;

    private float elapsed;

    void Update()
    {
        elapsed += Time.deltaTime;

        float t = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, duration));
        float s = Mathf.Lerp(startScale, 1f, t);

        transform.localScale = new Vector3(s, s, 1f);
    }
}
