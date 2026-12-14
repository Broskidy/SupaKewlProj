using UnityEngine;

// One small pixel star that flies off and fades on its own, so it keeps
// going even after the thing that made it has been destroyed.
public class OffbeatSparkBit : MonoBehaviour
{
    private const float PPU = 24f;

    private static Sprite plus;

    private Vector2 pos, vel;
    private float life, maxLife;
    private Color colour;
    private SpriteRenderer sr;

    public static void Spawn(Vector2 position, Vector2 velocity, float seconds,
                             Color c, float scale, int order, bool clipToArena)
    {
        if (plus == null)
        {
            Texture2D tex = new Texture2D(3, 3, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            Color32[] px = new Color32[9];

            for (int y = 0; y < 3; y++)
                for (int x = 0; x < 3; x++)
                    px[y * 3 + x] = (x == 1 || y == 1)
                        ? new Color32(255, 255, 255, 255)
                        : new Color32(0, 0, 0, 0);

            tex.SetPixels32(px);
            tex.Apply();
            plus = Sprite.Create(tex, new Rect(0, 0, 3, 3), new Vector2(0.5f, 0.5f), PPU);
            plus.name = "sparkbit";
        }

        GameObject g = new GameObject("Spark Bit");
        g.transform.localScale = new Vector3(scale, scale, 1f);

        OffbeatSparkBit b = g.AddComponent<OffbeatSparkBit>();
        b.sr = g.AddComponent<SpriteRenderer>();
        b.sr.sprite = plus;
        b.sr.sortingOrder = order;
        b.sr.maskInteraction = clipToArena ? SpriteMaskInteraction.VisibleInsideMask
                                           : SpriteMaskInteraction.None;
        OffbeatAttackSkin.AssignMaterial(b.sr, plus.texture, "sparkbit");

        b.pos = position;
        b.vel = velocity;
        b.life = b.maxLife = seconds;
        b.colour = c;
        b.sr.color = c;
        g.transform.position = Snap(position);
    }

    private static Vector3 Snap(Vector2 p)
    {
        return new Vector3(Mathf.Round(p.x * PPU) / PPU, Mathf.Round(p.y * PPU) / PPU, 0f);
    }

    void Update()
    {
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        life -= dt;

        if (life <= 0f)
        {
            Destroy(gameObject);
            return;
        }

        pos += vel * dt;
        vel *= 1f - 2f * dt;
        transform.position = Snap(pos);

        Color c = colour;
        c.a = Mathf.Clamp01(life / maxLife * 2f);
        sr.color = c;
    }
}
