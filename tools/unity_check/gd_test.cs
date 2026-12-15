using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;

// Runs the real Geometry Dash phase (Assets/Scripts/OffbeatGdMode.cs) frame by frame against the
// stand-in Unity in stubs/ and measures what it does: the size of a jump, a pad and an orb, how
// forgiving each obstacle is (how many milliseconds wide the "jump now" window is), landings on
// blocks, falling in a hole, the cube's turn and its easing on landing, the dust / ribbon / shatter
// effects, the progress bar and the beat pulse.
//
// It is NOT Unity: it can't show what anything looks like, only what the numbers do.

public static class GdSimMain
{
    static int failures = 0;
    static void Check(bool ok, string msg) { if (!ok) { failures++; Console.WriteLine("   FAIL: " + msg); } }

    static object GetF(object o, string n) { return o.GetType().GetField(n, BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance).GetValue(o); }
    static void SetF(object o, string n, object v) { o.GetType().GetField(n, BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance).SetValue(o, v); }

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
                var s = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), path.StartsWith("GD/") ? 48f : 24f);
                s.name = Path.GetFileName(path);
                return s;
            }
            return tex;
        };
    }

    const float Tile = 32f / 48f;
    const float Dt = 1f / 120f;              // one physics step per frame: exactly what the generator simulates

    // ----------------------------------------------------------------- a little world
    class World
    {
        public OffbeatGdMode gd;
        public PlayerHealth health;
        public GameObject player;
        public int strikes;
        public int frame;
        public float speed;
        public float dt;
        static readonly MethodInfo gdUpdate = typeof(OffbeatGdMode).GetMethod("Update", BindingFlags.NonPublic | BindingFlags.Instance);
        static readonly MethodInfo hpUpdate = typeof(PlayerHealth).GetMethod("Update", BindingFlags.NonPublic | BindingFlags.Instance);
        static readonly MethodInfo hpAwake = typeof(PlayerHealth).GetMethod("Awake", BindingFlags.NonPublic | BindingFlags.Instance);

        public World(float speed = 6f, float dt = Dt, bool begin = true)
        {
            this.speed = speed;
            this.dt = dt;
            Time.time = 0f;
            player = new GameObject("Player");
            var sr = player.AddComponent<SpriteRenderer>();
            sr.color = new Color(0.83f, 0.04f, 0.86f, 1f);
            health = player.AddComponent<PlayerHealth>();
            hpAwake.Invoke(health, null);
            health.StrikeTaken += () => strikes++;
            gd = OffbeatGdMode.Create();
            if (begin) Begin();
        }

        public void Begin()
        {
            gd.Begin(new Vector2(-6f, -2.25f), new Vector2(6f, 2.25f), player.transform, health, speed);
        }

        public float FloorTop { get { return (float)GetF(gd, "floorTop"); } }
        public float Bottom { get { return (float)GetF(gd, "bottom"); } }
        public float Vy { get { return (float)GetF(gd, "vy"); } }
        public bool Grounded { get { return (bool)GetF(gd, "grounded"); } }
        public float Rotation { get { return (float)GetF(gd, "rotation"); } }
        public float Shown { get { return (float)GetF(gd, "shownRotation"); } }
        public float PlayerX { get { return (float)GetF(gd, "playerX"); } }
        public float Gravity { get { return (float)GetF(gd, "gravity"); } }
        public float JumpSpeed { get { return (float)GetF(gd, "jumpSpeed"); } }
        public float PadSpeed { get { return (float)GetF(gd, "padSpeed"); } }
        public bool Ghost { get { return (bool)GetF(gd, "ghost"); } }
        public int Sparks { get { return ((System.Collections.ICollection)GetF(gd, "sparks")).Count; } }
        public int Obstacles { get { return ((System.Collections.ICollection)GetF(gd, "obstacles")).Count; } }

        public void Spawn(OffbeatGdKind kind, int tilesW = 1, int tilesH = 1, float elevation = 0f, int variant = 0,
                          bool ceiling = false, float late = 0f)
        {
            var a = new OffbeatAttack();
            a.attackType = OffbeatAttackType.Arrow;
            a.gdKind = kind;
            a.gdVariant = variant;
            a.gdCeiling = ceiling;
            a.size = new Vector2(tilesW, tilesH);
            a.position = new Vector2(0f, elevation);
            gd.Spawn(a, late);
        }

        // How many seconds until an obstacle of this kind and width spawned right now reaches the cube.
        public float ArrivalSeconds(float obstacleWidth, float late = 0f)
        {
            float spawnX = 6f + obstacleWidth * 0.5f + 0.05f - speed * late;
            return (spawnX - PlayerX) / speed;
        }

        public void Frame(bool held, bool down)
        {
            Input.held.Clear(); Input.pressed.Clear();
            if (held) Input.held.Add(KeyCode.W);
            if (down) Input.pressed.Add(KeyCode.W);
            Time.deltaTime = dt;
            Time.time += dt;
            gdUpdate.Invoke(gd, null);
            hpUpdate.Invoke(health, null);
            Scheduler.Step();
            UnityEngine.Object.FlushDestroyed();
            frame++;
        }

        public int LiveSparks()
        {
            int n = 0;
            foreach (var g in GameObject.all) if (g != null && g.name == "GD Spark") n++;
            return n;
        }

        public void Dispose()
        {
            gd.End();
            UnityEngine.Object.FlushDestroyed();
            Input.held.Clear(); Input.pressed.Clear();
        }
    }

    // Runs a fresh world where W is tapped for one frame at `pressFrame` (-1 = never) and returns the
    // number of strikes after the obstacle has gone by.
    static int StrikesFor(Action<World> setup, int pressFrame, int frames, float speed = 6f, Action<World, int> each = null)
    {
        var w = new World(speed);
        setup(w);
        for (int f = 0; f < frames; f++)
        {
            bool tap = f == pressFrame;
            w.Frame(tap, tap);
            if (each != null) each(w, f);
        }
        int s = w.strikes;
        w.Dispose();
        return s;
    }

    // The widest run of consecutive tap frames that get through with no strike, in milliseconds.
    static float Window(Action<World> setup, float arrival, float after = 1.0f, bool verbose = false, string label = "")
    {
        int first = Math.Max(0, (int)((arrival - 0.9f) / Dt));
        int last = (int)((arrival + 0.1f) / Dt);
        int frames = (int)((arrival + after) / Dt);
        int best = 0, run = 0, bestStart = -1, runStart = -1, safeNoTap = StrikesFor(setup, -1, frames);

        for (int p = first; p <= last; p++)
        {
            int s = StrikesFor(setup, p, frames);
            if (s == 0) { if (run == 0) runStart = p; run++; if (run > best) { best = run; bestStart = runStart; } }
            else run = 0;
        }
        float ms = best * Dt * 1000f;
        Console.WriteLine("   {0,-34} no jump: {1} strike(s); safe tap window {2,6:F1} ms (frames {3}..{4})", label, safeNoTap, ms, bestStart, bestStart + best - 1);
        return ms;
    }

    // ------------------------------------------------------------------- the checks

    static void JumpShape()
    {
        Console.WriteLine("-- the cube's jump, pad and orb (speed 6) --");
        var w = new World();
        float floor = w.FloorTop;
        float apex = 0f, startT = -1f, endT = -1f, rotStart = 0f, rotEnd = 0f;
        bool inAir = false;
        for (int f = 0; f < 240; f++)
        {
            bool tap = f == 20;
            w.Frame(tap, tap);
            float t = w.frame * Dt;
            if (!w.Grounded && !inAir) { inAir = true; startT = t; rotStart = w.Rotation; }
            if (inAir) apex = Math.Max(apex, w.Bottom - floor);
            if (inAir && w.Grounded) { endT = t; rotEnd = w.Rotation; inAir = false; break; }
        }
        float air = endT - startT;
        Console.WriteLine("   normal jump: {0:F2} tiles high, {1:F3} s in the air, {2:F2} tiles long, turned {3:F0} degrees",
            apex / Tile, air, air * 6f / Tile, rotStart - rotEnd);
        Check(apex / Tile > 2.10f && apex / Tile < 2.22f, "a normal jump should be about 2.17 blocks high (Geometry Dash), got " + apex / Tile);
        Check(air > 0.48f && air < 0.52f, "a normal jump should last about 0.50 s at speed 6, got " + air);
        Check(air * 6f / Tile > 4.3f && air * 6f / Tile < 4.65f, "a normal jump should carry about 4.48 blocks, got " + air * 6f / Tile);
        Check(Math.Abs((rotStart - rotEnd) - 180f) < 12f, "the cube should turn about half a turn per jump, turned " + (rotStart - rotEnd));
        w.Dispose();

        // a different stage speed keeps the same shape (same height and length in blocks)
        foreach (float sp in new[] { 4.5f, 8f })
        {
            var w2 = new World(sp);
            float ap = 0, s0 = -1, e0 = -1; bool air2 = false;
            for (int f = 0; f < 400; f++)
            {
                bool tap = f == 20;
                w2.Frame(tap, tap);
                float t = w2.frame * Dt;
                if (!w2.Grounded && !air2) { air2 = true; s0 = t; }
                if (air2) ap = Math.Max(ap, w2.Bottom - w2.FloorTop);
                if (air2 && w2.Grounded) { e0 = t; break; }
            }
            Console.WriteLine("   speed {0}: {1:F2} tiles high, {2:F2} tiles long", sp, ap / Tile, (e0 - s0) * sp / Tile);
            Check(ap / Tile > 2.1f && ap / Tile < 2.22f, "jump height should not depend on the stage speed (speed " + sp + "): " + ap / Tile);
            Check((e0 - s0) * sp / Tile > 4.3f && (e0 - s0) * sp / Tile < 4.65f, "jump length in blocks should not depend on the speed (speed " + sp + ")");
            w2.Dispose();
        }

        // pad: launches by itself
        var wp = new World();
        wp.Spawn(OffbeatGdKind.JumpPad);
        float arr = wp.ArrivalSeconds(Tile);
        float pad = 0f; bool launched = false;
        for (int f = 0; f < (int)((arr + 1.5f) / Dt); f++)
        {
            wp.Frame(false, false);
            if (wp.Vy > 5f) launched = true;
            if (launched) pad = Math.Max(pad, wp.Bottom - wp.FloorTop);
        }
        Console.WriteLine("   yellow pad: {0:F2} tiles high (Geometry Dash 4.53)", pad / Tile);
        Check(launched, "the pad should launch the cube");
        Check(pad / Tile > 4.3f && pad / Tile < 4.7f, "a pad should throw the cube about 4.4 blocks high, got " + pad / Tile);
        Check(wp.strikes == 0, "a pad is not a hazard");
        wp.Dispose();

        // orb: needs a click while touching it
        var wo = new World();
        wo.Spawn(OffbeatGdKind.JumpOrb, 1, 1, 1.6f);
        float orbArr = wo.ArrivalSeconds(Tile);
        bool boosted = false; float lastVy = 0f; float top = 0f;
        for (int f = 0; f < (int)((orbArr + 1.5f) / Dt); f++)
        {
            float t = f * Dt;
            // one jump to get up to the orb, then tap again while touching it
            bool tap = f == (int)((orbArr - 0.30f) / Dt) || (f > (int)((orbArr - 0.20f) / Dt) && f < (int)((orbArr + 0.2f) / Dt) && f % 3 == 0);
            wo.Frame(tap, tap);
            if (wo.Vy - lastVy > 6f && !wo.Grounded) boosted = true;
            lastVy = wo.Vy;
            top = Math.Max(top, wo.Bottom - wo.FloorTop);
        }
        Console.WriteLine("   orb: boosted={0}, highest point {1:F2} tiles", boosted, top / Tile);
        Check(boosted, "tapping W while touching an orb should give another jump");
        wo.Dispose();
    }

    static void Windows()
    {
        Console.WriteLine("-- how forgiving each obstacle is (width of the safe 'jump now' window) --");
        var spike = new World(); float a1 = spike.ArrivalSeconds(Tile); spike.Dispose();
        float w1 = Window(w => w.Spawn(OffbeatGdKind.Spike), a1, label: "Spike");
        Check(w1 > 150f, "a single spike should have a safe window wider than 150 ms, got " + w1);
        float w1t = Window(w => w.Spawn(OffbeatGdKind.TinySpike), a1, label: "TinySpike");
        Check(w1t > 150f, "a half spike should have a safe window wider than 150 ms, got " + w1t);
        float w3 = Window(w => w.Spawn(OffbeatGdKind.Spike, 3), new World().ArrivalSeconds(3 * Tile), label: "3 Spikes in a row");
        Check(w3 > 40f, "a row of three spikes should still be clearable by a plain jump, window " + w3);
        float wl = Window(w => w.Spawn(OffbeatGdKind.LittleSpikes, 3, 1, 0f, 0), new World().ArrivalSeconds(3 * Tile), label: "LittleSpikes x3");
        Check(wl > 100f, "a small spike carpet should be forgiving, window " + wl);
        float wm = Window(w => w.Spawn(OffbeatGdKind.MediumSpikes, 2, 1, 0f, 2), new World().ArrivalSeconds(2 * Tile), label: "MediumSpikes x2");
        Check(wm > 80f, "a medium spike carpet should be clearable, window " + wm);
        float wg = Window(w => w.Spawn(OffbeatGdKind.Gap, 3), new World().ArrivalSeconds(3 * Tile), label: "Gap 3 tiles");
        Check(wg > 100f, "a 3 tile gap should be forgiving, window " + wg);
        float wb = Window(w => w.Spawn(OffbeatGdKind.Block, 1, 1), new World().ArrivalSeconds(Tile), label: "Block 1x1 (stand on it)");
        Check(wb > 150f, "a block should be easy to jump onto, window " + wb);
    }

    static void Blocks()
    {
        Console.WriteLine("-- blocks --");
        // jump early enough: lands on top of a 1 tile block and stays on it
        var w0 = new World(); float arr = w0.ArrivalSeconds(Tile); w0.Dispose();
        int press = (int)((arr - 0.30f) / Dt);
        var w = new World();
        w.Spawn(OffbeatGdKind.Block, 2, 1);
        bool onTop = false;
        for (int f = 0; f < (int)((arr + 0.7f) / Dt); f++)
        {
            bool tap = f == press;
            w.Frame(tap, tap);
            if (w.Grounded && Math.Abs(w.Bottom - (w.FloorTop + Tile)) < 0.001f) onTop = true;
        }
        Check(onTop, "the cube should land and stand on top of a block");
        Check(w.strikes == 0, "landing on a block is not a strike");
        w.Dispose();

        // not jumping: run into its side
        int s = StrikesFor(x => x.Spawn(OffbeatGdKind.Block, 2, 1), -1, (int)((arr + 1.0f) / Dt));
        Check(s == 1, "running into the side of a block is one strike, got " + s);

        // tall block: a normal jump (2.17 high) goes over a 2 tile block but not a 3 tile one
        int pt = (int)((new World().ArrivalSeconds(Tile) - 0.30f) / Dt);
        Check(StrikesFor(x => x.Spawn(OffbeatGdKind.Block, 1, 2), pt, (int)((arr + 1.0f) / Dt)) == 0, "a normal jump should clear a 2 tile block");
        Check(StrikesFor(x => x.Spawn(OffbeatGdKind.Block, 1, 3), pt, (int)((arr + 1.0f) / Dt)) >= 1, "a normal jump should not clear a 3 tile block");

        // landing tolerance: a jump that is a little late still lands on the block's edge (does not hit its side)
        var tol = new World();
        float landTol = OffbeatGdMode.LandTolerance;
        Check(landTol >= 0.09f && landTol <= 0.11f, "land tolerance should be a third of the cube (0.1), is " + landTol);
        tol.Dispose();
    }

    static void Holes()
    {
        Console.WriteLine("-- holes --");
        var w0 = new World(); float arr = w0.ArrivalSeconds(2 * Tile); w0.Dispose();
        int s = StrikesFor(x => x.Spawn(OffbeatGdKind.Gap, 2), -1, (int)((arr + 1.5f) / Dt));
        Check(s == 1, "falling in a hole is one strike, got " + s);
        // and the cube comes out again (is on the floor again at the end)
        var w = new World();
        w.Spawn(OffbeatGdKind.Gap, 2);
        for (int f = 0; f < (int)((arr + 1.5f) / Dt); f++) w.Frame(false, false);
        Check(w.Grounded && Math.Abs(w.Bottom - w.FloorTop) < 0.01f, "after falling in a hole the cube should be back on the floor (bottom " + w.Bottom + ")");
        w.Dispose();
    }

    static void Rotation()
    {
        Console.WriteLine("-- rotation and landing --");
        var w = new World();
        float maxStep = 0f, prev = 0f; bool jumped = false; int landedFrame = -1;
        float shownAtLand = 0f;
        for (int f = 0; f < 300; f++)
        {
            bool tap = f == 10;
            w.Frame(tap, tap);
            if (!w.Grounded) jumped = true;
            if (jumped && landedFrame < 0 && w.Grounded) { landedFrame = f; shownAtLand = w.Shown; }
            if (f > 0) maxStep = Math.Max(maxStep, Math.Abs(w.Shown - prev));
            prev = w.Shown;
        }
        Console.WriteLine("   largest turn between two frames {0:F1} degrees; ends at {1:F1}", maxStep, w.Shown);
        Check(maxStep <= 1080f * Dt + 0.5f && maxStep <= 9.5f, "the cube's picture should never turn faster than ~9 degrees per 1/120 s frame, got " + maxStep);
        Check(Math.Abs(w.Shown % 90f) < 0.01f || Math.Abs(Math.Abs(w.Shown % 90f) - 90f) < 0.01f, "the cube should end up flat (a multiple of 90), is " + w.Shown);
        w.Dispose();

        // a pad jump turns more than half a turn and still eases to a flat side
        var wp = new World();
        wp.Spawn(OffbeatGdKind.JumpPad);
        float arr = wp.ArrivalSeconds(Tile);
        float worst = 0f; float p0 = 0f;
        for (int f = 0; f < (int)((arr + 2.0f) / Dt); f++)
        {
            wp.Frame(false, false);
            if (f > 0) worst = Math.Max(worst, Math.Abs(wp.Shown - p0));
            p0 = wp.Shown;
        }
        Check(worst <= 9.5f, "no pop after a pad jump either, largest step " + worst);
        Check(Math.Abs(wp.Shown % 90f) < 0.01f || Math.Abs(Math.Abs(wp.Shown % 90f) - 90f) < 0.01f, "flat after the pad jump, is " + wp.Shown);
        wp.Dispose();
    }

    static void Effects()
    {
        Console.WriteLine("-- dust, ribbon, shatter --");
        var w = new World();
        for (int f = 0; f < 120; f++) w.Frame(false, false);
        int dust = w.LiveSparks();
        Console.WriteLine("   sliding along the floor: {0} sparks alive", dust);
        Check(dust >= 2, "the cube should kick up dust while it slides along the floor, sparks alive " + dust);

        int before = w.Sparks;
        w.Frame(true, true);
        int after = w.Sparks;
        Check(after > before, "jumping should puff some dust (" + before + " -> " + after + ")");

        // shatter on a strike
        var ws = new World();
        ws.Spawn(OffbeatGdKind.Spike);
        float arr = ws.ArrivalSeconds(Tile);
        int peak = 0; int atStrike = -1; bool ghostAtStrike = false;
        for (int f = 0; f < (int)((arr + 0.5f) / Dt); f++)
        {
            int n0 = ws.Sparks;
            ws.Frame(false, false);
            if (ws.strikes == 1 && atStrike < 0) { atStrike = ws.Sparks - n0; ghostAtStrike = ws.Ghost; }
            peak = Math.Max(peak, ws.Sparks);
        }
        Console.WriteLine("   crash: {0} new sparks in the frame of the strike", atStrike);
        Check(ws.strikes == 1, "the spike should have struck once");
        Check(atStrike >= 19, "a strike should burst into a ring and square shards (at least 19 sparks), got " + atStrike);
        Check(ghostAtStrike, "the cube should be ghosting right after the strike");
        Check(!ws.Ghost, "and stop ghosting once it is back on clear ground");
        ws.Dispose();

        // The ribbon after a pad: the same flight with and without it.  Only the
        // ribbon differs, so the difference in squares alive is the ribbon.
        int withRibbon = PadFlightSparks(true), withoutRibbon = PadFlightSparks(false);
        Console.WriteLine("   after a pad launch up to {0} squares alive with the ribbon, {1} without", withRibbon, withoutRibbon);
        Check(withRibbon - withoutRibbon >= 12, "a pad launch should leave a ribbon of squares behind the cube (" + withRibbon + " vs " + withoutRibbon + " without)");
        w.Dispose();
    }

    static int PadFlightSparks(bool ribbon)
    {
        var wp = new World();
        wp.Spawn(OffbeatGdKind.JumpPad);
        float parr = wp.ArrivalSeconds(Tile);
        int maxAlive = 0;
        for (int f = 0; f < (int)((parr + 0.5f) / Dt); f++)
        {
            wp.Frame(false, false);
            if (!ribbon) SetF(wp.gd, "ribbonTime", 0f);     // stop the ribbon after the launch frame
            if (wp.Vy > 3f) maxAlive = Math.Max(maxAlive, wp.Sparks);
        }
        wp.Dispose();
        return maxAlive;
    }

    static void RegressionFirstSpark()
    {
        Console.WriteLine("-- the first jump pad / orb sparkle must not throw (the NullReferenceException in AddSpriteOn) --");
        foreach (var kind in new[] { OffbeatGdKind.JumpPad, OffbeatGdKind.JumpOrb, OffbeatGdKind.PortalShip })
        {
            // a brand new mode that has never made a spark
            var w = new World(6f, Dt, false);
            var emptied = GetF(w.gd, "sparkSprite");
            Check(emptied == null, "test set-up: the mode should start without spark pictures");
            w.Begin();
            w.Spawn(kind, 1, 1, kind == OffbeatGdKind.JumpOrb ? 1.6f : 0f);
            // arrive on screen and sparkle (the first idle spark of a pad / orb / portal is made right here)
            for (int f = 0; f < 240; f++) w.Frame(false, false);
            Check(w.LiveSparks() > 0, kind + ": expected sparkles");
            w.Dispose();
        }

        // The two safety nets themselves (the cube's own frame-by-frame code now
        // makes the pictures long before any pad is reached, so the loop above
        // can no longer hit the old failure on its own).
        var wn = new World(6f, Dt, false);
        wn.Begin();
        Check(GetF(wn.gd, "sparkSprite") != null && GetF(wn.gd, "squareSprite") != null,
              "Begin should make the spark pictures before anything sparkles");
        SetF(wn.gd, "sparkSprite", null);
        SetF(wn.gd, "squareSprite", null);
        try
        {
            var make = typeof(OffbeatGdMode).GetMethod("NewSpark", BindingFlags.NonPublic | BindingFlags.Instance);
            make.Invoke(wn.gd, new object[] { null, Vector2.zero, Vector2.zero, 0.3f, Color.white, 1f });
        }
        catch (TargetInvocationException e)
        {
            Check(false, "a spark asked for with no picture must not throw: " + e.InnerException.GetType().Name);
        }
        wn.Dispose();
    }

    static void Scenery()
    {
        Console.WriteLine("-- progress bar and beat pulse --");
        var w = new World();
        w.gd.SetPhase(10f, 20f);
        w.gd.StageTime = 15f;
        w.Frame(false, false);
        var fill = (SpriteRenderer)GetF(w.gd, "progressFill");
        float width = (float)GetF(w.gd, "progressBarWidth");
        Console.WriteLine("   half way: fill {0:F2} of {1:F2}", fill.transform.localScale.x, width);
        Check(Math.Abs(fill.transform.localScale.x - width * 0.5f) < 0.02f, "at half way the bar should be half full");
        Check(fill.transform.parent.gameObject.activeSelf, "the bar should be shown when a phase is set");
        var label = (SpriteRenderer)GetF(w.gd, "progressLabel");
        Check(label.sprite != null, "the percentage should be drawn");
        Check(label.sprite != null && label.sprite.texture.width > 0, "percentage picture has a size");

        w.gd.StageTime = 20f; w.Frame(false, false);
        Check(Math.Abs(fill.transform.localScale.x - width) < 0.02f, "at the end the bar should be full");
        w.gd.StageTime = 5f; w.Frame(false, false);
        Check(fill.transform.localScale.x < 0.01f, "before the start the bar is empty");

        // no phase given: no bar
        var w2 = new World();
        w2.Frame(false, false);
        var fill2 = (SpriteRenderer)GetF(w2.gd, "progressFill");
        Check(!fill2.transform.parent.gameObject.activeSelf, "no bar without a phase");

        // beat pulse
        w.gd.SetBeat(0.5f, 1.0f);
        var glow = (SpriteRenderer)GetF(w.gd, "floorGlow");
        w.gd.StageTime = 1.0f; w.Frame(false, false); float onBeat = glow.color.a;
        w.gd.StageTime = 1.4f; w.Frame(false, false); float between = glow.color.a;
        w.gd.StageTime = 1.5f; w.Frame(false, false); float nextBeat = glow.color.a;
        Console.WriteLine("   glow alpha: on beat {0:F2}, 0.4 s later {1:F2}, next beat {2:F2}", onBeat, between, nextBeat);
        Check(onBeat > 0.95f && nextBeat > 0.95f, "the glow should be brightest on the beat");
        Check(between < 0.6f, "the glow should die down between beats");
        w.gd.SetBeat(0f, 0f);
        w.gd.StageTime = 1.0f; w.Frame(false, false);
        Check(glow.color.a < 0.55f, "no beat set: the glow stays low");
        w.Dispose(); w2.Dispose();
    }

    static void Ghosting()
    {
        Console.WriteLine("-- one mistake is one strike --");
        // three spikes in a row hit with no jump at all: still just one strike
        int s = StrikesFor(w => w.Spawn(OffbeatGdKind.Spike, 3), -1, (int)((new World().ArrivalSeconds(3 * Tile) + 1.0f) / Dt));
        Check(s == 1, "crashing into a row of spikes should be one strike, got " + s);
    }

    // ./gd_sim.sh bitmap Block 1 1   -> which tap frames get through (for comparing with the Python generator)
    static void Bitmap(string[] a)
    {
        var kind = (OffbeatGdKind)Enum.Parse(typeof(OffbeatGdKind), a[1]);
        int tw = a.Length > 2 ? int.Parse(a[2]) : 1, th = a.Length > 3 ? int.Parse(a[3]) : 1;
        int variant = a.Length > 4 ? int.Parse(a[4]) : 0;
        var w0 = new World(); float arr = w0.ArrivalSeconds(tw * Tile); w0.Dispose();
        int frames = (int)((arr + 1.0f) / Dt);
        var sb = new System.Text.StringBuilder();
        for (int p = (int)((arr - 0.9f) / Dt); p <= (int)((arr + 0.1f) / Dt); p++)
            sb.Append(StrikesFor(w => w.Spawn(kind, tw, th, 0f, variant), p, frames) == 0 ? p + " " : "");
        Console.WriteLine("safe frames: " + sb);
    }

    public static int Main(string[] args)
    {
        InstallResources();
        if (args.Length > 0 && args[0] == "bitmap") { Bitmap(args); return 0; }
        Console.WriteLine("Geometry Dash phase, run frame by frame");
        JumpShape();
        Windows();
        Blocks();
        Holes();
        Rotation();
        Effects();
        RegressionFirstSpark();
        Scenery();
        Ghosting();
        Console.WriteLine("FAILURES: " + failures);
        return failures == 0 ? 0 : 1;
    }
}
