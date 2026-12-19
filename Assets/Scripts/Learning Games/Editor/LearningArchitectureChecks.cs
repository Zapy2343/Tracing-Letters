using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>Regression checks use a private save store and never enter Play Mode.</summary>
public static class LearningArchitectureChecks
{
    [MenuItem("Tools/Meadow UI/Learning games/Check game rules")]
    public static void Run()
    {
        Verify();
        Debug.Log("Learning game checks passed. No player data was changed.");
    }

    public static void Verify()
    {
        foreach (LearningGameKind kind in Enum.GetValues(typeof(LearningGameKind)))
        {
            bool expected = kind != LearningGameKind.ShapeTracing && kind != LearningGameKind.CasePairs;
            Require(LearningGamesApp.GameUsesSets(kind) == expected, "Incorrect route for " + kind);
        }
        CheckProgress();
        CheckQuestions();
        CheckShapes();
        CheckLetterGuide();
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static void CheckProgress()
    {
        var data = new MemoryStore();
        var tracing = new TracingProgress(data);
        var bubbles = new BubblePopProgress(data);
        var games = new LearningProgress(data, bubbles);
        var set = new LearningSet { id = LearningSetId.Uppercase };
        for (int i = 0; i < 26; i++) set.items.Add(new LearningItem());

        // Existing keys must survive the refactor, including partially completed boards.
        data.SetInt("learning_games_progress_0_2", 25);
        data.SetInt("learning_games_progress_0_2_board_seed", 42);
        data.SetInt("learning_games_stars_8", 7);
        Require(games.Stars(LearningGameKind.BeforeAfter) == 7, "Saved stars changed");
        games.Award(LearningGameKind.BeforeAfter, 3);
        Require(games.Stars(LearningGameKind.BeforeAfter) == 10, "Stars not awarded");
        games.SavePieces(set, 5);
        var resumed = new LearningProgress(data, bubbles);
        var board = resumed.RestorePuzzle(set, 0, () => 99);
        Require(board.seed == 42 && board.pieces == 5 &&
            resumed.CurrentItem(LearningGameKind.Jigsaw, set) == 25, "Incomplete puzzle advanced");
        resumed.FinishPuzzle(set, 25);
        var next = resumed.RestorePuzzle(set, 2, () => 99);
        Require(next.seed == 99 && next.pieces == 0 && next.round == 2 &&
            resumed.CurrentItem(LearningGameKind.Jigsaw, set) == 0, "Puzzle did not wrap cleanly");
        games.SaveStroke(.625f);
        Require(resumed.ShapeIndex == 0 && resumed.StrokeFraction == .625f, "Partial shape lost");
        games.FinishShape(0, 13);
        Require(resumed.ShapeIndex == 1 && resumed.StrokeFraction == 0, "Completed shape not cleared");

        const int total = 121;
        for (int i = 1; i <= total; i++)
        {
            Require(tracing.FirstIncompleteInSet(i, total) == i, "Wrong next letter at " + i);
            tracing.CompleteLetter(i, 2, total);
            tracing.CompleteLetter(i, 3, total);
            Require(tracing.GetTotalScore() == i * 2, "Replay awarded tracing points twice");
            if (KaKhaTracingProgress.SetEnd(i, total) == i)
                Require(tracing.FirstIncompleteInSet(i, total) == 0, "Set boundary crossed at " + i);
        }
        bubbles.Select(2, "Ka Kha");
        bubbles.CompleteLevel(36, 3);
        Require(bubbles.HighestUnlocked == 0 && bubbles.GetSelectedLevelIndex() == 2,
            "English bubble changed Ka Kha selection or locks");
        for (int i = 0; i < total; i++)
        {
            bubbles.CompleteLevel(i, 5);
            bubbles.CompleteLevel(i, 1);
        }
        Require(bubbles.GetTotalBestScore() == total * 5 &&
            games.Stars(LearningGameKind.ClassicBubblePop) == total, "Bubble totals changed");
        bubbles.ResetProgress();
        Require(bubbles.GetTotalBestScore() == 0 && tracing.GetCompletedLetterCount(total) == total,
            "Bubble reset affected tracing");
        tracing.ResetProgress(total);
        Require(tracing.GetTotalScore() == 0 && games.ShapeIndex == 1, "Tracing reset affected games");
    }

    private static void CheckQuestions()
    {
        var rng = new System.Random(42);
        foreach (int count in new[] { 36, 13, 26, 26, 10, 10 })
        {
            int previous = -1;
            var seen = new HashSet<int>();
            for (int i = 0; i < 6000; i++)
            {
                var prompt = (SequencePrompt)(i % 3);
                var q = new SequenceQuestion(count, prompt, previous, rng.Next);
                Require(q.First != previous && q.First >= 0 && q.First + q.Slots <= count, "Sequence out of range");
                Require(q.Answer == q.First + (prompt == SequencePrompt.Before ? 0 : 1), "Wrong gap");
                var picks = new HashSet<int>(q.Options);
                Require(picks.Count == 3 && picks.Remove(q.Answer), "Missing answer or duplicate options");
                foreach (int option in picks)
                    Require(option < q.First || option >= q.First + q.Slots, "Clue used as a distractor");
                seen.Add(q.First * 3 + (int)prompt);
                previous = q.First;
            }
            Require(seen.Count == 3 * count - 4, "Unreachable sequence");
        }
    }

    private static void CheckShapes()
    {
        foreach (var shape in ShapePaths.BuildShapes())
        foreach (float size in new[] { 460f, 680f })
        {
            var points = shape.Points.ConvertAll(p => p * size * .5f);
            if (shape.Closed) points.Add(points[0]);
            var path = ShapePaths.Resample(points, ShapePaths.Spacing);
            float tolerance = Mathf.Max(60f, size * .1f);
            Require(ShapePaths.Advance(path, 0, path[0], path[0], tolerance) == 0, "Stationary tap advanced");
            foreach (int stride in new[] { 1, 3, 6, 10 })
            {
                int progress = 0;
                for (int i = 0; i < path.Count - 1; i += stride)
                    progress = ShapePaths.Advance(path, progress, path[i], path[Math.Min(i + stride, path.Count - 1)], tolerance);
                Require(progress == path.Count - 1, shape.Name + " stalled at stride " + stride);
            }
        }
    }

    private static void CheckLetterGuide()
    {
        var guide = new StrokeGuide(point => false);
        var path = new List<Vector2>();
        for (int i = 0; i <= 40; i++) path.Add(Vector2.right * (i * StrokeGuide.GuideSpacing));
        int next = 0;
        for (int i = 0; i < path.Count; i++)
        {
            Require(guide.FollowGuide(path[i], path, 70f, 25f, ref next), "Guide rejected a checkpoint");
            if (i == 30) Require(next < path.Count, "Guide completed at 75%");
        }
        Require(next == path.Count, "Guide missed the endpoint");
    }

    private sealed class MemoryStore : IGameSaveStore
    {
        private readonly Dictionary<string, object> values = new Dictionary<string, object>();
        private T Read<T>(string key, T fallback) => values.TryGetValue(key, out var value) ? (T)value : fallback;
        public int GetInt(string key, int fallback) => Read(key, fallback);
        public float GetFloat(string key, float fallback) => Read(key, fallback);
        public string GetString(string key, string fallback) => Read(key, fallback);
        public void SetInt(string key, int value) => values[key] = value;
        public void SetFloat(string key, float value) => values[key] = value;
        public void SetString(string key, string value) => values[key] = value;
        public void DeleteKey(string key) => values.Remove(key);
        public void Save() { }
    }
}
