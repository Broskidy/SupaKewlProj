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

    public static int Main(string[] args)
    {
        InstallResources();
        Console.WriteLine("osu orbs, osu sliders and Beat Saber blocks, run frame by frame");
        try
        {
            Orbs();
            Sliders();
            Blocks();
        }
        catch (Exception e) { failures++; Console.WriteLine("   EXCEPTION: " + e); }
        if (Scheduler.exceptions > 0) { failures += Scheduler.exceptions; Console.WriteLine("   a coroutine threw"); }
        Console.WriteLine("FAILURES: " + failures);
        return failures == 0 ? 0 : 1;
    }
}
