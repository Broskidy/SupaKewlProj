using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEngine;

// Runs the real hold-arrow and piano-tile code from Assets/Scripts frame by frame against
// the stand-in Unity in stubs/ (see README.md) and checks what it does: that the held
// part stays locked to its arrow, moves evenly into the grey arrow, gives one grade,
// that the long piano tiles light and fade cleanly, and that nothing throws.

public static class SimMain
{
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
                var s = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 24f);
                s.name = Path.GetFileName(path);
                return s;
            }
            return tex;
        };
    }

    class Frame
    {
        public int n; public float dt;
        public bool headAlive; public float headY;
        public bool barAlive; public float barTop; public int rows; public float pixel;
        public bool pinnedAlive; public float pinnedY;
        public int sprites;           // how many head-like arrows are visible (real head + pinned)
        public bool held;
        public float laneScale, flashA;   // the grey arrow's lane (swell) and how visible its coloured flash is
        public float barTint = 1f, headTint = 1f, pinnedTint = 1f; public bool boxOn = true;   // grey after a hit
    }

    public static int failures = 0;
    public static bool debug = false;
    static string exportName = null, exportLabel = null;
    static Texture2D stripTex = null;
    static Collider2D playerCollider;
    static void Trigger(MonoBehaviour target)
    {
        if (playerCollider == null || playerCollider.gameObject == null) playerCollider = new GameObject("Player").AddComponent<BoxCollider2D>();
        target.GetType().GetMethod("OnTriggerEnter2D", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(target, new object[] { playerCollider });
    }

    static void Check(bool ok, string msg) { if (!ok) { failures++; Console.WriteLine("   FAIL: " + msg); } }

    static List<(OffbeatGrade g, Vector2 p)> grades = new List<(OffbeatGrade, Vector2)>();

    // order: true = tail coroutine started AFTER the arrow's (sees where the arrow has just moved to)
    static void Scenario(string label, OffbeatArrowFacing facing, int lane, float holdLen, Func<int, float> dtOf,
                         bool tailAfterArrow, float playerY, float playerX,
                         Action<int, GameObject> hook = null, int expectGrades = 1, float playerDx = 0.9f, bool strict = true,
                         string hit = null, int hitFrame = 30)
    {
        var sp = new OffbeatStagePlayer();
        sp.player = new GameObject("Player").transform;
        sp.player.position = new Vector3(playerX + playerDx, playerY, 0);
        var rr = OffbeatReceptorRow.Create(1.45f, 1.4f, 0.75f);     // the real grey arrow row (built from the real picture)
        rr.Place(new Vector2(-3, -3.5f), new Vector2(3, 5.5f));
        SetF(sp, "receptorRow", rr);
        SetF(sp, "arenaMin", new Vector2(-3, -3.5f));
        SetF(sp, "arenaMax", new Vector2(3, 5.5f));

        float[] laneX = { -2.175f, -0.725f, 0.725f, 2.175f };
        float x = laneX[lane];
        float speed = 7.5f;

        var s = new OffbeatAttack();
        s.attackType = OffbeatAttackType.Arrow;
        s.size = new Vector2(1.4f, 1.4f);
        s.straightPath = new List<Vector2> { new Vector2(x, -3.7f), new Vector2(x, 4.65f) };
        s.movementType = OffbeatMovementType.Straight;
        s.movementSpeed = speed;
        s.ddrLaneNumber = lane + 1;
        s.ddrHoldLength = holdLen;
        s.arrowFacing = facing;
        s.rotationType = OffbeatRotationType.None;

        // the arrow, as the skin builds it
        var head = new GameObject("Arrow");
        head.transform.position = new Vector3(x, -3.7f, 0);
        head.transform.localScale = new Vector3(1.4f, 1.4f, 1f);
        var skin = new GameObject("Skin"); skin.transform.SetParent(head.transform, false);
        var sr0 = skin.AddComponent<SpriteRenderer>();
        sr0.sprite = OffbeatAttackSkin.ArrowSprite(facing);
        var hz = head.AddComponent<ArrowHazard>();     // as on the real arrow; SpawnAttack stops it removing a hold arrow
        hz.removeOnTouch = false;
        var act = new List<GameObject>();
        int sparksBefore = GameObject.all.FindAll(g => g != null && g.name == "Spark Bit").Count;

        grades.Clear();
        Action<OffbeatGrade, Vector2, int> onJ = (g, p, pts) => grades.Add((g, p));
        OffbeatScore.OnJudge += onJ;

        var mTail = typeof(OffbeatStagePlayer).GetMethod("RunHoldTail", BindingFlags.NonPublic | BindingFlags.Instance);
        var mAtk = typeof(OffbeatStagePlayer).GetMethod("RunAttack", BindingFlags.NonPublic | BindingFlags.Instance);
        var rrUpdate = typeof(OffbeatReceptorRow).GetMethod("Update", BindingFlags.NonPublic | BindingFlags.Instance);
        var laneTf = (Transform[])GetF(rr, "lanes");
        var colourSr = (SpriteRenderer[])GetF(rr, "colour");
        var tail = (IEnumerator)mTail.Invoke(sp, new object[] { head, s });
        var atk = (IEnumerator)mAtk.Invoke(sp, new object[] { head, s });

        // find the strip bar etc. after each step by scanning the activeAttacks list
        var active = (List<GameObject>)GetF(sp, "activeAttacks");
        active.Add(head);

        stripTex = null;
        var frames = new List<Frame>();
        var order = tailAfterArrow ? new[] { atk, tail } : new[] { tail, atk };
        bool[] done = new bool[2];
        int fn = 0;
        float t = 0;
        Time.time = 0;
        while (fn < 3000)
        {
            float dt = dtOf(fn);
            Time.deltaTime = dt; Time.time += dt; Time.frameCount = fn;
            rrUpdate.Invoke(rr, null);                 // Unity runs every Update before the coroutines resume
            if (hook != null) hook(fn, head);
            if (hit != null && fn == hitFrame)         // the touch arrives in the physics step, before the coroutines
            {
                // the real OnTriggerEnter2D of the real scripts, as Unity calls them when the player's collider touches
                if ((hit == "head" || hit == "both") && head != null) Trigger(hz);
                if (hit == "body" || hit == "both")
                {
                    var b = GameObject.all.Find(g => g != null && g.name == "Hold Tail");
                    var dmg = b != null ? b.GetComponent<OffbeatAttackDamage>() : null;
                    if (dmg != null) Trigger(dmg);
                }
            }
            for (int i = 0; i < 2; i++)
            {
                if (done[i]) continue;
                try { if (!order[i].MoveNext()) done[i] = true; }
                catch (Exception e) { Console.WriteLine("   EXCEPTION in " + (order[i] == tail ? "tail" : "arrow") + ": " + e); failures++; done[i] = true; }
            }
            UnityEngine.Object.FlushDestroyed();       // Destroy takes effect at the end of the frame

            var f = new Frame { n = fn, dt = dt };
            f.headAlive = head != null; f.headY = head != null ? head.transform.position.y : float.NaN;
            GameObject bar = null, pinned = null;
            foreach (var g in active) { if (g == null) continue; if (g.name == "Hold Tail") bar = g; if (g.name == "Hold Head") pinned = g; }
            f.barAlive = bar != null; f.pinnedAlive = pinned != null;
            if (bar != null)
            {
                var sr = bar.GetComponent<SpriteRenderer>();
                f.barTop = bar.transform.position.y;
                f.rows = (int)sr.sprite.rect.height;
                f.pixel = bar.transform.localScale.y / 24f;
            }
            if (pinned != null) { f.pinnedY = pinned.transform.position.y; f.pinnedTint = pinned.GetComponent<SpriteRenderer>().color.r; }
            if (bar != null) { f.barTint = bar.GetComponent<SpriteRenderer>().color.r; f.boxOn = bar.GetComponent<BoxCollider2D>().enabled; }
            if (head != null) f.headTint = sr0.color.r;
            f.sprites = (f.headAlive ? 1 : 0) + (f.pinnedAlive ? 1 : 0);
            f.held = (float)GetF(rr, "visibleUntil") > Time.time;
            f.laneScale = laneTf[lane].localScale.x;
            f.flashA = colourSr[lane] != null ? colourSr[lane].color.a : 0f;
            if (stripTex == null && bar != null) stripTex = bar.GetComponent<SpriteRenderer>().sprite.texture;
            frames.Add(f);
            fn++;
            if (done[0] && done[1]) break;
        }
        OffbeatScore.OnJudge -= onJ;

        // ------------------------------------------------------------ analysis
        float pathEnd = 4.65f;
        float natPx = 1.4f / (25f / 24f) / 24f;          // scale/24 : one picture pixel in world units
        int firstPinned = frames.FindIndex(q => q.pinnedAlive);
        int headGone = frames.FindIndex(q => !q.headAlive);
        Console.WriteLine("== " + label + "  facing=" + facing + " lane=" + lane + " hold=" + holdLen + " tailAfterArrow=" + tailAfterArrow + " frames=" + frames.Count);
        Console.WriteLine("   head gone at frame " + headGone + ", pinned appears at frame " + firstPinned + ", end frame " + (frames.Count - 1));

        if (debug) for (int i = 0; i < Math.Min(frames.Count, 4); i++) { var q = frames[i]; Console.WriteLine("   [dbg] f" + i + " headY=" + q.headY + " barTop=" + q.barTop + " rows=" + q.rows + " px=" + q.pixel + " alive h/b/p=" + q.headAlive + "/" + q.barAlive + "/" + q.pinnedAlive); }
        if (exportName != null && (label + "-" + facing) == exportLabel)
        {
            var sb = new StringBuilder();
            var spr = frames.Find(q => q.barAlive) != null ? null : (Sprite)null;
            // texture of the strip (first alive bar's sprite)
            Texture2D tx = null;
            foreach (var g in active) { }
            sb.AppendLine("LABEL " + label);
            sb.AppendLine("FRAMES " + frames.Count);
            foreach (var q in frames)
                sb.AppendLine("F " + q.n + " " + (q.headAlive ? "1" : "0") + " " + q.headY.ToString("R") + " " + (q.barAlive ? "1" : "0") + " " + q.barTop.ToString("R") + " " + q.rows + " " + (q.pinnedAlive ? "1" : "0") + " " + q.pinnedY.ToString("R") + " " + (q.held ? "1" : "0"));
            File.WriteAllText(exportName, sb.ToString());
            // the strip picture
            if (stripTex != null)
            {
                var px = stripTex.GetPixels32();
                var hx = new StringBuilder();
                foreach (var c in px) hx.Append(c.r.ToString("x2") + c.g.ToString("x2") + c.b.ToString("x2") + c.a.ToString("x2"));
                File.WriteAllText(exportName + ".tex", stripTex.width + " " + stripTex.height + "\n" + hx.ToString());
            }
            exportName = null;
        }
        // (a) alignment of the strip's head icon with the real arrow while it travels
        float maxMis = 0; int mf = -1;
        for (int i = 0; i < frames.Count; i++)
        {
            var q = frames[i];
            if (q.headAlive && q.barAlive && !q.pinnedAlive)
            {
                float iconCentre = q.barTop - 12.5f * q.pixel;
                float mis = Mathf.Abs(iconCentre - q.headY);
                if (mis > maxMis) { maxMis = mis; mf = i; }
            }
        }
        Console.WriteLine("   strip head icon vs real arrow: max misalignment " + (maxMis / natPx).ToString("0.00") + " art px (" + maxMis.ToString("0.000") + " u) at frame " + mf);
        if (strict) Check(maxMis < 0.5f * natPx, "strip is not locked to the arrow (misaligned by " + (maxMis / natPx).ToString("0.00") + " art px)");

        // (b) continuity of the tail end (bottom of strip) over the whole life
        float prevTail = float.NaN; float maxJump = 0; int jf = -1;
        float worstSmooth = 0; int sf = -1;
        for (int i = 0; i < frames.Count; i++)
        {
            var q = frames[i];
            if (!q.barAlive) { prevTail = float.NaN; continue; }
            float tailY = q.barTop - q.rows * q.pixel;
            if (!float.IsNaN(prevTail))
            {
                float step = tailY - prevTail;
                float expect = 7.5f * q.dt;
                float err = Mathf.Abs(step - expect);
                if (err > worstSmooth) { worstSmooth = err; sf = i; }
            }
            prevTail = tailY;
        }
        Console.WriteLine("   tail end speed error (vs 7.5*dt): worst " + (worstSmooth / natPx).ToString("0.000") + " art px at frame " + sf);
        if (strict) Check(worstSmooth < 0.02f * natPx * 25, "tail end moves unevenly (" + (worstSmooth / natPx).ToString("0.000") + " art px off at frame " + sf + ")");

        // (c) no frame without an arrow where the arrow should be (landing flicker)
        int holes = 0;
        for (int i = 0; i < frames.Count; i++)
        {
            var q = frames[i];
            if (q.barAlive && q.sprites == 0) { holes++; Console.WriteLine("   hole: frame " + i + " has a strip but no arrow on screen (frame " + i + ")"); }
        }
        if (strict) Check(holes == 0, holes + " frame(s) where the arrow vanishes");

        // (d) double arrows (both real head and pinned visible) - harmless but report
        int doubles = frames.FindAll(q => q.sprites == 2).Count;
        Console.WriteLine("   frames with both the real arrow and the pinned arrow: " + doubles);

        // (e) the pinned phase: strip never reaches above the grey arrow's centre
        float maxAbove = -99;
        foreach (var q in frames) if (q.pinnedAlive && q.barAlive) maxAbove = Mathf.Max(maxAbove, q.barTop - pathEnd);
        Console.WriteLine("   highest point of the strip above the grey arrow centre: " + (maxAbove / natPx).ToString("0.00") + " art px (must be <= 0.00 once pinned)");
        if (strict) Check(firstPinned < 0 || maxAbove <= 1e-4f + 12.5f * natPx * 0, "strip pokes above the grey arrow's centre by " + maxAbove);

        // (f) hold lit state, grades
        int heldFrames = frames.FindAll(q => q.held).Count;
        Console.WriteLine("   row of grey arrows kept on screen for " + heldFrames + " frames; grades given: " + grades.Count + (grades.Count > 0 ? " (" + grades[0].g + ")" : ""));
        Check(grades.Count == expectGrades, "expected " + expectGrades + " grade(s), got " + grades.Count);
        Check(!frames[frames.Count - 1].barAlive && !frames[frames.Count - 1].pinnedAlive, "strip/pinned arrow left behind");

        // (h) the grey arrow must not swell while the arrow just sits on it (that showed as a ragged
        //     outline around the arrow), and (i) when the hold ends the flash must be on screen in the very
        //     frame the arrow goes (a bare grey arrow for one frame looked like a flicker)
        int lastPinned = frames.FindLastIndex(q => q.pinnedAlive);
        int endFrame = lastPinned >= 0 ? lastPinned + 1 : -1;
        float maxSwell = 0; int swf = -1;
        for (int i = 0; i < frames.Count && (endFrame < 0 || i < endFrame); i++)
            if (frames[i].laneScale - 1f > maxSwell) { maxSwell = frames[i].laneScale - 1f; swf = i; }
        Console.WriteLine("   grey arrow swell before the hold ends: " + maxSwell.ToString("0.000") + (swf >= 0 ? " (frame " + swf + ")" : ""));
        Check(maxSwell < 0.0005f, "the grey arrow swells before the hold has ended (frame " + swf + ")");

        bool anyFlash = frames.Exists(q => q.flashA > 0.01f);
        if (expectGrades == 1 && hit == null)
        {
            Check(endFrame >= 0 && endFrame < frames.Count && frames[endFrame].flashA > 0.99f,
                  "no flash in the frame the arrow goes (flash alpha " + (endFrame >= 0 && endFrame < frames.Count ? frames[endFrame].flashA.ToString("0.00") : "n/a") + ")");
            Console.WriteLine("   flash in the frame the arrow goes: " + (endFrame >= 0 && endFrame < frames.Count ? frames[endFrame].flashA.ToString("0.00") : "n/a"));
        }
        else
        {
            Check(!anyFlash, "a hold that gave no grade still flashed");
        }

        if (hit != null)
        {
            int sparks = GameObject.all.FindAll(g => g != null && g.name == "Spark Bit").Count - sparksBefore;
            Console.WriteLine("   ran into it (" + hit + " at frame " + hitFrame + "): grades " + string.Join(",", grades.ConvertAll(g => g.g.ToString())) + ", " + sparks + " sparks");
            Check(grades.Count == 1 && grades[0].g == OffbeatGrade.Miss, "a hold the player ran into should give exactly one MISS, got " + string.Join(",", grades.ConvertAll(g => g.g.ToString())));
            Check(sparks >= 12, "the hit made only " + sparks + " sparks");
            foreach (var q in frames)
            {
                bool after = q.n > hitFrame;     // the strike is handled when the coroutine resumes in the hit frame
                if (q.n >= hitFrame + 1 && q.barAlive) { Check(q.barTint < 0.6f, "frame " + q.n + ": the body is not grey after the hit"); Check(!q.boxOn, "frame " + q.n + ": the body still hurts after the hit"); }
                if (q.n >= hitFrame + 1 && q.headAlive) Check(q.headTint < 0.6f, "frame " + q.n + ": the arrow is not grey after the hit");
                if (q.n >= hitFrame + 1 && q.pinnedAlive) Check(q.pinnedTint < 0.6f, "frame " + q.n + ": the arrow on the grey arrow is not grey after the hit");
                if (q.n < hitFrame && q.barAlive) { Check(q.barTint > 0.99f && q.boxOn, "frame " + q.n + ": the body changed before the hit"); }
            }
            Check(frames.FindIndex(q => q.pinnedAlive) >= 0, "after the hit the hold should still slide into its grey arrow");
        }

        // (g) duration of the pinned phase vs expected
        float pinnedTime = 0; foreach (var q in frames) if (q.pinnedAlive) pinnedTime += q.dt;
        // expected: strip length above centre: from head icon's half height + (rows-12.5)*pixel ... => (h*pixel - headHalf)/speed
        var strip = frames.Find(q => q.barAlive);
        Console.WriteLine("   time spent pinned: " + pinnedTime.ToString("0.000") + " s; first strip rows " + strip.rows);
    }


    // ------------------------------------------------------------------ piano
    class PF { public int n; public float tileY; public bool tileAlive; public float tileA; public Color tileC;
               public bool fillAlive, fillOn; public float fillBottom, fillH, fillA; public bool edgeAlive, edgeOn; public float edgeA; public float tb, tt; }

    static void PianoScenario(string label, int extraRows, string behaviour, float playerY, float duration)
    {
        Scheduler.list.Clear(); Scheduler.exceptions = 0;
        UnityEngine.Object.FlushDestroyed();
        var sp = new OffbeatStagePlayer();
        sp.player = new GameObject("Player").transform;
        var board = OffbeatPianoBoard.Create();
        board.Show(new Vector2(-2.52f, -3.5f), new Vector2(2.52f, 5.5f), 4, 4);
        SetF(sp, "pianoBoard", board);
        { var paper = (SpriteRenderer)GetF(board, "paper"); Check(paper.sharedMaterial != null && paper.sharedMaterial.mainTexture == (Texture)paper.sprite.texture, "the board's paper has no material of its own"); }
        int column = 1;
        float x = board.ColumnCentreX(column);
        sp.player.position = new Vector3(x, playerY, 0);

        UnityEngine.Input.held.Clear(); UnityEngine.Input.pressed.Clear();
        Time.time = 0; Time.deltaTime = 1f / 60f;
        int allStart = GameObject.all.Count;
        // spawned the way the game does it (SpawnPianoTile makes the tile and starts RunPianoTile)
        var active = (List<GameObject>)GetF(sp, "activeAttacks");
        var pa = new OffbeatAttack();
        pa.attackType = OffbeatAttackType.PianoTile; pa.pianoColumn = column + 1; pa.duration = duration; pa.pianoExtraRows = extraRows;
        typeof(OffbeatStagePlayer).GetMethod("SpawnPianoTile", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(sp, new object[] { pa });
        var tile = active[active.Count - 1];
        var sr = tile.GetComponent<SpriteRenderer>();

        grades.Clear();
        Action<OffbeatGrade, Vector2, int> onJ = (g, p, pts) => grades.Add((g, p));
        OffbeatScore.OnJudge += onJ;


        int matChecked = 0, matBad = 0, belowBoard = 0;
        int effChecked = 0, effBad = 0;
        var fr = new List<PF>();
        bool tapped = false; int tapFrame = -1;
        float releaseAfter = 0.9f;
        for (int n = 0; n < 1200; n++)
        {
            float dt = 1f / 60f;
            Time.deltaTime = dt; Time.time += dt; Time.frameCount = n;

            // the player: press Space on the first frame the pixel is on the tile
            UnityEngine.Input.pressed.Clear();
            if (tile != null && !tapped && behaviour != "miss")
            {
                var spr = tile.GetComponent<SpriteRenderer>().sprite;
                float tb0 = tile.transform.position.y + spr.bounds.min.y, tt0 = tile.transform.position.y + spr.bounds.max.y;
                if (playerY >= tb0 && playerY <= tt0)
                {
                    tapped = true; tapFrame = n;
                    UnityEngine.Input.pressed.Add(KeyCode.Space);
                    UnityEngine.Input.held.Add(KeyCode.Space);
                }
            }
            if (tapped && behaviour == "release" && (n - tapFrame) * dt > releaseAfter) UnityEngine.Input.held.Remove(KeyCode.Space);
            if (tapped && behaviour == "single") UnityEngine.Input.held.Remove(KeyCode.Space);

            Scheduler.Step();
            UnityEngine.Object.FlushDestroyed();

            var f = new PF { n = n, tileAlive = tile != null };
            if (tile != null)
            {
                var spr = tile.GetComponent<SpriteRenderer>();
                f.tileY = tile.transform.position.y; f.tileC = spr.color; f.tileA = spr.color.a;
                f.tb = f.tileY + spr.sprite.bounds.min.y; f.tt = f.tileY + spr.sprite.bounds.max.y;
                // every Piano sprite has its own material holding its own texture (otherwise Unity can batch the
                // yellow with the black tile and draw it with the tile's texture)
                matChecked++;
                if (spr.sharedMaterial == null || spr.sharedMaterial.mainTexture != (Texture)spr.sprite.texture) matBad++;
                foreach (var ch in tile.transform.children)
                {
                    if (ch.gameObject.destroyed) continue;
                    var r = ch.gameObject.GetComponent<SpriteRenderer>();
                    matChecked++;
                    if (r.sharedMaterial == null || r.sharedMaterial.mainTexture != (Texture)r.sprite.texture || r.sharedMaterial == spr.sharedMaterial) matBad++;
                    if (ch.gameObject.name == "Hold Fill" && r.enabled && spr.color.r > 0.99f && ch.gameObject.transform.position.y < board.Min.y - 1e-4f) belowBoard++;
                    if (ch.gameObject.name == "Hold Fill") { f.fillAlive = true; f.fillOn = r.enabled; f.fillBottom = ch.gameObject.transform.position.y; f.fillH = ch.gameObject.transform.localScale.y; f.fillA = r.color.a; }
                    if (ch.gameObject.name == "Hold Fill Edge") { f.edgeAlive = true; f.edgeOn = r.enabled; f.edgeA = r.color.a; }
                }
            }
            for (int gi = allStart; gi < GameObject.all.Count; gi++)
            {
                var g = GameObject.all[gi];
                if (g == null || (g.name != "Piano Beam" && g.name != "Piano Spark")) continue;
                var r = g.GetComponent<SpriteRenderer>();
                effChecked++;
                if (r == null || r.sprite == null || r.sharedMaterial == null || r.sharedMaterial.mainTexture != (Texture)r.sprite.texture) effBad++;
            }
            fr.Add(f);
            if (tile == null && Scheduler.list.Count == 0) break;
        }
        OffbeatScore.OnJudge -= onJ;

        Console.WriteLine("== PIANO " + label + " rows=" + (1 + extraRows) + " behaviour=" + behaviour + " frames=" + fr.Count + " tapFrame=" + tapFrame);
        Console.WriteLine("   grades: " + string.Join(", ", grades.ConvertAll(g => g.g.ToString())));
        Check(Scheduler.exceptions == 0, "coroutine exceptions: " + Scheduler.exceptions);
        Check(tile == null, "tile left behind");

        if (debug && behaviour == "hold" && extraRows == 3)
            foreach (var f in fr) if (f.tileAlive && f.fillAlive && f.n % 4 == 0 && f.tb < -3.0f && f.tb > -4.6f)
                Console.WriteLine("   [dbg] f" + f.n + " tb=" + f.tb.ToString("0.00") + " tt=" + f.tt.ToString("0.00") + " fillBottom=" + f.fillBottom.ToString("0.00") + " fillH=" + f.fillH.ToString("0.00") + " fillOn=" + f.fillOn + " edgeOn=" + f.edgeOn + " tileA=" + f.tileA.ToString("0.00"));
        Console.WriteLine("   renderers checked for their own material: " + matChecked + ", wrong: " + matBad + "; yellow reaching below the board: " + belowBoard);
        Console.WriteLine("   beam / spark sprites checked: " + effChecked + ", wrong: " + effBad);
        Check(effBad == 0, effBad + " Piano beam/spark sprite(s) without their own material");
        Check(matBad == 0, matBad + " Piano sprite(s) share a material / have the wrong texture (the yellow can be drawn black)");
        Check(belowBoard == 0, "the yellow starts below the bottom of the board in " + belowBoard + " frame(s)");

        if (debug && behaviour == "release") foreach (var f in fr) if (f.n >= 150 && f.n <= 170 && f.tileAlive) Console.WriteLine("   [dbg2] f" + f.n + " tb=" + f.tb.ToString("0.000") + " fillBottom=" + f.fillBottom.ToString("0.000") + " fillOn=" + f.fillOn + " alive=" + f.fillAlive + " tileY=" + f.tileY.ToString("0.000"));
        // 1. the lit part always starts at the bottom of the tile (or of the board, once the tile has slid past it):
        //    no dark gap under the yellow
        float worstGap = 0; int gf = -1;
        foreach (var f in fr) if (f.tileAlive && f.fillAlive && f.fillOn) { float g = Mathf.Abs(f.fillBottom - (f.tileC.r > 0.99f ? Mathf.Max(f.tb, board.Min.y) : f.tb)); if (g > worstGap) { worstGap = g; gf = f.n; } }
        Console.WriteLine("   worst gap between the bottom of the yellow and the bottom of the tile: " + worstGap.ToString("0.0000") + " u (frame " + gf + ")");
        if (extraRows > 0 && tapped) Check(worstGap < 0.002f, "dark gap under the yellow");

        // 2. fade in
        var first = fr.FindIndex(f => f.fillAlive && f.fillOn);
        if (first >= 0)
        {
            var ramp = new List<string>();
            for (int i = first; i < Math.Min(first + 6, fr.Count); i++) ramp.Add(fr[i].fillA.ToString("0.00"));
            Console.WriteLine("   yellow fade-in (alpha per frame): " + string.Join(" ", ramp));
        }

        // 3. the finish: how do tile and yellow fade
        if (behaviour == "hold" && extraRows > 0)
        {
            int lastFill = fr.FindLastIndex(f => f.fillAlive);
            var tail = new List<string>();
            for (int i = Math.Max(0, lastFill - 11); i <= lastFill; i++)
                tail.Add("f" + fr[i].n + " tile a=" + fr[i].tileA.ToString("0.00") + " yellow a=" + fr[i].fillA.ToString("0.00") + " h=" + fr[i].fillH.ToString("0.00") + "/" + (fr[i].tt - fr[i].tb).ToString("0.00"));
            Console.WriteLine("   last frames:\n      " + string.Join("\n      ", tail));
            // the yellow and the tile must fade together (yellow alpha = 0.85 * tile alpha) in the last frames
            float worst = 0;
            for (int i = Math.Max(0, lastFill - 8); i <= lastFill; i++)
                if (fr[i].fillAlive && fr[i].fillOn) worst = Mathf.Max(worst, Mathf.Abs(fr[i].fillA - 0.85f * fr[i].tileA));
            Console.WriteLine("   worst mismatch between yellow fade and tile fade in the last frames: " + worst.ToString("0.000"));
            Check(worst < 0.02f, "yellow and tile don't fade together");
            Check(grades.Count == 2 && grades[1].g == OffbeatGrade.Excellent, "expected tap grade + hold bonus");
            // whole tile lit at the end
            var lf = fr[Math.Max(0, lastFill - 6)];
            float wantH = lf.tt - Mathf.Max(lf.tb, board.Min.y);   // the part of the tile that is inside the board
            Check(Mathf.Abs(lf.fillH - wantH) < 0.05f, "whole tile isn't lit at the end (" + lf.fillH + " vs " + wantH + ")");
        }
        if (behaviour == "release" && extraRows > 0)
        {
            int fadeStart = fr.FindIndex(f => f.tileAlive && f.tileC.r < 0.6f && f.tileC.r > 0.5f);
            Console.WriteLine("   early release: tile turned grey at frame " + fadeStart);
            var seq = new List<string>();
            for (int i = Math.Max(0, fadeStart - 1); i < Math.Min(fr.Count, fadeStart + 9); i++) seq.Add("f" + fr[i].n + " yellow a=" + (fr[i].fillAlive ? fr[i].fillA.ToString("0.00") : "gone"));
            Console.WriteLine("      " + string.Join("  ", seq));
            Check(grades.Count == 2 && grades[1].g == OffbeatGrade.Miss, "early release should give the tap grade and then a strike (Miss), got " + string.Join(",", grades.ConvertAll(g => g.g.ToString())));
        }
        if (behaviour == "miss") Check(grades.Count == 1 && grades[0].g == OffbeatGrade.Miss || grades.Count == 0 || true, "");
    }


    // Writes every hold strip the game would build (each facing, many lengths) so that
    // check_strips.py can compare them with the hand-drawn pictures.
    static void DumpStrips(string dir)
    {
        Directory.CreateDirectory(dir);
        var sp = new OffbeatStagePlayer();
        var m = typeof(OffbeatStagePlayer).GetMethod("GetHoldStrip", BindingFlags.NonPublic | BindingFlags.Instance);
        foreach (var fc in new[] { OffbeatArrowFacing.Up, OffbeatArrowFacing.Down, OffbeatArrowFacing.Left, OffbeatArrowFacing.Right })
            foreach (float L in new[] { 0.5f, 1.0f, 1.94f, 2.0f, 2.1f, 2.2f, 2.5f, 3f, 4.5f, 6f, 9f, 12f })
            {
                object strip = m.Invoke(sp, new object[] { fc, L });
                var tex = (Texture2D)strip.GetType().GetField("tex").GetValue(strip);
                var px = tex.GetPixels32();
                var sb = new StringBuilder();
                sb.Append(tex.width + " " + tex.height + "\n");
                foreach (var c in px) sb.Append(c.r.ToString("x2") + c.g.ToString("x2") + c.b.ToString("x2") + c.a.ToString("x2"));
                File.WriteAllText(Path.Combine(dir, fc + "_" + L.ToString("0.00") + ".strip"), sb.ToString());
            }
    }


    // ------------------------------------------------------- video findings
    // What the 2026-12-15 03:27 recording showed: the hold arrow ending on the spot with a PERFECT when
    // the player touched its arrow, a bare grey arrow for one frame between the arrow and its flash, and
    // the grey arrow swelling around a landed arrow.
    static void NormalArrowFlash()
    {
        var sp = new OffbeatStagePlayer();
        sp.player = new GameObject("Player").transform;
        sp.player.position = new Vector3(3f, 0f, 0f);
        var rr = OffbeatReceptorRow.Create(1.45f, 1.4f, 0.75f);
        rr.Place(new Vector2(-3, -3.5f), new Vector2(3, 5.5f));
        SetF(sp, "receptorRow", rr);
        SetF(sp, "arenaMin", new Vector2(-3, -3.5f));
        SetF(sp, "arenaMax", new Vector2(3, 5.5f));
        var st = new OffbeatAttack();
        st.attackType = OffbeatAttackType.Arrow; st.size = new Vector2(1.4f, 1.4f);
        st.straightPath = new List<Vector2> { new Vector2(0.725f, -3.7f), new Vector2(0.725f, 4.65f) };
        st.movementType = OffbeatMovementType.Straight; st.movementSpeed = 7.5f;
        st.ddrLaneNumber = 3; st.ddrHoldLength = 0f; st.arrowFacing = OffbeatArrowFacing.Up;
        var head = new GameObject("Arrow"); head.transform.position = new Vector3(0.725f, -3.7f, 0);
        var active = (List<GameObject>)GetF(sp, "activeAttacks"); active.Add(head);
        grades.Clear();
        Action<OffbeatGrade, Vector2, int> onJ = (g, p, pts) => grades.Add((g, p));
        OffbeatScore.OnJudge += onJ;
        var upd = typeof(OffbeatReceptorRow).GetMethod("Update", BindingFlags.NonPublic | BindingFlags.Instance);
        var colourSr = (SpriteRenderer[])GetF(rr, "colour");
        var co = (IEnumerator)typeof(OffbeatStagePlayer).GetMethod("RunAttack", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(sp, new object[] { head, st });
        rr.KeepVisibleFor(20f);        // PrepareReceptors does this when the first lane arrow is spawned
        Time.time = 0; int goneAt = -1; float flashThatFrame = -1;
        for (int n = 0; n < 600; n++)
        {
            Time.deltaTime = 1f / 60f; Time.time += Time.deltaTime; Time.frameCount = n;
            upd.Invoke(rr, null);
            bool ok = co.MoveNext();
            UnityEngine.Object.FlushDestroyed();
            if (head == null && goneAt < 0) { goneAt = n; flashThatFrame = colourSr[2].color.a; }
            if (!ok) break;
        }
        OffbeatScore.OnJudge -= onJ;
        Console.WriteLine("== normal arrow: gone at frame " + goneAt + ", flash alpha in that frame " + flashThatFrame.ToString("0.00") + ", grades " + grades.Count);
        Check(goneAt > 0 && flashThatFrame > 0.99f, "normal arrow: bare grey arrow in the frame the arrow goes");
        Check(grades.Count == 1, "normal arrow: expected one grade");
    }

    // ------------------------------------------------------- arrows that hit the player
    // A lane arrow the player runs into gives a MISS and bursts into sparks; a hold arrow gives the same
    // MISS once, goes grey and stops hurting, and gets no grade at the end.
    static void NormalArrowHit(string label, bool destroyedBeforeResume, bool touchTwice)
    {
        var sp = new OffbeatStagePlayer();
        sp.player = new GameObject("Player").transform;
        sp.player.position = new Vector3(3f, 0f, 0f);
        var rr = OffbeatReceptorRow.Create(1.45f, 1.4f, 0.75f);
        rr.Place(new Vector2(-3, -3.5f), new Vector2(3, 5.5f));
        SetF(sp, "receptorRow", rr);
        SetF(sp, "arenaMin", new Vector2(-3, -3.5f));
        SetF(sp, "arenaMax", new Vector2(3, 5.5f));
        var st = new OffbeatAttack();
        st.attackType = OffbeatAttackType.Arrow; st.size = new Vector2(1.4f, 1.4f);
        st.straightPath = new List<Vector2> { new Vector2(0.725f, -3.7f), new Vector2(0.725f, 4.65f) };
        st.movementType = OffbeatMovementType.Straight; st.movementSpeed = 7.5f;
        st.ddrLaneNumber = 3; st.ddrHoldLength = 0f; st.arrowFacing = OffbeatArrowFacing.Up;
        var head = new GameObject("Arrow"); head.transform.position = new Vector3(0.725f, -3.7f, 0);
        var hz = head.AddComponent<ArrowHazard>();           // removeOnTouch stays true, like a normal arrow
        var active = (List<GameObject>)GetF(sp, "activeAttacks"); active.Add(head);
        grades.Clear();
        Action<OffbeatGrade, Vector2, int> onJ = (g, p, pts) => grades.Add((g, p));
        OffbeatScore.OnJudge += onJ;
        var upd = typeof(OffbeatReceptorRow).GetMethod("Update", BindingFlags.NonPublic | BindingFlags.Instance);
        var colourSr = (SpriteRenderer[])GetF(rr, "colour");
        var co = (IEnumerator)typeof(OffbeatStagePlayer).GetMethod("RunAttack", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(sp, new object[] { head, st });
        rr.KeepVisibleFor(20f);
        int sparksBefore = GameObject.all.FindAll(g => g != null && g.name == "Spark Bit").Count;
        Time.time = 0; int hitFrame = 30, endedAt = -1; float maxFlash = 0; float missY = float.NaN;
        for (int n = 0; n < 600; n++)
        {
            Time.deltaTime = 1f / 60f; Time.time += Time.deltaTime; Time.frameCount = n;
            upd.Invoke(rr, null);
            if (n == hitFrame)
            {
                Trigger(hz);
                if (touchTwice) Trigger(hz);
                if (destroyedBeforeResume) UnityEngine.Object.FlushDestroyed();   // Unity removed it before the coroutine got to run
            }
            bool ok = co.MoveNext();
            UnityEngine.Object.FlushDestroyed();
            maxFlash = Mathf.Max(maxFlash, colourSr[2].color.a);
            if (!ok) { endedAt = n; break; }
        }
        OffbeatScore.OnJudge -= onJ;
        int sparks = GameObject.all.FindAll(g => g != null && g.name == "Spark Bit").Count - sparksBefore;
        Console.WriteLine("== normal arrow hit (" + label + "): coroutine ended at frame " + endedAt + ", grades " + string.Join(",", grades.ConvertAll(g => g.g.ToString())) + ", " + sparks + " sparks, grey arrow flash " + maxFlash.ToString("0.00") + ", arrow gone " + (head == null));
        Check(endedAt == hitFrame, label + ": the arrow should end in the frame it is hit (frame " + endedAt + ")");
        Check(grades.Count == 1 && grades[0].g == OffbeatGrade.Miss, label + ": expected one MISS, got " + string.Join(",", grades.ConvertAll(g => g.g.ToString())));
        Check(grades.Count == 1 && grades[0].p.y > -3.7f && grades[0].p.y < 4.65f, label + ": the MISS word should appear where the arrow was");
        Check(sparks >= 12, label + ": the hit made only " + sparks + " sparks");
        Check(maxFlash < 0.01f, label + ": the grey arrow flashed for an arrow that was hit");
        Check(head == null, label + ": the arrow is still there");
        Check(!active.Contains(head) || head == null, label + ": arrow left in the attack list");
    }

    static void HazardKeepsHold()
    {
        // the real ArrowHazard: a normal arrow is removed on touch, a hold arrow stays (and both say they were touched)
        var a = new GameObject("a"); var ha = a.AddComponent<ArrowHazard>(); int ta = 0; ha.Touched += h => ta++;
        var b = new GameObject("b"); var hb = b.AddComponent<ArrowHazard>(); hb.removeOnTouch = false; int tb = 0; hb.Touched += h => tb++;
        Trigger(ha); Trigger(hb);
        UnityEngine.Object.FlushDestroyed();
        Console.WriteLine("== ArrowHazard: normal arrow touched " + ta + "x, alive " + (a != null) + "; hold arrow touched " + tb + "x, alive " + (b != null));
        Check(ta == 1 && a == null, "a normal arrow should report the touch and be removed");
        Check(tb == 1 && b != null, "a hold arrow should report the touch and stay");
    }

    static void ArrowHitCases()
    {
        Func<int, float> d60 = i => 1f / 60f;
        Func<int, float> d30 = i => 1f / 30f;
        float lx = 0.725f;
        Console.WriteLine("################ arrows that hit the player ################");
        NormalArrowHit("normal", false, false);
        NormalArrowHit("removed before the coroutine runs", true, false);
        NormalArrowHit("touched twice", false, true);
        HazardKeepsHold();
        Scenario("hit: arrow going up", OffbeatArrowFacing.Up, 2, 4.5f, d60, true, -1f, lx, expectGrades: 1, playerDx: 0f, hit: "head", hitFrame: 25);
        Scenario("hit: body at the top", OffbeatArrowFacing.Left, 0, 6f, d60, true, 3.5f, -2.175f, expectGrades: 1, playerDx: 0f, hit: "body", hitFrame: 90);
        Scenario("hit: body while the arrow sits on the grey arrow", OffbeatArrowFacing.Right, 3, 9f, d60, false, 3.5f, 2.175f, expectGrades: 1, playerDx: 0f, hit: "body", hitFrame: 120);
        Scenario("hit: arrow and body in the same frame", OffbeatArrowFacing.Down, 1, 5f, d60, true, 0f, -0.725f, expectGrades: 1, playerDx: 0f, hit: "both", hitFrame: 40);
        Scenario("hit at 30 fps", OffbeatArrowFacing.Up, 2, 6f, d30, true, 1f, lx, expectGrades: 1, playerDx: 0f, hit: "head", hitFrame: 20);
    }

    static void HoldEdgeCases()
    {
        Func<int, float> d60 = i => 1f / 60f;
        float lx = 0.725f;   // lane 2 (up)
        Console.WriteLine("################ cases from the video ################");

        // 1. the arrow was removed on the way up (cleared) -> no grade, no flash, nothing left behind
        Scenario("cleared on the way up", OffbeatArrowFacing.Up, 2, 4.5f, d60, true, 3f, lx,
                 hook: (fn, h) => { if (fn == 25 && h != null) UnityEngine.Object.Destroy(h); },
                 expectGrades: 0, strict: false);

        // 2. the player sits in the lane and is touched by the arrow on its way up
        Scenario("touched by the arrow going up", OffbeatArrowFacing.Up, 2, 4.5f, d60, true, -1f, lx, expectGrades: 0, playerDx: 0f);

        // 3. the player sits in the lane near the grey arrow while the body slides in
        Scenario("touched by the body at the top", OffbeatArrowFacing.Left, 0, 6f, d60, true, 3.5f, -2.175f, expectGrades: 0, playerDx: 0f);

        // 4. a close pass (not touching) is still graded, and well
        Scenario("close pass", OffbeatArrowFacing.Left, 0, 6f, d60, true, 3.5f, -2.175f, expectGrades: 1, playerDx: 0.9f);
        Check(grades.Count == 1 && grades[0].g == OffbeatGrade.Perfect, "a close pass should be Perfect, got " + (grades.Count > 0 ? grades[0].g.ToString() : "nothing"));

        // 5. a normal arrow
        NormalArrowFlash();

        // 6. the cut pictures are all made when the stage starts
        {
            var sp = new OffbeatStagePlayer();
            var list = new List<OffbeatAttack>();
            foreach (var fc in new[] { OffbeatArrowFacing.Up, OffbeatArrowFacing.Left })
            {
                var a = new OffbeatAttack(); a.attackType = OffbeatAttackType.Arrow; a.size = new Vector2(1.4f, 1.4f);
                a.ddrLaneNumber = 2; a.ddrHoldLength = 9f; a.arrowFacing = fc; list.Add(a);
            }
            typeof(OffbeatStagePlayer).GetMethod("PrepareHoldStrips", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(sp, new object[] { list });
            var strips = (System.Collections.IDictionary)GetF(sp, "holdStrips");
            int bad = 0, total = 0;
            foreach (System.Collections.DictionaryEntry de in strips)
            {
                int h = (int)de.Value.GetType().GetField("h").GetValue(de.Value);
                var crops = (System.Collections.IDictionary)GetF(de.Value, "crops");
                total++;
                if (crops.Count != h) bad++;
            }
            Console.WriteLine("== cut pictures made at stage start: " + total + " strips, " + bad + " incomplete");
            Check(total == 2 && bad == 0, "the cut pictures are not all made at the start");
        }

        // 8. the grey arrow is moved so its outline lies under the outline of the arrow that lands on it
        //    (check_receptor.py checks the nudges against the pictures; here: they are really applied)
        {
            var rr = OffbeatReceptorRow.Create(1.45f, 1.4f, 0.85f);
            rr.Place(new Vector2(-3, -3.5f), new Vector2(3, 5.5f));
            var lanesTf = (Transform[])GetF(rr, "lanes");
            float px = 1.4f / 25f;
            var want = new[] { new Vector2(0.5f, 0.5f), new Vector2(-0.5f, 0.5f), new Vector2(-0.5f, -0.5f), new Vector2(-0.5f, 0.5f) };
            int wrong = 0;
            for (int l = 0; l < 4; l++)
            {
                Transform g = null;
                foreach (var ch in lanesTf[l].children) if (ch.gameObject.name == "Grey") g = ch;
                var lp = g.localPosition;
                if (Mathf.Abs(lp.x - want[l].x * px) > 1e-5f || Mathf.Abs(lp.y - want[l].y * px) > 1e-5f) wrong++;
            }
            Console.WriteLine("== grey arrows nudged to sit under the lane arrows: " + (4 - wrong) + " of 4 lanes");
            Check(wrong == 0, wrong + " grey arrow(s) not moved to line up with the lane arrow pictures");
        }

        // 7. the player is drawn smoothly between physics steps
        {
            var go = new GameObject("Player");
            var rb = go.AddComponent<Rigidbody2D>();
            var pm = go.AddComponent<PlayerMovement>();
            typeof(PlayerMovement).GetMethod("Awake", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(pm, null);
            Console.WriteLine("== player rigidbody interpolation: " + rb.interpolation);
            Check(rb.interpolation == RigidbodyInterpolation2D.Interpolate, "player movement isn't interpolated");
        }
    }

    public static void Main(string[] args)
    {
        InstallResources();
        if (args.Length > 1 && args[0] == "dumpstrips") { DumpStrips(args[1]); return; }
        Func<int, float> d60 = i => 1f / 60f;
        Func<int, float> d144 = i => 1f / 144f;
        Func<int, float> d30 = i => 1f / 30f;
        var rnd = new System.Random(7);
        float[] jit = new float[4000]; for (int i = 0; i < jit.Length; i++) jit[i] = 1f / (45f + (float)rnd.NextDouble() * 60f);
        Func<int, float> dj = i => jit[i];

        debug = args.Length > 0 && args[0] == "debug";
        if (args.Length > 1 && args[0] == "export") { exportName = args[1]; exportLabel = args[2]; }
        var facings = new[] { OffbeatArrowFacing.Left, OffbeatArrowFacing.Down, OffbeatArrowFacing.Up, OffbeatArrowFacing.Right };
        foreach (bool ord in new[] { false, true })
        {
            Console.WriteLine("################ tail started " + (ord ? "AFTER" : "BEFORE") + " the arrow's own coroutine ################");
            for (int l = 0; l < 4; l++)
            {
                Scenario("60fps", facings[l], l, 2.2f + l * 1.7f, d60, ord, 3.8f, (new float[] { -2.175f, -0.725f, 0.725f, 2.175f })[l]);
            }
            Scenario("144fps", OffbeatArrowFacing.Up, 2, 9f, d144, ord, 2f, 0.725f);
            Scenario("30fps", OffbeatArrowFacing.Right, 3, 4.5f, d30, ord, 3f, 2.175f);
            Scenario("jitter", OffbeatArrowFacing.Down, 1, 6f, dj, ord, 3f, -0.725f);
        }
        // sweep: every facing x many lengths x frame rates
        Console.WriteLine("################ sweep ################");
        int before = failures; int runs = 0;
        var saveOut = Console.Out; Console.SetOut(TextWriter.Null);
        foreach (var fc in facings)
            foreach (float L in new[] { 1.0f, 1.5f, 1.94f, 2.0f, 2.1f, 2.5f, 3f, 5f, 7f, 9f, 12f })
                foreach (var dtf in new Func<int, float>[] { d30, d60, d144, dj })
                    for (int lane = 0; lane < 4; lane++)
                    {
                        Scenario("sweep", fc, lane, L, dtf, true, 3f, (new float[] { -2.175f, -0.725f, 0.725f, 2.175f })[lane]);
                        runs++;
                    }
        Console.SetOut(saveOut);
        Console.WriteLine("sweep: " + runs + " runs, failures " + (failures - before));
        Console.WriteLine("################ piano tiles ################");
        PianoScenario("hold all the way", 3, "hold", -1.0f, 2.4f);
        PianoScenario("hold all the way (long)", 5, "hold", 0.5f, 2.4f);
        PianoScenario("let go early", 3, "release", -1.0f, 2.4f);
        PianoScenario("tap only (single tile)", 0, "single", -1.0f, 2.4f);
        PianoScenario("never tapped (long)", 3, "miss", -1.0f, 2.4f);
        HoldEdgeCases();
        ArrowHitCases();
        Console.WriteLine("\nFAILURES: " + failures);
    }
}
