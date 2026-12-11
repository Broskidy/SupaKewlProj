using System.Collections.Generic;
using UnityEngine;

// Puts the pixel-art sprites (Assets/Resources/Attacks) onto the attack
// prefabs when the stage player spawns them. All sprites are imported at
// 24 pixels per unit so every pixel is the same size on screen.
public static class OffbeatAttackSkin
{
    private static readonly Dictionary<string, Sprite> cache =
        new Dictionary<string, Sprite>();

    private static Sprite Get(string spriteName)
    {
        Sprite sprite;

        if (cache.TryGetValue(spriteName, out sprite) && sprite != null)
            return sprite;

        sprite = Resources.Load<Sprite>("Attacks/" + spriteName);

        if (sprite == null)
            Debug.LogWarning("Missing attack sprite: " + spriteName);
        else
            cache[spriteName] = sprite;

        return sprite;
    }

    private static readonly Dictionary<string, Material> materials =
        new Dictionary<string, Material>();

    // Every sprite gets its own material with its own texture. Without
    // this, attacks that are drawn in the same batch can all end up
    // showing the texture of just one of them.
    private static void SetSprite(SpriteRenderer sr, Sprite sprite)
    {
        sr.sprite = sprite;

        Material shared = sr.sharedMaterial;
        if (shared == null)
            return;

        Material m;

        if (!materials.TryGetValue(sprite.name, out m) || m == null)
        {
            m = new Material(shared);
            m.name = "Attack_" + sprite.name;
            m.mainTexture = sprite.texture;
            materials[sprite.name] = m;
        }

        sr.sharedMaterial = m;
    }

    public static void Apply(
        GameObject instance,
        OffbeatAttack settings,
        float arrowHitboxSize,
        float orbBodyAlpha)
    {
        switch (settings.attackType)
        {
            case OffbeatAttackType.Arrow:
                SkinArrow(instance, settings, arrowHitboxSize);
                break;

            case OffbeatAttackType.Circle:
                SkinOrb(instance, settings, orbBodyAlpha);
                break;

            case OffbeatAttackType.DirectionalBlock:
                SkinBlock(instance, settings);
                break;
        }
    }

    // Draw order: arrows on top, then blocks, then orbs.
    public static void ApplySorting(GameObject instance)
    {
        foreach (SpriteRenderer r in
                 instance.GetComponentsInChildren<SpriteRenderer>(true))
        {
            r.sortingOrder = GetOrder(r.sprite);
        }
    }

    private static int GetOrder(Sprite sprite)
    {
        if (sprite == null)
            return -1;

        string n = sprite.name;

        if (n.StartsWith("arrow")) return -1;
        if (n.StartsWith("block")) return -2;
        if (n.StartsWith("orb")) return -4;

        return -1;
    }

    // ------------------------------------------------------------ arrows

    private static void SkinArrow(
        GameObject instance, OffbeatAttack s, float hitbox)
    {
        string dir = FacingName(s);
        Sprite sprite = Get("arrow_" + dir);
        if (sprite == null) return;

        // The prefab's own square is hidden; each arrow gets its own
        // child renderer so every arrow keeps its own sprite.
        SpriteRenderer root = instance.GetComponent<SpriteRenderer>();
        if (root != null)
            root.enabled = false;

        instance.transform.localScale =
            new Vector3(s.size.x, s.size.y, 1f);

        GameObject skin = new GameObject("Skin");
        skin.transform.SetParent(instance.transform, false);

        SpriteRenderer sr = skin.AddComponent<SpriteRenderer>();
        SetSprite(sr, sprite);

        Vector2 natural = sprite.bounds.size;
        skin.transform.localScale =
            new Vector3(1f / natural.x, 1f / natural.y, 1f);

        BoxCollider2D box = instance.GetComponent<BoxCollider2D>();

        // The hitbox is the exact outline of the arrow sprite.
        if (AddShapeCollider(skin, sprite))
        {
            if (box != null)
            {
                box.enabled = false;
                Object.Destroy(box);
            }

            return;
        }

        // Fallback if the sprite has no physics shape: a fixed box.
        if (box != null)
        {
            box.size = new Vector2(
                hitbox / Mathf.Abs(s.size.x),
                hitbox / Mathf.Abs(s.size.y));
            box.offset = Vector2.zero;
        }
    }

    // Builds a trigger collider that follows the sprite's own outline.
    private static bool AddShapeCollider(GameObject target, Sprite sprite)
    {
        int shapes = sprite.GetPhysicsShapeCount();

        if (shapes == 0)
            return false;

        PolygonCollider2D poly = target.AddComponent<PolygonCollider2D>();
        poly.isTrigger = true;
        poly.pathCount = shapes;

        List<Vector2> points = new List<Vector2>();

        for (int i = 0; i < shapes; i++)
        {
            points.Clear();
            sprite.GetPhysicsShape(i, points);
            poly.SetPath(i, points);
        }

        return true;
    }

    private static string FacingName(OffbeatAttack s)
    {
        switch (s.arrowFacing)
        {
            case OffbeatArrowFacing.Up: return "up";
            case OffbeatArrowFacing.Down: return "down";
            case OffbeatArrowFacing.Left: return "left";
            case OffbeatArrowFacing.Right: return "right";
        }

        // Auto: point the way the arrow is travelling.
        Vector2 d = TravelDirection(s);

        if (Mathf.Abs(d.x) > Mathf.Abs(d.y))
            return d.x >= 0 ? "right" : "left";

        return d.y >= 0 ? "up" : "down";
    }

    private static Vector2 TravelDirection(OffbeatAttack s)
    {
        if (s.movementType == OffbeatMovementType.Straight &&
            s.straightPath != null && s.straightPath.Count >= 2)
        {
            return s.straightPath[1] - s.straightPath[0];
        }

        if (s.movementType == OffbeatMovementType.BezierSpline &&
            s.path != null && s.path.Count >= 2)
        {
            return s.path[1].position - s.path[0].position;
        }

        return Vector2.down;
    }

    // -------------------------------------------------------------- orbs

    private static void SkinOrb(
        GameObject instance, OffbeatAttack s, float bodyAlpha)
    {
        SpriteRenderer sr = instance.GetComponent<SpriteRenderer>();
        if (sr == null) return;

        string colour;
        switch (s.color)
        {
            case OffbeatAttackColor.Red: colour = "red"; break;
            case OffbeatAttackColor.Blue: colour = "blue"; break;
            case OffbeatAttackColor.Yellow: colour = "yellow"; break;
            default: colour = "green"; break;
        }

        Sprite body = Get("orb_" + colour);
        if (body == null) return;

        SetSprite(sr, body);
        sr.color = new Color(1f, 1f, 1f, bodyAlpha);

        Vector2 natural = body.bounds.size;

        instance.transform.localScale = new Vector3(
            s.size.x / natural.x, s.size.y / natural.y, 1f);

        // Starts big and shrinks onto its real size as the timer runs.
        // Added after the final scale is set, so it remembers it.
        OffbeatOrbShrink shrink =
            instance.AddComponent<OffbeatOrbShrink>();
        shrink.duration = s.duration;
    }

    // ------------------------------------------------------------ blocks

    private static readonly Dictionary<string, Sprite> halves =
        new Dictionary<string, Sprite>();

    private static Sprite MakeHalf(
        Sprite whole, Rect rect, Vector2 pivot, string suffix)
    {
        string key = whole.name + suffix;
        Sprite half;

        if (halves.TryGetValue(key, out half) && half != null)
            return half;

        half = Sprite.Create(
            whole.texture, rect, pivot, whole.pixelsPerUnit);
        half.name = key;

        halves[key] = half;
        return half;
    }

    private static void SkinBlock(
        GameObject instance, OffbeatAttack s)
    {
        string colour =
            (s.color == OffbeatAttackColor.Blue ||
             s.color == OffbeatAttackColor.Green) ? "blue" : "red";

        Sprite sprite = Get("block_" + colour);
        if (sprite == null) return;

        // The block's own square is hidden. The side hitboxes keep
        // their positions, so the sprite lives on a child that is
        // turned so the notch faces the safe side.
        SpriteRenderer root = instance.GetComponent<SpriteRenderer>();
        if (root != null)
            root.enabled = false;

        foreach (SideHitbox side in
                 instance.GetComponentsInChildren<SideHitbox>(true))
        {
            SpriteRenderer sr = side.GetComponent<SpriteRenderer>();
            if (sr != null)
                sr.enabled = false;
        }

        // The block's four side triggers are no longer used: the block
        // now tracks the player cutting through it.
        foreach (SideHitbox side in
                 instance.GetComponentsInChildren<SideHitbox>(true))
        {
            side.gameObject.SetActive(false);
        }

        GameObject skin = new GameObject("Skin");
        skin.transform.SetParent(instance.transform, false);

        Vector2 natural = sprite.bounds.size;
        skin.transform.localScale =
            new Vector3(1f / natural.x, 1f / natural.y, 1f);

        // Two halves, split down the middle of the sprite (through the
        // notch). Together they look exactly like the whole block.
        Rect r = sprite.rect;
        float halfWidth = r.width * 0.5f;

        Sprite left = MakeHalf(sprite,
            new Rect(r.x, r.y, halfWidth, r.height),
            new Vector2(1f, 0.5f), "_a");

        Sprite right = MakeHalf(sprite,
            new Rect(r.x + halfWidth, r.y, halfWidth, r.height),
            new Vector2(0f, 0.5f), "_b");

        // Each half hangs off a hinge at the far end of the block (the
        // bottom of the sprite, since the notch is at the top). The
        // halves are placed so that, at rest, they look like one block.
        float hingeY = -natural.y * 0.5f;

        GameObject hingeA = new GameObject("HingeA");
        hingeA.transform.SetParent(skin.transform, false);
        hingeA.transform.localPosition = new Vector3(0f, hingeY, 0f);

        GameObject hingeB = new GameObject("HingeB");
        hingeB.transform.SetParent(skin.transform, false);
        hingeB.transform.localPosition = new Vector3(0f, hingeY, 0f);

        GameObject a = new GameObject("HalfA");
        a.transform.SetParent(hingeA.transform, false);
        a.transform.localPosition = new Vector3(0f, -hingeY, 0f);
        SpriteRenderer ra = a.AddComponent<SpriteRenderer>();
        SetSprite(ra, left);

        GameObject b = new GameObject("HalfB");
        b.transform.SetParent(hingeB.transform, false);
        b.transform.localPosition = new Vector3(0f, -hingeY, 0f);
        SpriteRenderer rb = b.AddComponent<SpriteRenderer>();
        SetSprite(rb, right);

        OffbeatBlockSplit split = skin.AddComponent<OffbeatBlockSplit>();
        split.halfA = a.transform;
        split.halfB = b.transform;
        split.hingeA = hingeA.transform;
        split.hingeB = hingeB.transform;
        split.width = natural.x;

        float angle = 0f;

        switch (s.safeSide)
        {
            case OffbeatBlockSide.Right: angle = -90f; break;
            case OffbeatBlockSide.Bottom: angle = 180f; break;
            case OffbeatBlockSide.Left: angle = 90f; break;
        }

        skin.transform.localRotation = Quaternion.Euler(0, 0, angle);
    }
}
