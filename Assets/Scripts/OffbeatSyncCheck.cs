using System.Collections.Generic;
using UnityEngine;

// A short test that runs the first time the game is played (and again after the backslash key has put the
// audio delay back to the default): a click and a flash of a square, once every 0.8 seconds.
//
// How long after the game clock reaches a moment of the music that moment is HEARD depends on the computer, the
// speakers and above all on wireless (Bluetooth) headphones, which add 0.1 - 0.3 s that a screen recording does
// not show. The player moves the flash with the arrow keys until it lands exactly on the click and presses Enter.
// The result is the same "audio delay" that OffbeatStagePlayer uses (the [ and ] keys still change it later).
public class OffbeatSyncCheck : MonoBehaviour
{
    // The same key OffbeatStagePlayer reads, so the number is remembered between plays.
    public const string LatencyKey = "Offbeat.AudioLatency";

    public const float MinLatency = -0.3f;
    public const float MaxLatency = 0.6f;

    public const float Period = 0.8f;          // seconds between two clicks
    public const float FlashSeconds = 0.14f;   // how long the square stays lit
    private const float ClickSeconds = 0.05f;

    public bool Finished { get; private set; }
    public bool Saved { get; private set; }
    public float Latency { get; private set; }

    private AudioSource source;
    private AudioClip click;
    private float startLatency;
    private double nextClick = -1.0;
    private readonly List<double> clicks = new List<double>();
    private GUIStyle titleStyle;
    private GUIStyle textStyle;

    public static OffbeatSyncCheck Create(float startLatency)
    {
        GameObject go = new GameObject("Offbeat Sync Check");
        OffbeatSyncCheck check = go.AddComponent<OffbeatSyncCheck>();
        check.Setup(Limit(startLatency));
        return check;
    }

    // (kept on a half-millisecond grid so that ten presses really add up to
    // 100 ms, whatever the delay started at)
    private static float Limit(float v)
    {
        return Mathf.Clamp(Mathf.Round(v * 2000f) / 2000f, MinLatency, MaxLatency);
    }

    private void Setup(float latency)
    {
        startLatency = latency;
        Latency = latency;

        // A short, sharp tick made on the spot (no audio file needed).
        const int rate = 44100;
        int n = (int)(rate * ClickSeconds);
        float[] data = new float[n];

        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            data[i] = Mathf.Sin(2f * Mathf.PI * 1800f * t) *
                      Mathf.Exp(-t * 90f) * 0.9f;
        }

        click = AudioClip.Create("Offbeat sync click", n, 1, rate, false);
        click.SetData(data, 0);

        source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = false;
        source.spatialBlend = 0f;
        source.volume = 1f;
        source.clip = click;
    }

    private void Update()
    {
        if (Finished)
            return;

        double now = AudioSettings.dspTime;

        if (nextClick < 0.0)
            nextClick = now + 0.6;

        // (after a long hitch, skip the clicks that are already in the past)
        while (nextClick < now + 0.1)
            nextClick += Period;

        // Always one click scheduled ahead (sample-exact on the audio clock,
        // the same clock the game's attacks are timed on). The one before has
        // finished playing by then, so the same AudioSource can take the next.
        if (nextClick - now < 0.35)
        {
            source.PlayScheduled(nextClick);
            clicks.Add(nextClick);
            nextClick += Period;
        }

        while (clicks.Count > 0 && now - clicks[0] > 1.2)
            clicks.RemoveAt(0);

        if (Input.GetKeyDown(KeyCode.RightArrow) ||
            Input.GetKeyDown(KeyCode.RightBracket))
            Latency = Limit(Latency + 0.01f);
        else if (Input.GetKeyDown(KeyCode.LeftArrow) ||
                 Input.GetKeyDown(KeyCode.LeftBracket))
            Latency = Limit(Latency - 0.01f);
        else if (Input.GetKeyDown(KeyCode.UpArrow))
            Latency = Limit(Latency + 0.05f);
        else if (Input.GetKeyDown(KeyCode.DownArrow))
            Latency = Limit(Latency - 0.05f);
        else if (Input.GetKeyDown(KeyCode.Return) ||
                 Input.GetKeyDown(KeyCode.KeypadEnter) ||
                 Input.GetKeyDown(KeyCode.Space))
            Finish(true);
        else if (Input.GetKeyDown(KeyCode.Escape))
            Finish(false);
    }

    private void Finish(bool save)
    {
        if (save)
        {
            PlayerPrefs.SetFloat(LatencyKey, Latency);
            PlayerPrefs.Save();
            Saved = true;
        }
        else
        {
            // skipped: the game keeps the delay it started with
            Latency = startLatency;
        }

        Finished = true;

        if (source != null)
            source.Stop();
    }

    // Is the square lit right now? It lights up Latency seconds after each click
    // was scheduled: exactly when the game would show an event of the music
    // that is heard at that click.
    public bool FlashIsOn()
    {
        double now = AudioSettings.dspTime;

        foreach (double c in clicks)
        {
            double since = now - (c + Latency);

            if (since >= 0.0 && since < FlashSeconds)
                return true;
        }

        return false;
    }

    private void OnGUI()
    {
        if (Finished)
            return;

        if (titleStyle == null)
        {
            titleStyle = new GUIStyle(GUI.skin.label);
            titleStyle.fontSize = 34;
            titleStyle.normal.textColor = Color.white;
            textStyle = new GUIStyle(GUI.skin.label);
            textStyle.fontSize = 20;
            textStyle.normal.textColor = Color.white;
        }

        GUI.depth = -30000;

        float w = Screen.width;
        float h = Screen.height;

        GUI.color = Color.black;
        GUI.DrawTexture(new Rect(0f, 0f, w, h), Texture2D.whiteTexture);

        float side = Mathf.Min(w, h) * 0.2f;
        GUI.color = FlashIsOn() ? Color.white : new Color(0.16f, 0.16f, 0.16f, 1f);
        GUI.DrawTexture(new Rect((w - side) * 0.5f, h - side - 24f, side, side),
                        Texture2D.whiteTexture);
        GUI.color = Color.white;

        float x = w * 0.5f - 450f;
        float y = h * 0.06f;

        GUI.Label(new Rect(x, y, 900f, 44f), "SYNC CHECK", titleStyle);
        y += 56f;
        GUI.Label(new Rect(x, y, 900f, 30f),
                  "A square flashes and a click plays, again and again.", textStyle);
        y += 40f;
        GUI.Label(new Rect(x, y, 900f, 30f),
                  "Make them happen at exactly the same moment:", textStyle);
        y += 36f;
        GUI.Label(new Rect(x, y, 900f, 30f),
                  "   square comes BEFORE the click   >   press RIGHT  ( or ] )", textStyle);
        y += 30f;
        GUI.Label(new Rect(x, y, 900f, 30f),
                  "   square comes AFTER the click    >   press LEFT   ( or [ )", textStyle);
        y += 30f;
        GUI.Label(new Rect(x, y, 900f, 30f),
                  "   UP / DOWN move it in big steps", textStyle);
        y += 40f;
        GUI.Label(new Rect(x, y, 900f, 30f),
                  "Delay " + Mathf.RoundToInt(Latency * 1000f) +
                  " ms        ENTER when they match,  ESC to skip", textStyle);
    }
}
