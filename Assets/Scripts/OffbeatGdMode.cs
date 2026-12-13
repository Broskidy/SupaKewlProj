using System.Collections.Generic;
using UnityEngine;

// The Geometry Dash phase. The player turns into a cube that stays in one
// place on a floor and jumps with W (hold W to keep jumping as soon as you
// land). Obstacles scroll in from the right: spikes and spike clusters (hit
// one = a strike), blocks (stand on top, but hitting the side is a strike),
// gaps in the floor, jump pads, jump orbs and pylons. The sprites are the
// ones drawn in Piskel (Resources/GD). Spike hitboxes follow the pixels of
// the art, so what touches the picture is what hurts.
//
// Everything is on a 48 pixels-per-unit scale, so one 32 pixel sprite is a
// "tile" of 0.667 units.
public class OffbeatGdMode : MonoBehaviour
{
    [Header("Feel")]
    public float gravity = 40f;
    public float jumpSpeed = 10.2f;
    public float padSpeed = 14f;
    public float orbSpeed = 10.2f;

    public const float PPU = 48f;
    public const float Tile = 32f / 48f;
    public const float PlayerSize = 0.3f;
    public const float FloorHeight = 0.5f;

    private const float PlayerFromLeft = 2.5f;
    private const float LandTolerance = 0.06f;
    private const float HitInset = 0.04f;
    private const int MinHitPixels = 4;
    private const float OrbBuffer = 0.08f;

    private class Obstacle
    {
        public OffbeatGdKind kind;
        public GameObject root;
        public float x;          // centre
        public float w, h;       // whole size
        public float bottom;     // lowest y of its box
        public bool ceiling;
        public bool done;        // hurt the player / was used up
        public bool scored;
        public bool[] mask;      // hazards: which pixels of the sprite are solid
        public int maskW, maskH;
        public Vector2 circleOffset;   // orb / pylon ball, from the box centre
        public float circleRadius;
        public bool Solid
        {
            get { return kind == OffbeatGdKind.Block || kind == OffbeatGdKind.HalfBlock; }
        }
        public bool Hazard
        {
            get
            {
                return kind == OffbeatGdKind.Spike || kind == OffbeatGdKind.TinySpike ||
                       kind == OffbeatGdKind.LittleSpikes || kind == OffbeatGdKind.MediumSpikes;
            }
        }
        public float Top { get { return bottom + h; } }
    }

    private readonly List<Obstacle> obstacles = new List<Obstacle>();
    private static readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();
    private static readonly Dictionary<string, bool[]> masks = new Dictionary<string, bool[]>();
    private readonly List<Object> owned = new List<Object>();

    private bool active;
    private Vector2 arenaMin, arenaMax;
    private float floorTop, ceilingY, playerX, scrollSpeed;
    private Transform player;
    private Rigidbody2D body;
    private PlayerHealth health;
    private PlayerMovement movement;

    // The cube.
    private float bottom, vy, rotation, distance, orbBuffer;
    private bool grounded;

    // Scenery.
    private GameObject sceneryRoot;
    private SpriteRenderer[] floorTiles;
    private SpriteRenderer[] backTiles;

    public bool IsActive { get { return active; } }

    public static OffbeatGdMode Create()
    {
        GameObject go = new GameObject("Offbeat Geometry Dash");
        return go.AddComponent<OffbeatGdMode>();
    }

    void OnDestroy()
    {
        End();

        foreach (Object o in owned)
            if (o != null) Destroy(o);
    }

    // ------------------------------------------------------------ start/end

    public void Begin(Vector2 min, Vector2 max, Transform playerTransform,
                      PlayerHealth playerHealth, float speed)
    {
        if (active)
            End();

        arenaMin = min;
        arenaMax = max;
        floorTop = min.y + FloorHeight;
        ceilingY = max.y;
        playerX = min.x + PlayerFromLeft;
        scrollSpeed = speed > 0f ? speed : 6f;

        player = playerTransform;
        health = playerHealth;
        body = player != null ? player.GetComponent<Rigidbody2D>() : null;
        movement = player != null ? player.GetComponent<PlayerMovement>() : null;

        if (movement != null)
            movement.enabled = false;

        bottom = floorTop;
        vy = 0f;
        grounded = true;
        rotation = 0f;
        distance = 0f;
        orbBuffer = 0f;

        BuildScenery();
        active = true;
        ApplyVisuals();
    }

    public void End()
    {
        if (!active && sceneryRoot == null && obstacles.Count == 0)
            return;

        active = false;

        foreach (Obstacle o in obstacles)
            if (o.root != null) Destroy(o.root);

        obstacles.Clear();

        if (sceneryRoot != null)
            Destroy(sceneryRoot);

        sceneryRoot = null;

        if (player != null)
        {
            player.rotation = Quaternion.identity;

            if (movement != null)
                movement.enabled = true;
        }
    }

    // ------------------------------------------------------------- obstacles

    public void Spawn(OffbeatAttack s, float lateSeconds)
    {
        if (!active)
            return;

        Obstacle o = new Obstacle();
        o.kind = s.gdKind;
        o.ceiling = s.gdCeiling;

        int tilesW = Mathf.Max(1, Mathf.RoundToInt(s.size.x));
        int tilesH = Mathf.Max(1, Mathf.RoundToInt(s.size.y));
        float elevation = s.position.y * Tile;

        switch (o.kind)
        {
            case OffbeatGdKind.Block:
                o.w = tilesW * Tile; o.h = tilesH * Tile; break;
            case OffbeatGdKind.HalfBlock:
                o.w = tilesW * Tile; o.h = Tile * 0.5f; break;
            case OffbeatGdKind.Gap:
                o.w = tilesW * Tile; o.h = FloorHeight; break;
            default:
                o.w = Tile; o.h = Tile; break;
        }

        if (o.kind == OffbeatGdKind.Gap)
            o.bottom = floorTop - FloorHeight;
        else if (o.ceiling)
            o.bottom = ceilingY - elevation - o.h;
        else if (o.kind == OffbeatGdKind.JumpOrb)
            o.bottom = floorTop + elevation - o.h * 0.5f;
        else
            o.bottom = floorTop + elevation;

        o.x = arenaMax.x + o.w * 0.5f + 0.05f - scrollSpeed * lateSeconds;

        // Hazard hit masks come from the sprite's own pixels.
        string spriteName = SpriteNameFor(o.kind, s.gdVariant);

        if (o.Hazard)
        {
            o.mask = GetMask(spriteName, out o.maskW, out o.maskH);
        }
        else if (o.kind == OffbeatGdKind.JumpOrb)
        {
            o.circleOffset = Vector2.zero;
            o.circleRadius = 0.30f;
        }
        else if (o.kind == OffbeatGdKind.Pylon)
        {
            // The ball is centred 14 pixels above the bottom of the sprite.
            o.circleOffset = new Vector2(0f, -(o.h * 0.5f) + 14f / PPU);
            o.circleRadius = 0.22f;
        }

        BuildObstacleVisual(o, spriteName, tilesW, tilesH);
        obstacles.Add(o);
    }

    private static string SpriteNameFor(OffbeatGdKind kind, int variant)
    {
        int v = Mathf.Clamp(variant, 0, 2);

        switch (kind)
        {
            case OffbeatGdKind.Spike: return "spike";
            case OffbeatGdKind.TinySpike: return "tinyspike";
            case OffbeatGdKind.LittleSpikes:
                return v == 0 ? "littlespike" : "littlespike" + v;
            case OffbeatGdKind.MediumSpikes:
                return v == 0 ? "mediumspike" : "mediumspike" + v;
            case OffbeatGdKind.Block: return "block";
            case OffbeatGdKind.HalfBlock: return "halfsquare";
            case OffbeatGdKind.JumpPad: return "jumppad";
            case OffbeatGdKind.JumpOrb: return "jumppadmidair";
            case OffbeatGdKind.Pylon: return "pylon";
            default: return null;
        }
    }

    private void BuildObstacleVisual(Obstacle o, string spriteName, int tilesW, int tilesH)
    {
        GameObject root = new GameObject("GD " + o.kind);
        o.root = root;

        if (o.kind == OffbeatGdKind.Gap)
        {
            // A black hole in the floor with white edges.
            AddRect(root.transform, Vector2.zero, new Vector2(o.w, o.h + 0.02f),
                    Color.black, -7);
            AddRect(root.transform, new Vector2(-o.w * 0.5f + 0.01f, 0f),
                    new Vector2(0.03f, o.h + 0.02f), Color.white, -7);
            AddRect(root.transform, new Vector2(o.w * 0.5f - 0.01f, 0f),
                    new Vector2(0.03f, o.h + 0.02f), Color.white, -7);
            UpdateRoot(o);
            return;
        }

        Sprite sprite = GetSprite(spriteName);

        if (sprite == null)
        {
            UpdateRoot(o);
            return;
        }

        if (o.Solid)
        {
            int rows = o.kind == OffbeatGdKind.HalfBlock ? 1 : tilesH;

            for (int i = 0; i < tilesW; i++)
            {
                for (int j = 0; j < rows; j++)
                {
                    float x = -o.w * 0.5f + (i + 0.5f) * Tile;
                    float y;

                    if (o.kind == OffbeatGdKind.HalfBlock)
                        y = o.ceiling ? -(Tile - o.h) * 0.5f : (Tile - o.h) * 0.5f;
                    else
                        y = o.ceiling ? o.h * 0.5f - (j + 0.5f) * Tile
                                      : -o.h * 0.5f + (j + 0.5f) * Tile;

                    AddSprite(root.transform, sprite, new Vector2(x, y), o.ceiling, -6);
                }
            }
        }
        else
        {
            float y = o.ceiling ? -(Tile - o.h) * 0.5f : (Tile - o.h) * 0.5f;
            AddSprite(root.transform, sprite, new Vector2(0f, y), o.ceiling, -6);
        }

        UpdateRoot(o);
    }

    private void UpdateRoot(Obstacle o)
    {
        if (o.root != null)
            o.root.transform.position = new Vector3(o.x, o.bottom + o.h * 0.5f, 0f);
    }

    // --------------------------------------------------------------- update

    void Update()
    {
        if (!active)
            return;

        float dt = Mathf.Min(Time.deltaTime, 0.05f);

        if (Input.GetKeyDown(KeyCode.W))
            orbBuffer = OrbBuffer;

        bool held = Input.GetKey(KeyCode.W);

        int steps = Mathf.Max(1, Mathf.CeilToInt(dt / (1f / 120f)));
        float h = dt / steps;

        for (int i = 0; i < steps; i++)
            Step(h, held);

        // Cube spins while it is in the air, and snaps flat when it lands.
        if (grounded)
            rotation = Mathf.Round(rotation / 90f) * 90f;
        else
            rotation -= 360f * dt;

        ApplyVisuals();
    }

    private void Step(float h, bool held)
    {
        float half = PlayerSize * 0.5f;

        // Jump (hold W to keep jumping).
        if (grounded && held)
        {
            vy = jumpSpeed;
            grounded = false;
        }

        float prevBottom = bottom;

        vy -= gravity * h;
        bottom += vy * h;

        orbBuffer = Mathf.Max(0f, orbBuffer - h);

        // Scroll the world.
        distance += scrollSpeed * h;

        foreach (Obstacle o in obstacles)
            o.x -= scrollSpeed * h;

        // What is under the cube?
        float landTop = float.NegativeInfinity;

        if (!OverGap(half))
            landTop = floorTop;

        foreach (Obstacle o in obstacles)
        {
            if (!o.Solid || o.done || o.ceiling)
                continue;

            if (!OverlapsX(o, half))
                continue;

            if (prevBottom >= o.Top - LandTolerance)
                landTop = Mathf.Max(landTop, o.Top);
        }

        bool landed = false;

        if (vy <= 0f && bottom <= landTop && prevBottom >= landTop - LandTolerance)
        {
            bottom = landTop;
            vy = 0f;
            landed = true;
        }

        grounded = landed;

        // The ceiling.
        if (bottom + PlayerSize > ceilingY)
        {
            bottom = ceilingY - PlayerSize;

            if (vy > 0f)
                vy = 0f;
        }

        // Falling into a hole in the floor: a strike, and a bounce back out.
        if (bottom < floorTop - FloorHeight - 0.1f)
        {
            foreach (Obstacle o in obstacles)
            {
                if (o.kind == OffbeatGdKind.Gap && !o.done &&
                    o.x - o.w * 0.5f <= playerX + half && o.x + o.w * 0.5f >= playerX - half)
                    o.done = true;
            }

            Hurt();
            bottom = floorTop - FloorHeight - 0.1f;
            vy = jumpSpeed * 1.15f;
            grounded = false;
        }

        float boxL = playerX - half + HitInset;
        float boxR = playerX + half - HitInset;
        float boxB = bottom + HitInset;
        float boxT = bottom + PlayerSize - HitInset;

        foreach (Obstacle o in obstacles)
        {
            if (o.done)
                continue;

            if (o.Solid)
            {
                // Hitting the side or the underside of a block is a strike.
                bool overlapX = playerX + half > o.x - o.w * 0.5f &&
                                playerX - half < o.x + o.w * 0.5f;
                bool overlapY = bottom < o.Top - 0.01f && bottom + PlayerSize > o.bottom + 0.01f;

                if (overlapX && overlapY)
                {
                    o.done = true;
                    Hurt();
                }
            }
            else if (o.Hazard)
            {
                if (Mathf.Abs(o.x - playerX) < Tile * 0.5f + half &&
                    HazardHit(o, boxL, boxR, boxB, boxT))
                {
                    o.done = true;
                    Hurt();
                }
            }
            else if (o.kind == OffbeatGdKind.JumpPad)
            {
                float padTop = o.bottom + 6f / PPU;

                if (Mathf.Abs(o.x - playerX) < Tile * 0.5f + half * 0.5f &&
                    bottom <= padTop + 0.02f && vy <= 0.5f)
                {
                    Launch(o, padSpeed);
                }
            }
            // Pylons are decoration only: nothing to do.
            else if (o.kind == OffbeatGdKind.JumpOrb)
            {
                if (orbBuffer > 0f && TouchesCircle(o, half))
                {
                    orbBuffer = 0f;
                    Launch(o, orbSpeed);
                }
            }
        }

        // Anything the cube got past without being hurt counts as a hit.
        for (int i = obstacles.Count - 1; i >= 0; i--)
        {
            Obstacle o = obstacles[i];

            if (!o.done && !o.scored && o.x + o.w * 0.5f < playerX - half)
            {
                o.scored = true;
                OffbeatScore.Success();
            }

            if (o.x + o.w * 0.5f < arenaMin.x - 0.5f)
            {
                if (o.root != null) Destroy(o.root);
                obstacles.RemoveAt(i);
            }
        }
    }

    private void Launch(Obstacle o, float speed)
    {
        o.done = true;
        o.scored = true;
        vy = speed;
        grounded = false;
        OffbeatScore.Success();
    }

    private void Hurt()
    {
        if (health != null && !health.IsDead)
            health.TakeDamage(1);
    }

    private bool OverGap(float half)
    {
        foreach (Obstacle o in obstacles)
        {
            if (o.kind != OffbeatGdKind.Gap)
                continue;

            // Falls only when the whole cube is over the hole.
            if (o.x - o.w * 0.5f <= playerX - half && o.x + o.w * 0.5f >= playerX + half)
                return true;
        }

        return false;
    }

    private bool OverlapsX(Obstacle o, float half)
    {
        return playerX + half > o.x - o.w * 0.5f + 0.01f &&
               playerX - half < o.x + o.w * 0.5f - 0.01f;
    }

    private bool TouchesCircle(Obstacle o, float half)
    {
        Vector2 centre = new Vector2(o.x + o.circleOffset.x,
                                     o.bottom + o.h * 0.5f + o.circleOffset.y);

        Vector2 cube = new Vector2(playerX, bottom + half);

        // Distance from the circle's centre to the cube's box.
        float dx = Mathf.Max(Mathf.Abs(cube.x - centre.x) - half, 0f);
        float dy = Mathf.Max(Mathf.Abs(cube.y - centre.y) - half, 0f);

        return dx * dx + dy * dy <= o.circleRadius * o.circleRadius;
    }

    // Counts how many solid pixels of the hazard's sprite the cube's box
    // overlaps. A graze of a pixel or two doesn't count.
    private bool HazardHit(Obstacle o, float boxL, float boxR, float boxB, float boxT)
    {
        if (o.mask == null)
            return false;

        float left = o.x - Tile * 0.5f;

        int c0 = Mathf.Max(0, Mathf.FloorToInt((boxL - left) * PPU));
        int c1 = Mathf.Min(o.maskW - 1, Mathf.FloorToInt((boxR - left) * PPU));

        int r0, r1;

        if (o.ceiling)
        {
            // Flipped: row 0 (the top of the picture) is at the bottom.
            r0 = Mathf.FloorToInt((boxB - o.bottom) * PPU);
            r1 = Mathf.FloorToInt((boxT - o.bottom) * PPU);
        }
        else
        {
            float top = o.bottom + Tile;
            r0 = Mathf.FloorToInt((top - boxT) * PPU);
            r1 = Mathf.FloorToInt((top - boxB) * PPU);
        }

        r0 = Mathf.Max(0, r0);
        r1 = Mathf.Min(o.maskH - 1, r1);

        int count = 0;

        for (int r = r0; r <= r1; r++)
            for (int c = c0; c <= c1; c++)
                if (o.mask[r * o.maskW + c])
                    count++;

        return count >= MinHitPixels;
    }

    // ------------------------------------------------------------ visuals

    private void ApplyVisuals()
    {
        if (player != null)
        {
            Vector3 p = new Vector3(playerX, bottom + PlayerSize * 0.5f, 0f);
            player.position = p;
            player.rotation = Quaternion.Euler(0f, 0f, rotation);

            if (body != null)
                body.position = new Vector2(p.x, p.y);
        }

        foreach (Obstacle o in obstacles)
            UpdateRoot(o);

        ScrollTiles(floorTiles, distance, arenaMin.y + FloorHeight * 0.5f);
        ScrollTiles(backTiles, distance * 0.4f, (arenaMin.y + arenaMax.y) * 0.5f);
    }

    private void ScrollTiles(SpriteRenderer[] tiles, float scroll, float y)
    {
        if (tiles == null)
            return;

        float offset = scroll % Tile;

        for (int i = 0; i < tiles.Length; i++)
        {
            if (tiles[i] == null)
                continue;

            tiles[i].transform.position = new Vector3(
                arenaMin.x + (i + 0.5f) * Tile - offset, y, 0f);
        }
    }

    private void BuildScenery()
    {
        sceneryRoot = new GameObject("GD Scenery");

        int count = Mathf.CeilToInt((arenaMax.x - arenaMin.x) / Tile) + 2;

        // Floor: a white top line, a magenta line, black body with bricks.
        int fh = Mathf.RoundToInt(FloorHeight * PPU);
        Sprite floor = MakeSprite(32, fh, delegate (int x, int ty)
        {
            if (ty < 2) return new Color32(255, 255, 255, 255);
            if (ty == 5) return new Color32(220, 0, 255, 255);
            if (ty >= 7 && (ty - 7) % 8 == 0) return new Color32(70, 20, 90, 255);

            int row = (ty - 7) / 8;
            int brick = ((x + (row % 2 == 0 ? 0 : 16)) % 32 == 0) ? 1 : 0;
            if (ty > 7 && brick == 1) return new Color32(70, 20, 90, 255);

            return new Color32(0, 0, 0, 255);
        });

        floorTiles = new SpriteRenderer[count];

        for (int i = 0; i < count; i++)
            floorTiles[i] = AddSprite(sceneryRoot.transform, floor, Vector2.zero, false, -8);

        // Background: faint vertical lines that scroll slowly.
        int bh = Mathf.RoundToInt((arenaMax.y - arenaMin.y) * PPU);
        Sprite back = MakeSprite(32, bh, delegate (int x, int ty)
        {
            if (x == 0) return new Color32(46, 0, 64, 255);
            if (x == 16) return new Color32(22, 0, 32, 255);
            return new Color32(0, 0, 0, 0);
        });

        backTiles = new SpriteRenderer[count];

        for (int i = 0; i < count; i++)
            backTiles[i] = AddSprite(sceneryRoot.transform, back, Vector2.zero, false, -15);
    }

    private SpriteRenderer AddSprite(Transform parent, Sprite sprite, Vector2 local,
                                     bool flipY, int order)
    {
        GameObject g = new GameObject("Sprite");
        g.transform.SetParent(parent, false);
        g.transform.localPosition = new Vector3(local.x, local.y, 0f);

        SpriteRenderer sr = g.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.flipY = flipY;
        sr.sortingOrder = order;
        sr.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;

        // This project's sprites need their own material per texture,
        // otherwise runtime-made sprites all show the wrong picture.
        if (sprite != null && sprite.texture != null)
            OffbeatAttackSkin.AssignMaterial(
                sr, sprite.texture, "gd_" + sprite.texture.GetInstanceID());

        return sr;
    }

    private void AddRect(Transform parent, Vector2 local, Vector2 size, Color colour, int order)
    {
        SpriteRenderer sr = AddSprite(parent, WhiteSprite(), local, false, order);
        sr.color = colour;
        sr.transform.localScale = new Vector3(size.x, size.y, 1f);
    }

    private static Sprite whiteSprite;

    private static Sprite WhiteSprite()
    {
        if (whiteSprite == null)
        {
            Texture2D t = new Texture2D(1, 1);
            t.SetPixel(0, 0, Color.white);
            t.Apply();
            t.filterMode = FilterMode.Point;
            whiteSprite = Sprite.Create(t, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
        }

        return whiteSprite;
    }

    // Builds a small sprite from a function (x, y counted from the top).
    private Sprite MakeSprite(int w, int h, System.Func<int, int, Color32> pixel)
    {
        Color32[] px = new Color32[w * h];

        for (int ty = 0; ty < h; ty++)
            for (int x = 0; x < w; x++)
                px[(h - 1 - ty) * w + x] = pixel(x, ty);

        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.SetPixels32(px);
        tex.Apply();
        owned.Add(tex);

        Sprite s = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), PPU);
        owned.Add(s);
        return s;
    }

    // ----------------------------------------------------- sprite loading

    private static Sprite GetSprite(string name)
    {
        if (string.IsNullOrEmpty(name))
            return null;

        Sprite s;

        if (sprites.TryGetValue(name, out s) && s != null)
            return s;

        s = Resources.Load<Sprite>("GD/gd_" + name);

        if (s == null)
            Debug.LogWarning("Offbeat: missing Geometry Dash sprite GD/gd_" + name);
        else
            sprites[name] = s;

        return s;
    }

    private static bool[] GetMask(string name, out int w, out int h)
    {
        Sprite s = GetSprite(name);
        w = 0;
        h = 0;

        if (s == null)
            return null;

        Texture2D tex = s.texture;
        w = tex.width;
        h = tex.height;

        bool[] mask;

        if (masks.TryGetValue(name, out mask) && mask != null)
            return mask;

        mask = new bool[w * h];

        try
        {
            Color32[] px = tex.GetPixels32();

            for (int r = 0; r < h; r++)
                for (int c = 0; c < w; c++)
                    mask[r * w + c] = px[(h - 1 - r) * w + c].a > 20;
        }
        catch (UnityException)
        {
            Debug.LogWarning("Offbeat: GD/gd_" + name + " needs Read/Write " +
                             "enabled in its import settings for its hitbox.");
        }

        masks[name] = mask;
        return mask;
    }
}
