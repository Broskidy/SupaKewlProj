using UnityEngine;

// Covers the whole game screen in black for a short time. Used before the
// arena changes shape: the screen cuts to black, a sound plays, and when the
// screen comes back the arena has changed.
//
// Drawn with OnGUI at a very low depth, so it also covers the strike
// column and everything else.
public class OffbeatScreenBlackout : MonoBehaviour
{
    private Texture2D black;
    private float until;

    private void Awake()
    {
        black = new Texture2D(1, 1);
        black.SetPixel(0, 0, Color.black);
        black.Apply();
    }

    private void OnDestroy()
    {
        if (black != null)
            Destroy(black);
    }

    // Goes black right now, for this many seconds.
    public void Show(float seconds)
    {
        until = Time.time + Mathf.Max(0f, seconds);
    }

    public void HideNow()
    {
        until = 0f;
    }

    private void OnGUI()
    {
        if (black == null || Time.time >= until)
            return;

        // Lower depth is drawn later (on top of everything else).
        GUI.depth = -10000;

        GUI.DrawTexture(
            new Rect(0f, 0f, Screen.width, Screen.height),
            black, ScaleMode.StretchToFill);
    }
}
