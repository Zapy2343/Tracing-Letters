using UnityEngine;
using static KaKhaTracingProgress;

/// <summary>Tracing scores award points only on first completion. Replays may improve the personal best.</summary>
public sealed class TracingProgress
{
    private readonly IGameSaveStore store;
    public TracingProgress(IGameSaveStore store) => this.store = store;

    public int Selection(int fallback) => store.GetInt(SelectedTracingLetterNumberKey, fallback);

    public void RememberSelection(int letterNumber)
    {
        if (store.GetInt(SelectedTracingLetterNumberKey, 0) == letterNumber) return;
        store.SetInt(SelectedTracingLetterNumberKey, letterNumber);
        store.Save();
    }

    public int GetHighestUnlockedLetterNumber(int totalLetters)
    {
        int highestUnlocked = store.GetInt(HighestUnlockedLetterNumberKey, 1);
        return Mathf.Clamp(highestUnlocked, 1, Mathf.Max(1, totalLetters));
    }

    public int GetTotalScore()
    {
        return store.GetInt(TotalScoreKey, 0);
    }

    public bool IsLetterCompleted(int letterNumber)
    {
        return letterNumber > 0 && store.GetInt(CompletedLetterPrefix + letterNumber, 0) == 1;
    }

    public int GetCompletedLetterCount(int totalLetters)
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

    public int FirstIncompleteInSet(int letterNumber, int totalLetters)
    {
        int lastItem = SetEnd(letterNumber, totalLetters);
        for (int item = SetStart(letterNumber); item <= lastItem; item++)
        {
            if (!IsLetterCompleted(item)) return item;
        }

        return 0;
    }

    public float GetProgress01(int totalLetters)
    {
        if (totalLetters <= 0)
        {
            return 0f;
        }

        return Mathf.Clamp01((float)GetCompletedLetterCount(totalLetters) / totalLetters);
    }

    public void CompleteLetter(int letterNumber, int scoreToAdd, int totalLetters)
    {
        int safeLetterNumber = Mathf.Clamp(letterNumber, 1, Mathf.Max(1, totalLetters));
        int safeScore = Mathf.Max(0, scoreToAdd);
        string completedKey = CompletedLetterPrefix + safeLetterNumber;

        if (store.GetInt(completedKey, 0) == 0)
        {
            store.SetInt(completedKey, 1);
            if (safeScore > 0)
            {
                store.SetInt(TotalScoreKey, GetTotalScore() + safeScore);
            }
        }

        string bestScoreKey = BestScorePrefix + safeLetterNumber;
        int bestScore = store.GetInt(bestScoreKey, 0);
        if (safeScore > bestScore)
        {
            store.SetInt(bestScoreKey, safeScore);
        }

        int highestUnlocked = store.GetInt(HighestUnlockedLetterNumberKey, 1);
        if (safeLetterNumber >= highestUnlocked && safeLetterNumber < SetEnd(1, totalLetters))
        {
            store.SetInt(HighestUnlockedLetterNumberKey, safeLetterNumber + 1);
        }

        store.Save();
    }

    public void ResetProgress(int totalLetters)
    {
        store.DeleteKey(SelectedTracingLetterNumberKey);
        store.DeleteKey(HighestUnlockedLetterNumberKey);
        store.DeleteKey(TotalScoreKey);

        for (int i = 1; i <= Mathf.Max(1, totalLetters); i++)
        {
            store.DeleteKey(BestScorePrefix + i);
            store.DeleteKey(CompletedLetterPrefix + i);
        }

        store.Save();
    }
}
