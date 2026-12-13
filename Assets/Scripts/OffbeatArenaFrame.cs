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

    // min / max are the corners of the arena's inside, in world units.
    public void Apply(Vector2 min, Vector2 max)
    {
        if (!Found)
            return;

        Vector2 centre = (min + max) * 0.5f;
        Vector2 size = max - min;

        top.localPosition = new Vector3(centre.x, max.y, 0f);
        top.localScale = new Vector3(size.x + Thickness, Thickness, 1f);

        bottom.localPosition = new Vector3(centre.x, min.y, 0f);
        bottom.localScale = new Vector3(size.x + Thickness, Thickness, 1f);

        left.localPosition = new Vector3(min.x, centre.y, 0f);
        left.localScale = new Vector3(Thickness, size.y + Thickness, 1f);

        right.localPosition = new Vector3(max.x, centre.y, 0f);
        right.localScale = new Vector3(Thickness, size.y + Thickness, 1f);
    }
}
