using UnityEngine;
using System;
using System.Collections.Generic;

public enum OffbeatAttackType
{
    DirectionalBlock,
    Circle,
    Arrow,
    PianoTile,
    GdObstacle,
    Slider
}

// How an Osu slider's track is drawn through its points (the same four
// kinds osu has).
public enum OffbeatSliderShape
{
    Linear,     // straight lines from point to point
    Arc,        // a perfect circle through exactly 3 points
    Bezier,     // smooth curve; repeat a point twice for a sharp corner
    Catmull     // smooth curve that passes through every point
}

// The Geometry Dash obstacles (your sprites).
public enum OffbeatGdKind
{
    Spike,          // one full-size spike
    TinySpike,      // a wide, low spike
    LittleSpikes,   // a row of small spikes (Variant 0-2)
    MediumSpikes,   // a cluster of tall spikes (Variant 0-2)
    Block,          // solid; Size is how many tiles wide and tall
    HalfBlock,      // half-height solid; Size.x is how many tiles wide
    JumpPad,        // touch it to be launched high
    JumpOrb,        // press W while touching it to jump again in mid-air
    Pylon,          // decoration only, harmless
    Gap,            // a hole in the floor; Size.x is how many tiles wide
    PortalShip,     // passing through turns the cube into the spaceship
    PortalCube      // passing through turns the spaceship back into the cube
}

public enum OffbeatMovementType
{
    Stationary,
    Straight,
    BezierSpline
}

public enum OffbeatRotationType
{
    None,
    ConstantSpin,
    FollowMovement
}

public enum OffbeatBlockSide
{
    Top,
    Bottom,
    Left,
    Right
}

// Colour of the sprite. Circles have green, red, blue and yellow;
// blocks have red and blue (green and yellow fall back to those).
public enum OffbeatAttackColor
{
    Auto,
    Green,
    Red,
    Blue,
    Yellow
}

// Which DDR arrow to show. Auto points the way the arrow travels.
public enum OffbeatArrowFacing
{
    Auto,
    Up,
    Left,
    Down,
    Right
}

[Serializable]
public class BezierPoint
{
    // Position of the anchor, in arena coordinates.
    public Vector2 position;

    // Handle positions are offsets relative to the anchor.
    public Vector2 handleIn = new Vector2(-0.5f, 0f);
    public Vector2 handleOut = new Vector2(0.5f, 0f);
}

[Serializable]
public class OffbeatAttack
{
    [Header("Identity")]
    public string attackName = "New Attack";
    public OffbeatAttackType attackType;

    [Header("Timing")]
    [Min(0f)] public float startTime;
    [Min(0.01f)] public float duration = 2f;
    [Min(0f)] public float movementStartDelay;

    [Header("Position and Size")]
    public Vector2 position;
    public Vector2 size = Vector2.one;

    [Header("Visibility")]
    public bool visibleOutsideArena;

    [Header("Movement")]
    public OffbeatMovementType movementType;
    public float movementSpeed = 3f;
    public List<BezierPoint> path = new List<BezierPoint>();

    [Header("Straight Movement")]
    // Points of the straight-line path, relative to position.
    // Segments are perfectly straight (no curve).
    public List<Vector2> straightPath = new List<Vector2>();

    // If true, the attack leaves the first point heading towards the
    // second and bounces off the arena walls instead of following
    // the remaining points.
    public bool bounceOffWalls;
    [Min(0)] public int maxBounces = 5;

    [Header("Rotation")]
    public OffbeatRotationType rotationType;
    public float rotationSpeed = 180f;
    public bool rotateDuringDelay = true;
    public bool rotateDuringMovement = true;

    [Header("Directional Block")]
    public OffbeatBlockSide safeSide;

    [Tooltip("The block can be cut from any side (the side the player " +
             "first touches is the side they cut in from). Use with the " +
             "no-direction block pictures.")]
    public bool anyDirection;

    [Tooltip("Turns the whole block anticlockwise by this many degrees " +
             "(any angle, not only the four sides). The safe side and the " +
             "way the cut has to go turn with it. 0 = upright.")]
    public float blockAngle;

    [Header("Circle")]
    public float circleRadius = 1f;

    [Tooltip("Red and blue circles only (with Player Colours on): how many " +
             "seconds the player keeps the colour after landing it. " +
             "0 = the default (6 seconds).")]
    [Min(0f)] public float colourSeconds;

    [Header("Sprite")]
    public OffbeatAttackColor color;
    public OffbeatArrowFacing arrowFacing;

    [Header("DDR Lane Arrow")]
    [Tooltip("0 = a normal arrow. 1-4 = a DDR lane arrow (1 left, 2 down, " +
             "3 up, 4 right): the grey arrow row appears and the matching " +
             "grey arrow flashes when this arrow reaches the end of its path.")]
    [Range(0, 4)] public int ddrLaneNumber;

    [Tooltip("DDR lane arrows only. 0 = a normal arrow. More = a hold " +
             "(freeze) arrow: a long bar trails behind the arrow, and the " +
             "whole bar hurts, so stay out of the lane until it has passed. " +
             "This is the bar's length in world units.")]
    [Min(0f)] public float ddrHoldLength;

    [Header("Piano Tile")]
    [Tooltip("Which column the tile falls down (1 = leftmost). Start Time is " +
             "when it appears at the top and Duration is how long it takes " +
             "to reach the bottom: the player must be on it at that moment. " +
             "Needs a Piano Board arena change to be active.")]
    [Range(0, 8)] public int pianoColumn;

    [Tooltip("0 = a normal tile. 1 or more = a long (hold) tile that many " +
             "rows taller: you must keep standing on it, in the bottom " +
             "row of its column, until it has slid past. Leaving early " +
             "is a strike.")]
    [Range(0, 12)] public int pianoExtraRows;

    [Header("Osu Slider")]
    [Tooltip("How the track runs through the Straight Path points " +
             "(points are relative to Position). Start Time is when it " +
             "appears, Movement Start Delay is how long the ring takes to " +
             "close on the first circle (touch it then), and Movement " +
             "Speed is how fast the ball slides. Size is the circle width; " +
             "Circle Radius is how close you must be to hit the first circle.")]
    public OffbeatSliderShape sliderShape;

    [Tooltip("How many extra times the ball goes back and forth.")]
    [Range(0, 6)] public int sliderRepeats;

    [Tooltip("Make the ball move to the rhythm of the song. Each entry is a beat the ball lands on: " +
             "X = seconds after the ball starts to slide, Y = how far along the track it is then " +
             "(0 = the start, 1 = the end). The ball arrives at each point exactly on its beat, " +
             "pulses and pops a tick there, and eases from one point to the next, so it moves in " +
             "time with the music. Y must never go down. Leave empty for a ball at a steady " +
             "Movement Speed. (Use it on a slider with no repeats.)")]
    public List<Vector2> sliderKeys = new List<Vector2>();

    [Header("Geometry Dash Obstacle")]
    [Tooltip("What it is. StartTime is when it appears at the right edge; " +
             "Duration is not used (it scrolls until it's off the left edge). " +
             "Size is in tiles (a tile is one sprite) for Block, Half Block " +
             "and Gap. Position.y is how many tiles it sits above the floor " +
             "(for a Jump Orb: the height of its middle).")]
    public OffbeatGdKind gdKind;

    [Range(0, 2)] public int gdVariant;

    [Tooltip("Hangs from the ceiling instead of standing on the floor.")]
    public bool gdCeiling;
}

// A change to the arena's size and position. It snaps into place at `time`
// (seconds from the start of the stage, the same clock the attacks use).
// The normal arena is centre (0, 0) and size (12, 7); stay inside that.
[Serializable]
public class OffbeatArenaChange
{
    public string label = "Arena";

    [Tooltip("Time the change STARTS. With Blackout on, the screen goes black " +
             "and a sound plays at this time, and the arena changes " +
             "Arena Blackout Seconds later.")]
    [Min(0f)] public float time;

    [Tooltip("Black out the screen and play the sound before this change.")]
    public bool blackout = true;

    public Vector2 center = Vector2.zero;
    public Vector2 size = new Vector2(12f, 7f);

    [Header("Piano Tiles")]
    [Tooltip("Turns the arena into a white Piano Tiles board with grey " +
             "lines. A later change without this ticked removes it.")]
    public bool pianoBoard = false;

    [Range(2, 8)] public int pianoColumns = 4;
    [Range(2, 12)] public int pianoRows = 5;

    [Header("Geometry Dash")]
    [Tooltip("Turns the arena into a Geometry Dash strip: the player is a " +
             "cube that stays in one place and jumps with W while obstacles " +
             "scroll in from the right. A later change without this ticked " +
             "ends it.")]
    public bool geometryDash = false;

    [Tooltip("How fast obstacles scroll, in world units per second.")]
    public float gdSpeed = 6f;

    [Tooltip("Geometry Dash: seconds from one beat of the song to the next " +
             "(0 = no pulsing). The floor glow and the background flash on " +
             "every beat.")]
    public float gdBeatSeconds = 0f;

    [Tooltip("Geometry Dash: the stage time, in seconds, of any one beat of " +
             "the song (the first is fine).")]
    public float gdBeatOffset = 0f;

    [Header("Moving Arena")]
    [Tooltip("0 = the arena snaps (with a blackout if ticked). More than 0 = " +
             "the arena slides smoothly to the new position and size over " +
             "this many seconds, with no blackout. Use it to push the " +
             "arena around during hard sections. Not for Piano Tiles or " +
             "Geometry Dash changes.")]
    [Min(0f)] public float glideSeconds = 0f;
}

// A pause in the middle of a stage: the music and the attacks freeze, the
// dialogue box shows the lines (the player presses Space / Enter / Z for
// the next one), and then everything carries on from the same moment.
[Serializable]
public class OffbeatBreak
{
    [Tooltip("Stage time the pause happens, in seconds (the same clock the " +
             "attacks use).")]
    [Min(0f)] public float time;

    [Tooltip("One entry per page of text (about 60 letters fit on a page).")]
    [TextArea(2, 4)] public List<string> lines = new List<string>();
}

[CreateAssetMenu(
    fileName = "New Offbeat Stage",
    menuName = "Offbeat/Create Battle Stage"
)]
public class OffbeatStage : ScriptableObject
{
    [Header("Stage Information")]
    public string stageName = "New Stage";
    [Min(1f)] public float stageLength = 30f;

    [Header("Music")]
    [Tooltip("Path of the song inside a Resources folder, without the " +
             "extension. Example: Music/OffbeatTheme")]
    public string musicResource = "";

    [Tooltip("Nudges every attack against the music, in seconds. " +
             "Positive = attacks come later, negative = earlier. " +
             "Use this if the attacks feel a hair early or late.")]
    public float musicOffset = 0f;

    [Header("Pauses and dialogue")]
    public List<OffbeatBreak> breaks = new List<OffbeatBreak>();

    [Header("Colours")]
    [Tooltip("Turns on the red/blue colour system: landing a red or blue " +
             "circle turns the player that colour, and red/blue blocks " +
             "give a strike unless the player is the same colour.")]
    public bool playerColours = false;

    [Header("DDR Lanes")]
    [Tooltip("Distance between the four DDR lane centres.")]
    public float ddrLanePitch = 1.2f;

    [Tooltip("World size of the grey arrows in the row (the lane arrows " +
             "use their own Size, set it to match).")]
    public float ddrArrowSize = 1.0417f;

    [Tooltip("How far below the arena's top wall the grey arrow row sits.")]
    public float ddrTopInset = 0.75f;

    [Header("Arena")]
    [Tooltip("How long the screen stays black before an arena change " +
             "(for changes with Blackout ticked).")]
    [Min(0f)] public float arenaBlackoutSeconds = 0.25f;

    [Tooltip("Every time the arena snaps to a new shape behind a blackout, " +
             "the player is put back in the middle of it, like the boxes " +
             "in Undertale. Otherwise the player stays where they were " +
             "(pushed inside if the old spot is gone), which can leave " +
             "them in a corner right where the first attack arrives. " +
             "Geometry Dash arenas place the player themselves.")]
    public bool recentrePlayerOnArenaChange = false;

    [Header("Beat pulse")]
    [Tooltip("The arena's white border swells on every beat of the song, so " +
             "you can see the rhythm (and whether the sound and the picture " +
             "agree). Seconds between beats; 0 = no pulse.")]
    [Min(0f)] public float pulseSeconds = 0f;

    [Tooltip("Stage time (seconds) of one beat; the others follow every " +
             "Pulse Seconds.")]
    public float pulseOffset = 0f;

    [Tooltip("Or the exact stage times of every beat (for a song that is " +
             "not perfectly steady). Used instead of Pulse Seconds and " +
             "Pulse Offset when it has entries. Must be in time order.")]
    public List<float> pulseBeats = new List<float>();

    [Tooltip("Stage times of the song's biggest hits. The border swells " +
             "more on these. Must be in time order.")]
    public List<float> pulseAccents = new List<float>();

    [Tooltip("Snaps the arena to a new size/position at the given time. " +
             "Before the first change the arena is its normal size.")]
    public List<OffbeatArenaChange> arenaChanges =
        new List<OffbeatArenaChange>();

    [Header("Attacks")]
    public List<OffbeatAttack> attacks =
        new List<OffbeatAttack>();
}

[CreateAssetMenu(
    fileName = "New Offbeat Battle",
    menuName = "Offbeat/Create Battle"
)]
public class OffbeatBattle : ScriptableObject
{
    public string battleName = "New Battle";
    public List<OffbeatStage> stages =
        new List<OffbeatStage>();
}