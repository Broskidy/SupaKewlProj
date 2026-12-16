using UnityEngine;

// Covers the whole game screen in black for a short time. Used before the
// arena changes shape: the screen cuts to black, a sound plays, and when the
// screen comes back the arena has changed.
//
// Two ways to use it:
//  * Show(seconds)  - black for a fixed time.
//  * Hold(limit) and then ReleaseAfterFrames(n) - black until the stage
//    player says the arena has really changed, plus a couple of frames so
//    everything that moves with it (walls, board, HUD) has caught up. This is
//    what arena changes use. With a fixed timer, the screen could come back a
//    frame or two before the new arena was in place and flash the OLD arena.
//
// Drawn with OnGUI at a very low depth, so it also covers the strike
// column and everything else.
public class OffbeatScreenBlackout : MonoBehaviour
{
    private Texture2D black;
    private float until;

    private bool holding;
    private float holdLimit;
    private int releaseFrame = -1;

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
        holding = false;
        releaseFrame = -1;
        until = Time.unscaledTime + Mathf.Max(0f, seconds);
    }

    // Goes black right now and stays black until ReleaseAfterFrames is
    // called. The limit is only a safety net so a mistake can never leave the
    // game black.
    public void Hold(float limitSeconds)
    {
        holding = true;
        releaseFrame = -1;
        holdLimit = Time.unscaledTime + Mathf.Max(0.1f, limitSeconds);
    }

    // The screen comes back this many frames from now (the frame this is
    // called in counts as the first black one).
    public void ReleaseAfterFrames(int frames)
    {
        if (holding)
            releaseFrame = Time.frameCount + Mathf.Max(1, frames);
    }

    public void HideNow()
    {
        until = 0f;
        holding = false;
        releaseFrame = -1;
    }

    public bool IsBlack()
    {
        if (holding)
        {
            if (releaseFrame >= 0 && Time.frameCount >= releaseFrame)
                holding = false;
            else if (Time.unscaledTime >= holdLimit)
                holding = false;
            else
                return true;
        }

        return Time.unscaledTime < until;
    }

    private void OnGUI()
    {
        if (black == null || !IsBlack())
            return;

        // Lower depth is drawn later (on top of everything else).
        GUI.depth = -10000;

        GUI.DrawTexture(
            new Rect(0f, 0f, Screen.width, Screen.height),
            black, ScaleMode.StretchToFill);
    }
}
