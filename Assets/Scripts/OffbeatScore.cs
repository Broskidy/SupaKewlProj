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

    // The multiplier STACKS: every hit adds its grade's value to a running
    // multiplier (Perfect +25, Excellent +15, Nice +10, Good +5, Bad +2), so
    // two Perfects in a row make x50. The combo bonus (below) is added on
    // top. A strike resets it. A hit scores BasePoints x the multiplier.
    private const int BasePoints = 10;
    private static int running;
    private static readonly int[] GradeMultiplier = { 25, 15, 10, 5, 2, 0 };

    // Extra multiplier earned by the combo (a strike resets it):
    // 10 in a row +1, 20 +3, 30 +5, 40 +7, 50 +10, then +3 for every 10 more.
    private static readonly int[] ComboBonusTable = { 0, 1, 3, 5, 7, 10 };

    public static int ComboBonus
    {
        get
        {
            int k = Streak / 10;

            if (k < ComboBonusTable.Length)
                return ComboBonusTable[k];

            return ComboBonusTable[ComboBonusTable.Length - 1] +
                   3 * (k - (ComboBonusTable.Length - 1));
        }
    }

    // The multiplier right now (never less than x1).
    public static int TotalMultiplier
    {
        get { return Mathf.Max(1, running + ComboBonus); }
    }

    // What the HUD's MULT shows: the multiplier after the latest hit.
    // LastGrade is the grade (-1 for a Geometry Dash hit or a reset).
    // MultVersion goes up on every change so the HUD knows to redraw / pop.
    public static int LastMultiplier { get; private set; }
    public static int LastGrade { get; private set; }
    public static int MultVersion { get; private set; }

    // Best score on the current stage (saved on the device), and what it was
    // when this run started, so the HUD can tell when it is being beaten.
    public static int High { get; private set; }
    public static int HighAtStart { get; private set; }
    private static string highKey = "";

    // Call when a stage starts. Each stage keeps its own best score.
    public static void LoadHigh(string stageName)
    {
        highKey = "OffbeatHigh_" + stageName;
        High = PlayerPrefs.GetInt(highKey, 0);
        HighAtStart = High;
    }

    // Writes the best score to disk (call when a run ends).
    public static void SaveHigh()
    {
        if (highKey.Length == 0)
            return;

        if (High > PlayerPrefs.GetInt(highKey, 0))
            PlayerPrefs.SetInt(highKey, High);

        PlayerPrefs.Save();
    }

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
        running = 0;
        LastMultiplier = 1;
        LastGrade = -1;
        MultVersion++;
    }

    // A strike: the combo and the multiplier start again.
    public static void BreakStreak()
    {
        Streak = 0;
        running = 0;
        LastMultiplier = 1;
        LastGrade = -1;
        MultVersion++;
    }

    // Hits that have no grade (Geometry Dash): +1 to the multiplier, and
    // worth 50 x the multiplier.
    public static void ComboHit()
    {
        int bonus = ComboBonus;     // from before this hit
        running += 1;
        int m = Mathf.Max(1, running + bonus);
        AddPoints(50 * m);
        LastMultiplier = m;
        LastGrade = -1;
        MultVersion++;
        Success();
    }

    // Adds points straight to the score.
    public static int AddPoints(int points)
    {
        Total += points;

        if (Total > High)
            High = Total;

        if (OnPoints != null)
            OnPoints();

        return points;
    }

    // position = where it happened (the grade pops up there).
    public static void Judge(OffbeatGrade grade, Vector2 position)
    {
        // The grade adds to the running multiplier; the hit is worth the new
        // multiplier (plus the combo bonus from before this hit). A Miss
        // adds nothing and earns nothing.
        int bonus = ComboBonus;
        running += GradeMultiplier[(int)grade];
        int mult = Mathf.Max(1, running + bonus);
        int points = grade == OffbeatGrade.Miss ? 0 : BasePoints * mult;
        Total += points;
        LastMultiplier = mult;
        LastGrade = (int)grade;
        MultVersion++;

        if (Total > High)
            High = Total;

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
