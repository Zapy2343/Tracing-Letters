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

    public static void RememberSelection(int letterNumber)
    {
        if (PlayerPrefs.GetInt(SelectedTracingLetterNumberKey, 0) == letterNumber) return;
        PlayerPrefs.SetInt(SelectedTracingLetterNumberKey, letterNumber);
        PlayerPrefs.Save();
    }

    public static int GetHighestUnlockedLetterNumber(int totalLetters)
    {
        int highestUnlocked = PlayerPrefs.GetInt(HighestUnlockedLetterNumberKey, 1);
        return Mathf.Clamp(highestUnlocked, 1, Mathf.Max(1, totalLetters));
    }

    public static int GetTotalScore()
    {
        return PlayerPrefs.GetInt(TotalScoreKey, 0);
    }

    public static int GetTotalBubblePopScore()
    {
        int total = 0;
        for (int i = 0; i < BubblePopLevelMenu.TotalLevels; i++)
        {
            total += PlayerPrefs.GetInt(BubblePopLevelMenu.BestScorePrefix + i, 0);
        }
        return total;
    }
    public static bool IsLetterCompleted(int letterNumber)
    {
        return letterNumber > 0 && PlayerPrefs.GetInt(CompletedLetterPrefix + letterNumber, 0) == 1;
    }

    public static int GetCompletedLetterCount(int totalLetters)
    {
        int completedCount = 0;
        int safeTotal = Mathf.Max(0, totalLetters);

        for (int i = 1; i <= safeTotal; i++)
        {
            if (IsLetterCompleted(i))
            {
                completedCount++;
            }
        }

        return completedCount;
    }

    public static int FirstIncompleteInSet(int letterNumber, int totalLetters)
    {
        int lastItem = SetEnd(letterNumber, totalLetters);
        for (int item = SetStart(letterNumber); item <= lastItem; item++)
        {
            if (!IsLetterCompleted(item)) return item;
        }

        return 0;
    }

    public static float GetProgress01(int totalLetters)
    {
        if (totalLetters <= 0)
        {
            return 0f;
        }

        return Mathf.Clamp01((float)GetCompletedLetterCount(totalLetters) / totalLetters);
    }

    public static void CompleteLetter(int letterNumber, int scoreToAdd, int totalLetters)
    {
        int safeLetterNumber = Mathf.Clamp(letterNumber, 1, Mathf.Max(1, totalLetters));
        int safeScore = Mathf.Max(0, scoreToAdd);
        string completedKey = CompletedLetterPrefix + safeLetterNumber;
        PlayProgressTracker.RegisterTracingTotalItems(totalLetters);

        if (PlayerPrefs.GetInt(completedKey, 0) == 0)
        {
            PlayerPrefs.SetInt(completedKey, 1);
            if (safeScore > 0)
            {
                PlayerPrefs.SetInt(TotalScoreKey, GetTotalScore() + safeScore);
            }
        }

        string bestScoreKey = BestScorePrefix + safeLetterNumber;
        int bestScore = PlayerPrefs.GetInt(bestScoreKey, 0);
        if (safeScore > bestScore)
        {
            PlayerPrefs.SetInt(bestScoreKey, safeScore);
        }

        int highestUnlocked = PlayerPrefs.GetInt(HighestUnlockedLetterNumberKey, 1);
        if (safeLetterNumber >= highestUnlocked && safeLetterNumber < SetEnd(1, totalLetters))
        {
            PlayerPrefs.SetInt(HighestUnlockedLetterNumberKey, safeLetterNumber + 1);
        }

        PlayerPrefs.Save();
    }

    public static void ResetProgress(int totalLetters)
    {
        PlayProgressTracker.RegisterTracingTotalItems(totalLetters);
        PlayerPrefs.DeleteKey(SelectedTracingLetterNumberKey);
        PlayerPrefs.DeleteKey(HighestUnlockedLetterNumberKey);
        PlayerPrefs.DeleteKey(TotalScoreKey);

        for (int i = 1; i <= Mathf.Max(1, totalLetters); i++)
        {
            PlayerPrefs.DeleteKey(BestScorePrefix + i);
            PlayerPrefs.DeleteKey(CompletedLetterPrefix + i);
        }

        PlayerPrefs.Save();
    }
}
