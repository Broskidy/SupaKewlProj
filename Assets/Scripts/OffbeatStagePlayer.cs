using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using UnityEngine.Events;

public class OffbeatStagePlayer : MonoBehaviour
{
    [Header("Stage")]
    public OffbeatStage stage;
    public bool playOnStart;

    [Header("Attack Prefabs")]
    public GameObject blockPrefab;
    public GameObject circlePrefab;
    public GameObject arrowPrefab;

    [Header("Sprites")]
    [Tooltip("Use the pixel-art sprites from Resources/Attacks.")]
    public bool useSprites = true;

    [Tooltip("Only used if an arrow sprite has no outline. Arrows " +
             "normally use the exact shape of their sprite.")]
    public float arrowHitboxSize = 0.9f;

    [Header("DDR grading (closest the player got to the arrow)")]
    public float ddrPerfectGap = 0.6f;
    public float ddrExcellentGap = 1.1f;
    public float ddrNiceGap = 1.7f;
    public float ddrGoodGap = 2.4f;

    [Range(0f, 1f)]
    public float orbBodyAlpha = 0.6f;

    [Header("References")]
    public Transform player;

    [Header("Arena Bounds - World Coordinates")]
    public Vector2 arenaMin = new Vector2(-6f, -3.5f);
    public Vector2 arenaMax = new Vector2(6f, 3.5f);

    [Header("Circle Result")]
    [Tooltip("Damage dealt when the player is outside a circle when it ends.")]
    public int circleFailureDamage = 1;

    public UnityEvent onCircleFailure;

    [Header("Music")]
    [Tooltip("Plays the stage's song and keeps the attacks locked to it.")]
    public bool playMusic = true;

    [Range(0f, 1f)]
    public float musicVolume = 0.8f;

    private AudioSource musicSource;

    [Tooltip("How long after the game clock reaches a moment of the song that " +
             "moment is HEARD, in seconds. The game clock waits this long so " +
             "what you SEE lands with what you HEAR. It covers Unity's audio " +
             "buffering and the silence an MP3 file starts with (Unity keeps " +
             "it, so the song plays about 25 ms late). Measured from a screen " +
             "recording of the song against the black screens: about 0.175. " +
             "While playing, [ and ] change it by 10 ms and \\ puts it back; " +
             "the value you set is remembered.")]
    public float audioLatency = 0.175f;

    [Tooltip("The first time the game is played (no audio delay remembered " +
             "yet) a short sync check runs before the song: a click and a " +
             "flash, and you move the flash until they land together. It " +
             "finds the delay of YOUR speakers or headphones (wireless ones " +
             "add 0.1 - 0.3 s that no recording shows). Backslash puts the " +
             "delay back to the default, so the check comes back next time.")]
    public bool syncCheckFirstRun = true;

    // A sound the game starts comes out of the speakers about this long
    // later (measured from a recording). The arena sound is started this much
    // before the screen goes black, so the two arrive together.
    public const float SoundLeadSeconds = 0.11f;

    private const string LatencyKey = "Offbeat.AudioLatency";
    private float defaultAudioLatency;
    private bool syncCheckRunning;
    private float latencyShownUntil;
    private GUIStyle latencyStyle;

    // The song is scheduled this far ahead of the moment the clock starts
    // from, so it is sure to be ready when its time comes.
    private const double MusicLeadSeconds = 0.3;

    [Header("Arena Changes")]
    [Tooltip("Gap between the arena walls and where the player is stopped.")]
    public Vector2 playerWallInset = new Vector2(0.2f, 0.19f);

    [Tooltip("How far left of the arena the strike column sits.")]
    public float strikeColumnGap = 1.4f;

    // The arena as it was when the scene loaded, restored when a stage starts.
    private Vector2 baseArenaMin;
    private Vector2 baseArenaMax;
    private OffbeatArenaFrame arenaFrame;

    [Header("Arena Change Effect")]
    [Range(0f, 1f)]
    public float arenaSoundVolume = 0.9f;

    private OffbeatScreenBlackout blackout;
    private AudioSource sfxSource;
    private AudioClip arenaSound;
    private bool arenaSoundMissingWarned;

    // One step of the arena timeline: either the start of a blackout, or the
    // moment the arena really changes.
    private class ArenaStep
    {
        public float time;
        public bool beginBlackout;
        public bool soundStarted;
        public OffbeatArenaChange change;
    }

    private OffbeatDialogue dialogue;
    private Coroutine glideRoutine;

    // The grey arrow row at the top, created the first time a DDR lane
    // arrow is spawned.
    private OffbeatReceptorRow receptorRow;

    private Coroutine stageRoutine;

    // The Piano Tiles board, created the first time a change asks for it.
    private OffbeatPianoBoard pianoBoard;
    private OffbeatCombo combo;
    private OffbeatJudgement judgement;

    // The Geometry Dash mode, created the first time a change asks for it.
    private OffbeatGdMode gd;
    private bool pianoWarned;
    private bool gdWarned;

    private readonly List<GameObject> activeAttacks =
        new List<GameObject>();

    private SpriteMask arenaMask;
    private Sprite arenaMaskSprite;
    private Texture2D arenaMaskTexture;

    private void Awake()
    {
        baseArenaMin = arenaMin;
        baseArenaMax = arenaMax;
        CreateArenaMask();

        // A delay the player set themselves wins over the default.
        defaultAudioLatency = audioLatency;

        if (PlayerPrefs.HasKey(LatencyKey))
            audioLatency = Mathf.Clamp(
                PlayerPrefs.GetFloat(LatencyKey, audioLatency), -0.3f, 0.6f);
    }

    // [ and ] nudge the audio delay by 10 ms, the backslash key puts it back
    // to the default.
    // If the attacks seem to land a hair BEFORE the beat you hear, press ].
    // If they land AFTER it, press [.
    private void Update()
    {
        // (the sync check has its own keys for the same job)
        if (syncCheckRunning)
            return;

        if (Input.GetKeyDown(KeyCode.RightBracket))
            NudgeLatency(0.01f);
        else if (Input.GetKeyDown(KeyCode.LeftBracket))
            NudgeLatency(-0.01f);
        else if (Input.GetKeyDown(KeyCode.Backslash))
        {
            PlayerPrefs.DeleteKey(LatencyKey);
            audioLatency = defaultAudioLatency;
            latencyShownUntil = Time.unscaledTime + 2f;
        }
    }

    private void NudgeLatency(float delta)
    {
        // (half-millisecond grid: ten presses add up to 100 ms whatever the
        // delay started at, e.g. 0.175 or a value the sync check found)
        audioLatency = Mathf.Clamp(
            Mathf.Round((audioLatency + delta) * 2000f) / 2000f, -0.3f, 0.6f);

        PlayerPrefs.SetFloat(LatencyKey, audioLatency);
        latencyShownUntil = Time.unscaledTime + 2f;
    }

    private void OnGUI()
    {
        if (Time.unscaledTime >= latencyShownUntil)
            return;

        if (latencyStyle == null)
        {
            latencyStyle = new GUIStyle(GUI.skin.label);
            latencyStyle.fontSize = 18;
            latencyStyle.normal.textColor = Color.white;
        }

        GUI.depth = -20000;
        GUI.Label(new Rect(16f, 12f, 900f, 30f),
                  "Audio delay " + Mathf.RoundToInt(audioLatency * 1000f) +
                  " ms     ( [  ]  change it,  \\  reset )", latencyStyle);
    }

    private void Start()
    {
        // The combo counter is there for the whole battle.
        combo = OffbeatCombo.Create();
        combo.Place(arenaMin, arenaMax);

        // Grades (PERFECT ... MISS) and the score.
        OffbeatScore.ResetScore();
        judgement = OffbeatJudgement.Create();
        judgement.Place(arenaMin, arenaMax);

        OffbeatScore.OnSuccess += OnScoreSuccess;

        PlayerHealth health = GetPlayerHealth();

        if (health != null)
            health.StrikeTaken += OnStrikeTaken;

        if (playOnStart && stage != null)
            PlayStage();
    }

    private void OnScoreSuccess()
    {
        if (combo != null)
            combo.Hit();
    }

    private void OnStrikeTaken()
    {
        OffbeatScore.BreakStreak();

        if (combo != null)
            combo.Miss();
    }

    private void OnDestroy()
    {
        Cursor.visible = true;

        if (receptorRow != null)
            Destroy(receptorRow.gameObject);

        if (pianoBoard != null)
            Destroy(pianoBoard.gameObject);

        OffbeatScore.OnSuccess -= OnScoreSuccess;
        OffbeatScore.SaveHigh();

        if (gd != null)
            Destroy(gd.gameObject);

        PlayerHealth h = GetPlayerHealth();

        if (h != null)
            h.StrikeTaken -= OnStrikeTaken;

        if (combo != null)
            Destroy(combo.gameObject);

        if (judgement != null)
            Destroy(judgement.gameObject);

        if (arenaMask != null)
            Destroy(arenaMask.gameObject);

        if (arenaMaskSprite != null)
            Destroy(arenaMaskSprite);

        if (arenaMaskTexture != null)
            Destroy(arenaMaskTexture);
    }

    private void CreateArenaMask()
    {
        GameObject maskObject =
            new GameObject("Offbeat Arena Sprite Mask");

        arenaMask = maskObject.AddComponent<SpriteMask>();

        // Create a solid white square sprite for the mask.
        arenaMaskTexture = new Texture2D(1, 1);
        arenaMaskTexture.SetPixel(0, 0, Color.white);
        arenaMaskTexture.Apply();

        arenaMaskSprite = Sprite.Create(
            arenaMaskTexture,
            new Rect(0, 0, 1, 1),
            new Vector2(0.5f, 0.5f),
            1f);

        arenaMask.sprite = arenaMaskSprite;

        Vector2 arenaSize = arenaMax - arenaMin;
        Vector2 arenaCenter = (arenaMin + arenaMax) * 0.5f;

        maskObject.transform.position =
            new Vector3(arenaCenter.x, arenaCenter.y, 0);

        maskObject.transform.localScale =
            new Vector3(arenaSize.x, arenaSize.y, 1);

        // Allow the mask to affect sprites across the Default layer.
        int defaultLayer = SortingLayer.NameToID("Default");

        arenaMask.isCustomRangeActive = true;
        arenaMask.backSortingLayerID = defaultLayer;
        arenaMask.frontSortingLayerID = defaultLayer;
        arenaMask.backSortingOrder = -32768;
        arenaMask.frontSortingOrder = 32767;
    }

    // While DDR lane arrows are active the grey arrow row is a ceiling:
    // lane arrows vanish at the row, so the player must not be able to
    // sit above it. When the row goes away the normal limit comes back.
    private void LateUpdate()
    {
        if (player == null)
            return;

        PlayerMovement movement = player.GetComponent<PlayerMovement>();

        if (movement == null)
            return;

        float top = arenaMax.y - playerWallInset.y;

        if (receptorRow != null && receptorRow.IsActive)
            top = Mathf.Min(top, receptorRow.CeilingY);

        if (!Mathf.Approximately(movement.maxBounds.y, top))
        {
            movement.maxBounds =
                new Vector2(movement.maxBounds.x, top);
        }
    }

    // Cuts the screen to black and plays the arena sound. The player can't
    // be hurt while they can't see (plus a moment after, to get their bearings).
    //
    // The screen stays black until the arena has really changed (the stage
    // clock decides when; see the apply step in PlayStageRoutine), so the old
    // arena can never flash back for a frame or two. The extra second here is
    // only a safety net.
    private void BeginBlackout(float seconds, bool playSound)
    {
        if (blackout == null)
            blackout = gameObject.AddComponent<OffbeatScreenBlackout>();

        blackout.Hold(seconds + 1f);

        if (playSound)
            PlayArenaSound();

        PlayerHealth health = GetPlayerHealth();

        if (health != null)
            health.MakeSafeFor(seconds + 0.3f);
    }

    // The deep arena-change sound (Resources/Sounds/ArenaChange).
    private void PlayArenaSound()
    {
        if (arenaSound == null)
            arenaSound = Resources.Load<AudioClip>("Sounds/ArenaChange");

        if (arenaSound != null)
        {
            if (sfxSource == null)
            {
                sfxSource = gameObject.AddComponent<AudioSource>();
                sfxSource.playOnAwake = false;
                sfxSource.spatialBlend = 0f;
            }

            sfxSource.PlayOneShot(arenaSound, arenaSoundVolume);
        }
        else if (!arenaSoundMissingWarned)
        {
            arenaSoundMissingWarned = true;
            Debug.LogWarning(
                "Offbeat: no sound at Resources/Sounds/ArenaChange.");
        }
    }

    private class PulseState
    {
        public float nextBeat;      // regular beats: the next one's stage time
        public int beatIndex;       // listed beats: the next one
        public int accentIndex;     // the next big hit
    }

    // The border of the box swells a little on every beat of the song and more on its big hits, so the rhythm
    // can be seen (and so can any disagreement between the sound and the picture).
    private void UpdatePulse(float elapsed, PulseState ps)
    {
        List<float> beats = stage.pulseBeats;
        List<float> accents = stage.pulseAccents;
        bool listed = beats != null && beats.Count > 0;
        bool regular = !listed && stage.pulseSeconds > 0.05f;
        bool hasAccents = accents != null && accents.Count > 0;

        if (!listed && !regular && !hasAccents)
            return;

        if (arenaFrame == null)
            ApplyArena(arenaMin, arenaMax);

        if (listed)
        {
            while (ps.beatIndex < beats.Count && beats[ps.beatIndex] <= elapsed)
            {
                // A beat that was missed by a long hitch is not played late.
                if (elapsed - beats[ps.beatIndex] < 0.15f)
                    arenaFrame.Beat(1f);

                ps.beatIndex++;
            }
        }
        else if (regular)
        {
            while (ps.nextBeat <= elapsed)
            {
                if (elapsed - ps.nextBeat < stage.pulseSeconds * 0.5f)
                    arenaFrame.Beat(1f);

                ps.nextBeat += stage.pulseSeconds;
            }
        }

        while (hasAccents && ps.accentIndex < accents.Count && accents[ps.accentIndex] <= elapsed)
        {
            if (elapsed - accents[ps.accentIndex] < 0.15f)
                arenaFrame.Beat(2.2f);

            ps.accentIndex++;
        }

        arenaFrame.Tick(Time.deltaTime);
    }

    // Snaps the arena to a new rectangle: borders, attack mask, player limits
    // and the strike column all follow. A player standing in a part that
    // disappears is pushed to the nearest spot inside (no damage).
    public void ApplyArena(Vector2 min, Vector2 max)
    {
        arenaMin = min;
        arenaMax = max;

        Vector2 centre = (min + max) * 0.5f;
        Vector2 size = max - min;

        if (arenaMask != null)
        {
            arenaMask.transform.position =
                new Vector3(centre.x, centre.y, 0f);

            arenaMask.transform.localScale =
                new Vector3(size.x, size.y, 1f);
        }

        if (arenaFrame == null)
            arenaFrame = new OffbeatArenaFrame();

        arenaFrame.Apply(min, max);

        if (combo != null)
            combo.Place(min, max);

        if (judgement != null)
            judgement.Place(min, max);

        if (receptorRow != null)
            receptorRow.Place(min, max);

        if (player == null)
            return;

        Vector2 playerMin = min + playerWallInset;
        Vector2 playerMax = max - playerWallInset;

        PlayerMovement movement = player.GetComponent<PlayerMovement>();

        if (movement != null)
        {
            movement.minBounds = playerMin;
            movement.maxBounds = playerMax;
        }

        Vector2 position = player.position;

        Vector2 clamped = new Vector2(
            Mathf.Clamp(position.x, playerMin.x, playerMax.x),
            Mathf.Clamp(position.y, playerMin.y, playerMax.y));

        if (clamped != position)
        {
            Rigidbody2D body = player.GetComponent<Rigidbody2D>();

            if (body != null)
                body.position = clamped;

            player.position = new Vector3(
                clamped.x, clamped.y, player.position.z);
        }

        PlayerHealth health = GetPlayerHealth();

        if (health != null)
        {
            health.displayWorldPosition = new Vector2(
                min.x - strikeColumnGap, centre.y);
        }
    }

    public void PlayStage()
    {
        StopStage();
        OffbeatScore.SaveHigh();
        OffbeatScore.ResetScore();
        OffbeatScore.LoadHigh(stage != null ? stage.name : "none");

        if (judgement != null)
            judgement.ResetAll();

        stageRoutine = StartCoroutine(PlayStageRoutine());
    }

    public void StopStage()
    {
        if (stageRoutine != null)
            StopCoroutine(stageRoutine);

        stageRoutine = null;

        if (glideRoutine != null)
            StopCoroutine(glideRoutine);

        glideRoutine = null;
        Time.timeScale = 1f;
        Cursor.visible = true;

        if (dialogue != null)
        {
            Destroy(dialogue.gameObject);
            dialogue = null;
        }

        if (musicSource != null)
            musicSource.Stop();

        ApplyArena(baseArenaMin, baseArenaMax);

        if (blackout != null)
            blackout.HideNow();

        if (player != null)
        {
            PlayerColour colour = player.GetComponent<PlayerColour>();

            if (colour != null)
                colour.Clear();
        }

        if (pianoBoard != null)
            pianoBoard.Hide();

        if (combo != null)
            combo.ResetAndHide();

        if (gd != null)
            gd.End();

        // Rebuilt for the next stage, which may use different DDR sizes.
        if (receptorRow != null)
        {
            Destroy(receptorRow.gameObject);
            receptorRow = null;
        }

        foreach (GameObject attack in activeAttacks)
        {
            if (attack != null)
                Destroy(attack);
        }

        activeAttacks.Clear();
    }

    private IEnumerator PlayStageRoutine()
    {
        if (stage == null)
            yield break;

        List<OffbeatAttack> ordered =
            new List<OffbeatAttack>(stage.attacks);

        ordered.Sort((a, b) =>
            a.startTime.CompareTo(b.startTime));

        PrepareHoldStrips(ordered);

        // If the stage has a song, the song is the clock: attacks are timed
        // against the audio system's own time, so they stay locked to the
        // beat even if the frame rate stutters.
        AudioClip clip = null;

        if (playMusic && !string.IsNullOrEmpty(stage.musicResource))
        {
            clip = Resources.Load<AudioClip>(stage.musicResource);

            if (clip == null)
                Debug.LogWarning("Offbeat: no song found at Resources/" +
                                 stage.musicResource);
        }

        double startDsp = 0;

        if (clip != null)
        {
            if (musicSource == null)
            {
                musicSource = gameObject.AddComponent<AudioSource>();
                musicSource.playOnAwake = false;
                musicSource.loop = false;
                musicSource.spatialBlend = 0f;
            }

            // The song has to be fully loaded BEFORE it is scheduled. Its
            // import setting "Preload Audio Data" is off, so Unity would
            // otherwise decode the four-minute file at the moment it is
            // played: the song then starts late (about half a second in a
            // recording) while the stage clock starts on time, and every
            // attack lands early against the music.
            if (clip.loadState != AudioDataLoadState.Loaded)
            {
                clip.LoadAudioData();

                float waited = 0f;

                while (clip.loadState == AudioDataLoadState.Loading &&
                       waited < 20f)
                {
                    waited += Time.unscaledDeltaTime;
                    yield return null;
                }
            }

            // The very first time: a click and a flash, to find out how late
            // THIS computer's sound is (see OffbeatSyncCheck). The song is
            // loaded already, so nothing waits when it is scheduled below.
            if (syncCheckFirstRun && !PlayerPrefs.HasKey(LatencyKey))
            {
                syncCheckRunning = true;
                OffbeatSyncCheck check = OffbeatSyncCheck.Create(audioLatency);

                while (check != null && !check.Finished)
                    yield return null;

                if (check != null)
                {
                    audioLatency = check.Latency;
                    Destroy(check.gameObject);
                }

                syncCheckRunning = false;
            }

            musicSource.Stop();
            musicSource.clip = clip;
            musicSource.volume = musicVolume;

            // Start a moment from now so the song and the clock begin together.
            startDsp = AudioSettings.dspTime + MusicLeadSeconds;
            musicSource.PlayScheduled(startDsp);
        }

        // The arena timeline. A change with Blackout ticked becomes two
        // steps: the screen goes black (with a sound) at its time, and the
        // arena really changes when the blackout is over.
        List<ArenaStep> arenaSteps = new List<ArenaStep>();

        foreach (OffbeatArenaChange c in stage.arenaChanges)
        {
            bool black = c.blackout && stage.arenaBlackoutSeconds > 0f &&
                         c.glideSeconds <= 0f;

            if (black)
            {
                arenaSteps.Add(new ArenaStep
                {
                    time = c.time,
                    beginBlackout = true,
                    change = c
                });
            }

            arenaSteps.Add(new ArenaStep
            {
                time = c.time + (black ? stage.arenaBlackoutSeconds : 0f),
                beginBlackout = false,
                change = c
            });
        }

        arenaSteps.Sort((a, b) =>
        {
            int byTime = a.time.CompareTo(b.time);

            if (byTime != 0)
                return byTime;

            // At the same moment, start a blackout before applying a change.
            return b.beginBlackout.CompareTo(a.beginBlackout);
        });

        List<OffbeatBreak> breaks = new List<OffbeatBreak>(stage.breaks);
        breaks.Sort((a, b) => a.time.CompareTo(b.time));

        float elapsed = 0f;
        int nextAttack = 0;
        int nextArena = 0;
        int nextBreak = 0;

        // The border of the box swells on the song's beats and more on its big hits.
        PulseState pulseState = new PulseState { nextBeat = stage.pulseOffset };

        // Set once we have checked that the song really started when planned.
        bool startChecked = clip == null;

        // Nobody wants the mouse pointer sitting on top of the arena.
        Cursor.visible = false;

        // Until the player has set their own audio delay, say how to.
        if (clip != null && !PlayerPrefs.HasKey(LatencyKey))
            latencyShownUntil = Time.unscaledTime + 6f;

        while (elapsed < stage.stageLength)
        {
            // A pause: freeze the music and everything else, show the
            // dialogue, then carry on from exactly the same moment.
            if (nextBreak < breaks.Count && breaks[nextBreak].time <= elapsed)
            {
                double pausedAt = AudioSettings.dspTime;

                yield return RunBreak(breaks[nextBreak]);

                // The audio clock kept running while we were paused.
                startDsp += AudioSettings.dspTime - pausedAt;
                nextBreak++;
            }

            // Sounds leave the speakers a moment after the game plays them,
            // so the arena sound is started a little early to arrive together
            // with the black screen.
            float soundLead = clip != null ? SoundLeadSeconds : 0f;

            for (int i = nextArena; i < arenaSteps.Count; i++)
            {
                ArenaStep early = arenaSteps[i];

                if (early.time > elapsed + soundLead)
                    break;

                if (early.beginBlackout && !early.soundStarted)
                {
                    early.soundStarted = true;
                    PlayArenaSound();
                }
            }

            // The arena timeline: blackouts begin, arenas snap to their shape.
            while (nextArena < arenaSteps.Count &&
                   arenaSteps[nextArena].time <= elapsed)
            {
                ArenaStep step = arenaSteps[nextArena];

                if (step.beginBlackout)
                {
                    BeginBlackout(stage.arenaBlackoutSeconds,
                                  !step.soundStarted);
                    step.soundStarted = true;
                }
                else if (step.change.glideSeconds > 0f)
                {
                    // A smooth slide: no blackout, no sound.
                    if (glideRoutine != null)
                        StopCoroutine(glideRoutine);

                    glideRoutine = StartCoroutine(GlideArena(
                        step.change.center - step.change.size * 0.5f,
                        step.change.center + step.change.size * 0.5f,
                        step.change.glideSeconds));
                }
                else
                {
                    Vector2 half = step.change.size * 0.5f;

                    ApplyArena(
                        step.change.center - half,
                        step.change.center + half);

                    bool blackedOut = step.change.blackout &&
                                      stage.arenaBlackoutSeconds > 0f;

                    // The grey DDR arrows belong to the pattern that is over.
                    // They must not follow the player into the next box (nor
                    // keep an invisible ceiling over their head).
                    if (blackedOut && receptorRow != null)
                        receptorRow.HideNow();

                    // Same for grade words that were still fading out.
                    if (blackedOut && judgement != null)
                        judgement.ClearPopups();

                    UpdatePianoBoard(step.change);
                    UpdateGeometryDash(step.change);

                    // Like the boxes in Undertale: every new box starts with
                    // the player in its middle (done behind the black screen).
                    // Geometry Dash puts the cube where it wants it itself.
                    if (stage.recentrePlayerOnArenaChange &&
                        !step.change.geometryDash)
                        CentrePlayer();

                    // A DDR pattern shows its grey arrows from the moment its
                    // box appears, not only when the first arrow spawns.
                    ShowReceptorsForNextPattern(
                        ordered, nextAttack, step.time);

                    if (!blackedOut)
                    {
                        // A change with no blackout still gets the sound.
                        PlayArenaSound();
                    }
                    else if (blackout != null)
                    {
                        // The new arena is in place: the screen can come back
                        // (a couple of frames from now, so the walls, board
                        // and HUD have all caught up).
                        blackout.ReleaseAfterFrames(2);
                    }
                }

                nextArena++;
            }

            while (nextAttack < ordered.Count &&
                   ordered[nextAttack].startTime <= elapsed)
            {
                SpawnAttack(ordered[nextAttack],
                            elapsed - ordered[nextAttack].startTime);
                nextAttack++;
            }

            if (clip != null)
            {
                // Once the song is really playing, check it started when it
                // was asked to. If the audio system was late for any reason,
                // the clock follows the song (not the plan): the attacks must
                // match what is heard.
                if (!startChecked &&
                    AudioSettings.dspTime >= startDsp + 0.3)
                {
                    if (musicSource.timeSamples > 0 && clip.frequency > 0)
                    {
                        startChecked = true;

                        double actualStart = AudioSettings.dspTime -
                            (double)musicSource.timeSamples / clip.frequency;

                        double error = actualStart - startDsp;

                        if (Mathf.Abs((float)error) > 2f)
                        {
                            // Not believable (the song can't be seconds out
                            // after being scheduled): keep the plan.
                            Debug.LogWarning(
                                "Offbeat: the song position looks wrong (" +
                                (error * 1000.0).ToString("0") +
                                " ms from plan), so the planned start is kept.");
                        }
                        else if (Mathf.Abs((float)error) > 0.04f)
                        {
                            Debug.LogWarning(
                                "Offbeat: the song started " +
                                (error * 1000.0).ToString("0") +
                                " ms later than planned. The stage clock " +
                                "now follows the song.");

                            startDsp = actualStart;
                        }
                    }
                    else if (AudioSettings.dspTime >= startDsp + 5.0)
                    {
                        startChecked = true;
                        Debug.LogWarning(
                            "Offbeat: the song has not started playing.");
                    }
                }

                elapsed = (float)(AudioSettings.dspTime - startDsp) -
                          stage.musicOffset - audioLatency;
            }
            else
            {
                elapsed += Time.deltaTime;
            }

            if (gd != null && gd.IsActive)
                gd.StageTime = elapsed;

            UpdatePulse(elapsed, pulseState);

            yield return null;
        }

        OffbeatScore.SaveHigh();

        // The song is longer than the stage. Let it fade out instead of
        // playing on over an empty box.
        if (musicSource != null && musicSource.isPlaying)
        {
            float startVolume = musicSource.volume;
            float faded = 0f;

            while (faded < StageEndFadeSeconds && musicSource.isPlaying)
            {
                faded += Time.unscaledDeltaTime;

                musicSource.volume = Mathf.Lerp(
                    startVolume, 0f, Mathf.Clamp01(faded / StageEndFadeSeconds));

                yield return null;
            }

            musicSource.Stop();
            musicSource.volume = musicVolume;
        }

        Cursor.visible = true;
        stageRoutine = null;
    }

    // How long the song takes to fade out when the stage is over.
    private const float StageEndFadeSeconds = 2.5f;

    // Puts the player in the middle of the arena. Done while the screen is
    // black, so nobody sees the jump.
    private void CentrePlayer()
    {
        if (player == null)
            return;

        Vector2 centre = (arenaMin + arenaMax) * 0.5f;

        Rigidbody2D body = player.GetComponent<Rigidbody2D>();

        if (body != null)
            body.position = centre;

        player.position = new Vector3(centre.x, centre.y, player.position.z);
    }

    // If the next pattern is a DDR one (a lane arrow is about to spawn), show
    // the grey arrow row right away.
    private void ShowReceptorsForNextPattern(
        List<OffbeatAttack> ordered, int firstIndex, float now)
    {
        for (int i = firstIndex; i < ordered.Count; i++)
        {
            OffbeatAttack a = ordered[i];

            if (a.startTime > now + 1.5f)
                break;

            if (a.attackType == OffbeatAttackType.Arrow && a.ddrLaneNumber > 0)
            {
                PrepareReceptors(a);
                return;
            }
        }
    }

    // ------------------------------------------------- pauses and arena glide

    private IEnumerator RunBreak(OffbeatBreak pause)
    {
        if (musicSource != null && musicSource.isPlaying)
            musicSource.Pause();

        float oldScale = Time.timeScale;
        Time.timeScale = 0f;

        if (dialogue == null)
            dialogue = OffbeatDialogue.Create();

        List<string> pages = pause.lines != null && pause.lines.Count > 0
            ? pause.lines : new List<string> { "..." };

        yield return dialogue.Run(pages);

        Time.timeScale = oldScale <= 0f ? 1f : oldScale;

        if (musicSource != null)
            musicSource.UnPause();
    }

    // Slides the arena from where it is now to a new rectangle. The player
    // is kept inside as the walls move.
    private IEnumerator GlideArena(Vector2 toMin, Vector2 toMax, float seconds)
    {
        Vector2 fromMin = arenaMin;
        Vector2 fromMax = arenaMax;
        float t = 0f;

        while (t < seconds)
        {
            t += Time.deltaTime;
            float f = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / seconds));

            ApplyArena(Vector2.Lerp(fromMin, toMin, f),
                       Vector2.Lerp(fromMax, toMax, f));

            yield return null;
        }

        ApplyArena(toMin, toMax);
        glideRoutine = null;
    }

    // ------------------------------------------------------ geometry dash

    // Starts or ends Geometry Dash to match the arena change that just
    // happened (the player turns into the cube, or goes back to normal).
    private void UpdateGeometryDash(OffbeatArenaChange change)
    {
        if (change.geometryDash)
        {
            if (gd == null)
                gd = OffbeatGdMode.Create();

            gd.Begin(arenaMin, arenaMax, player, GetPlayerHealth(),
                     change.gdSpeed);
            gd.SetBeat(change.gdBeatSeconds, change.gdBeatOffset);

            // The bar over the arena runs from here to the next change that
            // turns Geometry Dash off (or the end of the stage).
            float start = change.time;

            if (change.blackout && stage.arenaBlackoutSeconds > 0f &&
                change.glideSeconds <= 0f)
                start += stage.arenaBlackoutSeconds;

            float end = stage.stageLength;

            foreach (OffbeatArenaChange c in stage.arenaChanges)
                if (!c.geometryDash && c.time > change.time && c.time < end)
                    end = c.time;

            gd.SetPhase(start, end);
        }
        else if (gd != null && gd.IsActive)
        {
            gd.End();
        }
    }

    // ---------------------------------------------------------- piano tiles

    // Shows or hides the board to match the arena change that just happened.
    private void UpdatePianoBoard(OffbeatArenaChange change)
    {
        if (change.pianoBoard)
        {
            if (pianoBoard == null)
                pianoBoard = OffbeatPianoBoard.Create();

            pianoBoard.Show(arenaMin, arenaMax,
                            change.pianoColumns, change.pianoRows);

        }
        else if (pianoBoard != null)
        {
            pianoBoard.Hide();
        }
    }

    // A black tile slides down its column. When it reaches the bottom of
    // the board the player has to be standing on it (centre inside the
    // tile), or it's a strike. The tile then turns grey (or red) and
    // carries on out of the bottom.
    private void SpawnPianoTile(OffbeatAttack settings)
    {
        if (pianoBoard == null || !pianoBoard.IsShown)
        {
            if (!pianoWarned)
            {
                pianoWarned = true;
                Debug.LogWarning(
                    "Offbeat: a Piano Tile was spawned but there is no " +
                    "Piano Board. Tick Piano Board on an arena change.");
            }
            return;
        }

        int column = Mathf.Clamp(
            settings.pianoColumn - 1, 0, pianoBoard.Columns - 1);

        GameObject tile = new GameObject("Piano Tile");
        SpriteRenderer sr = tile.AddComponent<SpriteRenderer>();
        PianoSprite(sr, pianoBoard.TileSprite(OffbeatPianoBoard.TileLook.Black));
        sr.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
        sr.sortingOrder = -5;

        activeAttacks.Add(tile);
        StartCoroutine(RunPianoTile(tile, sr, column, settings.duration,
                                    settings.pianoExtraRows));
    }

    // A 1 x 1 unit white sprite with its pivot at the bottom middle, stretched
    // to size for the yellow "held" fill of a long Piano tile.
    private Sprite holdFillSprite;

    private Sprite HoldFillSprite()
    {
        if (holdFillSprite != null)
            return holdFillSprite;

        Texture2D tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.SetPixel(0, 0, Color.white);
        tex.Apply();

        holdFillSprite = Sprite.Create(
            tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0f), 1f);
        return holdFillSprite;
    }

    // Puts a sprite on a Piano renderer together with its own material that
    // holds the sprite's texture, like every other attack does. Without this,
    // sprites that Unity draws in the same batch can end up all showing the
    // texture of just one of them: the yellow "held" fill of a long tile was
    // drawn with the black tile's texture, so it turned into a dark layer
    // the moment the tile's bottom reached the bottom of the board.
    private static void PianoSprite(SpriteRenderer sr, Sprite sprite)
    {
        sr.sprite = sprite;

        if (sprite != null && sprite.texture != null)
            OffbeatAttackSkin.AssignMaterial(
                sr, sprite.texture, "piano_" + sprite.texture.GetHashCode());
    }

    // Every Piano tile that is still in play, so a tile can tell whether it
    // is the lowest one (the one that has to be hit first).
    private class PianoTileState
    {
        public GameObject tile;
        public bool resolved;       // hit, or missed: no longer in the way
        public float x;
        public float halfW;
        public Sprite sprite;
    }

    private int lastPianoHitFrame = -1;

    // Is the player's pixel on this tile (anywhere on it, inside the board)?
    private bool PlayerOnPianoTile(PianoTileState t)
    {
        if (player == null || t.tile == null)
            return false;

        const float pad = 0.1f;
        float y = t.tile.transform.position.y;
        float tb = y + t.sprite.bounds.min.y;
        float tt = y + t.sprite.bounds.max.y;

        return Mathf.Abs(player.position.x - t.x) <= t.halfW + pad &&
               player.position.y >= Mathf.Max(tb, pianoBoard.Min.y) - pad &&
               player.position.y <= Mathf.Min(tt, pianoBoard.Max.y) + pad;
    }

    // The lowest tile that hasn't been hit or missed yet.
    private PianoTileState LowestPianoTile()
    {
        PianoTileState best = null;

        for (int i = pianoStates.Count - 1; i >= 0; i--)
        {
            PianoTileState o = pianoStates[i];

            if (o.tile == null)
            {
                pianoStates.RemoveAt(i);
                continue;
            }

            if (o.resolved)
                continue;

            if (best == null ||
                o.tile.transform.position.y < best.tile.transform.position.y - 0.01f)
                best = o;
        }

        return best;
    }

    private readonly List<PianoTileState> pianoStates =
        new List<PianoTileState>();

    // A strike for the Piano board: breaks the combo and costs a life.
    private void PianoStrike(Vector2 at)
    {
        if (combo != null)
            combo.Miss();

        OffbeatScore.BreakStreak();
        OffbeatScore.Judge(OffbeatGrade.Miss, at);

        PlayerHealth health = GetPlayerHealth();

        if (health != null)
            health.TakeDamage(1);
    }

    // Like the real Piano Tiles: with your pixel on a tile, press Space to tap
    // it, anywhere on its way down. You must tap the LOWEST tile that hasn't
    // been hit yet; tapping any other tile is a strike, and so is letting a
    // tile reach the bottom untapped. The grade depends on how near the
    // middle of the tile you were. A long tile has to be kept pressed (Space
    // held, pixel on the tile) until its tail has slid past your pixel.
    private IEnumerator RunPianoTile(
        GameObject tile, SpriteRenderer sr, int column, float duration,
        int extraRows)
    {
        float x = pianoBoard.ColumnCentreX(column);
        float rowH = pianoBoard.RowHeight;
        float bottom = pianoBoard.Min.y;
        float top = pianoBoard.Max.y;

        // Starts just above the board; its lower edge reaches the bottom of
        // the board exactly when Duration is over.
        float startY = top + rowH * 0.5f;
        float endY = bottom + rowH * 0.5f;
        float speed = (startY - endY) / Mathf.Max(0.05f, duration);

        int rows = 1 + Mathf.Max(0, extraRows);

        if (rows > 1)
            PianoSprite(sr, pianoBoard.LongTileSprite(rows));

        Sprite spr = sr.sprite;
        float halfW = spr.bounds.size.x * 0.5f;
        float cellHalfH = (pianoBoard.TileWorldSize.y - 2f / 24f) * 0.5f;

        // A long tile keeps sliding until its tail has passed the bottom.
        float totalTime = duration + (rows - 1) * rowH / speed;

        PianoTileState st = new PianoTileState();
        st.tile = tile;
        st.x = x;
        st.halfW = halfW;
        st.sprite = spr;
        pianoStates.Add(st);

        bool hit = false;
        bool struck = false;
        bool broken = false;
        bool missedLong = false;
        float litTop = 0f;
        float heldFor = 0f;
        GameObject fillEdge = null;
        GameObject fill = null;
        float elapsed = 0f;
        float y = startY;

        while (tile != null && elapsed < totalTime)
        {
            elapsed += Time.deltaTime;
            y = startY - speed * elapsed;
            tile.transform.position = new Vector3(x, y, 0f);

            float tb = y + spr.bounds.min.y;
            float tt = y + spr.bounds.max.y;

            bool touching = PlayerOnPianoTile(st);
            bool tapped = Input.GetKeyDown(KeyCode.Space);

            if (!hit)
            {
                if (!missedLong && touching && tapped &&
                    lastPianoHitFrame != Time.frameCount)
                {
                    PianoTileState lowest = LowestPianoTile();

                    if (lowest == st)
                    {
                        hit = true;
                        st.resolved = true;     // no longer in the way
                        lastPianoHitFrame = Time.frameCount;
                        litTop = player.position.y;

                        // Graded by how near the middle of the tile you were
                        // (a long tile: how near the middle of its width).
                        float nx = Mathf.Abs(player.position.x - x) / halfW;
                        float ny = rows == 1
                            ? Mathf.Abs(player.position.y - y) / cellHalfH
                            : 0f;

                        OffbeatScore.Judge(
                            OffbeatScore.GradeFromDistance(Mathf.Max(nx, ny)),
                            new Vector2(x, player.position.y));

                        if (rows == 1)
                            break;

                        // The held part of the tile lights up yellow, growing
                        // from the spot you tapped up to your pixel as the
                        // tile slides under it.
                        fill = new GameObject("Hold Fill");
                        fill.transform.SetParent(tile.transform, false);
                        SpriteRenderer fsr = fill.AddComponent<SpriteRenderer>();
                        PianoSprite(fsr, HoldFillSprite());
                        fsr.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
                        fsr.sortingOrder = sr.sortingOrder + 1;
                        fsr.enabled = false;

                        // A brighter 2 pixel band on the top edge.
                        fillEdge = new GameObject("Hold Fill Edge");
                        fillEdge.transform.SetParent(tile.transform, false);
                        SpriteRenderer esr = fillEdge.AddComponent<SpriteRenderer>();
                        PianoSprite(esr, HoldFillSprite());
                        esr.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
                        esr.sortingOrder = sr.sortingOrder + 2;
                        esr.enabled = false;
                    }
                    else if (!struck && !PlayerOnPianoTile(lowest))
                    {
                        // Tapped a tile that isn't the lowest one.
                        struck = true;
                        PianoStrike(new Vector2(x, player.position.y));
                    }
                }

                // Reached the bottom without being tapped.
                if (!hit && y <= endY)
                {
                    if (rows == 1)
                        break;

                    if (!missedLong)
                    {
                        // A long tile carries on sliding off, tinted red.
                        missedLong = true;
                        st.resolved = true;
                        sr.color = new Color(1f, 0.35f, 0.35f, 1f);
                        PianoStrike(new Vector2(x, endY));
                    }
                }
            }
            else if (!broken)
            {
                // The tile slides down under your pixel, like a finger on the
                // real thing: once its tail has gone past you, you're done.
                if (player != null && player.position.y > tt)
                    break;

                if (!touching || !Input.GetKey(KeyCode.Space))
                {
                    // Let go of a long tile too early.
                    broken = true;
                    sr.color = new Color(0.55f, 0.55f, 0.6f, 1f);
                    PianoStrike(new Vector2(x, endY));

                    // The yellow fades where it is, on the tile, so put it
                    // back to the tile's real lower end first (it was held
                    // inside the board while you were holding).
                    if (fill != null && fillEdge != null)
                        PlaceHoldFill(fill, fillEdge, x, spr.bounds.size.x,
                                      tb, litTop, Mathf.Clamp01(heldFor / 0.08f));

                    if (fill != null)
                        StartCoroutine(FadeOutAndDestroy(fill, 0.12f));

                    if (fillEdge != null)
                        StartCoroutine(FadeOutAndDestroy(fillEdge, 0.12f));

                    fill = null;
                    fillEdge = null;
                }
                else if (fill != null)
                {
                    // The tile is lit from its bottom up to your pixel (the part
                    // that has already slid under it). The top edge is your
                    // pixel, eased so it doesn't jitter; the yellow fades in
                    // over a moment, so tapping never pops a block in.
                    heldFor += Time.deltaTime;
                    float target = Mathf.Min(player.position.y, tt);
                    litTop = Mathf.Lerp(litTop, target,
                                        1f - Mathf.Exp(-25f * Time.deltaTime));
                    litTop = Mathf.Min(litTop, tt);

                    // Only the part inside the board is lit (the tile's
                    // lower end is below the board once it has slid past).
                    PlaceHoldFill(fill, fillEdge, x, spr.bounds.size.x,
                                  Mathf.Max(tb, bottom), litTop,
                                  Mathf.Clamp01(heldFor / 0.08f));
                }
            }

            yield return null;
        }

        if (tile == null)
            yield break;

        st.resolved = true;

        bool heldAll = rows > 1 && hit && !broken;

        if (!heldAll)
        {
            if (fill != null)
                Destroy(fill);

            if (fillEdge != null)
                Destroy(fillEdge);
        }
        else if (fill != null && fillEdge != null)
        {
            // Held all the way: the whole tile is lit when it finishes.
            PlaceHoldFill(fill, fillEdge, x, spr.bounds.size.x,
                          Mathf.Max(y + spr.bounds.min.y, bottom),
                          y + spr.bounds.max.y, 1f);
        }

        if (rows > 1)
        {
            // A long tile finishes where it is (no jumping to the bottom).
            bool held = heldAll;

            if (held)
            {
                // Held all the way: a bonus hit.
                OffbeatScore.Judge(OffbeatGrade.Excellent,
                                   new Vector2(x, endY));
            }

            float py = player != null ? player.position.y : endY;
            yield return StartCoroutine(
                PianoLongFinish(tile, sr, held, x, py, fill, fillEdge));
        }
        else
        {
            float effectY = hit ? y : endY;
            tile.transform.position = new Vector3(x, effectY, 0f);
            yield return StartCoroutine(
                PianoLanded(tile, sr, hit, x, effectY));
        }

        if (tile != null)
            Destroy(tile);

        activeAttacks.Remove(tile);
    }

    // The end of a long tile: if you held it all the way it bursts where you
    // were holding it, with the same beam as any other hit; either way it
    // fades out where it is (the yellow lit part fades with it, so a tile you
    // held doesn't flick back to black).
    private IEnumerator PianoLongFinish(
        GameObject tile, SpriteRenderer sr, bool good, float x, float y,
        GameObject fill, GameObject fillEdge)
    {
        if (good)
        {
            StartCoroutine(PianoBeam(x, true));
            SpawnPianoShards(new Vector3(x, y, 0f), true);
        }

        SpriteRenderer fsr = fill != null ? fill.GetComponent<SpriteRenderer>() : null;
        SpriteRenderer esr = fillEdge != null ? fillEdge.GetComponent<SpriteRenderer>() : null;

        Color c = sr.color;
        Color fc = fsr != null ? fsr.color : Color.white;
        Color ec = esr != null ? esr.color : Color.white;
        float t = 0f;
        const float fade = 0.15f;

        while (t < fade && tile != null)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(1f - t / fade);

            sr.color = new Color(c.r, c.g, c.b, k);

            if (fsr != null)
                fsr.color = new Color(fc.r, fc.g, fc.b, fc.a * k);

            if (esr != null)
                esr.color = new Color(ec.r, ec.g, ec.b, ec.a * k);

            yield return null;
        }
    }

    // Lights the part of a long tile between two heights, over its whole
    // width: the yellow fill with a brighter 2 pixel line along its top.
    // `ramp` (0 to 1) fades it in.
    private void PlaceHoldFill(GameObject fill, GameObject edge, float x,
                               float width, float bottom, float top, float ramp)
    {
        float h = Mathf.Max(0f, top - bottom);
        bool show = h > 0.02f;

        SpriteRenderer fr = fill.GetComponent<SpriteRenderer>();
        SpriteRenderer er = edge.GetComponent<SpriteRenderer>();
        fr.enabled = show;
        er.enabled = show;

        fr.color = new Color(230f / 255f, 239f / 255f, 0f, 0.85f * ramp);
        er.color = new Color(1f, 1f, 0.55f, ramp);

        fill.transform.position = new Vector3(x, bottom, 0f);
        fill.transform.localScale = new Vector3(width, h, 1f);

        float edgeH = Mathf.Min(h, 2f / 24f);
        edge.transform.position = new Vector3(x, bottom + h - edgeH, 0f);
        edge.transform.localScale = new Vector3(width, edgeH, 1f);
    }

    private IEnumerator FadeOutAndDestroy(GameObject g, float seconds)
    {
        SpriteRenderer r = g != null ? g.GetComponent<SpriteRenderer>() : null;

        if (r != null)
        {
            Color c = r.color;
            float t = 0f;

            while (t < seconds && g != null)
            {
                t += Time.deltaTime;
                r.color = new Color(c.r, c.g, c.b, c.a * Mathf.Clamp01(1f - t / seconds));
                yield return null;
            }
        }

        if (g != null)
            Destroy(g);
    }

    // What a tile does when it lands. It stays where it landed: a white
    // flash, a beam of light up its column, then it breaks into pixel shards
    // (they fly up when you hit it, and fall red when you missed).
    private IEnumerator PianoLanded(
        GameObject tile, SpriteRenderer sr, bool on, float x, float y)
    {
        StartCoroutine(PianoBeam(x, on));

        PianoSprite(sr, pianoBoard.TileSprite(OffbeatPianoBoard.TileLook.Flash));
        yield return new WaitForSeconds(0.05f);

        if (tile == null)
            yield break;

        PianoSprite(sr, pianoBoard.TileSprite(on
            ? OffbeatPianoBoard.TileLook.Landed
            : OffbeatPianoBoard.TileLook.Missed));

        // A hit is held for a blink, a miss shakes for longer.
        float hold = on ? 0.07f : 0.22f;
        float t = 0f;

        while (t < hold && tile != null)
        {
            t += Time.deltaTime;

            float shake = on ? 0f : Mathf.Sin(t * 90f) * 0.06f;
            tile.transform.position = new Vector3(x + shake, y, 0f);

            yield return null;
        }

        if (tile == null)
            yield break;

        SpawnPianoShards(new Vector3(x, y, 0f), on);
        sr.enabled = false;
    }

    // A column of bright pink (or red) light that shoots up from the bottom
    // and fades.
    private IEnumerator PianoBeam(float x, bool on)
    {
        GameObject g = new GameObject("Piano Beam");
        g.transform.position = new Vector3(x, pianoBoard.Min.y, 0f);

        // The beam sprite is 1/BeamBands unit wide and 1 unit tall; it
        // reaches nearly the whole height of the board.
        float fullHeight = (pianoBoard.Max.y - pianoBoard.Min.y) * 0.95f;
        float widthScale = pianoBoard.ColumnWidth * OffbeatPianoBoard.BeamBands;

        g.transform.localScale = new Vector3(widthScale, 0.1f, 1f);

        SpriteRenderer sr = g.AddComponent<SpriteRenderer>();
        PianoSprite(sr, pianoBoard.BeamSprite());
        sr.sortingOrder = -18;

        Color colour = on
            ? new Color(1f, 0.1f, 0.72f)       // bright pink
            : new Color(1f, 0.25f, 0.25f);

        float t = 0f;
        const float shoot = 0.1f;               // time to reach full height
        const float seconds = 0.45f;

        while (t < seconds)
        {
            t += Time.deltaTime;

            // Shoots up fast, then holds its height while it fades.
            float up = Mathf.Clamp01(t / shoot);
            up = 1f - (1f - up) * (1f - up);

            float fade = Mathf.Clamp01((t - 0.08f) / (seconds - 0.08f));

            g.transform.localScale = new Vector3(
                widthScale, Mathf.Max(0.1f, fullHeight * up), 1f);

            sr.color = new Color(colour.r, colour.g, colour.b, 1f - fade);

            yield return null;
        }

        Destroy(g);
    }

    // The landing burst: pixel stars and dots that fly out from the tile,
    // twinkle between pink and white, and shrink in steps. A hit bursts
    // upward in pink and white; a miss drops in red.
    private void SpawnPianoShards(Vector3 centre, bool on)
    {
        // Stars only (no square dots).
        int stars = on ? 12 : 6;
        int dots = 0;
        int n = stars + dots;

        Transform[] ts = new Transform[n];
        SpriteRenderer[] srs = new SpriteRenderer[n];
        Vector2[] vel = new Vector2[n];
        bool[] isDot = new bool[n];

        Vector2 size = pianoBoard.TileWorldSize;

        for (int i = 0; i < n; i++)
        {
            bool dot = i >= stars;
            isDot[i] = dot;

            GameObject g = new GameObject("Piano Spark");

            // Start somewhere inside the tile.
            g.transform.position = centre + new Vector3(
                Random.Range(-0.4f, 0.4f) * size.x,
                Random.Range(-0.4f, 0.4f) * size.y, 0f);

            SpriteRenderer sr = g.AddComponent<SpriteRenderer>();
            sr.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
            sr.sortingOrder = -3;

            // Mostly upward for a hit, spread out sideways.
            float angle = on
                ? Random.Range(20f, 160f) * Mathf.Deg2Rad
                : Random.Range(180f, 360f) * Mathf.Deg2Rad;

            float speed = Random.Range(4.5f, 9f);

            ts[i] = g.transform;
            srs[i] = sr;
            vel[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * speed;
            PianoSprite(srs[i], pianoBoard.Spark(
                dot ? 3 : 7,
                on ? OffbeatPianoBoard.SparkColour.Pink
                   : OffbeatPianoBoard.SparkColour.Red,
                dot));
        }

        StartCoroutine(PianoSparks(ts, srs, vel, isDot, on));
    }

    private IEnumerator PianoSparks(
        Transform[] ts, SpriteRenderer[] srs, Vector2[] vel,
        bool[] isDot, bool on)
    {
        const float life = 0.5f;

        // The twinkle colours: a hit flickers pink and white, a miss red
        // and dark red.
        OffbeatPianoBoard.SparkColour a = on
            ? OffbeatPianoBoard.SparkColour.Pink
            : OffbeatPianoBoard.SparkColour.Red;
        OffbeatPianoBoard.SparkColour b = on
            ? OffbeatPianoBoard.SparkColour.White
            : OffbeatPianoBoard.SparkColour.Ember;

        float t = 0f;

        while (t < life)
        {
            float dt = Time.deltaTime;
            t += dt;

            float k = t / life;
            bool flick = Mathf.FloorToInt(t / 0.06f) % 2 == 0;
            OffbeatPianoBoard.SparkColour colour = flick ? a : b;

            // Stars shrink 7 -> 5 -> 3 pixels; dots vanish near the end.
            int starSize = k < 0.5f ? 7 : (k < 0.8f ? 5 : 3);

            for (int i = 0; i < ts.Length; i++)
            {
                if (ts[i] == null)
                    continue;

                // Slow down as they go; a miss also falls.
                vel[i] *= Mathf.Max(0f, 1f - 1.8f * dt);

                if (!on)
                    vel[i].y -= 14f * dt;

                Vector3 p = ts[i].position +
                    new Vector3(vel[i].x * dt, vel[i].y * dt, 0f);

                // Snap to the pixel grid so they move like pixel art.
                p.x = Mathf.Round(p.x * 24f) / 24f;
                p.y = Mathf.Round(p.y * 24f) / 24f;
                ts[i].position = p;

                if (isDot[i])
                {
                    srs[i].enabled = k < 0.75f;
                    PianoSprite(srs[i], pianoBoard.Spark(3, colour, true));
                }
                else
                {
                    PianoSprite(srs[i], pianoBoard.Spark(starSize, colour, false));
                }
            }

            yield return null;
        }

        for (int i = 0; i < ts.Length; i++)
            if (ts[i] != null)
                Destroy(ts[i].gameObject);
    }

    // Osu sliders run themselves (see OffbeatSlider).
    private void SpawnSlider(OffbeatAttack settings, float lateSeconds)
    {
        OffbeatAttack captured = settings;

        OffbeatSlider slider = OffbeatSlider.Create(
            settings, lateSeconds, player, GetPlayerHealth(),
            !settings.visibleOutsideArena,
            delegate ()
            {
                // Landing the first circle of a red or blue slider gives
                // the player that colour, like a normal circle.
                if (stage != null && stage.playerColours)
                {
                    PlayerPaint paint = PaintOf(captured.color);

                    if (paint != PlayerPaint.Purple)
                    {
                        PlayerColour colour = GetPlayerColour();

                        if (colour != null)
                            colour.Absorb(paint, captured.colourSeconds);
                    }
                }
            });

        activeAttacks.Add(slider.gameObject);
    }

    private void SpawnAttack(OffbeatAttack settings, float lateSeconds)
    {
        if (settings.attackType == OffbeatAttackType.GdObstacle)
        {
            if (gd != null && gd.IsActive)
                gd.Spawn(settings, Mathf.Max(0f, lateSeconds));
            else if (!gdWarned)
            {
                gdWarned = true;
                Debug.LogWarning(
                    "Offbeat: a Geometry Dash obstacle was spawned but " +
                    "Geometry Dash isn't on. Tick Geometry Dash on an arena change.");
            }

            return;
        }

        if (settings.attackType == OffbeatAttackType.PianoTile)
        {
            SpawnPianoTile(settings);
            return;
        }

        if (settings.attackType == OffbeatAttackType.Slider)
        {
            SpawnSlider(settings, Mathf.Max(0f, lateSeconds));
            return;
        }

        GameObject prefab = GetPrefab(settings.attackType);

        if (prefab == null)
        {
            Debug.LogWarning(
                "Missing prefab for " + settings.attackType);
            return;
        }

        Vector2 startOffset =
            OffbeatPathUtility.GetStartOffset(settings);

        Vector3 spawnPosition = new Vector3(
            settings.position.x + startOffset.x,
            settings.position.y + startOffset.y,
            0);

        GameObject instance = Instantiate(
            prefab, spawnPosition, Quaternion.identity);

        // Size is the real world size, so the editor preview matches
        // the game exactly (the prefab's own scale is not multiplied in).
        instance.transform.localScale =
            new Vector3(settings.size.x, settings.size.y, 1);

        if (useSprites)
        {
            OffbeatAttackSkin.Apply(
                instance, settings, arrowHitboxSize, orbBodyAlpha);
        }

        SetAttackMask(instance, settings.visibleOutsideArena);

        if (useSprites)
            OffbeatAttackSkin.ApplySorting(instance);

        PrepareAttack(instance, settings);

        activeAttacks.Add(instance);

        if (settings.attackType == OffbeatAttackType.Arrow &&
            settings.ddrLaneNumber > 0)
            PrepareReceptors(settings);

        if (settings.attackType == OffbeatAttackType.Arrow &&
            settings.ddrLaneNumber > 0 && settings.ddrHoldLength > 0f)
        {
            // The old arrow script removes its arrow the moment the player
            // touches it (PrepareAttack only switches it off, but Unity still
            // sends it the touch). A hold arrow must stay (the hold carries
            // on and just turns grey), but the script still tells us about
            // the touch so the hit can be graded as a MISS.
            ArrowHazard touchRemoval = instance.GetComponent<ArrowHazard>();

            if (touchRemoval != null)
                touchRemoval.removeOnTouch = false;

            StartCoroutine(RunHoldTail(instance, settings));
        }

        StartCoroutine(RunAttack(instance, settings));
    }

    // ------------------------------------------------------------ DDR holds
    //
    // A hold (freeze) arrow. It is drawn from the hand-drawn pictures
    // held_up / held_down / held_left / held_right in Resources/Attacks (the
    // arrow on top, a lighter body, a lighter arrow as the tail) and works
    // like the freeze arrows in Dance Dance Revolution:
    //  * the arrow climbs its lane with the body trailing underneath it;
    //  * when the arrow reaches its grey arrow it stays there, on top of it
    //    (and the row of grey arrows stays on screen);
    //  * the body keeps scrolling up into the grey arrow (it is drawn under
    //    it and ends at its middle) and shrinks away;
    //  * when the tail end has gone in, the arrow goes and the whole hold
    //    gets one grade.
    // The body hurts wherever it touches, so the lane stays dangerous for the
    // whole hold.
    private const float HoldPixelsPerUnit = 24f;

    // A hold the player ran into: its body and arrows go grey.
    private static readonly Color HoldDroppedTint = new Color(0.5f, 0.5f, 0.55f, 1f);
    private const float HoldArrowPixels = 25f;      // a lane arrow picture is 25 x 25

    // How much bigger than its picture the arrow is drawn. The body and the
    // arrow that stays on the grey arrow use the same scale.
    private static void HoldScale(OffbeatAttack settings, out float sx, out float sy)
    {
        float natural = HoldArrowPixels / HoldPixelsPerUnit;
        sx = Mathf.Abs(settings.size.x) / natural;
        sy = Mathf.Abs(settings.size.y) / natural;

        // Sizes are written with 4 decimals: next to a whole number means
        // that whole number (pixel art is only crisp at a whole-number scale).
        if (Mathf.Abs(sx - Mathf.Round(sx)) < 0.02f && Mathf.Round(sx) >= 1f) sx = Mathf.Round(sx);
        if (Mathf.Abs(sy - Mathf.Round(sy)) < 0.02f && Mathf.Round(sy) >= 1f) sy = Mathf.Round(sy);

        if (sx < 0.01f) sx = 1f;
        if (sy < 0.01f) sy = 1f;
    }

    private IEnumerator RunHoldTail(GameObject head, OffbeatAttack settings)
    {
        OffbeatArrowFacing facing = HoldFacingFor(settings);

        float sx, sy;
        HoldScale(settings, out sx, out sy);

        HoldStrip strip = GetHoldStrip(facing, settings.ddrHoldLength / sy);

        if (strip == null)
            yield break;

        // The arrow's own path and clock, worked out the way RunAttack does,
        // so the strip is always exactly where the arrow is in the SAME frame
        // (reading the arrow's position instead would trail it by a frame,
        // depending on which of the two coroutines ran first), and it carries
        // on without a hiccup when the arrow stops on its grey arrow.
        List<Vector2> path = OffbeatPathUtility.BuildStraightPath(
            settings, arenaMin, arenaMax, 30f);
        float pathLength = GetPathLength(path);

        if (path.Count < 2 || pathLength < 0.1f)
            yield break;

        Vector3 origin = new Vector3(settings.position.x, settings.position.y, 0f);
        float delay = Mathf.Max(0f, settings.movementStartDelay);
        float travelTime = GetTravelTime(pathLength, settings.movementSpeed);
        int lane = settings.ddrLaneNumber - 1;

        GameObject bar = new GameObject("Hold Tail");
        bar.transform.localScale = new Vector3(sx, sy, 1f);

        SpriteRenderer sr = bar.AddComponent<SpriteRenderer>();

        BoxCollider2D box = bar.AddComponent<BoxCollider2D>();
        box.isTrigger = true;
        OffbeatAttackDamage barDamage = bar.AddComponent<OffbeatAttackDamage>();

        // The player running into the arrow or the body: the hold is a MISS.
        bool struck = false;
        barDamage.Touched = () => struck = true;

        ArrowHazard headHazard = head != null ? head.GetComponent<ArrowHazard>() : null;

        if (headHazard != null)
            headHazard.Touched += h => struck = true;

        Rigidbody2D body = bar.AddComponent<Rigidbody2D>();
        body.bodyType = RigidbodyType2D.Kinematic;

        SetAttackMask(bar, settings.visibleOutsideArena);
        sr.sortingOrder = -4;       // under the grey arrows (-3)
        OffbeatAttackSkin.AssignMaterial(
            sr, strip.tex, "holdstrip_" + strip.tex.GetHashCode());
        activeAttacks.Add(bar);

        float pixel = sy / HoldPixelsPerUnit;                         // one picture pixel, in world units
        float headHalf = HoldArrowPixels * 0.5f * pixel;              // top of the picture to the arrow's middle
        float bodyW = strip.w / HoldPixelsPerUnit * sx;

        // The arrow that stays on the grey arrow is drawn with exactly the
        // picture (and size) of the arrow that came up the lane.
        Sprite headSprite = OffbeatAttackSkin.ArrowSprite(facing);
        float headSx = sx;
        float headSy = sy;

        if (headSprite != null)
        {
            headSx = Mathf.Abs(settings.size.x) / headSprite.bounds.size.x;
            headSy = Mathf.Abs(settings.size.y) / headSprite.bounds.size.y;
        }

        float elapsed = 0f;
        float movementElapsed = 0f;
        Vector2 dir = PathDirectionAt(path, 0f, pathLength);
        Vector3 frontPoint = origin;
        GameObject pinned = null;                  // the arrow staying on the grey arrow
        float closestHoldGap = float.MaxValue;     // for the one grade at the end
        bool finished = false;                     // the whole hold went through
        bool touched = false;                      // the player was touching the hold
        bool broken = false;                       // the player ran into it: a MISS, then grey

        while (bar != null)
        {
            // The player ran into the arrow or its body: one MISS and the
            // sparks, and the hold turns grey and stops hurting (a dropped
            // freeze in DDR). It keeps sliding into the grey arrow, but no
            // grade and no flash come at the end.
            if (struck && !broken)
            {
                broken = true;
                touched = true;

                Vector2 at = player != null ? (Vector2)player.position : (Vector2)frontPoint;
                ArrowStruck(at, facing);

                box.enabled = false;

                if (head != null)
                {
                    foreach (Collider2D c in head.GetComponentsInChildren<Collider2D>())
                        c.enabled = false;

                    foreach (SpriteRenderer r in head.GetComponentsInChildren<SpriteRenderer>())
                        r.color = HoldDroppedTint;
                }
            }

            // Same arithmetic as RunAttack's clock.
            elapsed += Time.deltaTime;

            if (elapsed >= delay)
                movementElapsed += Time.deltaTime;

            float travelled = settings.movementSpeed * movementElapsed;
            bool arrived = movementElapsed >= travelTime || travelled >= pathLength;

            // The arrow went before it got there (everything was cleared).
            if (!arrived && head == null)
                break;

            float distance = Mathf.Min(travelled, pathLength);
            frontPoint = origin + (Vector3)GetPointAtDistance(path, distance);
            dir = PathDirectionAt(path, distance, pathLength);

            Vector3 top;
            int rows;

            if (!arrived)
            {
                // The whole picture, riding with the arrow.
                rows = strip.h;
                top = frontPoint + (Vector3)(dir * headHalf);
            }
            else
            {
                if (pinned == null)
                {
                    // The arrow is on its grey arrow: from now on it stays
                    // there (the real one is removed a moment later, and this
                    // one is exactly the same picture in the same place).
                    pinned = new GameObject("Hold Head");
                    pinned.transform.position = frontPoint;
                    SpriteRenderer psr = pinned.AddComponent<SpriteRenderer>();

                    if (headSprite != null)
                    {
                        pinned.transform.localScale = new Vector3(headSx, headSy, 1f);
                        OffbeatAttackSkin.UseSprite(psr, headSprite);
                    }
                    else
                    {
                        pinned.transform.localScale = new Vector3(sx, sy, 1f);
                        psr.sprite = strip.HeadIcon();
                        OffbeatAttackSkin.AssignMaterial(
                            psr, strip.tex, "holdstrip_" + strip.tex.GetHashCode());
                    }

                    SetAttackMask(pinned, settings.visibleOutsideArena);
                    psr.sortingOrder = -1;             // on top of the grey arrow
                    activeAttacks.Add(pinned);
                }

                if (broken)
                    pinned.GetComponent<SpriteRenderer>().color = HoldDroppedTint;

                // The body keeps scrolling up into the grey arrow, until the
                // tail end arrives. The picture slides smoothly; only the part
                // above the middle of the grey arrow (hidden under it anyway)
                // is cut off, in whole picture pixels.
                float moved = Mathf.Max(0f, travelled - pathLength);
                float aboveCentre = headHalf + moved;           // top of the picture, above the middle
                int cut = Mathf.Max(0, Mathf.CeilToInt(aboveCentre / pixel - 0.0001f));
                rows = strip.h - cut;

                if (rows <= 0)
                {
                    finished = true;
                    break;
                }

                top = frontPoint + (Vector3)(dir * (aboveCentre - cut * pixel));

                // Keep the row of grey arrows on screen for as long as the hold lasts.
                if (receptorRow != null)
                    receptorRow.KeepVisibleFor(0.4f);
            }

            // How near the player is to the body (for the grade at the end).
            if (player != null)
            {
                float bodyLen = rows * pixel;
                Vector2 rel = (Vector2)player.position - (Vector2)top;
                float along = Vector2.Dot(rel, -dir);                 // down the body
                float across = Mathf.Abs(rel.x * dir.y - rel.y * dir.x);
                float alongGap = along < 0f ? -along : Mathf.Max(0f, along - bodyLen);
                float acrossGap = Mathf.Max(0f, across - bodyW * 0.5f);

                closestHoldGap = Mathf.Min(closestHoldGap,
                    Mathf.Sqrt(alongGap * alongGap + acrossGap * acrossGap) - 0.15f);

                // Touching it (the body's hurt box is a little narrower than
                // its picture, and the arrow on its way up has its own):
                // the player takes the strike, and the hold gets no grade.
                float hitAcross = Mathf.Max(0f, across - bodyW * 0.425f);
                float bodyHit = Mathf.Sqrt(alongGap * alongGap + hitAcross * hitAcross) - 0.15f;

                if (bodyHit <= 0f)
                    touched = true;

                if (!arrived &&
                    Vector2.Distance(player.position, frontPoint) -
                    arrowHitboxSize * 0.5f - 0.15f <= 0f)
                    touched = true;
            }

            sr.sprite = strip.Crop(rows);
            sr.color = broken ? HoldDroppedTint : Color.white;
            bar.transform.position = top;
            bar.transform.rotation = Quaternion.Euler(
                0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f);

            float lenWorld = rows / HoldPixelsPerUnit;     // in the bar's own units
            float widthWorld = strip.w / HoldPixelsPerUnit;
            box.size = new Vector2(widthWorld * 0.85f, lenWorld);
            box.offset = new Vector2(0f, -lenWorld * 0.5f);

            yield return null;
        }

        // One grade and one flash, when the whole hold has gone into the grey
        // arrow. Not if everything was cleared before that, and not if the
        // player was touching it (an arrow that hurts you gets no grade).
        if (finished && !touched && !broken && closestHoldGap < float.MaxValue)
        {
            OffbeatGrade g;
            if (closestHoldGap <= ddrPerfectGap) g = OffbeatGrade.Perfect;
            else if (closestHoldGap <= ddrExcellentGap) g = OffbeatGrade.Excellent;
            else if (closestHoldGap <= ddrNiceGap) g = OffbeatGrade.Nice;
            else if (closestHoldGap <= ddrGoodGap) g = OffbeatGrade.Good;
            else g = OffbeatGrade.Bad;

            OffbeatScore.Judge(g, frontPoint);

            if (receptorRow != null && lane >= 0)
                receptorRow.Flash(lane);
        }

        activeAttacks.Remove(bar);

        if (bar != null)
            Destroy(bar);

        if (pinned != null)
        {
            activeAttacks.Remove(pinned);
            Destroy(pinned);
        }
    }

    // Which way a path is heading at a distance along it (at the very end:
    // the way its last stretch was heading).
    private Vector2 PathDirectionAt(List<Vector2> path, float distance, float length)
    {
        float d = Mathf.Min(distance, Mathf.Max(0f, length - 0.06f));
        Vector2 v = GetDirectionAtDistance(path, d);

        return v.sqrMagnitude > 0.0001f ? v : Vector2.up;
    }

    // Which way the arrow faces (DDR lane arrows: 1 left, 2 down, 3 up, 4 right).
    private static OffbeatArrowFacing HoldFacingFor(OffbeatAttack s)
    {
        if (s.arrowFacing != OffbeatArrowFacing.Auto)
            return s.arrowFacing;

        switch (s.ddrLaneNumber)
        {
            case 1: return OffbeatArrowFacing.Left;
            case 2: return OffbeatArrowFacing.Down;
            case 3: return OffbeatArrowFacing.Up;
            default: return OffbeatArrowFacing.Right;
        }
    }

    // Reads a picture that is not marked readable, by copying it through the
    // graphics card. Returns the pixels row by row from the TOP row down.
    private static Color32[] ReadScreenRows(Texture2D tex, out int w, out int h)
    {
        w = tex.width;
        h = tex.height;

        RenderTexture rt = RenderTexture.GetTemporary(
            w, h, 0, RenderTextureFormat.ARGB32);
        rt.filterMode = FilterMode.Point;
        Graphics.Blit(tex, rt);

        RenderTexture previous = RenderTexture.active;
        RenderTexture.active = rt;

        Texture2D copy = new Texture2D(w, h, TextureFormat.RGBA32, false);
        copy.ReadPixels(new Rect(0, 0, w, h), 0, 0);

        RenderTexture.active = previous;
        RenderTexture.ReleaseTemporary(rt);

        Color32[] bottomUp = copy.GetPixels32();
        Object.Destroy(copy);

        Color32[] rows = new Color32[w * h];

        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                rows[y * w + x] = bottomUp[(h - 1 - y) * w + x];

        return rows;
    }

    // One hold picture's pixels, read once (reading goes through the graphics
    // card, which is slow enough to be seen as a hiccup if done per arrow).
    private class HoldArt
    {
        public Color32[] rows;      // top row first
        public int w, h;
    }

    private readonly Dictionary<string, HoldArt> holdArt =
        new Dictionary<string, HoldArt>();

    private HoldArt GetHoldArt(string name)
    {
        HoldArt art;

        if (holdArt.TryGetValue(name, out art))
            return art;

        Sprite sprite = Resources.Load<Sprite>("Attacks/held_" + name);

        if (sprite == null)
        {
            Debug.LogWarning("Offbeat: Resources/Attacks/held_" + name +
                             " is missing, so there is no hold bar.");
            holdArt[name] = null;
            return null;
        }

        art = new HoldArt();
        art.rows = ReadScreenRows(sprite.texture, out art.w, out art.h);
        holdArt[name] = art;
        return art;
    }

    // One hold strip: the drawing with its repeating stretch repeated enough
    // times for the hold's length, as a texture. Crop(n) gives a sprite of
    // just the bottom n rows (the tail end), with its pivot at the top middle
    // of the full strip's picture so the strip can shrink into a point.
    private class HoldStrip
    {
        public Texture2D tex;
        public int w, h;
        public float pivotX;
        private readonly Dictionary<int, Sprite> crops = new Dictionary<int, Sprite>();
        private Sprite headIcon;

        // Just the arrow at the top of the picture (25 rows), centred on itself.
        public Sprite HeadIcon()
        {
            if (headIcon == null)
                headIcon = Sprite.Create(
                    tex, new Rect(0, h - 25, w, 25), new Vector2(pivotX / w, 0.5f),
                    HoldPixelsPerUnit, 0, SpriteMeshType.FullRect);

            return headIcon;
        }

        public void Warm()
        {
            for (int r = h; r >= 1; r--)
                Crop(r);
        }

        public Sprite Crop(int rows)
        {
            Sprite s;

            if (crops.TryGetValue(rows, out s) && s != null)
                return s;

            // Texture rows run bottom-up, so the bottom `rows` rows are y 0..rows.
            s = Sprite.Create(
                tex, new Rect(0, 0, w, rows), new Vector2(pivotX / w, 1f),
                HoldPixelsPerUnit, 0, SpriteMeshType.FullRect);
            crops[rows] = s;
            return s;
        }
    }

    private readonly Dictionary<string, HoldStrip> holdStrips =
        new Dictionary<string, HoldStrip>();

    // Where each drawing repeats. `first` is the first row of one clean cycle
    // of the pattern, `period` how many rows a cycle is, and `maxDrop` how many
    // cycles can be left out (for a hold shorter than the drawing) without
    // cutting into the arrow at the top or the tail arrow at the bottom.
    //
    // Up / Down: only one cycle (rows 25-29) is clean. Row 24 still has the
    // tip of the top arrow in it and the second cycle runs into the tail
    // arrow, so repeating those would put little nubs on the arrows in the
    // middle. These two can't be shorter than the drawing (about 1.9 units).
    // Left / Right: the whole stretch from row 24 to 54 repeats every 8 rows,
    // so any two cycles can be left out.
    private static void HoldSlice(OffbeatArrowFacing f,
                                  out string name, out int first,
                                  out int period, out int maxDrop)
    {
        switch (f)
        {
            case OffbeatArrowFacing.Up:
                name = "up"; first = 25; period = 5; maxDrop = 0; break;
            case OffbeatArrowFacing.Down:
                name = "down"; first = 25; period = 5; maxDrop = 0; break;
            case OffbeatArrowFacing.Left:
                name = "left"; first = 24; period = 8; maxDrop = 2; break;
            default:
                name = "right"; first = 24; period = 8; maxDrop = 2; break;
        }
    }

    // `lengthUnits` = from the arrow's centre to the tail end, in the arrow's
    // own (unscaled) units.
    private HoldStrip GetHoldStrip(OffbeatArrowFacing facing, float lengthUnits)
    {
        string name;
        int first, period, maxDrop;
        HoldSlice(facing, out name, out first, out period, out maxDrop);

        HoldArt art = GetHoldArt(name);

        if (art == null)
            return null;

        int w = art.w;
        int h0 = art.h;

        // The drawing's own length is h0; the wanted length is the arrow's
        // half height plus the hold length.
        float wantedRows = lengthUnits * HoldPixelsPerUnit + HoldArrowPixels * 0.5f;
        int extra = Mathf.RoundToInt((wantedRows - h0) / period);
        extra = Mathf.Clamp(extra, -maxDrop, 400);

        string key = name + "/" + extra;
        HoldStrip cached;

        if (holdStrips.TryGetValue(key, out cached))
            return cached;

        // Rows of the final picture, top first: the drawing up to the end of
        // its first clean cycle, `extra` more copies of that cycle (or some
        // cycles left out), then the rest of the drawing. With extra = 0 this
        // is exactly the drawing.
        List<int> order = new List<int>();

        for (int y = 0; y < first + period; y++)
            order.Add(y);

        if (extra >= 0)
        {
            for (int i = 0; i < extra; i++)
                for (int y = first; y < first + period; y++)
                    order.Add(y);

            for (int y = first + period; y < h0; y++)
                order.Add(y);
        }
        else
        {
            for (int y = first + period * (1 - extra); y < h0; y++)
                order.Add(y);
        }

        int h = order.Count;
        Color32[] px = new Color32[w * h];

        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                px[(h - 1 - y) * w + x] = art.rows[order[y] * w + x];

        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.SetPixels32(px);
        tex.Apply();

        HoldStrip strip = new HoldStrip();
        strip.tex = tex;
        strip.w = w;
        strip.h = h;
        strip.pivotX = HoldArrowPixels * 0.5f;     // the middle of the 25 pixel arrow picture
        holdStrips[key] = strip;
        return strip;
    }

    // Builds every hold strip a stage will need before it starts, so the first
    // hold doesn't hiccup while its picture is being read.
    private void PrepareHoldStrips(List<OffbeatAttack> attacks)
    {
        foreach (OffbeatAttack a in attacks)
        {
            if (a.attackType != OffbeatAttackType.Arrow ||
                a.ddrLaneNumber <= 0 || a.ddrHoldLength <= 0f)
                continue;

            float sx, sy;
            HoldScale(a, out sx, out sy);
            HoldStrip strip = GetHoldStrip(HoldFacingFor(a), a.ddrHoldLength / sy);

            // Every length the body will be cut to while it slides into its
            // grey arrow, made now rather than one new picture per frame.
            if (strip != null)
                strip.Warm();
        }
    }

    // DDR lane arrows: make sure the grey arrow row exists and stays on
    // screen until the arrow has reached it.
    private void PrepareReceptors(OffbeatAttack settings)
    {
        if (receptorRow == null)
        {
            receptorRow = OffbeatReceptorRow.Create(
                stage.ddrLanePitch, stage.ddrArrowSize, stage.ddrTopInset);

            if (receptorRow != null)
                receptorRow.Place(arenaMin, arenaMax);
        }

        if (receptorRow == null)
            return;

        float travel = 0f;

        if (settings.straightPath != null &&
            settings.straightPath.Count >= 2 &&
            settings.movementSpeed > 0f)
        {
            travel = Vector2.Distance(
                settings.straightPath[0],
                settings.straightPath[1]) / settings.movementSpeed;
        }

        receptorRow.KeepVisibleFor(travel + 1.2f);
    }

    // Hands control of the spawned attack to the stage player, so the
    // prefab's own scripts don't fight with the choreography editor.
    private void PrepareAttack(
        GameObject instance, OffbeatAttack settings)
    {
        // Directional blocks: use the safe side set in the editor,
        // and let a missed block hurt the player.
        DirectionalBlock block =
            instance.GetComponent<DirectionalBlock>();

        if (block != null)
        {
            block.safeSide = ToBlockSide(settings.safeSide);
            // Slightly shorter than the stage's own timer so a missed block
            // always costs a strike before the stage removes it.
            block.interactionDuration =
                Mathf.Max(0.1f, settings.duration - 0.1f);
            block.moves = false;
            block.playerHealth = GetPlayerHealth();
            block.anyDirection = settings.anyDirection;
            block.SetTilt(settings.blockAngle);

            // With colours on, the block can only be cut by a player of the
            // block's colour (the same red/blue the picture uses).
            if (stage != null && stage.playerColours)
            {
                block.requiredPaint =
                    (settings.color == OffbeatAttackColor.Blue ||
                     settings.color == OffbeatAttackColor.Green)
                        ? PlayerPaint.Blue
                        : PlayerPaint.Red;

                GetPlayerColour();   // make sure it exists and is counting
            }
        }

        // Arrows: the stage player moves them along the editor path,
        // and OffbeatAttackDamage on the prefab handles damage.
        ArrowHazard arrow = instance.GetComponent<ArrowHazard>();

        if (arrow != null)
            arrow.enabled = false;

        // Circles: the stage player checks whether the player is inside
        // when the circle ends, so the prefab's own timer is switched off.
        TimedCircleTarget circle =
            instance.GetComponent<TimedCircleTarget>();

        // Destroyed (not just disabled): Unity still sends trigger
        // callbacks to disabled scripts, which made circles vanish the
        // moment the player touched them.
        if (circle != null)
            Destroy(circle);
    }

    private BlockSide ToBlockSide(OffbeatBlockSide side)
    {
        switch (side)
        {
            case OffbeatBlockSide.Top:
                return BlockSide.Top;

            case OffbeatBlockSide.Bottom:
                return BlockSide.Bottom;

            case OffbeatBlockSide.Left:
                return BlockSide.Left;

            default:
                return BlockSide.Right;
        }
    }

    private PlayerHealth GetPlayerHealth()
    {
        if (player == null)
            return null;

        PlayerHealth health = player.GetComponent<PlayerHealth>();

        if (health == null)
            health = player.GetComponentInParent<PlayerHealth>();

        return health;
    }

    private GameObject GetPrefab(OffbeatAttackType type)
    {
        switch (type)
        {
            case OffbeatAttackType.DirectionalBlock:
                return blockPrefab;

            case OffbeatAttackType.Circle:
                return circlePrefab;

            case OffbeatAttackType.Arrow:
                return arrowPrefab;

            default:
                return null;
        }
    }

    private void SetAttackMask(
        GameObject attack, bool visibleOutsideArena)
    {
        SpriteRenderer[] renderers =
            attack.GetComponentsInChildren<SpriteRenderer>(true);

        foreach (SpriteRenderer renderer in renderers)
        {
            if (visibleOutsideArena)
            {
                renderer.maskInteraction =
                    SpriteMaskInteraction.None;
            }
            else
            {
                renderer.maskInteraction =
                    SpriteMaskInteraction.VisibleInsideMask;

                // Keep the arena border above the attack.
                renderer.sortingLayerID =
                    SortingLayer.NameToID("Default");

                renderer.sortingOrder = -1;
            }
        }
    }

    private IEnumerator RunAttack(
        GameObject instance, OffbeatAttack settings)
    {
        float elapsed = 0f;
        float movementElapsed = 0f;

        float delay = Mathf.Max(
            0, settings.movementStartDelay);

        Vector3 origin = new Vector3(
            settings.position.x,
            settings.position.y,
            0);

        List<Vector2> sampledPath = null;
        float pathLength = 0f;

        if (settings.movementType ==
            OffbeatMovementType.BezierSpline)
        {
            sampledPath = BuildSampledPath(settings.path);
            pathLength = GetPathLength(sampledPath);
        }
        else if (settings.movementType ==
                 OffbeatMovementType.Straight)
        {
            // Straight paths use their own list of points, and can
            // bounce off the arena walls.
            sampledPath = OffbeatPathUtility.BuildStraightPath(
                settings, arenaMin, arenaMax, 30f);
            pathLength = GetPathLength(sampledPath);
        }

        // Arrows that move finish at the end of their path.
        // Everything else finishes when its duration expires.
        bool endsAtPathEnd =
            settings.attackType == OffbeatAttackType.Arrow &&
            sampledPath != null;

        // Directional blocks end themselves at the end of their
        // duration (a miss hurts the player), so give them a little
        // extra time before the stage player removes them.
        float endTime = settings.duration;

        if (settings.attackType ==
            OffbeatAttackType.DirectionalBlock)
            endTime += 0.5f;

        // DDR lane arrows are graded by how close the player let them pass.
        float closestGap = float.MaxValue;
        bool gradeByGap = settings.attackType == OffbeatAttackType.Arrow &&
                          settings.ddrLaneNumber > 0;

        // A lane arrow the player runs into is a MISS (a hold arrow tells
        // RunHoldTail about it instead).
        bool struck = false;
        Vector3 lastPos = instance.transform.position;

        if (gradeByGap && settings.ddrHoldLength <= 0f)
        {
            ArrowHazard hazard = instance.GetComponent<ArrowHazard>();

            if (hazard != null)
                hazard.Touched += h => struck = true;
        }

        while (instance != null && !struck &&
               (endsAtPathEnd
                   ? movementElapsed < GetTravelTime(pathLength, settings.movementSpeed)
                   : elapsed < endTime))
        {
            float delta = Time.deltaTime;
            elapsed += delta;

            if (gradeByGap && player != null)
            {
                // Distance from the player's edge to the arrow's edge.
                float gap = Vector2.Distance(
                    player.position, instance.transform.position) -
                    arrowHitboxSize * 0.5f - 0.15f;

                closestGap = Mathf.Min(closestGap, gap);
            }

            bool inDelay = elapsed < delay;

            bool shouldRotate =
                (inDelay && settings.rotateDuringDelay) ||
                (!inDelay && settings.rotateDuringMovement);

            if (shouldRotate &&
                settings.rotationType ==
                OffbeatRotationType.ConstantSpin)
            {
                instance.transform.Rotate(
                    0, 0,
                    settings.rotationSpeed * delta);
            }

            if (!inDelay)
            {
                movementElapsed += delta;

                if (sampledPath != null &&
                    sampledPath.Count > 0 &&
                    (settings.movementType ==
                         OffbeatMovementType.BezierSpline ||
                     settings.movementType ==
                         OffbeatMovementType.Straight))
                {
                    float distance = Mathf.Min(
                        settings.movementSpeed * movementElapsed,
                        pathLength);

                    Vector2 offset = GetPointAtDistance(
                        sampledPath, distance);

                    instance.transform.position = origin +
                        new Vector3(offset.x, offset.y, 0);

                    if (settings.rotationType ==
                        OffbeatRotationType.FollowMovement)
                    {
                        Vector2 direction = GetDirectionAtDistance(
                            sampledPath, distance);

                        if (direction.sqrMagnitude > 0.001f)
                        {
                            float angle = Mathf.Atan2(
                                direction.y, direction.x) *
                                Mathf.Rad2Deg;

                            instance.transform.rotation =
                                Quaternion.Euler(0, 0, angle);
                        }
                    }
                }
            }

            lastPos = instance.transform.position;

            yield return null;
        }

        if (struck)
        {
            ArrowStruck(lastPos, HoldFacingFor(settings));

            if (instance != null)
                Destroy(instance);

            activeAttacks.Remove(instance);
            yield break;
        }

        bool circleCaught = false;

        if (instance != null &&
            settings.attackType == OffbeatAttackType.Circle &&
            player != null)
        {
            bool playerInside = Vector2.Distance(
                player.position,
                instance.transform.position) <=
                settings.circleRadius;

            circleCaught = playerInside;

            Vector2 orbPos = instance.transform.position;

            if (playerInside)
            {
                // Graded by how near the middle of the orb you are.
                float ratio = Vector2.Distance(player.position, orbPos) /
                              Mathf.Max(0.01f, settings.circleRadius);

                OffbeatScore.Judge(OffbeatScore.GradeFromDistance(ratio), orbPos);
            }

            if (!playerInside)
            {
                OffbeatScore.Judge(OffbeatGrade.Miss, orbPos);

                PlayerHealth health = GetPlayerHealth();

                if (health != null)
                    health.TakeDamage(circleFailureDamage);

                if (onCircleFailure != null)
                    onCircleFailure.Invoke();
            }
            else if (stage != null && stage.playerColours)
            {
                // Landing a red or blue circle turns the player that colour.
                PlayerPaint paint = PaintOf(settings.color);

                if (paint != PlayerPaint.Purple)
                {
                    PlayerColour colour = GetPlayerColour();

                    if (colour != null)
                        colour.Absorb(paint, settings.colourSeconds);
                }
            }
        }

        // A DDR lane arrow that made it to the end of its path: flash its
        // grey arrow, like a perfect hit.
        if (instance != null &&
            settings.attackType == OffbeatAttackType.Arrow &&
            settings.ddrLaneNumber > 0 &&
            receptorRow != null)
        {
            // A hold arrow neither flashes nor gets a grade when it arrives:
            // it stays on its grey arrow, and the flash and the one grade
            // come when the whole hold has gone through (RunHoldTail). (A
            // flash now would swell the grey arrow behind the staying arrow
            // and show as a ragged outline around it.)
            if (settings.ddrHoldLength <= 0f)
            {
                receptorRow.Flash(settings.ddrLaneNumber - 1);

                // The closer the arrow passed to the player, the better.
                OffbeatGrade arrowGrade;

                if (closestGap <= ddrPerfectGap) arrowGrade = OffbeatGrade.Perfect;
                else if (closestGap <= ddrExcellentGap) arrowGrade = OffbeatGrade.Excellent;
                else if (closestGap <= ddrNiceGap) arrowGrade = OffbeatGrade.Nice;
                else if (closestGap <= ddrGoodGap) arrowGrade = OffbeatGrade.Good;
                else arrowGrade = OffbeatGrade.Bad;

                OffbeatScore.Judge(arrowGrade, instance.transform.position);
            }
        }

        if (instance != null)
        {
            // Orbs pop (caught) or fizzle (missed) instead of just vanishing.
            OffbeatOrbShrink orb = instance.GetComponent<OffbeatOrbShrink>();

            if (orb != null && settings.attackType == OffbeatAttackType.Circle)
                orb.Pop(circleCaught);
            else
                Destroy(instance);
        }

        activeAttacks.Remove(instance);
    }

    // The colours of the four lane arrows.
    private static Color DdrColour(OffbeatArrowFacing f)
    {
        switch (f)
        {
            case OffbeatArrowFacing.Up: return new Color32(0xF7, 0x18, 0x18, 255);
            case OffbeatArrowFacing.Down: return new Color32(0x0B, 0x12, 0xFD, 255);
            case OffbeatArrowFacing.Left: return new Color32(0x59, 0xFD, 0x0B, 255);
            default: return new Color32(0xF6, 0xF9, 0x07, 255);
        }
    }

    // The player ran into a lane arrow: a MISS word, the combo breaks, and
    // the arrow bursts into pixel sparks (its own colour, white and red).
    private void ArrowStruck(Vector2 at, OffbeatArrowFacing facing)
    {
        OffbeatScore.BreakStreak();

        if (combo != null)
            combo.Miss();

        OffbeatScore.Judge(OffbeatGrade.Miss, at);
        ArrowHitBurst(at, DdrColour(facing));
    }

    private void ArrowHitBurst(Vector2 at, Color lane)
    {
        const int bits = 18;

        for (int i = 0; i < bits; i++)
        {
            float angle = (i + Random.value) / bits * Mathf.PI * 2f;
            float speed = Random.Range(2.5f, 7f);
            float pick = Random.value;

            Color c = pick < 0.5f ? lane
                    : (pick < 0.8f ? Color.white : new Color(1f, 0.2f, 0.2f));

            OffbeatSparkBit.Spawn(
                at,
                new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * speed,
                Random.Range(0.3f, 0.55f),
                c,
                Random.value < 0.5f ? 1f : 2f,
                2,
                true);
        }
    }

    // Red and blue circles give the player a colour. Green, yellow and
    // circles with no colour set give nothing.
    private static PlayerPaint PaintOf(OffbeatAttackColor c)
    {
        if (c == OffbeatAttackColor.Red) return PlayerPaint.Red;
        if (c == OffbeatAttackColor.Blue) return PlayerPaint.Blue;
        return PlayerPaint.Purple;
    }

    // The player's colour. Added the first time it's needed.
    private PlayerColour GetPlayerColour()
    {
        if (player == null)
            return null;

        PlayerColour colour = player.GetComponent<PlayerColour>();

        if (colour == null)
            colour = player.gameObject.AddComponent<PlayerColour>();

        return colour;
    }

    private float GetTravelTime(float length, float speed)
    {
        if (speed <= 0)
            return float.MaxValue;

        return length / speed;
    }

    private List<Vector2> BuildSampledPath(
        List<BezierPoint> points)
    {
        List<Vector2> samples = new List<Vector2>();

        if (points == null || points.Count == 0)
            return samples;

        if (points.Count == 1)
        {
            samples.Add(points[0].position);
            return samples;
        }

        const int samplesPerSegment = 40;

        for (int segment = 0;
             segment < points.Count - 1;
             segment++)
        {
            for (int i = 0; i < samplesPerSegment; i++)
            {
                float t = i / (float)samplesPerSegment;

                samples.Add(
                    EvaluateSegment(points, segment, t));
            }
        }

        samples.Add(points[points.Count - 1].position);

        return samples;
    }

    private Vector2 EvaluateSegment(
        List<BezierPoint> points,
        int segment,
        float t)
    {
        Vector2 p0 =
            points[Mathf.Max(0, segment - 1)].position;

        Vector2 p1 = points[segment].position;
        Vector2 p2 = points[segment + 1].position;

        Vector2 p3 =
            points[Mathf.Min(
                points.Count - 1, segment + 2)].position;

        float t2 = t * t;
        float t3 = t2 * t;

        return 0.5f * (
            2f * p1 +
            (-p0 + p2) * t +
            (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 +
            (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
    }

    private float GetPathLength(List<Vector2> path)
    {
        float length = 0f;

        for (int i = 1; i < path.Count; i++)
        {
            length += Vector2.Distance(
                path[i - 1], path[i]);
        }

        return length;
    }

    private Vector2 GetPointAtDistance(
        List<Vector2> path, float distance)
    {
        if (path == null || path.Count == 0)
            return Vector2.zero;

        float travelled = 0f;

        for (int i = 1; i < path.Count; i++)
        {
            float segmentLength = Vector2.Distance(
                path[i - 1], path[i]);

            if (travelled + segmentLength >= distance)
            {
                float t = segmentLength > 0
                    ? (distance - travelled) / segmentLength
                    : 0;

                return Vector2.Lerp(
                    path[i - 1], path[i], t);
            }

            travelled += segmentLength;
        }

        return path[path.Count - 1];
    }

    private Vector2 GetDirectionAtDistance(
        List<Vector2> path, float distance)
    {
        Vector2 a = GetPointAtDistance(path, distance);
        Vector2 b = GetPointAtDistance(
            path, distance + 0.05f);

        return (b - a).normalized;
    }
}