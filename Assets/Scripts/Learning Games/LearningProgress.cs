using System;
using UnityEngine;

/// <summary>Owns the shipped save format and the commit point for each learning activity.</summary>
public sealed class LearningProgress
{
    public const string StarsKeyPrefix = "learning_games_stars_";
    public const string LastSetKeyPrefix = "learning_games_last_set_";
    private const string ShapeIndexKey = "learning_games_shape_index";
    private const string StrokeKey = ShapeIndexKey + "_stroke";
    private readonly IGameSaveStore store;
    private readonly BubblePopProgress bubbles;

    public LearningProgress(IGameSaveStore store, BubblePopProgress bubbles)
    {
        this.store = store;
        this.bubbles = bubbles;
    }

    public void RememberSet(LearningGameKind kind, LearningSetId id) =>
        store.SetInt(LastSetKeyPrefix + (int)kind, (int)id);

    public int Stars(LearningGameKind kind) => kind == LearningGameKind.ClassicBubblePop
        ? bubbles.GetCompletedLevelCount(BubblePopProgress.TotalLevels)
        : store.GetInt(StarsKeyPrefix + (int)kind, 0);

    public void Award(LearningGameKind kind, int amount)
    {
        if (amount <= 0 || kind == LearningGameKind.ClassicBubblePop) return;
        store.SetInt(StarsKeyPrefix + (int)kind, Stars(kind) + amount);
        store.Save();
    }

    private static string KeyFor(LearningGameKind kind, LearningSet set) =>
        "learning_games_progress_" + (int)kind + "_" + (set != null ? ((int)set.id).ToString() : "none");

    public int CurrentItem(LearningGameKind kind, LearningSet set)
    {
        int index = store.GetInt(KeyFor(kind, set), 0);
        return index >= 0 && index < (set?.Count ?? 0) ? index : 0;
    }

    public void Advance(LearningGameKind kind, LearningSet set, int index) =>
        store.SetInt(KeyFor(kind, set), (index + 1) % Math.Max(1, set?.Count ?? 1));

    private static string Board(LearningSet set) => KeyFor(LearningGameKind.Jigsaw, set) + "_board";

    public (int round, int seed, int pieces) RestorePuzzle(LearningSet set, int round, Func<int> createSeed)
    {
        string key = Board(set);
        int seed = store.GetInt(key + "_seed", -1);
        if (seed < 0)
        {
            seed = createSeed();
            store.SetInt(key + "_seed", seed);
            store.SetInt(key + "_round", round);
        }
        return (store.GetInt(key + "_round", round), seed, store.GetInt(key, 0));
    }

    public void SavePieces(LearningSet set, int mask) => store.SetInt(Board(set), mask);

    public void FinishPuzzle(LearningSet set, int index)
    {
        Advance(LearningGameKind.Jigsaw, set, index);
        string key = Board(set);
        store.DeleteKey(key);
        store.DeleteKey(key + "_seed");
        store.DeleteKey(key + "_round");
    }

    public int ShapeIndex => store.GetInt(ShapeIndexKey, 0);
    public float StrokeFraction => store.GetFloat(StrokeKey, 0f);
    public void SaveStroke(float fraction) => store.SetFloat(StrokeKey, Mathf.Clamp01(fraction));

    public void FinishShape(int index, int count)
    {
        store.DeleteKey(StrokeKey);
        store.SetInt(ShapeIndexKey, (index + 1) % count);
    }
}
