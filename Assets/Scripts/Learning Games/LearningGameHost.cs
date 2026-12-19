using System;
using UnityEngine;

/// <summary>Only the presentation and session operations a mini-game can use.</summary>
public interface ILearningGameHost : ILearningAudio
{
    LearningGamesContent Content { get; }
    LearningProgress Progress { get; }
    int PreviewVariant { get; }
    Vector2 ReferenceResolution { get; }
    bool IsCelebrating { get; }
    void SetInstruction(string text);
    void Sparkle(RectTransform parent, Vector2 position, Color color);
    void Celebrate(string message, int stars, Action then, float holdSeconds = 1.8f);
}
