using System;
using UnityEngine;

// How well a hit was done, best first.
public enum OffbeatGrade
{
    Perfect,
    Excellent,
    Nice,
    Good,
    Bad,
    Miss
}

// A tiny message board. Anything that counts as a clean hit calls
// OffbeatScore.Success() (the combo listens). Hits that can be graded call
// OffbeatScore.Judge(): that shows the grade, adds points, and counts as a
// success unless it was a Miss.
public static class OffbeatScore
{
    public static event Action OnSuccess;
    public static event Action<OffbeatGrade, Vector2, int> OnJudge;

    public static event Action OnPoints;

    public static int Total { get; private set; }

    // How many clean hits in a row (breaks on a strike).
    public static int Streak { get; private set; }

    // Every hit is worth BasePoints times its grade's multiplier, so the
    // score goes up in 250s, 150s, 100s, 50s and 20s.
    private const int BasePoints = 10;
    private static readonly int[] Multiplier = { 25, 15, 10, 5, 2, 0 };

    public static void Success()
    {
        Streak++;

        if (OnSuccess != null)
            OnSuccess();
    }

    public static void ResetScore()
    {
        Total = 0;
        Streak = 0;
    }

    public static void BreakStreak()
    {
        Streak = 0;
    }

    // Hits that have no grade (Geometry Dash). They are worth points only
    // through the combo: 50 x a multiplier that grows by 1 every 10 in a row.
    public static void ComboHit()
    {
        Success();

        AddPoints(50 * (1 + Streak / 10));
    }

    public static void AddPoints(int points)
    {
        Total += points;

        if (OnPoints != null)
            OnPoints();
    }

    // position = where it happened (the grade pops up there).
    public static void Judge(OffbeatGrade grade, Vector2 position)
    {
        int points = BasePoints * Multiplier[(int)grade];
        Total += points;

        if (OnJudge != null)
            OnJudge(grade, position, points);

        if (grade != OffbeatGrade.Miss)
            Success();
    }

    // How far from the middle: 0 = dead centre, 1 = the very edge.
    public static OffbeatGrade GradeFromDistance(float ratio)
    {
        if (ratio <= 0.2f) return OffbeatGrade.Perfect;
        if (ratio <= 0.4f) return OffbeatGrade.Excellent;
        if (ratio <= 0.6f) return OffbeatGrade.Nice;
        if (ratio <= 0.8f) return OffbeatGrade.Good;
        return OffbeatGrade.Bad;
    }

    // How much of the time it was done right: 1 = all of it.
    public static OffbeatGrade GradeFromAccuracy(float fraction)
    {
        if (fraction >= 0.97f) return OffbeatGrade.Perfect;
        if (fraction >= 0.9f) return OffbeatGrade.Excellent;
        if (fraction >= 0.8f) return OffbeatGrade.Nice;
        if (fraction >= 0.65f) return OffbeatGrade.Good;
        return OffbeatGrade.Bad;
    }
}
