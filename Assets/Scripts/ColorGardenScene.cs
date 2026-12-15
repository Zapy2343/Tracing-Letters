using TMPro;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Canvas))]
public sealed class ColorGardenScene : MonoBehaviour
{
    [SerializeField] private PenDrawer pen;
    [SerializeField] private TracingBubbleChoiceGame quiz;
    [SerializeField] private TracingSoundManager tracingSound;

    [SerializeField] private TMP_Text prompt;
    [SerializeField] private Button replayButton;
    private int displayedStroke = -1;
    private int displayedCount;
    private bool displayedQuiz;
    private bool displayedComplete;

    private void Start()
    {
        if (replayButton != null && tracingSound != null && pen != null)
            replayButton.onClick.AddListener(ReplayCharacter);
    }

    private void ReplayCharacter() => tracingSound.PlayLetterStartSound(pen.CurrentLetterAsset);


    private void LateUpdate()
    {
        if (prompt == null || pen == null) return;
        bool picking = quiz != null && quiz.IsQuizActive;
        bool complete = pen.IsDrawingLockedAfterCompletion;
        int stroke = pen.CurrentSequenceStepIndex + 1;
        int count = pen.CurrentLetterSequence?.StrokeSteps.Count ?? 0;
        if (stroke == displayedStroke && count == displayedCount && picking == displayedQuiz && complete == displayedComplete) return;
        displayedStroke = stroke;
        displayedCount = count;
        displayedQuiz = picking;
        displayedComplete = complete;
        prompt.text = picking ? "Find the matching picture" : complete ? "Great tracing!" : count > 0 ? $"Stroke {stroke} of {count}" : "Follow the dots";
    }

}
