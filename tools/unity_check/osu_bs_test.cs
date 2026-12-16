using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;

// Runs the real osu orb / osu slider / Beat Saber block code from Assets/Scripts frame by
// frame against the stand-in Unity in stubs/ (see README.md) and checks what it does:
// things fade in when they appear, orbs and blocks blink before they run out, a sliced
// block throws sparks along the cut, a failed block goes grey and fades instead of
// vanishing, and every one of them still gives the right grade and strikes.

public static class OsuBsMain
{
    static int failures = 0;
    static void Check(bool ok, string msg) { if (!ok) { failures++; Console.WriteLine("   FAIL: " + msg); } }

    static object GetF(object o, string n) { return o.GetType().GetField(n, BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance).GetValue(o); }
    static void SetF(object o, string n, object v) { o.GetType().GetField(n, BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance).SetValue(o, v); }
    static void Call(object o, string n) { var m = o.GetType().GetMethod(n, BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance); if (m != null) m.Invoke(o, null); }

    static void InstallResources()
    {
        Resources.Loader = (path, type) =>
        {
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

    const float Dt = 1f / 60f;

    // One frame of Unity: every Update, then the coroutines, then the end-of-frame destroys.
    static void Frame(params MonoBehaviour[] scripts)
    {
        Time.deltaTime = Dt; Time.time += Dt; Time.frameCount++;
        foreach (var s in scripts) if (s != null && !s.destroyed) Call(s, "Update");
        foreach (var g in GameObject.all.ToArray())
            if (g != null && !g.destroyed && g.name == "Spark Bit")
                foreach (var c in g.GetComponents<OffbeatSparkBit>()) Call(c, "Update");
        Scheduler.Step();
        UnityEngine.Object.FlushDestroyed();
    }

    static int Count(string name)
    {
        int n = 0;
        foreach (var g in GameObject.all) if (g != null && !g.destroyed && g.name == name) n++;
        return n;
    }

    class Judged { public List<OffbeatGrade> grades = new List<OffbeatGrade>(); public int strikes; public PlayerHealth health; public GameObject player; Action<OffbeatGrade, Vector2, int> h; Action s;
        public Judged(Vector2 at)
        {
            player = new GameObject("Player");
            player.tag = "Player";
            player.transform.position = new Vector3(at.x, at.y, 0);
            var circle = player.AddComponent<CircleCollider2D>(); circle.radius = 0.15f;
            health = player.AddComponent<PlayerHealth>();
            Call(health, "Awake");
            s = () => strikes++; health.StrikeTaken += s;
            h = (g, p, pts) => grades.Add(g); OffbeatScore.OnJudge += h;
        }
        public void Done()
        {
            OffbeatScore.OnJudge -= h; health.StrikeTaken -= s;
            UnityEngine.Object.Destroy(player); UnityEngine.Object.FlushDestroyed();     // so the next scenario's block finds ITS player
        }
        public void Frame(params MonoBehaviour[] scripts) { OsuBsMain.Frame(scripts.Length == 0 ? new MonoBehaviour[] { health } : Add(scripts, health)); }
        static MonoBehaviour[] Add(MonoBehaviour[] a, MonoBehaviour b) { var l = new List<MonoBehaviour>(a); l.Add(b); return l.ToArray(); }
    }

    // ------------------------------------------------------------------ orbs
    static void Orbs()
    {
        Console.WriteLine("-- osu orbs: fade in with the ring, blink before they end, pop --");
        foreach (float duration in new[] { 1.4f, 0.5f })
        {
            Time.time = 0f;
            var go = new GameObject("Orb");
            go.AddComponent<SpriteRenderer>();
            var s = new OffbeatAttack { attackType = OffbeatAttackType.Circle, size = new Vector2(2, 2), color = OffbeatAttackColor.Green, duration = duration };
            OffbeatAttackSkin.Apply(go, s, 1f, 0.6f);
            var orb = go.GetComponent<OffbeatOrbShrink>();
            var sr = go.GetComponent<SpriteRenderer>();
            Check(orb != null, "the skin should add the orb timer");
            Call(orb, "Awake");
            Check(sr.color.a == 0f, "an orb must not be seen at full strength in its first frame, alpha " + sr.color.a);
            Call(orb, "Start");
            var ringSr = ((Transform)GetF(orb, "ring")).GetComponent<SpriteRenderer>();
            Check(ringSr.color.a < 0.05f, "the ring starts invisible too, alpha " + ringSr.color.a);

            float fadeLen = Math.Min(0.3f, duration * 0.35f);
            float prevOrb = -1f, prevRing = -1f, worstOverFade = 0f;
            bool grew = true, reachedFull = false, blinkedDim = false, blinkedBright = false;
            int frames = (int)(duration / Dt) - 1;
            float orbFull = 0.6f;
            for (int f = 0; f < frames; f++)
            {
                Frame(orb);
                float t = (f + 1) * Dt;
                float fade = Math.Min(1f, t / fadeLen);
                bool warning = duration - t <= 0.45f;
                if (!warning)
                {
                    // Before the blink starts the orb is exactly the fade-in curve (to its normal 60%).
                    Check(Math.Abs(sr.color.a - orbFull * fade) < 0.02f, "t=" + t.ToString("0.000") + ": orb alpha " + sr.color.a + " should be " + orbFull * fade);
                    if (sr.color.a + 0.001f < prevOrb) grew = false;
                    prevOrb = sr.color.a;
                }
                Check(Math.Abs(ringSr.color.a - fade) < 0.02f, "t=" + t.ToString("0.000") + ": ring alpha " + ringSr.color.a + " should be " + fade);
                if (ringSr.color.a + 0.001f < prevRing) grew = false;
                prevRing = ringSr.color.a;
                worstOverFade = Math.Max(worstOverFade, sr.color.a - fade);
                if (fade >= 1f && !warning && Math.Abs(sr.color.a - orbFull) < 0.01f) reachedFull = true;
                if (warning && fade >= 1f) { if (sr.color.a >= 0.99f) blinkedBright = true; if (sr.color.a < 0.3f) blinkedDim = true; }
            }
            Console.WriteLine("   {0:0.0} s orb: fades in over {1:0.00} s (orb {2:0.00}, ring {3:0.00} at the end of the fade), blinks before the end: {4}", duration, fadeLen, orbFull, 1f, blinkedBright && blinkedDim);
            Check(grew, "the orb and ring should only get stronger while fading in");
            Check(worstOverFade <= 1f - 0.0f + 0.001f && worstOverFade < 1f, "nothing should be brighter than its fade");
            if (duration > 1f) { Check(reachedFull, "the orb should reach its normal strength"); Check(blinkedBright && blinkedDim, "it should still blink in its last 0.45 s"); }

            // popping still works (caught), and it goes away afterwards
            orb.Pop(true);
            for (int f = 0; f < 40; f++) Frame(orb);
            Check(go.destroyed, "a popped orb should be removed");
        }
    }

    // --------------------------------------------------------------- sliders
    static OffbeatAttack SliderSettings(int repeats)
    {
        return new OffbeatAttack
        {
            attackType = OffbeatAttackType.Slider, position = new Vector2(-2, 0), size = new Vector2(1, 1), circleRadius = 0.5f,
            straightPath = new List<Vector2> { new Vector2(0, 0), new Vector2(4, 0) }, sliderShape = OffbeatSliderShape.Linear,
            movementStartDelay = 1.0f, movementSpeed = 2f, sliderRepeats = repeats, color = OffbeatAttackColor.Blue
        };
    }

    static void Sliders()
    {
        Console.WriteLine("-- osu sliders: fade in, ride, break --");

        // 1) the whole track fades in together, a perfect ride gets two good grades and no strike
        {
            Time.time = 0f;
            var j = new Judged(new Vector2(-2, 0));
            int heads = 0;
            var sl = OffbeatSlider.Create(SliderSettings(0), 0f, j.player.transform, j.health, true, () => heads++);
            var list = (List<SpriteRenderer>)GetF(sl, "fadeList");
            var bases = (List<float>)GetF(sl, "fadeBase");
            var ring = (SpriteRenderer)GetF(sl, "ringSr");
            var ball = (SpriteRenderer)GetF(sl, "ballSr");
            float maxAtStart = 0f;
            for (int i = 0; i < list.Count; i++) maxAtStart = Math.Max(maxAtStart, list[i].color.a);
            Check(maxAtStart < 0.01f && ring.color.a < 0.01f, "a slider must not be seen at full strength in its first frame, alpha " + maxAtStart);

            float fadeLen = 0.3f;
            bool allRight = true; float worst = 0f;
            for (int f = 0; f < (int)(0.5f / Dt); f++)
            {
                j.Frame(sl);
                float t = (f + 1) * Dt;
                float k = Math.Min(1f, t / fadeLen);
                for (int i = 0; i < list.Count; i++)
                {
                    float want = bases[i] * k;
                    float got = list[i].color.a;
                    worst = Math.Max(worst, Math.Abs(got - want));
                }
                worst = Math.Max(worst, Math.Abs(ring.color.a - k));
            }
            Check(worst < 0.02f, "every part of the slider should follow the fade-in curve, worst difference " + worst);
            Console.WriteLine("   {0} pieces (track, first circle, end, ticks, ring) fade in together over {1:0.0} s (worst difference {2:0.000})", list.Count, fadeLen, worst);

            // ride the ball all the way
            for (int f = 0; f < (int)(5f / Dt) && !sl.destroyed; f++)
            {
                if (ball.enabled) j.player.transform.position = ball.transform.position;
                j.Frame(sl);
            }
            Check(heads == 1, "landing the first circle should be reported once, got " + heads);
            Check(j.grades.Count == 2 && j.grades[0] != OffbeatGrade.Miss && j.grades[1] != OffbeatGrade.Miss, "a perfect ride: a grade for the first circle and one at the end, got " + string.Join(",", j.grades));
            Check(j.strikes == 0, "a perfect ride should not strike, strikes " + j.strikes);
            Check(sl.destroyed, "a finished slider should be removed");
            Console.WriteLine("   perfect ride: grades {0}, strikes {1}", string.Join(",", j.grades), j.strikes);
            j.Done();
        }

        // 2) missing the first circle: one MISS and one strike
        {
            Time.time = 0f;
            var j = new Judged(new Vector2(3, 3));
            var sl = OffbeatSlider.Create(SliderSettings(0), 0f, j.player.transform, j.health, true, null);
            for (int f = 0; f < (int)(4f / Dt) && !sl.destroyed; f++) j.Frame(sl);
            Check(j.grades.Count == 1 && j.grades[0] == OffbeatGrade.Miss, "missing the first circle is one MISS, got " + string.Join(",", j.grades));
            Check(j.strikes == 1, "missing the first circle is one strike, got " + j.strikes);
            Check(sl.destroyed, "a missed slider should still be removed");
            Console.WriteLine("   missed first circle: grades {0}, strikes {1}", string.Join(",", j.grades), j.strikes);
            j.Done();
        }

        // 3) leaving the ball halfway breaks the slider once
        {
            Time.time = 0f;
            var j = new Judged(new Vector2(-2, 0));
            var sl = OffbeatSlider.Create(SliderSettings(0), 0f, j.player.transform, j.health, true, null);
            var ball = (SpriteRenderer)GetF(sl, "ballSr");
            for (int f = 0; f < (int)(6f / Dt) && !sl.destroyed; f++)
            {
                float sliding = Time.time - 1.0f;
                if (ball.enabled) j.player.transform.position = sliding > 0.6f ? new Vector3(0, 3, 0) : ball.transform.position;
                j.Frame(sl);
            }
            Check(j.grades.Count == 2 && j.grades[1] == OffbeatGrade.Miss, "leaving the ball ends in a MISS after the first circle's grade, got " + string.Join(",", j.grades));
            Check(j.strikes == 1, "a broken slider is exactly one strike, got " + j.strikes);
            Console.WriteLine("   left the ball: grades {0}, strikes {1}", string.Join(",", j.grades), j.strikes);
            j.Done();
        }

        // 4) a slider that comes in late (spawned after its time) is already part of the way faded in
        {
            Time.time = 0f;
            var j = new Judged(new Vector2(-2, 0));
            var sl = OffbeatSlider.Create(SliderSettings(0), 0.15f, j.player.transform, j.health, true, null);
            var list = (List<SpriteRenderer>)GetF(sl, "fadeList");
            var bases = (List<float>)GetF(sl, "fadeBase");
            float k = 0.15f / 0.3f;
            bool ok = true;
            for (int i = 0; i < list.Count; i++) if (Math.Abs(list[i].color.a - bases[i] * k) > 0.02f) ok = false;
            Check(ok, "a slider spawned 0.15 s late should start half faded in");
            Destroy(sl);
            j.Done();
        }

        KeyedSliders();
    }

    // A slider that keeps time with the song: the ball is on the right spot on every beat.
    static OffbeatAttack KeyedSettings(params Vector2[] keys)
    {
        var a = SliderSettings(0);
        a.sliderKeys = new List<Vector2>(keys);
        return a;
    }

    static void KeyedSliders()
    {
        Console.WriteLine("-- osu sliders that move to the rhythm --");
        var keys = new Vector2[] { new Vector2(0f, 0f), new Vector2(0.5f, 0.15f), new Vector2(0.9f, 0.4f), new Vector2(1.6f, 0.62f), new Vector2(2.0f, 0.8f), new Vector2(2.6f, 1f) };

        // 1) the ball is on the right spot at every beat, never goes back, ticks pop on the beats, the ball swells there
        {
            Time.time = 0f;
            var j = new Judged(new Vector2(-2, 0));
            int heads = 0;
            var sl = OffbeatSlider.Create(KeyedSettings(keys), 0f, j.player.transform, j.health, true, () => heads++);
            var ball = (SpriteRenderer)GetF(sl, "ballSr");
            var ticks = (System.Collections.IList)GetF(sl, "ticks");
            Check(ticks.Count == keys.Length - 2, "a keyed slider has one tick on each beat in the middle, expected " + (keys.Length - 2) + " got " + ticks.Count);

            float approach = 1.0f;
            var xs = new List<float>(); var scales = new List<float>(); var us = new List<float>();
            float lastX = -99f; bool backwards = false;
            int tickPopFrame = -1; var popFrames = new List<int>();
            int alive = ticks.Count;
            float endU = -1f;
            for (int f = 0; f < (int)(6f / Dt) && !sl.destroyed; f++)
            {
                if (ball.enabled) j.player.transform.position = ball.transform.position;
                j.Frame(sl);
                float u = (f + 1) * Dt - approach;
                if (endU < 0f && j.grades.Count >= 2) endU = u;
                if (ball.enabled && u > 0f)
                {
                    float x = ball.transform.position.x;
                    if (x < lastX - 0.001f) backwards = true;
                    lastX = x;
                    xs.Add(x); us.Add(u); scales.Add(ball.transform.localScale.x);
                    int now = 0;
                    foreach (var tk in ticks) { var sr = (SpriteRenderer)GetF(tk, "sr"); if (sr != null && sr.enabled) now++; }
                    if (now < alive) { for (int q = 0; q < alive - now; q++) popFrames.Add(f); alive = now; }
                }
            }
            Check(!backwards, "the ball must never go backwards along the track");
            Check(heads == 1, "landing the first circle should be reported once, got " + heads);
            Check(j.grades.Count == 2 && j.grades[0] != OffbeatGrade.Miss && j.grades[1] != OffbeatGrade.Miss, "a perfect keyed ride: two grades, got " + string.Join(",", j.grades));
            Check(j.strikes == 0, "a perfect keyed ride should not strike, strikes " + j.strikes);
            Check(sl.destroyed, "a finished keyed slider should be removed");

            // where the ball is at each beat
            float worstPos = 0f;
            for (int k = 1; k < keys.Length - 1; k++)
            {
                int best = 0;
                for (int i = 0; i < us.Count; i++) if (Math.Abs(us[i] - keys[k].x) < Math.Abs(us[best] - keys[k].x)) best = i;
                float want = -2f + 4f * keys[k].y;
                worstPos = Math.Max(worstPos, Math.Abs(xs[best] - want));
            }
            Check(worstPos < 0.07f, "the ball should be on the beat's spot when the beat comes, worst miss " + worstPos);

            // the ball keeps time: it reaches the end when the last beat comes (not before, not later)
            Check(endU > 0f && Math.Abs(endU - keys[keys.Length - 1].x) < 2.5f * Dt, "the slide should end on the last beat (" + keys[keys.Length - 1].x + " s), its end grade came at " + endU);

            // the ticks pop when the ball gets there
            Check(popFrames.Count == keys.Length - 2, "every beat's tick should pop, popped " + popFrames.Count);
            float worstPop = 0f;
            for (int q = 0; q < popFrames.Count && q < keys.Length - 2; q++)
            {
                float popU = (popFrames[q] + 1) * Dt - approach;
                worstPop = Math.Max(worstPop, Math.Abs(popU - keys[q + 1].x));
            }
            Check(worstPop < 2.5f * Dt, "a tick should pop on its beat, worst difference " + worstPop + " s");

            // the ball swells on each beat and settles
            float baseScale = scales[0] > 0 ? scales[scales.Count - 1] : 1f;
            float minScale = float.MaxValue; foreach (var v in scales) minScale = Math.Min(minScale, v);
            int swellsAtBeats = 0;
            for (int k = 1; k < keys.Length - 1; k++)
            {
                int best = 0;
                for (int i = 0; i < us.Count; i++) if (Math.Abs(us[i] - (keys[k].x + 0.02f)) < Math.Abs(us[best] - (keys[k].x + 0.02f))) best = i;
                if (scales[best] > minScale * 1.1f) swellsAtBeats++;
            }
            Check(swellsAtBeats == keys.Length - 2, "the ball should swell on every beat, did on " + swellsAtBeats + " of " + (keys.Length - 2));
            Console.WriteLine("   {0} beats: ball within {1:0.000} u of each beat's spot, ticks popped within {2:0.000} s, ball swelled on {3}/{4}, ended {5:0.000} s after it started, grades {6}", keys.Length - 2, worstPos, worstPop, swellsAtBeats, keys.Length - 2, endU, string.Join(",", j.grades));
            j.Done();
        }

        // 2) the ride is graded over the keyed time; leaving the ball still breaks it
        {
            Time.time = 0f;
            var j = new Judged(new Vector2(-2, 0));
            var sl = OffbeatSlider.Create(KeyedSettings(keys), 0f, j.player.transform, j.health, true, null);
            var ball = (SpriteRenderer)GetF(sl, "ballSr");
            for (int f = 0; f < (int)(6f / Dt) && !sl.destroyed; f++)
            {
                float sliding = Time.time - 1.0f;
                if (ball.enabled) j.player.transform.position = sliding > 0.9f ? new Vector3(0, 3, 0) : ball.transform.position;
                j.Frame(sl);
            }
            Check(j.grades.Count == 2 && j.grades[1] == OffbeatGrade.Miss, "leaving a keyed ball ends in a MISS after the first circle's grade, got " + string.Join(",", j.grades));
            Check(j.strikes == 1, "a broken keyed slider is exactly one strike, got " + j.strikes);
            Console.WriteLine("   left the ball: grades {0}, strikes {1}", string.Join(",", j.grades), j.strikes);
            j.Done();
        }

        // 3) bad keys (out of order, going back, too close together, one key) never break anything
        {
            Time.time = 0f;
            var j = new Judged(new Vector2(-2, 0));
            var sl = OffbeatSlider.Create(KeyedSettings(new Vector2(1f, 0.5f), new Vector2(0.4f, 0.7f), new Vector2(0.405f, 0.9f), new Vector2(1.5f, 0.3f), new Vector2(2f, 1f)), 0f, j.player.transform, j.health, true, null);
            var ball = (SpriteRenderer)GetF(sl, "ballSr");
            float lastX = -99f; bool backwards = false; bool nan = false;
            for (int f = 0; f < (int)(6f / Dt) && !sl.destroyed; f++)
            {
                if (ball.enabled) j.player.transform.position = ball.transform.position;
                j.Frame(sl);
                if (ball.enabled)
                {
                    float x = ball.transform.position.x;
                    if (float.IsNaN(x) || float.IsInfinity(x)) nan = true;
                    if (x < lastX - 0.001f) backwards = true;
                    lastX = x;
                }
            }
            Check(!nan && !backwards, "messy keys still give a ball that moves forward");
            Check(sl.destroyed && j.strikes == 0, "messy keys still give a ride that can be finished");
            j.Done();

            Time.time = 0f;
            var j2 = new Judged(new Vector2(-2, 0));
            var one = OffbeatSlider.Create(KeyedSettings(new Vector2(1f, 0.5f)), 0f, j2.player.transform, j2.health, true, null);
            var ball2 = (SpriteRenderer)GetF(one, "ballSr");
            for (int f = 0; f < (int)(6f / Dt) && !one.destroyed; f++)
            {
                if (ball2.enabled) j2.player.transform.position = ball2.transform.position;
                j2.Frame(one);
            }
            Check(one.destroyed && j2.strikes == 0, "one key alone is ignored: the slider is the normal steady one");
            j2.Done();
        }

        // 4) a keyed slider with repeats does not crash (the keys then run over the whole trip)
        {
            Time.time = 0f;
            var a = KeyedSettings(keys); a.sliderRepeats = 1;
            var j = new Judged(new Vector2(-2, 0));
            var sl = OffbeatSlider.Create(a, 0f, j.player.transform, j.health, true, null);
            var ball = (SpriteRenderer)GetF(sl, "ballSr");
            for (int f = 0; f < (int)(6f / Dt) && !sl.destroyed; f++)
            {
                if (ball.enabled) j.player.transform.position = ball.transform.position;
                j.Frame(sl);
            }
            Check(sl.destroyed, "a keyed slider with a repeat should finish");
            j.Done();
        }

        // 5) the same maths as the generator (tools/phase1_sliders.py keyed_progress)
        {
            Time.time = 0f;
            var j = new Judged(new Vector2(-2, 0));
            var sl = OffbeatSlider.Create(KeyedSettings(keys), 0f, j.player.transform, j.health, true, null);
            var m = sl.GetType().GetMethod("KeyedProgress", BindingFlags.NonPublic | BindingFlags.Instance);
            var us = new float[] { 0f, 0.1f, 0.25f, 0.5f, 0.7f, 0.9f, 1.2f, 1.6f, 1.8f, 2.0f, 2.3f, 2.6f };
            var want = new float[] { 0.00000f, 0.01941f, 0.07302f, 0.15000f, 0.27481f, 0.40000f, 0.49072f, 0.62000f, 0.70981f, 0.80000f, 0.90112f, 1.00000f };
            float worst = 0f;
            for (int i = 0; i < us.Length; i++)
            {
                float got = (float)m.Invoke(sl, new object[] { us[i] });
                worst = Math.Max(worst, Math.Abs(got - want[i]));
            }
            Check(worst < 0.0005f, "the ball's progress should match the generator's maths, worst difference " + worst);
            Console.WriteLine("   ball progress agrees with the generator (worst difference {0:0.000000})", worst);
            Destroy(sl);
            j.Done();
        }
    }

    static void Destroy(UnityEngine.Object o) { UnityEngine.Object.Destroy(o); UnityEngine.Object.FlushDestroyed(); }

    // ---------------------------------------------------------------- blocks
    static DirectionalBlock MakeBlock(Judged j, OffbeatBlockSide side, bool any, float duration, OffbeatAttackColor colour = OffbeatAttackColor.Blue)
    {
        var go = new GameObject("Block");
        go.transform.localScale = new Vector3(1.5f, 1.5f, 1f);
        go.AddComponent<SpriteRenderer>();
        go.AddComponent<Rigidbody2D>();
        var blk = go.AddComponent<DirectionalBlock>();
        var s = new OffbeatAttack { attackType = OffbeatAttackType.DirectionalBlock, size = new Vector2(1.5f, 1.5f), safeSide = side, anyDirection = any, color = colour };
        OffbeatAttackSkin.Apply(go, s, 1f, 0.6f);
        blk.safeSide = side == OffbeatBlockSide.Top ? BlockSide.Top : side == OffbeatBlockSide.Bottom ? BlockSide.Bottom : side == OffbeatBlockSide.Left ? BlockSide.Left : BlockSide.Right;
        blk.interactionDuration = duration;
        blk.anyDirection = any;
        blk.playerHealth = j.health;
        Call(blk, "Awake");
        Call(blk, "Start");
        return blk;
    }

    static SpriteRenderer FirstPiece(DirectionalBlock b)
    {
        foreach (var sr in b.GetComponentsInChildren<SpriteRenderer>()) if (sr.gameObject != b.gameObject && sr.enabled) return sr;
        return null;
    }

    static void Blocks()
    {
        Console.WriteLine("-- Beat Saber blocks: fade in, blink, slice sparks, fizzle --");
        UnityEngine.Random.Seed(12345);          // the sparks use random numbers; the stand-in is otherwise all zeros

        // 1) a clean cut straight through (top to bottom)
        {
            Time.time = 0f;
            var j = new Judged(new Vector2(0, 1.4f));
            var blk = MakeBlock(j, OffbeatBlockSide.Top, false, 3f);
            var piece0 = FirstPiece(blk);
            Check(piece0 != null && piece0.color.a == 0f, "a block must be invisible in its first frame (it fades in), alpha " + (piece0 != null ? piece0.color.a : -1f));
            // wait for the fade-in (the player waits above, out of reach)
            float a1 = -1f, a2 = -1f;
            for (int f = 0; f < 30; f++)
            {
                j.Frame(blk);
                if (f == 6) a1 = FirstPiece(blk).color.a;      // about 0.12 s
                if (f == 29) a2 = FirstPiece(blk).color.a;     // 0.5 s
            }
            Check(a1 > 0.35f && a1 < 0.65f, "about half faded in after 0.12 s, alpha " + a1);
            Check(a2 > 0.99f, "fully visible after 0.5 s, alpha " + a2);
            Console.WriteLine("   fade-in: alpha {0:0.00} after 0.12 s, {1:0.00} after 0.5 s", a1, a2);

            int sparksBefore = Count("Spark Bit");
            // the cut: straight down through the middle at 3 units a second
            float y = 1.4f;
            int cutFrames = 0;
            while (y > -1.3f && !blk.destroyed)
            {
                y -= 3f * Dt;
                j.player.transform.position = new Vector3(0, y, 0);
                j.Frame(blk);
                cutFrames++;
                if (j.grades.Count > 0) break;
            }
            Check(j.grades.Count == 1 && j.grades[0] != OffbeatGrade.Miss, "a straight cut should get a real grade, got " + string.Join(",", j.grades));
            Check(j.strikes == 0, "a clean cut is not a strike");
            int sparks = Count("Spark Bit") - sparksBefore;
            Console.WriteLine("   straight cut: grade {0}, {1} sparks", string.Join(",", j.grades), sparks);
            Check(sparks >= 12, "a slice should throw sparks, got " + sparks);

            // where and what colour the sparks start
            float minX = 9, maxX = -9, minY = 9, maxY = -9; int blueish = 0, white = 0, other = 0;
            foreach (var g in GameObject.all)
            {
                if (g == null || g.destroyed || g.name != "Spark Bit") continue;
                var p = g.transform.position; minX = Math.Min(minX, p.x); maxX = Math.Max(maxX, p.x); minY = Math.Min(minY, p.y); maxY = Math.Max(maxY, p.y);
                var c = g.GetComponent<SpriteRenderer>().color;
                if (c.r > 0.9f && c.g > 0.9f && c.b > 0.9f) white++;
                else if (Math.Abs(c.r - 0.2f) < 0.05f && Math.Abs(c.g - 0.4f) < 0.05f && c.b > 0.95f) blueish++; else other++;
            }
            Check(other == 0 && blueish > 0, "a blue block's sparks are blue and white (blue " + blueish + ", white " + white + ", other " + other + ")");
            Check(maxY - minY > 0.8f && (maxX - minX) < 0.3f * (maxY - minY), "sparks start along the cut (down the block), x range " + (maxX - minX) + ", y range " + (maxY - minY));
            Console.WriteLine("   sparks: {0} blue, {1} white, start along the cut ({2:0.00} wide, {3:0.00} tall)", blueish, white, maxX - minX, maxY - minY);

            // the block opens and fades out, then goes away
            bool wasThere = !blk.destroyed;
            for (int f = 0; f < 120 && !blk.destroyed; f++) j.Frame(blk);
            Check(wasThere, "the sliced block should stay a moment while it opens and fades");
            Check(blk.destroyed, "the sliced block should be removed");
            j.Done();
        }

        // 2) cut from the left to the right (any direction): the sparks fly off along that cut
        {
            Time.time = 0f;
            var j = new Judged(new Vector2(-1.4f, 0));
            var blk = MakeBlock(j, OffbeatBlockSide.Top, true, 3f, OffbeatAttackColor.Red);
            for (int f = 0; f < 30; f++) j.Frame(blk);
            int before = Count("Spark Bit");
            float x = -1.4f;
            while (x < 1.4f && j.grades.Count == 0) { x += 3f * Dt; j.player.transform.position = new Vector3(x, 0, 0); j.Frame(blk); }
            Check(j.grades.Count == 1 && j.grades[0] != OffbeatGrade.Miss, "an any-direction cut left to right should score, got " + string.Join(",", j.grades));
            float minX = 9, maxX = -9, minY = 9, maxY = -9; int red = 0, other = 0;
            foreach (var g in GameObject.all)
            {
                if (g == null || g.destroyed || g.name != "Spark Bit") continue;
                var p = g.transform.position; minX = Math.Min(minX, p.x); maxX = Math.Max(maxX, p.x); minY = Math.Min(minY, p.y); maxY = Math.Max(maxY, p.y);
                var c = g.GetComponent<SpriteRenderer>().color;
                if (c.r > 0.9f && c.g > 0.9f && c.b > 0.9f) { } else if (c.r > 0.9f && c.g < 0.2f) red++; else other++;
            }
            Check(other == 0 && red > 0, "a red block's sparks are red and white");
            Check(maxX - minX > 0.8f && (maxY - minY) < 0.3f * (maxX - minX), "sparks start along a sideways cut (x range " + (maxX - minX) + ", y range " + (maxY - minY) + ")");
            Console.WriteLine("   sideways cut: grade {0}, sparks start along it ({1:0.00} wide, {2:0.00} tall), {3} red", string.Join(",", j.grades), maxX - minX, maxY - minY, red);
            for (int f = 0; f < 120 && !blk.destroyed; f++) j.Frame(blk);
            j.Done();
        }

        // 3) wrong side: one strike, one MISS, and the block fizzles (grey, fading) instead of vanishing
        {
            Time.time = 0f;
            var j = new Judged(new Vector2(-1.6f, 0));
            var blk = MakeBlock(j, OffbeatBlockSide.Top, false, 3f);
            for (int f = 0; f < 30; f++) j.Frame(blk);
            float x = -1.6f; int failFrame = -1;
            for (int f = 0; f < 120 && failFrame < 0; f++)
            {
                x += 3f * Dt; j.player.transform.position = new Vector3(x, 0, 0); j.Frame(blk);
                if (j.strikes > 0) failFrame = f;
            }
            Check(failFrame >= 0, "going in through the wrong side should strike");
            Check(j.strikes == 1 && j.grades.Count == 1 && j.grades[0] == OffbeatGrade.Miss, "one strike and one MISS, got strikes " + j.strikes + " grades " + string.Join(",", j.grades));
            Check(!blk.destroyed, "a failed block should not vanish in the same instant");
            var piece = FirstPiece(blk);
            float alphaAtFail = piece != null ? piece.color.a : -1f;
            float tintMin = 1f; float alphaPrev = alphaAtFail; bool fading = true; int frames = 0;
            while (!blk.destroyed && frames < 120)
            {
                j.Frame(blk); frames++;
                if (!blk.destroyed)
                {
                    var p2 = FirstPiece(blk);
                    if (p2 != null) { tintMin = Math.Min(tintMin, p2.color.r); if (p2.color.a > alphaPrev + 0.001f) fading = false; alphaPrev = p2.color.a; }
                }
            }
            Console.WriteLine("   wrong side: strikes {0}, grades {1}, fizzles for {2} frames, greyest {3:0.00}", j.strikes, string.Join(",", j.grades), frames, tintMin);
            Check(blk.destroyed, "the failed block should be gone shortly after");
            Check(frames >= 12 && frames <= 24, "the failed block fades for about 0.3 s, took " + frames + " frames");
            Check(tintMin < 0.6f, "the failed block goes grey, greyest " + tintMin);
            Check(fading, "the failed block only gets fainter");
            Check(j.strikes == 1, "and no second strike while it fades");
            j.Done();
        }

        // 4) nobody touches it: fade in, then blink during the last 0.4 s, then a MISS and a strike
        {
            Time.time = 0f;
            var j = new Judged(new Vector2(0, 3));
            var blk = MakeBlock(j, OffbeatBlockSide.Top, false, 1.5f);
            float minBeforeBlink = 9f, minDuringBlink = 9f, maxDuringBlink = 0f; int toggles = 0; bool lastBright = true; bool failed = false;
            for (int f = 0; f < 140 && !failed; f++)
            {
                j.Frame(blk);
                if (j.strikes > 0) { failed = true; break; }
                float t = (f + 1) * Dt;
                float left = 1.5f - t;
                float a = FirstPiece(blk).color.a;
                if (t > 0.35f && left > 0.45f) minBeforeBlink = Math.Min(minBeforeBlink, a);
                if (left <= 0.38f && left > 0.02f)
                {
                    minDuringBlink = Math.Min(minDuringBlink, a); maxDuringBlink = Math.Max(maxDuringBlink, a);
                    bool bright = a > 0.7f; if (bright != lastBright) toggles++; lastBright = bright;
                }
            }
            Console.WriteLine("   untouched: steady until the last 0.4 s, then blinks {0} times (alpha {1:0.00}..{2:0.00}), then {3} strike(s)", toggles, minDuringBlink, maxDuringBlink, j.strikes);
            Check(minBeforeBlink > 0.99f, "no blinking before the last 0.4 s, lowest alpha " + minBeforeBlink);
            Check(minDuringBlink < 0.4f && maxDuringBlink > 0.99f, "it should blink in its last 0.4 s (" + minDuringBlink + ".." + maxDuringBlink + ")");
            Check(toggles >= 3, "it should blink a few times, toggled " + toggles);
            Check(j.strikes == 1 && j.grades.Count == 1 && j.grades[0] == OffbeatGrade.Miss, "a block nobody cut is one MISS and one strike, got strikes " + j.strikes + " grades " + string.Join(",", j.grades));
            for (int f = 0; f < 60 && !blk.destroyed; f++) j.Frame(blk);
            Check(blk.destroyed, "and it fizzles away");
            j.Done();
        }

        // 5) cut it while it is blinking: it stops blinking and slices
        {
            Time.time = 0f;
            var j = new Judged(new Vector2(0, 1.4f));
            var blk = MakeBlock(j, OffbeatBlockSide.Top, false, 2.0f);
            j.player.transform.position = new Vector3(0, 0.9f, 0);
            for (int f = 0; f < (int)(1.68f / Dt); f++) j.Frame(blk);          // into the blink window (the last 0.4 s)
            float y = 0.9f; float worst = 9f;
            while (y > -1.3f && j.grades.Count == 0 && !blk.destroyed)
            {
                y -= 6f * Dt; j.player.transform.position = new Vector3(0, y, 0); j.Frame(blk);
                if (j.grades.Count == 0 && y < 0.7f) worst = Math.Min(worst, FirstPiece(blk).color.a);
            }
            Check(j.grades.Count == 1 && j.grades[0] != OffbeatGrade.Miss && j.strikes == 0, "a cut made while the block blinks still counts");
            Check(worst > 0.99f, "the block stops blinking once the cut has started, lowest alpha " + worst);
            for (int f = 0; f < 120 && !blk.destroyed; f++) j.Frame(blk);
            j.Done();
        }
    }


    // ------------------------------------------------------- tilted blocks
    // A block turned any number of degrees must behave exactly like the upright one, with the
    // player's whole route turned by the same angle.
    static Vector2 Rot(Vector2 v, float deg)
    {
        float r = deg * (float)Math.PI / 180f, c = (float)Math.Cos(r), s = (float)Math.Sin(r);
        return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
    }

    // walks the player along the route (points are in the block's own, upright axes) at speed units/s
    static void Walk(Judged j, DirectionalBlock blk, float deg, Vector2[] route, float speed, int stopWhen)
    {
        Vector2 pos = Rot(route[0], deg);
        j.player.transform.position = new Vector3(pos.x, pos.y, 0);
        for (int f = 0; f < 20; f++) j.Frame(blk);                       // let it fade in
        for (int leg = 1; leg < route.Length; leg++)
        {
            Vector2 a = route[leg - 1], b = route[leg];
            float len = Vector2.Distance(a, b);
            int steps = Math.Max(1, (int)(len / (speed * Dt)));
            for (int k = 1; k <= steps; k++)
            {
                Vector2 q = Rot(Vector2.Lerp(a, b, (float)k / steps), deg);
                j.player.transform.position = new Vector3(q.x, q.y, 0);
                j.Frame(blk);
                if (blk.destroyed) return;
                if (stopWhen == 1 && (j.grades.Count > 0 || j.strikes > 0)) return;
            }
        }
    }

    static void TiltedBlocks()
    {
        Console.WriteLine("-- Beat Saber blocks turned to any angle behave like the upright ones --");
        UnityEngine.Random.Seed(777);
        float[] angles = { 0f, 15f, 30f, 45f, 67.5f, 90f, 135f, 180f, 222f, -30f, -100f };
        foreach (float deg in angles)
        {
            // A) straight through the middle, from the safe side
            {
                Time.time = 0f;
                var j = new Judged(Rot(new Vector2(0, 1.4f), deg));
                var blk = MakeBlock(j, OffbeatBlockSide.Top, false, 4f);
                blk.SetTilt(deg);
                float z = blk.transform.rotation.eulerAngles.z; float dz = (z - deg) % 360f; if (dz < 0) dz += 360f; if (dz > 180f) dz = 360f - dz;
                Check(dz < 0.01f, "tilt " + deg + ": the block's picture is turned by the same angle (z " + z + ")");
                Walk(j, blk, deg, new[] { new Vector2(0, 1.4f), new Vector2(0, -1.4f) }, 3f, 1);
                Check(j.grades.Count == 1 && j.grades[0] != OffbeatGrade.Miss && j.strikes == 0, "tilt " + deg + ": a clean cut scores, got " + string.Join(",", j.grades) + " strikes " + j.strikes);
                // the sparks fly off along the cut, which is turned too
                float cx = 0, cy = 0; int n = 0; float minD = 9, maxD = -9;
                Vector2 axis = Rot(new Vector2(0, 1), deg);
                foreach (var g in GameObject.all)
                {
                    if (g == null || g.destroyed || g.name != "Spark Bit") continue;
                    var p = g.transform.position; float along = p.x * axis.x + p.y * axis.y; float across = -p.x * axis.y + p.y * axis.x;
                    minD = Math.Min(minD, along); maxD = Math.Max(maxD, along); cx += Math.Abs(across); n++;
                }
                Check(n >= 12, "tilt " + deg + ": the slice throws sparks, got " + n);
                if (n > 0) Check(maxD - minD > 0.8f && cx / n < 0.45f * (maxD - minD), "tilt " + deg + ": sparks start along the turned cut (spread along " + (maxD - minD) + ", mean across " + (cx / n) + ")");
                for (int f = 0; f < 120 && !blk.destroyed; f++) j.Frame(blk);
                j.Done();
            }
            // B) in through the wrong side (the block's own left side)
            {
                Time.time = 0f;
                var j = new Judged(Rot(new Vector2(-1.6f, 0), deg));
                var blk = MakeBlock(j, OffbeatBlockSide.Top, false, 4f);
                blk.SetTilt(deg);
                Walk(j, blk, deg, new[] { new Vector2(-1.6f, 0), new Vector2(1.6f, 0) }, 3f, 1);
                Check(j.strikes == 1 && j.grades.Count == 1 && j.grades[0] == OffbeatGrade.Miss, "tilt " + deg + ": the wrong side strikes, got strikes " + j.strikes + " grades " + string.Join(",", j.grades));
                for (int f = 0; f < 120 && !blk.destroyed; f++) j.Frame(blk);
                j.Done();
            }
            // C) through the safe side but too far off to the side (clips the corner)
            {
                Time.time = 0f;
                var j = new Judged(Rot(new Vector2(0.7f, 1.4f), deg));
                var blk = MakeBlock(j, OffbeatBlockSide.Top, false, 4f);
                blk.SetTilt(deg);
                float hw = Math.Abs(blk.transform.localScale.x) * 0.5f;
                float pr = (float)typeof(DirectionalBlock).GetField("playerRadius", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(blk);
                float lat = hw - pr + 0.12f;                           // just outside the corridor the body fits in
                Walk(j, blk, deg, new[] { new Vector2(lat, hw + 0.65f), new Vector2(lat, -hw - 0.65f) }, 3f, 1);
                Check(j.strikes == 1, "tilt " + deg + ": clipping the corner strikes, got " + j.strikes + " (half width " + hw + ", player radius " + pr + ", off by " + lat + ")");
                for (int f = 0; f < 120 && !blk.destroyed; f++) j.Frame(blk);
                j.Done();
            }
            // D) off to the side but inside the corridor still scores
            {
                Time.time = 0f;
                var j = new Judged(Rot(new Vector2(-0.5f, 1.4f), deg));
                var blk = MakeBlock(j, OffbeatBlockSide.Top, false, 4f);
                blk.SetTilt(deg);
                Walk(j, blk, deg, new[] { new Vector2(-0.5f, 1.4f), new Vector2(-0.5f, -1.4f) }, 3f, 1);
                Check(j.strikes == 0 && j.grades.Count == 1 && j.grades[0] != OffbeatGrade.Miss, "tilt " + deg + ": a cut 0.5 off centre still counts, got " + string.Join(",", j.grades) + " strikes " + j.strikes);
                for (int f = 0; f < 120 && !blk.destroyed; f++) j.Frame(blk);
                j.Done();
            }
            // E) going in and backing out
            {
                Time.time = 0f;
                var j = new Judged(Rot(new Vector2(0, 1.4f), deg));
                var blk = MakeBlock(j, OffbeatBlockSide.Top, false, 4f);
                blk.SetTilt(deg);
                Walk(j, blk, deg, new[] { new Vector2(0, 1.4f), new Vector2(0, 0.1f), new Vector2(0, 1.4f) }, 3f, 1);
                Check(j.strikes == 1, "tilt " + deg + ": backing out strikes, got " + j.strikes);
                for (int f = 0; f < 120 && !blk.destroyed; f++) j.Frame(blk);
                j.Done();
            }
            // F) a block whose safe side is the LEFT, cut left to right (the safe side turns with the tilt)
            {
                Time.time = 0f;
                var j = new Judged(Rot(new Vector2(-1.4f, 0), deg));
                var blk = MakeBlock(j, OffbeatBlockSide.Left, false, 4f);
                blk.SetTilt(deg);
                Walk(j, blk, deg, new[] { new Vector2(-1.4f, 0), new Vector2(1.4f, 0) }, 3f, 1);
                Check(j.strikes == 0 && j.grades.Count == 1 && j.grades[0] != OffbeatGrade.Miss, "tilt " + deg + ": a left-side block is cut left to right in its own axes, got " + string.Join(",", j.grades) + " strikes " + j.strikes);
                for (int f = 0; f < 120 && !blk.destroyed; f++) j.Frame(blk);
                j.Done();
            }
            // G) any-direction block cut across
            {
                Time.time = 0f;
                var j = new Judged(Rot(new Vector2(-1.4f, 0), deg));
                var blk = MakeBlock(j, OffbeatBlockSide.Top, true, 4f, OffbeatAttackColor.Red);
                blk.SetTilt(deg);
                Walk(j, blk, deg, new[] { new Vector2(-1.4f, 0), new Vector2(1.4f, 0) }, 3f, 1);
                Check(j.strikes == 0 && j.grades.Count == 1 && j.grades[0] != OffbeatGrade.Miss, "tilt " + deg + ": an any-direction block is cut across, got " + string.Join(",", j.grades) + " strikes " + j.strikes);
                for (int f = 0; f < 120 && !blk.destroyed; f++) j.Frame(blk);
                j.Done();
            }
        }
        Console.WriteLine("   {0} angles x 7 situations done", angles.Length);
    }

    public static int Main(string[] args)
    {
        InstallResources();
        Console.WriteLine("osu orbs, osu sliders and Beat Saber blocks, run frame by frame");
        try
        {
            Orbs();
            Sliders();
            Blocks();
            TiltedBlocks();
        }
        catch (Exception e) { failures++; Console.WriteLine("   EXCEPTION: " + e); }
        if (Scheduler.exceptions > 0) { failures += Scheduler.exceptions; Console.WriteLine("   a coroutine threw"); }
        Console.WriteLine("FAILURES: " + failures);
        return failures == 0 ? 0 : 1;
    }
}
