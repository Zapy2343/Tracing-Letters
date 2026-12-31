using System;
using System.Collections.Generic;
using System.IO;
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
            bool expected = kind != LearningGameKind.ShapeTracing && kind != LearningGameKind.CasePairs &&
                kind != LearningGameKind.DrawingBoard;
            Require(LearningGamesApp.GameUsesSets(kind) == expected, "Incorrect route for " + kind);
        }
        CheckProgress();
        CheckQuestions();
        CheckBarakhari();
        CheckDrawing();
        CheckShapes();
        CheckCharacters();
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

    // Each Ka Kha letter needs its picture sheet, and no two forms may share a picture or a spelling.
    private static void CheckBarakhari()
    {
        LearningSet letters = LearningGamesContent.Load()?.GetSet(LearningSetId.KaKha);
        Require(letters != null && letters.Count == 36, "Ka Kha set is incomplete");
        foreach (LearningItem item in letters.items)
        {
            Require(Barakhari.LoadSheet(item.key) != null, "No barakhari sheet for " + item.key);
            var spellings = new HashSet<string>();
            var cells = new HashSet<Rect>();
            for (int i = 0; i < Barakhari.Count; i++)
            {
                Rect cell = Barakhari.Cell(i);
                Require(cell.xMin >= 0f && cell.yMin >= 0f && cell.xMax <= 1.0001f && cell.yMax <= 1.0001f, "Form outside its sheet");
                Require(cells.Add(cell) && spellings.Add(Barakhari.Spelling(item.key, i)), "Repeated form in " + item.key);
            }
        }
    }

    private static void CheckDrawing()
    {
        var page = new DrawingSurface(200, 100);
        Require(page.IsBlank && !page.CanUndo && !page.Undo() && !page.Clear(), "New drawing page is not empty");
        var from = new Vector2(20f, 50f);
        var to = new Vector2(180f, 50f);
        page.Begin();
        page.Line(from, to, 6f, new Color32(255, 0, 0, 255));
        page.Commit();
        Color32 ink = page.Pixels[50 * 200 + 100];
        Require(ink.r == 255 && ink.g == 0 && page.Pixels[80 * 200 + 100].g == 255, "Line drawn in the wrong place");
        page.Begin();
        page.Stamp(DrawingPicture.Stickers[1].Pixels, DrawingPicture.Size, new Vector2(195f, 95f), 60f);
        page.Commit();
        var drawn = (Color32[])page.Pixels.Clone();
        page.Begin();
        page.Line(new Vector2(-10f, 50f), new Vector2(210f, 50f), 80f, DrawingSurface.Paper);
        page.Commit();
        Require(page.IsBlank, "Eraser left marks behind");
        page.Undo();
        for (int i = 0; i < drawn.Length; i++)
            Require(drawn[i].r == page.Pixels[i].r && drawn[i].g == page.Pixels[i].g && drawn[i].b == page.Pixels[i].b, "Undo changed the drawing");
        Require(page.Clear() && page.IsBlank && page.Undo() && !page.IsBlank, "New page could not be undone");
        page.Undo();
        Require(page.Undo() && page.IsBlank && !page.CanUndo, "Undo did not return to an empty page");
        for (int i = 0; i < DrawingSurface.UndoLimit + 5; i++)
        {
            page.Begin();
            page.Line(from, to, 2f + i, new Color32(0, 0, 255, 255));
            page.Commit();
        }
        int undone = 0;
        while (page.Undo()) undone++;
        Require(undone == DrawingSurface.UndoLimit, "Undo history grew past its limit");
    }

    private static void CheckShapes()
    {
        foreach (var shape in ShapePaths.BuildShapes())
        foreach (float size in new[] { 460f, 680f })
        {
            var points = shape.Points.ConvertAll(p => p * size * .5f);
            if (shape.Closed) points.Add(points[0]);
            var trace = NewTrace(size);
            trace.SetRoute(ShapePaths.Resample(points, ShapePaths.Spacing));
            CheckTrace(trace, shape.Name + " at size " + size);
        }
    }

    // Every tracing character: its strokes have artwork and a route on that artwork,
    // and a finger can finish them in the shown direction but not in reverse.
    private static void CheckCharacters()
    {
        var sequence = AssetDatabase.LoadAssetAtPath<TracingSequenceAsset>("Assets/Scriptable Data/Tracing Sequence Data.asset");
        Require(sequence != null, "Tracing sequence asset is missing");
        var numbers = new HashSet<int>();
        foreach (TracingLetterAsset letter in sequence.LetterAssets)
        {
            Require(letter != null && letter.HasSteps, "Empty entry in the tracing sequence");
            Require(numbers.Add(letter.LetterNumber), letter.name + " repeats number " + letter.LetterNumber);
            for (int i = 0; i < letter.StrokeSteps.Count; i++)
            {
                TracingStrokeStep step = letter.GetStep(i);
                string label = letter.name + " stroke " + (i + 1);
                Require(step.AllowedAreaMask != null, label + " has no artwork");
                if (step.TapToComplete) continue;
                var route = new List<Vector2>();
                Require(step.TryBuildHintPath(route), label + " has no hint path");
                CheckOnInk(step.AllowedAreaMask, route, label);
                var trace = NewTrace(512f);
                trace.SetRoute(route);
                CheckTrace(trace, label);
            }
        }
        for (int i = 1; i <= numbers.Count; i++) Require(numbers.Contains(i), "No tracing data for character " + i);
    }

    private static void CheckOnInk(Sprite sprite, List<Vector2> route, string label)
    {
        // Read the source file, since imported sprites are not readable.
        var texture = new Texture2D(2, 2);
        try
        {
            Require(texture.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(sprite))), label + " artwork did not load");
            Color32[] pixels = texture.GetPixels32();
            float scale = Mathf.Min(512f / texture.width, 512f / texture.height);
            int missed = 0;
            foreach (Vector2 point in route)
            {
                int x = Mathf.FloorToInt(point.x / scale + texture.width * .5f);
                int y = Mathf.FloorToInt(point.y / scale + texture.height * .5f);
                bool inside = x >= 0 && y >= 0 && x < texture.width && y < texture.height;
                if (!inside || pixels[y * texture.width + x].a <= 20) missed++;
            }
            Require(missed <= route.Count * .02f, label + " hint path leaves the artwork");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(texture);
        }
    }

    private static GuidedTrace NewTrace(float size) =>
        new GuidedTrace(point => true) { Tolerance = TraceTolerance.ForSize(size) };

    private static void CheckTrace(GuidedTrace trace, string label)
    {
        List<Vector2> route = trace.Route;
        int last = route.Count - 1;
        foreach (int stride in new[] { 1, 3, 5 })
        {
            trace.Restart();
            Require(trace.TryBegin(route[0]) && !trace.IsComplete, label + " did not start cleanly");
            for (int i = 0; i < last; i += stride)
                if (!trace.MoveTo(route[Math.Min(i + stride, last)])) trace.TryBegin(route[Math.Min(i + stride, last)]);
            Require(trace.IsComplete, label + " stalled at stride " + stride);
        }

        // Lift halfway and carry on from the same place.
        trace.Restart();
        trace.TryBegin(route[0]);
        for (int i = 1; i <= last; i++)
        {
            if (i == last / 2) Require(trace.TryBegin(trace.LastPoint), label + " did not resume");
            trace.MoveTo(route[i]);
        }
        Require(trace.IsComplete, label + " did not finish after a lift");

        // On a closed shape the reversed finger starts at the same point, so measure progress, not refusal.
        trace.Restart();
        bool following = false;
        for (int i = last; i >= 0; i--)
            following = following ? trace.MoveTo(route[i]) : trace.TryBegin(route[i]);
        Require(trace.Next <= route.Count * .35f, label + " can be traced backwards");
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
