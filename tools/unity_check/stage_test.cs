using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;

// Runs the real stage clock (OffbeatStagePlayer.PlayStageRoutine) frame by frame against the stand-in
// Unity in stubs/ with a pretend audio system, and checks the things that went wrong in the recording:
//
//  * the song is fully loaded BEFORE it is scheduled (otherwise it starts late),
//  * if the song still starts late, the stage clock follows the song,
//  * the audio delay: the screen goes black (and each attack is timed) that much AFTER the song position,
//    and the arena sound is started that much EARLIER, so sound and picture meet,
//  * a blackout never lets the OLD arena show again before the new one is in place (no flash),
//  * the grey DDR arrows vanish with the old pattern and are there from the start of a DDR box,
//  * the player starts every new box in the middle,
//  * the song fades out at the end and the mouse pointer comes back.
//
// It is NOT Unity: it can't show what anything looks like, and the audio system is a model.

public static class StageSimMain
{
    static int failures = 0;
    static void Check(bool ok, string msg) { if (!ok) { failures++; Console.WriteLine("   FAIL: " + msg); } }

    static object GetF(object o, string n) { return o.GetType().GetField(n, BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance).GetValue(o); }
    static void SetF(object o, string n, object v) { o.GetType().GetField(n, BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance).SetValue(o, v); }
    static object Call(object o, string n, params object[] a) { return o.GetType().GetMethod(n, BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance).Invoke(o, a); }

    static AudioClip song, sfx;

    static void InstallResources()
    {
        song = new AudioClip { frequency = 44100, length = 238f, loadState = AudioDataLoadState.Unloaded };
        sfx = new AudioClip { frequency = 44100, length = 1f, loadState = AudioDataLoadState.Loaded };
        Resources.Loader = (path, type) =>
        {
            if (type == typeof(AudioClip))
                return path == "Music/Test" ? song : (path == "Sounds/ArenaChange" ? sfx : null);

            string f = Path.Combine(Environment.GetEnvironmentVariable("OFFBEAT_RES") ?? "/tmp/offbeat_check/res", path + ".raw");
            if (!File.Exists(f)) return null;
            var b = File.ReadAllBytes(f);
            int w = BitConverter.ToInt32(b, 0), h = BitConverter.ToInt32(b, 4);
            var tex = new Texture2D(w, h);
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int src = 8 + (y * w + x) * 4;
                    px[(h - 1 - y) * w + x] = new Color32(b[src], b[src + 1], b[src + 2], b[src + 3]);
                }
            tex.SetPixels32(px);
            if (type == typeof(Sprite))
            {
                var s = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 24f);
                s.name = Path.GetFileName(path);
                return s;
            }
            return tex;
        };
    }

    class Scenario
    {
        public string name;
        public double late = 0;                      // the song really starts this long after the planned time
        public int loadFrames = 0;                   // frames the song needs to load
        public double chunk = 1024.0 / 48000.0;      // how coarsely the audio clock ticks
        public int fps = 60;
        public float latency = 0.12f;
        public bool jitter = false;
        public bool beatList = false;                // the beats are given as a list of times, not as a steady pulse
    }

    class Frame
    {
        public int n;
        public double dspTrue, dspSeen;
        public bool black;
        public Vector2 aMin, aMax, player;
        public bool recExists, recActive;
        public float volume;
        public bool cursor;
        public int words;
        public float wordRight = -999f;      // right edge of the right-most grade word
        public float border;                 // how thick the top border of the box is
    }

    class Result
    {
        public List<Frame> frames = new List<Frame>();
        public OffbeatStagePlayer sp;
        public OffbeatStage stage;
        public AudioSource music;
        public double dsp0 = 1000.0;
        public double actualStart;                   // when the song really began on the audio clock
        public double plannedStart = -1;
        public List<double> sfxLog;
        public List<string> lateWarnings = new List<string>();
        public AudioDataLoadState loadStateWhenScheduled;
        public bool stopped;
    }

    static OffbeatAttack Ddr(float start, int lane)
    {
        var a = new OffbeatAttack();
        a.attackName = "ddr";
        a.attackType = OffbeatAttackType.Arrow;
        a.ddrLaneNumber = lane;
        a.startTime = start;
        a.duration = 1f;
        a.movementSpeed = 8f;
        a.straightPath = new List<Vector2> { new Vector2(0, -4), new Vector2(0, 3) };
        return a;
    }

    static OffbeatArenaChange Change(float t, float cx, float cy, float w, float h)
    {
        var c = new OffbeatArenaChange();
        c.time = t; c.blackout = true; c.center = new Vector2(cx, cy); c.size = new Vector2(w, h);
        return c;
    }

    static Result Run(Scenario sc)
    {
        // a clean slate
        Scheduler.list.Clear();
        AudioSource.oneShotLog.Clear();
        UnityEngine.Debug.warnings.Clear();
        Time.time = 0f; Time.unscaledTime = 0f; Time.frameCount = 0; Time.timeScale = 1f;
        Cursor.visible = true;
        song.loadState = AudioDataLoadState.Unloaded;

        var r = new Result();
        AudioSettings.dspTime = r.dsp0;

        // the four white border lines of the box, as the real scene has them under "BattleArena"
        foreach (var old in GameObject.all.ToArray()) if (old != null && old.name == "BattleArena") UnityEngine.Object.Destroy(old);
        UnityEngine.Object.FlushDestroyed();
        var arenaGo = new GameObject("BattleArena");
        var borders = new List<Transform>();
        foreach (var pos in new[] { new Vector3(0, 3.5f, 0), new Vector3(0, -3.5f, 0), new Vector3(-6, 0, 0), new Vector3(6, 0, 0) })
        {
            var b = new GameObject("border");
            b.transform.SetParent(arenaGo.transform);
            b.transform.localPosition = pos;
            borders.Add(b.transform);
        }

        var stage = new OffbeatStage();
        stage.stageName = "clock test";
        stage.stageLength = 14f;
        stage.pulseSeconds = 0.5f;           // the border swells on every beat (every half second from 0.3 s) ...
        stage.pulseOffset = 0.3f;
        stage.pulseAccents = new List<float> { 5.05f, 8.3f };     // ... and more on the big hits
        if (sc.beatList)
        {
            stage.pulseSeconds = 0f;
            stage.pulseBeats = new List<float>();
            for (int k = 0; k < 40; k++) stage.pulseBeats.Add(0.3f + 0.5f * k);
        }
        stage.musicResource = "Music/Test";
        stage.arenaBlackoutSeconds = 0.25f;
        stage.recentrePlayerOnArenaChange = true;
        stage.arenaChanges = new List<OffbeatArenaChange>
        {
            Change(2f, 0f, 0f, 10f, 6f),        // an ordinary box
            Change(6f, 0f, 1f, 6f, 9f),         // a DDR box
            Change(10f, 1f, 0f, 8f, 5f),        // an ordinary box again
        };
        stage.attacks = new List<OffbeatAttack> { Ddr(6.6f, 2), Ddr(7.0f, 3), Ddr(7.4f, 1), Ddr(9.2f, 4) };
        r.stage = stage;

        var pgo = new GameObject("player");
        pgo.AddComponent<Rigidbody2D>();
        pgo.transform.position = new Vector3(5.5f, -3.2f, 0f);     // in a corner, like after Geometry Dash

        var go = new GameObject("stage player");
        var sp = go.AddComponent<OffbeatStagePlayer>();
        sp.stage = stage;
        sp.player = pgo.transform;
        sp.playMusic = true;
        sp.audioLatency = sc.latency;
        Call(sp, "Awake");
        r.sp = sp;

        // the grade words (the stage player makes this in Start, which the test skips)
        var judgement = OffbeatJudgement.Create();
        judgement.Place(sp.arenaMin, sp.arenaMax);
        SetF(sp, "judgement", judgement);
        OffbeatScore.ResetScore();

        sp.PlayStage();

        // The stage player makes the grey arrow row when a lane arrow spawns (needs the real prefabs, which the
        // stand-in doesn't have), so the test makes the same call at the same moments.
        var spawned = new HashSet<OffbeatAttack>();
        var judged = new HashSet<OffbeatArenaChange>();

        var rng = new System.Random(5);
        double dspTrue = r.dsp0;
        double endTime = stage.stageLength + 4.5;
        double realTime = 0;
        int loadWaited = 0;

        while (realTime < endTime)
        {
            double dt = 1.0 / sc.fps;
            if (sc.jitter) dt *= 0.6 + 0.8 * rng.NextDouble();
            realTime += dt;
            dspTrue += dt;
            double seen = Math.Floor(dspTrue / sc.chunk) * sc.chunk;

            Time.frameCount++;
            Time.time += (float)dt; Time.unscaledTime += (float)dt;
            Time.deltaTime = (float)dt; Time.unscaledDeltaTime = (float)dt;
            AudioSettings.dspTime = seen;

            // loading takes a while
            if (song.loadState == AudioDataLoadState.Loading && ++loadWaited > sc.loadFrames)
                song.loadState = AudioDataLoadState.Loaded;

            // the pretend audio system: where the song is, as far as the player can tell
            var music = (AudioSource)GetF(sp, "musicSource");
            if (music != null)
            {
                r.music = music;
                double start = music.scheduledStart;
                if (start >= 0 && r.plannedStart < 0) r.plannedStart = start;
                if (music.isPlaying && start >= 0)
                {
                    r.actualStart = start + sc.late;
                    double pos = seen - r.actualStart;
                    music.timeSamples = pos > 0 ? (int)(pos * song.frequency) : 0;
                }
            }

            Scheduler.Step();
            UnityEngine.Object.FlushDestroyed();

            // a hit near the right wall of the box, 0.1 s of song before each change
            if (r.actualStart > 0)
                foreach (var c in stage.arenaChanges)
                {
                    double pos0 = seen - r.actualStart;
                    if (!judged.Contains(c) && pos0 >= c.time - 0.1)
                    {
                        judged.Add(c);
                        Vector2 hi = sp.arenaMax;
                        OffbeatScore.Judge(OffbeatGrade.Excellent, new Vector2(hi.x - 0.1f, 0f));
                    }
                }

            if (r.actualStart > 0)
                foreach (var a in stage.attacks)
                    if (!spawned.Contains(a) && seen - r.actualStart - sc.latency >= a.startTime)
                    {
                        spawned.Add(a);
                        Call(sp, "PrepareReceptors", a);
                    }

            var f = new Frame();
            f.n = Time.frameCount; f.dspTrue = dspTrue; f.dspSeen = seen;
            var bo = (OffbeatScreenBlackout)GetF(sp, "blackout");
            f.black = bo != null && bo.IsBlack();
            f.aMin = sp.arenaMin; f.aMax = sp.arenaMax;
            f.player = new Vector2(pgo.transform.position.x, pgo.transform.position.y);
            var rec = (OffbeatReceptorRow)GetF(sp, "receptorRow");
            f.recExists = rec != null; f.recActive = rec != null && rec.IsActive;
            f.volume = music != null ? music.volume : 1f;
            f.cursor = Cursor.visible;
            var popups = (IList)GetF(judgement, "popups");
            f.words = popups.Count;
            foreach (object po in popups)
            {
                var sr = (SpriteRenderer)GetF(po, "sr");
                if (sr != null && sr.sprite != null)
                    f.wordRight = Mathf.Max(f.wordRight, sr.transform.position.x + sr.sprite.bounds.size.x * 0.5f);
            }
            f.border = borders[0].localScale.y;
            r.frames.Add(f);
        }

        r.sfxLog = new List<double>(AudioSource.oneShotLog);
        r.loadStateWhenScheduled = r.music != null ? r.music.loadStateWhenScheduled : AudioDataLoadState.Failed;
        r.stopped = r.music != null && !r.music.isPlaying;
        foreach (string w in UnityEngine.Debug.warnings)
            if (w.StartsWith("Offbeat: the song started")) r.lateWarnings.Add(w);
        return r;
    }

    static bool Near(Vector2 a, Vector2 b, float e = 0.001f) { return Mathf.Abs(a.x - b.x) < e && Mathf.Abs(a.y - b.y) < e; }

    static void Analyse(Scenario sc)
    {
        Console.WriteLine("== " + sc.name);
        Result r = Run(sc);
        var fr = r.frames;
        double frame = 1.0 / sc.fps;
        double tol = sc.chunk + 2 * frame + 0.012;           // clock granularity, a frame or two

        Check(r.music != null && r.actualStart > 0, "the song never started");
        if (r.music == null) return;

        // 1. fully loaded before it was scheduled
        Check(r.loadStateWhenScheduled == AudioDataLoadState.Loaded,
              "the song was scheduled while it was " + r.loadStateWhenScheduled + " (must be Loaded)");

        // 2. the warning only when the song was really late
        bool wasLate = sc.late > 0.04;
        Check(wasLate ? r.lateWarnings.Count == 1 : r.lateWarnings.Count == 0,
              "late-start warnings: " + r.lateWarnings.Count + " for late=" + sc.late);

        var changes = new List<OffbeatArenaChange>(r.stage.arenaChanges);
        double latency = sc.latency;
        double soundAt = double.NaN;

        for (int k = 0; k < changes.Count; k++)
        {
            var c = changes[k];
            Vector2 newMin = c.center - c.size * 0.5f, newMax = c.center + c.size * 0.5f;
            Vector2 oldMin = k == 0 ? new Vector2(-6f, -3.5f) : changes[k - 1].center - changes[k - 1].size * 0.5f;
            Vector2 oldMax = k == 0 ? new Vector2(6f, 3.5f) : changes[k - 1].center + changes[k - 1].size * 0.5f;

            int fb = fr.FindIndex(f => f.black && f.dspTrue - r.actualStart > c.time - 0.5);
            Check(fb >= 0, "change " + k + ": no blackout");
            if (fb < 0) continue;

            int fn = -1;
            for (int i = fb; i < fr.Count; i++) if (!fr[i].black) { fn = i; break; }
            Check(fn > fb, "change " + k + ": the screen never came back");
            if (fn < 0) continue;

            // the blackout starts `latency` after the song reaches the change time
            double pos = fr[fb].dspTrue - r.actualStart;
            Check(Math.Abs(pos - (c.time + latency)) < tol,
                  string.Format("change {0}: black at song position {1:F3} s, wanted {2:F3} (+-{3:F3})", k, pos, c.time + latency, tol));

            // no flash: nothing but black from the first black frame until the new arena is in place
            Check(Near(fr[fn - 1].aMin, newMin) && Near(fr[fn - 1].aMax, newMax), "change " + k + ": arena not changed behind the black");
            Check(Near(fr[fn].aMin, newMin) && Near(fr[fn].aMax, newMax), "change " + k + ": the old arena came back (flash)");
            for (int i = fb; i < fn; i++)
                Check(fr[i].black, "change " + k + ": black has a hole");
            int fa = fr.FindIndex(fb, f => Near(f.aMin, newMin) && Near(f.aMax, newMax));
            Check(fn - fa == 2, "change " + k + ": the screen came back " + (fn - fa) + " frames after the arena changed (want 2)");

            // black lasts about the blackout time (+ a couple of frames)
            double black = (fr[fn].dspTrue - fr[fb].dspTrue);
            Check(black > 0.25 - 0.04 && black < 0.25 + 0.04 + 3 * frame, string.Format("change {0}: black for {1:F3} s", k, black));

            // grade words of the old pattern are gone; new ones never stick out of the box on the right
            Check(fr[fn].words == 0, "change " + k + ": " + fr[fn].words + " grade word(s) from the old pattern survived the blackout");

            // the player starts in the middle
            Vector2 mid = (newMin + newMax) * 0.5f;
            Check(Near(fr[fn].player, mid), string.Format("change {0}: player at ({1:F2},{2:F2}), box middle is ({3:F2},{4:F2})", k, fr[fn].player.x, fr[fn].player.y, mid.x, mid.y));

            // grey arrows: only in the DDR box, and from the start of it
            if (k == 1)
            {
                Check(fr[fn].recActive, "DDR box: the grey arrows are not there when the box appears");
            }
            else
            {
                Check(!fr[fn].recActive, "change " + k + ": grey arrows still showing in a box with no DDR");
            }

            // the sound starts SoundLeadSeconds earlier than the picture goes black
            if (k < r.sfxLog.Count)
            {
                soundAt = r.sfxLog[k] - r.actualStart;
                double wantSound = c.time + latency - OffbeatStagePlayer.SoundLeadSeconds;
                Check(Math.Abs(soundAt - wantSound) < tol, string.Format("change {0}: the sound starts at song position {1:F3}, wanted {2:F3}", k, soundAt, wantSound));
            }
        }

        float worst = -999f; int shown = 0;
        foreach (var f in fr) if (f.words > 0) { shown++; worst = Mathf.Max(worst, f.wordRight - f.aMax.x); }
        Check(shown > 0, "the test never saw a grade word");
        Check(worst <= 0.01f, "a grade word stuck out of the box on the right by " + worst.ToString("F2") + " units");

        Check(r.sfxLog.Count == changes.Count, "the arena sound played " + r.sfxLog.Count + " times, wanted " + changes.Count);

        // the border of the box swells on the song's beats (every 0.5 s from 0.3 s) and more on the big hits (5.05 s, 8.3 s)
        {
            int beats = 0, missed = 0, accents = 0, accentsBig = 0;
            float basic = 0.08f, normalPeak = 0f, accentPeak = 0f;
            for (int k = 0; k < 40; k++)
            {
                double tb = 0.3 + 0.5 * k;
                if (tb < 1.0 || tb > r.stage.stageLength - 1.0) continue;
                int i = fr.FindIndex(f => (f.dspSeen - r.actualStart) - sc.latency >= tb);
                if (i <= 0) continue;
                bool isAccent = Math.Abs(tb - 5.05) < 0.26 || Math.Abs(tb - 8.3) < 0.26;
                if (isAccent) continue;
                beats++;
                float here = Math.Max(fr[i].border, i + 1 < fr.Count ? fr[i + 1].border : 0f);      // (a beat exactly between two frames may show on the next one)
                if (!(here > basic + 0.04f)) missed++;
                normalPeak = Math.Max(normalPeak, here);
            }
            foreach (double ta in new[] { 5.05, 8.3 })
            {
                int i = fr.FindIndex(f => (f.dspSeen - r.actualStart) - sc.latency >= ta);
                if (i <= 0) continue;
                accents++;
                float peak = 0f;
                for (int q = i; q < Math.Min(fr.Count, i + 2); q++) peak = Math.Max(peak, fr[q].border);
                if (peak > 0.2f) accentsBig++;
                accentPeak = Math.Max(accentPeak, peak);
            }
            Check(beats > 15 && missed == 0, "the border should swell on every beat: " + missed + " of " + beats + " beats had no swell");
            Check(accents == 2 && accentsBig == 2, "the border should swell more on the big hits: " + accentsBig + " of " + accents);
            // and settle back between beats
            float settled = 9f;
            foreach (var f in fr) { double st = (f.dspSeen - r.actualStart) - sc.latency; if (st > 2.0 && st < 2.0 + 0.3 && st - 0.3 - Math.Floor((st - 0.3) / 0.5) * 0.5 > 0.4) settled = Math.Min(settled, f.border); }
            Check(settled < basic + 0.01f, "the border should settle back between beats, thinnest seen " + settled);
            Console.WriteLine("   border: swells on {0}/{1} beats (up to {2:0.000}) and {3}/{4} big hits (up to {5:0.000}); thinnest between beats {6:0.000}", beats - missed, beats, normalPeak, accentsBig, accents, accentPeak, settled);
        }

        // the grey arrows are gone from the third box on (checked above) and the player could not be
        // pushed above a ghost row: with the row hidden, IsActive is false (the ceiling lifts with it)

        // end of the stage: the song fades out and stops, the pointer comes back
        var last = fr[fr.Count - 1];
        Check(r.stopped, "the song is still playing at the end");
        Check(last.cursor, "the mouse pointer did not come back");
        bool sawFade = false, wentDown = true;
        float prev = 1f;
        foreach (var f in fr)
        {
            if (f.dspTrue - r.actualStart > r.stage.stageLength + 0.2 && f.dspTrue - r.actualStart < r.stage.stageLength + 2.2)
            {
                sawFade = true;
                if (f.volume > prev + 1e-4f) wentDown = false;
                prev = f.volume;
            }
        }
        Check(sawFade && wentDown && prev < 0.5f, "the song does not fade out smoothly at the end (volume " + prev + ")");
        Check(Mathf.Abs(last.volume - sp(r).musicVolume) < 1e-4f, "the volume was not put back for the next run");
        bool pointerHidden = fr.Exists(f => !f.cursor);
        Check(pointerHidden, "the mouse pointer was never hidden during the stage");
        Console.WriteLine("   song really started at dsp+" + (r.actualStart - r.dsp0).ToString("F3") + "  (planned +" + (r.plannedStart - r.dsp0).ToString("F3") + "),  frames " + fr.Count);
    }

    static OffbeatStagePlayer sp(Result r) { return r.sp; }

    public static int Main(string[] args)
    {
        InstallResources();

        Analyse(new Scenario { name = "ordinary run, 60 fps, 85 ms audio buffer" });
        Analyse(new Scenario { name = "song takes 0.7 s to load", loadFrames = 42 });
        Analyse(new Scenario { name = "song starts 0.57 s late anyway (the clock must follow it)", late = 0.57 });
        Analyse(new Scenario { name = "slow frames with jitter, 144 fps", fps = 144, jitter = true });
        Analyse(new Scenario { name = "30 fps with jitter", fps = 30, jitter = true });
        Analyse(new Scenario { name = "another delay (60 ms)", latency = 0.06f });
        Analyse(new Scenario { name = "tight audio buffer (256 samples)", chunk = 256.0 / 48000.0 });
        Analyse(new Scenario { name = "beats given as a list of times", beatList = true });

        // the audio delay keys: ] adds 10 ms, [ takes 10 ms off, backslash puts the default back
        {
            Console.WriteLine("== audio delay keys");
            var go = new GameObject("keys");
            var s = go.AddComponent<OffbeatStagePlayer>();
            s.audioLatency = 0.11f;
            Call(s, "Awake");
            Action<KeyCode> press = k => { Input.pressed.Clear(); Input.pressed.Add(k); Call(s, "Update"); Input.pressed.Clear(); };
            press(KeyCode.RightBracket); Check(Mathf.Abs(s.audioLatency - 0.12f) < 1e-4f, "] gave " + s.audioLatency);
            press(KeyCode.RightBracket); Check(Mathf.Abs(s.audioLatency - 0.13f) < 1e-4f, "] again gave " + s.audioLatency);
            press(KeyCode.LeftBracket); press(KeyCode.LeftBracket); press(KeyCode.LeftBracket);
            Check(Mathf.Abs(s.audioLatency - 0.10f) < 1e-4f, "[ x3 gave " + s.audioLatency);
            for (int i = 0; i < 80; i++) press(KeyCode.LeftBracket);
            Check(s.audioLatency >= -0.3001f, "went below the limit: " + s.audioLatency);
            for (int i = 0; i < 120; i++) press(KeyCode.RightBracket);
            Check(s.audioLatency <= 0.6001f, "went above the limit: " + s.audioLatency);
            press(KeyCode.Backslash); Check(Mathf.Abs(s.audioLatency - 0.11f) < 1e-4f, "reset gave " + s.audioLatency);
        }

        Console.WriteLine();
        Console.WriteLine("FAILURES: " + failures);
        return failures == 0 ? 0 : 1;
    }
}
