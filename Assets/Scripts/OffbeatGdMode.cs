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
    // The cube copies Geometry Dash's own jump (decompiled numbers: jump
    // speed 11.18 against gravity 0.216 per 1/240 s step). A normal jump is
    // 2.17 blocks high and carries the cube 4.48 blocks along flat ground; a
    // yellow pad throws it 16 / 11.18 = 1.43 times as fast as a jump, and a
    // yellow orb gives exactly a jump's push. The real speeds are worked out
    // from those two sizes and this stage's scroll speed (ApplyJumpPhysics),
    // so the jump keeps its shape however fast the stage scrolls.
    [Header("Cube (Geometry Dash numbers, in blocks)")]
    [Tooltip("How high a normal jump goes, in blocks. Geometry Dash: 65 units / 30 = 2.17.")]
    public float jumpHeightBlocks = 2.17f;
    [Tooltip("How far a normal jump carries over flat ground, in blocks. Geometry Dash: 0.431 s at 10.386 blocks a second = 4.48.")]
    public float jumpLengthBlocks = 4.48f;
    [Tooltip("How much harder a yellow pad launches than a jump (16 / 11.18).")]
    public float padPower = 16f / 11.18f;
    [Tooltip("How much harder a yellow orb launches than a jump.")]
    public float orbPower = 1f;

    // Worked out when the phase begins.
    private float gravity = 40f;
    private float jumpSpeed = 10.2f;
    private float padSpeed = 14f;
    private float orbSpeed = 10.2f;
    private float spinRate = 360f;      // degrees a second in the air: half a turn per jump

    // The ship copies Geometry Dash's own numbers, written in Geometry Dash
    // blocks and seconds at 1x speed (10.386 blocks a second). They are
    // scaled to this stage's speed so the flight keeps the same shape.
    //   Top speed up 8 and down -6.4 (GD units of 60 units/s, 30 units a block)
    //   = 16 and 12.8 blocks a second.
    [Header("Spaceship (Geometry Dash numbers, in blocks)")]
    [Tooltip("Fastest the ship can rise, in blocks per second.")]
    public float shipMaxRiseBlocks = 16f;
    [Tooltip("Fastest the ship can sink, in blocks per second.")]
    public float shipMaxFallBlocks = 12.8f;
    [Tooltip("Base ship acceleration in blocks per second squared: 0.4 x GD gravity 0.9582 = 46.")]
    public float shipBaseAccelBlocks = 46f;
    [Tooltip("W released and sinking: base x 0.8.")]
    public float shipSinkMult = 0.8f;
    [Tooltip("W released but still rising: base x 1.2 (it slows down faster).")]
    public float shipRiseReleaseMult = 1.2f;
    [Tooltip("W held and sinking: base x 1.5 (extra push to stop a fall).")]
    public float shipHoldFallMult = 1.5f;
    [Tooltip("Shrinks all the ship's up and down movement so it fits this short strip (1 = Geometry Dash's full size, smaller = calmer).")]
    public float shipVerticalScale = 0.6f;

    private const float GdBlocksPerSecond = 10.386f;

    public const float PPU = 48f;
    public const float Tile = 32f / 48f;
    public const float PlayerSize = 0.3f;
    public const float FloorHeight = 0.5f;

    // The ship picture is taller than the player's hitbox, so the ship
    // stops this far from the floor and ceiling to keep the picture inside.
    public const float ShipPad = 13f / 48f - 0.15f;   // half the ship picture's height minus half the player box
    public const float ShipHalfW = 0.15f;              // half the ship's solid box width (a bit narrower than the picture)
    public const float ShipHalfH = 0.2f;         // half the ship picture's height (solid box)
    public const float ShipHazardHalf = 0.09f;        // spikes only hurt in this small centre box

    public const float PortalW = 23f / 48f;
    public const float PortalH = 76f / 48f;

    private const float PlayerFromLeft = 2.5f;

    // How far below a block's top the cube's bottom can be and still land on
    // it: a third of the cube's height, like Geometry Dash (10 of 30 units;
    // 6 for the flying forms).
    public const float LandTolerance = 0.1f;
    public const float ShipLandTolerance = 0.06f;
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
        public float emit;
        public bool[] mask;      // (unused for carpets)
        public bool[][] tileMasks;   // hazards: solid pixels of each tile's sprite
        public string[] tileSprites; // hazards: which sprite each tile uses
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
        public bool Portal
        {
            get { return kind == OffbeatGdKind.PortalShip || kind == OffbeatGdKind.PortalCube; }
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
    private float shownRotation;   // what is drawn: eases onto 'rotation' so landings don't pop
    private float stepH;           // length of the physics step being run
    private bool grounded;
    private bool padArmed;
    private bool jumpCredited;     // this airtime already scored (pad/orb over an obstacle)
    private bool ghost;

    // Things that happened during this frame's physics steps (for the dust).
    private bool evJumped, evLanded;
    private float evLandSpeed;
    private float dustAcc;         // dust left behind while sliding along the ground
    private float ribbonTime;      // after a pad or orb the cube leaves a fading ribbon
    private Vector2 lastCentre;

    // The spaceship.
    private bool ship;
    private float shipTrailAcc;
    private bool shipHeld;
    private GameObject shipVisual;
    private SpriteRenderer playerRenderer;

    // Scenery.
    private GameObject sceneryRoot;
    private SpriteRenderer[] floorTiles;
    private SpriteRenderer[] backTiles;
    private SpriteRenderer floorGlow;
    private SpriteRenderer progressFill;
    private SpriteRenderer progressLabel;
    private int progressShown = -1;
    private float progressBarWidth;

    // The song's clock, handed in by the stage player every frame so the
    // scenery can pulse on the beat and the bar can show how far through
    // the phase the player is.
    public float StageTime { get; set; }
    private float beatSeconds, beatOffset;
    private float phaseStart, phaseEnd;

    public bool IsActive { get { return active; } }

    // Beats of the song, in seconds (0 turns the pulsing off), and the stage
    // time the first beat lands on.
    public void SetBeat(float seconds, float offset)
    {
        beatSeconds = seconds;
        beatOffset = offset;
    }

    // The stage times the phase starts and ends at (for the progress bar).
    public void SetPhase(float start, float end)
    {
        phaseStart = start;
        phaseEnd = end;
    }

    // Sparkles on jump pads and orbs.
    private class Spark
    {
        public Transform t;
        public SpriteRenderer sr;
        public Vector2 pos, vel;
        public float life, maxLife, ringGrow;
        public Color colour;
    }

    private readonly List<Spark> sparks = new List<Spark>();
    private Sprite sparkSprite, ringSprite, squareSprite;
    private static readonly Color Pink = new Color(1f, 0.1f, 0.72f);
    private static readonly Color Magenta = new Color(0.86f, 0.05f, 0.9f);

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
        playerRenderer = player != null ? player.GetComponent<SpriteRenderer>() : null;

        if (movement != null)
            movement.enabled = false;

        // A strike makes the cube shatter, like crashing in Geometry Dash.
        if (health != null)
        {
            health.StrikeTaken -= OnStrike;
            health.StrikeTaken += OnStrike;
        }

        ApplyJumpPhysics();

        bottom = floorTop;
        vy = 0f;
        grounded = true;
        rotation = 0f;
        shownRotation = 0f;
        distance = 0f;
        orbBuffer = 0f;
        padArmed = false;
        jumpCredited = false;
        ghost = false;
        evJumped = evLanded = false;
        evLandSpeed = 0f;
        dustAcc = 0f;
        ribbonTime = 0f;
        lastCentre = new Vector2(playerX, bottom + PlayerSize * 0.5f);
        phaseStart = phaseEnd = 0f;
        beatSeconds = beatOffset = 0f;
        progressShown = -1;
        SetShip(false, null);

        // The sparkle pictures must exist before the first spark is made.
        EnsureSparkSprites();

        BuildScenery();
        active = true;
        ApplyVisuals();
    }

    // Works out gravity and the launch speeds from Geometry Dash's jump
    // (height and length in blocks) and this stage's scroll speed.
    private void ApplyJumpPhysics()
    {
        float apex = jumpHeightBlocks * Tile;
        float air = jumpLengthBlocks * Tile / scrollSpeed;      // seconds a jump lasts

        gravity = 8f * apex / (air * air);
        jumpSpeed = 4f * apex / air;
        padSpeed = jumpSpeed * padPower;
        orbSpeed = jumpSpeed * orbPower;

        // Geometry Dash's cube turns half a turn in every jump, so it lands
        // on a flat side again.
        spinRate = 180f / air;
    }

    public void End()
    {
        if (!active && sceneryRoot == null && obstacles.Count == 0)
            return;

        active = false;
        ghost = false;
        SetShip(false, null);

        if (health != null)
        {
            health.ExtraFlashing = false;
            health.StrikeTaken -= OnStrike;
        }

        foreach (Obstacle o in obstacles)
            if (o.root != null) Destroy(o.root);

        obstacles.Clear();

        foreach (Spark sp in sparks)
            if (sp.t != null) Destroy(sp.t.gameObject);

        sparks.Clear();

        if (sceneryRoot != null)
            Destroy(sceneryRoot);

        sceneryRoot = null;
        floorGlow = null;
        progressFill = null;
        progressLabel = null;
        DropProgressLabel();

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
            case OffbeatGdKind.Spike:
            case OffbeatGdKind.TinySpike:
            case OffbeatGdKind.LittleSpikes:
            case OffbeatGdKind.MediumSpikes:
                // A stretch of spikes, like a carpet along the floor.
                o.w = tilesW * Tile; o.h = Tile; break;
            case OffbeatGdKind.PortalShip:
            case OffbeatGdKind.PortalCube:
                o.w = PortalW; o.h = PortalH; break;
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
            o.tileSprites = new string[tilesW];
            o.tileMasks = new bool[tilesW][];

            for (int i = 0; i < tilesW; i++)
            {
                // Neighbouring tiles use different drawings (0,2,1,0,2,1...).
                o.tileSprites[i] = SpriteNameFor(o.kind, (i * 2 + s.gdVariant) % 3);
                o.tileMasks[i] = GetMask(o.tileSprites[i], out o.maskW, out o.maskH);
            }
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
            case OffbeatGdKind.PortalShip:
            case OffbeatGdKind.PortalCube: return "portal";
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

        if (o.Portal)
        {
            // Taller than a tile: centred on the obstacle's box.
            AddSprite(root.transform, sprite, Vector2.zero, false, -5);
        }
        else if (o.Solid)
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
        else if (o.Hazard && o.tileSprites != null)
        {
            for (int i = 0; i < o.tileSprites.Length; i++)
            {
                Sprite tileSprite = GetSprite(o.tileSprites[i]);

                if (tileSprite == null)
                    continue;

                float x = -o.w * 0.5f + (i + 0.5f) * Tile;
                AddSprite(root.transform, tileSprite, new Vector2(x, 0f), o.ceiling, -6);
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
        shipHeld = held;

        evJumped = false;
        evLanded = false;
        evLandSpeed = 0f;

        int steps = Mathf.Max(1, Mathf.CeilToInt(dt / (1f / 120f)));
        float h = dt / steps;

        for (int i = 0; i < steps; i++)
            Step(h, held);

        // The cube turns half a turn in every jump and ends up flat again.
        // The turn is only painted on: when it lands the angle goes to the
        // nearest flat side and the picture eases there over a few frames
        // (like Geometry Dash) instead of popping.
        if (ship)
        {
            rotation = 0f;
            shownRotation = 0f;
        }
        else
        {
            if (grounded)
                rotation = Mathf.Round(rotation / 90f) * 90f;
            else
                rotation -= spinRate * dt;

            shownRotation = Mathf.MoveTowards(shownRotation, rotation, 1080f * dt);
        }

        CheckPadJump();
        UpdateGhost();
        UpdateShipLook(dt);
        ApplyVisuals();
        UpdateCubeEffects(dt);
        UpdateScenery(dt);
        EmitIdleSparks(dt);
        UpdateSparks(dt);
    }

    private void Step(float h, bool held)
    {
        float half = PlayerSize * 0.5f;

        float pad = ship ? ShipPad : 0f;
        float tolerance = ship ? ShipLandTolerance : LandTolerance;
        bool wasGrounded = grounded;
        stepH = h;

        if (ship)
        {
            // Spaceship: W pushes up, letting go lets it sink.
            float k = scrollSpeed / GdBlocksPerSecond;      // world units per GD block-second
            float sc = shipVerticalScale;
            float m = held ? (vy < 0f ? shipHoldFallMult : 1f)
                           : -(vy > 0f ? shipRiseReleaseMult : shipSinkMult);
            float accel = m * shipBaseAccelBlocks * k * k / Tile * sc;
            vy = Mathf.Clamp(vy + accel * h,
                             -shipMaxFallBlocks * k * sc, shipMaxRiseBlocks * k * sc);
        }
        else if (grounded && held)
        {
            // Jump (hold W to keep jumping). The little extra makes up for
            // the first step of gravity being taken before the first move,
            // so the jump is as high as it was worked out to be.
            vy = jumpSpeed + gravity * h * 0.5f;
            grounded = false;
            wasGrounded = false;
            evJumped = true;
        }

        float prevBottom = bottom;

        if (!ship)
            vy -= gravity * h;

        bottom += vy * h;

        orbBuffer = Mathf.Max(0f, orbBuffer - h);

        // Scroll the world.
        distance += scrollSpeed * h;

        foreach (Obstacle o in obstacles)
            o.x -= scrollSpeed * h;

        // What is under the cube?
        float landTop = float.NegativeInfinity;

        if (ship || !OverGap(half))
            landTop = floorTop;

        foreach (Obstacle o in obstacles)
        {
            if (!o.Solid || o.done || o.ceiling)
                continue;

            if (!OverlapsX(o, ship ? ShipHalfW : half))
                continue;

            if (prevBottom >= o.Top - tolerance)
                landTop = Mathf.Max(landTop, o.Top);
        }

        if (landTop > float.NegativeInfinity)
            landTop += pad;

        bool landed = false;

        if (vy <= 0f && bottom <= landTop && prevBottom >= landTop - tolerance)
        {
            if (!wasGrounded)
            {
                evLanded = true;
                evLandSpeed = Mathf.Max(evLandSpeed, -vy);
            }

            bottom = landTop;
            vy = 0f;
            landed = true;
            ribbonTime = 0f;
        }

        grounded = landed;

        // The ship never goes through the floor (e.g. when a portal turns
        // the cube into the ship while it is standing on the ground).
        if (ship && bottom < floorTop + pad)
        {
            bottom = floorTop + pad;

            if (vy < 0f)
                vy = 0f;

            grounded = true;
        }

        // The ceiling.
        if (bottom + PlayerSize + pad > ceilingY)
        {
            bottom = ceilingY - PlayerSize - pad;

            if (vy > 0f)
                vy = 0f;
        }

        // Falling into a hole in the floor: a strike, and a bounce back out.
        if (!ship && bottom < floorTop - FloorHeight - 0.1f)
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
                // The sideways test is the same one landing uses (a hundredth
                // of a unit of overlap), so a cube that is allowed to land on
                // the block's edge is never counted as hitting it first.
                bool overlapX = OverlapsX(o, half);
                bool overlapY = bottom < o.Top - 0.01f && bottom + PlayerSize > o.bottom + 0.01f;

                bool blockHit = ship ? ShipHitsSolid(o) : (overlapX && overlapY);

                if (blockHit)
                {
                    o.done = true;
                    Hurt();
                }
            }
            else if (o.Hazard)
            {
                bool hazardHit = ship
                    ? (Mathf.Abs(o.x - playerX) < o.w * 0.5f + ShipHazardHalf && ShipHitsHazard(o))
                    : (Mathf.Abs(o.x - playerX) < o.w * 0.5f + half &&
                       HazardHit(o, boxL, boxR, boxB, boxT));

                if (hazardHit)
                {
                    o.done = true;
                    Hurt();
                }
            }
            else if (o.Portal)
            {
                // Passing through switches between the cube and the ship.
                if (o.x <= playerX)
                {
                    o.done = true;
                    o.scored = true;
                    SetShip(o.kind == OffbeatGdKind.PortalShip, o);
                }
            }
            else if (ship)
            {
                // Pads and orbs don't work in the ship.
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

                // Blocks, half blocks, spike carpets and pylons are
                // scenery to get past: they don't add to the combo.
                // A row of spikes or half spikes counts once, not per spike.
                bool counts = o.kind == OffbeatGdKind.Spike ||
                              o.kind == OffbeatGdKind.TinySpike ||
                              o.kind == OffbeatGdKind.Gap;

                // If a pad or orb jump already scored for clearing it,
                // the obstacle doesn't score a second time.
                if (counts && !jumpCredited)
                    OffbeatScore.ComboHit();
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
        vy = speed + gravity * stepH * 0.5f;
        grounded = false;
        ribbonTime = 1.2f;      // trails a ribbon until it lands
        // A pad or orb jump only counts if it carries the cube over an
        // obstacle (checked in CheckPadJump).
        if (o.kind == OffbeatGdKind.JumpPad || o.kind == OffbeatGdKind.JumpOrb)
            padArmed = true;
        else
            OffbeatScore.ComboHit();

        TouchBurst(o);
    }

    // ------------------------------------------------------------ sparkles

    private void EnsureSparkSprites()
    {
        if (sparkSprite == null)
        {
            // 3x3 plus-shaped star.
            sparkSprite = MakeSprite(3, 3, delegate (int x, int ty)
            {
                bool on = (x == 1) || (ty == 1);
                return on ? new Color32(255, 255, 255, 255) : new Color32(0, 0, 0, 0);
            });
        }

        if (squareSprite == null)
        {
            // 2x2 square for the portal's drifting pixels.
            squareSprite = MakeSprite(2, 2, delegate (int x, int ty)
            {
                return new Color32(255, 255, 255, 255);
            });
        }

        if (ringSprite == null)
        {
            // Two pixel thick ring, 32 px across.
            ringSprite = MakeSprite(32, 32, delegate (int x, int ty)
            {
                float dx = x - 15.5f, dy = ty - 15.5f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                return (d <= 15.6f && d >= 13.4f) ? new Color32(255, 255, 255, 255)
                                                   : new Color32(0, 0, 0, 0);
            });
        }
    }

    private Spark NewSpark(Sprite sprite, Vector2 pos, Vector2 vel, float life,
                           Color colour, float scale)
    {
        EnsureSparkSprites();

        // A caller can pass a picture that did not exist yet when it looked
        // (the first spark of the phase). Never fail on that: use a square.
        if (sprite == null)
            sprite = squareSprite;

        GameObject g = new GameObject("GD Spark");
        g.transform.localScale = new Vector3(scale, scale, 1f);

        Spark sp = new Spark();
        sp.t = g.transform;
        sp.sr = AddSpriteOn(g, sprite, -4);
        sp.pos = pos;
        sp.vel = vel;
        sp.life = sp.maxLife = life;
        sp.colour = colour;
        sp.sr.color = colour;
        sp.t.position = Snap(pos);
        sparks.Add(sp);
        return sp;
    }

    private SpriteRenderer AddSpriteOn(GameObject g, Sprite sprite, int order)
    {
        SpriteRenderer sr = g.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingOrder = order;
        sr.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
        OffbeatAttackSkin.AssignMaterial(
            sr, sprite.texture, "gd_" + sprite.texture.GetHashCode());
        return sr;
    }

    private static Vector3 Snap(Vector2 p)
    {
        return new Vector3(Mathf.Round(p.x * 24f) / 24f, Mathf.Round(p.y * 24f) / 24f, 0f);
    }

    private void EmitIdleSparks(float dt)
    {
        foreach (Obstacle o in obstacles)
        {
            bool pad = o.kind == OffbeatGdKind.JumpPad;
            bool orb = o.kind == OffbeatGdKind.JumpOrb;

            if (o.Portal)
            {
                EmitPortalPixels(o, dt);
                continue;
            }

            if ((!pad && !orb) || o.done || o.root == null)
                continue;

            if (o.x < arenaMin.x - 0.5f || o.x > arenaMax.x + 0.5f)
                continue;

            o.emit += dt * (pad ? 16f : 22f);

            while (o.emit >= 1f)
            {
                o.emit -= 1f;
                Vector2 centre = new Vector2(o.x, o.bottom + o.h * 0.5f);
                Color c = Random.value < 0.4f ? Color.white : (Random.value < 0.5f ? Pink : Magenta);
                float scale = Random.value < 0.5f ? 1f : 2f;

                if (pad)
                {
                    // Sparks float up off the pad.
                    Vector2 start = new Vector2(o.x + Random.Range(-0.3f, 0.3f), o.bottom + 0.2f);
                    Vector2 vel = new Vector2(-scrollSpeed + Random.Range(-0.4f, 0.4f),
                                              Random.Range(1.4f, 2.6f));
                    NewSpark(sparkSprite, start, vel, Random.Range(0.45f, 0.8f), c, scale);
                }
                else
                {
                    // Stars are drawn in towards the middle of the orb.
                    float a = Random.value * Mathf.PI * 2f;
                    float r = Random.Range(0.6f, 0.85f);
                    Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                    float speed = Random.Range(0.9f, 1.4f);
                    float life = (r - 0.15f) / speed;
                    Vector2 vel = new Vector2(-scrollSpeed, 0f) - dir * speed;
                    NewSpark(sparkSprite, centre + dir * r, vel, life, c, scale);
                }
            }
        }
    }

    // Little square pixels peel off the rim of a portal and drift away,
    // and some are pulled in towards its middle.
    private void EmitPortalPixels(Obstacle o, float dt)
    {
        if (o.root == null || o.x < arenaMin.x - 0.5f || o.x > arenaMax.x + 0.5f)
            return;

        o.emit += dt * 34f;

        while (o.emit >= 1f)
        {
            o.emit -= 1f;
            EnsureSparkSprites();

            Vector2 centre = new Vector2(o.x, o.bottom + o.h * 0.5f);
            float a = Random.value * Mathf.PI * 2f;
            Vector2 rim = new Vector2(Mathf.Cos(a) * PortalW * 0.5f, Mathf.Sin(a) * o.h * 0.5f);
            Color c = Random.value < 0.55f ? Color.white : (Random.value < 0.5f ? Pink : Magenta);
            float scale = Random.value < 0.6f ? 1f : 1.5f;

            if (Random.value < 0.6f)
            {
                // Drifts off the rim, a little behind the portal.
                Vector2 outward = new Vector2(Mathf.Cos(a) * 0.35f, Mathf.Sin(a) * 0.15f);
                Vector2 vel = new Vector2(-scrollSpeed * 0.15f + Random.Range(-0.5f, 0.1f), 0f) +
                              outward + new Vector2(0f, Random.Range(-0.35f, 0.35f));
                NewSpark(squareSprite, centre + rim, vel, Random.Range(0.35f, 0.75f), c, scale);
            }
            else
            {
                // Starts a little way out and is sucked into the portal.
                Vector2 start = centre + new Vector2(rim.x * 2.2f + Random.Range(-0.1f, 0.1f),
                                                     rim.y * 0.9f);
                Vector2 dir = (centre - start).normalized;
                float speed = Random.Range(0.8f, 1.4f);
                float life = Mathf.Max(0.2f, (centre - start).magnitude / speed);
                NewSpark(squareSprite, start, new Vector2(-scrollSpeed, 0f) + dir * speed,
                         life, c, scale);
            }
        }
    }

    private void TouchBurst(Obstacle o)
    {
        if (o.Portal)
        {
            // A ring and a burst of pixels at the portal when it is used.
            Vector2 mid = new Vector2(o.x, bottom + PlayerSize * 0.5f);
            Spark pr = NewSpark(ringSprite, mid, new Vector2(-scrollSpeed, 0f), 0.35f,
                                Color.white, 0.3f);
            pr.ringGrow = 2.4f;

            for (int i = 0; i < 22; i++)
            {
                float ang = Random.value * Mathf.PI * 2f;
                Vector2 dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                Color pc = i % 3 == 0 ? Color.white : (i % 3 == 1 ? Pink : Magenta);
                NewSpark(squareSprite, mid, dir * Random.Range(2f, 4.5f),
                         Random.Range(0.3f, 0.6f), pc, i % 2 == 0 ? 1f : 1.5f);
            }

            return;
        }

        if (o.kind != OffbeatGdKind.JumpPad && o.kind != OffbeatGdKind.JumpOrb)
            return;

        bool pad = o.kind == OffbeatGdKind.JumpPad;
        Vector2 centre = new Vector2(o.x, pad ? o.bottom + 0.15f : o.bottom + o.h * 0.5f);

        // Ring that swells and fades.
        Spark ring = NewSpark(ringSprite, centre, new Vector2(-scrollSpeed, 0f), 0.3f,
                              Color.white, 0.3f);
        ring.ringGrow = pad ? 1.6f : 2.0f;

        // Burst of stars.
        int n = pad ? 16 : 20;

        for (int i = 0; i < n; i++)
        {
            float a = pad ? Random.Range(0.15f, 0.85f) * Mathf.PI : Random.value * Mathf.PI * 2f;
            Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            float speed = Random.Range(2.2f, 4.5f);
            Color c = i % 3 == 0 ? Color.white : (i % 3 == 1 ? Pink : Magenta);
            NewSpark(sparkSprite, centre, dir * speed + new Vector2(-scrollSpeed * 0.5f, 0f),
                     Random.Range(0.35f, 0.6f), c, i % 2 == 0 ? 2f : 3f);
        }
    }

    private void UpdateSparks(float dt)
    {
        for (int i = sparks.Count - 1; i >= 0; i--)
        {
            Spark sp = sparks[i];
            sp.life -= dt;

            if (sp.life <= 0f || sp.t == null)
            {
                if (sp.t != null) Destroy(sp.t.gameObject);
                sparks.RemoveAt(i);
                continue;
            }

            float k = sp.life / sp.maxLife;          // 1 -> 0
            sp.pos += sp.vel * dt;
            sp.vel *= (1f - 2.2f * dt);              // slows down; keeps scrolling roughly
            sp.vel.x += -scrollSpeed * 2.2f * dt;

            sp.t.position = Snap(sp.pos);
            Color c = sp.colour;
            c.a = Mathf.Clamp01(k * 2.2f);
            sp.sr.color = c;

            if (sp.ringGrow > 0f)
            {
                float s2 = Mathf.Lerp(sp.ringGrow, 0.3f, k);
                sp.t.localScale = new Vector3(s2, s2, 1f);
            }
        }
    }

    // After a pad launch, the jump scores once if the cube is carried
    // over a spike, a hole or a block. Landing first cancels it.
    private void CheckPadJump()
    {
        if (grounded)
            jumpCredited = false;

        if (!padArmed)
            return;

        if (grounded)
        {
            padArmed = false;
            return;
        }

        float half = PlayerSize * 0.5f;

        foreach (Obstacle o in obstacles)
        {
            bool obstacle = o.Hazard || o.Solid || o.kind == OffbeatGdKind.Gap;

            if (!obstacle || o.done)
                continue;

            if (Mathf.Abs(o.x - playerX) < o.w * 0.5f + half)
            {
                padArmed = false;
                jumpCredited = true;
                OffbeatScore.ComboHit();
                return;
            }
        }
    }

    // The ship's angle follows its direction of travel (vertical speed
    // against the scroll speed), in 5 degree steps so the pixels stay tidy.
    // The hitbox uses the same angle, so what you see is what touches.
    private int ShipBucket()
    {
        float ang = Mathf.Clamp(Mathf.Atan2(vy, scrollSpeed) * Mathf.Rad2Deg, -60f, 60f);
        return Mathf.FloorToInt(ang / 5f + 0.5f);       // -12 .. 12
    }

    // Tilts the picture and puffs exhaust out of the tail.
    private void UpdateShipLook(float dt)
    {
        if (!ship || shipVisual == null)
            return;

        float shown = ShipBucket() * 5f;
        shipVisual.transform.localRotation = Quaternion.Euler(0f, 0f, shown);

        // Exhaust: more when W is held, a little dust when sliding along.
        EnsureSparkSprites();
        shipTrailAcc += dt * (shipHeld ? 46f : (grounded ? 20f : 12f));

        Vector2 centre = new Vector2(playerX, bottom + PlayerSize * 0.5f);
        float rad = shown * Mathf.Deg2Rad;
        Vector2 back = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));          // nose direction
        Vector2 up = new Vector2(-back.y, back.x);
        Vector2 tail = centre - back * 0.34f - up * 0.14f;

        while (shipTrailAcc >= 1f)
        {
            shipTrailAcc -= 1f;
            float r = Random.value;
            Color c = r < 0.35f ? Color.white
                    : (r < 0.7f ? new Color(1f, 0.93f, 0.05f) : new Color(1f, 0.6f, 0.05f));
            Vector2 vel = -back * Random.Range(0.8f, 2.2f) + up * Random.Range(-0.5f, 0.5f) +
                          new Vector2(-scrollSpeed * 0.3f, shipHeld ? -0.6f : 0f);
            NewSpark(squareSprite, tail + up * Random.Range(-0.05f, 0.05f), vel,
                     Random.Range(0.25f, 0.55f), c, Random.value < 0.6f ? 1f : 1.5f);
        }
    }

    // Turns the player into the ship (picture on top of the player, which is
    // hidden) or back into the cube. 'portal' is the portal just used (null
    // when switching without one).
    private void SetShip(bool on, Obstacle portal)
    {
        if (portal != null)
        {
            EnsureSparkSprites();
            TouchBurst(portal);
        }

        if (on == ship && (!on || shipVisual != null))
            return;

        ship = on;
        grounded = false;
        padArmed = false;

        if (on)
        {
            float k = scrollSpeed / GdBlocksPerSecond;
            vy = Mathf.Clamp(vy, -shipMaxFallBlocks * k * shipVerticalScale, shipMaxRiseBlocks * k * shipVerticalScale);
        }

        if (player == null)
            return;

        if (playerRenderer == null)
            playerRenderer = player.GetComponent<SpriteRenderer>();

        if (on)
        {
            Sprite shipSprite = GetSprite("ship");

            if (shipSprite != null && shipVisual == null)
            {
                shipVisual = new GameObject("GD Ship");
                shipVisual.transform.SetParent(player, false);

                // The player is scaled down; undo that so the picture is the
                // size it was drawn.
                float s = player.lossyScale.x > 0.0001f ? 1f / player.lossyScale.x : 1f;
                shipVisual.transform.localScale = new Vector3(s, s, 1f);
                shipVisual.transform.localPosition = Vector3.zero;

                SpriteRenderer sr = shipVisual.AddComponent<SpriteRenderer>();
                sr.sprite = shipSprite;
                sr.sortingOrder = playerRenderer != null ? playerRenderer.sortingOrder + 1 : 1;
                OffbeatAttackSkin.AssignMaterial(
                    sr, shipSprite.texture, "gd_" + shipSprite.texture.GetHashCode());
            }

            if (playerRenderer != null && shipVisual != null)
                playerRenderer.enabled = false;
        }
        else
        {
            if (shipVisual != null)
                Destroy(shipVisual);

            shipVisual = null;

            if (playerRenderer != null)
                playerRenderer.enabled = true;
        }

        if (health != null)
            health.RefreshRenderers();
    }

    private void Hurt()
    {
        if (health != null && !health.IsDead)
            health.TakeDamage(1);

        // One mistake is one strike: the cube stays safe until it is back
        // on clear ground (see UpdateGhost).
        ghost = true;
    }

    // ------------------------------------------------------------- effects

    // The colour of the cube, for the dust and shards it throws off.
    private Color CubeColour()
    {
        if (playerRenderer != null)
        {
            Color c = playerRenderer.color;
            c.a = 1f;
            return c;
        }

        return Magenta;
    }

    // A strike was taken: the cube bursts into square shards and a ring
    // spreads out of it, like crashing in Geometry Dash. (The cube itself
    // carries on, flashing, because a strike isn't the end of the run here.)
    private void OnStrike()
    {
        if (active)
            Shatter();
    }

    private void Shatter()
    {
        EnsureSparkSprites();

        Vector2 centre = new Vector2(playerX, bottom + PlayerSize * 0.5f);
        Color body = CubeColour();

        Spark ring = NewSpark(ringSprite, centre, new Vector2(-scrollSpeed, 0f), 0.4f,
                              Color.white, 0.3f);
        ring.ringGrow = 3.4f;

        const int count = 18;

        for (int i = 0; i < count; i++)
        {
            float a = (i + Random.value) / count * Mathf.PI * 2f;
            Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            float speed = Random.Range(2.5f, 6.5f);
            Color c = i % 4 == 3 ? Color.white : (i % 4 == 2 ? Pink : body);
            float scale = i % 3 == 0 ? 4f : (i % 3 == 1 ? 3f : 2f);

            NewSpark(squareSprite, centre + dir * 0.05f,
                     dir * speed + new Vector2(-scrollSpeed * 0.3f, 0f),
                     Random.Range(0.45f, 0.85f), c, scale);
        }
    }

    // Dust under the cube, a puff when it jumps or lands, and the ribbon
    // it leaves behind after a pad or an orb.
    private void UpdateCubeEffects(float dt)
    {
        Vector2 centre = new Vector2(playerX, bottom + PlayerSize * 0.5f);

        if (ship)
        {
            // The ship has its own exhaust.
            lastCentre = centre;
            dustAcc = 0f;
            ribbonTime = 0f;
            return;
        }

        EnsureSparkSprites();

        float half = PlayerSize * 0.5f;
        Color body = CubeColour();
        Vector2 feet = new Vector2(playerX, bottom);

        if (evJumped)
            DustPuff(feet, 6, 1f, body);

        if (evLanded)
            DustPuff(feet, evLandSpeed > 3f ? 9 : 5, 1.8f, body);

        // Sliding along the floor: squares kicked up from the back corner.
        if (grounded)
        {
            dustAcc += dt * 26f;

            while (dustAcc >= 1f)
            {
                dustAcc -= 1f;

                Vector2 at = new Vector2(playerX - half + Random.Range(0f, 0.08f), bottom + 0.02f);
                Vector2 vel = new Vector2(-scrollSpeed - Random.Range(0.2f, 1.2f),
                                          Random.Range(0.3f, 1.1f));
                Color c = Random.value < 0.45f ? Color.white : body;

                NewSpark(squareSprite, at, vel, Random.Range(0.22f, 0.42f), c,
                         Random.value < 0.6f ? 1f : 1.5f);
            }
        }
        else
        {
            dustAcc = 0f;
        }

        // After a pad or orb the cube trails a ribbon until it lands: a
        // line of squares that stay where the cube was and fade.
        if (ribbonTime > 0f)
        {
            ribbonTime = Mathf.Max(0f, ribbonTime - dt);

            if (!grounded && dt > 0f)
            {
                int n = Mathf.Max(1, Mathf.CeilToInt(dt * 90f));

                for (int i = 0; i < n; i++)
                {
                    float f = (i + 1f) / n;
                    Vector2 at = Vector2.Lerp(lastCentre, centre, f) +
                                 new Vector2(-scrollSpeed * dt * (1f - f), 0f);

                    NewSpark(squareSprite, at, new Vector2(-scrollSpeed, 0f), 0.3f, body, 2.5f);
                }
            }
        }

        lastCentre = centre;
    }

    private void DustPuff(Vector2 at, int count, float spread, Color body)
    {
        for (int i = 0; i < count; i++)
        {
            float side = Random.Range(-1f, 1f);
            Vector2 start = at + new Vector2(side * 0.12f, 0.01f);
            Vector2 vel = new Vector2(-scrollSpeed + side * spread * 1.4f,
                                      Random.Range(0.3f, 1.3f) * spread);
            Color c = Random.value < 0.5f ? Color.white : body;

            NewSpark(squareSprite, start, vel, Random.Range(0.22f, 0.45f), c,
                     Random.value < 0.5f ? 1f : 1.5f);
        }
    }

    private void UpdateGhost()
    {
        if (!ghost || health == null)
            return;

        health.MakeSafeFor(0.25f);
        health.ExtraFlashing = true;

        if (!ship && !grounded)
            return;

        float half = PlayerSize * 0.5f + 0.15f;

        foreach (Obstacle o in obstacles)
        {
            bool dangerous = o.Hazard || o.Solid || o.kind == OffbeatGdKind.Gap;

            if (dangerous && Mathf.Abs(o.x - playerX) < o.w * 0.5f + half)
                return;
        }

        ghost = false;
        health.ExtraFlashing = false;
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

    // ----------------------------------------------- the ship's real shape

    // Every opaque pixel of the ship picture, as a point, for each tilt
    // (-12..12 steps of 5 degrees). 'inner' leaves out the outermost ring of
    // pixels: spikes have to reach into the ship to hurt, blocks only have to
    // touch its edge.
    private static Vector2[][] shipAll, shipInner;

    private static void EnsureShipShape()
    {
        if (shipAll != null)
            return;

        Sprite sp = GetSprite("ship");
        int w = 32, h = 26;
        bool[] solid = null;

        if (sp != null)
        {
            try
            {
                Texture2D tex = sp.texture;
                w = tex.width;
                h = tex.height;
                Color32[] px = tex.GetPixels32();
                solid = new bool[w * h];

                for (int r = 0; r < h; r++)
                    for (int c = 0; c < w; c++)
                        solid[r * w + c] = px[(h - 1 - r) * w + c].a > 20;
            }
            catch (UnityException)
            {
                solid = null;
            }
        }

        if (solid == null)
        {
            // No readable picture: fall back to the player's square.
            solid = new bool[w * h];

            for (int r = 6; r < 20; r++)
                for (int c = 9; c < 23; c++)
                    solid[r * w + c] = true;
        }

        shipAll = new Vector2[25][];
        shipInner = new Vector2[25][];

        for (int b = -12; b <= 12; b++)
        {
            float rad = b * 5f * Mathf.Deg2Rad;
            float cs = Mathf.Cos(rad), sn = Mathf.Sin(rad);
            List<Vector2> all = new List<Vector2>();
            List<Vector2> inner = new List<Vector2>();

            for (int r = 0; r < h; r++)
            {
                for (int c = 0; c < w; c++)
                {
                    if (!solid[r * w + c])
                        continue;

                    float lx = (c + 0.5f - w * 0.5f) / PPU;
                    float ly = (h * 0.5f - (r + 0.5f)) / PPU;
                    Vector2 p = new Vector2(lx * cs - ly * sn, lx * sn + ly * cs);
                    all.Add(p);

                    bool edge = false;

                    for (int dr = -1; dr <= 1 && !edge; dr++)
                    {
                        for (int dc = -1; dc <= 1; dc++)
                        {
                            int rr = r + dr, cc = c + dc;

                            if (rr < 0 || rr >= h || cc < 0 || cc >= w || !solid[rr * w + cc])
                            {
                                edge = true;
                                break;
                            }
                        }
                    }

                    if (!edge)
                        inner.Add(p);
                }
            }

            shipAll[b + 12] = all.ToArray();
            shipInner[b + 12] = inner.ToArray();
        }
    }

    // The ship uses plain boxes like Geometry Dash, not its picture's shape:
    // a box about as wide as the cockpit and as tall as the picture for
    // blocks, and a small box in the middle for spikes.
    private bool ShipHitsSolid(Obstacle o)
    {
        float cy = bottom + PlayerSize * 0.5f;
        float left = o.x - o.w * 0.5f, right = o.x + o.w * 0.5f;
        float lo = o.bottom + 0.01f, hi = o.Top - 0.01f;

        return playerX + ShipHalfW > left + 0.01f && playerX - ShipHalfW < right - 0.01f &&
               cy + ShipHalfH > lo && cy - ShipHalfH < hi;
    }

    private bool ShipHitsHazard(Obstacle o)
    {
        float cy = bottom + PlayerSize * 0.5f;
        return HazardHit(o, playerX - ShipHazardHalf, playerX + ShipHazardHalf,
                         cy - ShipHazardHalf, cy + ShipHazardHalf);
    }

    // Counts how many solid pixels of the hazard's sprite the cube's box
    // overlaps. A graze of a pixel or two doesn't count.
    private bool HazardHit(Obstacle o, float boxL, float boxR, float boxB, float boxT)
    {
        if (o.tileMasks == null)
            return false;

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
        float left0 = o.x - o.w * 0.5f;

        for (int i = 0; i < o.tileMasks.Length; i++)
        {
            bool[] mask = o.tileMasks[i];

            if (mask == null)
                continue;

            float left = left0 + i * Tile;

            int c0 = Mathf.Max(0, Mathf.FloorToInt((boxL - left) * PPU));
            int c1 = Mathf.Min(o.maskW - 1, Mathf.FloorToInt((boxR - left) * PPU));

            for (int r = r0; r <= r1; r++)
                for (int c = c0; c <= c1; c++)
                    if (mask[r * o.maskW + c])
                        count++;
        }

        return count >= MinHitPixels;
    }

    // ------------------------------------------------------------ visuals

    private void ApplyVisuals()
    {
        if (player != null)
        {
            Vector3 p = new Vector3(playerX, bottom + PlayerSize * 0.5f, 0f);
            player.position = p;
            player.rotation = Quaternion.Euler(0f, 0f, shownRotation);

            if (body != null)
                body.position = new Vector2(p.x, p.y);
        }

        foreach (Obstacle o in obstacles)
            UpdateRoot(o);

        ScrollTiles(floorTiles, distance, arenaMin.y + FloorHeight * 0.5f);
        ScrollTiles(backTiles, distance * 0.4f, (arenaMin.y + arenaMax.y) * 0.5f);
    }

    // 1 right on a beat of the song, falling away to 0 before the next one.
    private float BeatPulse()
    {
        if (beatSeconds < 0.05f)
            return 0f;

        float t = StageTime - beatOffset;
        float phase = t - Mathf.Floor(t / beatSeconds) * beatSeconds;
        float p = 1f - Mathf.Clamp01(phase / (beatSeconds * 0.8f));
        return p * p;
    }

    // The floor glow and the background lines flash on the beat, and the bar
    // fills as the phase goes on.
    private void UpdateScenery(float dt)
    {
        float pulse = BeatPulse();

        if (floorGlow != null)
        {
            Color c = floorGlow.color;
            c.a = 0.5f + 0.5f * pulse;
            floorGlow.color = c;
        }

        if (backTiles != null)
        {
            float tint = 0.55f + 0.45f * pulse;
            Color c = new Color(tint, tint, tint, 1f);

            for (int i = 0; i < backTiles.Length; i++)
                if (backTiles[i] != null)
                    backTiles[i].color = c;
        }

        UpdateProgress();
    }

    private void UpdateProgress()
    {
        if (progressFill == null || progressFill.transform.parent == null)
            return;

        GameObject bar = progressFill.transform.parent.gameObject;
        bool show = phaseEnd > phaseStart + 0.1f;

        if (bar.activeSelf != show)
            bar.SetActive(show);

        if (!show)
            return;

        float p = Mathf.Clamp01((StageTime - phaseStart) / (phaseEnd - phaseStart));
        float w = Mathf.Max(progressBarWidth * 0.001f, progressBarWidth * p);

        progressFill.transform.localScale = new Vector3(w, 0.1f, 1f);
        progressFill.transform.localPosition = new Vector3(-progressBarWidth * 0.5f + w * 0.5f, 0f, 0f);

        int percent = Mathf.FloorToInt(p * 100f);

        if (percent != progressShown && progressLabel != null)
        {
            progressShown = percent;
            Sprite label = PercentSprite(percent);
            progressLabel.sprite = label;

            if (label != null)
            {
                OffbeatAttackSkin.AssignMaterial(
                    progressLabel, label.texture, "gdpercent_" + percent);

                // Left-aligned, just past the end of the bar.
                float width = label.rect.width / OffbeatPixelFont.PixelsPerUnit;
                progressLabel.transform.localPosition = new Vector3(
                    progressBarWidth * 0.5f + 0.2f + width * 0.5f, 0f, 0f);
            }
        }
    }

    // One picture per whole percent, made the first time it is needed and
    // kept for the rest of the game (101 tiny pictures at most).
    private static readonly Dictionary<int, Sprite> percentSprites = new Dictionary<int, Sprite>();

    private static Sprite PercentSprite(int percent)
    {
        Sprite s;

        if (percentSprites.TryGetValue(percent, out s) && s != null)
            return s;

        s = OffbeatPixelFont.Make(percent + "%", new Color32(255, 255, 255, 255),
                                  new Color32(60, 0, 80, 255), 1);
        percentSprites[percent] = s;
        return s;
    }

    private void DropProgressLabel()
    {
        progressShown = -1;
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

        Vector2 middle = new Vector2((arenaMin.x + arenaMax.x) * 0.5f,
                                     (arenaMin.y + arenaMax.y) * 0.5f);
        float width = arenaMax.x - arenaMin.x;

        // The sky: a purple glow that rises from the floor in eight steps, like
        // the coloured background of a Geometry Dash level.
        Sprite sky = MakeSprite(1, bh, delegate (int x, int ty)
        {
            int band = Mathf.Clamp(ty * 8 / Mathf.Max(1, bh), 0, 7);
            float f = band / 7f;
            f *= f;
            return new Color32((byte)(30f * f), 0, (byte)(44f * f), 255);
        });

        SpriteRenderer skyRenderer = AddSprite(sceneryRoot.transform, sky, middle, false, -16);
        skyRenderer.transform.localScale = new Vector3(width * PPU, 1f, 1f);

        // The glow of the floor line, which pulses on the beat.
        Sprite glow = MakeSprite(1, 12, delegate (int x, int ty)
        {
            int up = (11 - ty) / 2;                       // 0 on the floor line .. 5
            float a = 0.55f * Mathf.Pow(0.72f, up);
            return new Color32(220, 0, 255, (byte)(a * 255f));
        });

        floorGlow = AddSprite(sceneryRoot.transform, glow,
                              new Vector2(middle.x, floorTop + 6f / PPU), false, -9);
        floorGlow.transform.localScale = new Vector3(width * PPU, 1f, 1f);

        BuildProgressBar();
    }

    // A thin bar over the top of the arena with the percentage beside it:
    // how far through the phase the cube is, like Geometry Dash's level bar.
    private void BuildProgressBar()
    {
        progressBarWidth = 4f;

        GameObject bar = new GameObject("GD Progress");
        bar.transform.SetParent(sceneryRoot.transform, false);
        bar.transform.localPosition = new Vector3(
            (arenaMin.x + arenaMax.x) * 0.5f - 0.55f, arenaMax.y + 0.42f, 0f);

        AddRect(bar.transform, Vector2.zero, new Vector2(progressBarWidth + 0.1f, 0.2f),
                Color.white, 10, true);
        AddRect(bar.transform, Vector2.zero, new Vector2(progressBarWidth, 0.1f),
                Color.black, 11, true);

        progressFill = AddRect(bar.transform, Vector2.zero,
                               new Vector2(progressBarWidth * 0.001f, 0.1f), Magenta, 12, true);
        progressLabel = AddSprite(bar.transform, null,
                                  new Vector2(progressBarWidth * 0.5f + 0.2f, 0f), false, 12, true);
        progressShown = -1;
    }

    private SpriteRenderer AddSprite(Transform parent, Sprite sprite, Vector2 local,
                                     bool flipY, int order, bool unmasked = false)
    {
        GameObject g = new GameObject("Sprite");
        g.transform.SetParent(parent, false);
        g.transform.localPosition = new Vector3(local.x, local.y, 0f);

        SpriteRenderer sr = g.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.flipY = flipY;
        sr.sortingOrder = order;
        sr.maskInteraction = unmasked ? SpriteMaskInteraction.None
                                      : SpriteMaskInteraction.VisibleInsideMask;

        // This project's sprites need their own material per texture,
        // otherwise runtime-made sprites all show the wrong picture.
        if (sprite != null && sprite.texture != null)
            OffbeatAttackSkin.AssignMaterial(
                sr, sprite.texture, "gd_" + sprite.texture.GetHashCode());

        return sr;
    }

    private SpriteRenderer AddRect(Transform parent, Vector2 local, Vector2 size, Color colour,
                                   int order, bool unmasked = false)
    {
        SpriteRenderer sr = AddSprite(parent, WhiteSprite(), local, false, order, unmasked);
        sr.color = colour;
        sr.transform.localScale = new Vector3(size.x, size.y, 1f);
        return sr;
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
