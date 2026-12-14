using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections;

public class TitleScreen : MonoBehaviour
{
    [Header("Testing")]
    [Tooltip("Tick this to skip the title screen and go straight into the " +
             "battle. Untick it to see the title screen again.")]
    public bool skipTitleScreen = false;

    [Header("Title Art")]
    [Tooltip("Leave empty to load Resources/OffbeatTitleSheet automatically.")]
    public Texture2D sheet;
    public int columns = 7;
    public int frameSize = 128;
    [Tooltip("How many frames of the sheet to play, before the dot appears.")]
    public int framesToPlay = 32;
    public float secondsPerFrame = 0.33f;
    [Tooltip("Frame size divided by 10, so the art is 10 units tall.")]
    public float pixelsPerUnit = 12.8f;

    [Header("Begin Button (canvas pixels, from the top-left)")]
    public int beginLeft = 39;
    public int beginTop = 73;
    public int beginWidth = 46;
    public int beginHeight = 15;
    public int clickPadding = 3;
    public bool allowKeyboardStart = true;

    [Header("The Dot (becomes the player)")]
    public Color dotColor =
        new Color(212f / 255f, 11f / 255f, 219f / 255f, 1f);
    public Vector2 dotPixelCenter = new Vector2(74f, 75f);
    public float dotSizePixels = 2f;
    [Tooltip("Where the dot slides to. The battle camera is raised 1.2 " +
             "units to leave room for dialogue, so the player starts " +
             "1.2 units below the middle of the screen.")]
    public Vector2 playerStartPosition = new Vector2(0f, -1.2f);
    [Tooltip("The player is 0.3 units wide in the game scene.")]
    public float playerWorldSize = 0.3f;
    public float travelTime = 1f;
    public float fadeTime = 0.5f;
    public float holdTime = 0.3f;

    [Header("Scene To Load")]
    public string sceneToLoad = "offbeat3.1";

    private Sprite[] frames;
    private SpriteRenderer titleRenderer;
    private SpriteRenderer dotRenderer;
    private Camera cam;
    private Rect clickArea;
    private float timer;
    private bool starting;

    private void Awake()
    {
        if (skipTitleScreen)
        {
            enabled = false;
            SceneManager.LoadScene(sceneToLoad);
            return;
        }

        if (sheet == null)
            sheet = Resources.Load<Texture2D>("OffbeatTitleSheet");

        if (sheet == null)
        {
            Debug.LogError(
                "TitleScreen: could not find the title sheet. " +
                "It should be at Assets/Resources/OffbeatTitleSheet.png");
            enabled = false;
            return;
        }

        sheet.filterMode = FilterMode.Point;

        cam = Camera.main;

        if (cam != null)
        {
            cam.orthographic = true;
            cam.orthographicSize = frameSize / pixelsPerUnit * 0.5f;
            cam.transform.position = new Vector3(0f, 0f, -10f);
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
        }
        else
        {
            Debug.LogWarning(
                "TitleScreen: no camera tagged MainCamera, " +
                "so clicking Begin will not work.");
        }

        BuildFrames();
        CreateTitle();
        CreateDot();
        CalculateClickArea();
    }

    private Vector2 PixelToWorld(float pixelX, float pixelY)
    {
        return new Vector2(
            (pixelX - frameSize * 0.5f) / pixelsPerUnit,
            (frameSize * 0.5f - pixelY) / pixelsPerUnit);
    }

    private void BuildFrames()
    {
        frames = new Sprite[framesToPlay];

        for (int i = 0; i < framesToPlay; i++)
        {
            int column = i % columns;
            int row = i / columns;

            // Piskel counts rows from the top, Unity from the bottom.
            float x = column * frameSize;
            float y = sheet.height - (row + 1) * frameSize;

            frames[i] = Sprite.Create(
                sheet,
                new Rect(x, y, frameSize, frameSize),
                new Vector2(0.5f, 0.5f),
                pixelsPerUnit,
                0,
                SpriteMeshType.FullRect);
        }
    }

    private void CreateTitle()
    {
        GameObject titleObject = new GameObject("Title");
        titleObject.transform.SetParent(transform, false);

        titleRenderer = titleObject.AddComponent<SpriteRenderer>();
        titleRenderer.sprite = frames[0];
        titleRenderer.sortingOrder = 0;
    }

    private void CreateDot()
    {
        Texture2D dotTexture = new Texture2D(1, 1);
        dotTexture.SetPixel(0, 0, Color.white);
        dotTexture.Apply();
        dotTexture.filterMode = FilterMode.Point;

        Sprite dotSprite = Sprite.Create(
            dotTexture,
            new Rect(0, 0, 1, 1),
            new Vector2(0.5f, 0.5f),
            1f);

        GameObject dotObject = new GameObject("Dot");
        dotObject.transform.SetParent(transform, false);

        Vector2 position =
            PixelToWorld(dotPixelCenter.x, dotPixelCenter.y);

        dotObject.transform.position =
            new Vector3(position.x, position.y, 0f);

        float size = dotSizePixels / pixelsPerUnit;
        dotObject.transform.localScale = new Vector3(size, size, 1f);

        dotRenderer = dotObject.AddComponent<SpriteRenderer>();
        dotRenderer.sprite = dotSprite;
        dotRenderer.color = dotColor;
        dotRenderer.sortingOrder = 1;
        dotRenderer.enabled = false;
    }

    private void CalculateClickArea()
    {
        float left = beginLeft - clickPadding;
        float top = beginTop - clickPadding;
        float right = beginLeft + beginWidth + clickPadding;
        float bottom = beginTop + beginHeight + clickPadding;

        Vector2 min = PixelToWorld(left, bottom);
        Vector2 max = PixelToWorld(right, top);

        clickArea = new Rect(min, max - min);
    }

    private void Update()
    {
        if (starting)
            return;

        timer += Time.deltaTime;

        float frameLength = Mathf.Max(0.0001f, secondsPerFrame);

        int frame = Mathf.Min(
            Mathf.FloorToInt(timer / frameLength),
            framesToPlay - 1);

        titleRenderer.sprite = frames[frame];

        bool introDone = timer >= framesToPlay * frameLength;

        if (!introDone)
            return;

        // The intro has finished: the dot appears and Begin works.
        dotRenderer.enabled = true;

        bool begin = false;

        if (Input.GetMouseButtonDown(0) && cam != null)
        {
            Vector2 world = cam.ScreenToWorldPoint(Input.mousePosition);
            begin = clickArea.Contains(world);
        }

        if (allowKeyboardStart &&
            (Input.GetKeyDown(KeyCode.Return) ||
             Input.GetKeyDown(KeyCode.KeypadEnter) ||
             Input.GetKeyDown(KeyCode.Space)))
        {
            begin = true;
        }

        if (begin)
            StartCoroutine(BeginRoutine());
    }

    private IEnumerator BeginRoutine()
    {
        if (!Application.CanStreamedLevelBeLoaded(sceneToLoad))
        {
            Debug.LogError(
                "TitleScreen: scene '" + sceneToLoad +
                "' is not in the Build Profiles scene list.");
            yield break;
        }

        starting = true;

        Transform dotTransform = dotRenderer.transform;

        Vector3 startPosition = dotTransform.position;

        Vector3 endPosition = new Vector3(
            playerStartPosition.x,
            playerStartPosition.y,
            0f);

        Vector3 startScale = dotTransform.localScale;

        Vector3 endScale = new Vector3(
            playerWorldSize,
            playerWorldSize,
            1f);

        float safeFade = Mathf.Max(0.0001f, fadeTime);
        float safeTravel = Mathf.Max(0.0001f, travelTime);
        float total = Mathf.Max(safeFade, safeTravel);
        float elapsed = 0f;

        while (elapsed < total)
        {
            elapsed += Time.deltaTime;

            Color color = titleRenderer.color;
            color.a = 1f - Mathf.Clamp01(elapsed / safeFade);
            titleRenderer.color = color;

            float move = Mathf.SmoothStep(
                0f, 1f, Mathf.Clamp01(elapsed / safeTravel));

            dotTransform.position =
                Vector3.Lerp(startPosition, endPosition, move);

            dotTransform.localScale =
                Vector3.Lerp(startScale, endScale, move);

            yield return null;
        }

        dotTransform.position = endPosition;
        dotTransform.localScale = endScale;

        yield return new WaitForSeconds(holdTime);

        SceneManager.LoadScene(sceneToLoad);
    }
}
