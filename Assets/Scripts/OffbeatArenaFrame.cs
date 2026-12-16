using UnityEngine;

// The four white border lines around the battle arena. Finds them under the
// "BattleArena" object in the scene and moves/stretches them to match a new
// arena rectangle, so the stage player can resize the arena mid-battle.
public class OffbeatArenaFrame
{
    private const float Thickness = 0.08f;

    private Transform top;
    private Transform bottom;
    private Transform left;
    private Transform right;

    public bool Found
    {
        get { return top != null && bottom != null && left != null && right != null; }
    }

    public OffbeatArenaFrame()
    {
        GameObject arena = GameObject.Find("BattleArena");

        if (arena == null)
        {
            Debug.LogWarning(
                "Offbeat: no object called BattleArena found, " +
                "so the arena borders can't be resized.");
            return;
        }

        // Tell the four borders apart by where they sit (not by name), so
        // a differently named border still works.
        foreach (Transform child in arena.transform)
        {
            Vector3 p = child.localPosition;

            if (Mathf.Abs(p.x) > Mathf.Abs(p.y))
            {
                if (p.x < 0) left = child; else right = child;
            }
            else
            {
                if (p.y < 0) bottom = child; else top = child;
            }
        }

        if (!Found)
        {
            Debug.LogWarning(
                "Offbeat: expected 4 border objects under BattleArena " +
                "(top, bottom, left, right).");
        }
    }

    private Vector2 placedMin, placedMax;
    private bool placed;

    // The beat pulse: right after a beat of the song the border is thicker, and settles back.
    private const float PulseSeconds = 0.2f;
    private const float PulseSwell = 1.2f;
    private float pulse;                 // 1 right after a beat, 0 when it has settled
    private float pulseStrength = 1f;    // 1 for an ordinary beat, more for a big hit

    // min / max are the corners of the arena's inside, in world units.
    public void Apply(Vector2 min, Vector2 max)
    {
        placedMin = min;
        placedMax = max;
        placed = true;
        Draw();
    }

    // A beat of the song: the border swells at once and settles back in a moment.
    // `strength` is 1 for an ordinary beat, and more for one of the song's big hits.
    public void Beat(float strength)
    {
        // (a hit that comes while the last one is still swollen keeps the bigger swell)
        pulseStrength = pulse > 0.5f ? Mathf.Max(pulseStrength, strength) : strength;
        pulse = 1f;
        Draw();
    }

    // Call every frame.
    public void Tick(float deltaTime)
    {
        if (pulse <= 0f)
            return;

        pulse = Mathf.Max(0f, pulse - deltaTime / PulseSeconds);
        Draw();
    }

    // How thick the border is right now (for tests).
    public float CurrentThickness
    {
        get { return Thickness * (1f + PulseSwell * pulseStrength * pulse * pulse); }
    }

    private void Draw()
    {
        if (!Found || !placed)
            return;

        float t = CurrentThickness;
        Vector2 centre = (placedMin + placedMax) * 0.5f;
        Vector2 size = placedMax - placedMin;

        top.localPosition = new Vector3(centre.x, placedMax.y, 0f);
        top.localScale = new Vector3(size.x + t, t, 1f);

        bottom.localPosition = new Vector3(centre.x, placedMin.y, 0f);
        bottom.localScale = new Vector3(size.x + t, t, 1f);

        left.localPosition = new Vector3(placedMin.x, centre.y, 0f);
        left.localScale = new Vector3(t, size.y + t, 1f);

        right.localPosition = new Vector3(placedMax.x, centre.y, 0f);
        right.localScale = new Vector3(t, size.y + t, 1f);
    }
}
