using System;
using System.Collections.Generic;
using UnityEngine;

// An Osu slider.
//
//  1. The first circle appears (everything fades in, like osu) with a ring
//     closing in on it. When the ring
//     reaches the circle the player must be touching the circle (like a
//     normal orb), or it is a strike.
//  2. A ball then slides along the track (straight, arc, bezier or
//     catmull, with repeats and ticks like osu). The player must keep the
//     purple pixel on the ball (inside its outline).
//  3. Leave the follow circle for too long and the slider breaks (one
//     strike). Ride it to the end and it adds one to the combo.
//
// Everything is drawn in code (pixel art, PPU 24, point filter).
public class OffbeatSlider : MonoBehaviour
{
    private const float PPU = 24f;
    private const float Step = 0.04f;          // spacing of the track samples
    private const float LeaveGrace = 0.3f;     // seconds outside before it breaks
    private const float TickSpacing = 1.1f;

    private enum State { Approach, Sliding, Fading }

    // ---------------------------------------------------------------- setup
    private OffbeatAttack s;
    private Transform player;
    private PlayerHealth health;
    private Action onHeadHit;
    private bool maskInside;

    private List<Vector2> track;       // evenly spaced points, world space
    private float[] cum;               // distance along the track of each point
    private float length;
    private float headRadius, ballRadius, followRadius, diameter;
    private float approach, speed;
    private int spans;                 // repeats + 1
    private Color colour;

    // A slider that keeps time with the song (sliderKeys): the beats the ball lands on, as
    // (seconds after the slide starts, fraction of the whole track), and the smooth curve
    // through them. Null = a ball at a steady speed.
    private Vector2[] keys;
    private float[] keySlope;
    private float keyedSeconds;        // how long the slide lasts when it is keyed
    private int nextKey = 1;
    private float pulseAge = 10f;      // seconds since the ball last landed on a beat
    private float ballBaseScale = 1f;

    // How strongly the ball eases to a near stop on every beat (0 = it stops dead on each beat,
    // 1 = it flows through at an even speed). The song's beat shows in the way the ball moves.
    private const float KeyFlow = 0.3f;
    private const float PulseSeconds = 0.2f;
    private const float PulseSwell = 0.3f;

    private State state = State.Approach;
    private float t;                   // seconds since the slider appeared
    private float offTime, offTotal;
    private float distSum;          // sum of (distance from ball centre / ball radius) x time
    private bool broken, finishedWell;
    private float fadeT;
    private float appearTime;          // seconds everything takes to fade in
    private float appear;              // 0 just appeared .. 1 fully faded in
    private bool appearDone;

    private readonly List<GameObject> owned = new List<GameObject>();
    private readonly List<UnityEngine.Object> assets = new List<UnityEngine.Object>();
    private SpriteRenderer headSr, ballSr, followSr, ringSr, endCapSr, startArrowSr, endArrowSr;
    private readonly List<SpriteRenderer> fadeList = new List<SpriteRenderer>();
    private readonly List<float> fadeBase = new List<float>();

    private class Tick
    {
        public float dist;
        public SpriteRenderer sr;
    }

    private readonly List<Tick> ticks = new List<Tick>();

    private class Spark
    {
        public Transform tr;
        public SpriteRenderer sr;
        public Vector2 pos, vel;
        public float life, maxLife;
        public Color colour;
    }

    private readonly List<Spark> sparks = new List<Spark>();
    private Sprite plusSprite, ringSprite, dotSprite, chevronSprite;

    // ------------------------------------------------------------- creation

    public static OffbeatSlider Create(
        OffbeatAttack settings, float lateSeconds, Transform playerTransform,
        PlayerHealth playerHealth, bool clipToArena, Action headHit)
    {
        GameObject go = new GameObject("Offbeat Slider");
        OffbeatSlider sl = go.AddComponent<OffbeatSlider>();
        sl.Init(settings, lateSeconds, playerTransform, playerHealth, clipToArena, headHit);
        return sl;
    }

    private void Init(OffbeatAttack settings, float late, Transform playerTransform,
                      PlayerHealth playerHealth, bool clipToArena, Action headHit)
    {
        s = settings;
        player = playerTransform;
        health = playerHealth;
        maskInside = clipToArena;
        onHeadHit = headHit;
        t = Mathf.Max(0f, late);

        diameter = Mathf.Max(0.3f, s.size.x);
        ballRadius = diameter * 0.5f;
        headRadius = s.circleRadius > 0.01f ? s.circleRadius : ballRadius;
        followRadius = Mathf.Max(ballRadius * 2.2f, 0.9f);
        approach = Mathf.Max(0.2f, s.movementStartDelay);
        speed = Mathf.Max(0.3f, s.movementSpeed);
        spans = Mathf.Max(0, s.sliderRepeats) + 1;
        colour = ColourOf(s.color);

        appearTime = Mathf.Min(0.3f, approach * 0.35f);

        BuildTrack();
        BuildKeys();
        BuildSprites();
        BuildVisuals();
        UpdateVisuals(0f);
        ApplyAppear();
    }

    // The beats the ball lands on. Entries are tidied up: in time order, the first at 0 seconds and
    // 0, each later one at least 10 ms after the last and never further back along the track.
    private void BuildKeys()
    {
        keys = null;
        keySlope = null;

        if (s.sliderKeys == null || s.sliderKeys.Count < 2)
            return;

        List<Vector2> sorted = new List<Vector2>(s.sliderKeys);
        sorted.Sort((a, b) => a.x.CompareTo(b.x));

        List<Vector2> clean = new List<Vector2> { Vector2.zero };

        foreach (Vector2 v in sorted)
        {
            Vector2 last = clean[clean.Count - 1];

            if (v.x <= last.x + 0.01f)
                continue;

            clean.Add(new Vector2(v.x, Mathf.Max(last.y, Mathf.Clamp01(v.y))));
        }

        if (clean.Count < 2)
            return;

        int n = clean.Count;
        float[] slope = new float[n];
        float[] d = new float[n - 1];

        for (int i = 0; i < n - 1; i++)
            d[i] = (clean[i + 1].y - clean[i].y) / (clean[i + 1].x - clean[i].x);

        // Slopes that never overshoot (the ball never goes backwards), then eased towards zero so the
        // ball slows on every beat.
        slope[0] = d[0];
        slope[n - 1] = d[n - 2];

        for (int i = 1; i < n - 1; i++)
            slope[i] = d[i - 1] * d[i] <= 0f
                ? 0f
                : 2f * d[i - 1] * d[i] / (d[i - 1] + d[i]);

        for (int i = 0; i < n; i++)
            slope[i] *= KeyFlow;

        keys = clean.ToArray();
        keySlope = slope;
        keyedSeconds = keys[n - 1].x;
    }

    // How far along the whole track (0..1) the ball is, u seconds after it started to slide.
    private float KeyedProgress(float u)
    {
        int n = keys.Length;

        if (u <= keys[0].x)
            return keys[0].y;

        if (u >= keys[n - 1].x)
            return keys[n - 1].y;

        int i = 0;

        while (i < n - 2 && u > keys[i + 1].x)
            i++;

        float h = keys[i + 1].x - keys[i].x;
        float t = (u - keys[i].x) / h;
        float t2 = t * t, t3 = t2 * t;

        float h00 = 2f * t3 - 3f * t2 + 1f;
        float h10 = t3 - 2f * t2 + t;
        float h01 = -2f * t3 + 3f * t2;
        float h11 = t3 - t2;

        return h00 * keys[i].y + h10 * h * keySlope[i] +
               h01 * keys[i + 1].y + h11 * h * keySlope[i + 1];
    }

    // Everything fades in as it appears, like an osu slider: the track, the
    // first circle, the arrows and the closing ring come up together. (A slider
    // that is spawned late has already faded in part of the way.)
    private void ApplyAppear()
    {
        if (appearDone)
            return;

        appear = appearTime <= 0.001f ? 1f : Mathf.Clamp01(t / appearTime);

        for (int i = 0; i < fadeList.Count; i++)
        {
            if (fadeList[i] == null)
                continue;

            Color c = fadeList[i].color;
            c.a = fadeBase[i] * appear;
            fadeList[i].color = c;
        }

        if (ringSr != null && !ringPopping)
            ringSr.color = new Color(1f, 1f, 1f, appear);

        if (appear >= 1f)
            appearDone = true;
    }

    private static Color ColourOf(OffbeatAttackColor c)
    {
        switch (c)
        {
            case OffbeatAttackColor.Red: return new Color(0.95f, 0.12f, 0.18f);
            case OffbeatAttackColor.Blue: return new Color(0.2f, 0.4f, 1f);
            case OffbeatAttackColor.Yellow: return new Color(1f, 0.85f, 0.15f);
            default: return new Color(0.04f, 0.9f, 0.2f);
        }
    }

    // ---------------------------------------------------------------- track

    private void BuildTrack()
    {
        List<Vector2> control = new List<Vector2>();

        if (s.straightPath != null)
            foreach (Vector2 p in s.straightPath)
                control.Add(s.position + p);

        if (control.Count < 2)
        {
            control.Clear();
            control.Add(s.position);
            control.Add(s.position + new Vector2(4f, 0f));
        }

        List<Vector2> dense;

        switch (s.sliderShape)
        {
            case OffbeatSliderShape.Arc: dense = ArcPoints(control); break;
            case OffbeatSliderShape.Bezier: dense = BezierPoints(control); break;
            case OffbeatSliderShape.Catmull: dense = CatmullPoints(control); break;
            default: dense = new List<Vector2>(control); break;
        }

        Resample(dense);
    }

    // Straight lines between the points.
    private static void AddLine(List<Vector2> into, Vector2 a, Vector2 b)
    {
        int n = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(a, b) / Step));

        for (int i = 0; i <= n; i++)
            into.Add(Vector2.Lerp(a, b, i / (float)n));
    }

    // A perfect circle through three points (falls back to lines if they
    // are in a straight line).
    private static List<Vector2> ArcPoints(List<Vector2> c)
    {
        List<Vector2> r = new List<Vector2>();

        if (c.Count < 3)
        {
            AddLine(r, c[0], c[c.Count - 1]);
            return r;
        }

        Vector2 a = c[0], b = c[1], d = c[2];
        float det = 2f * (a.x * (b.y - d.y) + b.x * (d.y - a.y) + d.x * (a.y - b.y));

        if (Mathf.Abs(det) < 1e-4f)
        {
            AddLine(r, a, b);
            AddLine(r, b, d);
            return r;
        }

        float a2 = a.sqrMagnitude, b2 = b.sqrMagnitude, d2 = d.sqrMagnitude;
        Vector2 centre = new Vector2(
            (a2 * (b.y - d.y) + b2 * (d.y - a.y) + d2 * (a.y - b.y)) / det,
            (a2 * (d.x - b.x) + b2 * (a.x - d.x) + d2 * (b.x - a.x)) / det);

        float radius = Vector2.Distance(centre, a);
        float a0 = Mathf.Atan2(a.y - centre.y, a.x - centre.x);
        float a1 = Mathf.Atan2(b.y - centre.y, b.x - centre.x);
        float aEnd = Mathf.Atan2(d.y - centre.y, d.x - centre.x);

        // Which way round goes through the middle point?
        float cross = (b.x - a.x) * (d.y - a.y) - (b.y - a.y) * (d.x - a.x);
        bool ccw = cross > 0f;
        float sweep = aEnd - a0;

        if (ccw)
        {
            while (sweep <= 0f) sweep += Mathf.PI * 2f;
        }
        else
        {
            while (sweep >= 0f) sweep -= Mathf.PI * 2f;
        }

        int n = Mathf.Max(4, Mathf.CeilToInt(Mathf.Abs(sweep) * radius / Step));

        for (int i = 0; i <= n; i++)
        {
            float ang = a0 + sweep * (i / (float)n);
            r.Add(centre + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * radius);
        }

        return r;
    }

    // Bezier curves. Like osu, a point written twice in a row ends one curve
    // and starts the next, which makes a sharp corner.
    private static List<Vector2> BezierPoints(List<Vector2> c)
    {
        List<Vector2> r = new List<Vector2>();
        List<Vector2> seg = new List<Vector2>();

        for (int i = 0; i < c.Count; i++)
        {
            seg.Add(c[i]);

            bool corner = i + 1 < c.Count && (c[i + 1] - c[i]).sqrMagnitude < 1e-6f;

            if (corner)
            {
                if (seg.Count >= 2)
                    AddBezier(r, seg);

                seg.Clear();
                seg.Add(c[i]);      // the next curve starts on the corner
                i++;                // skip the duplicate
            }
        }

        if (seg.Count >= 2)
            AddBezier(r, seg);

        if (r.Count == 0)
            AddLine(r, c[0], c[c.Count - 1]);

        return r;
    }

    private static void AddBezier(List<Vector2> into, List<Vector2> p)
    {
        float poly = 0f;

        for (int i = 1; i < p.Count; i++)
            poly += Vector2.Distance(p[i - 1], p[i]);

        int n = Mathf.Max(4, Mathf.CeilToInt(poly / Step));
        Vector2[] tmp = new Vector2[p.Count];

        for (int i = 0; i <= n; i++)
        {
            float u = i / (float)n;

            for (int k = 0; k < p.Count; k++)
                tmp[k] = p[k];

            for (int level = p.Count - 1; level > 0; level--)
                for (int k = 0; k < level; k++)
                    tmp[k] = Vector2.Lerp(tmp[k], tmp[k + 1], u);

            into.Add(tmp[0]);
        }
    }

    // Catmull-Rom: a smooth curve through every point.
    private static List<Vector2> CatmullPoints(List<Vector2> c)
    {
        List<Vector2> r = new List<Vector2>();

        for (int i = 0; i < c.Count - 1; i++)
        {
            Vector2 p0 = c[Mathf.Max(i - 1, 0)];
            Vector2 p1 = c[i];
            Vector2 p2 = c[i + 1];
            Vector2 p3 = c[Mathf.Min(i + 2, c.Count - 1)];

            int n = Mathf.Max(4, Mathf.CeilToInt(Vector2.Distance(p1, p2) / Step));

            for (int k = 0; k <= n; k++)
            {
                float u = k / (float)n, u2 = u * u, u3 = u2 * u;

                r.Add(0.5f * ((2f * p1) + (-p0 + p2) * u +
                              (2f * p0 - 5f * p1 + 4f * p2 - p3) * u2 +
                              (-p0 + 3f * p1 - 3f * p2 + p3) * u3));
            }
        }

        return r;
    }

    // Evenly spaced samples along the curve, so distance = index * Step.
    private void Resample(List<Vector2> dense)
    {
        track = new List<Vector2>();
        List<float> cl = new List<float>();

        float total = 0f;
        List<float> acc = new List<float> { 0f };

        for (int i = 1; i < dense.Count; i++)
        {
            total += Vector2.Distance(dense[i - 1], dense[i]);
            acc.Add(total);
        }

        length = Mathf.Max(total, 0.2f);

        int n = Mathf.Max(2, Mathf.CeilToInt(length / Step));
        int seg = 1;

        for (int i = 0; i <= n; i++)
        {
            float d = Mathf.Min(length, i * (length / n));

            while (seg < acc.Count - 1 && acc[seg] < d)
                seg++;

            float span = Mathf.Max(1e-5f, acc[seg] - acc[seg - 1]);
            float k = Mathf.Clamp01((d - acc[seg - 1]) / span);

            track.Add(Vector2.Lerp(dense[seg - 1], dense[seg], k));
            cl.Add(d);
        }

        cum = cl.ToArray();
    }

    // Position and direction a given distance along one span.
    private Vector2 PointAt(float d, out Vector2 dir)
    {
        d = Mathf.Clamp(d, 0f, length);

        float f = d / length * (track.Count - 1);
        int i = Mathf.Clamp(Mathf.FloorToInt(f), 0, track.Count - 2);
        float k = f - i;

        dir = (track[i + 1] - track[i]).normalized;
        return Vector2.Lerp(track[i], track[i + 1], k);
    }

    // Distance along the whole slider -> position on the track, going back
    // and forth for repeats.
    private Vector2 BallAt(float travelled, out Vector2 dir, out int span, out float local)
    {
        span = Mathf.Clamp(Mathf.FloorToInt(travelled / length), 0, spans - 1);
        float inSpan = Mathf.Clamp(travelled - span * length, 0f, length);
        bool back = span % 2 == 1;
        local = back ? length - inSpan : inSpan;

        Vector2 p = PointAt(local, out dir);

        if (back)
            dir = -dir;

        return p;
    }

    // --------------------------------------------------------------- sprites

    private static Vector3 Snap(Vector2 p)
    {
        return new Vector3(Mathf.Round(p.x * PPU) / PPU, Mathf.Round(p.y * PPU) / PPU, 0f);
    }

    private Sprite MakeSprite(int w, int h, Func<int, int, Color32> pixel, float ppu)
    {
        Color32[] px = new Color32[w * h];

        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                px[y * w + x] = pixel(x, y);        // y = 0 is the bottom row

        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.SetPixels32(px);
        tex.Apply();
        assets.Add(tex);

        Sprite sp = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), ppu);
        assets.Add(sp);
        return sp;
    }

    private void BuildSprites()
    {
        plusSprite = MakeSprite(3, 3, delegate (int x, int y)
        {
            bool on = x == 1 || y == 1;
            return on ? new Color32(255, 255, 255, 255) : new Color32(0, 0, 0, 0);
        }, PPU);

        dotSprite = MakeSprite(2, 2, delegate (int x, int y)
        {
            return new Color32(255, 255, 255, 255);
        }, PPU);

        ringSprite = MakeSprite(48, 48, delegate (int x, int y)
        {
            float dx = x - 23.5f, dy = y - 23.5f;
            float d = Mathf.Sqrt(dx * dx + dy * dy);
            return (d <= 23.6f && d >= 21.0f) ? new Color32(255, 255, 255, 255)
                                               : new Color32(0, 0, 0, 0);
        }, PPU);

        // A right-pointing arrow head, 9 x 9 pixels.
        chevronSprite = MakeSprite(9, 9, delegate (int x, int y)
        {
            int dy = Mathf.Abs(y - 4);
            bool on = (x == 6 - dy || x == 5 - dy) && dy <= 4 && x >= 0 && x <= 8;
            return on ? new Color32(255, 255, 255, 255) : new Color32(0, 0, 0, 0);
        }, PPU);
    }

    private Sprite LoadOrb()
    {
        string n;

        switch (s.color)
        {
            case OffbeatAttackColor.Red: n = "orb_red"; break;
            case OffbeatAttackColor.Blue: n = "orb_blue"; break;
            case OffbeatAttackColor.Yellow: n = "orb_yellow"; break;
            default: n = "orb_green"; break;
        }

        return Resources.Load<Sprite>("Attacks/" + n);
    }

    private SpriteRenderer AddRenderer(string name, Sprite sprite, int order, Vector2 pos,
                                       float scale, Color c, bool fades)
    {
        GameObject g = new GameObject(name);
        g.transform.SetParent(transform, false);
        g.transform.position = Snap(pos);
        g.transform.localScale = new Vector3(scale, scale, 1f);

        SpriteRenderer sr = g.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = c;
        sr.sortingOrder = order;
        sr.maskInteraction = maskInside ? SpriteMaskInteraction.VisibleInsideMask
                                        : SpriteMaskInteraction.None;

        if (sprite != null && sprite.texture != null)
            OffbeatAttackSkin.AssignMaterial(
                sr, sprite.texture, "sl_" + sprite.texture.GetHashCode());

        if (fades)
        {
            fadeList.Add(sr);
            fadeBase.Add(c.a);
        }

        return sr;
    }

    // ---------------------------------------------------------------- visuals

    private void BuildVisuals()
    {
        // Track body: stamped discs along the path (a white edge, then a dark
        // tinted middle), in one texture.
        float pad = ballRadius + 3f / PPU;
        Vector2 min = track[0], max = track[0];

        foreach (Vector2 p in track)
        {
            min = Vector2.Min(min, p);
            max = Vector2.Max(max, p);
        }

        float ox = Mathf.Floor((min.x - pad) * PPU) / PPU;
        float oy = Mathf.Floor((min.y - pad) * PPU) / PPU;
        int w = Mathf.CeilToInt((max.x + pad - ox) * PPU) + 1;
        int h = Mathf.CeilToInt((max.y + pad - oy) * PPU) + 1;

        w = Mathf.Min(w, 1024);
        h = Mathf.Min(h, 1024);

        bodyPx = new Color32[w * h];
        bodyW = w;
        bodyH = h;
        bodyOx = ox;
        bodyOy = oy;
        bodyROut = Mathf.Max(3, Mathf.RoundToInt(ballRadius * PPU));
        bodyRIn = Mathf.Max(1, bodyROut - 2);
        bodyEdge = new Color32(255, 255, 255, 255);
        bodyFill = new Color32(
            (byte)(14 + colour.r * 38), (byte)(14 + colour.g * 38),
            (byte)(18 + colour.b * 38), 235);

        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;
        bodyTex = tex;
        assets.Add(tex);
        StampBody(0, track.Count - 1);

        Sprite body = Sprite.Create(tex, new Rect(0, 0, w, h), Vector2.zero, PPU);
        assets.Add(body);

        GameObject bodyObject = new GameObject("Slider Body");
        bodyObject.transform.SetParent(transform, false);
        bodyObject.transform.position = new Vector3(ox, oy, 0f);

        SpriteRenderer bodySr = bodyObject.AddComponent<SpriteRenderer>();
        bodySr.sprite = body;
        bodySr.sortingOrder = -7;
        bodySr.maskInteraction = maskInside ? SpriteMaskInteraction.VisibleInsideMask
                                            : SpriteMaskInteraction.None;
        OffbeatAttackSkin.AssignMaterial(bodySr, tex, "sl_" + tex.GetHashCode());
        fadeList.Add(bodySr);
        fadeBase.Add(1f);

        Sprite orb = LoadOrb();
        float orbScale = orb != null ? diameter / orb.bounds.size.x : 1f;
        float ringNatural = ringSprite.bounds.size.x;

        Vector2 start = track[0];
        Vector2 end = track[track.Count - 1];

        // Ticks along the track: one every TickSpacing, or, for a slider that keeps time with the
        // song, one on every beat the ball lands on.
        if (keys != null)
        {
            if (spans == 1)
            {
                for (int i = 1; i < keys.Length - 1; i++)
                {
                    float dist = keys[i].y * length;

                    if (dist < 0.25f || dist > length - 0.25f)
                        continue;

                    Tick tk = new Tick();
                    tk.dist = dist;
                    Vector2 d;
                    Vector2 tp = PointAt(tk.dist, out d);
                    tk.sr = AddRenderer("Tick", dotSprite, -6, tp, 1f, Color.white, true);
                    ticks.Add(tk);
                }
            }
        }
        else
        {
            int tickCount = Mathf.FloorToInt((length - 0.35f) / TickSpacing);

            for (int i = 1; i <= tickCount; i++)
            {
                Tick tk = new Tick();
                tk.dist = i * TickSpacing;
                Vector2 d;
                Vector2 tp = PointAt(tk.dist, out d);
                tk.sr = AddRenderer("Tick", dotSprite, -6, tp, 1f, Color.white, true);
                ticks.Add(tk);
            }
        }

        // The far end of the track, and arrows where the ball turns round.
        endCapSr = AddRenderer("End", orb, -5, end, orbScale,
                               new Color(1f, 1f, 1f, 0.35f), true);

        if (spans > 1)
        {
            Vector2 dEnd;
            PointAt(length, out dEnd);
            endArrowSr = AddRenderer("End Arrow", chevronSprite, -4, end, 2f,
                                     Color.white, true);
            endArrowSr.transform.rotation = Quaternion.Euler(
                0f, 0f, Mathf.Atan2(-dEnd.y, -dEnd.x) * Mathf.Rad2Deg);

            if (spans > 2)
            {
                Vector2 dStart;
                PointAt(0f, out dStart);
                startArrowSr = AddRenderer("Start Arrow", chevronSprite, -2, start, 2f,
                                           Color.white, true);
                startArrowSr.transform.rotation = Quaternion.Euler(
                    0f, 0f, Mathf.Atan2(dStart.y, dStart.x) * Mathf.Rad2Deg);
            }
        }

        // First circle, closing ring, ball and follow circle.
        headSr = AddRenderer("Head", orb, -3, start, orbScale,
                             new Color(1f, 1f, 1f, 0.9f), true);

        ringSr = AddRenderer("Approach Ring", ringSprite, -1, start,
                             diameter * 2.6f / ringNatural, Color.white, false);

        ballSr = AddRenderer("Ball", orb, -2, start, orbScale * 0.9f,
                             new Color(1f, 1f, 1f, 1f), true);
        ballSr.enabled = false;
        ballBaseScale = orbScale * 0.9f;

        followSr = AddRenderer("Follow Circle", ringSprite, -1, start,
                               followRadius * 2f / ringNatural, new Color(1f, 1f, 1f, 0.6f), true);
        followSr.enabled = false;
    }

    // ------------------------------------------------------------------ update

    void Update()
    {
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        t += dt;

        UpdateSparks(dt);

        // The ring reached the circle: it flashes, swells and fades.
        if (ringPopping && ringSr != null)
        {
            ringPopT += dt;
            float k = Mathf.Clamp01(ringPopT / 0.2f);
            float natural = ringSprite.bounds.size.x;
            float w = diameter * Mathf.Lerp(1f, ringPopGrow, k);

            ringSr.transform.localScale = Vector3.one * (w / natural);
            ringSr.color = new Color(1f, 1f, 1f, 1f - k);

            if (k >= 1f)
            {
                ringSr.enabled = false;
                ringPopping = false;
            }
        }

        if (state == State.Fading)
        {
            fadeT += dt;
            float k = Mathf.Clamp01(fadeT / (finishedWell ? 0.4f : 0.3f));

            if (finishedWell)
            {
                float grow = Mathf.Lerp(1f, 1.7f, k);

                if (ballSr != null)
                    ballSr.transform.localScale = new Vector3(
                        popBallScale * grow, popBallScale * grow, 1f);

                if (endCapSr != null)
                    endCapSr.transform.localScale = new Vector3(
                        popEndScale * grow, popEndScale * grow, 1f);
            }

            for (int i = 0; i < fadeList.Count; i++)
            {
                if (fadeList[i] == null) continue;

                Color c = fadeList[i].color;
                c.a = fadeBase[i] * (1f - k);
                fadeList[i].color = c;
            }

            if (k >= 1f && sparks.Count == 0)
                Destroy(gameObject);

            return;
        }

        if (state == State.Approach)
        {
            ApplyAppear();
            UpdateApproach();
            return;
        }

        UpdateSliding(dt);
    }

    private void UpdateApproach()
    {
        float k = Mathf.Clamp01(t / approach);
        float mult = Mathf.Lerp(2.6f, 1f, k);
        ringSr.transform.localScale = Vector3.one * (diameter * mult / ringSprite.bounds.size.x);

        // Blink in the last moments, like the other orbs.
        float left = approach - t;

        if (left < 0.3f && headSr != null)
        {
            Color c = headSr.color;
            c.a = ((Mathf.FloorToInt(left * 14f) % 2 == 0) ? 0.9f : 0.35f) * appear;
            headSr.color = c;
        }

        if (t < approach)
            return;

        bool hit = player != null &&
                   Vector2.Distance(player.position, track[0]) <= headRadius;

        if (hit)
        {
            // Graded by how near the middle of the first circle you are.
            OffbeatScore.Judge(
                OffbeatScore.GradeFromDistance(
                    Vector2.Distance(player.position, track[0]) / Mathf.Max(0.01f, headRadius)),
                track[0]);

            if (onHeadHit != null) onHeadHit();

            Burst(track[0], 12, 3f);
            headSr.color = new Color(1f, 1f, 1f, 0.45f);

            // With no repeats the first circle goes as soon as it is hit.
            if (spans == 1)
                headSr.enabled = false;

            ringPopping = true;
            ringPopT = 0f;
            ballSr.enabled = true;
            state = State.Sliding;
        }
        else
        {
            OffbeatScore.Judge(OffbeatGrade.Miss, track[0]);
            Strike();
            Burst(track[0], 5, 2f);
            ringPopping = true;
            ringPopT = 0f;
            broken = true;
            BeginFade();
        }
    }

    private void UpdateSliding(float dt)
    {
        float u = t - approach;
        float total = length * spans;
        float travelled = keys != null ? total * KeyedProgress(u) : speed * u;

        // The ball lands on a beat: a little swell (the tick pops as the ball passes it).
        if (keys != null)
        {
            pulseAge += dt;

            while (nextKey < keys.Length && u >= keys[nextKey].x)
            {
                pulseAge = Mathf.Max(0f, u - keys[nextKey].x);
                nextKey++;
            }
        }

        if (keys != null ? u >= keyedSeconds : travelled >= total)
        {
            Vector2 d; int sp; float lc;
            Vector2 endPos = BallAt(total, out d, out sp, out lc);

            if (!broken)
            {
                finishedWell = true;

                // Graded by how much of the ride you stayed on the ball.
                float rideTime = keys != null ? keyedSeconds : total / speed;
                float average = distSum / Mathf.Max(0.01f, rideTime);
                OffbeatScore.Judge(OffbeatScore.GradeFromDistance(average), endPos);
                Burst(endPos, 24, 5f);

                // Pop: a ring bursts out of the end circle, which flashes
                // bright while the ball swells and fades.
                ringSr.enabled = true;
                ringSr.transform.position = Snap(endPos);
                ringPopping = true;
                ringPopT = 0f;
                ringPopGrow = 1.9f;

                if (endCapSr != null)
                {
                    endCapSr.transform.position = Snap(endPos);
                    endCapSr.enabled = true;
                    endCapSr.color = Color.white;
                    int ci = fadeList.IndexOf(endCapSr);
                    if (ci >= 0) fadeBase[ci] = 1f;
                }

                ballSr.transform.position = Snap(endPos);
                ballSr.color = Color.white;
                popBallScale = ballSr.transform.localScale.x;
                popEndScale = endCapSr != null ? endCapSr.transform.localScale.x : 1f;
            }

            BeginFade();
            return;
        }

        Vector2 dir; int span; float local;
        Vector2 ball = BallAt(travelled, out dir, out span, out local);

        UpdateVisuals(travelled);

        if (broken || player == null)
            return;

        float away = Vector2.Distance(player.position, ball) / ballRadius;

        // Average of how far from the ball's exact middle you were. Off the
        // ball counts as at least its edge (and up to 1.5 for far off).
        distSum += Mathf.Min(away, 1.5f) * dt;

        bool inside = away <= 1f;

        if (inside)
            offTime = 0f;
        else
        {
            offTime += dt;
            offTotal += dt;
        }

        if (offTime > LeaveGrace)
        {
            broken = true;
            OffbeatScore.Judge(OffbeatGrade.Miss, ball);
            Strike();
            Burst(ball, 6, 2.5f);
            ballSr.color = new Color(0.5f, 0.5f, 0.5f, 0.8f);
            followSr.enabled = false;
            BeginFade();
        }
    }

    private void UpdateVisuals(float travelled)
    {
        if (state != State.Sliding || ballSr == null)
            return;

        Vector2 dir; int span; float local;
        Vector2 ball = BallAt(travelled, out dir, out span, out local);

        ballSr.transform.position = Snap(ball);
        followSr.transform.position = Snap(ball);

        // On every beat the ball swells a little and settles back.
        if (keys != null && state == State.Sliding)
        {
            float swell = Mathf.Max(0f, 1f - pulseAge / PulseSeconds);
            float k = ballBaseScale * (1f + PulseSwell * swell * swell);
            ballSr.transform.localScale = new Vector3(k, k, 1f);
        }

        // On the last run along the track, the part behind the ball
        // disappears as it goes. Earlier runs keep the whole track.
        if (span == spans - 1)
        {
            bool forward = span % 2 == 0;
            int idx = Mathf.Clamp(
                Mathf.FloorToInt(local / length * (track.Count - 1)), 0, track.Count - 1);

            // The circle the ball has just left goes too.
            if (forward && local > 0.05f && headSr != null)
                headSr.enabled = false;

            if (!forward && local < length - 0.05f && endCapSr != null)
                endCapSr.enabled = false;

            if (Time.time - lastBodyRedraw > 0.04f)
            {
                int from = forward ? idx : 0;
                int to = forward ? track.Count - 1 : idx;

                if (from != bodyFrom || to != bodyTo)
                {
                    lastBodyRedraw = Time.time;
                    StampBody(from, to);
                }
            }
        }
        else if (bodyFrom != 0 || bodyTo != track.Count - 1)
        {
            StampBody(0, track.Count - 1);
        }

        bool inside = player != null &&
                      Vector2.Distance(player.position, ball) <= ballRadius;

        // The ball flashes red while the player is off it.
        if (!broken)
            ballSr.color = inside
                ? Color.white
                : new Color(1f, 0.25f, 0.25f, 0.6f + 0.4f * Mathf.Abs(Mathf.Sin(Time.time * 18f)));

        // New span: all the ticks come back.
        if (span != lastSpan)
        {
            lastSpan = span;

            foreach (Tick tk in ticks)
                if (tk.sr != null)
                    tk.sr.enabled = true;
        }

        // Ticks the ball has passed in this span disappear (with a little pop).
        for (int i = 0; i < ticks.Count; i++)
        {
            Tick tk = ticks[i];
            if (tk.sr == null || !tk.sr.enabled) continue;

            bool back = span % 2 == 1;
            bool passed = back ? tk.dist >= local : tk.dist <= local;

            if (passed)
            {
                tk.sr.enabled = false;
                Burst(tk.sr.transform.position, 3, 1.4f);
            }
        }

        // The turn-round arrows show only while the ball still has to turn there.
        if (endArrowSr != null)
        {
            int k = span % 2 == 0 ? span : span + 1;
            endArrowSr.enabled = k < spans - 1;
        }

        if (startArrowSr != null)
        {
            int k = span % 2 == 1 ? span : span + 1;
            startArrowSr.enabled = k < spans - 1;
        }
    }

    // The track body is drawn into one texture. A slider that doesn't repeat
    // erases the part behind the ball as it goes (StampBody from a later point).
    private Color32[] bodyPx;
    private Texture2D bodyTex;
    private int bodyW, bodyH, bodyROut, bodyRIn, bodyFrom = -1, bodyTo = -1;
    private float bodyOx, bodyOy;
    private Color32 bodyEdge, bodyFill;
    private float lastBodyRedraw;

    private void StampBody(int from, int to)
    {
        if (bodyPx == null || bodyTex == null)
            return;

        bodyFrom = from;
        bodyTo = to;
        System.Array.Clear(bodyPx, 0, bodyPx.Length);

        // Two passes so the edge never covers the middle of a crossing.
        for (int pass = 0; pass < 2; pass++)
        {
            int r = pass == 0 ? bodyROut : bodyRIn;
            Color32 c = pass == 0 ? bodyEdge : bodyFill;

            for (int i = from; i <= to && i < track.Count; i++)
            {
                Vector2 p = track[i];
                int cx = Mathf.RoundToInt((p.x - bodyOx) * PPU);
                int cy = Mathf.RoundToInt((p.y - bodyOy) * PPU);

                for (int y = -r; y <= r; y++)
                {
                    int yy = cy + y;
                    if (yy < 0 || yy >= bodyH) continue;

                    for (int x = -r; x <= r; x++)
                    {
                        int xx = cx + x;
                        if (xx < 0 || xx >= bodyW) continue;
                        if (x * x + y * y > r * r) continue;

                        bodyPx[yy * bodyW + xx] = c;
                    }
                }
            }
        }

        bodyTex.SetPixels32(bodyPx);
        bodyTex.Apply();
    }

    private int lastSpan = -1;
    private bool ringPopping;
    private float ringPopGrow = 1.35f;
    private float popBallScale, popEndScale;
    private float ringPopT;

    private void Strike()
    {
        if (health != null && !health.IsDead)
            health.TakeDamage(1);
    }

    private void BeginFade()
    {
        state = State.Fading;
        fadeT = 0f;
        followSr.enabled = false;
    }

    // ----------------------------------------------------------------- sparks

    private void Burst(Vector2 centre, int count, float speedMax)
    {
        for (int i = 0; i < count; i++)
        {
            float a = UnityEngine.Random.value * Mathf.PI * 2f;
            float sp = UnityEngine.Random.Range(speedMax * 0.4f, speedMax);

            Spark k = new Spark();
            GameObject g = new GameObject("Slider Spark");
            g.transform.SetParent(transform, false);
            g.transform.localScale = new Vector3(2f, 2f, 1f);

            k.tr = g.transform;
            k.sr = g.AddComponent<SpriteRenderer>();
            k.sr.sprite = plusSprite;
            k.sr.sortingOrder = -1;
            k.sr.maskInteraction = maskInside ? SpriteMaskInteraction.VisibleInsideMask
                                              : SpriteMaskInteraction.None;
            OffbeatAttackSkin.AssignMaterial(
                k.sr, plusSprite.texture, "sl_" + plusSprite.texture.GetHashCode());

            k.colour = i % 4 == 0 ? Color.white : colour;
            k.sr.color = k.colour;
            k.pos = centre;
            k.vel = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * sp;
            k.life = k.maxLife = UnityEngine.Random.Range(0.3f, 0.55f);
            k.tr.position = Snap(k.pos);
            sparks.Add(k);
        }
    }

    private void UpdateSparks(float dt)
    {
        for (int i = sparks.Count - 1; i >= 0; i--)
        {
            Spark k = sparks[i];
            k.life -= dt;

            if (k.life <= 0f)
            {
                Destroy(k.tr.gameObject);
                sparks.RemoveAt(i);
                continue;
            }

            k.pos += k.vel * dt;
            k.vel *= 1f - 2.5f * dt;
            k.tr.position = Snap(k.pos);

            Color c = k.colour;
            c.a = Mathf.Clamp01(k.life / k.maxLife * 2f);
            k.sr.color = c;
        }
    }

    void OnDestroy()
    {
        foreach (UnityEngine.Object o in assets)
            if (o != null)
                Destroy(o);
    }
}
