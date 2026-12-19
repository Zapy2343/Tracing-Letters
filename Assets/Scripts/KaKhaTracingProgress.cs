using UnityEngine;

// Each set is identified by the first item in its existing saved letter range.
public enum TracingSet
{
    KaKha = 1,
    Uppercase = KaKhaTracingProgress.FirstUppercase,
    Lowercase = KaKhaTracingProgress.FirstLowercase,
    WesternDigits = KaKhaTracingProgress.FirstWesternDigit,
    NepaliDigits = KaKhaTracingProgress.FirstNepaliDigit,
    NepaliVowels = KaKhaTracingProgress.FirstNepaliVowel
}

public static class KaKhaTracingProgress
{
    // Append new sets so stored completion and score IDs keep their meanings.
    public const int FirstUppercase = 37;
    public const int FirstLowercase = FirstUppercase + 26;
    public const int FirstWesternDigit = FirstLowercase + 26;
    public const int FirstNepaliDigit = FirstWesternDigit + 10;
    public const int FirstNepaliVowel = FirstNepaliDigit + 10;

    private static readonly int[] SetStarts = { 1, FirstUppercase, FirstLowercase, FirstWesternDigit, FirstNepaliDigit, FirstNepaliVowel };

    public static int SetStart(int item)
    {
        for (int i = SetStarts.Length - 1; i > 0; i--)
            if (item >= SetStarts[i]) return SetStarts[i];
        return SetStarts[0];
    }

    public static int SetEnd(int item, int total)
    {
        foreach (int start in SetStarts)
            if (start > item) return Mathf.Min(total, start - 1);
        return total;
    }

    public const string SelectedTracingLetterNumberKey = "ka_kha_selected_letter_number";
    public const string HighestUnlockedLetterNumberKey = "ka_kha_highest_unlocked_letter_number";
    public const string TotalScoreKey = "ka_kha_total_score";
    public const string BestScorePrefix = "ka_kha_best_score_";
    public const string CompletedLetterPrefix = "ka_kha_completed_letter_";

    // Compatibility entry points for the tracing scene, menus and legacy Unity events.
    public static readonly TracingProgress Local = new TracingProgress(PlayerPrefsStore.Local);
    public static int GetTotalBubblePopScore() => BubblePopProgress.Local.GetTotalBestScore();
    public static void RememberSelection(int letterNumber) => Local.RememberSelection(letterNumber);
    public static int GetHighestUnlockedLetterNumber(int totalLetters) => Local.GetHighestUnlockedLetterNumber(totalLetters);
    public static int GetTotalScore() => Local.GetTotalScore();
    public static bool IsLetterCompleted(int letterNumber) => Local.IsLetterCompleted(letterNumber);
    public static int GetCompletedLetterCount(int totalLetters) => Local.GetCompletedLetterCount(totalLetters);
    public static int FirstIncompleteInSet(int letterNumber, int totalLetters) => Local.FirstIncompleteInSet(letterNumber, totalLetters);
    public static float GetProgress01(int totalLetters) => Local.GetProgress01(totalLetters);
    public static void CompleteLetter(int letterNumber, int scoreToAdd, int totalLetters)
    {
        PlayProgressTracker.RegisterTracingTotalItems(totalLetters);
        Local.CompleteLetter(letterNumber, scoreToAdd, totalLetters);
    }
    public static void ResetProgress(int totalLetters)
    {
        PlayProgressTracker.RegisterTracingTotalItems(totalLetters);
        Local.ResetProgress(totalLetters);
    }
}
