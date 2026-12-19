using UnityEngine;

/// <summary>Classic and extended Bubble Pop share score IDs, but only classic levels advance the original unlock key.</summary>
public sealed class BubblePopProgress
{
    public const string SelectedLevelIndexKey = "bubble_pop_selected_level_index";
    public const string SelectedLevelImageNameKey = "bubble_pop_selected_level_image_name";
    public const string UnlockedLevelIndexKey = "bubble_pop_unlocked_level_index";
    public const string BestScorePrefix = "bubble_pop_best_score_";
    public const string CompletedLevelPrefix = "bubble_pop_completed_level_";
    public const int TotalLevels = KaKhaTracingProgress.FirstNepaliVowel - 1 + 13;

    public static readonly BubblePopProgress Local = new BubblePopProgress(PlayerPrefsStore.Local);
    private readonly IGameSaveStore store;

    public BubblePopProgress(IGameSaveStore store) => this.store = store;
    public int HighestUnlocked => store.GetInt(UnlockedLevelIndexKey, 0);

    public void Select(int index, string imageName)
    {
        store.SetInt(SelectedLevelIndexKey, index);
        store.SetString(SelectedLevelImageNameKey, imageName ?? string.Empty);
        store.Save();
    }

    public int GetSelectedLevelIndex()
    {
        return store.GetInt(SelectedLevelIndexKey, 0);
    }

    public string GetSelectedLevelImageName()
    {
        return store.GetString(SelectedLevelImageNameKey, string.Empty);
    }

    public void CompleteSelectedLevel(int score)
    {
        CompleteLevel(GetSelectedLevelIndex(), score);
    }

    public void CompleteLevel(int levelIndex, int score)
    {
        if (levelIndex < 0)
        {
            return;
        }

        string scoreKey = BestScorePrefix + levelIndex;
        store.SetInt(CompletedLevelPrefix + levelIndex, 1);

        int bestScore = store.GetInt(scoreKey, 0);
        if (score > bestScore)
        {
            store.SetInt(scoreKey, score);
        }

        int highestUnlocked = store.GetInt(UnlockedLevelIndexKey, 0);
        if (levelIndex < KaKhaTracingProgress.FirstUppercase - 1 && levelIndex >= highestUnlocked)
        {
            store.SetInt(UnlockedLevelIndexKey, levelIndex + 1);
        }

        store.Save();
    }

    public bool IsLevelCompleted(int levelIndex)
    {
        return levelIndex >= 0 && store.GetInt(CompletedLevelPrefix + levelIndex, 0) == 1;
    }

    public int GetCompletedLevelCount(int totalLevels)
    {
        int completedCount = 0;
        int safeTotal = Mathf.Max(0, totalLevels);

        for (int i = 0; i < safeTotal; i++)
        {
            if (IsLevelCompleted(i))
            {
                completedCount++;
            }
        }

        return completedCount;
    }

    public float GetProgress01(int totalLevels)
    {
        if (totalLevels <= 0)
        {
            return 0f;
        }

        return Mathf.Clamp01((float)GetCompletedLevelCount(totalLevels) / totalLevels);
    }

    public int GetTotalBestScore()
    {
        int total = 0;
        for (int i = 0; i < TotalLevels; i++)
        {
            total += store.GetInt(BestScorePrefix + i, 0);
        }

        return total;
    }

    public void ResetProgress()
    {
        store.SetInt(UnlockedLevelIndexKey, 0);
        store.DeleteKey(SelectedLevelIndexKey);
        store.DeleteKey(SelectedLevelImageNameKey);

        for (int i = 0; i < TotalLevels; i++)
        {
            store.DeleteKey(BestScorePrefix + i);
            store.DeleteKey(CompletedLevelPrefix + i);
        }

        store.Save();
    }
}
