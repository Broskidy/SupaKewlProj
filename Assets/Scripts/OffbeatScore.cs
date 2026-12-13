using System;

// A tiny message board: anything that counts as a clean hit (a caught orb, a
// cut block, a DDR arrow that reached its end, a landed piano tile) calls
// OffbeatScore.Success(). The combo counter listens.
public static class OffbeatScore
{
    public static event Action OnSuccess;

    public static void Success()
    {
        if (OnSuccess != null)
            OnSuccess();
    }
}
