using System;
using System.Collections.Generic;
using UnityEngine;

// IDs are serialized in scenes and save keys. Keep them stable when reordering tiles.
public enum LearningGameKind
{
    Jigsaw = 0,
    ShapeTracing = 1,
    MemoryCards = 2,
    CountAndTap = 3,
    BubblePop = 4,
    SoundMatch = 5,
    CasePairs = 6,
    ClassicBubblePop = 7,
    BeforeAfter = 8,
    LearnNepali = 9,
    DrawingBoard = 10
}

internal sealed class LearningGameDefinition
{
    public readonly LearningGameKind Kind;
    public readonly string Title;
    public readonly string Hint;
    public readonly Color Color;
    public readonly Func<GameObject, LearningMiniGame> Create;
    public readonly Action<LearningGamesApp, LearningSet> OpenScene;
    public readonly bool PreloadFirstClip;
    public readonly bool AwardsStars;
    private readonly Predicate<LearningSet> filter;
    public bool UsesSets => filter != null;

    public LearningGameDefinition(LearningGameKind kind, string title, string hint, Color color,
        Predicate<LearningSet> filter, Func<GameObject, LearningMiniGame> create = null,
        Action<LearningGamesApp, LearningSet> openScene = null, bool preloadFirstClip = false, bool awardsStars = true)
    {
        if ((create == null) == (openScene == null))
            throw new ArgumentException("Register exactly one game factory or scene route.");
        Kind = kind;
        Title = title;
        Hint = hint;
        Color = color;
        this.filter = filter;
        Create = create;
        OpenScene = openScene;
        PreloadFirstClip = preloadFirstClip;
        AwardsStars = awardsStars;
    }

    public bool Supports(LearningSet set) =>
        !UsesSets || (set != null && set.Count > 0 && filter(set));
}

internal static class LearningGameCatalog
{
    private static bool AnySet(LearningSet set) => true;

    public static readonly IReadOnlyList<LearningGameDefinition> All = Array.AsReadOnly(new[]
    {
        new LearningGameDefinition(LearningGameKind.Jigsaw, "Letter Puzzle", "Drag the pieces to build the letter", new Color(1f, 0.6f, 0.45f, 1f),
            AnySet, root => root.AddComponent<JigsawLetterGame>(), preloadFirstClip: true),
        new LearningGameDefinition(LearningGameKind.ShapeTracing, "Shape Tracing", "Trace the shape with your finger", new Color(0.4f, 0.78f, 1f, 1f),
            null, root => root.AddComponent<ShapeTracingGame>()),
        new LearningGameDefinition(LearningGameKind.MemoryCards, "Memory Cards", "Find the matching cards", new Color(0.68f, 0.52f, 1f, 1f),
            AnySet, root => root.AddComponent<MemoryCardsGame>()),
        new LearningGameDefinition(LearningGameKind.CountAndTap, "Count & Tap", "Tap each one to count it", new Color(0.4f, 0.8f, 0.5f, 1f),
            s => s.id == LearningSetId.EnglishDigits || s.id == LearningSetId.NepaliDigits, root => root.AddComponent<CountAndTapGame>()),
        new LearningGameDefinition(LearningGameKind.BubblePop, "Bubble Match", "Pop the bubbles that match", new Color(0.3f, 0.78f, 0.85f, 1f),
            AnySet, root => root.AddComponent<BubblePopAllGame>()),
        new LearningGameDefinition(LearningGameKind.SoundMatch, "Sound Match", "Listen and pick the letter", new Color(1f, 0.55f, 0.72f, 1f),
            s => s.HasSounds, root => root.AddComponent<LetterSoundMatchGame>()),
        new LearningGameDefinition(LearningGameKind.CasePairs, "Big & Small", "Match big letters to small letters", new Color(1f, 0.74f, 0.3f, 1f),
            null, root => root.AddComponent<CasePairsGame>()),
        new LearningGameDefinition(LearningGameKind.ClassicBubblePop, "Bubble Pop", "", new Color32(80, 184, 255, 255),
            AnySet, openScene: (host, set) => host.OpenClassicBubblePop(set)),
        new LearningGameDefinition(LearningGameKind.BeforeAfter, "Before & After", "Find the missing one!", new Color32(158, 116, 245, 255),
            s => s.Count >= SequenceQuestion.MinimumItems, root => root.AddComponent<BeforeAfterGame>()),
        new LearningGameDefinition(LearningGameKind.LearnNepali, "Learn Nepali", "Tap a letter to see it big", new Color32(255, 138, 92, 255),
            s => s.id == LearningSetId.NepaliVowels || s.id == LearningSetId.KaKha, root => root.AddComponent<LearnNepaliGame>(), awardsStars: false),
        new LearningGameDefinition(LearningGameKind.DrawingBoard, "Drawing Board", "Draw with your finger!", new Color32(66, 190, 170, 255),
            null, root => root.AddComponent<DrawingBoardGame>(), awardsStars: false)
    });

    public static LearningGameDefinition Get(LearningGameKind kind)
    {
        foreach (var entry in All)
            if (entry.Kind == kind) return entry;
        throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unregistered learning game");
    }
}
