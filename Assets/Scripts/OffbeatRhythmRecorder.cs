using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;

// A hand-made rhythm maker. Press F8 while the game is playing: the screen goes black, the song starts, and you
// press SPACE on every beat that needs an attack (HOLD space for a held note). Esc (or the end of the song) saves
// your taps to a file in the project folder "RhythmRecordings", then the game restarts.
//
//   F8     open the recorder (in any scene, while playing)
//   SPACE  tap = a beat, hold = a held note (anything held for 0.25 s or more)
//   R      throw this take away and start the song again
//   Esc    save and leave
//
// Times are saved as "song seconds as HEARD": the position of the song minus the audio delay (the same delay the
// stage uses, from the sync check), so a tap at 12.5 means "the beat you heard at 12.5 s into the song".
public class OffbeatRhythmRecorder : MonoBehaviour
{
    public const string SongResource = "Music/OffbeatTheme";
    public const float HoldMinSeconds = 0.25f;
    public const float StopAtSeconds = 150f;      // the first phase is 2:20; a little extra is fine
    private const string LatencyKey = "Offbeat.AudioLatency";

    private struct Tap { public float t, d; }

    private bool open;
    private AudioSource source;
    private AudioClip clip;
    private double startDsp;
    private bool started;
    private double lastDsp, lastReal;
    private readonly List<Tap> taps = new List<Tap>();
    private bool down;
    private float downAt;
    private float flash;
    private float latency;
    private string status = "";
    private string savedPath = "";
    private float oldScale;
    private bool oldPause;
    private GUIStyle big, small;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (FindObjectOfType<OffbeatRhythmRecorder>() != null)
            return;

        GameObject go = new GameObject("Offbeat Rhythm Recorder");
        go.AddComponent<OffbeatRhythmRecorder>();
        DontDestroyOnLoad(go);
    }

    private void Update()
    {
        if (!open)
        {
            if (Input.GetKeyDown(KeyCode.F8))
                Open();
            return;
        }

        double now = RealNow();
        float pos = SongPosition(now);

        if (!started)
        {
            if (AudioSettings.dspTime >= startDsp)
                started = true;
        }

        if (started)
        {
            float heard = pos - latency;

            if (Input.GetKeyDown(KeyCode.Space) && !down)
            {
                down = true;
                downAt = heard;
                flash = 1f;
            }

            if (down && Input.GetKeyUp(KeyCode.Space))
            {
                down = false;
                float len = heard - downAt;
                taps.Add(new Tap { t = downAt, d = len >= HoldMinSeconds ? len : 0f });
            }

            if (pos >= StopAtSeconds || (clip != null && pos >= clip.length - 0.2f))
                Close(true);
        }

        if (Input.GetKeyDown(KeyCode.R))
            Restart();
        else if (Input.GetKeyDown(KeyCode.Escape))
            Close(true);

        flash = Mathf.Max(0f, flash - Time.unscaledDeltaTime * 6f);
    }

    private double RealNow()
    {
        return Time.realtimeSinceStartup;
    }

    // The audio clock only moves in buffer-sized steps, so between steps it is carried on by the real clock.
    private float SongPosition(double real)
    {
        double dsp = AudioSettings.dspTime;

        if (dsp != lastDsp)
        {
            lastDsp = dsp;
            lastReal = real;
        }

        double extra = System.Math.Min(real - lastReal, 0.05);
        return (float)(dsp + extra - startDsp);
    }

    private void Open()
    {
        clip = Resources.Load<AudioClip>(SongResource);

        if (clip == null)
        {
            Debug.LogWarning("Offbeat recorder: no song at Resources/" + SongResource);
            return;
        }

        oldScale = Time.timeScale;
        oldPause = AudioListener.pause;
        Time.timeScale = 0f;
        AudioListener.pause = true;          // everything else goes quiet; the recorder's own source ignores it
        Cursor.visible = true;

        latency = PlayerPrefs.HasKey(LatencyKey) ? PlayerPrefs.GetFloat(LatencyKey, 0.175f) : 0.175f;

        if (source == null)
        {
            source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = false;
            source.spatialBlend = 0f;
            source.ignoreListenerPause = true;
        }

        open = true;
        savedPath = "";
        Begin();
    }

    private void Begin()
    {
        if (clip.loadState != AudioDataLoadState.Loaded)
            clip.LoadAudioData();

        taps.Clear();
        down = false;
        started = false;
        lastDsp = 0;
        source.Stop();
        source.clip = clip;
        source.volume = 1f;
        startDsp = AudioSettings.dspTime + 1.5;     // a short count-in
        source.PlayScheduled(startDsp);
        status = "";
    }

    private void Restart()
    {
        Begin();
    }

    private void Close(bool save)
    {
        if (save && taps.Count > 0)
            Save();

        if (source != null)
            source.Stop();

        open = false;
        Time.timeScale = oldScale <= 0f ? 1f : oldScale;
        AudioListener.pause = oldPause;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    private void Save()
    {
        string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "RhythmRecordings"));
        Directory.CreateDirectory(dir);
        string name = "OffbeatTaps_" + System.DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".json";
        string path = Path.Combine(dir, name);

        CultureInfo c = CultureInfo.InvariantCulture;
        StringBuilder sb = new StringBuilder();
        sb.Append("{\n  \"song\": \"" + SongResource + "\",\n");
        sb.Append("  \"audioLatency\": " + latency.ToString("0.###", c) + ",\n");
        sb.Append("  \"note\": \"t = seconds into the song as HEARD (latency already removed); d = held seconds, 0 for a tap\",\n");
        sb.Append("  \"taps\": [\n");

        for (int i = 0; i < taps.Count; i++)
        {
            sb.Append("    {\"t\": " + taps[i].t.ToString("0.000", c) + ", \"d\": " + taps[i].d.ToString("0.000", c) + "}");
            sb.Append(i < taps.Count - 1 ? ",\n" : "\n");
        }

        sb.Append("  ]\n}\n");
        File.WriteAllText(path, sb.ToString());
        savedPath = path;
        Debug.Log("Offbeat recorder: saved " + taps.Count + " taps to " + path);
    }

    private void OnGUI()
    {
        if (!open)
            return;

        if (big == null)
        {
            big = new GUIStyle(GUI.skin.label);
            big.fontSize = 40;
            big.normal.textColor = Color.white;
            small = new GUIStyle(GUI.skin.label);
            small.fontSize = 20;
            small.normal.textColor = Color.white;
        }

        GUI.depth = -31000;
        float w = Screen.width, h = Screen.height;
        GUI.color = Color.black;
        GUI.DrawTexture(new Rect(0f, 0f, w, h), Texture2D.whiteTexture);

        // the big square lights up while space is down, and fades after a tap
        float side = Mathf.Min(w, h) * 0.35f;
        float a = down ? 1f : flash;
        GUI.color = new Color(0.83f, 0.04f, 0.86f, 0.12f + 0.88f * a);
        GUI.DrawTexture(new Rect((w - side) * 0.5f, h * 0.38f, side, side), Texture2D.whiteTexture);
        GUI.color = Color.white;

        float pos = started ? SongPosition(RealNow()) : 0f;
        float x = w * 0.5f - 450f;

        GUI.Label(new Rect(x, h * 0.04f, 900f, 56f), "RHYTHM MAKER   " + FormatTime(pos) + "   taps " + taps.Count, big);
        GUI.Label(new Rect(x, h * 0.04f + 62f, 900f, 30f),
                  started ? "SPACE on every beat that needs an attack (hold it for a held note)" : "get ready...", small);
        GUI.Label(new Rect(x, h * 0.04f + 94f, 900f, 30f), "R = start again     Esc = save and leave", small);

        if (!string.IsNullOrEmpty(savedPath))
            GUI.Label(new Rect(x, h - 40f, 900f, 30f), savedPath, small);
    }

    private static string FormatTime(float t)
    {
        if (t < 0f) t = 0f;
        int m = (int)(t / 60f);
        return m + ":" + (t - m * 60f).ToString("00.0", CultureInfo.InvariantCulture);
    }
}
