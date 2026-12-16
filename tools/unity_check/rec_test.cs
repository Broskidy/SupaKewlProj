using System;
using System.IO;
using System.Reflection;
using UnityEngine;
public static class RecTest
{
    static object Call(object o, string n) { return o.GetType().GetMethod(n, BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Instance).Invoke(o, null); }
    public static int Main()
    {
        int fail = 0;
        var clip = new AudioClip { frequency = 44100, length = 238f, loadState = AudioDataLoadState.Loaded };
        Resources.Loader = (p, t) => clip;
        var go = new GameObject("rec"); var r = go.AddComponent<OffbeatRhythmRecorder>();
        Directory.CreateDirectory("/tmp/offbeat_check/Assets"); Directory.CreateDirectory("/tmp/offbeat_check/RhythmRecordings");
        foreach (var f in Directory.GetFiles("/tmp/offbeat_check/RhythmRecordings", "*.json")) File.Delete(f);
        double dsp = 500, real = 0, t0 = 0.0; double dt = 1/60.0;
        Action<bool,bool,bool> frame = (down, up, esc) => {
            real += dt; dsp = Math.Floor((500 + real)/0.0213333)*0.0213333;
            Time.realtimeSinceStartup = (float)real; AudioSettings.dspTime = dsp; Time.unscaledDeltaTime=(float)dt;
            Input.pressed.Clear(); Input.released.Clear();
            if (down) Input.pressed.Add(KeyCode.Space); if (up) Input.released.Add(KeyCode.Space);
            if (esc) Input.pressed.Add(KeyCode.Escape);
            var src = (AudioSource)r.GetType().GetField("source", BindingFlags.NonPublic|BindingFlags.Instance).GetValue(r); if (src != null && src.isPlaying) src.timeSamples = (int)(Math.Max(0, real - t0) * 44100); Call(r, "Update"); Call(r, "OnGUI");
        };
        AudioSettings.dspTime = 500; Input.pressed.Clear(); Input.pressed.Add(KeyCode.F8); Call(r, "Update"); Input.pressed.Clear();
        // song starts 1.5 s later; tap at song 2.0 (real ~3.5+), hold 1.0 s from song 5.0
        for (int i = 0; i < 60*12; i++) {
            double song = real - t0;   // approx (real counts from the open)
            frame(Math.Abs(song-2.0) < dt/2 || Math.Abs(song-5.0) < dt/2, Math.Abs(song-2.05) < dt/2 || Math.Abs(song-6.0) < dt/2, false);
        }
        frame(false,false,true);
        var files = Directory.GetFiles("/tmp/offbeat_check/RhythmRecordings", "*.json");
        if (files.Length != 1) { Console.WriteLine("FAIL: files " + files.Length); return 1; }
        Console.WriteLine(File.ReadAllText(files[0]));
        return fail;
    }
}
